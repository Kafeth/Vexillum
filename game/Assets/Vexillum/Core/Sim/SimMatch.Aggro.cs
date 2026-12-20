using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// IA aggressiva (dicembre 2026, richiesta dell'utente: "le IA devono imparare a essere aggressive").
    /// Prima l'IA aspettava il tier 2 e una netta superiorità prima di uscire dalla propria metà: nelle partite di prova il primo
    /// danno a un edificio nemico arrivava dopo 20–40 minuti e gli eserciti restavano fermi al punto di raccolta.
    /// Ora, per livello:
    /// - incursioni precoci: i primi reggimenti (anche piccoli, non solo i veloci) colpiscono segherie, miniere, granai, fattorie e
    ///   cantieri nemici lontani dalle torri, dove ci sono i lavoratori (i reggimenti vicini li feriscono);
    /// - assalto senza aspettare il tier 2 e con una superiorità richiesta minore, che cala più in fretta;
    /// - ondate continue: meno attesa al punto di raccolta, rinforzi che partono prima;
    /// - un'ondata senza macchine d'assedio non perde tempo sul Municipio (le unità normali gli fanno il 4%): distrugge l'economia
    ///   attorno (estrattori, fattorie, granai, cantieri al 50%) e i lavoratori, finché arriva l'assedio.
    /// SimSettings.Calm ripristina l'IA di prima, per le misure A/B (<c>levels --calm</c>).
    /// </summary>
    public sealed partial class SimMatch
    {
        struct AggroParams
        {
            /// <summary>Da quando partono le incursioni (s) e quanti reggimenti al massimo, e la taglia minima di un incursore.</summary>
            public float HarassStart; public int HarassMax; public int HarassMinAlive;
            /// <summary>Superiorità richiesta all'inizio della pressione (al posto di AiParams.Assault).</summary>
            public float Assault;
            /// <summary>Secondi dopo PressureStart in cui l'assalto parte anche senza tier 2 (prima: 600).</summary>
            public float NoTierDelay;
            /// <summary>Quota radunata e attesa massima al punto di raccolta per far partire l'ondata (prima: 0,7 e 150 s).</summary>
            public float StageFrac, StageWait;
            /// <summary>Rinforzi: quota dell'ondata impegnata e attesa massima (prima: 0,3 e 90 s).</summary>
            public float ReinfFrac, ReinfWait;
        }

        static AggroParams AggroFor(AiLevel l)
        {
            switch (l)
            {
                // Facile resta una palestra: niente incursioni né assalti durante la tregua (Grace), poi pressione leggera
                case AiLevel.Facile: return new AggroParams { HarassStart = 900f, HarassMax = 1, HarassMinAlive = 3, Assault = 1.5f, NoTierDelay = 420f, StageFrac = 0.65f, StageWait = 120f, ReinfFrac = 0.3f, ReinfWait = 75f };
                case AiLevel.Difficile: return new AggroParams { HarassStart = 150f, HarassMax = 2, HarassMinAlive = 2, Assault = 1.0f, NoTierDelay = 150f, StageFrac = 0.5f, StageWait = 50f, ReinfFrac = 0.15f, ReinfWait = 35f };
                default: return new AggroParams { HarassStart = 240f, HarassMax = 2, HarassMinAlive = 2, Assault = 1.1f, NoTierDelay = 150f, StageFrac = 0.55f, StageWait = 75f, ReinfFrac = 0.2f, ReinfWait = 50f };
            }
        }

        /// <summary>L'IA di questa squadra gioca aggressiva (tutte, salvo le misure A/B con SimSettings.Calm).</summary>
        bool Aggressive(int t) { return !Settings.Calm(t); }

        AggroParams Ag(int t) { return AggroFor(Settings.LevelOf(t)); }

        /// <summary>Il punto è sotto il tiro di una torre, un castello o un muro armato nemico noto (più un margine)?</summary>
        bool UnderEnemyGuns(int team, Vec2 p, float margin)
        {
            foreach (var b in Buildings)
            {
                if (Allied(b.Team, team) || b.Destroyed || !b.Complete || !IsBuildingKnown(team, b)) continue;
                float range;
                if (b.Kind == BuildingKind.Muro && b.Level >= 3) range = GameRules.WallArcherRange;
                else if (!GameRules.BuildingWeapon(b.Kind, out range, out _, out _, out _, out _, out _)) continue;
                if (b.Kind == BuildingKind.Torre) range += GameRules.TowerRangeStep * TowerLevel(b.Team);
                float r = range + margin;
                if (Vec2.DistanceSq(b.Pos, p) < r * r) return true;
            }
            return false;
        }

        /// <summary>Valore di un edificio nemico come bersaglio economico (0 = non lo è). Dove lavorano i lavoratori vale di più.</summary>
        static float EconomyValue(SimBuilding b)
        {
            float v;
            switch (b.Kind)
            {
                case BuildingKind.Granaio: v = 3f; break;
                case BuildingKind.Segheria: case BuildingKind.Miniera: v = 2.6f; break;
                case BuildingKind.Fattoria: v = 1.5f; break;
                default: v = 0f; break;
            }
            if (!b.Complete && !GameRules.IsFortified(b.Kind)) v = Math.Max(v, 1.2f) + 1f; // cantiere: lavoratori fermi lì e pochi punti vita
            return v;
        }

        /// <summary>
        /// Incursioni aggressive: sostituiscono AIRaid. Reggimenti presi tra i primi disponibili (i più veloci e numerosi), tutti sullo
        /// stesso bersaglio, scelto tra gli edifici economici nemici noti fuori dal tiro delle difese e non troppo sorvegliati.
        /// </summary>
        readonly float[] _aiHarassPause = new float[SimSettings.MaxPlayers];

        void AIHarass(int team, List<SimRegiment> own, bool underThreat)
        {
            var set = _aiRaiders[team];
            var ag = Ag(team);
            set.RemoveWhere(id => !own.Exists(r => r.Id == id));
            if (underThreat) { set.Clear(); return; }
            if (Time < ag.HarassStart || Time < _ai[team].Grace || Time < _aiHarassPause[team]) return;
            // Al più un terzo dei reggimenti (con la metà l'esercito restava sguarnito: 48% contro 55% delle vinte su Valle del Falco);
            // mai quelli già nell'ondata d'assalto. Nei primi 10 minuti va bene qualunque reparto, poi solo i veloci
            int max = Math.Min(ag.HarassMax, Math.Max(1, own.Count / 3));
            bool early = Time < 600f;
            while (set.Count < max)
            {
                SimRegiment pick = null; float best = 0f;
                foreach (var r in own)
                {
                    if (set.Contains(r.Id) || r.Mode == RegimentMode.Combattimento || GameRules.IsSiegeClass(r.Class) || GameRules.IsNonCombat(r.Class)) continue;
                    if (r.Alive < ag.HarassMinAlive) continue;
                    if (!early && r.St.Speed < 3.9f) continue;
                    if (_aiWave[team] && _aiWaveSet[team].Contains(r.Id)) continue;
                    float sc = r.Alive * r.St.Speed;
                    if (sc > best) { best = sc; pick = r; }
                }
                if (pick == null) break;
                set.Add(pick.Id);
            }
            if (set.Count == 0) return;

            float force = 0f; var center = Vec2.Zero; int n = 0;
            foreach (var r in own) if (set.Contains(r.Id)) { force += r.Alive; center += r.Centroid; n++; }
            center = center / Math.Max(1, n);
            // Ritirata: un nemico visto molto più forte vicino agli incursori li riporta a casa (prima restavano fino all'ultimo uomo)
            float threat = LocalForce(_visibleEnemies[team], center, 120f);
            if (threat > force * 1.4f)
            {
                var home = Teams[team].CapitalPos;
                foreach (var r in own)
                    if (set.Contains(r.Id)) r.Order = new SimOrder { Active = true, Destination = home + Vec2.NormalizeSafe(r.Centroid - home, new Vec2(1f, 0f)) * 60f };
                set.Clear();
                _aiHarassPause[team] = Time + 60f;
                return;
            }
            // Bersaglio comune: si tiene quello di un incursore se è ancora in piedi e non è diventato troppo sorvegliato
            SimBuilding target = null;
            foreach (var r in own)
                if (set.Contains(r.Id) && r.Order.TargetBuilding != null && !r.Order.TargetBuilding.Destroyed && !Allied(r.Order.TargetBuilding.Team, team)
                    && EconomyValue(r.Order.TargetBuilding) > 0f && IntelForce(team, r.Order.TargetBuilding.Pos, 150f) <= force * 1.3f)
                { target = r.Order.TargetBuilding; break; }
            if (target == null)
            {
                float bestScore = float.MinValue;
                foreach (var b in Buildings)
                {
                    if (Allied(b.Team, team) || b.Destroyed || !IsBuildingKnown(team, b)) continue;
                    float v = EconomyValue(b);
                    if (v <= 0f) continue;
                    float guard = IntelForce(team, b.Pos, 150f);
                    if (guard > force * 1.1f) continue;
                    if (UnderEnemyGuns(team, b.Pos, 15f)) continue;
                    float score = v - Vec2.Distance(b.Pos, center) / 300f - guard / Math.Max(1f, force);
                    if (score > bestScore) { bestScore = score; target = b; }
                }
            }
            if (target == null)
            {
                // Nessun bersaglio noto: si va a guardare i giacimenti più vicini al nemico (lì ci sono i suoi estrattori)
                var foeCap = Teams[PrimaryFoe(team)].CapitalPos;
                int bi = -1; float bd = float.MaxValue;
                for (int i = 0; i < Map.Deposits.Length; i++)
                {
                    var p = new Vec2(Map.Deposits[i].X, Map.Deposits[i].Z);
                    var ow = KnownOwner(team, i);
                    if (ow != null && Allied(ow.Team, team)) continue;
                    if (UnderEnemyGuns(team, p, 15f)) continue;
                    float d = Vec2.Distance(p, foeCap);
                    if (d < bd && Vec2.Distance(p, Teams[team].CapitalPos) > d) { bd = d; bi = i; }
                }
                if (bi < 0) { set.Clear(); return; }
                var dest = new Vec2(Map.Deposits[bi].X, Map.Deposits[bi].Z);
                foreach (var r in own)
                {
                    if (!set.Contains(r.Id) || r.Mode == RegimentMode.Combattimento) continue;
                    if (r.Order.Active && r.Order.TargetBuilding == null && Vec2.Distance(r.Order.Destination, dest) < 10f) continue;
                    if (Vec2.Distance(r.Centroid, dest) < 25f) continue;
                    r.Order = new SimOrder { Active = true, Destination = dest };
                }
                return;
            }
            foreach (var r in own)
            {
                if (!set.Contains(r.Id) || r.Mode == RegimentMode.Combattimento) continue;
                if (r.Order.TargetBuilding == target) continue;
                r.Order = new SimOrder { Active = true, Destination = target.Pos, TargetBuilding = target };
            }
        }

        /// <summary>
        /// Ondata senza assedio: il bersaglio di un'unità normale è l'edificio economico nemico noto più vicino attorno al Municipio
        /// nemico (entro 450 m), fuori dal tiro delle difese. null = nessuno (si va sul Municipio come prima).
        /// </summary>
        SimBuilding WaveEconomyTarget(int team, Vec2 from)
        {
            var foeCap = Teams[PrimaryFoe(team)].CapitalPos;
            SimBuilding best = null; float bd = float.MaxValue;
            foreach (var b in Buildings)
            {
                if (Allied(b.Team, team) || b.Destroyed || !IsBuildingKnown(team, b)) continue;
                float v = EconomyValue(b);
                if (v <= 0f) continue;
                if (Vec2.Distance(b.Pos, foeCap) > 450f) continue;
                if (UnderEnemyGuns(team, b.Pos, 10f)) continue;
                float d = Vec2.Distance(b.Pos, from) - v * 40f;
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }
            // ───────── Scambio di unità (richiesta dell'utente: "valutare di scambiare unità per fargli consumare le unità che possiede") ─────────

        /// <summary>Ultima valutazione dello scambio per squadra: quanto in fretta si rimpiazzano le perdite rispetto al nemico (1 = alla pari).</summary>
        readonly float[] _aiTrade = PerPlayer(1f);
        public float AiTradeOf(int t) { return _aiTrade[t]; }

        /// <summary>Peso economico di un edificio: fattorie ed estrattori (per livello), più gli edifici che addestrano.</summary>
        static float EcoWeight(SimBuilding b)
        {
            if (b.Destroyed || !b.Complete) return 0f;
            switch (b.Kind)
            {
                case BuildingKind.Fattoria: return 1f;
                case BuildingKind.Segheria: case BuildingKind.Miniera: return 1.5f * Math.Max(1, b.Level);
                default: return IsProducer(b) ? 0.75f : 0f;
            }
        }

        /// <summary>
        /// Valuta lo scambio di unità: rapporto tra la capacità di rimpiazzare le perdite propria (e degli alleati) e quella del nemico:
        /// fattorie, estrattori per livello, edifici che addestrano, scorte. Sopra 1 conviene scambiare anche alla pari: noi
        /// rimpiazziamo, lui no, e il suo esercito si consuma; sotto 1 si cercano solo gli scontri favorevoli.
        /// Semplificazione voluta: l'economia nemica si legge per intero, come il punteggio economico di un RTS classico. La stima dai
        /// soli edifici visti (provata prima) vedeva sempre il nemico più povero di com'era, e tutte e due le IA si credevano in vantaggio.
        /// </summary>
        float EvaluateTrade(int t)
        {
            float own = 0f, foe = 0f;
            foreach (var b in Buildings)
            {
                float w = EcoWeight(b);
                if (w <= 0f) continue;
                if (Allied(b.Team, t)) own += w; else foe += w;
            }
            for (int e = 0; e < N; e++)
            {
                if (Teams[e].Eliminated) continue;
                float stock = (Teams[e].Food + Teams[e].Wood + Teams[e].Gold) / 400f; // ogni 400 risorse ferme valgono un estrattore
                if (Allied(e, t)) own += stock; else foe += stock;
            }
            return Math.Max(0.5f, Math.Min(2f, own / Math.Max(1f, foe)));
        }

        /// <summary>Forza locale propria minima, in rapporto a quella nemica, per accettare uno scontro (prima sempre 0,8).</summary>
        float EngageRatio(int t)
        {
            if (!Aggressive(t)) return 0.8f;
            // Vantaggio di rimpiazzo: si accetta lo scambio anche in leggera inferiorità; svantaggio: si sceglie lo scontro favorevole
            float r = 0.8f / _aiTrade[t];
            return Math.Max(0.55f, Math.Min(1f, r));
        }
    }
}
