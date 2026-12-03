using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Vexillum.Core;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Mesh e materiali generati da codice (nessun asset da importare).
    /// Ogni mesh di unità ha 3 submesh: 0 = colore di squadra, 1 = scuro (legno, cuoio, cavallo), 2 = chiaro (metallo, pelle).
    /// </summary>
    public sealed class RenderAssets
    {
        public const int SubTeam = 0, SubDark = 1, SubLight = 2;

        public Mesh[] Soldiers = new Mesh[4];
        public Mesh[] Banners = new Mesh[UnitClasses.Count];
        public Mesh Ring;
        public Mesh Arrow;
        public Material[] Team = new Material[4];
        public Material Neutral;
        public Material Dark;
        public Material Light;
        /// <summary>Parti chiare dell'unità speciale.</summary>
        public Material Gold;
        public Material Field, FieldGrowing;
        public Material Selection;
        public Material Ghost;
        public Material Stone, Wood, Roof, Rock, Ground;

        static RenderAssets _instance;

        public static RenderAssets Instance
        {
            get
            {
                if (_instance == null) _instance = Create();
                return _instance;
            }
        }

        public static void ApplyTeamColors()
        {
            var a = Instance;
            for (int t = 0; t < 4; t++)
            {
                var c = t < MatchContext.TeamColors.Length ? MatchContext.TeamColors[t] : MatchContext.DefaultColors[t];
                a.Team[t].color = c;
            }
        }

        static RenderAssets Create()
        {
            var a = new RenderAssets();
            for (int t = 0; t < 4; t++) a.Team[t] = MakeMaterial(MatchContext.DefaultColors[t]);
            a.Neutral = MakeMaterial(new Color(0.82f, 0.80f, 0.74f));
            a.Dark = MakeMaterial(new Color(0.30f, 0.22f, 0.15f));
            a.Light = MakeMaterial(new Color(0.78f, 0.76f, 0.72f));
            a.Gold = MakeMaterial(new Color(0.92f, 0.74f, 0.25f));
            a.Field = MakeMaterial(new Color(0.78f, 0.66f, 0.30f));
            a.FieldGrowing = MakeMaterial(new Color(0.52f, 0.44f, 0.30f));
            a.Selection = MakeMaterial(new Color(1f, 0.86f, 0.2f));
            a.Ghost = MakeMaterial(new Color(0.95f, 0.95f, 0.95f));
            a.Stone = MakeMaterial(new Color(0.58f, 0.56f, 0.52f));
            a.Wood = MakeMaterial(new Color(0.45f, 0.32f, 0.20f));
            a.Roof = MakeMaterial(new Color(0.55f, 0.24f, 0.17f));
            a.Rock = MakeMaterial(new Color(0.30f, 0.30f, 0.32f));
            a.Ground = MakeMaterial(Color.white);

            a.Soldiers[(int)UnitClass.FanteriaPesante] = BuildInfantry(false);
            a.Soldiers[(int)UnitClass.Picchieri] = BuildInfantry(true);
            a.Soldiers[(int)UnitClass.Arcieri] = BuildArcher();
            a.Soldiers[(int)UnitClass.CavalleriaPesante] = BuildCavalry();
            for (int c = 0; c < UnitClasses.Count; c++) a.Banners[c] = BuildBanner((UnitClass)c);
            a.Ring = BuildRing(0.92f, 1f, 64);
            var ab = new MeshBuilder();
            ab.Box(SubDark, new Vector3(0f, 0f, 0f), new Vector3(0.035f, 0.035f, 0.9f));
            a.Arrow = ab.Build("Freccia");
            return a;
        }

        public static Shader LitShader()
        {
            Shader s = null;
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Simple Lit");
            }
            if (s == null) s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
            return s;
        }

        public static Material MakeMaterial(Color c)
        {
            var m = new Material(LitShader());
            m.color = c;
            m.enableInstancing = true;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.12f);
            return m;
        }

        public RenderParams Params(Material m, bool shadows)
        {
            var rp = new RenderParams(m);
            rp.worldBounds = new Bounds(Vector3.zero, new Vector3(20000f, 2000f, 20000f));
            rp.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            rp.receiveShadows = true;
            return rp;
        }

        public Material SubmeshMaterial(int team, int submesh, bool special = false)
        {
            if (submesh == SubTeam) return team >= 0 && team < 4 ? Team[team] : Neutral;
            if (submesh == SubDark) return Dark;
            return special ? Gold : Light;
        }

        // ───────────── Mesh ─────────────

        static void Body(MeshBuilder b, float torsoWidth, int torsoSub, int headSub)
        {
            b.Box(SubDark, new Vector3(0f, 0.42f, 0f), new Vector3(0.34f, 0.84f, 0.22f));
            b.Box(torsoSub, new Vector3(0f, 1.15f, 0f), new Vector3(torsoWidth, 0.66f, 0.28f));
            b.Box(headSub, new Vector3(0f, 1.62f, 0f), new Vector3(0.23f, 0.25f, 0.23f));
        }

        static Mesh BuildInfantry(bool pike)
        {
            var b = new MeshBuilder();
            Body(b, 0.46f, SubTeam, SubLight);
            if (pike)
            {
                b.Box(SubDark, new Vector3(0.24f, 1.55f, 1.4f), new Vector3(0.05f, 0.05f, 4.6f), Quaternion.Euler(-9f, 0f, 0f));
                b.Box(SubLight, new Vector3(0.24f, 1.92f, 3.68f), new Vector3(0.08f, 0.08f, 0.3f), Quaternion.Euler(-9f, 0f, 0f));
                return b.Build("Picchiere");
            }
            b.Box(SubTeam, new Vector3(-0.30f, 1.05f, 0.18f), new Vector3(0.07f, 0.70f, 0.52f));
            b.Box(SubLight, new Vector3(0.30f, 1.0f, 0.32f), new Vector3(0.05f, 0.05f, 0.75f), Quaternion.Euler(-20f, 0f, 0f));
            return b.Build("Fante");
        }

        static Mesh BuildArcher()
        {
            var b = new MeshBuilder();
            Body(b, 0.42f, SubTeam, SubTeam);
            b.Box(SubDark, new Vector3(-0.30f, 1.15f, 0.18f), new Vector3(0.04f, 1.35f, 0.06f));
            b.Box(SubDark, new Vector3(0.14f, 1.30f, -0.20f), new Vector3(0.12f, 0.48f, 0.12f), Quaternion.Euler(15f, 0f, 0f));
            return b.Build("Arciere");
        }

        static Mesh BuildCavalry()
        {
            var b = new MeshBuilder();
            b.Box(SubDark, new Vector3(0f, 1.25f, 0f), new Vector3(0.55f, 0.70f, 1.9f));
            foreach (float x in new[] { -0.18f, 0.18f })
                foreach (float z in new[] { -0.7f, 0.7f })
                    b.Box(SubDark, new Vector3(x, 0.45f, z), new Vector3(0.14f, 0.9f, 0.14f));
            b.Box(SubDark, new Vector3(0f, 1.80f, 1.05f), new Vector3(0.28f, 0.45f, 0.75f), Quaternion.Euler(35f, 0f, 0f));
            b.Box(SubTeam, new Vector3(0f, 1.15f, 0f), new Vector3(0.62f, 0.40f, 1.5f));
            b.Box(SubTeam, new Vector3(0f, 1.98f, -0.10f), new Vector3(0.42f, 0.62f, 0.28f));
            b.Box(SubLight, new Vector3(0f, 2.42f, -0.10f), new Vector3(0.23f, 0.25f, 0.23f));
            b.Box(SubLight, new Vector3(0.30f, 2.05f, 1.0f), new Vector3(0.05f, 0.05f, 3.2f), Quaternion.Euler(-8f, 0f, 0f));
            return b.Build("Cavaliere");
        }

        static Mesh BuildBanner(UnitClass c)
        {
            var b = new MeshBuilder();
            b.Box(SubDark, new Vector3(0f, 4f, 0f), new Vector3(0.14f, 8f, 0.14f));
            Vector2 size;
            switch (c)
            {
                case UnitClass.FanteriaPesante: size = new Vector2(2.4f, 1.6f); break;
                case UnitClass.Picchieri: size = new Vector2(1.6f, 2.4f); break;
                case UnitClass.Arcieri: size = new Vector2(2.0f, 2.0f); break;
                case UnitClass.CavalleriaPesante: size = new Vector2(3.2f, 1.0f); break;
                default: size = new Vector2(2.8f, 2.4f); break;
            }
            var center = new Vector3(size.x * 0.5f + 0.07f, 8f - size.y * 0.5f - 0.1f, 0f);
            b.Box(SubTeam, center, new Vector3(size.x, size.y, 0.05f));
            // Emblema di classe
            switch (c)
            {
                case UnitClass.FanteriaPesante:
                    b.Box(SubLight, center, new Vector3(size.x * 0.6f, 0.28f, 0.09f));
                    break;
                case UnitClass.Picchieri:
                    b.Box(SubLight, center, new Vector3(0.28f, size.y * 0.7f, 0.09f));
                    break;
                case UnitClass.Arcieri:
                    b.Box(SubLight, center, new Vector3(size.x * 0.6f, 0.24f, 0.09f), Quaternion.Euler(0f, 0f, 45f));
                    b.Box(SubLight, center, new Vector3(size.x * 0.6f, 0.24f, 0.09f), Quaternion.Euler(0f, 0f, -45f));
                    break;
                case UnitClass.CavalleriaPesante:
                    b.Box(SubLight, center + new Vector3(-0.5f, 0f, 0f), new Vector3(0.22f, size.y * 0.7f, 0.09f));
                    b.Box(SubLight, center + new Vector3(0.3f, 0f, 0f), new Vector3(0.22f, size.y * 0.7f, 0.09f));
                    break;
                default:
                    // Unità speciale: corona (disegnata con il materiale oro)
                    b.Box(SubLight, center + new Vector3(0f, -0.3f, 0f), new Vector3(1.6f, 0.4f, 0.09f));
                    for (int k = -1; k <= 1; k++)
                        b.Box(SubLight, center + new Vector3(k * 0.65f, 0.2f, 0f), new Vector3(0.3f, 0.6f, 0.09f));
                    break;
            }
            return b.Build("Stendardo " + c);
        }

        static Mesh BuildRing(float inner, float outer, int segments)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                verts.Add(dir * inner);
                verts.Add(dir * outer);
                normals.Add(Vector3.up);
                normals.Add(Vector3.up);
                if (i == segments) break;
                int k = i * 2;
                // Senso orario visto dall'alto
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 3);
                tris.Add(k); tris.Add(k + 3); tris.Add(k + 2);
            }
            var m = new Mesh { name = "Anello" };
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Costruttore di mesh fatte di parallelepipedi, con 3 submesh.</summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<int>[] _t = { new List<int>(), new List<int>(), new List<int>() };

        static readonly Vector3[] Dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        public void Box(int submesh, Vector3 center, Vector3 size)
        {
            Box(submesh, center, size, Quaternion.identity);
        }

        public void Box(int submesh, Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 hs = size * 0.5f;
            foreach (var d in Dirs)
            {
                Vector3 a, b;
                if (d.y != 0f) { a = Vector3.right; b = Vector3.forward; }
                else if (d.x != 0f) { a = Vector3.forward; b = Vector3.up; }
                else { a = Vector3.right; b = Vector3.up; }
                float ha = Mathf.Abs(Vector3.Dot(a, hs)), hb = Mathf.Abs(Vector3.Dot(b, hs));
                Vector3 fc = Vector3.Scale(d, hs);
                Vector3 p0 = fc - a * ha - b * hb, p1 = fc - a * ha + b * hb, p2 = fc + a * ha + b * hb, p3 = fc + a * ha - b * hb;
                int start = _v.Count;
                _v.Add(center + rotation * p0);
                _v.Add(center + rotation * p1);
                _v.Add(center + rotation * p2);
                _v.Add(center + rotation * p3);
                Vector3 n = rotation * d;
                for (int i = 0; i < 4; i++) _n.Add(n);
                // In Unity la faccia anteriore ha i vertici in senso orario: Cross(p1 - p0, p2 - p0) deve puntare fuori.
                bool outward = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), d) > 0f;
                var t = _t[submesh];
                if (outward)
                {
                    t.Add(start); t.Add(start + 1); t.Add(start + 2);
                    t.Add(start); t.Add(start + 2); t.Add(start + 3);
                }
                else
                {
                    t.Add(start); t.Add(start + 2); t.Add(start + 1);
                    t.Add(start); t.Add(start + 3); t.Add(start + 2);
                }
            }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.subMeshCount = 3;
            for (int s = 0; s < 3; s++) m.SetTriangles(_t[s], s);
            m.RecalculateBounds();
            return m;
        }
    }
}
