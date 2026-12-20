using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Simulazione completa di una partita 1 contro 1 senza Unity: soldati uno per uno, reggimenti, territorio,
    /// economia, tier e IA. Le regole sono le stesse dei sistemi ECS di Runtime/ECS (stesse costanti e stesse formule);
    /// differenze note: passo fisso (default 0,1 s), generatore casuale a hash, nessuna grafica.
    /// Il codice non usa nulla di Unity, quindi gira nello strumento a riga di comando per le campagne di bilanciamento.
    /// </summary>
    public sealed partial class SimMatch
    {
        const float CellSize = 5f;
        const int GridHalf = 220;           // celle per lato dall'origine: copre ±1100 m
        const int GridSide = GridHalf * 2;
        const int ArrowSubsteps = 6;

        public readonly SimSettings Settings;
        public readonly TerrainMap Map;
        /// <summary>Una griglia per squadra: i muri nemici sono ostacoli solo per chi li incontra.</summary>
        public readonly NavGrid[] NavFor;
        readonly List<SimBuilding>[] _walls;
        /// <summary>Muri nemici per giocatore (di tutti i giocatori dell'altro lato): li ricalcola <see cref="WallsChanged"/>.</summary>
        readonly List<SimBuilding>[] _foeWalls;
        bool _wallsDirty;
        public readonly SimTeam[] Teams;
        /// <summary>Numero di giocatori (2 nel 1 contro 1, fino a 8 nel 4 contro 4).</summary>
        public int N { get { return Teams.Length; } }
        /// <summary>Vero se i due giocatori sono dello stesso lato (un giocatore è alleato di sé stesso).</summary>
        public bool Allied(int a, int b) { return Teams[a].Side == Teams[b].Side; }
        /// <summary>Lato di un giocatore.</summary>
        public int SideOf(int team) { return Teams[team].Side; }
        /// <summary>Vero se è una partita a squadre (più di un giocatore per lato).</summary>
        public bool TeamGame { get { return Teams.Length > 2; } }

        static T[] PerPlayer<T>(T v) { var a = new T[SimSettings.MaxPlayers]; for (int i = 0; i < a.Length; i++) a[i] = v; return a; }
        static T[] PerPlayerNew<T>() where T : new() { var a = new T[SimSettings.MaxPlayers]; for (int i = 0; i < a.Length; i++) a[i] = new T(); return a; }

        /// <summary>
        /// Avversario principale di un giocatore: il più vicino (dal Municipio) fra quelli dell'altro lato ancora in gioco.
        /// Nel 1 contro 1 è sempre l'altro giocatore. Serve all'IA e alle direzioni "verso il nemico".
        /// </summary>
        public int PrimaryFoe(int team)
        {
            if (Teams.Length == 2) return 1 - team;
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < Teams.Length; i++)
            {
                if (Allied(i, team)) continue;
                float d = Vec2.DistanceSq(Teams[i].CapitalPos, Teams[team].CapitalPos) + (Teams[i].Eliminated ? 1e12f : 0f);
                if (d < bd) { bd = d; best = i; }
            }
            return best < 0 ? (team + 1) % Teams.Length : best;
        }

        /// <summary>Direzione dal Municipio del giocatore verso il lato nemico (centro delle basi avversarie di partenza).</summary>
        public Vec2 ToEnemy(int team)
        {
            var c = Vec2.Zero; int n = 0;
            for (int i = 0; i < Teams.Length; i++) if (!Allied(i, team)) { c += Teams[i].CapitalPos; n++; }
            if (n > 1) c = c * (1f / n);
            return Vec2.NormalizeSafe(c - Teams[team].CapitalPos, new Vec2(1f, 0f));
        }
        public readonly List<SimBuilding> Buildings = new List<SimBuilding>();
        /// <summary>Edificio che occupa ogni giacimento (null se libero).</summary>
        public readonly SimBuilding[] DepositOwner;
        ushort _nextBuildingId = 1;
        public readonly List<SimRegiment> Regiments = new List<SimRegiment>();
        readonly List<SimRegiment> _everRaised = new List<SimRegiment>();
        public readonly List<ReplayEvent> Events = new List<ReplayEvent>();

        public float Time;
        public bool Over;
        public int Winner = -1;
        public string EndReason = "";
        public long StepCount;
        /// <summary>Sale del generatore a hash, dal seme della partita.</summary>
        readonly uint _salt;
        readonly float _dt;
        ushort _nextRegimentId = 1;
        uint _nextSoldierId = 1;

        public SimMatch(SimSettings settings)
        {
            _salt = Hash.Mix((uint)settings.Seed * 0x9E3779B1u + 0x632BE5ABu); // il seme cambia la casualità della partita
            Settings = settings;
            _dt = settings.Dt;
            int np = Math.Max(2, Math.Min(SimSettings.MaxPlayers, settings.PlayerCount));
            Map = MapLibrary.Get(settings.MapId, np / 2);
            Teams = new SimTeam[np];
            NavFor = new NavGrid[np];
            _walls = new List<SimBuilding>[np];
            _foeWalls = new List<SimBuilding>[np];
            for (int t = 0; t < np; t++) { _walls[t] = new List<SimBuilding>(); _foeWalls[t] = new List<SimBuilding>(); }
            DepositOwner = new SimBuilding[Map.Deposits.Length];
            var civs = new CivDefinition[np];
            for (int t = 0; t < np; t++) civs[t] = Civilizations.Get(settings.CivOf(t));

            for (int t = 0; t < np; t++)
            {
                // Posto di partenza: i lati si alternano (pari a ovest, dispari a est); la mappa ha le basi in quest'ordine
                int side = np == 2 ? t : (settings.SideOfPlayer(t) & 1);
                int slot = 0;
                for (int k = 0; k < t; k++) if ((np == 2 ? k : (settings.SideOfPlayer(k) & 1)) == side) slot++;
                int start = Math.Min(Map.StartX.Length - 1, slot * 2 + side);
                var pos = new Vec2(Map.StartX[start], Map.StartZ[start]);
                NavFor[t] = new NavGrid(Map, pos.X > 0f);
                Teams[t] = new SimTeam
                {
                    Index = t, Civ = civs[t], Side = side,
                    Food = GameRules.StartFood, Wood = GameRules.StartWood, Gold = GameRules.StartGold,
                    CapitalPos = pos,
                    AutoGroup = settings.AiControls(t), // con l'IA i gruppi si trasformano da soli in reggimenti pieni
                    Tier = settings.BattleMode ? GameRules.MaxTier : GameRules.StartTier,
                };
                Teams[t].Municipio = AddBuilding(t, BuildingKind.Municipio, pos, true, -1);
            }

            for (int t = 0; t < np; t++)
            {
                var civ = civs[t];
                var capPos = Teams[t].CapitalPos;
                var toEnemy = ToEnemy(t);
                if (settings.BattleMode)
                {
                    // Campo di battaglia della mappa (sulle mappe con acqua o catene il centro non è sempre praticabile)
                    var armyCenter = new Vec2(capPos.X > 0f ? -Map.BattleX : Map.BattleX, np == 2 ? Map.BattleZ : capPos.Y * 0.8f);
                    DeployBattleArmy(t, civ, Math.Max(4, settings.BattleRegiments), armyCenter, toEnemy);
                }
                else
                {
                    // Si parte da zero: solo il Municipio e due fattorie, nessun soldato
                    PlaceStartFarms(t, toEnemy);
                    PlaceStartWorkers(t, toEnemy);
                }
            }
        }

        void PlaceStartFarms(int t, Vec2 toEnemy)
        {
            // Nei due posti della griglia del Municipio più lontani dal nemico (a parità, quello più a lato)
            var basePos = Teams[t].CapitalPos;
            var slots = new List<Vec2>(FarmSlotsOf(BuildingKind.Municipio, basePos));
            slots.Sort((a, b) => Vec2.Dot(a - basePos, toEnemy).CompareTo(Vec2.Dot(b - basePos, toEnemy)));
            int placed = 0;
            foreach (var p in slots)
            {
                if (placed >= 2) break;
                if (Map.IsBlockedAt(p.X, p.Y)) continue;
                AddBuilding(t, BuildingKind.Fattoria, p, true, -1);
                placed++;
            }
        }

        SimBuilding AddBuilding(int team, BuildingKind kind, Vec2 pos, bool complete, int deposit, int level = 1)
        {
            GameRules.BuildingCostAt(kind, level, out float wood, out float goldCost, out float seconds);
            float maxHp = BuildingMaxHpFor(team, kind, level);
            var b = new SimBuilding
            {
                Id = _nextBuildingId++, Team = team, Kind = kind, Pos = pos, MaxHp = maxHp, Level = level, CostWood = wood, CostGold = goldCost,
                Radius = GameRules.BuildingRadiusOf(kind), Complete = complete, Deposit = deposit,
                BuildTime = seconds, BuildLeft = complete ? 0f : seconds,
                Hp = complete ? maxHp : maxHp * GameRules.BuildingStartHpFraction,
            };
            Buildings.Add(b);
            _everBuilt.Add(b);
            if (deposit >= 0) DepositOwner[deposit] = b;
            if (kind == BuildingKind.Muro) { _walls[team].Add(b); WallsChanged(); }
            return b;
        }

        /// <summary>Un muro è stato aggiunto o tolto: ricalcola subito i muri nemici di ogni giocatore; la navigazione si aggiorna nel passo economico.</summary>
        void WallsChanged()
        {
            _wallsDirty = true;
            for (int t = 0; t < Teams.Length; t++)
            {
                if (Teams[t] == null) continue;
                var list = _foeWalls[t];
                list.Clear();
                for (int o = 0; o < Teams.Length; o++)
                    if (Teams[o] != null && !Allied(o, t)) list.AddRange(_walls[o]);
            }
        }
        readonly List<SimBuilding> _everBuilt = new List<SimBuilding>();

        /// <summary>Per i test: aggiunge un edificio completo senza costi né controlli.</summary>
        public SimBuilding AddBuildingForTest(int team, BuildingKind kind, Vec2 pos) { return AddBuilding(team, kind, pos, true, -1); }

        // ───────────────────────── Esecuzione ─────────────────────────

        /// <summary>Esegue la partita fino alla fine o al tempo massimo.</summary>
        public SimResult Run()
        {
            while (!Over && (Settings.MaxSeconds <= 0f || Time < Settings.MaxSeconds)) Step();
            return BuildResult();
        }

        public void Step()
        {
            if (Over) return;
            Time += _dt;
            RegimentUpdate(_dt);
            SoldierUpdate(_dt);
            WorkerUpdate(_dt);
            EconomyUpdate(_dt);
            IntelUpdate(_dt);
            CommandUpdate();
            AIUpdate(_dt);
            StepCount++;
            if (StepCount % 100 == 0) SampleStats();
        }

        // Statistiche di gestione campionate ogni 10 s: scorte, edifici di produzione fermi, unità sulla mappa
        readonly double[] _statStock = new double[SimSettings.MaxPlayers], _statIdle = new double[SimSettings.MaxPlayers], _statIdleAfford = new double[SimSettings.MaxPlayers];
        readonly double[] _statWhy = new double[3];
        int _statSamples, _statPeakUnits;
        readonly float[,] _tierAt = TierAtInit();
        readonly float[] _townHitAt = PerPlayer(-1f), _townHalfAt = PerPlayer(-1f), _firstHitAt = PerPlayer(-1f);
        readonly int[] _buildingsLost = new int[SimSettings.MaxPlayers];
        static float[,] TierAtInit() { var a = new float[SimSettings.MaxPlayers, 5]; for (int t = 0; t < SimSettings.MaxPlayers; t++) for (int k = 2; k < 5; k++) a[t, k] = -1f; return a; }

        void SampleStats()
        {
            _statSamples++;
            int units = 0;
            foreach (var r in Regiments) if (r.Alive > 0) units += r.Alive;
            if (units > _statPeakUnits) _statPeakUnits = units;
            for (int t = 0; t < N; t++)
            {
                var td = Teams[t];
                if (td.Tier <= 4 && _tierAt[t, td.Tier] < 0f) _tierAt[t, td.Tier] = Time;
                var mu = td.Municipio;
                if (mu != null && _townHitAt[t] < 0f && mu.Hp < 0.98f * mu.MaxHp) _townHitAt[t] = Time;
                if (mu != null && _townHalfAt[t] < 0f && mu.Hp < 0.5f * mu.MaxHp) _townHalfAt[t] = Time;
                _statStock[t] += td.Food + td.Wood + td.Gold;
                int prod = 0, idle = 0, idleAfford = 0;
                var whyN = new int[3];
                foreach (var b in Buildings)
                    if (b.Team == t && IsProducer(b)) { prod++; if (b.Training < 0) { idle++; if (CanAffordAt(td, b.Kind)) { idleAfford++; whyN[IdleReason(t, td, b)]++; } } }
                if (prod > 0) { _statIdle[t] += idle / (double)prod; _statIdleAfford[t] += idleAfford / (double)prod; for (int k = 0; k < 3; k++) _statWhy[k] += whyN[k] / (double)prod / N; }
            }
        }

        int IdleReason(int t, SimTeam td, SimBuilding b)
        {
            if (b.TrainQueue.Count > 0)
            {
                var st = td.Civ.Stats(b.TrainQueue[0]);
                GameRules.UnitCost(st, out float f, out float w, out float g);
                bool raw = td.Food >= f && td.Wood >= w && td.Gold >= g;
                return raw ? 0 : 1; // pagabile ma sotto la riserva, oppure non pagabile
            }
            return td.ReserveFood + td.ReserveWood + td.ReserveGold > 0f ? 0 : 2;
        }

        bool CanAffordAt(SimTeam td, BuildingKind kind)
        {
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                if (!GameRules.CanTrain(kind, (UnitClass)c)) continue;
                var st = td.Civ.Stats((UnitClass)c);
                if (st.Tier > td.Tier) continue;
                GameRules.UnitCost(st, out float f, out float w, out float g);
                if (td.Food >= f && td.Wood >= w && td.Gold >= g) return true;
            }
            return false;
        }

        public SimResult BuildResult()
        {
            var res = new SimResult(N) { Winner = Winner, Time = Time, Reason = EndReason };
            res.PeakUnits = _statPeakUnits;
            for (int t = 0; t < N; t++) { for (int k = 0; k < 5; k++) res.TierAt[t, k] = _tierAt[t, k]; res.TownHitAt[t] = _townHitAt[t]; res.TownHalfAt[t] = _townHalfAt[t]; res.FirstHitAt[t] = _firstHitAt[t]; res.WorkersLost[t] = Teams[t].WorkersLost; }
            for (int t = 0; t < N; t++) res.BuildingsLost[t] = _buildingsLost[t];
            for (int t = 0; t < N; t++) res.Traded[t] = Teams[t].Traded[0] + Teams[t].Traded[1] + Teams[t].Traded[2];
            for (int t = 0; t < N && _statSamples > 0; t++)
            {
                res.AvgStock[t] = (float)(_statStock[t] / _statSamples);
                res.IdleProducers[t] = (float)(_statIdle[t] / _statSamples);
                res.IdleAfford[t] = (float)(_statIdleAfford[t] / _statSamples);
                if (t == 0) for (int k = 0; k < 3; k++) res.IdleWhy[k] = (float)(_statWhy[k] / _statSamples);
            }
            if (!Over)
            {
                res.TimedOut = true;
                res.Reason = "tempo scaduto";
            }
            foreach (var r in _everRaised)
            {
                int t = r.Team, c = (int)r.Class;
                res.Damage[t, c] += r.DamageDealt;
                res.Kills[t, c] += r.Kills;
                res.SoldiersLost[t, c] += r.Lost;
                res.RegimentsRaised[t, c]++;
            }
            for (int t = 0; t < N; t++)
            {
                res.SoldiersLeft[t] = Teams[t].Soldiers;
                res.FinalTier[t] = Teams[t].Tier;
                res.Flanks[t] = _aiLaneCount[t];
            }
            for (int tt = 0; tt < N; tt++) for (int u = 0; u < GameRules.UpgradeLines; u++) res.Upgrades[tt, u] = Teams[tt].Upgrade[u];
            for (int tt = 0; tt < N; tt++) for (int u = 0; u < GameRules.TechCount; u++) res.Techs[tt, u] = Teams[tt].Techs[u];
            foreach (var eb in _everBuilt)
                if (eb.Complete && eb.Kind != BuildingKind.Municipio) res.BuildingsBuilt[eb.Team, (int)eb.Kind]++;
            foreach (var b in Buildings)
            {
                if (b.Destroyed || !b.Complete) continue;
                res.Buildings[b.Team, (int)b.Kind]++;
                if (b.Kind == BuildingKind.Fattoria) res.FarmsHeld[b.Team]++;
                else if (b.Kind != BuildingKind.Municipio) res.ExtractorsHeld[b.Team]++;
                else res.MunicipioHp[b.Team] = b.Hp / b.MaxHp;
            }
            return res;
        }

        // ───────────────────────── Creazione ─────────────────────────

        /// <param name="count">Soldati del reggimento; -1 = reggimento pieno della classe.</param>
        public SimRegiment SpawnRegiment(int team, UnitClass cls, Vec2 center, Vec2 facing, int count = -1, bool oversize = false)
        {
            var civ = Teams[team].Civ;
            var st = civ.Stats(cls);
            facing = Vec2.NormalizeSafe(facing, new Vec2(0f, 1f));
            ushort id = _nextRegimentId++;
            // oversize: solo la battaglia campale, dove il moltiplicatore di budget della civiltà può riempire i reggimenti oltre la dimensione normale
            int n = count > 0 ? (oversize ? count : Math.Min(count, st.RegimentSize)) : st.RegimentSize;
            float spacing = Formation.SpacingFor(st.Archetype);
            int cols = Formation.ColumnsFor(n, st.Archetype);

            var reg = new SimRegiment
            {
                Id = id, Team = team, Class = cls, Archetype = st.Archetype, St = st, UpkeepMul = civ.UpkeepMultiplier,
                Anchor = center, Facing = facing, DesiredFacing = facing, Centroid = center,
                Alive = n, MaxSoldiers = n, FormationSize = n, Columns = cols, Spacing = spacing,
                Mode = RegimentMode.Fermo, EnemyPos = center, EnemyDistance = float.MaxValue,
                VolleyTimer = Hash.Range(_salt ^ id, 1u, 0f, Math.Max(0.1f, st.RangedInterval)),
            };
            Regiments.Add(reg);
            _everRaised.Add(reg);

            EnsureSoldierCapacity(_n + n);
            for (int i = 0; i < n; i++)
            {
                var pos = Formation.SlotPosition(center, facing, cols, n, spacing, i);
                int k = _n++;
                _px[k] = pos.X; _py[k] = pos.Y;
                _hp[k] = st.Health;
                _cd[k] = Hash.Range(_salt ^ _nextSoldierId, 2u, 0f, st.MeleeInterval);
                _run[k] = 0f;
                _stk[k] = 0f; _dtt[k] = 0f;
                _slot[k] = i;
                _lastVolley[k] = 0;
                _id[k] = _nextSoldierId++;
                _reg[k] = reg;
            }

            if (Settings.RecordEvents)
                Events.Add(ReplayEvent.RegimentRaised(Time, id, (byte)team, (byte)cls, (ushort)Math.Min(n, 65535)));
            return reg;
        }

        /// <summary>
        /// Schieramento classico: fanteria e picchieri al centro, arcieri dietro, cavalleria sulle ali.
        /// L'unità speciale si schiera secondo il suo archetipo.
        /// </summary>
        struct BattleEntry { public UnitClass C; public int N; } // N = unità del reggimento (può superare la dimensione normale)

        /// <summary>
        /// Esercito della battaglia campale a parità di risorse. Il budget (<paramref name="total"/> × <see cref="GameRules.BattleRegimentBudget"/>
        /// × <see cref="CivDefinition.BattleBudget"/>) si divide fra le classi secondo la composizione della civiltà, a unità: ogni classe riceve
        /// la sua quota e le unità che avanzano vanno alle classi più sotto la quota, così l'esercito costa il budget a meno di un'unità.
        /// Il numero di reggimenti per classe si calcola invece sul budget comune, senza il moltiplicatore della civiltà, e le unità si
        /// dividono in parti uguali fra quei reggimenti (anche oltre la dimensione normale): così il moltiplicatore cambia solo la forza
        /// dei reggimenti e non lo schieramento. Fino a dicembre 2026 si divideva a reggimenti interi più uno parziale: ogni reggimento in più
        /// o in meno spostava tutta la linea (le posizioni vanno per indice), e un budget diverso dello 0,6% portava il Grifone dal 42% al
        /// 64% delle battaglie vinte, anche nel verso sbagliato.
        /// </summary>
        List<BattleEntry> BattleArmy(CivDefinition civ, int total)
        {
            var mix = civ.AiComposition;
            if (Settings.BattleSameMix)
            {
                mix = new float[mix.Length];
                foreach (var cv in Civilizations.All) for (int c = 0; c < mix.Length; c++) mix[c] += cv.AiComposition[c] / Civilizations.All.Length;
            }
            int nc = mix.Length;
            var cost = new float[nc];
            var size = new int[nc];
            float common = total * GameRules.BattleRegimentBudget, wsum = 0f;
            for (int c = 0; c < nc; c++)
            {
                var st = civ.Stats((UnitClass)c);
                cost[c] = st.CostFood + st.CostWood + st.CostGold;
                size[c] = Math.Max(1, st.RegimentSize);
                wsum += mix[c] * cost[c];
            }
            var refUnits = UnitQuota(mix, cost, size, common, wsum);
            var units = UnitQuota(mix, cost, size, common * civ.BattleBudget, wsum);
            var list = new List<BattleEntry>();
            for (int c = 0; c < nc; c++)
            {
                if (units[c] <= 0) continue;
                int regs = Math.Max(1, (int)Math.Round(refUnits[c] / (double)size[c], MidpointRounding.AwayFromZero));
                regs = Math.Min(regs, units[c]);
                for (int k = 0; k < regs; k++)
                    list.Add(new BattleEntry { C = (UnitClass)c, N = units[c] / regs + (k < units[c] % regs ? 1 : 0) });
            }
            return list;
        }

        /// <summary>Unità per classe con il budget dato: quote proporzionali alla composizione, poi le unità avanzate alle classi più sotto quota.</summary>
        static int[] UnitQuota(float[] mix, float[] cost, int[] size, float budget, float wsum)
        {
            int nc = mix.Length;
            var target = new float[nc];
            var units = new int[nc];
            float spent = 0f;
            for (int c = 0; c < nc; c++)
            {
                target[c] = mix[c] * budget / Math.Max(1f, wsum) * size[c];
                units[c] = (int)Math.Floor(target[c] + 1e-4f);
                spent += units[c] * cost[c] / size[c];
            }
            for (int guard = 0; guard < 1000; guard++)
            {
                int best = -1;
                for (int c = 0; c < nc; c++)
                    if (mix[c] > 0f && cost[c] / size[c] <= budget - spent + 1e-3f && (best < 0 || target[c] - units[c] > target[best] - units[best])) best = c;
                if (best < 0) break;
                units[best]++; spent += cost[best] / size[best];
            }
            return units;
        }

        /// <summary>Costo totale (cibo + legno + oro) dell'esercito schierato in battaglia campale da una squadra.</summary>
        public float BattleArmyCost(int team)
        {
            float sum = 0f;
            foreach (var r in Regiments)
                if (r.Team == team) sum += (r.St.CostFood + r.St.CostWood + r.St.CostGold) * r.MaxSoldiers / Math.Max(1, r.St.RegimentSize);
            return sum;
        }

        void DeployBattleArmy(int team, CivDefinition civ, int total, Vec2 center, Vec2 facing)
        {
            var classes = BattleArmy(civ, total);
            var specialArch = civ.Stats(UnitClass.Speciale).Archetype;
            bool specialInLine = specialArch == UnitClass.FanteriaPesante || specialArch == UnitClass.Picchieri;
            // Fanteria (anche leggera) e picchieri in linea, tiratori dietro, cavalleria ai fianchi, assedio in fondo.
            // Prima di dicembre 2026 fanteria leggera e assedio, pur nella composizione, non si schieravano affatto.
            var front = classes.FindAll(e => e.C != UnitClass.Speciale && !GameRules.IsSiegeClass(e.C) && (civ.Stats(e.C).Archetype == UnitClass.FanteriaPesante || civ.Stats(e.C).Archetype == UnitClass.Picchieri));
            var siege = classes.FindAll(e => GameRules.IsSiegeClass(e.C));
            var specials = classes.FindAll(e => e.C == UnitClass.Speciale);
            var back = classes.FindAll(e => !GameRules.IsSiegeClass(e.C) && civ.Stats(e.C).Archetype == UnitClass.Arcieri);
            var flank = classes.FindAll(e => civ.Stats(e.C).Archetype == UnitClass.CavalleriaPesante);
            // Prima la fanteria, poi i picchieri: la linea li alterna
            front.Sort((a, b) => { int ka = civ.Stats(a.C).Archetype == UnitClass.Picchieri ? 1 : 0, kb = civ.Stats(b.C).Archetype == UnitClass.Picchieri ? 1 : 0; return ka != kb ? ka.CompareTo(kb) : a.C.CompareTo(b.C); });
            var mixed = new List<BattleEntry>();
            int fi = 0, pi = front.FindIndex(e => civ.Stats(e.C).Archetype == UnitClass.Picchieri);
            if (pi < 0) pi = front.Count;
            int fEnd = pi;
            while (fi < fEnd || pi < front.Count)
            {
                if (fi < fEnd) mixed.Add(front[fi++]);
                if (pi < front.Count) mixed.Add(front[pi++]);
            }
            if (specialInLine) mixed.InsertRange(mixed.Count / 2, specials);

            var right = SideOf(team, facing);
            const float frontStep = 46f, backStep = 38f, flankStep = 42f;
            const int perRow = 8;
            for (int k = 0; k < mixed.Count; k++)
            {
                int row = k / perRow, col = k % perRow;
                int inRow = Math.Min(perRow, mixed.Count - row * perRow);
                float lat = (col - (inRow - 1) * 0.5f) * frontStep;
                SpawnRegiment(team, mixed[k].C, Free(team, center + right * lat - facing * (row * 30f)), facing, mixed[k].N, oversize: true);
            }
            int frontRows = (mixed.Count + perRow - 1) / perRow;
            for (int k = 0; k < back.Count; k++)
            {
                int row = k / perRow, col = k % perRow;
                int inRow = Math.Min(perRow, back.Count - row * perRow);
                float lat = (col - (inRow - 1) * 0.5f) * backStep;
                SpawnRegiment(team, back[k].C, Free(team, center + right * lat - facing * (frontRows * 30f + 25f + row * 26f)), facing, back[k].N, oversize: true);
            }
            int backRows = (back.Count + perRow - 1) / perRow;
            for (int k = 0; k < siege.Count; k++)
            {
                int row = k / perRow, col = k % perRow;
                int inRow = Math.Min(perRow, siege.Count - row * perRow);
                float lat = (col - (inRow - 1) * 0.5f) * backStep;
                SpawnRegiment(team, siege[k].C, Free(team, center + right * lat - facing * (frontRows * 30f + 25f + backRows * 26f + 20f + row * 20f)), facing, siege[k].N, oversize: true);
            }
            float edge = Math.Min(perRow, Math.Max(1, mixed.Count)) * frontStep * 0.5f + 45f;
            for (int k = 0; k < flank.Count; k++)
            {
                int side = k % 2 == 0 ? -1 : 1;
                int idx = k / 2;
                float lat = side * (edge + idx * flankStep);
                SpawnRegiment(team, flank[k].C, Free(team, center + right * lat - facing * 10f), facing, flank[k].N, oversize: true);
            }
        }

        /// <summary>
        /// Punto di schieramento: spostato a caso secondo il seme (±12 m di lato, ±8 m in profondità) e portato sul terreno libero
        /// (sulle mappe con rocce sparse alcuni posti cadevano dentro un pilastro). Senza variazione ogni seme dava la stessa battaglia
        /// e il tasso di vittoria saltava da un estremo all'altro per minime differenze di budget.
        /// </summary>
        /// <summary>
        /// Lato "destro" speculare: le mappe sono simmetriche rispetto a x = 0 con le squadre ai due lati, quindi ogni scelta
        /// laterale della squadra 1 deve essere lo specchio di quella della squadra 0, non la sua rotazione. Con <see cref="Formation.Right"/>
        /// la squadra 0 metteva il primo edificio, la prima fattoria e il primo candidato di corsia a sud e la squadra 1 a nord:
        /// a parità di civiltà le due partite non erano speculari e il lato ovest vinceva il 57–59% degli scontri speculari.
        /// </summary>
        Vec2 SideOf(int team, Vec2 dir) { var r = Formation.Right(dir); return Hand(team) > 0f ? r : -r; }

        /// <summary>+1 per la squadra a ovest, −1 per quella a est: segno degli scarti angolari nelle ricerche di posto.</summary>
        float Hand(int team) { return Teams[team].CapitalPos.X <= 0f ? 1f : -1f; }

        Vec2 Free(int team, Vec2 p)
        {
            uint k = (uint)(team * 977 + _deployIndex++);
            var right = new Vec2(1f, 0f);
            var fwd = new Vec2(0f, 1f);
            p += right * Hash.Range(_salt ^ 0xD3A1u, k * 2u, -12f, 12f) + fwd * Hash.Range(_salt ^ 0xD3A1u, k * 2u + 1u, -8f, 8f);
            return NavFor[team].FreePoint(p);
        }
        int _deployIndex;
    }
}
