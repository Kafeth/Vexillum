using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>Parametri per livello: pausa tra le decisioni, coda di addestramento, soglia di superiorità per assediare, cura delle fattorie, ritardo nell'evoluzione.</summary>
        struct AiParams { public float Tick; public int Queue; public float Assault; public float AssaultMin; public float PressureStart; public int FarmTarget, TowerMax, CastleMax; public int TierExtra; public float RaidBonus; public float Adapt; public int UpgradeMax; }
        static AiParams ParamsFor(AiLevel l)
        {
            switch (l)
            {
                case AiLevel.Facile: return new AiParams { Tick = 3.0f, PressureStart = 900f, TowerMax = 2, CastleMax = 0, Queue = 1, Assault = 1.7f, AssaultMin = 600f, FarmTarget = 6, TierExtra = 2, RaidBonus = 0f, Adapt = 0.6f, UpgradeMax = 2 };
                case AiLevel.Difficile: return new AiParams { Tick = 0.75f, PressureStart = 420f, TowerMax = 6, CastleMax = 1, Queue = 3, Assault = 1.15f, AssaultMin = 300f, FarmTarget = 16, TierExtra = -1, RaidBonus = 2f, Adapt = 3f, UpgradeMax = 3 };
                default: return new AiParams { Tick = 1.5f, PressureStart = 600f, TowerMax = 4, CastleMax = 1, Queue = 2, Assault = 1.3f, AssaultMin = 400f, FarmTarget = 10, TierExtra = 0, RaidBonus = 1f, Adapt = 1.5f, UpgradeMax = 3 };
            }
        }
        AiParams[] _ai;
        readonly float[] _aiTimers = new float[2];
        const float AiStrategyTick = 10f;
        const int AiMaxRegiments = 80;
        readonly float[] _aiStrategyTimer = new float[2];
        // Obiettivo strategico: giacimento (>= 0), Municipio nemico (-2), nessuno (-1)
        readonly int[] _aiTarget = { -1, -1 };
        // Giacimenti in ordine di interesse: i reggimenti si ripartiscono su più punti (gruppi da 3), non marciano in blocco
        // Ondata d'assalto: i reggimenti si radunano in un punto di raccolta e partono insieme, invece di arrivare a rivoli
        readonly bool[] _aiWave = new bool[2];
        readonly float[] _aiWaveSize = new float[2];
        readonly float[] _aiWaitSince = { -1f, -1f };
        readonly List<int>[] _aiRanked = { new List<int>(), new List<int>() };

        /// <summary>
        /// IA a regole: economia (fattorie dietro al Municipio, estrattori sui giacimenti vicini all'esercito),
        /// reclutamento secondo la composizione della civiltà, difesa del Municipio, poi avanza sui giacimenti
        /// liberi o nemici e attacca il Municipio nemico quando è in superiorità.
        /// </summary>
        void AIUpdate(float dt)
        {
            if (Settings.NoAi) return;
            if (_ai == null) _ai = new[] { ParamsFor(Settings.LevelA), ParamsFor(Settings.LevelB) };
            for (int i = 0; i < 2; i++) { _aiStrategyTimer[i] -= dt; _aiTimers[i] += dt; }
            if (Over) return;

            for (int t = 0; t < 2; t++)
            {
                var td = Teams[t];
                if (td.Eliminated) continue;
                if (_aiTimers[t] < _ai[t].Tick) continue;
                _aiTimers[t] = 0f;
                var own = new List<SimRegiment>();
                var enemies = new List<SimRegiment>();
                foreach (var r in Regiments)
                {
                    if (r.Alive <= 0) continue;
                    if (r.Team == t) own.Add(r); else enemies.Add(r);
                }

                if (!Settings.BattleMode)
                {
                    AIEconomy(t, td, own);
                    AIRecruit(t, td);
                }
                if (own.Count == 0) continue;

                // 1) Difesa del Municipio
                var threats = enemies.FindAll(e => Vec2.Distance(e.Centroid, td.CapitalPos) < 300f);
                var assigned = new HashSet<SimRegiment>();
                if (threats.Count > 0 && !Settings.BattleMode)
                {
                    own.Sort((a, b) => Vec2.Distance(a.Centroid, td.CapitalPos).CompareTo(Vec2.Distance(b.Centroid, td.CapitalPos)));
                    int defenders = Math.Max(1, (own.Count * 2 + 2) / 3);
                    for (int k = 0; k < own.Count && k < defenders; k++)
                    {
                        var r = own[k];
                        if (r.Mode != RegimentMode.Combattimento) Attack(r, Nearest(threats, r.Centroid));
                        assigned.Add(r);
                    }
                }

                // 2) Obiettivo strategico
                if (_aiStrategyTimer[t] <= 0f || !TargetStillGood(t))
                {
                    _aiTarget[t] = ChooseTarget(t, own, enemies);
                    _aiStrategyTimer[t] = AiStrategyTick;
                }

                var armyCenter = Vec2.Zero;
                foreach (var r in own) armyCenter += r.Centroid;
                armyCenter = armyCenter / own.Count;
                int tg = _aiTarget[t];
                Vec2 targetPos = tg >= 0 ? new Vec2(Map.Deposits[tg].X, Map.Deposits[tg].Z)
                               : (tg == -2 ? Teams[1 - t].CapitalPos : armyCenter);
                var approach = Vec2.NormalizeSafe(targetPos - armyCenter, new Vec2(1f, 0f));
                var right = Formation.Right(approach);
                SimBuilding enemyOnTarget0 = tg >= 0 ? DepositOwner[tg] : null;
                if (enemyOnTarget0 != null && enemyOnTarget0.Team == t) enemyOnTarget0 = null;

                // Ondata: finché la forza non è radunata al punto di raccolta, l'assalto non parte
                bool launch = true;
                var stage = td.CapitalPos;
                if (tg == -2 && !Settings.BattleMode)
                {
                    var toE = Vec2.NormalizeSafe(Teams[1 - t].CapitalPos - td.CapitalPos, new Vec2(1f, 0f));
                    stage = td.CapitalPos + toE * 200f;
                    if (Map.IsBlockedAt(stage.X, stage.Y)) stage = td.CapitalPos + toE * 120f;
                    if (Map.IsBlockedAt(stage.X, stage.Y)) stage = td.CapitalPos;
                    float total = 0f, atStage = 0f;
                    foreach (var r in own) { total += r.Alive; if (Vec2.Distance(r.Centroid, stage) < 110f) atStage += r.Alive; }
                    if (!_aiWave[t])
                    {
                        if (_aiWaitSince[t] < 0f) _aiWaitSince[t] = Time;
                        if (atStage >= 0.7f * total || Time - _aiWaitSince[t] > 240f)
                        {
                            _aiWave[t] = true; _aiWaveSize[t] = total; _aiWaitSince[t] = -1f;
                        }
                    }
                    else if (total < 0.35f * _aiWaveSize[t]) { _aiWave[t] = false; _aiWaitSince[t] = -1f; }
                    launch = _aiWave[t];
                }

                // 3) Ordini ai reggimenti liberi
                int lineIndex = 0, freeIdx = 0;
                var ranked = _aiRanked[t];
                foreach (var r in own)
                {
                    if (assigned.Contains(r)) continue;
                    if (r.Mode == RegimentMode.Combattimento) continue;

                    // Forza distaccata: ogni gruppo di 3 reggimenti ha il proprio giacimento
                    Vec2 depPos = targetPos;
                    SimBuilding eot = null;
                    int member = 0;
                    if (tg >= 0 && ranked.Count > 0)
                    {
                        int dep = ranked[(freeIdx / 3) % ranked.Count];
                        member = freeIdx % 3;
                        freeIdx++;
                        depPos = new Vec2(Map.Deposits[dep].X, Map.Deposits[dep].Z);
                        eot = DepositOwner[dep];
                        if (eot != null && eot.Team == t) eot = null;
                    }
                    else eot = enemyOnTarget0;
                    if (tg == -2 && !launch)
                    {
                        int sd = lineIndex % 2 == 0 ? 1 : -1;
                        var rl = Formation.Right(Vec2.NormalizeSafe(stage - td.CapitalPos, new Vec2(1f, 0f)));
                        var st2 = stage + rl * (sd * ((lineIndex + 1) / 2) * 25f);
                        lineIndex++;
                        if (Map.IsBlockedAt(st2.X, st2.Y)) st2 = stage;
                        if (Vec2.Distance(st2, r.Anchor) > 25f && !(r.Order.Active && Vec2.Distance(r.Order.Destination, st2) < 8f))
                            r.Order = new SimOrder { Active = true, Destination = st2 };
                        continue;
                    }
                    var rApproach = Vec2.NormalizeSafe(depPos - r.Centroid, approach);
                    var rRight = Formation.Right(rApproach);

                    if (r.Class == UnitClass.Ariete)
                    {
                        // Gli arieti non inseguono i soldati: durante un assedio vanno all'edificio nemico più vicino
                        bool assault = tg == -2 || (eot != null && !eot.Destroyed);
                        if (assault)
                        {
                            SimBuilding tb = eot;
                            if (tb == null || tg == -2)
                            {
                                float bd = float.MaxValue;
                                foreach (var eb in Buildings)
                                {
                                    if (eb.Team == t || eb.Destroyed) continue;
                                    float d = Vec2.Distance(eb.Pos, r.Centroid);
                                    if (d < bd) { bd = d; tb = eb; }
                                }
                            }
                            if (tb != null && r.Order.TargetBuilding != tb)
                                r.Order = new SimOrder { Active = true, Destination = tb.Pos, TargetBuilding = tb };
                            if (tb != null) continue;
                        }
                    }
                    else if (enemies.Count > 0)
                    {
                        var near = Nearest(enemies, r.Centroid);
                        float d = Vec2.Distance(near.Centroid, r.Centroid);
                        if (d < 220f)
                        {
                            float ownForce = LocalForce(own, near.Centroid, 250f);
                            float enemyForce = LocalForce(enemies, near.Centroid, 250f);
                            if (ownForce >= enemyForce * 0.8f)
                            {
                                if (!(r.Order.Active && (r.Order.Target != null || r.Order.TargetBuilding != null))) Attack(r, near);
                                continue;
                            }
                        }
                    }

                    if (tg == -2)
                    {
                        // Assedio del Municipio
                        var m = Teams[1 - t].Municipio;
                        if (!m.Destroyed && r.Order.TargetBuilding != m)
                            r.Order = new SimOrder { Active = true, Destination = m.Pos, TargetBuilding = m };
                        continue;
                    }
                    if (eot != null && !eot.Destroyed)
                    {
                        if (r.Order.TargetBuilding != eot)
                            r.Order = new SimOrder { Active = true, Destination = eot.Pos, TargetBuilding = eot };
                        continue;
                    }

                    if (r.Order.Active) continue;
                    if (tg == -1) continue;
                    int side = member % 2 == 0 ? 1 : -1;
                    float lateral = tg >= 0 ? side * ((member + 1) / 2) * 30f : side * ((lineIndex + 1) / 2) * 30f;
                    lineIndex++;
                    var dest = depPos + rRight * lateral - rApproach * 12f;
                    if (Map.IsBlockedAt(dest.X, dest.Y)) dest = depPos;
                    if (Vec2.Distance(dest, r.Anchor) < 8f) continue;
                    r.Order = new SimOrder { Active = true, Destination = dest, HasFacing = true, FinalFacing = rApproach };
                }
            }
        }

        bool TargetStillGood(int t)
        {
            int tg = _aiTarget[t];
            if (tg == -1) return false;
            if (tg == -2) return true;
            var owner = DepositOwner[tg];
            // Giacimento già nostro (completato o in costruzione): da cambiare
            return owner == null || owner.Team != t;
        }

        static SimRegiment Nearest(List<SimRegiment> list, Vec2 p)
        {
            var best = list[0];
            float bd = float.MaxValue;
            foreach (var e in list)
            {
                float d = Vec2.DistanceSq(e.Centroid, p);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        static float LocalForce(List<SimRegiment> list, Vec2 p, float radius)
        {
            float f = 0f;
            foreach (var r in list)
                if (Vec2.Distance(r.Centroid, p) < radius) f += r.Alive;
            return f;
        }

        static void Attack(SimRegiment who, SimRegiment target)
        {
            who.Order = new SimOrder { Active = true, Destination = target.Centroid, Target = target };
        }

        /// <summary>
        /// Giacimento da prendere (libero o con estrattore nemico) oppure il Municipio nemico quando l'esercito è in superiorità.
        /// In battaglia campale l'unico obiettivo è il Municipio nemico.
        /// </summary>
        int ChooseTarget(int team, List<SimRegiment> own, List<SimRegiment> enemies)
        {
            if (Settings.BattleMode) return -2;
            var center = Vec2.Zero;
            float ownTotal = 0f, enemyTotal = 0f;
            foreach (var r in own) { center += r.Centroid; ownTotal += r.Alive; }
            foreach (var e in enemies) enemyTotal += e.Alive;
            center = center / Math.Max(1, own.Count);

            // La soglia di superiorità cala col tempo: dopo PressureStart l'IA si accontenta di forze pari (fino a 0,9×) e prova l'assedio
            var ai = _ai[team];
            float relax = Math.Min(1f, Math.Max(0f, (Time - ai.PressureStart) / 600f));
            float need = ai.Assault - relax * (ai.Assault - 0.9f);
            // Senza limite di tempo la partita deve finire: dopo la fase di pressione la soglia continua a calare (fino a 0,1×) e anche la forza minima
            float late = Math.Min(1f, Math.Max(0f, (Time - ai.PressureStart - 600f) / 600f));
            need -= late * 0.8f;
            float minForce = ai.AssaultMin * (1f - 0.95f * late);
            bool assault = ownTotal >= need * enemyTotal && ownTotal >= minForce;

            var ranked = _aiRanked[team];
            ranked.Clear();
            var scored = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < Map.Deposits.Length; i++)
            {
                var d = Map.Deposits[i];
                var owner = DepositOwner[i];
                if (owner != null && owner.Team == team) continue;
                var p = new Vec2(d.X, d.Z);
                float value = d.Kind == DepositKind.Oro ? 3f : 2.5f;
                if (owner != null) value += _ai[team].RaidBonus;
                float dist = Vec2.Distance(p, center);
                float enemyNear = LocalForce(enemies, p, 200f);
                float score = value - dist / 350f - (ownTotal > 0f ? enemyNear / ownTotal * 2f : 0f);
                scored.Add(new KeyValuePair<float, int>(score, i));
            }
            scored.Sort((x, y) => y.Key.CompareTo(x.Key));
            for (int i = 0; i < scored.Count && i < 8; i++) ranked.Add(scored[i].Value);

            if (assault) return -2;
            return ranked.Count > 0 ? ranked[0] : -2;
        }

        // Contromisure: CounterBonus[classe nemica, classe propria] = quanto la classe propria è utile contro quella nemica
        static readonly float[,] CounterBonus = MakeCounters();
        static float[,] MakeCounters()
        {
            var m = new float[UnitClasses.Count, UnitClasses.Count];
            const int F = 0, P = 1, A = 2, C = 3, R = 5, M = 6, B = 7;
            m[F, A] = 1.0f; m[F, M] = 1.0f; m[F, C] = 0.3f;
            m[P, A] = 1.2f; m[P, M] = 1.0f; m[P, F] = 0.5f;
            m[A, C] = 1.5f; m[A, F] = 0.4f; m[A, M] = 0.3f;
            m[C, P] = 2.0f; m[C, A] = 0.5f;
            m[R, B] = 1.5f; m[R, C] = 1.0f; m[R, F] = 1.0f;
            m[M, C] = 2.0f; m[M, B] = 1.5f;
            m[B, C] = 1.5f; m[B, F] = 0.5f;
            return m;
        }

        /// <summary>Adatta i pesi di composizione alla composizione dell'esercito nemico e alle sue fortificazioni.</summary>
        void AdaptWeights(int team, float[] w)
        {
            float adapt = _ai[team].Adapt;
            var share = new float[UnitClasses.Count];
            float tot = 0f;
            foreach (var r in Regiments)
            {
                if (r.Team == team || r.Alive <= 0) continue;
                int c = (int)(r.Class == UnitClass.Speciale ? r.Archetype : r.Class);
                share[c] += r.Alive; tot += r.Alive;
            }
            if (tot > 0f)
            {
                for (int c = 0; c < UnitClasses.Count; c++)
                {
                    float bonus = 0f;
                    for (int e = 0; e < UnitClasses.Count; e++)
                        if (share[e] > 0f) bonus += share[e] / tot * CounterBonus[e, c];
                    w[c] *= 1f + adapt * bonus;
                }
            }
            // Più la partita si allunga, più l'IA punta sull'assedio per chiudere
            float siegeLate = 1f + Math.Min(4f, Math.Max(0f, (Time - 1200f) / 400f));
            w[(int)UnitClass.Ariete] *= siegeLate;
            w[(int)UnitClass.Mangano] *= siegeLate;
            int forts = 0;
            foreach (var b in Buildings)
                if (b.Team != team && !b.Destroyed && b.Complete && (b.Kind == BuildingKind.Torre || b.Kind == BuildingKind.Castello || b.Kind == BuildingKind.Muro)) forts++;
            if (forts >= 3)
            {
                float f = 1f + adapt * Math.Min(1f, forts / 8f);
                w[(int)UnitClass.Ariete] *= f;
                w[(int)UnitClass.Mangano] *= f;
            }
        }

        /// <summary>Fattorie dietro al Municipio quando il cibo non basta; estrattori sui giacimenti vicini all'esercito.</summary>
        void AIEconomy(int team, SimTeam td, List<SimRegiment> own)
        {
            // Estrattori: giacimento libero con un proprio reggimento (>= 20 soldati) abbastanza vicino da servire il cantiere
            for (int i = 0; i < Map.Deposits.Length; i++)
            {
                if (DepositOwner[i] != null) continue;
                var d = Map.Deposits[i];
                var kind = d.Kind == DepositKind.Legno ? BuildingKind.Segheria : BuildingKind.Miniera;
                GameRules.BuildingCost(kind, out float wood, out float secs);
                if (td.Wood < wood) continue;
                int soldiers = 0;
                foreach (var r in own)
                    if (Vec2.Distance(r.Centroid, new Vec2(d.X, d.Z)) <= GameRules.BuilderRadius - 5f) soldiers += r.Alive;
                if (soldiers < GameRules.BuilderMinSoldiers) continue;
                if (TryPlace(team, kind, new Vec2(d.X, d.Z)) != null) break;
            }

            AIFortify(team, td);

            // Miglioramenti degli estrattori: costosi, ma danno vantaggio duraturo; prima i più vicini al Municipio e di livello più basso
            if (_ai[team].UpgradeMax >= 2)
            {
                int upgrading = 0;
                SimBuilding pick = null;
                float pickScore = float.MaxValue;
                foreach (var e in Buildings)
                {
                    if (e.Team != team || e.Destroyed || !e.Complete) continue;
                    if (e.Kind != BuildingKind.Segheria && e.Kind != BuildingKind.Miniera) continue;
                    if (e.UpgradeTo > 0) { upgrading++; continue; }
                    int to = e.Level + 1;
                    if (to > _ai[team].UpgradeMax || td.Tier < to) continue;
                    GameRules.ExtractorUpgrade(to, out float uw, out float ug, out float us);
                    if (td.Wood < uw + 120f || td.Gold < ug + 120f) continue;
                    float sc = e.Level * 1000f + Vec2.Distance(e.Pos, td.CapitalPos);
                    if (sc < pickScore) { pickScore = sc; pick = e; }
                }
                if (pick != null && upgrading < 2) TryUpgradeExtractor(team, pick);
            }

            // Fattorie
            int farms = 0, building = 0;
            foreach (var b in Buildings)
                if (b.Team == team && b.Kind == BuildingKind.Fattoria) { farms++; if (!b.Complete) building++; }
            // Il cibo è il tetto dell'esercito: finché il magazzino non è abbondante e le fattorie sono sotto l'obiettivo se ne costruiscono altre
            if (farms < _ai[team].FarmTarget && td.Food < 1200f && td.Wood >= GameRules.FarmCostWood)
            {
                if (building < 2)
                {
                    var toEnemy = Vec2.NormalizeSafe(Teams[1 - team].CapitalPos - td.CapitalPos, new Vec2(1f, 0f));
                    float baseAngle = (float)Math.Atan2(-toEnemy.Y, -toEnemy.X); // dietro al Municipio
                    for (int ring = 0; ring < 5; ring++)
                    {
                        float rad = 30f + ring * 11f;
                        for (int k = 0; k < 16; k++)
                        {
                            float ang = baseAngle + ((k % 2 == 0 ? 1 : -1) * ((k + 1) / 2)) * (0.9f / Math.Max(1f, rad / 30f) * 0.45f);
                            var p = td.CapitalPos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * rad;
                            if (TryPlace(team, BuildingKind.Fattoria, p) != null) return;
                        }
                    }
                }
            }
        }

        /// <summary>Posizione valida più vicina a <paramref name="center"/> (anelli da minR a maxR); piazza l'edificio se trova posto e risorse.</summary>
        SimBuilding PlaceNear(int team, BuildingKind kind, Vec2 center, float minR, float maxR, Vec2 toward)
        {
            float baseAngle = (float)Math.Atan2(toward.Y, toward.X);
            for (float rad = minR; rad <= maxR; rad += 8f)
                for (int k = 0; k < 16; k++)
                {
                    float ang = baseAngle + ((k % 2 == 0 ? 1 : -1) * ((k + 1) / 2)) * 0.4f;
                    var p = center + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * rad;
                    var b = TryPlace(team, kind, p);
                    if (b != null) return b;
                }
            return null;
        }

        /// <summary>Fortificazioni: torri accanto agli estrattori propri, castello davanti al Municipio, con una riserva di risorse per non fermare l'esercito.</summary>
        void AIFortify(int team, SimTeam td)
        {
            var ai = _ai[team];
            int towers = 0, castles = 0;
            foreach (var b in Buildings)
            {
                if (b.Team != team) continue;
                if (b.Kind == BuildingKind.Torre) towers++;
                else if (b.Kind == BuildingKind.Castello) castles++;
            }
            var toEnemy = Vec2.NormalizeSafe(Teams[1 - team].CapitalPos - td.CapitalPos, new Vec2(1f, 0f));
            const float reserve = 150f;

            if (td.Tier >= GameRules.BuildingTier(BuildingKind.Castello) && castles < ai.CastleMax && td.Wood >= 500f + reserve && td.Gold >= 400f + reserve)
            {
                if (PlaceNear(team, BuildingKind.Castello, td.CapitalPos + toEnemy * 70f, 0f, 40f, toEnemy) != null) return;
            }
            if (towers < ai.TowerMax && td.Wood >= 120f + reserve && td.Gold >= 40f + reserve)
            {
                // Prima agli estrattori senza torre vicina, poi davanti al Municipio
                foreach (var e in Buildings)
                {
                    if (e.Team != team || e.Destroyed || e.Kind < BuildingKind.Segheria || e.Kind > BuildingKind.Miniera) continue;
                    bool covered = false;
                    foreach (var tw in Buildings)
                        if (tw.Team == team && !tw.Destroyed && tw.Kind == BuildingKind.Torre && Vec2.Distance(tw.Pos, e.Pos) < 45f) { covered = true; break; }
                    if (covered) continue;
                    var dir = Vec2.NormalizeSafe(Teams[1 - team].CapitalPos - e.Pos, toEnemy);
                    if (PlaceNear(team, BuildingKind.Torre, e.Pos, 14f, 30f, dir) != null) return;
                }
                if (PlaceNear(team, BuildingKind.Torre, td.CapitalPos + toEnemy * 40f, 0f, 40f, toEnemy) != null) return;
            }
        }

        /// <summary>
        /// Evoluzione del Municipio quando l'esercito è adeguato al tier, altrimenti reclutamento secondo la composizione
        /// della civiltà (solo classi sbloccate, pesi rinormalizzati).
        /// </summary>
        void AIRecruit(int team, SimTeam td)
        {
            int army = td.Queue.Count;
            foreach (var r in Regiments) if (r.Team == team && r.Alive > 0) army++;

            if (td.Tier < GameRules.MaxTier && td.TierTimeLeft <= 0f && army >= 3 + 2 * td.Tier + _ai[team].TierExtra)
            {
                TryUpgradeTier(team);
                return;
            }

            if (td.Queue.Count >= _ai[team].Queue || army >= AiMaxRegiments) return;
            var civ = td.Civ;
            var counts = new float[UnitClasses.Count];
            float total = 0f, weightSum = 0f;
            foreach (var r in Regiments)
                if (r.Team == team) { counts[(int)r.Class] += 1f; total += 1f; }
            foreach (var q in td.Queue) { counts[(int)q.Class] += 1f; total += 1f; }
            for (int c = 0; c < UnitClasses.Count; c++)
                if (civ.Stats((UnitClass)c).Tier <= td.Tier) weightSum += civ.AiComposition[c];
            if (weightSum <= 0f) return;

            var wts = new float[UnitClasses.Count];
            for (int c = 0; c < UnitClasses.Count; c++) wts[c] = civ.AiComposition[c];
            AdaptWeights(team, wts);
            weightSum = 0f;
            for (int c = 0; c < UnitClasses.Count; c++)
                if (civ.Stats((UnitClass)c).Tier <= td.Tier) weightSum += wts[c];
            if (weightSum <= 0f) return;

            int pick = -1;
            float bestDeficit = float.MinValue;
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var st = civ.Stats((UnitClass)c);
                if (st.Tier > td.Tier) continue;
                if (td.Food < st.CostFood + 60f || td.Wood < st.CostWood || td.Gold < st.CostGold) continue;
                float deficit = wts[c] / weightSum * (total + 1f) - counts[c];
                if (deficit > bestDeficit) { bestDeficit = deficit; pick = c; }
            }
            if (pick >= 0) TryRecruit(team, (UnitClass)pick);
        }
    }
}
