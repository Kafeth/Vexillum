using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Vexillum.Core;

namespace Vexillum.Runtime
{
    /// <summary>Voce della griglia spaziale: copia dei dati essenziali di un soldato.</summary>
    public struct GridItem
    {
        public Entity Entity;
        public float2 Position;
        public byte Team;
        public UnitClass Class;
    }

    public struct DamageEvent
    {
        public Entity Target;
        public float Amount;
    }

    public struct ArrowSpawn
    {
        public float2 From;
        public float2 To;
        public float Damage;
        public float Delay;
        public byte Team;
    }

    /// <summary>
    /// Simulazione dei singoli soldati in job paralleli:
    /// griglia spaziale → decisione e movimento → frecce → applicazione dei danni → somme per reggimento.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct SoldierSystem : ISystem
    {
        public const float CellSize = 5f;

        NativeParallelMultiHashMap<int, GridItem> _grid;
        NativeQueue<DamageEvent> _damage;
        NativeQueue<ArrowSpawn> _spawns;
        EntityQuery _soldierQuery;
        EntityQuery _arrowQuery;
        ComponentLookup<Regiment> _regiments;
        ComponentLookup<RegimentStats> _stats;
        ComponentLookup<SoldierCombat> _combat;
        ComponentLookup<RegimentAccum> _accum;
        BufferLookup<ArrowElement> _arrows;

        public static int CellKey(float2 p)
        {
            int cx = (int)math.floor(p.x / CellSize);
            int cz = (int)math.floor(p.y / CellSize);
            return ((cx & 0xFFFF) << 16) | (cz & 0xFFFF);
        }

        public static int CellKey(int cx, int cz)
        {
            return ((cx & 0xFFFF) << 16) | (cz & 0xFFFF);
        }

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _grid = new NativeParallelMultiHashMap<int, GridItem>(16384, Allocator.Persistent);
            _damage = new NativeQueue<DamageEvent>(Allocator.Persistent);
            _spawns = new NativeQueue<ArrowSpawn>(Allocator.Persistent);
            _soldierQuery = state.GetEntityQuery(ComponentType.ReadOnly<Soldier>(), ComponentType.ReadWrite<SoldierMotion>(), ComponentType.ReadWrite<SoldierCombat>());
            _arrowQuery = state.GetEntityQuery(ComponentType.ReadOnly<ArrowStore>());
            _regiments = state.GetComponentLookup<Regiment>(true);
            _stats = state.GetComponentLookup<RegimentStats>(true);
            _combat = state.GetComponentLookup<SoldierCombat>(false);
            _accum = state.GetComponentLookup<RegimentAccum>(false);
            _arrows = state.GetBufferLookup<ArrowElement>(false);
            state.RequireForUpdate<GameState>();
            state.RequireForUpdate<ArrowStore>();
            state.RequireForUpdate<EndSimulationEntityCommandBufferSystem.Singleton>();
        }

        [BurstCompile]
        public void OnDestroy(ref SystemState state)
        {
            state.Dependency.Complete();
            if (_grid.IsCreated) _grid.Dispose();
            if (_damage.IsCreated) _damage.Dispose();
            if (_spawns.IsCreated) _spawns.Dispose();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            float dt = math.min(state.WorldUnmanaged.Time.DeltaTime, 0.1f);
            if (dt <= 0f) return;

            // I job del frame precedente usano la griglia: si completano prima di svuotarla.
            state.Dependency.Complete();

            int count = _soldierQuery.CalculateEntityCount();
            _grid.Clear();
            if (_grid.Capacity < count) _grid.Capacity = count + count / 4;
            _damage.Clear();
            _spawns.Clear();

            _regiments.Update(ref state);
            _stats.Update(ref state);
            _combat.Update(ref state);
            _accum.Update(ref state);
            _arrows.Update(ref state);

            var ecb = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>().CreateCommandBuffer(state.WorldUnmanaged);
            var arrowEntity = _arrowQuery.GetSingletonEntity();

            JobHandle h = new BuildGridJob { Grid = _grid.AsParallelWriter() }.ScheduleParallel(state.Dependency);

            h = new SoldierThinkJob
            {
                Grid = _grid,
                Regiments = _regiments,
                Stats = _stats,
                Damage = _damage.AsParallelWriter(),
                Spawns = _spawns.AsParallelWriter(),
                Dt = dt,
            }.ScheduleParallel(h);

            h = new ArrowJob
            {
                Grid = _grid,
                Arrows = _arrows,
                ArrowEntity = arrowEntity,
                Spawns = _spawns,
                Damage = _damage,
                Dt = dt,
            }.Schedule(h);

            h = new ApplyDamageJob { Damage = _damage, Combat = _combat, Ecb = ecb }.Schedule(h);
            h = new ResetAccumJob().Schedule(h);
            h = new AccumulateJob { Accum = _accum, Regiments = _regiments }.Schedule(h);
            state.Dependency = h;
        }
    }

    [BurstCompile]
    public partial struct BuildGridJob : IJobEntity
    {
        public NativeParallelMultiHashMap<int, GridItem>.ParallelWriter Grid;

        void Execute(Entity entity, in Soldier soldier, in SoldierMotion motion, in SoldierCombat combat)
        {
            if (combat.Health <= 0f) return;
            Grid.Add(SoldierSystem.CellKey(motion.Position), new GridItem
            {
                Entity = entity, Position = motion.Position, Team = soldier.Team, Class = soldier.Archetype,
            });
        }
    }

    [BurstCompile]
    public partial struct SoldierThinkJob : IJobEntity
    {
        [ReadOnly] public NativeParallelMultiHashMap<int, GridItem> Grid;
        [ReadOnly] public ComponentLookup<Regiment> Regiments;
        [ReadOnly] public ComponentLookup<RegimentStats> Stats;
        public NativeQueue<DamageEvent>.ParallelWriter Damage;
        public NativeQueue<ArrowSpawn>.ParallelWriter Spawns;
        public float Dt;

        void Execute(Entity entity, in Soldier soldier, ref SoldierMotion motion, ref SoldierCombat combat)
        {
            if (combat.Health <= 0f || !Regiments.HasComponent(soldier.Regiment)) return;
            var reg = Regiments[soldier.Regiment];
            var st = Stats[soldier.Regiment].Value;

            combat.Cooldown -= Dt;
            motion.Lunge = math.max(0f, motion.Lunge - Dt * 4f);
            combat.InMelee = false;

            float2 pos = motion.Position;
            float speed = st.Speed;
            float2 slot = Formation.SlotPosition(reg.Anchor, reg.Facing, reg.Columns, reg.FormationSize, reg.Spacing, soldier.Slot);
            float2 desired = slot;
            float2 face = reg.Facing;

            // Vicini: nemico più vicino e separazione dagli alleati (solo se c'è un nemico in zona)
            float2 separation = float2.zero;
            bool found = false;
            GridItem enemy = default;
            if (reg.EnemyDistance < 40f || reg.Mode == RegimentMode.Combattimento)
            {
                float best = CellSizeSq();
                float personal = reg.Spacing * 0.55f;
                int cx = (int)math.floor(pos.x / SoldierSystem.CellSize);
                int cz = (int)math.floor(pos.y / SoldierSystem.CellSize);
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!Grid.TryGetFirstValue(SoldierSystem.CellKey(cx + dx, cz + dz), out var item, out var it)) continue;
                        do
                        {
                            if (item.Entity == entity) continue;
                            float2 d = item.Position - pos;
                            float d2 = math.lengthsq(d);
                            if (item.Team != soldier.Team)
                            {
                                if (d2 < best) { best = d2; enemy = item; found = true; }
                            }
                            else if (d2 < personal * personal && d2 > 1e-6f)
                            {
                                float dd = math.sqrt(d2);
                                separation -= d / dd * (personal - dd);
                            }
                        } while (Grid.TryGetNextValue(out item, ref it));
                    }
            }

            if (found)
            {
                float2 d = enemy.Position - pos;
                float dist = math.max(math.length(d), 1e-4f);
                face = d / dist;
                if (dist <= st.MeleeRange)
                {
                    combat.InMelee = true;
                    desired = pos;
                    if (combat.Cooldown <= 0f)
                    {
                        float dmg = st.MeleeDamage;
                        if (enemy.Class == UnitClass.CavalleriaPesante) dmg *= st.BonusVsCavalry;
                        if (st.ChargeBonus > 0f && motion.RunDistance > 20f) dmg *= 1f + st.ChargeBonus;
                        Damage.Enqueue(new DamageEvent { Target = enemy.Entity, Amount = dmg });
                        var rnd = Random.CreateFromIndex(soldier.Id * 7919u + (uint)(int)(motion.Position.x * 13f) * 31u + (uint)(int)(motion.Position.y * 7f));
                        combat.Cooldown = st.MeleeInterval * rnd.NextFloat(0.85f, 1.15f);
                        motion.RunDistance = 0f;
                        motion.Lunge = 1f;
                    }
                }
                else if (reg.Mode == RegimentMode.Combattimento || dist < 2.5f)
                {
                    desired = enemy.Position - face * st.MeleeRange * 0.85f;
                }
            }

            // Tiro: ogni arciere scocca una freccia per ogni nuova salva del reggimento
            if (st.RangedDamage > 0f && reg.VolleyCounter != combat.LastVolley)
            {
                combat.LastVolley = reg.VolleyCounter;
                if (!combat.InMelee && reg.Mode == RegimentMode.Combattimento)
                {
                    var rnd = Random.CreateFromIndex(soldier.Id * 2654435761u + (uint)reg.VolleyCounter);
                    float2 offset = rnd.NextFloat2Direction() * math.sqrt(rnd.NextFloat()) * reg.VolleySpread;
                    Spawns.Enqueue(new ArrowSpawn
                    {
                        From = pos, To = reg.VolleyTarget + offset, Damage = st.RangedDamage,
                        Delay = rnd.NextFloat(0f, 0.7f), Team = soldier.Team,
                    });
                    face = math.normalizesafe(reg.VolleyTarget - pos, face);
                }
            }

            // Movimento
            float2 to = desired - pos;
            float toLen = math.length(to);
            float2 vel = float2.zero;
            if (toLen > 0.05f)
            {
                float catchUp = toLen > 4f ? 1.3f : 1f;
                vel = to / toLen * math.min(toLen / Dt, speed * catchUp);
            }
            vel += separation * 3f;
            pos += vel * Dt;

            float v = math.length(vel);
            if (v > st.Speed * 0.7f) motion.RunDistance += v * Dt;
            else if (!combat.InMelee) motion.RunDistance = 0f;

            float2 headingDir = v > 0.4f && !combat.InMelee ? vel / v : face;
            float target = Formation.HeadingOf(headingDir);
            float diff = target - motion.Heading;
            while (diff > math.PI) diff -= 2f * math.PI;
            while (diff < -math.PI) diff += 2f * math.PI;
            motion.Heading += math.clamp(diff, -6f * Dt, 6f * Dt);

            motion.Position = pos;
            motion.Velocity = vel;
        }

        static float CellSizeSq()
        {
            return SoldierSystem.CellSize * SoldierSystem.CellSize;
        }
    }

    /// <summary>Frecce in volo (thread singolo: sono poche migliaia al massimo).</summary>
    [BurstCompile]
    public struct ArrowJob : IJob
    {
        [ReadOnly] public NativeParallelMultiHashMap<int, GridItem> Grid;
        public BufferLookup<ArrowElement> Arrows;
        public Entity ArrowEntity;
        public NativeQueue<ArrowSpawn> Spawns;
        public NativeQueue<DamageEvent> Damage;
        public float Dt;

        const float Gravity = 9.81f;
        const float LaunchHeight = 1.5f;

        public void Execute()
        {
            var arrows = Arrows[ArrowEntity];
            for (int i = arrows.Length - 1; i >= 0; i--)
            {
                var a = arrows[i];
                if (a.Delay > 0f)
                {
                    a.Delay -= Dt;
                    arrows[i] = a;
                    continue;
                }
                a.Velocity.y -= Gravity * Dt;
                a.Position += a.Velocity * Dt;
                if (a.Position.y <= 0f)
                {
                    Impact(a);
                    arrows.RemoveAtSwapBack(i);
                    continue;
                }
                arrows[i] = a;
            }

            while (Spawns.TryDequeue(out var s))
            {
                float2 d = s.To - s.From;
                float dist = math.length(d);
                float t = 0.6f + dist / 45f;
                float vy = (0f - LaunchHeight + 0.5f * Gravity * t * t) / t;
                arrows.Add(new ArrowElement
                {
                    Position = new float3(s.From.x, LaunchHeight, s.From.y),
                    Velocity = new float3(d.x / t, vy, d.y / t),
                    Delay = s.Delay,
                    Damage = s.Damage,
                    Team = s.Team,
                });
            }
        }

        void Impact(ArrowElement a)
        {
            float2 p = new float2(a.Position.x, a.Position.z);
            int cx = (int)math.floor(p.x / SoldierSystem.CellSize);
            int cz = (int)math.floor(p.y / SoldierSystem.CellSize);
            const float hitR = 0.9f * GameRules.SpacingScale; // raggio di impatto proporzionale alla spaziatura (come nel simulatore)
            float best = hitR * hitR;
            Entity hit = Entity.Null;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!Grid.TryGetFirstValue(SoldierSystem.CellKey(cx + dx, cz + dz), out var item, out var it)) continue;
                    do
                    {
                        if (item.Team == a.Team) continue;
                        float d2 = math.distancesq(item.Position, p);
                        if (d2 < best) { best = d2; hit = item.Entity; }
                    } while (Grid.TryGetNextValue(out item, ref it));
                }
            if (hit != Entity.Null) Damage.Enqueue(new DamageEvent { Target = hit, Amount = a.Damage });
        }
    }

    [BurstCompile]
    public struct ApplyDamageJob : IJob
    {
        public NativeQueue<DamageEvent> Damage;
        public ComponentLookup<SoldierCombat> Combat;
        public EntityCommandBuffer Ecb;

        public void Execute()
        {
            while (Damage.TryDequeue(out var d))
            {
                if (!Combat.HasComponent(d.Target)) continue;
                var c = Combat[d.Target];
                if (c.Health <= 0f) continue;
                c.Health -= d.Amount;
                Combat[d.Target] = c;
                if (c.Health <= 0f) Ecb.DestroyEntity(d.Target);
            }
        }
    }

    [BurstCompile]
    public partial struct ResetAccumJob : IJobEntity
    {
        void Execute(ref RegimentAccum accum)
        {
            accum = new RegimentAccum { Valid = true };
        }
    }

    /// <summary>
    /// Conteggi e baricentri per reggimento (thread singolo, scrive per indice di reggimento).
    /// Se il reggimento chiede di ricompattarsi, assegna posti contigui ai sopravvissuti.
    /// </summary>
    [BurstCompile]
    public partial struct AccumulateJob : IJobEntity
    {
        public ComponentLookup<RegimentAccum> Accum;
        [ReadOnly] public ComponentLookup<Regiment> Regiments;

        void Execute(ref Soldier soldier, in SoldierMotion motion, in SoldierCombat combat)
        {
            if (combat.Health <= 0f || !Accum.HasComponent(soldier.Regiment)) return;
            var a = Accum[soldier.Regiment];
            if (Regiments[soldier.Regiment].Reform) soldier.Slot = a.Count;
            a.Count++;
            a.Sum += motion.Position;
            if (combat.InMelee) a.InMelee++;
            Accum[soldier.Regiment] = a;
        }
    }
}
