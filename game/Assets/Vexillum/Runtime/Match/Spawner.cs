using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    /// <summary>Creazione di reggimenti e soldati (thread principale).</summary>
    public static class Spawner
    {
        public static EntityArchetype RegimentArchetype(EntityManager em)
        {
            return em.CreateArchetype(typeof(Regiment), typeof(RegimentOrder), typeof(RegimentStats), typeof(RegimentAccum));
        }

        public static EntityArchetype SoldierArchetype(EntityManager em)
        {
            return em.CreateArchetype(typeof(Soldier), typeof(SoldierMotion), typeof(SoldierCombat));
        }

        /// <summary>Crea un reggimento completo in formazione, centrato in <paramref name="center"/>.</summary>
        public static Entity SpawnRegiment(EntityManager em, int team, UnitClass cls, float2 center, float2 facing, float time)
        {
            var civ = MatchContext.Civs[team];
            var st = civ.Stats(cls);
            var teamData = em.GetComponentData<TeamData>(MatchContext.TeamEntities[team]);
            facing = math.normalizesafe(facing, new float2(0f, 1f));

            ushort id = MatchContext.NextRegimentId++;
            int n = st.RegimentSize;
            float spacing = Formation.SpacingFor(st.Archetype);
            int cols = Formation.ColumnsFor(n, st.Archetype);
            var rnd = Random.CreateFromIndex(id);

            var reg = em.CreateEntity(RegimentArchetype(em));
            em.SetComponentData(reg, new Regiment
            {
                Id = id, Team = (byte)team, Class = cls, Archetype = st.Archetype,
                Anchor = center, Facing = facing, DesiredFacing = facing, Centroid = center,
                Alive = n, LastAlive = n, MaxSoldiers = n, FormationSize = n, Columns = cols, Spacing = spacing,
                Morale = st.MoraleMax, Mode = RegimentMode.Fermo,
                Enemy = Entity.Null, EnemyPos = center, EnemyDistance = float.MaxValue,
                VolleyTimer = rnd.NextFloat(0f, math.max(0.1f, st.RangedInterval)),
            });
            em.SetComponentData(reg, new RegimentStats { Value = st, MoraleRecovery = teamData.MoraleRecovery, UpkeepMul = teamData.UpkeepMul });
            em.SetComponentData(reg, new RegimentOrder { Active = false, Target = Entity.Null });
            em.SetComponentData(reg, new RegimentAccum { Valid = false });

            var soldiers = em.CreateEntity(SoldierArchetype(em), n, Allocator.Temp);
            float heading = Formation.HeadingOf(facing);
            for (int i = 0; i < n; i++)
            {
                float2 pos = Formation.SlotPosition(center, facing, cols, n, spacing, i);
                em.SetComponentData(soldiers[i], new Soldier
                {
                    Regiment = reg, Id = MatchContext.NextSoldierId++, RegimentId = id, Slot = i, Team = (byte)team,
                    Archetype = st.Archetype, Special = cls == UnitClass.Speciale,
                });
                em.SetComponentData(soldiers[i], new SoldierMotion { Position = pos, Heading = heading });
                em.SetComponentData(soldiers[i], new SoldierCombat
                {
                    Health = st.Health, MaxHealth = st.Health, Cooldown = rnd.NextFloat(0f, st.MeleeInterval), LastVolley = 0,
                });
            }
            soldiers.Dispose();

            MatchContext.Regiments[id] = new RegimentInfo { Team = (byte)team, Class = cls };
            if (MatchContext.StateEntity != Entity.Null && em.Exists(MatchContext.StateEntity))
            {
                em.GetBuffer<GameEvent>(MatchContext.StateEntity).Add(new GameEvent
                {
                    Time = time, Kind = ReplayEventKind.RegimentRaised, Regiment = id, Team = (byte)team,
                    UnitClass = (byte)cls, Count = (ushort)math.min(n, 65535),
                });
            }
            return reg;
        }
    }
}
