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
        public readonly NavGrid[] NavFor = new NavGrid[2];
        readonly List<SimBuilding>[] _walls = { new List<SimBuilding>(), new List<SimBuilding>() };
        bool _wallsDirty;
        public readonly SimTeam[] Teams = new SimTeam[2];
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
            Map = MapLibrary.Get(settings.MapId);
            NavFor[0] = new NavGrid(Map);
            NavFor[1] = new NavGrid(Map);
            DepositOwner = new SimBuilding[Map.Deposits.Length];
            var civs = new[] { Civilizations.Get(settings.CivA), Civilizations.Get(settings.CivB) };

            for (int t = 0; t < 2; t++)
            {
                var pos = new Vec2(Map.StartX[t], Map.StartZ[t]);
                Teams[t] = new SimTeam
                {
                    Index = t, Civ = civs[t],
                    Food = GameRules.StartFood, Wood = GameRules.StartWood, Gold = GameRules.StartGold,
                    CapitalPos = pos,
                    AutoGroup = !settings.NoAi, // con l'IA i gruppi si trasformano da soli in reggimenti pieni
                    Tier = settings.BattleMode ? GameRules.MaxTier : GameRules.StartTier,
                };
                Teams[t].Municipio = AddBuilding(t, BuildingKind.Municipio, pos, true, -1);
            }

            for (int t = 0; t < 2; t++)
            {
                var civ = civs[t];
                var capPos = Teams[t].CapitalPos;
                var toEnemy = Vec2.NormalizeSafe(Teams[1 - t].CapitalPos - capPos, new Vec2(1f, 0f));
                if (settings.BattleMode)
                {
                    var armyCenter = new Vec2(capPos.X > 0f ? 100f : -100f, 0f);
                    DeployBattleArmy(t, civ, Math.Max(4, settings.BattleRegiments), armyCenter, toEnemy);
                }
                else
                {
                    // Si parte da zero: solo il Municipio e due fattorie, nessun soldato
                    PlaceStartFarms(t, toEnemy);
                }
            }
        }

        void PlaceStartFarms(int t, Vec2 toEnemy)
        {
            var right = Formation.Right(toEnemy);
            var basePos = Teams[t].CapitalPos;
            for (int k = 0; k < 2; k++)
            {
                var p = basePos - toEnemy * 34f + right * ((k == 0 ? -1 : 1) * 14f);
                AddBuilding(t, BuildingKind.Fattoria, p, true, -1);
            }
        }

        SimBuilding AddBuilding(int team, BuildingKind kind, Vec2 pos, bool complete, int deposit)
        {
            GameRules.BuildingCostFull(kind, out float wood, out float goldCost, out float seconds);
            float maxHp = BuildingMaxHpFor(team, kind, 1);
            var b = new SimBuilding
            {
                Id = _nextBuildingId++, Team = team, Kind = kind, Pos = pos, MaxHp = maxHp,
                Radius = GameRules.BuildingRadiusOf(kind), Complete = complete, Deposit = deposit,
                BuildTime = seconds, BuildLeft = complete ? 0f : seconds,
                Hp = complete ? maxHp : maxHp * GameRules.BuildingStartHpFraction,
            };
            Buildings.Add(b);
            _everBuilt.Add(b);
            if (deposit >= 0) DepositOwner[deposit] = b;
            if (kind == BuildingKind.Muro) { _walls[team].Add(b); _wallsDirty = true; }
            return b;
        }
        readonly List<SimBuilding> _everBuilt = new List<SimBuilding>();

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
            EconomyUpdate(_dt);
            IntelUpdate(_dt);
            CommandUpdate();
            AIUpdate(_dt);
            StepCount++;
            if (StepCount % 100 == 0) SampleStats();
        }

        // Statistiche di gestione campionate ogni 10 s: scorte, edifici di produzione fermi, tempo al tetto, unità sulla mappa
        readonly double[] _statStock = new double[2], _statIdle = new double[2], _statCap = new double[2], _statFree = new double[2], _statIdleAfford = new double[2];
        readonly int[] _statFreeN = new int[2];
        readonly double[] _statWhy = new double[4];
        int _statSamples, _statPeakUnits;

        void SampleStats()
        {
            _statSamples++;
            int units = 0;
            foreach (var r in Regiments) if (r.Alive > 0) units += r.Alive;
            if (units > _statPeakUnits) _statPeakUnits = units;
            for (int t = 0; t < 2; t++)
            {
                var td = Teams[t];
                _statStock[t] += td.Food + td.Wood + td.Gold;
                int prod = 0, idle = 0, idleAfford = 0;
                var whyN = new int[4];
                foreach (var b in Buildings)
                    if (b.Team == t && IsProducer(b)) { prod++; if (b.Training < 0) { idle++; if (CanAffordAt(td, b.Kind)) { idleAfford++; whyN[IdleReason(t, td, b)]++; } } }
                if (prod > 0) { _statIdle[t] += idle / (double)prod; _statIdleAfford[t] += idleAfford / (double)prod; for (int k = 0; k < 4; k++) _statWhy[k] += whyN[k] / (double)prod / 2.0; }
                int pop = PopulationOf(t);
                if (pop >= PopCap * 0.97f) _statCap[t] += 1.0;
                if (pop < PopCap * 0.9f) { _statFree[t] += td.Food + td.Wood + td.Gold; _statFreeN[t]++; }
            }
        }

        int IdleReason(int t, SimTeam td, SimBuilding b)
        {
            if (PopulationOf(t) >= PopCap) return 0;
            if (b.TrainQueue.Count > 0)
            {
                var st = td.Civ.Stats(b.TrainQueue[0]);
                GameRules.UnitCost(st, out float f, out float w, out float g);
                bool raw = td.Food >= f && td.Wood >= w && td.Gold >= g;
                return raw ? 1 : 2; // pagabile ma sotto la riserva, oppure non pagabile
            }
            return td.ReserveFood + td.ReserveWood + td.ReserveGold > 0f ? 1 : 3;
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
            var res = new SimResult { Winner = Winner, Time = Time, Reason = EndReason };
            res.PeakUnits = _statPeakUnits;
            for (int t = 0; t < 2; t++) res.Traded[t] = Teams[t].Traded[0] + Teams[t].Traded[1] + Teams[t].Traded[2];
            for (int t = 0; t < 2 && _statSamples > 0; t++)
            {
                res.AvgStock[t] = (float)(_statStock[t] / _statSamples);
                res.IdleProducers[t] = (float)(_statIdle[t] / _statSamples);
                res.IdleAfford[t] = (float)(_statIdleAfford[t] / _statSamples);
                if (t == 0) for (int k = 0; k < 4; k++) res.IdleWhy[k] = (float)(_statWhy[k] / _statSamples);
                res.AtCap[t] = (float)(_statCap[t] / _statSamples);
                if (_statFreeN[t] > 0) res.FreeStock[t] = (float)(_statFree[t] / _statFreeN[t]);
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
            for (int t = 0; t < 2; t++)
            {
                res.SoldiersLeft[t] = Teams[t].Soldiers;
                res.FinalTier[t] = Teams[t].Tier;
                res.Flanks[t] = _aiLaneCount[t];
            }
            for (int tt = 0; tt < 2; tt++) for (int u = 0; u < GameRules.UpgradeLines; u++) res.Upgrades[tt, u] = Teams[tt].Upgrade[u];
            for (int tt = 0; tt < 2; tt++) for (int u = 0; u < GameRules.TechCount; u++) res.Techs[tt, u] = Teams[tt].Techs[u];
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
        public SimRegiment SpawnRegiment(int team, UnitClass cls, Vec2 center, Vec2 facing, int count = -1)
        {
            var civ = Teams[team].Civ;
            var st = civ.Stats(cls);
            facing = Vec2.NormalizeSafe(facing, new Vec2(0f, 1f));
            ushort id = _nextRegimentId++;
            int n = count > 0 ? Math.Min(count, st.RegimentSize) : st.RegimentSize;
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
        void DeployBattleArmy(int team, CivDefinition civ, int total, Vec2 center, Vec2 facing)
        {
            var classes = new List<UnitClass>();
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                int count = (int)Math.Round(civ.AiComposition[c] * total);
                for (int k = 0; k < count; k++) classes.Add((UnitClass)c);
            }
            var specialArch = civ.Stats(UnitClass.Speciale).Archetype;
            bool specialInLine = specialArch == UnitClass.FanteriaPesante || specialArch == UnitClass.Picchieri;
            var front = classes.FindAll(c => c == UnitClass.FanteriaPesante || c == UnitClass.Picchieri);
            var specials = classes.FindAll(c => c == UnitClass.Speciale);
            var back = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.Arcieri);
            var flank = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.CavalleriaPesante);
            front.Sort((a, b) => a.CompareTo(b));
            var mixed = new List<UnitClass>();
            int fi = 0, pi = front.FindIndex(c => c == UnitClass.Picchieri);
            if (pi < 0) pi = front.Count;
            int fEnd = pi;
            while (fi < fEnd || pi < front.Count)
            {
                if (fi < fEnd) mixed.Add(front[fi++]);
                if (pi < front.Count) mixed.Add(front[pi++]);
            }
            if (specialInLine) mixed.InsertRange(mixed.Count / 2, specials);

            var right = Formation.Right(facing);
            const float frontStep = 46f, backStep = 38f, flankStep = 42f;
            const int perRow = 8;
            for (int k = 0; k < mixed.Count; k++)
            {
                int row = k / perRow, col = k % perRow;
                int inRow = Math.Min(perRow, mixed.Count - row * perRow);
                float lat = (col - (inRow - 1) * 0.5f) * frontStep;
                SpawnRegiment(team, mixed[k], center + right * lat - facing * (row * 30f), facing);
            }
            int frontRows = (mixed.Count + perRow - 1) / perRow;
            for (int k = 0; k < back.Count; k++)
            {
                int row = k / perRow, col = k % perRow;
                int inRow = Math.Min(perRow, back.Count - row * perRow);
                float lat = (col - (inRow - 1) * 0.5f) * backStep;
                SpawnRegiment(team, back[k], center + right * lat - facing * (frontRows * 30f + 25f + row * 26f), facing);
            }
            float edge = Math.Min(perRow, Math.Max(1, mixed.Count)) * frontStep * 0.5f + 45f;
            for (int k = 0; k < flank.Count; k++)
            {
                int side = k % 2 == 0 ? -1 : 1;
                int idx = k / 2;
                float lat = side * (edge + idx * flankStep);
                SpawnRegiment(team, flank[k], center + right * lat - facing * 10f, facing);
            }
        }
    }
}
