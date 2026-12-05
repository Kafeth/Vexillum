using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    public struct MatchSettings
    {
        public string PlayerCiv;
        public string AiCiv;
        /// <summary>Battaglia campale: grandi eserciti schierati, nessuna fase di costruzione.</summary>
        public bool BattleMode;
        /// <summary>Reggimenti per schieramento in battaglia campale.</summary>
        public int BattleRegiments;
        public int Seed;
    }

    /// <summary>Crea e distrugge le entità di una partita.</summary>
    public static class MatchSetup
    {
        public static void StartMatch(MatchSettings s)
        {
            if (!MatchContext.HasWorld) return;
            var em = MatchContext.EntityManager;
            ReplayRecorderSystem.StopActive("nuova partita");
            Cleanup(em);
            MatchContext.Reset();

            var map = MapGenerator.Generate(s.Seed, 2);
            MatchContext.Map = map;
            MatchContext.Seed = s.Seed;
            MatchContext.BattleMode = s.BattleMode;
            MatchContext.PlayerTeam = 0;
            MatchContext.Civs = new[] { Civilizations.Get(s.PlayerCiv), Civilizations.Get(s.AiCiv) };
            MatchContext.TeamColors = new[] { MatchContext.DefaultColors[0], MatchContext.DefaultColors[1] };
            MatchContext.Teams = new[]
            {
                new ReplayTeamInfo { Name = "Giocatore", CivId = s.PlayerCiv, Color = MatchContext.ColorHex(MatchContext.TeamColors[0]), IsAI = false },
                new ReplayTeamInfo { Name = "IA", CivId = s.AiCiv, Color = MatchContext.ColorHex(MatchContext.TeamColors[1]), IsAI = true },
            };

            // Stato della partita
            var stateEntity = em.CreateEntity(typeof(GameState));
            em.SetComponentData(stateEntity, new GameState { Time = 0f, Winner = ReplayFormat.NoTeam, PlayerTeam = 0, TeamCount = 2, BattleMode = s.BattleMode });
            em.AddBuffer<GameEvent>(stateEntity);
            MatchContext.StateEntity = stateEntity;

            var arrows = em.CreateEntity(typeof(ArrowStore));
            em.AddBuffer<ArrowElement>(arrows);

            // Regioni
            foreach (var r in map.Regions)
            {
                var e = em.CreateEntity(typeof(RegionData));
                byte owner = r.CapitalOf >= 0 ? (byte)r.CapitalOf : ReplayFormat.NoTeam;
                em.SetComponentData(e, new RegionData
                {
                    Id = r.Id, Kind = r.Kind, Position = new float2(r.X, r.Z),
                    CapitalOf = r.CapitalOf >= 0 ? (byte)r.CapitalOf : ReplayFormat.NoTeam,
                    Owner = owner, CapturingTeam = ReplayFormat.NoTeam, Progress = 0f,
                    FarmSlots = GameRules.FarmSlots(r.Kind, r.CapitalOf >= 0),
                    Farms = r.CapitalOf >= 0 ? GameRules.StartFarms : 0,
                });
            }

            // Squadre
            MatchContext.TeamEntities = new Entity[2];
            for (int t = 0; t < 2; t++)
            {
                var civ = MatchContext.Civs[t];
                var cap = map.Regions[map.Capitals[t]];
                var e = em.CreateEntity(typeof(TeamData));
                em.SetComponentData(e, new TeamData
                {
                    Team = (byte)t, CivIndex = (byte)Civilizations.IndexOf(civ.Id), IsAI = t != MatchContext.PlayerTeam,
                    Food = GameRules.StartFood, Wood = GameRules.StartWood, Gold = GameRules.StartGold,
                    FoodMul = civ.FoodProduction, WoodMul = civ.WoodProduction, GoldMul = civ.GoldProduction,
                    UpkeepMul = civ.UpkeepMultiplier,
                    CapitalRegion = cap.Id, CapitalPos = new float2(cap.X, cap.Z),
                    // In battaglia campale tutte le unità sono disponibili
                    Tier = s.BattleMode ? GameRules.MaxTier : GameRules.StartTier,
                });
                em.AddBuffer<RecruitOrder>(e);
                MatchContext.TeamEntities[t] = e;
            }

            // Eserciti iniziali
            for (int t = 0; t < 2; t++)
            {
                var civ = MatchContext.Civs[t];
                var cap = map.Regions[map.Capitals[t]];
                float2 capPos = new float2(cap.X, cap.Z);
                float2 toCenter = math.normalizesafe(-capPos, new float2(0f, 1f));
                if (s.BattleMode)
                {
                    float2 armyCenter = toCenter * -230f; // a 230 m dal centro, dalla propria parte
                    DeployBattleArmy(em, t, civ, math.max(4, s.BattleRegiments), armyCenter, toCenter);
                }
                else
                {
                    // Si parte da zero: nessun reggimento iniziale
                }
            }

            ReplayRecorderSystem.BeginNew();
            MatchContext.Running = true;
            MatchContext.TerritoryDirty = true;
            var player = map.Regions[map.Capitals[MatchContext.PlayerTeam]];
            float2 focus = s.BattleMode
                ? math.normalizesafe(-new float2(player.X, player.Z)) * -230f
                : new float2(player.X, player.Z) * 0.85f;
            CameraRig.FocusOn(focus, s.BattleMode ? 420f : 260f);
        }

        /// <summary>
        /// Schieramento classico: fanteria e picchieri al centro, arcieri dietro, cavalleria sulle ali.
        /// L'unità speciale si schiera secondo il suo archetipo (la fanteria scelta al centro della linea).
        /// </summary>
        static void DeployBattleArmy(EntityManager em, int team, CivDefinition civ, int total, float2 center, float2 facing)
        {
            var classes = new List<UnitClass>();
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                int count = (int)math.round(civ.AiComposition[c] * total);
                for (int k = 0; k < count; k++) classes.Add((UnitClass)c);
            }
            var specialArch = civ.Stats(UnitClass.Speciale).Archetype;
            bool specialInLine = specialArch == UnitClass.FanteriaPesante || specialArch == UnitClass.Picchieri;
            var front = classes.FindAll(c => c == UnitClass.FanteriaPesante || c == UnitClass.Picchieri);
            var specials = classes.FindAll(c => c == UnitClass.Speciale);
            var back = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.Arcieri);
            var flank = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.CavalleriaPesante);
            // Alterna fanteria e picchieri nella linea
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

            float2 right = Formation.Right(facing);
            const float frontStep = 46f, backStep = 38f, flankStep = 42f;
            int perRow = 12;
            for (int k = 0; k < mixed.Count; k++)
            {
                int row = k / perRow, col = k % perRow;
                int inRow = math.min(perRow, mixed.Count - row * perRow);
                float lat = (col - (inRow - 1) * 0.5f) * frontStep;
                Spawner.SpawnRegiment(em, team, mixed[k], center + right * lat - facing * (row * 30f), facing, 0f);
            }
            int frontRows = (mixed.Count + perRow - 1) / perRow;
            for (int k = 0; k < back.Count; k++)
            {
                int row = k / perRow, col = k % perRow;
                int inRow = math.min(perRow, back.Count - row * perRow);
                float lat = (col - (inRow - 1) * 0.5f) * backStep;
                Spawner.SpawnRegiment(em, team, back[k], center + right * lat - facing * (frontRows * 30f + 25f + row * 26f), facing, 0f);
            }
            float edge = math.min(perRow, math.max(1, mixed.Count)) * frontStep * 0.5f + 45f;
            for (int k = 0; k < flank.Count; k++)
            {
                int side = k % 2 == 0 ? -1 : 1;
                int idx = k / 2;
                float lat = side * (edge + idx * flankStep);
                Spawner.SpawnRegiment(em, team, flank[k], center + right * lat - facing * 10f, facing, 0f);
            }
        }

        /// <summary>Distrugge tutte le entità della partita (lascia intatte quelle interne di Entities).</summary>
        public static void Cleanup(EntityManager em)
        {
            Destroy<Soldier>(em);
            Destroy<Regiment>(em);
            Destroy<RegionData>(em);
            Destroy<TeamData>(em);
            Destroy<ArrowStore>(em);
            Destroy<GameState>(em);
            MatchContext.Running = false;
        }

        static void Destroy<T>(EntityManager em) where T : unmanaged, IComponentData
        {
            var q = em.CreateEntityQuery(ComponentType.ReadOnly<T>());
            em.DestroyEntity(q);
            q.Dispose();
        }

        /// <summary>Ordina un reclutamento per la squadra se le risorse bastano. Restituisce false se non può.</summary>
        public static bool TryRecruit(EntityManager em, int team, UnitClass cls)
        {
            if (team < 0 || team >= MatchContext.TeamEntities.Length) return false;
            var e = MatchContext.TeamEntities[team];
            if (!em.Exists(e)) return false;
            var td = em.GetComponentData<TeamData>(e);
            var st = MatchContext.Civs[team].Stats(cls);
            if (st.Tier > td.Tier) return false;
            if (td.Food < st.CostFood || td.Wood < st.CostWood || td.Gold < st.CostGold) return false;
            var queue = em.GetBuffer<RecruitOrder>(e);
            if (queue.Length >= 8) return false;
            // Tetto di popolazione (come nel simulatore): unità vive più reggimenti in coda
            int pop = 0;
            using (var q = em.CreateEntityQuery(ComponentType.ReadOnly<Regiment>()))
            using (var regs = q.ToComponentDataArray<Regiment>(Unity.Collections.Allocator.Temp))
                foreach (var r in regs) if (r.Team == team) pop += r.Alive;
            for (int i = 0; i < queue.Length; i++) pop += MatchContext.Civs[team].Stats(queue[i].Class).RegimentSize;
            if (pop + st.RegimentSize > GameRules.PopulationCap) return false;
            td.Food -= st.CostFood;
            td.Wood -= st.CostWood;
            td.Gold -= st.CostGold;
            em.SetComponentData(e, td);
            queue = em.GetBuffer<RecruitOrder>(e);
            queue.Add(new RecruitOrder { Class = cls, TimeLeft = st.RecruitTime, TotalTime = st.RecruitTime });
            return true;
        }

        /// <summary>Avvia l'evoluzione del municipio al tier successivo se le risorse bastano (costo pagato subito).</summary>
        public static bool TryUpgradeTier(EntityManager em, int team)
        {
            if (team < 0 || team >= MatchContext.TeamEntities.Length) return false;
            var e = MatchContext.TeamEntities[team];
            if (!em.Exists(e)) return false;
            var td = em.GetComponentData<TeamData>(e);
            if (td.Tier >= GameRules.MaxTier || td.TierTimeLeft > 0f) return false;
            if (!GameRules.TierUpgrade(td.Tier + 1, out float f, out float w, out float i, out float seconds)) return false;
            if (td.Food < f || td.Wood < w || td.Gold < i) return false;
            td.Food -= f;
            td.Wood -= w;
            td.Gold -= i;
            td.TierTimeLeft = td.TierTotalTime = seconds;
            em.SetComponentData(e, td);
            return true;
        }

        /// <summary>Trova l'entità della regione con l'id dato.</summary>
        public static Entity RegionEntity(EntityManager em, int regionId)
        {
            var q = em.CreateEntityQuery(ComponentType.ReadOnly<RegionData>());
            var entities = q.ToEntityArray(Unity.Collections.Allocator.Temp);
            var data = q.ToComponentDataArray<RegionData>(Unity.Collections.Allocator.Temp);
            q.Dispose();
            for (int i = 0; i < data.Length; i++)
                if (data[i].Id == regionId) return entities[i];
            return Entity.Null;
        }

        /// <summary>
        /// Avvia la costruzione di una fattoria in una regione propria con posti liberi
        /// (una alla volta per regione, legno pagato subito).
        /// </summary>
        public static bool TryBuildFarm(EntityManager em, int team, int regionId)
        {
            if (team < 0 || team >= MatchContext.TeamEntities.Length) return false;
            var re = RegionEntity(em, regionId);
            if (re == Entity.Null) return false;
            var rd = em.GetComponentData<RegionData>(re);
            if (rd.Owner != team || rd.FarmBuildLeft > 0f || rd.Farms >= rd.FarmSlots) return false;
            var te = MatchContext.TeamEntities[team];
            var td = em.GetComponentData<TeamData>(te);
            if (td.Wood < GameRules.FarmCostWood) return false;
            td.Wood -= GameRules.FarmCostWood;
            em.SetComponentData(te, td);
            rd.FarmBuildLeft = GameRules.FarmBuildTime;
            em.SetComponentData(re, rd);
            MatchContext.TerritoryDirty = true;
            return true;
        }

        /// <summary>Annulla l'evoluzione in corso e rimborsa il costo.</summary>
        public static void CancelTierUpgrade(EntityManager em, int team)
        {
            var e = MatchContext.TeamEntities[team];
            var td = em.GetComponentData<TeamData>(e);
            if (td.TierTimeLeft <= 0f) return;
            if (GameRules.TierUpgrade(td.Tier + 1, out float f, out float w, out float i, out _))
            {
                td.Food += f;
                td.Wood += w;
                td.Gold += i;
            }
            td.TierTimeLeft = td.TierTotalTime = 0f;
            em.SetComponentData(e, td);
        }

        /// <summary>Annulla l'ultimo reclutamento in coda e rimborsa il costo.</summary>
        public static void CancelLastRecruit(EntityManager em, int team)
        {
            var e = MatchContext.TeamEntities[team];
            var queue = em.GetBuffer<RecruitOrder>(e);
            if (queue.Length == 0) return;
            var o = queue[queue.Length - 1];
            queue.RemoveAt(queue.Length - 1);
            var st = MatchContext.Civs[team].Stats(o.Class);
            var td = em.GetComponentData<TeamData>(e);
            td.Food += st.CostFood;
            td.Wood += st.CostWood;
            td.Gold += st.CostGold;
            em.SetComponentData(e, td);
        }
    }
}
