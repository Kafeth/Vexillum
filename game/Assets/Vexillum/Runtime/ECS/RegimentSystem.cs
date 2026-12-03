using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    /// <summary>Avanza l'orologio della partita.</summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(RegimentSystem))]
    public partial struct GameClockSystem : ISystem
    {
        EntityQuery _stateQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _stateQuery = state.GetEntityQuery(ComponentType.ReadWrite<GameState>());
            state.RequireForUpdate<GameState>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float dt = math.min(state.WorldUnmanaged.Time.DeltaTime, 0.1f);
            var gs = _stateQuery.GetSingletonRW<GameState>();
            gs.ValueRW.Time += dt;
        }
    }

    /// <summary>
    /// Logica dei reggimenti (pochi elementi, thread principale con Burst): conteggi e baricentri,
    /// scelta del nemico, movimento dell'ancora della formazione, ritmo delle salve.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(SoldierSystem))]
    public partial struct RegimentSystem : ISystem
    {
        struct Snap
        {
            public Entity Entity;
            public byte Team;
            public UnitClass Class;
            public RegimentMode Mode;
            public float2 Centroid;
            public float2 Facing;
            public int Alive;
        }

        EntityQuery _stateQuery;
        EntityQuery _regimentQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _stateQuery = state.GetEntityQuery(ComponentType.ReadWrite<GameState>());
            _regimentQuery = state.GetEntityQuery(
                ComponentType.ReadWrite<Regiment>(), ComponentType.ReadWrite<RegimentOrder>(),
                ComponentType.ReadOnly<RegimentStats>(), ComponentType.ReadOnly<RegimentAccum>());
            state.RequireForUpdate<GameState>();
            state.RequireForUpdate<EndSimulationEntityCommandBufferSystem.Singleton>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float dt = math.min(state.WorldUnmanaged.Time.DeltaTime, 0.1f);
            if (dt <= 0f) return;
            state.CompleteDependency();

            var gs = _stateQuery.GetSingleton<GameState>();
            var stateEntity = _stateQuery.GetSingletonEntity();
            var events = state.EntityManager.GetBuffer<GameEvent>(stateEntity);
            var ecb = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);

            var entities = _regimentQuery.ToEntityArray(Allocator.Temp);
            var regs = _regimentQuery.ToComponentDataArray<Regiment>(Allocator.Temp);
            var orders = _regimentQuery.ToComponentDataArray<RegimentOrder>(Allocator.Temp);
            var stats = _regimentQuery.ToComponentDataArray<RegimentStats>(Allocator.Temp);
            var accums = _regimentQuery.ToComponentDataArray<RegimentAccum>(Allocator.Temp);
            int n = regs.Length;

            // 1) Conteggi, baricentri e perdite
            var snaps = new NativeArray<Snap>(n, Allocator.Temp);
            for (int i = 0; i < n; i++)
            {
                var r = regs[i];
                var a = accums[i];
                if (a.Valid)
                {
                    r.Alive = a.Count;
                    if (a.Count > 0) r.Centroid = a.Sum / a.Count;
                }
                regs[i] = r;
                snaps[i] = new Snap { Entity = entities[i], Team = r.Team, Class = r.Archetype, Mode = r.Mode, Centroid = r.Centroid, Facing = r.Facing, Alive = r.Alive };
            }

            // 2) Decisioni
            for (int i = 0; i < n; i++)
            {
                var r = regs[i];
                var o = orders[i];
                var st = stats[i].Value;
                r.Age += dt;
                r.Reform = false;

                if (r.Alive == 0 && accums[i].Valid)
                {
                    ecb.DestroyEntity(entities[i]);
                    events.Add(new GameEvent { Time = gs.Time, Kind = ReplayEventKind.RegimentDestroyed, Regiment = r.Id, Team = r.Team });
                    continue;
                }

                // Nemico più vicino
                int nearest = -1;
                float nearestDist = float.MaxValue;
                for (int j = 0; j < n; j++)
                {
                    if (snaps[j].Team == r.Team || snaps[j].Alive == 0) continue;
                    float d = math.distance(snaps[j].Centroid, r.Centroid);
                    if (d < nearestDist) { nearestDist = d; nearest = j; }
                }
                r.Enemy = nearest >= 0 ? snaps[nearest].Entity : Entity.Null;
                r.EnemyPos = nearest >= 0 ? snaps[nearest].Centroid : r.Centroid;
                r.EnemyDistance = nearestDist;

                // Bersaglio esplicito
                int target = -1;
                if (o.Active && o.Target != Entity.Null)
                {
                    for (int j = 0; j < n; j++)
                        if (snaps[j].Entity == o.Target && snaps[j].Alive > 0) { target = j; break; }
                    if (target < 0) { o.Active = false; o.Target = Entity.Null; }
                    else o.Destination = snaps[target].Centroid;
                }

                bool ranged = st.RangedDamage > 0f;
                float speed = st.Speed;
                float2 moveTo = r.Anchor;
                float2 wantFacing = r.Facing;
                bool fireVolley = false;
                float2 volleyAt = float2.zero;
                float volleyDist = 0f;

                bool contact = nearestDist < 14f;
                float range = st.RangedRange * 0.95f;
                if (target >= 0)
                {
                    float td = math.distance(snaps[target].Centroid, r.Centroid);
                    if (ranged && td <= range && td > 14f)
                    {
                        r.Mode = RegimentMode.Combattimento;
                        fireVolley = true; volleyAt = snaps[target].Centroid; volleyDist = td;
                        wantFacing = math.normalizesafe(volleyAt - r.Centroid, r.Facing);
                    }
                    else if (td <= (ranged ? 14f : GameRules.EngageDistance))
                    {
                        r.Mode = RegimentMode.Combattimento;
                        moveTo = snaps[target].Centroid;
                        wantFacing = math.normalizesafe(moveTo - r.Centroid, r.Facing);
                    }
                    else
                    {
                        r.Mode = RegimentMode.Marcia;
                        moveTo = o.Destination;
                        wantFacing = math.normalizesafe(moveTo - r.Anchor, r.Facing);
                    }
                }
                else if (o.Active && !contact)
                {
                    r.Mode = RegimentMode.Marcia;
                    moveTo = o.Destination;
                    if (o.SpeedLimit > 0f) speed = math.min(speed, o.SpeedLimit);
                    float remaining = math.distance(r.Anchor, o.Destination);
                    wantFacing = remaining > 3f ? math.normalizesafe(o.Destination - r.Anchor, r.Facing) : r.Facing;
                    if (remaining < 1f)
                    {
                        o.Active = false;
                        r.Mode = RegimentMode.Fermo;
                        if (o.HasFacing) r.DesiredFacing = o.FinalFacing;
                    }
                }
                else if (nearest >= 0)
                {
                    if (ranged && nearestDist <= range && nearestDist > 14f)
                    {
                        r.Mode = RegimentMode.Combattimento;
                        fireVolley = true; volleyAt = r.EnemyPos; volleyDist = nearestDist;
                        wantFacing = math.normalizesafe(volleyAt - r.Centroid, r.Facing);
                    }
                    else if (nearestDist <= (ranged ? 14f : GameRules.EngageDistance))
                    {
                        r.Mode = RegimentMode.Combattimento;
                        moveTo = r.EnemyPos;
                        wantFacing = math.normalizesafe(moveTo - r.Centroid, r.Facing);
                    }
                    else r.Mode = o.Active ? RegimentMode.Marcia : RegimentMode.Fermo;
                }
                else r.Mode = RegimentMode.Fermo;

                // Salve di frecce
                r.VolleyTimer -= dt;
                if (fireVolley && r.VolleyTimer <= 0f)
                {
                    r.VolleyTimer = st.RangedInterval;
                    r.VolleyCounter++;
                    r.VolleyTarget = volleyAt;
                    r.VolleySpread = 6f + st.Spread * volleyDist;
                    events.Add(new GameEvent
                    {
                        Time = gs.Time, Kind = ReplayEventKind.Volley, Regiment = r.Id, Team = r.Team,
                        X = ReplayFormat.ToCoord(volleyAt.x), Z = ReplayFormat.ToCoord(volleyAt.y), Count = (ushort)math.min(r.Alive, 65535),
                    });
                }

                // Movimento dell'ancora: non si allontana troppo dai soldati (la formazione non si sfilaccia)
                float2 delta = moveTo - r.Anchor;
                float dist = math.length(delta);
                float lag = math.distance(r.Anchor, r.Centroid);
                bool waitForTroops = lag > 10f && r.Mode != RegimentMode.Combattimento;
                if (dist > 0.05f && !waitForTroops)
                    r.Anchor += delta / dist * math.min(dist, speed * dt);

                // Fronte
                if (r.Mode == RegimentMode.Fermo) wantFacing = r.DesiredFacing;
                else r.DesiredFacing = wantFacing;
                float turnRate = r.Archetype == UnitClass.CavalleriaPesante ? 1.6f : 0.9f;
                r.Facing = Formation.RotateTowards(r.Facing, math.normalizesafe(wantFacing, r.Facing), turnRate * dt);

                // Ricompattamento dopo le perdite, fuori dalla mischia
                if (r.Alive > 0 && r.Alive < r.FormationSize && r.Mode != RegimentMode.Combattimento)
                {
                    r.FormationSize = r.Alive;
                    r.Columns = Formation.ColumnsFor(r.Alive, r.Archetype);
                    r.Reform = true;
                }

                regs[i] = r;
                orders[i] = o;
            }

            _regimentQuery.CopyFromComponentDataArray(regs);
            _regimentQuery.CopyFromComponentDataArray(orders);
        }
    }
}
