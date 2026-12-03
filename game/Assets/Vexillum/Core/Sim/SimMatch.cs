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
        public readonly MapDefinition Map;
        public readonly SimTeam[] Teams = new SimTeam[2];
        public readonly SimRegion[] Regions;
        public readonly List<SimRegiment> Regiments = new List<SimRegiment>();
        readonly List<SimRegiment> _everRaised = new List<SimRegiment>();
        public readonly List<ReplayEvent> Events = new List<ReplayEvent>();

        public float Time;
        public bool Over;
        public int Winner = -1;
        public string EndReason = "";
        public long StepCount;
        readonly float _dt;
        ushort _nextRegimentId = 1;
        uint _nextSoldierId = 1;

        public SimMatch(SimSettings settings)
        {
            Settings = settings;
            _dt = settings.Dt;
            Map = MapGenerator.Generate(settings.Seed, 2);
            var civs = new[] { Civilizations.Get(settings.CivA), Civilizations.Get(settings.CivB) };

            Regions = new SimRegion[Map.Regions.Length];
            foreach (var r in Map.Regions)
            {
                Regions[r.Id] = new SimRegion
                {
                    Id = r.Id, Kind = r.Kind, Pos = new Vec2(r.X, r.Z), CapitalOf = r.CapitalOf,
                    Owner = r.CapitalOf >= 0 ? r.CapitalOf : -1,
                    FarmSlots = GameRules.FarmSlots(r.Kind, r.CapitalOf >= 0),
                    Farms = r.CapitalOf >= 0 ? GameRules.StartFarms : 0,
                };
            }

            for (int t = 0; t < 2; t++)
            {
                var cap = Map.Regions[Map.Capitals[t]];
                Teams[t] = new SimTeam
                {
                    Index = t, Civ = civs[t],
                    Food = GameRules.StartFood, Wood = GameRules.StartWood, Gold = GameRules.StartGold,
                    CapitalRegion = cap.Id, CapitalPos = new Vec2(cap.X, cap.Z),
                    Tier = settings.BattleMode ? GameRules.MaxTier : GameRules.StartTier,
                };
            }

            for (int t = 0; t < 2; t++)
            {
                var civ = civs[t];
                var capPos = Teams[t].CapitalPos;
                var toCenter = Vec2.NormalizeSafe(-capPos, new Vec2(0f, 1f));
                if (settings.BattleMode)
                {
                    var armyCenter = toCenter * -230f;
                    DeployBattleArmy(t, civ, Math.Max(4, settings.BattleRegiments), armyCenter, toCenter);
                }
                else
                {
                    var front = capPos + toCenter * 70f;
                    var classes = civ.StartingArmy;
                    var right = Formation.Right(toCenter);
                    for (int i = 0; i < classes.Length; i++)
                    {
                        float lat = (i - (classes.Length - 1) * 0.5f) * 46f;
                        SpawnRegiment(t, classes[i], front + right * lat, toCenter);
                    }
                }
            }
        }

        // ───────────────────────── Esecuzione ─────────────────────────

        /// <summary>Esegue la partita fino alla fine o al tempo massimo.</summary>
        public SimResult Run()
        {
            while (!Over && Time < Settings.MaxSeconds) Step();
            return BuildResult();
        }

        public void Step()
        {
            if (Over) return;
            Time += _dt;
            RegimentUpdate(_dt);
            SoldierUpdate(_dt);
            TerritoryUpdate(_dt);
            AIUpdate(_dt);
            StepCount++;
        }

        public SimResult BuildResult()
        {
            var res = new SimResult { Winner = Winner, Time = Time, Reason = EndReason };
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
            }
            foreach (var reg in Regions)
                if (reg.Owner >= 0) res.RegionsHeld[reg.Owner]++;
            return res;
        }

        // ───────────────────────── Creazione ─────────────────────────

        public SimRegiment SpawnRegiment(int team, UnitClass cls, Vec2 center, Vec2 facing)
        {
            var civ = Teams[team].Civ;
            var st = civ.Stats(cls);
            facing = Vec2.NormalizeSafe(facing, new Vec2(0f, 1f));
            ushort id = _nextRegimentId++;
            int n = st.RegimentSize;
            float spacing = Formation.SpacingFor(st.Archetype);
            int cols = Formation.ColumnsFor(n, st.Archetype);

            var reg = new SimRegiment
            {
                Id = id, Team = team, Class = cls, Archetype = st.Archetype, St = st, UpkeepMul = civ.UpkeepMultiplier,
                Anchor = center, Facing = facing, DesiredFacing = facing, Centroid = center,
                Alive = n, MaxSoldiers = n, FormationSize = n, Columns = cols, Spacing = spacing,
                Mode = RegimentMode.Fermo, EnemyPos = center, EnemyDistance = float.MaxValue,
                VolleyTimer = Hash.Range(id, 1u, 0f, Math.Max(0.1f, st.RangedInterval)),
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
                _cd[k] = Hash.Range(_nextSoldierId, 2u, 0f, st.MeleeInterval);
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
            bool specialInLine = specialArch == UnitClass.Fanteria || specialArch == UnitClass.Picchieri;
            var front = classes.FindAll(c => c == UnitClass.Fanteria || c == UnitClass.Picchieri);
            var specials = classes.FindAll(c => c == UnitClass.Speciale);
            var back = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.Arcieri);
            var flank = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.Cavalleria);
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
            const int perRow = 12;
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

        // ───────────────────────── Ordini (giocatore o IA) ─────────────────────────

        /// <summary>Ordina un reclutamento se le risorse bastano.</summary>
        public bool TryRecruit(int team, UnitClass cls)
        {
            var td = Teams[team];
            var st = td.Civ.Stats(cls);
            if (st.Tier > td.Tier) return false;
            if (td.Food < st.CostFood || td.Wood < st.CostWood || td.Gold < st.CostGold) return false;
            if (td.Queue.Count >= 8) return false;
            td.Food -= st.CostFood;
            td.Wood -= st.CostWood;
            td.Gold -= st.CostGold;
            td.Queue.Add(new SimRecruit { Class = cls, TimeLeft = st.RecruitTime });
            return true;
        }

        /// <summary>Avvia l'evoluzione del municipio al tier successivo (costo pagato subito).</summary>
        public bool TryUpgradeTier(int team)
        {
            var td = Teams[team];
            if (td.Tier >= GameRules.MaxTier || td.TierTimeLeft > 0f) return false;
            if (!GameRules.TierUpgrade(td.Tier + 1, out float f, out float w, out float g, out float seconds)) return false;
            if (td.Food < f || td.Wood < w || td.Gold < g) return false;
            td.Food -= f; td.Wood -= w; td.Gold -= g;
            td.TierTimeLeft = td.TierTotalTime = seconds;
            return true;
        }

        /// <summary>Avvia una fattoria in una regione propria con posti liberi (una alla volta per regione, legno pagato subito).</summary>
        public bool TryBuildFarm(int team, int regionId)
        {
            var rd = Regions[regionId];
            if (rd.Owner != team || rd.FarmBuildLeft > 0f || rd.Farms >= rd.FarmSlots) return false;
            var td = Teams[team];
            if (td.Wood < GameRules.FarmCostWood) return false;
            td.Wood -= GameRules.FarmCostWood;
            rd.FarmBuildLeft = GameRules.FarmBuildTime;
            return true;
        }
    }
}
