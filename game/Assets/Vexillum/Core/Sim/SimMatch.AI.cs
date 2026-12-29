using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>Parametri per livello: pausa tra le decisioni, coda di addestramento, soglia di superiorità per assediare, cura delle fattorie, ritardo nell'evoluzione.</summary>
        struct AiParams { public float Tick; public int Queue; public float Assault; public float AssaultMin; public float PressureStart; public int FarmTarget, TowerMax, CastleMax; public int TierExtra; public float RaidBonus; public float Adapt; public int UpgradeMax; public int ResearchMax; public float IntelFresh; public int BuildSteps; public int BarracksMax; public int VisionTowers; public float Grace; }
        static AiParams ParamsFor(AiLevel l)
        {
            switch (l)
            {
                case AiLevel.Facile: return new AiParams { Tick = 3.0f, PressureStart = 720f, Grace = 900f, TowerMax = 2, CastleMax = 0, Queue = 1, Assault = 1.7f, AssaultMin = 600f, FarmTarget = 6, TierExtra = 2, RaidBonus = 0f, Adapt = 0.6f, UpgradeMax = 2, ResearchMax = 1, IntelFresh = 240f, BuildSteps = 6, BarracksMax = 0, VisionTowers = 0 };
                case AiLevel.Difficile: return new AiParams { Tick = 0.75f, PressureStart = 300f, TowerMax = 6, CastleMax = 1, Queue = 3, Assault = 1.15f, AssaultMin = 300f, FarmTarget = 16, TierExtra = -1, RaidBonus = 2f, Adapt = 3f, UpgradeMax = 3, ResearchMax = 3, IntelFresh = 120f, BuildSteps = 99, BarracksMax = 2, VisionTowers = 2 };
                default: return new AiParams { Tick = 1.5f, PressureStart = 420f, TowerMax = 4, CastleMax = 1, Queue = 2, Assault = 1.3f, AssaultMin = 400f, FarmTarget = 10, TierExtra = 0, RaidBonus = 1f, Adapt = 1.5f, UpgradeMax = 3, ResearchMax = 2, IntelFresh = 180f, BuildSteps = 8, BarracksMax = 1, VisionTowers = 1 };
            }
        }
        AiParams[] _ai;
        /// <summary>Durata (s) di ciascuna delle due rampe di pressione dopo PressureStart: superiorità richiesta da Assault a 0,9×, poi fino a 0,4×.</summary>
        const float AiPressureRamp = 300f;
        readonly float[] _aiTimers = new float[SimSettings.MaxPlayers];
        const float AiStrategyTick = 10f;
        readonly float[] _aiStrategyTimer = new float[SimSettings.MaxPlayers];
        // Obiettivo strategico: giacimento (>= 0), Municipio nemico (-2), nessuno (-1)
        readonly int[] _aiTarget = PerPlayer(-1);
        /// <summary>Diagnostica: obiettivo strategico corrente (giacimento ≥ 0, Municipio nemico -2, nessuno -1) e ondata in corso.</summary>
        public int AiTargetOf(int t) { return _aiTarget[t]; }
        public bool AiWaveOf(int t) { return _aiWave[t]; }
        public bool AiInWave(int t, ushort id) { return _aiWaveSet[t].Contains(id); }
        public bool AiLaneOn(int t) { return _aiLaneOn[t]; }
        public Vec2 AiLane(int t) { return _aiLane[t]; }
        public bool AiRaider(int t, ushort id) { return _aiRaiders[t].Contains(id); }
        // Giacimenti in ordine di interesse: i reggimenti si ripartiscono su più punti (gruppi da 3), non marciano in blocco
        // Ondata d'assalto: i reggimenti si radunano in un punto di raccolta e partono insieme, invece di arrivare a rivoli
        // Risparmio per l'evoluzione del Municipio: niente miniere, fortificazioni né ricerche finché non è pagata
        readonly bool[] _aiSaving = new bool[SimSettings.MaxPlayers];
        readonly bool[] _aiWave = new bool[SimSettings.MaxPlayers];
        readonly float[] _aiWaveStart = new float[SimSettings.MaxPlayers], _aiWaveHp = new float[SimSettings.MaxPlayers];
        // Reggimenti impegnati nell'ondata in corso (gli altri aspettano al punto di raccolta) e velocità di marcia comune
        readonly HashSet<ushort>[] _aiWaveSet = PerPlayerNew<HashSet<ushort>>();
        readonly float[] _aiWaveSpeed = new float[SimSettings.MaxPlayers];
        readonly float[] _aiWaveSize = new float[SimSettings.MaxPlayers];
        readonly float[] _aiWaitSince = PerPlayer(-1f);
        readonly float[] _aiReinfSince = PerPlayer(-1f);
        // Esploratore: reggimento più veloce, gira tra la zona del Municipio nemico e i suoi giacimenti
        readonly int[] _aiScout = PerPlayer(-1);
        readonly int[] _aiScoutIdx = new int[SimSettings.MaxPlayers];
        readonly float[] _aiScoutLost = PerPlayer(-1e9f);
        readonly List<Vec2>[] _aiScoutPts = new List<Vec2>[SimSettings.MaxPlayers];
        // Build order: passo corrente, unità già reclutate nel passo, inizio del passo
        readonly int[] _aiBo = new int[SimSettings.MaxPlayers];
        readonly int[] _aiBoDone = new int[SimSettings.MaxPlayers];
        readonly float[] _aiBoSince = PerPlayer(-1f);
        readonly bool[] _aiBoActive = new bool[SimSettings.MaxPlayers];
        // Legno e oro tenuti da parte per l'edificio che il passo del build order aspetta (il resto dell'economia continua)
        readonly float[] _aiBoResW = new float[SimSettings.MaxPlayers], _aiBoResG = new float[SimSettings.MaxPlayers];
        // Da quando l'IA vorrebbe evolvere senza ancora risparmiare (il risparmio parte vicino al costo o dopo un'attesa)
        readonly float[] _aiTierWant = PerPlayer(-1f);
        readonly int[] _aiStyle = new int[SimSettings.MaxPlayers];
        // Strategia per squadra: ordine di apertura (null = quello di stile/civiltà), moltiplicatore d'assalto, torri di avvistamento in più
        readonly BoStep[][] _aiOrder = new BoStep[SimSettings.MaxPlayers][];
        readonly float[] _aiAssaultMul = PerPlayer(1f);
        readonly int[] _aiVisionExtra = new int[SimSettings.MaxPlayers];

        /// <summary>Strategia di ogni squadra: genoma esplicito, poi stile esplicito, poi la migliore dell'archivio per la civiltà, altrimenti l'apertura di civiltà.</summary>
        void InitStrategies()
        {
            for (int t = 0; t < N; t++)
            {
                string g = Settings.GenomeOf(t);
                StrategyLibrary.Entry e = null;
                if (!string.IsNullOrEmpty(g)) e = StrategyLibrary.Entry.Parse(g);
                else if (_aiStyle[t] < 0) e = StrategyLibrary.Best(Teams[t].Civ.Id);
                if (e == null) continue;
                _aiOrder[t] = ParseOrder(e.Order);
                _aiAssaultMul[t] = e.AssaultMul;
                _aiVisionExtra[t] = e.VisionExtra;
            }
        }

        /// <summary>Apertura come testo: F2 (fattorie), R8x3 (classe 8 × 3), T2 (tier), B8x1 (edificio 8 fino a 1), separati da spazi.</summary>
        public static string FormatOrder(string civId, int style)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var st in BuildOrderFor(civId, style))
            {
                if (sb.Length > 0) sb.Append(' ');
                switch (st.Kind)
                {
                    case BoKind.Farm: sb.Append('F').Append(st.N); break;
                    case BoKind.Recruit: sb.Append('R').Append((int)st.Class).Append('x').Append(st.N); break;
                    case BoKind.Tier: sb.Append('T').Append(st.N); break;
                    default: sb.Append('B').Append((int)st.Building).Append('x').Append(st.N); break;
                }
            }
            return sb.ToString();
        }

        static BoStep[] ParseOrder(string text)
        {
            var list = new List<BoStep>();
            foreach (var tok in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    char k = tok[0];
                    if (k == 'F') list.Add(F(int.Parse(tok.Substring(1))));
                    else if (k == 'T') list.Add(T(int.Parse(tok.Substring(1))));
                    else
                    {
                        var p = tok.Substring(1).Split('x');
                        int a = int.Parse(p[0]), n = int.Parse(p[1]);
                        if (k == 'R' && a >= 0 && a < UnitClasses.Count) list.Add(R((UnitClass)a, n));
                        else if (k == 'B' && a >= 0 && a <= (int)BuildingKind.Caserma) list.Add(B((BuildingKind)a, n));
                    }
                }
                catch (FormatException) { }
            }
            return list.ToArray();
        }
        // Corsia dell'ondata: punto intermedio scelto al lancio (può aggirare), con il tentativo precedente per variare
        readonly bool[] _aiLaneOn = new bool[SimSettings.MaxPlayers];
        readonly Vec2[] _aiLane = new Vec2[SimSettings.MaxPlayers];
        readonly int[] _aiLastLane = PerPlayer(-1);
        readonly float[] _aiLaneSince = new float[SimSettings.MaxPlayers];
        readonly int[] _aiLaneCount = new int[SimSettings.MaxPlayers];
        readonly List<int>[] _aiRanked = PerPlayerNew<List<int>>();

        /// <summary>
        /// IA a regole: economia (fattorie dietro al Municipio, estrattori sui giacimenti vicini all'esercito),
        /// reclutamento secondo la composizione della civiltà, difesa del Municipio, poi avanza sui giacimenti
        /// liberi o nemici e attacca il Municipio nemico quando è in superiorità.
        /// </summary>
        void AIUpdate(float dt)
        {
            if (Settings.NoAi) return;
            if (_ai == null)
            {
                _ai = new AiParams[N];
                for (int p = 0; p < N; p++) { _ai[p] = ParamsFor(Settings.LevelOf(p)); _aiStyle[p] = Settings.StyleOf(p); }
                InitStrategies();
            }
            for (int i = 0; i < N; i++) { _aiStrategyTimer[i] -= dt; _aiTimers[i] += dt; }
            if (Over) return;

            // Ordine alternato tra le squadre: chi decide per primo nello stesso passo vince le contese (giacimenti, posti)
            int firstTeam = (int)(StepCount % N);
            for (int turn = 0; turn < N; turn++)
            {
                int t = (firstTeam + turn) % N;
                var td = Teams[t];
                if (td.Eliminated || !Settings.AiControls(t)) continue;
                if (_aiTimers[t] < _ai[t].Tick) continue;
                _aiTimers[t] = 0f;
                // L'IA ragiona sulle scorte libere: tolto ciò che cantieri e addestramenti in corso devono ancora consumare
                BeginAiView(t);
                try { AITurn(t, td); }
                finally { EndAiView(t); }
            }
        }

        void AITurn(int t, SimTeam td)
        {
            {
                var own = new List<SimRegiment>();
                // Si vede solo ciò che sta nel raggio di visione (vedi SimMatch.Intel.cs)
                var enemies = new List<SimRegiment>(_visibleEnemies[t]);
                enemies.RemoveAll(e => e.Alive <= 0);
                var scouts = new List<SimRegiment>();
                foreach (var r in Regiments)
                    if (r.Alive > 0 && r.Team == t && !r.Forming) (r.Class == UnitClass.Esploratore ? scouts : own).Add(r);

                if (!Settings.BattleMode && Aggressive(t)) _aiTrade[t] = EvaluateTrade(t);
                if (!Settings.BattleMode)
                {
                    UpdateNeeds(t, td, _ai[t].Tick);
                    AITrainScouts(t, td, scouts.Count);
                    AIScouts(t, scouts, own);
                    AIWorkerSafety(t);
                    AIWorkers(t, td);
                    AIEconomy(t, td, own);
                    AIRecruit(t, td);
                    AITrade(t, td);
                    AIMerge(t, own);
                }
                AIFormations(t, own, enemies);
                if (own.Count == 0) return;
                if (!Settings.BattleMode) AIScout(t, own);
                if (own.Count == 0) return;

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

                // 1b) Incursioni: reggimenti veloci vanno a distruggere granai e fattorie nemici noti (il cibo è il tetto dell'esercito)
                if (!Settings.BattleMode)
                {
                    if (Aggressive(t)) AIHarass(t, own, threats.Count > 0); else AIRaid(t, own, threats.Count > 0);
                    own.RemoveAll(r => _aiRaiders[t].Contains(r.Id));
                    if (own.Count == 0) return;
                }

                // 2) Obiettivo strategico
                if (_aiStrategyTimer[t] <= 0f || !TargetStillGood(t))
                {
                    _aiTarget[t] = ChooseTarget(t, own);
                    _aiStrategyTimer[t] = AiStrategyTick;
                }

                var armyCenter = Vec2.Zero;
                foreach (var r in own) armyCenter += r.Centroid;
                armyCenter = armyCenter / own.Count;
                int tg = _aiTarget[t];
                Vec2 targetPos = tg >= 0 ? new Vec2(Map.Deposits[tg].X, Map.Deposits[tg].Z)
                               : (tg == -2 ? Teams[PrimaryFoe(t)].CapitalPos : armyCenter);
                var approach = Vec2.NormalizeSafe(targetPos - armyCenter, new Vec2(1f, 0f));
                var right = SideOf(t, approach);
                // Difese statiche: nell'assalto al Municipio si abbattono prima torri e castelli che lo proteggono (entro 200 m), con
                // l'assedio; il resto dell'ondata aspetta fuori portata. Prima tutti marciavano sul Municipio sotto il loro tiro.
                SimBuilding defTarget = null;
                bool haveSiege = false;
                if (tg == -2 && !Settings.BattleMode)
                {
                    var etown = Teams[PrimaryFoe(t)].Municipio;
                    foreach (var o in own) if (GameRules.IsSiegeClass(o.Class) && o.Class != UnitClass.Balista && (!_aiWave[t] || _aiWaveSet[t].Contains(o.Id))) { haveSiege = true; break; }
                    if (haveSiege && !etown.Destroyed)
                    {
                        float dbest = float.MaxValue;
                        foreach (var eb in Buildings)
                        {
                            if (Allied(eb.Team, t) || eb.Destroyed || !eb.Complete || !IsBuildingKnown(t, eb)) continue;
                            if (eb.Kind != BuildingKind.Torre && eb.Kind != BuildingKind.Castello) continue;
                            if (Vec2.Distance(eb.Pos, etown.Pos) > 200f) continue;
                            float d = Vec2.Distance(eb.Pos, Settings.Classic(t) ? armyCenter : AssaultFrom(t, own, armyCenter));
                            if (d < dbest) { dbest = d; defTarget = eb; }
                        }
                    }
                }
                SimBuilding enemyOnTarget0 = tg >= 0 ? KnownOwner(t, tg) : null;
                if (enemyOnTarget0 != null && Allied(enemyOnTarget0.Team, t)) enemyOnTarget0 = null;

                // Ondata: finché la forza non è radunata al punto di raccolta, l'assalto non parte
                bool launch = true;
                var stage = td.CapitalPos;
                if (tg == -2 && !Settings.BattleMode)
                {
                    var toE = ToEnemy(t);
                    stage = td.CapitalPos + toE * 200f;
                    if (Map.IsBlockedAt(stage.X, stage.Y)) stage = td.CapitalPos + toE * 120f;
                    if (Map.IsBlockedAt(stage.X, stage.Y)) stage = td.CapitalPos;
                    float total = 0f, atStage = 0f;
                    foreach (var r in own) { total += r.Alive; if (Vec2.Distance(r.Centroid, stage) < 110f) atStage += r.Alive; }
                    // Colpo di grazia: con il Municipio nemico sotto il 30% si parte con il 40% delle forze (o dopo 60 s), dritti e senza corsia
                    bool dominant = DominantOver(t, own);
                    bool finish = EnemyTownFinishing(t) || dominant;
                    if (!_aiWave[t])
                    {
                        if (_aiWaitSince[t] < 0f) _aiWaitSince[t] = Time;
                        // IA aggressiva (SimMatch.Aggro.cs): si parte con meno forze radunate e si aspetta meno
                        float stFrac = Aggressive(t) ? Ag(t).StageFrac : 0.7f, stWait = Aggressive(t) ? Ag(t).StageWait : 150f;
                        if (atStage >= (finish ? 0.4f : stFrac) * total || Time - _aiWaitSince[t] > (finish ? 60f : stWait))
                        {
                            _aiWave[t] = true; _aiWaveSize[t] = total; _aiWaitSince[t] = -1f; _aiSiegeTarget[t] = 0; _aiSiegeReleased[t].Clear();
                            _aiWaveStart[t] = Time; _aiWaveHp[t] = Teams[PrimaryFoe(t)].Municipio.Hp;
                            _aiWaveSet[t].Clear();
                            float slow = float.MaxValue;
                            foreach (var r in own) { _aiWaveSet[t].Add(r.Id); if (r.St.Speed < slow) slow = r.St.Speed; }
                            _aiWaveSpeed[t] = slow;
                            if (finish) _aiLaneOn[t] = false; else ChooseLane(t, stage, total);
                        }
                    }
                    else
                    {
                        // L'ondata finisce quando i reggimenti impegnati sono ridotti sotto il 20% della forza di partenza (con il 35%
                        // due ondate che si scontravano a metà mappa tornavano entrambe indietro e la partita non finiva)
                        float committed = 0f;
                        foreach (var r in own) if (_aiWaveSet[t].Contains(r.Id)) committed += r.Alive;
                        // Rinforzi: chi arriva al punto di raccolta durante l'ondata la raggiunge invece di aspettare la prossima, ma in gruppo:
                        // si parte quando i rinforzi radunati valgono il 30% dell'ondata impegnata o dopo 90 s. Prima partivano uno alla volta
                        // e marciavano da soli verso il Municipio nemico, distrutti uno dopo l'altro (ondate sgranate su 300 m).
                        // Vale anche per il colpo di grazia: fino a dicembre 2026 lì partivano subito, e un filo continuo di reggimenti
                        // da 1–9 unità teneva impegnato in difesa l'esercito nemico senza mai raggiungere il Municipio (in una partita
                        // tracciata un Municipio è rimasto a 158 punti vita su 15.000 per 700 s fino al limite di tempo)
                        float waiting = 0f;
                        foreach (var r in own)
                            if (!_aiWaveSet[t].Contains(r.Id) && Vec2.Distance(r.Centroid, stage) < 110f) waiting += r.Alive;
                        if (waiting <= 0f) _aiReinfSince[t] = -1f;
                        else if (_aiReinfSince[t] < 0f) _aiReinfSince[t] = Time;
                        float rfFrac = Aggressive(t) ? Ag(t).ReinfFrac : 0.3f, rfWait = Aggressive(t) ? Ag(t).ReinfWait : 90f;
                        if (waiting > 0f && (waiting >= rfFrac * committed || Time - _aiReinfSince[t] > rfWait))
                        {
                            foreach (var r in own)
                                if (!_aiWaveSet[t].Contains(r.Id) && Vec2.Distance(r.Centroid, stage) < 110f)
                                { _aiWaveSet[t].Add(r.Id); _aiWaveSize[t] += r.Alive; committed += r.Alive; _aiWaveSpeed[t] = Math.Min(_aiWaveSpeed[t], r.St.Speed); }
                            _aiReinfSince[t] = -1f;
                        }
                        // Un'ondata che dopo 10 minuti non ha scalfito il Municipio nemico si chiude: ci si raduna e si riparte
                        bool stale = !dominant && Time - _aiWaveStart[t] > 600f && Teams[PrimaryFoe(t)].Municipio.Hp >= _aiWaveHp[t] - 1f / GameRules.PointScale;
                        // Scambio favorevole (rimpiazziamo più in fretta): l'ondata insiste fino al 10% invece di tornare al 20%
                        float keep = Aggressive(t) && _aiTrade[t] >= 1.3f ? 0.1f : 0.2f;
                        if (committed < keep * _aiWaveSize[t] || stale) { _aiLaneOn[t] = false; _aiWave[t] = false; _aiWaitSince[t] = -1f; _aiWaveSet[t].Clear(); }
                    }
                    launch = _aiWave[t];
                }

                // Corsia: l'ondata marcia prima al punto intermedio; è raggiunto quando il grosso dei reggimenti impegnati è entro 70 m
                if (_aiLaneOn[t] && tg == -2)
                {
                    float near = 0f, tot = 0f;
                    foreach (var r in own)
                        if (_aiWaveSet[t].Contains(r.Id)) { tot += r.Alive; if (Vec2.Distance(r.Centroid, _aiLane[t]) < 70f) near += r.Alive; }
                    if ((tot > 0f && near >= 0.5f * tot) || Time - _aiLaneSince[t] > 400f) _aiLaneOn[t] = false;
                }
                if (tg != -2) _aiLaneOn[t] = false;

                // Correzione: le macchine d'assedio si radunano davanti al bersaglio e caricano insieme, con la scorta
                var assaultFrom = armyCenter;
                Vec2 siegeRally = Vec2.Zero; bool siegeHold = false;
                if (tg == -2 && launch && !Settings.Classic(t) && !Settings.BattleMode)
                {
                    assaultFrom = AssaultFrom(t, own, armyCenter);
                    var etown2 = Teams[PrimaryFoe(t)].Municipio;
                    var tb2 = defTarget ?? (etown2.Destroyed ? null : etown2);
                    if (tb2 != null) siegeHold = SiegeGathering(t, own, tb2, assaultFrom, out siegeRally);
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
                        eot = KnownOwner(t, dep);
                        if (eot != null && Allied(eot.Team, t)) eot = null;
                    }
                    else eot = enemyOnTarget0;
                    if (tg == -2 && !Settings.BattleMode && (!launch || !_aiWaveSet[t].Contains(r.Id)))
                    {
                        int sd = lineIndex % 2 == 0 ? 1 : -1;
                        var rl = SideOf(t, Vec2.NormalizeSafe(stage - td.CapitalPos, new Vec2(1f, 0f)));
                        var st2 = stage + rl * (sd * ((lineIndex + 1) / 2) * 25f);
                        lineIndex++;
                        if (Map.IsBlockedAt(st2.X, st2.Y)) st2 = stage;
                        if (Vec2.Distance(st2, r.Anchor) > 25f && !(r.Order.Active && Vec2.Distance(r.Order.Destination, st2) < 8f))
                            r.Order = new SimOrder { Active = true, Destination = st2 };
                        continue;
                    }
                    // Marcia sulla corsia scelta (anche gli arieti): niente bersagli finché non è raggiunta
                    if (tg == -2 && _aiLaneOn[t] && launch && _aiWaveSet[t].Contains(r.Id))
                    {
                        if (!(r.Order.Active && Vec2.Distance(r.Order.Destination, _aiLane[t]) < 8f && r.Order.Target == null && r.Order.TargetBuilding == null))
                            r.Order = new SimOrder { Active = true, Destination = _aiLane[t], SpeedLimit = _aiWaveSpeed[t] };
                        continue;
                    }
                    var rApproach = Vec2.NormalizeSafe(depPos - r.Centroid, approach);
                    var rRight = SideOf(t, rApproach);

                    if (r.Class == UnitClass.Ariete && !Settings.BattleMode)
                    {
                        // Gli arieti non inseguono i soldati: durante un assedio vanno all'edificio nemico più vicino
                        bool assault = tg == -2 || (eot != null && !eot.Destroyed);
                        if (assault)
                        {
                            SimBuilding tb = eot;
                            // Assalto al Municipio: gli arieti vanno dritti al Municipio, non all'edificio più vicino. Prima si fermavano su
                            // segherie, miniere e torri lungo la strada, uno alla volta, e il Municipio non cadeva (in 84% delle partite di prova).
                            var enemyTown = Teams[PrimaryFoe(t)].Municipio;
                            if (tg == -2 && !enemyTown.Destroyed && IsBuildingKnown(t, enemyTown))
                            {
                                tb = enemyTown;
                                if (defTarget != null) tb = defTarget;
                            }
                            else if (tb == null || tg == -2)
                            {
                                float bd = float.MaxValue;
                                foreach (var eb in Buildings)
                                {
                                    if (Allied(eb.Team, t) || eb.Destroyed || !IsBuildingKnown(t, eb)) continue;
                                    float d = Vec2.Distance(eb.Pos, r.Centroid);
                                    if (d < bd) { bd = d; tb = eb; }
                                }
                            }
                            if (siegeHold && tg == -2 && tb != null && SiegeMustWait(t, r))
                            {
                                if (Vec2.Distance(r.Centroid, siegeRally) > 12f && !(r.Order.Active && r.Order.TargetBuilding == null && Vec2.Distance(r.Order.Destination, siegeRally) < 8f))
                                    r.Order = new SimOrder { Active = true, Destination = siegeRally };
                                continue;
                            }
                            if (tb != null && r.Order.TargetBuilding != tb)
                                r.Order = new SimOrder { Active = true, Destination = tb.Pos, TargetBuilding = tb, SpeedLimit = (tg == -2 && !Settings.BattleMode) ? _aiWaveSpeed[t] : 0f };
                            if (tb != null) continue;
                        }
                    }
                    else if (Settings.BattleMode)
                    {
                        // Battaglia campale: l'unico obiettivo è l'esercito nemico. Si attacca il reggimento visto più vicino; se non se ne
                        // vede nessuno si marcia verso il reggimento nemico più vicino (i due eserciti si sono visti schierati). Fino a
                        // dicembre 2026 i reggimenti in inferiorità locale marciavano sul Municipio e la cavalleria veloce lo abbatteva in
                        // 100 s pur avendo perso la battaglia (il Grifone vinceva il 98%).
                        if (enemies.Count > 0)
                        {
                            if (!(r.Order.Active && r.Order.Target != null && r.Order.Target.Alive > 0)) Attack(r, Nearest(enemies, r.Centroid));
                        }
                        else
                        {
                            var foe = NearestEnemyRegiment(t, r.Centroid);
                            if (foe != null && !(r.Order.Active && Vec2.Distance(r.Order.Destination, foe.Centroid) < 30f))
                                r.Order = new SimOrder { Active = true, Destination = foe.Centroid };
                        }
                        continue;
                    }
                    else if (enemies.Count > 0)
                    {
                        var near = Nearest(enemies, r.Centroid);
                        float d = Vec2.Distance(near.Centroid, r.Centroid);
                        if (d < 220f)
                        {
                            float ownForce = LocalForce(own, near.Centroid, 250f);
                            float enemyForce = LocalForce(enemies, near.Centroid, 250f);
                            if (ownForce >= enemyForce * EngageRatio(t))
                            {
                                if (!(r.Order.Active && (r.Order.Target != null || r.Order.TargetBuilding != null))) Attack(r, near);
                                continue;
                            }
                        }
                    }

                    if (tg == -2)
                    {
                        // Assedio del Municipio
                        var m = Teams[PrimaryFoe(t)].Municipio;
                        if (defTarget != null && !GameRules.IsSiegeClass(r.Class))
                        {
                            // Si aspetta fuori dalla portata della difesa (torre 75 m, castello 95 m, più i potenziamenti) mentre l'assedio la abbatte
                            float hold = (defTarget.Kind == BuildingKind.Castello ? 140f : 125f);
                            // Correzione: il punto d'attesa sta dalla parte da cui arrivano le macchine dell'ondata, non dalla media di tutto
                            // l'esercito (che comprende chi è ancora a casa): prima la fanteria aspettava a metà mappa e gli arieti andavano soli
                            var from = Settings.Classic(t) ? armyCenter : assaultFrom;
                            var wp = defTarget.Pos + Vec2.NormalizeSafe(from - defTarget.Pos, new Vec2(1f, 0f)) * hold;
                            if (Map.IsBlockedAt(wp.X, wp.Y)) wp = from;
                            if (Vec2.Distance(r.Centroid, wp) > 40f && !(r.Order.Active && r.Order.TargetBuilding == null && Vec2.Distance(r.Order.Destination, wp) < 15f))
                                r.Order = new SimOrder { Active = true, Destination = wp, SpeedLimit = _aiWaveSpeed[t] };
                            continue;
                        }
                        // IA aggressiva: senza macchine d'assedio nell'ondata le unità normali (4% sul Municipio) distruggono l'economia attorno
                        if (!Settings.BattleMode && !haveSiege && Aggressive(t) && !EnemyTownFinishing(t) && !GameRules.IsSiegeClass(r.Class))
                        {
                            var eco = WaveEconomyTarget(t, r.Centroid);
                            if (eco != null)
                            {
                                if (r.Order.TargetBuilding != eco) r.Order = new SimOrder { Active = true, Destination = eco.Pos, TargetBuilding = eco };
                                continue;
                            }
                        }
                        if (!m.Destroyed && r.Order.TargetBuilding != m)
                            r.Order = new SimOrder { Active = true, Destination = m.Pos, TargetBuilding = m, SpeedLimit = Settings.BattleMode ? 0f : _aiWaveSpeed[t] };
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

        static float PathLength(List<Vec2> path, Vec2 from)
        {
            float len = 0f; var cur = from;
            foreach (var p in path) { len += Vec2.Distance(cur, p); cur = p; }
            return len;
        }

        /// <summary>
        /// Sceglie la corsia dell'ondata: punti a distanze laterali diverse dalla linea tra il punto di raccolta e il Municipio nemico, scartando quelli
        /// irraggiungibili o che allungano il percorso oltre 1,7 volte. Costo: lunghezza relativa, forze nemiche note vicino al punto e, per variare,
        /// una penalità se è la stessa corsia dell'ondata precedente. Il centro (percorso diretto) è una delle scelte.
        /// </summary>
        /// <summary>Il Municipio nemico è noto e sotto il 30% dei punti vita: è il momento di chiudere la partita.</summary>
        bool EnemyTownFinishing(int team)
        {
            var enemyTown = Teams[PrimaryFoe(team)].Municipio;
            return enemyTown != null && !enemyTown.Destroyed && IsBuildingKnown(team, enemyTown) && enemyTown.Hp < 0.3f * enemyTown.MaxHp;
        }

        void ChooseLane(int t, Vec2 stage, float ownTotal)
        {
            _aiLaneOn[t] = false;
            var enemyCap = Teams[PrimaryFoe(t)].CapitalPos;
            var nav = NavFor[t];
            var direct = nav.FindPath(stage, enemyCap);
            float directLen = Math.Max(50f, PathLength(direct, stage));
            var line = Vec2.NormalizeSafe(enemyCap - stage, new Vec2(1f, 0f));
            var perp = SideOf(t, line);
            // Candidati: il percorso diretto (indice 0) e punti a frazioni 0,4 e 0,6 della linea con scarti laterali diversi
            var cands = new List<Vec2> { stage + (enemyCap - stage) * 0.5f };
            float[] fr = { 0.4f, 0.6f };
            float[] lat = { -330f, -220f, -110f, 110f, 220f, 330f };
            foreach (var f in fr) foreach (var l in lat) cands.Add(stage + (enemyCap - stage) * f + perp * l);
            int best = -1; float bestCost = float.MaxValue; Vec2 bestP = Vec2.Zero;
            for (int k = 0; k < cands.Count; k++)
            {
                var p = cands[k];
                if (Map.IsBlockedAt(p.X, p.Y)) continue;
                var a = nav.FindPath(stage, p); var b = nav.FindPath(p, enemyCap);
                if (a.Count == 0 || b.Count == 0) continue;
                if (Vec2.Distance(a[a.Count - 1], p) > 30f || Vec2.Distance(b[b.Count - 1], enemyCap) > 30f) continue;
                float len = PathLength(a, stage) + PathLength(b, p);
                float ratio = len / directLen;
                if (ratio > 2.4f) continue;
                // Costo: allungamento (poco pesante, per poter variare) e forze nemiche note vicino al punto; la corsia usata l'ultima volta costa di più
                float cost = (ratio - 1f) * 40f + IntelForce(t, p, 150f) / Math.Max(1f, ownTotal) * 80f;
                if (k == 0) cost += (_aiLastLane[t] == 0 ? 45f : 0f);
                else if (_aiLastLane[t] > 0 && Vec2.Distance(p, _aiLane[t]) < 90f) cost += 45f;
                if (cost < bestCost) { bestCost = cost; best = k; bestP = p; }
            }
            _aiLastLane[t] = best;
            if (best > 0)
            {
                _aiLaneOn[t] = true; _aiLane[t] = bestP; _aiLaneSince[t] = Time; _aiLaneCount[t]++;
            }
        }

        /// <summary>
        /// Esploratore: il reggimento più veloce gira tra la zona del Municipio nemico (a 110 m, entro la sua visione) e i giacimenti della metà avversaria.
        /// Se muore ne parte un altro dopo una pausa.
        /// </summary>
        // ───────── Esploratori ─────────
        readonly float[] _aiScoutDied = PerPlayer(-1e9f);
        readonly int[] _aiScoutSeen = new int[SimSettings.MaxPlayers];
        readonly int[] _aiScoutWp = new int[SimSettings.MaxPlayers];
        List<Vec2> _vantage;

        /// <summary>Quanti esploratori tiene l'IA: uno ai livelli facile e medio, due al difficile.</summary>
        int ScoutsWanted(int t) { return Settings.LevelOf(t) == AiLevel.Difficile ? 2 : 1; }

        /// <summary>Addestra un esploratore dal Municipio (o dalla Scuderia) quando ne mancano; dopo una perdita aspetta un po'.</summary>
        void AITrainScouts(int t, SimTeam td, int alive)
        {
            if (alive < _aiScoutSeen[t]) _aiScoutDied[t] = Time; // ne è morto uno: il prossimo parte dopo 50 s
            _aiScoutSeen[t] = alive;
            if (Time < 25f || Time - _aiScoutDied[t] < 50f) return;
            int pipe = alive + td.Pool[(int)UnitClass.Esploratore];
            foreach (var b in Buildings)
            {
                if (b.Team != t || b.Destroyed) continue;
                if (b.Training == (int)UnitClass.Esploratore) pipe++;
                foreach (var q in b.TrainQueue) if (q == UnitClass.Esploratore) pipe++;
            }
            if (pipe >= ScoutsWanted(t)) return;
            GameRules.UnitCost(td.Civ.Stats(UnitClass.Esploratore), out float f, out _, out _);
            if (td.Food < f + 50f) return;
            TryRecruit(t, UnitClass.Esploratore, 1, false, true);
        }

        /// <summary>
        /// Punti panoramici della mappa: cime praticabili che dominano i dintorni (almeno 7 m sopra la media a 80 m), ordinati
        /// dal più alto. Servono agli esploratori per vedere lontano e oltre le alture.
        /// </summary>
        List<Vec2> Vantage()
        {
            if (_vantage != null) return _vantage;
            var pts = new List<KeyValuePair<float, Vec2>>();
            for (float z = -Map.Half + 60f; z < Map.Half - 60f; z += 40f)
                for (float x = -Map.Half + 60f; x < Map.Half - 60f; x += 40f)
                {
                    if (Map.IsBlockedAt(x, z)) continue;
                    float h = Map.HeightAt(x, z), around = 0f;
                    for (int k = 0; k < 8; k++) around += Map.HeightAt(x + 80f * (float)Math.Cos(k * 0.785f), z + 80f * (float)Math.Sin(k * 0.785f));
                    float gain = h - around / 8f;
                    if (gain >= 7f) pts.Add(new KeyValuePair<float, Vec2>(gain, new Vec2(x, z)));
                }
            pts.Sort((a, b) => b.Key.CompareTo(a.Key));
            _vantage = new List<Vec2>();
            foreach (var p in pts)
            {
                bool near = false;
                foreach (var q in _vantage) if (Vec2.DistanceSq(p.Value, q) < 120f * 120f) { near = true; break; }
                if (!near && NavFor[0].ReachableAt(_reachAll ?? (_reachAll = NavFor[0].Reachable(Teams[0].CapitalPos)), p.Value.X, p.Value.Y)) _vantage.Add(p.Value);
            }
            return _vantage;
        }
        bool[] _reachAll;

        /// <summary>
        /// Guida gli esploratori: il primo gira tra la base nemica, i suoi giacimenti e i punti panoramici; il secondo si mette sul
        /// punto panoramico più vicino all'esercito o al suo obiettivo, o gli cavalca davanti. Se un nemico si avvicina, scappano.
        /// </summary>
        void AIScouts(int t, List<SimRegiment> scouts, List<SimRegiment> own)
        {
            if (scouts.Count == 0) return;
            var td = Teams[t];
            var enemies = _visibleEnemies[t];
            for (int k = 0; k < scouts.Count; k++)
            {
                var sc = scouts[k];
                // Fuga: nemico combattente vicino
                SimRegiment threat = null; float td2 = 75f * 75f;
                foreach (var e in enemies)
                {
                    if (e.Alive <= 0 || GameRules.IsNonCombat(e.Class)) continue;
                    float d2 = Vec2.DistanceSq(e.Centroid, sc.Centroid);
                    if (d2 < td2) { td2 = d2; threat = e; }
                }
                if (threat != null)
                {
                    var away = Vec2.NormalizeSafe(sc.Centroid - threat.Centroid, Vec2.NormalizeSafe(td.CapitalPos - sc.Centroid, new Vec2(1f, 0f)));
                    var home = Vec2.NormalizeSafe(td.CapitalPos - sc.Centroid, away);
                    var dest = NavFor[t].FreePoint(sc.Centroid + Vec2.NormalizeSafe(away + home, home) * 140f);
                    sc.Order = new SimOrder { Active = true, Destination = dest };
                    continue;
                }
                Vec2 wp;
                if (k == 1 && own.Count > 0)
                {
                    // Vedetta dell'esercito: punto panoramico vicino all'esercito, altrimenti 70 m davanti a lui verso il nemico
                    var c = Vec2.Zero; foreach (var r in own) c += r.Centroid; c = c / own.Count;
                    var toE = Vec2.NormalizeSafe(Teams[PrimaryFoe(t)].CapitalPos - c, new Vec2(1f, 0f));
                    wp = NavFor[t].FreePoint(c + toE * 70f);
                    float best = 200f * 200f;
                    foreach (var v in Vantage())
                    {
                        float d2 = Vec2.DistanceSq(v, c + toE * 60f);
                        if (d2 < best) { best = d2; wp = v; }
                    }
                }
                else
                {
                    var wl = ScoutRoute(t);
                    int idx = _aiScoutWp[t] % wl.Count;
                    wp = wl[idx];
                    if (Vec2.Distance(sc.Centroid, wp) < 30f || (!sc.Order.Active && sc.Mode == RegimentMode.Fermo && Vec2.Distance(sc.Centroid, wp) < 80f)) { _aiScoutWp[t]++; wp = wl[_aiScoutWp[t] % wl.Count]; }
                }
                if (!sc.Order.Active || Vec2.Distance(sc.Order.Destination, wp) > 5f)
                    sc.Order = new SimOrder { Active = true, Destination = wp };
            }
        }

        /// <summary>Giro dell'esploratore: davanti alla base nemica, i giacimenti dalla sua parte, i punti panoramici.</summary>
        List<Vec2> ScoutRoute(int t)
        {
            if (_aiScoutPts[t] != null) return _aiScoutPts[t];
            var pts = new List<Vec2>();
            var ec = Teams[PrimaryFoe(t)].CapitalPos;
            var toUs = Vec2.NormalizeSafe(Teams[t].CapitalPos - ec, new Vec2(-1f, 0f));
            var p0 = NavFor[t].FreePoint(ec + toUs * 120f);
            var vant = Vantage();
            var near = new List<KeyValuePair<float, Vec2>>();
            float side = Math.Sign(ec.X);
            foreach (var d in Map.Deposits)
            {
                if (Math.Sign(d.X) != side) continue;
                var dp = new Vec2(d.X, d.Z);
                near.Add(new KeyValuePair<float, Vec2>(Vec2.Distance(dp, ec), NavFor[t].FreePoint(dp + toUs * 20f)));
            }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            if (vant.Count > 0) pts.Add(vant[0]);
            pts.Add(p0);
            for (int i = 0; i < near.Count && i < 6; i++)
            {
                pts.Add(near[i].Value);
                if (i % 2 == 1 && vant.Count > 1 + i / 2) pts.Add(vant[1 + i / 2]);
            }
            pts.Add(p0);
            _aiScoutPts[t] = pts;
            return pts;
        }

        void AIScout(int t, List<SimRegiment> own)
        {
            // Con un esploratore vero non si stacca un reggimento dall'esercito
            foreach (var r in Regiments) if (r.Team == t && r.Alive > 0 && r.Class == UnitClass.Esploratore) { _aiScout[t] = -1; return; }
            SimRegiment scout = null;
            if (_aiScout[t] >= 0)
            {
                foreach (var r in own) if (r.Id == _aiScout[t]) { scout = r; break; }
                if (scout == null) { _aiScout[t] = -1; _aiScoutLost[t] = Time; }
            }
            if (scout == null && Time > 90f && own.Count >= 3 && Time - _aiScoutLost[t] > 45f)
            {
                float best = 0f;
                foreach (var r in own)
                {
                    if (GameRules.IsSiegeClass(r.Class) || r.Mode == RegimentMode.Combattimento) continue;
                    if (r.St.Speed > best) { best = r.St.Speed; scout = r; }
                }
                if (scout != null) { _aiScout[t] = scout.Id; _aiScoutIdx[t] = 0; }
            }
            if (scout == null) return;
            own.Remove(scout);
            if (_aiScoutPts[t] == null)
            {
                var pts = new List<Vec2>();
                var ec = Teams[PrimaryFoe(t)].CapitalPos;
                var toUs = Vec2.NormalizeSafe(Teams[t].CapitalPos - ec, new Vec2(-1f, 0f));
                var p0 = ec + toUs * 110f;
                if (Map.IsBlockedAt(p0.X, p0.Y)) p0 = ec + toUs * 150f;
                pts.Add(p0);
                var near = new List<KeyValuePair<float, Vec2>>();
                float side = Math.Sign(Teams[PrimaryFoe(t)].CapitalPos.X);
                foreach (var d in Map.Deposits)
                {
                    if (Math.Sign(d.X) != side) continue;
                    var dp = new Vec2(d.X, d.Z);
                    var q = dp + toUs * 20f;
                    near.Add(new KeyValuePair<float, Vec2>(Vec2.Distance(dp, ec), Map.IsBlockedAt(q.X, q.Y) ? dp : q));
                }
                near.Sort((a, b) => a.Key.CompareTo(b.Key));
                for (int i = 0; i < near.Count && i < 7; i++) { pts.Add(near[i].Value); if (i % 2 == 1) pts.Add(p0); }
                _aiScoutPts[t] = pts;
            }
            var wl = _aiScoutPts[t];
            var wp = wl[_aiScoutIdx[t] % wl.Count];
            if (Vec2.Distance(scout.Centroid, wp) < 35f) { _aiScoutIdx[t]++; wp = wl[_aiScoutIdx[t] % wl.Count]; }
            if (!scout.Order.Active || Vec2.Distance(scout.Order.Destination, wp) > 5f)
                scout.Order = new SimOrder { Active = true, Destination = wp };
        }

        bool TargetStillGood(int t)
        {
            int tg = _aiTarget[t];
            if (tg == -1) return false;
            if (tg == -2) return true;
            var owner = DepositOwner[tg];
            // Giacimento già nostro (completato o in costruzione): da cambiare
            return owner == null || !Allied(owner.Team, t);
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

        readonly HashSet<ushort>[] _aiRaiders = PerPlayerNew<HashSet<ushort>>();

        /// <summary>Squadre d'incursione: Media 1, Difficile 2 reggimenti veloci (fanteria leggera, cavalleria) contro granai e fattorie nemici noti.</summary>
        void AIRaid(int team, List<SimRegiment> own, bool underThreat)
        {
            var set = _aiRaiders[team];
            int max = Settings.LevelOf(team) == AiLevel.Difficile ? 2 : (Settings.LevelOf(team) == AiLevel.Media ? 1 : 0);
            set.RemoveWhere(id => !own.Exists(r => r.Id == id));
            if (underThreat) { set.Clear(); return; }
            if (max == 0 || Time < 240f) return;
            // Nuovi incursori: i reggimenti veloci non d'assedio più grandi (non in combattimento) finché c'è posto
            while (set.Count < max)
            {
                SimRegiment pick = null;
                foreach (var r in own)
                {
                    if (set.Contains(r.Id) || r.Mode == RegimentMode.Combattimento || GameRules.IsSiegeClass(r.Class) || r.St.Speed < 3.9f || r.Alive * GameRules.SoldierScale < 60) continue;
                    if (pick == null || r.Alive > pick.Alive) pick = r;
                }
                if (pick == null) break;
                set.Add(pick.Id);
            }
            foreach (var r in own)
            {
                if (!set.Contains(r.Id)) continue;
                if (r.Order.TargetBuilding != null && !r.Order.TargetBuilding.Destroyed) continue;
                SimBuilding best = null; float bestScore = float.MinValue;
                foreach (var b in Buildings)
                {
                    if (Allied(b.Team, team) || b.Destroyed || !IsBuildingKnown(team, b)) continue;
                    if (b.Kind != BuildingKind.Granaio && b.Kind != BuildingKind.Fattoria) continue;
                    float guard = IntelForce(team, b.Pos, 150f);
                    if (guard > r.Alive * 1.2f) continue;
                    float score = (b.Kind == BuildingKind.Granaio ? 3f : 1f) - Vec2.Distance(b.Pos, r.Centroid) / 300f - guard / Math.Max(1f, r.Alive);
                    if (score > bestScore) { bestScore = score; best = b; }
                }
                if (best == null) { set.Remove(r.Id); continue; }
                r.Order = new SimOrder { Active = true, Destination = best.Pos, TargetBuilding = best };
            }
        }

        /// <summary>Reggimento nemico vivo più vicino, visto o no (battaglia campale: i due eserciti si vedono schierati).</summary>
        SimRegiment NearestEnemyRegiment(int team, Vec2 p)
        {
            SimRegiment best = null;
            float bd = float.MaxValue;
            foreach (var e in Regiments)
            {
                if (Allied(e.Team, team) || e.Alive <= 0) continue;
                float d = Vec2.Distance(e.Centroid, p);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        static void Attack(SimRegiment who, SimRegiment target)
        {
            who.Order = new SimOrder { Active = true, Destination = target.Centroid, Target = target };
        }

        /// <summary>
        /// Giacimento da prendere (libero o con estrattore nemico) oppure il Municipio nemico quando l'esercito è in superiorità.
        /// In battaglia campale l'unico obiettivo è il Municipio nemico.
        /// </summary>
        int ChooseTarget(int team, List<SimRegiment> own)
        {
            if (Settings.BattleMode) return -2;
            var center = Vec2.Zero;
            float ownTotal = 0f, enemyTotal = 0f;
            foreach (var r in own) { center += r.Centroid; ownTotal += r.Alive; }
            enemyTotal = IntelForce(team, Vec2.Zero, 0f); // solo ciò che si è visto e non è scaduto
            center = center / Math.Max(1, own.Count);

            // La soglia di superiorità cala col tempo: dopo PressureStart l'IA si accontenta di forze pari (fino a 0,9×) e prova l'assedio
            var ai = _ai[team];
            float relax = Math.Min(1f, Math.Max(0f, (Time - ai.PressureStart) / AiPressureRamp));
            // IA aggressiva (SimMatch.Aggro.cs): superiorità di partenza minore e rampa dimezzata
            bool aggro = Aggressive(team);
            float assault0 = aggro ? Ag(team).Assault : ai.Assault;
            if (aggro) relax = Math.Min(1f, Math.Max(0f, (Time - ai.PressureStart) / (AiPressureRamp * 0.5f)));
            float need = (assault0 - relax * (assault0 - (aggro ? 0.8f : 0.9f))) * _aiAssaultMul[team];
            // Senza limite di tempo la partita deve finire: dopo la fase di pressione la soglia continua a calare (fino a 0,1×) e anche la forza minima
            float late = Math.Min(1f, Math.Max(0f, (Time - ai.PressureStart - AiPressureRamp) / AiPressureRamp));
            need -= late * 0.5f;
            float minForce = ai.AssaultMin / GameRules.SoldierScale * (1f - 0.5f * late);
            // Un Municipio fortificato (torri e castello visti) chiede una superiorità maggiore: attaccarlo alla pari logora l'attaccante
            float fort = 0f;
            foreach (var kb in Buildings)
                if (!Allied(kb.Team, team) && !kb.Destroyed && kb.Complete && IsBuildingKnown(team, kb) && Vec2.Distance(kb.Pos, Teams[PrimaryFoe(team)].CapitalPos) < 150f)
                    fort += kb.Kind == BuildingKind.Castello ? 0.5f : (kb.Kind == BuildingKind.Torre ? 0.1f : 0f);
            need += fort;
            // Scambio di unità (SimMatch.Aggro.cs): chi rimpiazza le perdite più in fretta attacca anche alla pari, per consumare
            // l'esercito nemico; chi le rimpiazza più lentamente chiede un po' più di superiorità
            if (aggro && !Settings.BattleMode) need = Math.Max(Math.Min(need, 0.5f), need / Math.Max(0.8f, Math.Min(1.6f, _aiTrade[team])));
            // Colpo di grazia: un Municipio nemico visto sotto il 30% dei punti vita si attacca anche in leggera inferiorità
            // (prima un Municipio a 200 punti vita su 20.000 restava in piedi per 10 minuti mentre l'esercito si radunava)
            bool finishing = EnemyTownFinishing(team);
            if (finishing) { need = Math.Min(need, 0.6f); minForce *= 0.5f; }
            // L'assalto al Municipio parte solo dal tier 2 (o a partita molto avanzata): prima si costruisce l'esercito vero
            bool ready = Teams[team].Tier >= 2 || Time > ai.PressureStart + (aggro ? Ag(team).NoTierDelay : 600f);
            // Tregua per i principianti: Facile non assalta il Municipio prima di Grace secondi (contro un giocatore fermo il primo
            // assalto arrivava in mediana a 19 minuti ma a volte già a 11,7)
            if (Time < ai.Grace) ready = false;
            // Senza informazioni recenti sul Municipio nemico non si attacca alla cieca (salvo a partita molto lunga)
            bool intelOk = CapitalIntelAge(team) <= ai.IntelFresh || late > 0f || finishing;
            bool assault = ready && intelOk && ownTotal >= need * enemyTotal && ownTotal >= minForce;

            var ranked = _aiRanked[team];
            ranked.Clear();
            var scored = new List<KeyValuePair<float, int>>();
            // Il legno serve a tutto (edifici, evoluzioni, molte unità): con meno segherie che miniere i giacimenti di legno valgono di più
            int saws = 0, mines = 0;
            foreach (var ob in Buildings)
                if (ob.Team == team && !ob.Destroyed) { if (ob.Kind == BuildingKind.Segheria) saws++; else if (ob.Kind == BuildingKind.Miniera) mines++; }
            float woodBonus = saws < mines || saws == 0 ? 1f : 0f;
            var nd = _needs[team];
            if (nd.Wood) woodBonus += 1.5f;
            float goldBonus = nd.Gold ? 1.5f : 0f;
            for (int i = 0; i < Map.Deposits.Length; i++)
            {
                var d = Map.Deposits[i];
                var owner = KnownOwner(team, i);
                if (owner != null && Allied(owner.Team, team)) continue;
                var p = new Vec2(d.X, d.Z);
                float value = d.Kind == DepositKind.Oro ? 3f + goldBonus : 2.5f + woodBonus;
                if (owner != null) value += _ai[team].RaidBonus;
                float dist = Vec2.Distance(p, center);
                float enemyNear = IntelForce(team, p, 200f);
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
            const int FP = (int)UnitClass.FanteriaPesante, P = (int)UnitClass.Picchieri, A = (int)UnitClass.Arcieri, CP = (int)UnitClass.CavalleriaPesante;
            const int R = (int)UnitClass.Ariete, M = (int)UnitClass.Mangano, B = (int)UnitClass.Balista;
            const int FL = (int)UnitClass.FanteriaLeggera, BA = (int)UnitClass.Balestrieri, CL = (int)UnitClass.CavalleriaLeggera, MA = (int)UnitClass.ArcieriACavallo;
            m[FP, BA] = 2.0f; m[FP, M] = 1.0f; m[FP, A] = 0.3f;                       // fanteria pesante: balestrieri e pietre
            m[FL, A] = 1.0f; m[FL, CL] = 0.8f; m[FL, M] = 0.8f; m[FL, FP] = 0.3f;     // fanteria leggera: tiratori, cavalleria leggera, pietre
            m[P, A] = 1.2f; m[P, M] = 1.0f; m[P, BA] = 0.6f; m[P, FP] = 0.4f;         // picchieri: tiro e pietre
            m[A, CL] = 1.5f; m[A, MA] = 1.0f; m[A, CP] = 0.8f; m[A, FL] = 0.5f;       // arcieri: cavalleria veloce
            m[BA, CL] = 1.5f; m[BA, MA] = 1.0f; m[BA, CP] = 0.8f;                     // balestrieri: cavalleria
            m[CP, P] = 2.0f; m[CP, BA] = 1.2f; m[CP, A] = 0.3f;                       // cavalleria pesante: picchieri e balestrieri
            m[CL, P] = 1.5f; m[CL, BA] = 0.8f; m[CL, A] = 0.5f;                       // cavalleria leggera: picchieri e tiro
            m[MA, CL] = 1.5f; m[MA, P] = 1.0f; m[MA, CP] = 0.8f;                      // arcieri a cavallo: cavalleria e picchieri
            m[R, B] = 1.5f; m[R, CL] = 1.2f; m[R, FL] = 1.0f; m[R, CP] = 0.8f;        // arieti: baliste, cavalleria leggera e fanteria leggera
            m[M, CL] = 2.0f; m[M, CP] = 1.0f; m[M, B] = 1.5f;                         // mangani: cavalleria e baliste
            m[B, CL] = 1.5f; m[B, FL] = 0.8f; m[B, CP] = 0.6f;                        // baliste: chi le raggiunge in fretta
            return m;
        }

        static readonly float[] RoleTarget = { 0.40f, 0.30f, 0.20f, 0.10f };
        /// <summary>Ruolo in battaglia: 0 fronte, 1 tiratori, 2 cavalleria, 3 assedio.</summary>
        static int RoleOf(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.Arcieri: case UnitClass.Balestrieri: return 1;
                case UnitClass.CavalleriaPesante: case UnitClass.CavalleriaLeggera: case UnitClass.ArcieriACavallo: return 2;
                case UnitClass.Ariete: case UnitClass.Mangano: case UnitClass.Balista: return 3;
                default: return 0;
            }
        }

        /// <summary>Adatta i pesi di composizione alla composizione dell'esercito nemico e alle sue fortificazioni.</summary>
        void AdaptWeights(int team, float[] w)
        {
            float adapt = _ai[team].Adapt;
            var share = new float[UnitClasses.Count];
            float tot = 0f;
            foreach (var kv in _intel[team])
            {
                share[(int)kv.Value.Class] += kv.Value.Alive; tot += kv.Value.Alive;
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
            // Completa ciò che già possiede: quote obiettivo per ruolo (fronte, tiratori, cavalleria, assedio) e potenziamenti già ricercati
            var ownRole = new float[4];
            float ownTot = 0f;
            foreach (var r in Regiments)
            {
                if (r.Team != team || r.Alive <= 0) continue;
                ownRole[RoleOf(r.Class == UnitClass.Speciale ? r.Archetype : r.Class)] += r.Alive; ownTot += r.Alive;
            }
            if (ownTot > 0f)
            {
                var civ = Teams[team].Civ;
                for (int c = 0; c < UnitClasses.Count; c++)
                {
                    int role = RoleOf((UnitClass)c);
                    float target = RoleTarget[role];
                    float f = 1f + 0.8f * (target - ownRole[role] / ownTot) / target;
                    w[c] *= Math.Min(1.8f, Math.Max(0.35f, f));
                    if (role != 3)
                    {
                        var st = civ.Stats((UnitClass)c);
                        var tm = Teams[team];
                        w[c] *= 1f + 0.06f * (tm.Upgrade[st.RangedDamage > 0f ? 1 : 0] + tm.Upgrade[GameRules.ArmorLineOf((UnitClass)c, st.Archetype)]);
                    }
                }
            }
            // Più la partita si allunga, più l'IA punta sull'assedio per chiudere
            float siegeLate = 1f + Math.Min(4f, Math.Max(0f, (Time - 1200f) / 400f));
            w[(int)UnitClass.Ariete] *= siegeLate;
            w[(int)UnitClass.Mangano] *= siegeLate;
            int forts = 0;
            foreach (var b in Buildings)
                if (!Allied(b.Team, team) && !b.Destroyed && b.Complete && IsBuildingKnown(team, b) && (b.Kind == BuildingKind.Torre || b.Kind == BuildingKind.Castello || b.Kind == BuildingKind.Muro)) forts++;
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
            // (IA precedente; quella nuova si espande da sé, vedi SimMatch.Expand.cs)
            AIExpand(team, td);
            for (int i = 0; i < Map.Deposits.Length && Settings.Classic(team); i++)
            {
                if (DepositOwner[i] != null) continue;
                var d = Map.Deposits[i];
                var kind = d.Kind == DepositKind.Legno ? BuildingKind.Segheria : BuildingKind.Miniera;
                if (_aiSaving[team] && kind == BuildingKind.Miniera) continue;
                GameRules.BuildingCost(kind, out float wood, out float secs);
                if (td.Wood < wood) continue;
                int soldiers = 0;
                foreach (var r in own)
                    if (Vec2.Distance(r.Centroid, new Vec2(d.X, d.Z)) <= GameRules.BuilderRadius - 5f) soldiers += r.Alive;
                if (soldiers < GameRules.BuilderMinSoldiers) continue;
                if (TryPlace(team, kind, new Vec2(d.X, d.Z)) != null) break;
            }

            var needs = _needs[team];
            if (!needs.Frugal) AIFortify(team, td);

            // Miglioramenti degli estrattori: costosi, ma danno vantaggio duraturo; prima i più vicini al Municipio e di livello più basso
            if (!Settings.Classic(team)) AIUpgradeExtractors(team, td);
            else if (_ai[team].UpgradeMax >= 2 && !_aiSaving[team] && !_aiBoActive[team] && !needs.Frugal)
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

            // Fabbro e potenziamenti: un Fabbro al tier 2, poi la linea più utile per l'esercito attuale
            if (_ai[team].ResearchMax >= 1 && !_aiSaving[team] && !_aiBoActive[team] && td.Tier >= GameRules.BuildingTier(BuildingKind.Fabbro))
            {
                bool hasSmithBuilding = false;
                foreach (var b in Buildings)
                    if (b.Team == team && b.Kind == BuildingKind.Fabbro && !b.Destroyed) { hasSmithBuilding = true; break; }
                if (!hasSmithBuilding)
                {
                    if (td.Wood >= 150f + 200f && td.Gold >= 50f + 200f)
                    {
                        var toE = ToEnemy(team);
                        PlaceNear(team, BuildingKind.Fabbro, td.CapitalPos - toE * 40f, 0f, 40f, -toE);
                    }
                }
                else if (td.ResearchLine < 0)
                {
                    var weight = new float[GameRules.UpgradeLines];
                    foreach (var r in own)
                    {
                        float w = r.Alive;
                        var cls = r.Class == UnitClass.Speciale ? r.Archetype : r.Class;
                        if (GameRules.IsSiegeClass(cls)) continue;
                        weight[r.St.RangedDamage > 0f ? 1 : 0] += w;
                        weight[GameRules.ArmorLineOf(r.Class, r.Archetype)] += w * 0.8f;
                    }
                    int bestLine = -1; float bestScore = 0f;
                    for (int ln = 0; ln < GameRules.UpgradeLines; ln++)
                    {
                        int to = td.Upgrade[ln] + 1;
                        if (to > _ai[team].ResearchMax || td.Tier < to + 1) continue;
                        GameRules.UpgradeCost(to, out float rw, out float rg, out float rs);
                        if (td.Wood < rw + 150f || td.Gold < rg + 150f) continue;
                        float sc = weight[ln] / (1f + td.Upgrade[ln] * 2f);
                        if (sc > bestScore) { bestScore = sc; bestLine = ln; }
                    }
                    if (bestLine >= 0) TryResearch(team, bestLine);
                }
            }

            // Università: le tecnologie maggiori sono il modo di spendere legno e oro in avanzo (non consumano cibo)
            if (_ai[team].ResearchMax >= 2 && !_aiSaving[team] && !_aiBoActive[team] && td.Tier >= GameRules.BuildingTier(BuildingKind.Universita))
            {
                bool hasUni = false, uniBuilding = false;
                foreach (var b in Buildings) if (b.Team == team && b.Kind == BuildingKind.Universita && !b.Destroyed) { if (b.Complete) hasUni = true; else uniBuilding = true; }
                GameRules.BuildingCostFull(BuildingKind.Universita, out float uw, out float ug, out float us);
                if (!hasUni && !uniBuilding && td.Wood >= uw + 100f && td.Gold >= ug + 50f)
                {
                    var toU = ToEnemy(team);
                    PlaceNear(team, BuildingKind.Universita, td.CapitalPos - toU * 60f, 0f, 45f, -toU);
                }
                else if (hasUni && !IsResearchingAt(team, BuildingKind.Universita))
                {
                    // Ordine: ingegneria d'assedio (chiude le partite), balistica, muratura, torri, argano, architettura
                    foreach (int tech in AiTechOrder)
                    {
                        if (td.Techs[tech] || td.TechRunning[tech]) continue;
                        if (td.Tier < GameRules.TechTier(tech)) continue;
                        int req = GameRules.TechRequires(tech);
                        if (req >= 0 && !td.Techs[req]) continue;
                        GameRules.TechCost(tech, out float tw, out float tg, out float ts);
                        if (td.Wood >= tw + 50f && td.Gold >= tg) TryResearchTech(team, tech);
                        break;
                    }
                }
            }

            if (_ai[team].ResearchMax >= 1 && !_aiSaving[team] && !_aiBoActive[team]) AIResearchBuildingTechs(team, td);

            if (_ai[team].BarracksMax > 0 && !_aiSaving[team]) AIExpandProduction(team, td);

            // Fattorie
            int farms = 0, building = 0;
            foreach (var b in Buildings)
                if (b.Team == team && b.Kind == BuildingKind.Fattoria) { farms++; if (!b.Complete) building++; }
            // Il cibo è il tetto dell'esercito: finché il magazzino non è abbondante e le fattorie sono sotto l'obiettivo se ne costruiscono altre.
            // Con legno fermo e cibo scarso l'obiettivo raddoppia (il legno in avanzo diventa cibo, cioè esercito)
            int farmTarget = _ai[team].FarmTarget;
            // Correzione: il cibo è il tetto dell'esercito e una fattoria (60 legno, 1 cibo/s) è l'investimento migliore: l'obiettivo cresce col tier
            if (!Settings.Classic(team)) farmTarget = Math.Min(GameRules.MaxFarms, farmTarget + 5 * (td.Tier - 1));
            if (td.Wood - td.ReserveWood > 350f && td.Food < 800f) farmTarget *= 3;
            // Bisogno di cibo: le fattorie passano avanti a tutto (anche alla riserva del build order) e se ne costruiscono più in parallelo
            if (needs.Food) farmTarget = Math.Max(farmTarget, GameRules.MaxFarms);
            float farmReserve = needs.Food ? 0f : td.ReserveWood;
            if (farms < farmTarget && td.Food < 1200f && td.Wood >= GameRules.FarmCostWood + farmReserve && building < (needs.Food ? 3 : 2))
                PlaceFarm(team, td);
        }

        /// <summary>
        /// Capacità produttiva: se tutti gli edifici di produzione lavorano e le risorse si accumulano, se ne costruisce un altro,
        /// del tipo che addestra la classe più richiesta dalla composizione (al più 1 + BarracksMax per tipo).
        /// </summary>
        void AIExpandProduction(int team, SimTeam td)
        {
            int idle = 0;
            foreach (var b in Buildings)
            {
                if (b.Team != team || b.Destroyed || !GameRules.IsTrainingBuilding(b.Kind)) continue;
                if (!b.Complete) return; // uno alla volta
                if (b.Training < 0 && b.TrainQueue.Count == 0) idle++;
            }
            if (idle > 0) return;
            float spare = Math.Max(0f, td.Food - td.ReserveFood) + Math.Max(0f, td.Wood - td.ReserveWood) + Math.Max(0f, td.Gold - td.ReserveGold);
            if (spare < 900f) return;
            var civ = td.Civ;
            var counts = new float[UnitClasses.Count];
            float total = 0f, wsum = 0f;
            for (int c = 0; c < UnitClasses.Count; c++) { counts[c] = ClassPipeline(team, (UnitClass)c); total += counts[c]; }
            for (int c = 0; c < UnitClasses.Count; c++) if (civ.Stats((UnitClass)c).Tier <= td.Tier) wsum += civ.AiComposition[c];
            if (wsum <= 0f) return;
            var kindNeed = new float[32];
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                if (civ.Stats((UnitClass)c).Tier > td.Tier) continue;
                var k = GameRules.ProducerOf((UnitClass)c);
                if (k == BuildingKind.Castello) continue; // il Castello segue le fortificazioni
                if (k == BuildingKind.Municipio) k = BuildingKind.Caserma;
                kindNeed[(int)k] += Math.Max(0f, civ.AiComposition[c] / wsum * (total + 1f) - counts[c]) + civ.AiComposition[c] / wsum;
            }
            int bestK = -1; float bestNeed = 0f;
            for (int k = 0; k < kindNeed.Length; k++)
            {
                if (kindNeed[k] <= bestNeed) continue;
                var kind = (BuildingKind)k;
                if (td.Tier < GameRules.BuildingTier(kind)) continue;
                int have = 0;
                foreach (var b in Buildings) if (b.Team == team && b.Kind == kind && !b.Destroyed) have++;
                if (have >= 1 + _ai[team].BarracksMax) continue;
                bestNeed = kindNeed[k]; bestK = k;
            }
            if (bestK < 0) return;
            var bk = (BuildingKind)bestK;
            GameRules.BuildingCostFull(bk, out float w, out float g, out _);
            if (td.Wood < w + td.ReserveWood + 100f || td.Gold < g + td.ReserveGold) return;
            int n = 0;
            foreach (var b in Buildings) if (b.Team == team && GameRules.IsTrainingBuilding(b.Kind) && !b.Destroyed) n++;
            var toB = ToEnemy(team);
            PlaceNear(team, bk, td.CapitalPos + toB * 30f + SideOf(team, toB) * ((n % 2 == 0 ? 1f : -1f) * (40f + 12f * (n / 2))), 0f, 45f, toB);
        }

        /// <summary>Una fattoria vicino a un granaio con un posto libero; se non ce n'è, prima un granaio nuovo (Municipio e granai sono i centri del cibo).</summary>
        bool PlaceFarm(int team, SimTeam td)
        {
            var toEnemy = ToEnemy(team);
            float baseAngle = (float)Math.Atan2(-toEnemy.Y, -toEnemy.X); // lontano dal nemico
            var centers = new List<SimBuilding>();
            foreach (var g in Buildings) if (g.Team == team && IsGranaryBuilding(g)) centers.Add(g);
            foreach (var g in centers)
            {
                if (FarmsInReach(team, g) >= GameRules.GranaryCapacity) continue;
                // Posti della griglia attorno al granaio, prima quelli lontani dal nemico
                var slots = new List<Vec2>(FarmSlotsOf(g.Kind, g.Pos));
                slots.Sort((x, y) => Vec2.Dot(x - g.Pos, toEnemy).CompareTo(Vec2.Dot(y - g.Pos, toEnemy)));
                foreach (var p in slots)
                    if (!FarmSlotTaken(p) && TryPlace(team, BuildingKind.Fattoria, p) != null) return true;
            }
            // Nessun posto libero: serve un granaio nuovo, abbastanza vicino al Municipio da essere servito senza truppe
            foreach (var g in Buildings) if (g.Team == team && g.Kind == BuildingKind.Granaio && !g.Destroyed && !g.Complete) return false;
            GameRules.BuildingCostFull(BuildingKind.Granaio, out float gw, out float gg, out float gs);
            if (td.Wood < gw + GameRules.FarmCostWood) return false;
            Vec2 bestPos = Vec2.Zero; float bestScore = float.MinValue; bool found = false;
            for (int k = 0; k < 16; k++)
            {
                float ang = baseAngle + ((k % 2 == 0 ? 1 : -1) * ((k + 1) / 2)) * 0.45f * Hand(team);
                for (float rad = 70f; rad <= 100f; rad += 15f)
                {
                    var p = td.CapitalPos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * rad;
                    if (!CanPlace(team, BuildingKind.Granaio, p, out _)) continue;
                    // Meglio dove tiene d'occhio i giacimenti della propria metà e lontano dal nemico
                    float near = 400f;
                    for (int i = 0; i < Map.Deposits.Length; i++)
                    {
                        var d = Map.Deposits[i];
                        float dd = Vec2.Distance(new Vec2(d.X, d.Z), p);
                        if (dd < near && Vec2.Distance(new Vec2(d.X, d.Z), td.CapitalPos) < Vec2.Distance(new Vec2(d.X, d.Z), Teams[PrimaryFoe(team)].CapitalPos)) near = dd;
                    }
                    float score = -near + 0.2f * Vec2.Distance(p, Teams[PrimaryFoe(team)].CapitalPos);
                    if (score > bestScore) { bestScore = score; bestPos = p; found = true; }
                }
            }
            return found && TryPlace(team, BuildingKind.Granaio, bestPos) != null;
        }

        /// <summary>Posizione valida più vicina a <paramref name="center"/> (anelli da minR a maxR); piazza l'edificio se trova posto e risorse.</summary>
        SimBuilding PlaceNear(int team, BuildingKind kind, Vec2 center, float minR, float maxR, Vec2 toward)
        {
            float baseAngle = (float)Math.Atan2(toward.Y, toward.X);
            for (float rad = minR; rad <= maxR; rad += 8f)
                for (int k = 0; k < 16; k++)
                {
                    float ang = baseAngle + ((k % 2 == 0 ? 1 : -1) * ((k + 1) / 2)) * 0.4f * Hand(team);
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
            if (_aiBoActive[team]) return;
            int towers = 0, castles = 0;
            foreach (var b in Buildings)
            {
                if (b.Team != team) continue;
                if (b.Kind == BuildingKind.Torre) towers++;
                else if (b.Kind == BuildingKind.Castello) castles++;
            }
            var toEnemy = ToEnemy(team);
            const float reserve = 150f;

            // Torri di avvistamento: dove un proprio reggimento sosta fuori dalla visione di ogni edificio proprio, una torre dà visione stabile
            // sul territorio (120 m) anche quando l'esercito se ne va. Si preferisce l'altura. Il cantiere avanza grazie al reggimento presente.
            if (ai.VisionTowers + _aiVisionExtra[team] > 0 && td.Tier >= 2 && towers < ai.TowerMax + ai.VisionTowers + _aiVisionExtra[team] && td.Wood >= 120f + 60f && td.Gold >= 40f + 40f)
            {
                SimRegiment spot = null; float spotScore = float.MinValue;
                foreach (var r in Regiments)
                {
                    if (r.Team != team || r.Forming || r.Alive < GameRules.BuilderMinSoldiers || r.Mode == RegimentMode.Combattimento || GameRules.IsSiegeClass(r.Class)) continue;
                    if (Vec2.Distance(r.Centroid, td.CapitalPos) < 120f) continue;
                    float nearest = float.MaxValue;
                    foreach (var vb in Buildings)
                        if (vb.Team == team && !vb.Destroyed && vb.Kind != BuildingKind.Muro && vb.Kind != BuildingKind.Fattoria)
                            nearest = Math.Min(nearest, Vec2.Distance(vb.Pos, r.Centroid) - VisionOfBuilding(vb.Kind));
                    if (nearest < 30f) continue; // già coperto
                    float sc = Map.HeightAt(r.Centroid.X, r.Centroid.Y) * 0.05f + nearest * 0.01f;
                    if (sc > spotScore) { spotScore = sc; spot = r; }
                }
                if (spot != null && PlaceNear(team, BuildingKind.Torre, spot.Centroid, 0f, 30f, toEnemy) != null) return;
            }

            if (_aiSaving[team]) return;


            // Al tier dell'unità unica il primo castello ha la precedenza: è l'unico edificio che la addestra
            float castleReserve = castles == 0 && td.Tier >= td.Civ.Stats(UnitClass.Speciale).Tier ? 0f : reserve;
            if (td.Tier >= GameRules.BuildingTier(BuildingKind.Castello) && castles < ai.CastleMax && td.Wood >= 500f + castleReserve && td.Gold >= 400f + castleReserve)
            {
                if (PlaceNear(team, BuildingKind.Castello, td.CapitalPos + toEnemy * 110f, 0f, 80f, toEnemy) != null) return; // il Castello è grande: più avanti e con più margine di ricerca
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
                    var dir = Vec2.NormalizeSafe(Teams[PrimaryFoe(team)].CapitalPos - e.Pos, toEnemy);
                    if (PlaceNear(team, BuildingKind.Torre, e.Pos, 14f, 30f, dir) != null) return;
                }
                if (PlaceNear(team, BuildingKind.Torre, td.CapitalPos + toEnemy * 40f, 0f, 40f, toEnemy) != null) return;
            }
        }

        // ───────── Build order: piccole sequenze di apertura per civiltà, poi logica libera ─────────
        enum BoKind { Farm, Recruit, Tier, Build }
        struct BoStep
        {
            public BoKind Kind; public UnitClass Class; public int N; public BuildingKind Building;
            public BoStep(BoKind k, UnitClass c, int n, BuildingKind b = BuildingKind.Torre) { Kind = k; Class = c; N = n; Building = b; }
        }
        static BoStep F(int n) { return new BoStep(BoKind.Farm, UnitClass.FanteriaLeggera, n); }
        static BoStep R(UnitClass c, int n) { return new BoStep(BoKind.Recruit, c, n); }
        static BoStep B(BuildingKind k, int n) { return new BoStep(BoKind.Build, UnitClass.FanteriaLeggera, n, k); }
        static BoStep T(int n) { return new BoStep(BoKind.Tier, UnitClass.FanteriaLeggera, n); }

        /// <summary>Stili di apertura: ogni passo è fattorie (N = totale), reclutamenti (N = unità del passo), evoluzioni (N = tier da raggiungere) o edifici (N = totale posseduto).</summary>
        public static readonly string[] BuildStyleNames = { "della civiltà", "assalto rapido", "economia", "produzione", "difesa a torri" };
        public const int BuildStyleCount = 5;

        /// <summary>Classi principali per civiltà: tier 2 e tier 3.</summary>
        static void MainClasses(string civId, out UnitClass m2, out UnitClass m3)
        {
            if (civId == Civilizations.Grifone) { m2 = UnitClass.CavalleriaLeggera; m3 = UnitClass.CavalleriaPesante; }
            else if (civId == Civilizations.Selvascura) { m2 = UnitClass.Balestrieri; m3 = UnitClass.ArcieriACavallo; }
            else if (civId == Civilizations.Aldria) { m2 = UnitClass.FanteriaPesante; m3 = UnitClass.CavalleriaPesante; }
            else { m2 = UnitClass.FanteriaPesante; m3 = UnitClass.Picchieri; }
        }

        static BoStep[] BuildOrderFor(string civId, int style)
        {
            const UnitClass FL = UnitClass.FanteriaLeggera, A = UnitClass.Arcieri;
            MainClasses(civId, out UnitClass m2, out UnitClass m3);
            switch (style)
            {
                case 1: // assalto rapido: unità subito, tier 2 tardi
                    return new[] { F(2), R(FL, 4), R(A, 2), R(FL, 3), T(2), R(m2, 4), R(A, 2), T(3), R(m3, 3), R(m2, 2) };
                case 2: // economia: fattorie e tier presto, esercito dopo
                    return new[] { F(3), R(FL, 1), T(2), F(5), R(A, 2), T(3), F(7), R(m2, 3), R(m3, 4), R(A, 2) };
                case 3: // produzione: caserme presto per addestrare in parallelo
                    return new[] { F(2), B(BuildingKind.Caserma, 1), R(FL, 3), R(A, 2), T(2), B(BuildingKind.Caserma, 2), R(m2, 4), T(3), R(m3, 3), R(m2, 2) };
                case 4: // difesa a torri: torri vicino al Municipio, esercito più piccolo
                    return new[] { F(2), R(FL, 2), B(BuildingKind.Torre, 2), T(2), R(m2, 2), B(BuildingKind.Torre, 3), R(A, 2), T(3), R(m3, 3), R(m2, 2) };
                default:
                    return DefaultOrder(civId);
            }
        }

        /// <summary>
        /// Apertura per civiltà: le fattorie (N = totale), poi reclutamenti (N = unità del passo) e le evoluzioni (N = tier da raggiungere).
        /// Grifone: tier 2 rapido per la cavalleria. Comuni: massa di fanteria. Selvascura: arcieri. Aldria: misto.
        /// </summary>
        static BoStep[] DefaultOrder(string civId)
        {
            const UnitClass FL = UnitClass.FanteriaLeggera, A = UnitClass.Arcieri, FP = UnitClass.FanteriaPesante, P = UnitClass.Picchieri,
                BA = UnitClass.Balestrieri, CL = UnitClass.CavalleriaLeggera, CP = UnitClass.CavalleriaPesante, MA = UnitClass.ArcieriACavallo;
            if (civId == Civilizations.Grifone)
                return new[] { F(2), R(FL, 2), T(2), R(CL, 3), F(3), R(A, 1), R(FL, 1), T(3), R(CP, 3), R(MA, 2) };
            if (civId == Civilizations.Comuni)
                return new[] { F(2), R(FL, 3), R(A, 1), T(2), R(FP, 3), F(3), R(P, 2), R(BA, 1), T(3), R(FP, 2) };
            if (civId == Civilizations.Selvascura)
                return new[] { F(2), R(A, 3), R(FL, 1), T(2), R(BA, 2), F(3), R(A, 2), R(CL, 1), T(3), R(MA, 3) };
            return new[] { F(2), R(FL, 2), R(A, 2), T(2), R(FP, 1), R(CL, 1), F(3), R(P, 1), T(3), R(CP, 1) };
        }

        /// <summary>
        /// Esegue il passo corrente del build order. Vero se il passo sta ancora trattenendo la spesa (aspetta risorse o reclutamenti):
        /// le altre spese libere (fortificazioni, ricerche, miglioramenti) restano ferme. Un passo che non riesce entro 120 s viene saltato.
        /// </summary>
        /// <summary>Stato interno dell'IA per la diagnostica (strumenti di analisi).</summary>
        public string AiDebug(int team)
        {
            var steps = _aiOrder[team] ?? BuildOrderFor(Teams[team].Civ.Id, _aiStyle[team]);
            string step = _aiBo[team] < steps.Length ? steps[_aiBo[team]].Kind + ":" + steps[_aiBo[team]].Class + "/" + steps[_aiBo[team]].Building + "x" + steps[_aiBo[team]].N : "-";
            return "scambio " + _aiTrade[team].ToString("F2") + " bo " + _aiBo[team] + "/" + steps.Length + " " + step + (_aiBoActive[team] ? " attivo" : "") + (_aiSaving[team] ? " risparmio" : "") + " coda " + RegimentBacklog(team).ToString("F2");
        }

        bool AIBuildOrder(int team, SimTeam td)
        {
            _aiBoActive[team] = false;
            _aiBoResW[team] = _aiBoResG[team] = 0f;
            bool block = false;
            var steps = _aiOrder[team] ?? BuildOrderFor(td.Civ.Id, _aiStyle[team]);
            // Le strategie apprese si eseguono per intero (salvo Facile, che ne fa solo l'inizio)
            int limit = Math.Min(steps.Length, _aiOrder[team] != null && Settings.LevelOf(team) != AiLevel.Facile ? 99 : _ai[team].BuildSteps);
            if (_aiBo[team] >= limit) return false;
            _aiBoActive[team] = true;
            if (_aiBoSince[team] < 0f) _aiBoSince[team] = Time;
            var st = steps[_aiBo[team]];
            bool done = false;
            switch (st.Kind)
            {
                case BoKind.Farm:
                {
                    int farms = 0;
                    foreach (var b in Buildings) if (b.Team == team && b.Kind == BuildingKind.Fattoria && !b.Destroyed) farms++;
                    if (farms >= st.N) done = true;
                    else if (td.Wood >= GameRules.FarmCostWood) PlaceFarm(team, td);
                    else _aiBoResW[team] = GameRules.FarmCostWood;
                    break;
                }
                case BoKind.Recruit:
                {
                    if (td.Civ.Stats(st.Class).Tier > td.Tier && td.TierTimeLeft <= 0f) { done = true; break; }
                    if (_aiBoDone[team] >= st.N) { done = true; break; }
                    if (!EnsureProducer(team, td, st.Class))
                    {
                        // Manca l'edificio: si mette da parte il suo costo e intanto si addestra il resto
                        var pk = GameRules.ProducerOf(st.Class);
                        GameRules.BuildingCostFull(pk, out float pw, out float pg, out _);
                        _aiBoResW[team] = pw; _aiBoResG[team] = pg;
                        break;
                    }
                    block = true;
                    if (RegimentBacklog(team) < _ai[team].Queue - 0.01f && TryRecruit(team, st.Class)) _aiBoDone[team]++;
                    break;
                }
                case BoKind.Build:
                {
                    int have = 0;
                    foreach (var b in Buildings) if (b.Team == team && b.Kind == st.Building && !b.Destroyed) have++;
                    if (have >= st.N) { done = true; break; }
                    GameRules.BuildingCostFull(st.Building, out float bw, out float bg, out float bs);
                    if (td.Tier < GameRules.BuildingTier(st.Building)) { done = true; break; }
                    if (td.Wood >= bw && td.Gold >= bg)
                    {
                        var toB = ToEnemy(team);
                        var side = SideOf(team, toB) * (have % 2 == 0 ? 40f : -40f);
                        PlaceNear(team, st.Building, td.CapitalPos + toB * 35f + side, 0f, 40f, toB);
                    }
                    else { _aiBoResW[team] = bw; _aiBoResG[team] = bg; }
                    break;
                }
                case BoKind.Tier:
                {
                    if (td.Tier >= st.N || (td.TierTimeLeft > 0f && td.Tier + 1 >= st.N)) { done = true; break; }
                    if (td.TierTimeLeft <= 0f && !TryUpgradeTier(team)) _aiSaving[team] = true;
                    break;
                }
            }
            if (!done && Time - _aiBoSince[team] > 120f) done = true;
            if (done) { _aiBo[team]++; _aiBoDone[team] = 0; _aiBoSince[team] = -1f; }
            // Solo un passo di reclutamento eseguibile sostituisce l'addestramento libero; edifici, fattorie ed evoluzioni in attesa
            // tengono da parte il loro costo e lasciano lavorare le caserme (risorse ferme = esercito che manca)
            if (done) _aiBoResW[team] = _aiBoResG[team] = 0f;
            return block;
        }

        /// <summary>
        /// Evoluzione del Municipio quando l'esercito è adeguato al tier, altrimenti reclutamento secondo la composizione
        /// della civiltà (solo classi sbloccate, pesi rinormalizzati).
        /// </summary>
        void AIRecruit(int team, SimTeam td)
        {
            // Esercito in lotti equivalenti (GameRules.AiLot unità): con le unità singole un reggimento non è più un'unità di misura
            float army = (float)Math.Ceiling(RegimentBacklog(team));
            foreach (var r in Regiments) if (r.Team == team && r.Alive > 0 && !r.Forming) army += r.Alive / (float)GameRules.AiLotFor(r.St);

            _aiSaving[team] = false;
            bool bo = AIBuildOrder(team, td);
            if (!bo && td.Tier < GameRules.MaxTier && td.TierTimeLeft <= 0f && army >= 3 + 2 * td.Tier + _ai[team].TierExtra)
            {
                if (TryUpgradeTier(team)) _aiTierWant[team] = -1f;
                else if (GameRules.TierUpgrade(td.Tier + 1, out float nf, out float nw, out float ng, out _))
                {
                    // Si congela l'addestramento solo quando manca poco (tre quarti del costo in ogni risorsa) o dopo 150 s di attesa
                    // (tornei da 288 partite: con metà del costo e 90 s i pareggi per tempo erano il 38–40%, così il 31–38%):
                    // risparmiare da zero lascerebbe ferme le caserme per minuti
                    if (_aiTierWant[team] < 0f) _aiTierWant[team] = Time;
                    if ((td.Food >= 0.75f * nf && td.Wood >= 0.75f * nw && td.Gold >= 0.75f * ng) || Time - _aiTierWant[team] > 150f) _aiSaving[team] = true;
                }
            }
            else if (!_aiSaving[team]) _aiTierWant[team] = -1f;
            // Mentre risparmia per l'evoluzione, l'addestramento in coda non consuma le scorte che servono
            if (_aiSaving[team] && GameRules.TierUpgrade(td.Tier + 1, out float rf, out float rw, out float rg, out _))
            { td.ReserveFood = rf; td.ReserveWood = rw; td.ReserveGold = rg; }
            else td.ReserveFood = td.ReserveWood = td.ReserveGold = 0f;
            td.ReserveWood += _aiBoResW[team]; td.ReserveGold += _aiBoResG[team];
            AISiegeMinimum(team, td);
            if (bo) return;

            // Un reggimento in addestramento per ogni edificio di produzione (almeno la coda del livello): caserme ferme = risorse sprecate
            int producers = 0;
            foreach (var pb in Buildings) if (pb.Team == team && IsProducer(pb)) producers++;
            int queue = Math.Max(_ai[team].Queue, producers);
            // Scorte abbondanti: ancora di più (le risorse ferme non servono a niente)...
            float spare = Math.Max(0f, td.Food - td.ReserveFood) + Math.Max(0f, td.Wood - td.ReserveWood) + Math.Max(0f, td.Gold - td.ReserveGold);
            // ...ma solo se il cibo netto resta positivo: un esercito che non si può mantenere muore di fame
            if (spare > 3000f && td.FoodRate > 1f) queue += 2;
            else if (spare > 1500f && td.FoodRate > 0.5f) queue += 1;
            // Cibo netto negativo e scorte in esaurimento (meno di 5 minuti): niente reggimenti nuovi
            if (td.FoodRate < 0f && td.Food < -td.FoodRate * 300f) return;
            // Coda piena: si aggiunge solo un lotto per un edificio fermo con la coda vuota (le risorse non restano ferme)
            bool backlogFull = RegimentBacklog(team) >= queue - 0.01f;
            if (backlogFull && !HasAnyIdleProducer(team)) return;
            var civ = td.Civ;
            var counts = new float[UnitClasses.Count];
            float total = 0f, weightSum = 0f;
            foreach (var r in Regiments)
                if (r.Team == team && !r.Forming) { float q = r.Alive / (float)GameRules.AiLotFor(r.St); counts[(int)r.Class] += q; total += q; }
            for (int qc = 0; qc < UnitClasses.Count; qc++) { float pipe = ClassPipeline(team, (UnitClass)qc); counts[qc] += pipe; total += pipe; }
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
            // Adattamento alle scorte: le classi pagate soprattutto con le risorse in eccesso salgono di priorità
            float sf = Math.Max(0f, td.Food - td.ReserveFood), sw = Math.Max(0f, td.Wood - td.ReserveWood), sg = Math.Max(0f, td.Gold - td.ReserveGold);
            float ss = sf + sw + sg + 1f;
            // Le armi d'assedio hanno reggimenti piccoli (10–20 serventi): contarle a reggimenti le farebbe moltiplicare. Tetto: 15% dei reggimenti, almeno 2
            float siegeNow = 0f;
            for (int c = 0; c < UnitClasses.Count; c++) if (GameRules.IsSiegeClass((UnitClass)c)) siegeNow += counts[c];
            bool siegeFull = siegeNow >= Math.Max(8f, 0.60f * total);
            bool siegePicked = false;
            int wanted = -1; float wantedDeficit = float.MinValue;
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var st = civ.Stats((UnitClass)c);
                if (st.Tier > td.Tier) continue;
                if (GameRules.IsNonCombat((UnitClass)c)) continue; // gli esploratori li addestra AITrainScouts, uno alla volta
                if (siegeFull && GameRules.IsSiegeClass((UnitClass)c)) continue;
                float want = wts[c] / weightSum * (total + 1f) - counts[c];
                if (want > wantedDeficit) { wantedDeficit = want; wanted = c; }
                if (!HasProducer(team, (UnitClass)c)) continue;
                if (backlogFull && !HasIdleProducer(team, (UnitClass)c)) continue;
                // Le unità si pagano una per una quando comincia l'addestramento: basta poterne pagare due subito, il resto del
                // lotto si paga con le entrate. Prima serviva il costo di un gruppo minimo intero (10 unità) e gli edifici
                // restavano fermi con le risorse per qualche unità in mano (65% degli edifici di produzione nel torneo)
                // (per le macchine d'assedio, reggimenti da una sola unità, basta una: due erano il costo di due reggimenti)
                GameRules.UnitCost(st, out float uf, out float uw, out float ug);
                float k2 = Math.Min(2, GameRules.MinGroupFor(st));
                float gf = uf * k2, gw = uw * k2, gg = ug * k2;
                if (td.Food < gf + 60f || td.Wood < gw || td.Gold < gg) continue;
                // Durante il risparmio per l'evoluzione, solo classi che non intaccano le scorte riservate
                if ((gw > 0f && td.Wood - gw < td.ReserveWood) || (gg > 0f && td.Gold - gg < td.ReserveGold)) continue;
                float deficit = wts[c] / weightSum * (total + 1f) - counts[c];
                // A parità di bisogno, la classe che occupa un edificio fermo (produzione in parallelo)
                if (HasIdleProducer(team, (UnitClass)c)) deficit += 0.75f;
                float cost = uf + uw + ug;
                if (cost > 0f) deficit += 2f * ((uf * sf + uw * sw + ug * sg) / (cost * ss) - 1f / 3f);
                if (deficit > bestDeficit) { bestDeficit = deficit; pick = c; }
            }
            // Assedio minimo: un Municipio cade solo sotto arieti e mangani (la fanteria fa il 4% del danno contro gli edifici), quindi dal
            // tier 2 l'IA tiene sempre almeno 2 macchine, o il 12% dei reggimenti, a prescindere dai pesi della composizione. Prima non ne
            // costruiva quasi mai: in un torneo di prova l'84% delle partite finiva in pareggio.
            float siegeUnits = 0f, allUnits = 0f;
            foreach (var r in Regiments)
                if (r.Team == team && r.Alive > 0) { allUnits += r.Alive; if (GameRules.IsSiegeClass(r.Class)) siegeUnits += r.Alive; }
            // Conta le macchine, non i reggimenti: l'IA le forma a gruppi di 1–3 e un reggimento di una macchina fa 1/12 di un ariete pieno
            for (int c = 0; c < UnitClasses.Count; c++)
                if (GameRules.IsSiegeClass((UnitClass)c)) siegeUnits += ClassPipeline(team, (UnitClass)c) * GameRules.AiLotFor(civ.Stats((UnitClass)c));
            // Scala RTS: bastano 2 macchine, o il 12% delle unità
            if (!Settings.BattleMode && siegeUnits < Math.Max(2f, 0.12f * allUnits))
            {
                int sbest = -1;
                foreach (var sc in new[] { UnitClass.Ariete, UnitClass.Mangano })
                {
                    int c = (int)sc;
                    var st = civ.Stats(sc);
                    if (st.Tier > td.Tier) continue;
                    if (!HasProducer(team, sc)) { EnsureProducer(team, td, sc); continue; }
                    GameRules.UnitCost(st, out float uf, out float uw, out float ug);
                    if (td.Food < uf * 2f || td.Wood < uw * 2f || td.Gold < ug * 2f) continue;
                    if (sbest < 0 || counts[c] < counts[sbest]) sbest = c;
                }
                if (sbest >= 0) { pick = sbest; siegePicked = true; }
            }
            // La classe più richiesta non ha ancora l'edificio che la addestra: si costruisce (intanto si addestra quel che si può)
            if (wanted >= 0 && wanted != pick) EnsureProducer(team, td, (UnitClass)wanted);
            // L'assedio minimo non aspetta che la coda generale si svuoti: con la coda piena (8 reggimenti) non veniva mai addestrato
            if (pick >= 0) AIQueueLot(team, td, (UnitClass)pick, siegePicked);
        }

        /// <summary>
        /// Scala RTS: un Municipio cade solo sotto l'assedio, quindi appena sbloccati gli arieti l'IA ne tiene almeno 2 (o il 12% delle unità),
        /// uno alla volta e senza aspettare che la coda generale si svuoti (con le code piene non ne addestrava mai: partite tutte patte).
        /// </summary>
        void AISiegeMinimum(int team, SimTeam td)
        {
            if (Settings.BattleMode) return;
            var civ = td.Civ;
            var ram = civ.Stats(UnitClass.Ariete);
            if (ram.Tier > td.Tier) return;
            float siege = 0f, all = 0f;
            foreach (var r in Regiments)
                if (r.Team == team && r.Alive > 0) { all += r.Alive; if (GameRules.IsSiegeClass(r.Class)) siege += r.Alive; }
            foreach (var b in Buildings)
            {
                if (b.Team != team || b.Destroyed) continue;
                if (b.Training >= 0 && GameRules.IsSiegeClass((UnitClass)b.Training)) siege++;
                foreach (var q in b.TrainQueue) if (GameRules.IsSiegeClass(q)) siege++;
            }
            if (siege >= Math.Max(2f, 0.12f * all)) return;
            if (!HasProducer(team, UnitClass.Ariete)) { EnsureProducer(team, td, UnitClass.Ariete); return; }
            GameRules.UnitCost(ram, out float f, out float w, out float g);
            if (td.Food < f || td.Wood < w || td.Gold < g) return;
            SimBuilding best = null; int load = int.MaxValue;
            foreach (var b in Buildings)
            {
                if (b.Team != team || !IsProducer(b) || !GameRules.CanTrain(b.Kind, UnitClass.Ariete)) continue;
                int l = b.TrainQueue.Count + (b.Training >= 0 ? 1 : 0);
                if (l < load) { load = l; best = b; }
            }
            if (best == null) return;
            // L'ariete passa davanti alla coda dell'edificio
            best.TrainQueue.Insert(0, UnitClass.Ariete);
        }

        /// <summary>Lotto grande quanto le scorte libere permettono, almeno il gruppo minimo e al più un reggimento pieno; la parte non coperta si paga man mano.</summary>
        void AIQueueLot(int team, SimTeam td, UnitClass cls, bool ignoreBacklog = false)
        {
            var st = td.Civ.Stats(cls);
            GameRules.UnitCost(st, out float uf, out float uw, out float ug);
            float afford = float.MaxValue;
            if (uf > 0f) afford = Math.Min(afford, Math.Max(0f, td.Food - td.ReserveFood) / uf);
            if (uw > 0f) afford = Math.Min(afford, Math.Max(0f, td.Wood - td.ReserveWood) / uw);
            if (ug > 0f) afford = Math.Min(afford, Math.Max(0f, td.Gold - td.ReserveGold) / ug);
            int n = Math.Max(GameRules.MinGroupFor(st), (int)Math.Min(GameRules.AiLotFor(st), Math.Floor(afford)));
            TryRecruit(team, cls, n, true, ignoreBacklog);
        }

        /// <summary>
        /// true se la squadra ha un edificio completo che addestra la classe; altrimenti prova a costruirlo vicino al Municipio
        /// (non il Castello, che segue le fortificazioni) e restituisce false.
        /// </summary>
        static readonly int[] AiTechOrder = { GameRules.TechIngegneria, GameRules.TechBalistica, GameRules.TechMuratura, GameRules.TechTorreGuardia,
            GameRules.TechArgano, GameRules.TechTorreFortificata, GameRules.TechArchitettura, GameRules.TechChimica, GameRules.TechMedicina, GameRules.TechCaditoie, GameRules.TechMuraFortificate, GameRules.TechBastione };
        /// <summary>Tecnologie degli altri edifici, ricercate in parallelo quando le scorte lo permettono.</summary>
        static readonly int[] AiBuildingTechs = { GameRules.TechRotazione, GameRules.TechSergenti, GameRules.TechMaestriArco, GameRules.TechAllevamento,
            GameRules.TechAratro, GameRules.TechStallieri, GameRules.TechMarciaForzata,
            GameRules.TechCaricaGrifone, GameRules.TechCarroccio, GameRules.TechArchiLunghi, GameRules.TechTesoroCorona };

        void AIResearchBuildingTechs(int team, SimTeam td)
        {
            foreach (int tech in AiBuildingTechs)
            {
                if (td.Techs[tech] || td.TechRunning[tech] || td.Tier < GameRules.TechTier(tech)) continue;
                var civ = GameRules.TechCiv(tech);
                if (civ != null && civ != td.Civ.Id) continue;
                int req = GameRules.TechRequires(tech);
                if (req >= 0 && !td.Techs[req]) continue;
                var where = GameRules.TechBuilding(tech);
                if (!HasTechBuilding(team, where) || IsResearchingAt(team, where)) continue;
                GameRules.TechCost(tech, out float tw, out float tg, out float ts);
                if (td.Tier >= 2 && td.Wood >= tw + td.ReserveWood + 300f && td.Gold >= tg + td.ReserveGold + 200f) TryResearchTech(team, tech);
            }
        }

        /// <summary>
        /// Commercio: la risorsa che si accumula (oltre 600 sopra le riserve; oltre 150 se manca una risorsa per l'evoluzione) si
        /// cede per quella che manca (sotto 200), finché il prezzo resta accettabile. Facile non commercia.
        /// </summary>
        void AITrade(int team, SimTeam td)
        {
            if (Settings.LevelOf(team) == AiLevel.Facile || td.Tier < GameRules.TradeTier) return;
            for (int k = 0; k < 2; k++)
            {
                float f = td.Food - td.ReserveFood, w = td.Wood - td.ReserveWood, g = td.Gold - td.ReserveGold;
                float[] spare = { f, w, g };
                int hi = 0, lo = 0;
                for (int r = 1; r < 3; r++) { if (spare[r] > spare[hi]) hi = r; if (spare[r] < spare[lo]) lo = r; }
                // Mentre risparmia per l'evoluzione, la risorsa che manca alla riserva si compra con quella in eccesso anche
                // sotto la soglia normale: altrimenti si aspettava il legno per minuti con 1.400 cibo e 900 oro fermi
                bool shortForTier = _aiSaving[team] && spare[lo] < 0f;
                var nd = _needs[team];
                bool needy = (lo == 0 && nd.Food) || (lo == 1 && nd.Wood) || (lo == 2 && nd.Gold);
                // Correzione: oltre 400 fermi si scambia già (prima 600: l'oro restava a 500 per mezz'ora con il cibo a zero)
                float glut = Settings.Classic(team) ? 600f : 400f;
                if (hi == lo || spare[hi] < (shortForTier ? 150f : (needy ? 220f : glut)) || spare[lo] > 200f) return;
                if (TradeQuote(team, hi, lo) < 45f) return;
                if (!TryTrade(team, hi, lo)) return;
            }
        }

        /// <summary>
        /// Resti delle ondate: reggimenti della stessa classe sotto metà effettivo, fuori combattimento ed entro la portata
        /// del comando Unisci, si fondono nel più grande (al più due fusioni per turno).
        /// </summary>
        void AIMerge(int team, List<SimRegiment> own)
        {
            int merges = 0;
            for (int i = 0; i < own.Count && merges < 2; i++)
            {
                var a = own[i];
                if (a.Alive <= 0 || a.Mode == RegimentMode.Combattimento || a.Alive * 2 >= a.St.RegimentSize) continue;
                SimRegiment best = null;
                for (int j = 0; j < own.Count; j++)
                {
                    var b = own[j];
                    if (b == a || b.Alive <= 0 || b.Class != a.Class || b.Mode == RegimentMode.Combattimento || b.Alive >= b.St.RegimentSize) continue;
                    if (b.Alive < a.Alive || (b.Alive == a.Alive && b.Id > a.Id)) continue; // si unisce al più grande
                    if (Vec2.Distance(a.Centroid, b.Centroid) > GameRules.MergeReach) continue;
                    if (best == null || b.Alive > best.Alive) best = b;
                }
                if (best != null && MergeRegiments(best, a) > 0) merges++;
            }
            if (merges > 0) own.RemoveAll(r => r.Alive <= 0);
        }

        bool HasAnyIdleProducer(int team)
        {
            foreach (var b in Buildings)
                if (b.Team == team && IsProducer(b) && b.Training < 0 && b.TrainQueue.Count == 0) return true;
            return false;
        }

        bool HasIdleProducer(int team, UnitClass cls)
        {
            foreach (var b in Buildings)
                if (b.Team == team && IsProducer(b) && GameRules.CanTrain(b.Kind, cls) && b.Training < 0 && b.TrainQueue.Count == 0) return true;
            return false;
        }

        bool EnsureProducer(int team, SimTeam td, UnitClass cls)
        {
            if (HasProducer(team, cls)) return true;
            var kind = GameRules.ProducerOf(cls);
            if (kind == BuildingKind.Castello || kind == BuildingKind.Municipio) return false;
            if (td.Tier < GameRules.BuildingTier(kind)) return false;
            foreach (var b in Buildings) if (b.Team == team && b.Kind == kind && !b.Destroyed) return false; // già in costruzione
            GameRules.BuildingCostFull(kind, out float w, out float g, out float sec);
            if (td.Wood < w || td.Gold < g) return false;
            var toB = ToEnemy(team);
            var right = SideOf(team, toB);
            float side = ((int)kind % 2 == 0) ? 1f : -1f;
            PlaceNear(team, kind, td.CapitalPos - toB * 15f + right * (side * 55f), 0f, 45f, toB);
            return false;
        }
    }
}
