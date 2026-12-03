using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Vexillum.Core;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Disegno con GPU instancing: soldati (matrici calcolate in un job Burst e ordinate per squadra e classe),
    /// stendardi dei reggimenti, anelli di selezione, frecce, zone di cattura.
    /// </summary>
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial class RenderSystem : SystemBase
    {
        public static bool ShowSoldiers = true;
        public static bool SoldierShadows;
        public const float SoldierMaxHeight = 1400f;

        const int Classes = UnitClasses.Count;
        const int KeyCount = 4 * Classes; // 4 squadre × 5 classi (4 base + speciale)
        const int Batch = 1023;

        NativeArray<float4x4> _matrices;
        NativeArray<float4x4> _sorted;
        NativeArray<int> _keys;
        NativeArray<int> _offsets;
        EntityQuery _soldierQuery, _regimentQuery, _regimentOrderQuery, _regionQuery, _arrowQuery;
        readonly List<Matrix4x4>[] _bannerLists = NewLists(KeyCount);
        readonly List<Matrix4x4> _list = new List<Matrix4x4>(1024);
        readonly List<Matrix4x4>[] _ringLists = NewLists(6);

        static List<Matrix4x4>[] NewLists(int n)
        {
            var l = new List<Matrix4x4>[n];
            for (int i = 0; i < n; i++) l[i] = new List<Matrix4x4>(64);
            return l;
        }

        protected override void OnCreate()
        {
            _soldierQuery = GetEntityQuery(ComponentType.ReadOnly<Soldier>(), ComponentType.ReadOnly<SoldierMotion>(), ComponentType.ReadOnly<SoldierCombat>());
            _regimentQuery = GetEntityQuery(ComponentType.ReadOnly<Regiment>());
            _regimentOrderQuery = GetEntityQuery(ComponentType.ReadOnly<Regiment>(), ComponentType.ReadOnly<RegimentOrder>());
            _regionQuery = GetEntityQuery(ComponentType.ReadOnly<RegionData>());
            _arrowQuery = GetEntityQuery(ComponentType.ReadOnly<ArrowStore>());
            _offsets = new NativeArray<int>(KeyCount + 1, Allocator.Persistent);
            RequireForUpdate<GameState>();
        }

        protected override void OnDestroy()
        {
            CompleteDependency();
            if (_matrices.IsCreated) _matrices.Dispose();
            if (_sorted.IsCreated) _sorted.Dispose();
            if (_keys.IsCreated) _keys.Dispose();
            if (_offsets.IsCreated) _offsets.Dispose();
        }

        void Ensure(int n)
        {
            if (_matrices.IsCreated && _matrices.Length >= n) return;
            int size = math.max(1024, n + n / 2);
            if (_matrices.IsCreated) { _matrices.Dispose(); _sorted.Dispose(); _keys.Dispose(); }
            _matrices = new NativeArray<float4x4>(size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            _sorted = new NativeArray<float4x4>(size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            _keys = new NativeArray<int>(size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        }

        protected override void OnUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var assets = RenderAssets.Instance;
            float camHeight = cam.transform.position.y;
            float camYaw = cam.transform.eulerAngles.y;
            float time = (float)World.Time.ElapsedTime;

            if (ShowSoldiers && camHeight < SoldierMaxHeight) DrawSoldiers(assets, time);
            DrawRegiments(assets, camHeight, camYaw);
            DrawArrows(assets);
            DrawRegions(assets);
            DrawPreview(assets);
        }

        void DrawSoldiers(RenderAssets assets, float time)
        {
            int n = _soldierQuery.CalculateEntityCount();
            if (n == 0) return;
            Ensure(n);
            JobHandle h = new SoldierMatrixJob { Matrices = _matrices, Keys = _keys, Time = time }.ScheduleParallel(_soldierQuery, Dependency);
            h = new BucketSortJob { Keys = _keys, Matrices = _matrices, Sorted = _sorted, Offsets = _offsets, Count = n, KeyCount = KeyCount }.Schedule(h);
            h.Complete();
            Dependency = h;

            var data = _sorted.Reinterpret<Matrix4x4>();
            for (int k = 0; k < KeyCount; k++)
            {
                int start = _offsets[k];
                int count = _offsets[k + 1] - start;
                if (count <= 0) continue;
                int team = k / Classes, cls = k % Classes;
                bool special = cls == (int)UnitClass.Speciale;
                var mesh = assets.Soldiers[special ? SpecialArchetype(team) : cls];
                for (int sub = 0; sub < 3; sub++)
                {
                    var rp = assets.Params(assets.SubmeshMaterial(team, sub, special), SoldierShadows);
                    for (int s = 0; s < count; s += Batch)
                        Graphics.RenderMeshInstanced(rp, mesh, sub, data, math.min(Batch, count - s), start + s);
                }
            }
        }

        void DrawRegiments(RenderAssets assets, float camHeight, float camYaw)
        {
            var regs = _regimentOrderQuery.ToComponentDataArray<Regiment>(Allocator.Temp);
            var orders = _regimentOrderQuery.ToComponentDataArray<RegimentOrder>(Allocator.Temp);
            var entities = _regimentOrderQuery.ToEntityArray(Allocator.Temp);
            foreach (var l in _bannerLists) l.Clear();
            foreach (var l in _ringLists) l.Clear();

            float scale = Mathf.Clamp(camHeight / 110f, 1f, 16f);
            var yaw = Quaternion.Euler(0f, camYaw, 0f);
            var routed = Quaternion.Euler(0f, camYaw, 28f);
            var selected = MatchContext.Selection;

            for (int i = 0; i < regs.Length; i++)
            {
                var r = regs[i];
                if (r.Alive <= 0 || r.Team >= 4) continue;
                var pos = new Vector3(r.Centroid.x, 0f, r.Centroid.y);
                var rot = r.Mode == RegimentMode.Rotta ? routed : yaw;
                _bannerLists[r.Team * Classes + (int)r.Class].Add(Matrix4x4.TRS(pos, rot, Vector3.one * scale));

                if (selected.Contains(entities[i]))
                {
                    var he = Formation.HalfExtents(r.Columns, math.max(1, r.FormationSize), r.Spacing);
                    float radius = math.max(he.x, he.y) + 3f;
                    _ringLists[4].Add(Matrix4x4.TRS(pos + Vector3.up * 0.08f, Quaternion.identity, new Vector3(radius, 1f, radius)));
                    if (orders[i].Active)
                    {
                        var d = orders[i].Destination;
                        _ringLists[5].Add(Matrix4x4.TRS(new Vector3(d.x, 0.08f, d.y), Quaternion.identity, new Vector3(4f, 1f, 4f)));
                    }
                }
            }

            for (int k = 0; k < KeyCount; k++)
            {
                var list = _bannerLists[k];
                if (list.Count == 0) continue;
                int team = k / Classes, cls = k % Classes;
                bool special = cls == (int)UnitClass.Speciale;
                for (int sub = 0; sub < 3; sub++)
                    DrawList(assets.Params(assets.SubmeshMaterial(team, sub, special), true), assets.Banners[cls], sub, list);
            }
            DrawList(assets.Params(assets.Selection, false), assets.Ring, 0, _ringLists[4]);
            DrawList(assets.Params(assets.Ghost, false), assets.Ring, 0, _ringLists[5]);
        }

        void DrawArrows(RenderAssets assets)
        {
            if (_arrowQuery.CalculateEntityCount() != 1) return;
            var buffer = EntityManager.GetBuffer<ArrowElement>(_arrowQuery.GetSingletonEntity(), true);
            _list.Clear();
            for (int i = 0; i < buffer.Length; i++)
            {
                var a = buffer[i];
                if (a.Delay > 0f) continue;
                var dir = math.normalizesafe(a.Velocity, new float3(0f, 0f, 1f));
                _list.Add(Matrix4x4.TRS(new Vector3(a.Position.x, a.Position.y, a.Position.z), Quaternion.LookRotation(new Vector3(dir.x, dir.y, dir.z)), Vector3.one));
            }
            DrawList(assets.Params(assets.Dark, false), assets.Arrow, RenderAssets.SubDark, _list);
        }

        void DrawRegions(RenderAssets assets)
        {
            var regions = _regionQuery.ToComponentDataArray<RegionData>(Allocator.Temp);
            for (int i = 0; i < 4; i++) _ringLists[i].Clear();
            _list.Clear();
            var neutral = new List<Matrix4x4>();
            float r = GameRules.CaptureRadius;
            foreach (var rd in regions)
            {
                var pos = new Vector3(rd.Position.x, 0.05f, rd.Position.y);
                var m = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(r, 1f, r));
                if (rd.Owner < 4) _ringLists[rd.Owner].Add(m);
                else neutral.Add(m);
                if (rd.CapturingTeam < 4 && rd.Progress > 0f)
                {
                    float pr = math.max(1f, r * rd.Progress);
                    _list.Add(Matrix4x4.TRS(pos + Vector3.up * 0.02f, Quaternion.identity, new Vector3(pr, 1f, pr)));
                    DrawList(assets.Params(assets.Team[rd.CapturingTeam], false), assets.Ring, 0, _list);
                    _list.Clear();
                }
            }
            for (int t = 0; t < 4; t++) DrawList(assets.Params(assets.Team[t], false), assets.Ring, 0, _ringLists[t]);
            DrawList(assets.Params(assets.Neutral, false), assets.Ring, 0, neutral);
        }

        void DrawPreview(RenderAssets assets)
        {
            if (MatchContext.Preview.Count == 0) return;
            _list.Clear();
            foreach (var p in MatchContext.Preview)
            {
                var pos = new Vector3(p.Position.x, 0.1f, p.Position.y);
                _list.Add(Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(p.Radius, 1f, p.Radius)));
                // Freccia del fronte: piccolo anello davanti
                var front = pos + new Vector3(p.Facing.x, 0f, p.Facing.y) * (p.Radius + 3f);
                _list.Add(Matrix4x4.TRS(front, Quaternion.identity, new Vector3(1.5f, 1f, 1.5f)));
            }
            DrawList(assets.Params(assets.Ghost, false), assets.Ring, 0, _list);
        }

        /// <summary>Classe base della mesh usata dall'unità speciale della civiltà della squadra.</summary>
        static int SpecialArchetype(int team)
        {
            var civs = MatchContext.Civs;
            return team < civs.Length ? (int)civs[team].Stats(UnitClass.Speciale).Archetype : 0;
        }

        static void DrawList(RenderParams rp, Mesh mesh, int submesh, List<Matrix4x4> list)
        {
            for (int s = 0; s < list.Count; s += Batch)
                Graphics.RenderMeshInstanced(rp, mesh, submesh, list, math.min(Batch, list.Count - s), s);
        }
    }

    [BurstCompile]
    public partial struct SoldierMatrixJob : IJobEntity
    {
        [NativeDisableParallelForRestriction] public NativeArray<float4x4> Matrices;
        [NativeDisableParallelForRestriction] public NativeArray<int> Keys;
        public float Time;

        void Execute([EntityIndexInQuery] int index, in Soldier soldier, in SoldierMotion motion, in SoldierCombat combat)
        {
            if (combat.Health <= 0f || soldier.Team >= 4)
            {
                Keys[index] = -1;
                return;
            }
            bool cav = soldier.Archetype == UnitClass.Cavalleria;
            float speed = math.length(motion.Velocity);
            float bob = speed > 0.3f ? math.abs(math.sin(Time * (cav ? 9f : 7f) + soldier.Id * 0.37f)) * (cav ? 0.12f : 0.07f) : 0f;
            float2 fwd = new float2(math.sin(motion.Heading), math.cos(motion.Heading));
            float2 p = motion.Position + fwd * (motion.Lunge * 0.25f);
            // L'unità speciale è leggermente più grande e ha le parti chiare dorate
            Matrices[index] = float4x4.TRS(new float3(p.x, bob, p.y), quaternion.RotateY(motion.Heading), new float3(soldier.Special ? 1.1f : 1f));
            Keys[index] = soldier.Team * UnitClasses.Count + (soldier.Special ? (int)UnitClass.Speciale : (int)soldier.Archetype);
        }
    }

    /// <summary>Ordinamento per chiave (counting sort): le istanze della stessa mesh diventano contigue.</summary>
    [BurstCompile]
    public struct BucketSortJob : IJob
    {
        [ReadOnly] public NativeArray<int> Keys;
        [ReadOnly] public NativeArray<float4x4> Matrices;
        public NativeArray<float4x4> Sorted;
        public NativeArray<int> Offsets;
        public int Count;
        public int KeyCount;

        public void Execute()
        {
            for (int k = 0; k <= KeyCount; k++) Offsets[k] = 0;
            for (int i = 0; i < Count; i++)
            {
                int k = Keys[i];
                if (k >= 0 && k < KeyCount) Offsets[k + 1]++;
            }
            for (int k = 1; k <= KeyCount; k++) Offsets[k] += Offsets[k - 1];
            var cursor = new NativeArray<int>(KeyCount, Allocator.Temp);
            for (int k = 0; k < KeyCount; k++) cursor[k] = Offsets[k];
            for (int i = 0; i < Count; i++)
            {
                int k = Keys[i];
                if (k < 0 || k >= KeyCount) continue;
                Sorted[cursor[k]] = Matrices[i];
                cursor[k]++;
            }
        }
    }
}
