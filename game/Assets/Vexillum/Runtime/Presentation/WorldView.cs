using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Terreno (texture con regioni, confini, strade e colore del proprietario) ed edifici dei nodi.
    /// La stessa texture è usata dalla minimappa.
    /// </summary>
    public sealed class WorldView : MonoBehaviour
    {
        const int TexSize = 512;

        public static Texture2D TerritoryTexture { get; private set; }

        MapDefinition _builtFor;
        GameObject _root;
        int[] _regionOfPixel;
        bool[] _road;
        Color32[] _pixels;
        readonly List<Renderer> _flags = new List<Renderer>();
        /// <summary>Campi delle fattorie per regione (attivati secondo il numero di fattorie).</summary>
        readonly List<List<Renderer>> _fields = new List<List<Renderer>>();
        /// <summary>Torre del municipio per squadra: cresce con il tier.</summary>
        readonly Dictionary<int, Transform> _townHalls = new Dictionary<int, Transform>();
        EntityQuery _regionQuery;
        bool _queryReady;

        void Update()
        {
            var map = MatchContext.Map;
            if (map == null)
            {
                if (_root != null) { Destroy(_root); _root = null; _builtFor = null; }
                return;
            }
            if (!ReferenceEquals(map, _builtFor)) Build(map);
            if (MatchContext.TerritoryDirty) Refresh();
            UpdateTownHalls();
        }

        void UpdateTownHalls()
        {
            if (!MatchContext.HasWorld) return;
            var em = MatchContext.EntityManager;
            foreach (var kv in _townHalls)
            {
                if (kv.Key >= MatchContext.TeamEntities.Length || !em.Exists(MatchContext.TeamEntities[kv.Key])) continue;
                var td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[kv.Key]);
                float level = td.Tier + (td.TierTotalTime > 0f ? 1f - td.TierTimeLeft / td.TierTotalTime : 0f);
                float h = 6f + level * 5f;
                kv.Value.localScale = new Vector3(1f, h, 1f);
            }
        }

        void Build(MapDefinition map)
        {
            if (_root != null) Destroy(_root);
            _flags.Clear();
            _fields.Clear();
            _townHalls.Clear();
            _builtFor = map;
            _root = new GameObject("Mondo");
            RenderAssets.ApplyTeamColors();
            var a = RenderAssets.Instance;

            // Terreno
            var ground = new GameObject("Terreno");
            ground.transform.SetParent(_root.transform, false);
            ground.AddComponent<MeshFilter>().sharedMesh = BuildGroundMesh(map.Width, map.Height);
            var mr = ground.AddComponent<MeshRenderer>();
            if (TerritoryTexture == null)
            {
                TerritoryTexture = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, true);
                TerritoryTexture.wrapMode = TextureWrapMode.Clamp;
                TerritoryTexture.filterMode = FilterMode.Bilinear;
                TerritoryTexture.anisoLevel = 4;
            }
            a.Ground.mainTexture = TerritoryTexture;
            mr.sharedMaterial = a.Ground;

            PrecomputeRegions(map);

            // Edifici
            foreach (var r in map.Regions) BuildNode(r, a);

            MatchContext.TerritoryDirty = true;
        }

        static Mesh BuildGroundMesh(float w, float h)
        {
            var m = new Mesh { name = "Terreno" };
            m.SetVertices(new List<Vector3>
            {
                new Vector3(-w / 2, 0, -h / 2), new Vector3(-w / 2, 0, h / 2), new Vector3(w / 2, 0, h / 2), new Vector3(w / 2, 0, -h / 2),
            });
            m.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            m.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateBounds();
            return m;
        }

        void PrecomputeRegions(MapDefinition map)
        {
            int n = TexSize * TexSize;
            _regionOfPixel = new int[n];
            _road = new bool[n];
            _pixels = new Color32[n];
            float half = map.Width * 0.5f;
            float step = map.Width / TexSize;
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                    _regionOfPixel[y * TexSize + x] = map.RegionAt(-half + (x + 0.5f) * step, -half + (y + 0.5f) * step);

            // Strade tra nodi confinanti
            foreach (var r in map.Regions)
                foreach (int nb in r.Neighbors)
                {
                    if (nb < r.Id) continue;
                    var o = map.Regions[nb];
                    Vector2 p0 = ToPixel(map, r.X, r.Z), p1 = ToPixel(map, o.X, o.Z);
                    int steps = Mathf.CeilToInt(Vector2.Distance(p0, p1));
                    for (int s = 0; s <= steps; s++)
                    {
                        var p = Vector2.Lerp(p0, p1, s / (float)Mathf.Max(1, steps));
                        int px = Mathf.RoundToInt(p.x), py = Mathf.RoundToInt(p.y);
                        for (int dy = 0; dy <= 1; dy++)
                            for (int dx = 0; dx <= 1; dx++)
                            {
                                int qx = px + dx, qy = py + dy;
                                if (qx >= 0 && qy >= 0 && qx < TexSize && qy < TexSize) _road[qy * TexSize + qx] = true;
                            }
                    }
                }
        }

        static Vector2 ToPixel(MapDefinition map, float x, float z)
        {
            return new Vector2((x / map.Width + 0.5f) * TexSize - 0.5f, (z / map.Height + 0.5f) * TexSize - 0.5f);
        }

        void Refresh()
        {
            MatchContext.TerritoryDirty = false;
            var map = MatchContext.Map;
            if (map == null || _regionOfPixel == null || !MatchContext.HasWorld) return;
            var em = MatchContext.EntityManager;
            if (!_queryReady)
            {
                _regionQuery = em.CreateEntityQuery(ComponentType.ReadOnly<RegionData>());
                _queryReady = true;
            }
            var data = _regionQuery.ToComponentDataArray<RegionData>(Allocator.Temp);
            var owner = new int[map.Regions.Length];
            var connected = new bool[map.Regions.Length];
            var farms = new int[map.Regions.Length];
            var building = new bool[map.Regions.Length];
            for (int i = 0; i < owner.Length; i++) owner[i] = -1;
            foreach (var d in data)
            {
                owner[d.Id] = d.Owner == ReplayFormat.NoTeam ? -1 : d.Owner;
                connected[d.Id] = d.Connected;
                farms[d.Id] = d.Farms;
                building[d.Id] = d.FarmBuildLeft > 0f;
            }
            data.Dispose();

            var grass = new Color(0.36f, 0.47f, 0.25f);
            var road = new Color(0.55f, 0.47f, 0.33f);
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                {
                    int i = y * TexSize + x;
                    int r = _regionOfPixel[i];
                    uint h = Hash((uint)(x * 73856093) ^ (uint)(y * 19349663));
                    float noise = ((h & 0xFF) / 255f - 0.5f) * 0.05f;
                    float regionVar = ((Hash((uint)r * 2654435761u) & 0xFF) / 255f - 0.5f) * 0.08f;
                    var c = new Color(grass.r + regionVar + noise, grass.g + regionVar * 0.6f + noise, grass.b + noise * 0.5f);
                    if (_road[i]) c = Color.Lerp(c, road, 0.75f);
                    int o = owner[r];
                    if (o >= 0)
                    {
                        var tc = MatchContext.TeamColor(o);
                        float k = connected[r] ? 0.30f : 0.18f;
                        c = Color.Lerp(c, tc, k);
                        if (!connected[r] && ((x + y) / 6) % 2 == 0) c *= 0.82f; // tratteggio: regione isolata
                    }
                    bool border = (x + 1 < TexSize && _regionOfPixel[i + 1] != r) || (y + 1 < TexSize && _regionOfPixel[i + TexSize] != r);
                    if (border) c *= 0.55f;
                    c.a = 1f;
                    _pixels[i] = c;
                }
            TerritoryTexture.SetPixels32(_pixels);
            TerritoryTexture.Apply(true);

            var assets = RenderAssets.Instance;
            for (int i = 0; i < _flags.Count && i < owner.Length; i++)
                _flags[i].sharedMaterial = owner[i] >= 0 && owner[i] < 4 ? assets.Team[owner[i]] : assets.Neutral;
            for (int i = 0; i < _fields.Count && i < farms.Length; i++)
            {
                var list = _fields[i];
                for (int k = 0; k < list.Count; k++)
                {
                    bool built = k < farms[i];
                    bool growing = !built && k == farms[i] && building[i];
                    list[k].enabled = built || growing;
                    list[k].sharedMaterial = built ? assets.Field : assets.FieldGrowing;
                }
            }
        }

        static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16;
            return x;
        }

        void BuildNode(RegionDef r, RenderAssets a)
        {
            var node = new GameObject("Nodo " + r.Name);
            node.transform.SetParent(_root.transform, false);
            node.transform.position = new Vector3(r.X, 0f, r.Z);
            var rng = new Rng((ulong)(r.Id + 1) * 977UL);

            BuildFields(node, r, rng, a);

            switch (r.Kind)
            {
                case RegionKind.Rocca:
                {
                    float s = r.CapitalOf >= 0 ? 1.5f : 1f;
                    Part(node, PrimitiveType.Cylinder, a.Stone, new Vector3(0, 9 * s, 0), new Vector3(8 * s, 9 * s, 8 * s));
                    Part(node, PrimitiveType.Cube, a.Stone, new Vector3(0, 18.5f * s, 0), new Vector3(10 * s, 2 * s, 10 * s));
                    Part(node, PrimitiveType.Cube, a.Stone, new Vector3(9 * s, 4 * s, 0), new Vector3(10 * s, 8 * s, 14 * s));
                    if (r.CapitalOf >= 0)
                    {
                        Part(node, PrimitiveType.Cylinder, a.Stone, new Vector3(16, 7, 10), new Vector3(6, 7, 6));
                        Part(node, PrimitiveType.Cylinder, a.Stone, new Vector3(16, 7, -10), new Vector3(6, 7, 6));
                        // Municipio: torre con il tetto, alta in proporzione al tier
                        var hall = new GameObject("Municipio");
                        hall.transform.SetParent(node.transform, false);
                        hall.transform.localPosition = new Vector3(-16f, 0f, 0f);
                        Part(hall, PrimitiveType.Cube, a.Wood, new Vector3(0f, 0.5f, 0f), new Vector3(9f, 1f, 9f));
                        _townHalls[r.CapitalOf] = hall.transform;
                    }
                    Flag(node, new Vector3(0, 19.5f * s, 0), 8f * s, a);
                    break;
                }
                case RegionKind.Villaggio:
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i / 6f * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                        float dist = rng.Range(9f, 16f);
                        var p = new Vector3(Mathf.Sin(ang) * dist, 0, Mathf.Cos(ang) * dist);
                        float yaw = rng.Range(0f, 360f);
                        var house = new GameObject("Casa");
                        house.transform.SetParent(node.transform, false);
                        house.transform.localPosition = p;
                        house.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                        Part(house, PrimitiveType.Cube, a.Wood, new Vector3(0, 2f, 0), new Vector3(5, 4, 7));
                        Part(house, PrimitiveType.Cube, a.Roof, new Vector3(0, 4.6f, 0), new Vector3(3.9f, 3.9f, 7.4f), Quaternion.Euler(0, 0, 45));
                    }
                    Flag(node, new Vector3(0, 0, 0), 9f, a);
                    break;
                case RegionKind.Segheria:
                    Part(node, PrimitiveType.Cube, a.Wood, new Vector3(-6, 2.5f, 0), new Vector3(8, 5, 10));
                    Part(node, PrimitiveType.Cube, a.Roof, new Vector3(-6, 5.8f, 0), new Vector3(6, 6, 10.4f), Quaternion.Euler(0, 0, 45));
                    for (int i = 0; i < 5; i++)
                        Part(node, PrimitiveType.Cylinder, a.Wood, new Vector3(6 + (i % 3) * 1.6f, 0.8f + (i / 3) * 1.5f, 0), new Vector3(1.6f, 5f, 1.6f), Quaternion.Euler(90, 0, 0));
                    Flag(node, new Vector3(0, 0, 8), 9f, a);
                    break;
                default:
                    Part(node, PrimitiveType.Cube, a.Rock, new Vector3(0, 4, 0), new Vector3(14, 8, 12), Quaternion.Euler(8, 25, 5));
                    Part(node, PrimitiveType.Cube, a.Rock, new Vector3(9, 3, -6), new Vector3(9, 6, 9), Quaternion.Euler(-6, 60, 0));
                    Part(node, PrimitiveType.Cube, a.Dark, new Vector3(0, 2.2f, 6.2f), new Vector3(4, 4.4f, 1));
                    Flag(node, new Vector3(-8, 0, 6), 9f, a);
                    break;
            }
        }

        /// <summary>Appezzamenti per le fattorie, disposti ad anello attorno al nodo (spenti finché non costruiti).</summary>
        void BuildFields(GameObject node, RegionDef r, Rng rng, RenderAssets a)
        {
            var list = new List<Renderer>();
            int slots = GameRules.FarmSlots(r.Kind, r.CapitalOf >= 0);
            for (int k = 0; k < slots; k++)
            {
                float ang = (k + 0.5f) / slots * Mathf.PI * 2f + 0.4f;
                float dist = 30f + rng.Range(0f, 6f);
                var pos = new Vector3(Mathf.Sin(ang) * dist, 0.06f, Mathf.Cos(ang) * dist);
                var field = Part(node, PrimitiveType.Cube, a.Field, pos, new Vector3(14f, 0.1f, 10f), Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f));
                var rend = field.GetComponent<Renderer>();
                rend.enabled = false;
                list.Add(rend);
            }
            while (_fields.Count <= r.Id) _fields.Add(new List<Renderer>());
            _fields[r.Id] = list;
        }

        void Flag(GameObject node, Vector3 basePos, float height, RenderAssets a)
        {
            Part(node, PrimitiveType.Cube, a.Dark, basePos + new Vector3(0, height * 0.5f, 0), new Vector3(0.3f, height, 0.3f));
            var flag = Part(node, PrimitiveType.Cube, a.Neutral, basePos + new Vector3(1.6f, height - 1.1f, 0), new Vector3(3f, 2f, 0.12f));
            _flags.Add(flag.GetComponent<Renderer>());
        }

        static GameObject Part(GameObject parent, PrimitiveType type, Material mat, Vector3 localPos, Vector3 scale)
        {
            return Part(parent, type, mat, localPos, scale, Quaternion.identity);
        }

        static GameObject Part(GameObject parent, PrimitiveType type, Material mat, Vector3 localPos, Vector3 scale, Quaternion rot)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        void OnDestroy()
        {
            if (_queryReady && MatchContext.HasWorld) _regionQuery.Dispose();
        }
    }
}
