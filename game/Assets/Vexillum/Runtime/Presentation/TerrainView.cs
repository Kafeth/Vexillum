using System.Collections.Generic;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Terreno della mappa del simulatore (griglia di altezze di <see cref="TerrainMap"/>) con una texture di colori calcolata
    /// dall'altezza e dalla praticabilità, giacimenti (alberi e rocce d'oro) e nebbia di guerra: le celle mai viste sono scure,
    /// quelle viste ma fuori vista adesso sono velate, quelle in vista hanno il colore pieno.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class TerrainView : MonoBehaviour
    {
        public static TerrainView Instance { get; private set; }
        /// <summary>Spegne la nebbia (tasto F2): utile per guardare l'IA.</summary>
        public static bool FogOff;

        const int TexScale = 4;
        const float FogInterval = 0.25f;

        TerrainMap _map;
        GameObject _terrain;
        Texture2D _tex;
        Color32[] _base, _pixels;
        byte[] _explored;
        float[] _visible;
        float _fogTimer;
        readonly List<Matrix4x4> _trees = new List<Matrix4x4>(), _rocks = new List<Matrix4x4>();

        /// <summary>Texture del terreno con la nebbia (usata anche dalla minimappa).</summary>
        public Texture2D Texture { get { return _tex; } }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; Clear(); }

        public static float Height(float x, float z)
        {
            var m = GameSession.Match;
            return m != null ? m.Map.HeightAt(x, z) : 0f;
        }

        void Update()
        {
            var match = GameSession.Match;
            if (match == null) { if (_map != null) Clear(); return; }
            if (match.Map != _map) Build(match.Map);
            _fogTimer -= Time.unscaledDeltaTime;
            if (_fogTimer <= 0f)
            {
                _fogTimer = FogInterval;
                UpdateFog(match);
            }
            DrawDeposits(match);
        }

        void Clear()
        {
            if (_terrain != null) Destroy(_terrain);
            if (_tex != null) Destroy(_tex);
            _terrain = null; _tex = null; _map = null;
        }

        void Build(TerrainMap map)
        {
            Clear();
            _map = map;
            int g = map.Grid;
            // Mesh: un vertice per angolo di cella (altezza campionata con HeightAt), UV sull'intera mappa
            int n = g + 1;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            for (int iz = 0; iz < n; iz++)
                for (int ix = 0; ix < n; ix++)
                {
                    float x = -map.Half + ix * map.Cell, z = -map.Half + iz * map.Cell;
                    verts[iz * n + ix] = new Vector3(x, map.HeightAt(x, z), z);
                    uvs[iz * n + ix] = new Vector2((float)ix / g, (float)iz / g);
                }
            var tris = new int[g * g * 6];
            int t = 0;
            for (int iz = 0; iz < g; iz++)
                for (int ix = 0; ix < g; ix++)
                {
                    int a = iz * n + ix, b = a + 1, c = a + n, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = d;
                    tris[t++] = a; tris[t++] = d; tris[t++] = b;
                }
            var mesh = new Mesh { name = "Terreno", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            // Bordo esterno: una piattaforma scura che chiude la vista oltre la mappa
            _terrain = new GameObject("Terreno");
            _terrain.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = _terrain.AddComponent<MeshRenderer>();
            var mat = new Material(RenderAssets.Instance.Terrain);
            mr.sharedMaterial = mat;
            mr.receiveShadows = true;
            var skirt = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(skirt.GetComponent<Collider>());
            skirt.name = "Fuori mappa";
            skirt.transform.SetParent(_terrain.transform, false);
            skirt.transform.position = new Vector3(0f, -0.5f, 0f);
            skirt.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            skirt.transform.localScale = new Vector3(map.Size * 4f, map.Size * 4f, 1f);
            skirt.GetComponent<MeshRenderer>().sharedMaterial = RenderAssets.MakeMaterial(new Color(0.18f, 0.2f, 0.17f));

            // Texture: colore dall'altezza e dalla praticabilità, 4 pixel per cella
            int w = g * TexScale;
            _tex = new Texture2D(w, w, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Terreno" };
            _base = new Color32[w * w];
            _pixels = new Color32[w * w];
            for (int py = 0; py < w; py++)
                for (int px = 0; px < w; px++)
                {
                    float x = -map.Half + (px + 0.5f) / TexScale * map.Cell, z = -map.Half + (py + 0.5f) / TexScale * map.Cell;
                    _base[py * w + px] = GroundColor(map, x, z, px, py);
                }
            mat.mainTexture = _tex;
            _explored = new byte[g * g];
            _visible = new float[g * g];
            _fogTimer = 0f;

            // Giacimenti: gruppi di alberi (legno) e rocce con vene d'oro
            _trees.Clear(); _rocks.Clear();
            var rng = new System.Random(map.Id.GetHashCode());
            foreach (var d in map.Deposits)
            {
                if (d.Kind == DepositKind.Legno)
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float a = (float)(rng.NextDouble() * Mathf.PI * 2), r = 4f + (float)rng.NextDouble() * 9f;
                        float x = d.X + Mathf.Cos(a) * r, z = d.Z + Mathf.Sin(a) * r;
                        float s = 0.8f + (float)rng.NextDouble() * 0.6f;
                        _trees.Add(Matrix4x4.TRS(new Vector3(x, map.HeightAt(x, z), z), Quaternion.Euler(0f, (float)rng.NextDouble() * 90f, 0f), Vector3.one * s));
                    }
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2.1f, r = i == 0 ? 0f : 6f;
                        float x = d.X + Mathf.Cos(a) * r, z = d.Z + Mathf.Sin(a) * r;
                        _rocks.Add(Matrix4x4.TRS(new Vector3(x, map.HeightAt(x, z) - 0.3f, z), Quaternion.Euler(0f, i * 70f, 0f), Vector3.one * (i == 0 ? 1.3f : 0.9f)));
                    }
                }
            }
        }

        static Color32 GroundColor(TerrainMap map, float x, float z, int px, int py)
        {
            float h = map.HeightAt(x, z);
            map.GradientAt(x, z, out float gx, out float gz);
            float slope = Mathf.Sqrt(gx * gx + gz * gz);
            Color grass = Color.Lerp(new Color(0.40f, 0.52f, 0.27f), new Color(0.52f, 0.55f, 0.32f), Mathf.InverseLerp(0f, 30f, h));
            Color c = grass;
            if (map.IsBlockedAt(x, z))
                c = Color.Lerp(new Color(0.45f, 0.43f, 0.40f), new Color(0.62f, 0.60f, 0.58f), Mathf.InverseLerp(GameRules.MountainHeight, GameRules.MountainHeight + 30f, h));
            else if (slope > 0.3f)
                c = Color.Lerp(grass, new Color(0.48f, 0.42f, 0.33f), Mathf.InverseLerp(0.3f, GameRules.CliffGrade, slope));
            // Variazione leggera a scacchiera irregolare, per leggere le distanze
            float noise = Mathf.PerlinNoise(px * 0.11f, py * 0.11f) * 0.08f - 0.04f;
            c = new Color(c.r + noise, c.g + noise, c.b + noise * 0.5f);
            return c;
        }

        /// <summary>Visibilità dei propri reggimenti ed edifici completi stampata sulla griglia della mappa.</summary>
        void UpdateFog(SimMatch match)
        {
            var map = _map;
            int g = map.Grid;
            System.Array.Clear(_visible, 0, _visible.Length);
            int team = GameSession.PlayerTeam;
            foreach (var r in match.Regiments)
                if (r.Team == team && r.Alive > 0) Stamp(map, r.Centroid, SimMatch.VisionOfRegiment(r));
            foreach (var b in match.Buildings)
                if (b.Team == team && !b.Destroyed && b.Complete) Stamp(map, b.Pos, SimMatch.VisionOfBuilding(b.Kind));

            int w = g * TexScale;
            bool off = !WorldView.FogActive(match);
            for (int py = 0; py < w; py++)
            {
                int cz = py / TexScale;
                for (int px = 0; px < w; px++)
                {
                    int cell = cz * g + px / TexScale;
                    float f = off ? 1f : _visible[cell] > 0f ? 1f : _explored[cell] != 0 ? 0.55f : 0.22f;
                    var b = _base[py * w + px];
                    _pixels[py * w + px] = new Color32((byte)(b.r * f), (byte)(b.g * f), (byte)(b.b * f), 255);
                }
            }
            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
        }

        void Stamp(TerrainMap map, Vec2 p, float radius)
        {
            int g = map.Grid;
            int x0 = map.CellIndexX(p.X - radius), x1 = map.CellIndexX(p.X + radius);
            int z0 = map.CellIndexZ(p.Y - radius), z1 = map.CellIndexZ(p.Y + radius);
            float r2 = radius * radius;
            for (int iz = z0; iz <= z1; iz++)
            {
                float dz = map.WorldZ(iz) - p.Y;
                for (int ix = x0; ix <= x1; ix++)
                {
                    float dx = map.WorldX(ix) - p.X;
                    if (dx * dx + dz * dz > r2) continue;
                    int c = iz * g + ix;
                    _visible[c] = 1f;
                    _explored[c] = 1;
                }
            }
        }

        /// <summary>La cella che contiene il punto è stata vista almeno una volta?</summary>
        public bool Explored(Vec2 p)
        {
            if (_map == null || _explored == null) return true;
            return _explored[_map.CellIndexZ(p.Y) * _map.Grid + _map.CellIndexX(p.X)] != 0;
        }

        void DrawDeposits(SimMatch match)
        {
            var a = RenderAssets.Instance;
            DrawBatch(_trees, a.Tree, a.Leaf, a.Dark, a.Leaf);
            DrawBatch(_rocks, a.GoldRock, a.Ore, a.Dark, a.Light);
        }

        static void DrawBatch(List<Matrix4x4> list, Mesh mesh, Material sub0, Material sub1, Material sub2)
        {
            if (list.Count == 0) return;
            var a = RenderAssets.Instance;
            var mats = new[] { sub0, sub1, sub2 };
            for (int s = 0; s < 3 && s < mesh.subMeshCount; s++)
            {
                if (mesh.GetIndexCount(s) == 0) continue;
                var rp = a.Params(mats[s], true);
                for (int start = 0; start < list.Count; start += 1023)
                    Graphics.RenderMeshInstanced(rp, mesh, s, list, Mathf.Min(1023, list.Count - start), start);
            }
        }
    }
}
