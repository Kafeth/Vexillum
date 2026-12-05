using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Vexillum.Core;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Mesh e materiali generati da codice (nessun asset da importare).
    /// Ogni mesh ha 3 submesh: 0 = colore di squadra, 1 = scuro (legno, cuoio, cavallo), 2 = chiaro (metallo, pietra).
    /// Un'unità simulata vale <see cref="GameRules.SoldierScale"/> uomini: la si disegna come un blocco di 4×4 figure
    /// (da vicino) o come un solo parallelepipedo (da lontano). Le armi d'assedio sono una macchina con i serventi.
    /// </summary>
    public sealed class RenderAssets
    {
        public const int SubTeam = 0, SubDark = 1, SubLight = 2;

        /// <summary>Blocco di figure per classe (vista ravvicinata).</summary>
        public readonly Mesh[] Units = new Mesh[UnitClasses.Count];
        /// <summary>Blocco semplice per classe (vista lontana).</summary>
        public readonly Mesh[] UnitsFar = new Mesh[UnitClasses.Count];
        public readonly Mesh[] Buildings = new Mesh[14];
        public Mesh Banner, Ring, Arrow, Stone, Tree, GoldRock, Scaffold, Quad;
        public readonly Material[] Team = new Material[2];
        public Material Neutral, Dark, Light, Gold, Field, Selection, Ghost, GhostBad, Leaf, Ore, Terrain, Fog;

        static RenderAssets _instance;
        public static RenderAssets Instance { get { if (_instance == null) _instance = Create(); return _instance; } }

        public static void Reset() { _instance = null; }

        static RenderAssets Create()
        {
            var a = new RenderAssets();
            for (int t = 0; t < 2; t++) a.Team[t] = MakeMaterial(GameSession.TeamColors[t]);
            a.Neutral = MakeMaterial(new Color(0.82f, 0.80f, 0.74f));
            a.Dark = MakeMaterial(new Color(0.32f, 0.23f, 0.16f));
            a.Light = MakeMaterial(new Color(0.74f, 0.72f, 0.68f));
            a.Gold = MakeMaterial(new Color(0.92f, 0.74f, 0.25f));
            a.Field = MakeMaterial(new Color(0.80f, 0.68f, 0.32f));
            a.Selection = MakeMaterial(new Color(1f, 0.86f, 0.2f));
            a.Ghost = MakeMaterial(new Color(0.55f, 0.95f, 0.55f));
            a.GhostBad = MakeMaterial(new Color(0.95f, 0.35f, 0.3f));
            a.Leaf = MakeMaterial(new Color(0.20f, 0.38f, 0.18f));
            a.Ore = MakeMaterial(new Color(0.95f, 0.78f, 0.20f));
            a.Terrain = MakeMaterial(Color.white);

            for (int c = 0; c < UnitClasses.Count; c++)
            {
                a.Units[c] = BuildUnitBlock((UnitClass)c);
                a.UnitsFar[c] = BuildFarBlock((UnitClass)c);
            }
            for (int k = 0; k < a.Buildings.Length; k++) a.Buildings[k] = BuildBuilding((BuildingKind)k);
            a.Banner = BuildBanner();
            a.Ring = BuildRing(0.90f, 1f, 64);
            var ab = new MeshBuilder();
            ab.Box(SubDark, Vector3.zero, new Vector3(0.06f, 0.06f, 1.2f));
            a.Arrow = ab.Build("Freccia");
            var sb = new MeshBuilder();
            sb.Box(SubLight, Vector3.zero, new Vector3(0.9f, 0.8f, 0.9f), Quaternion.Euler(20f, 30f, 10f));
            a.Stone = sb.Build("Pietra");
            a.Tree = BuildTree();
            a.GoldRock = BuildGoldRock();
            var sc = new MeshBuilder();
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? -1f : 1f, z = (i & 2) == 0 ? -1f : 1f;
                sc.Box(SubDark, new Vector3(x, 0.5f, z), new Vector3(0.06f, 1f, 0.06f));
            }
            sc.Box(SubDark, new Vector3(0f, 1f, -1f), new Vector3(2f, 0.05f, 0.05f));
            sc.Box(SubDark, new Vector3(0f, 1f, 1f), new Vector3(2f, 0.05f, 0.05f));
            sc.Box(SubDark, new Vector3(-1f, 1f, 0f), new Vector3(0.05f, 0.05f, 2f));
            sc.Box(SubDark, new Vector3(1f, 1f, 0f), new Vector3(0.05f, 0.05f, 2f));
            a.Scaffold = sc.Build("Ponteggio");
            a.Quad = BuildQuad();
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
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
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
            if (submesh == SubTeam) return team >= 0 && team < 2 ? Team[team] : Neutral;
            if (submesh == SubDark) return Dark;
            return special ? Gold : Light;
        }

        // ───────────── Unità ─────────────

        static bool IsCavalryClass(UnitClass c)
        {
            return c == UnitClass.CavalleriaPesante || c == UnitClass.CavalleriaLeggera || c == UnitClass.ArcieriACavallo;
        }

        /// <summary>4×4 figure attorno all'origine, rivolte verso +Z. Lo speciale prende l'aspetto dell'archetipo (con i dettagli dorati).</summary>
        static Mesh BuildUnitBlock(UnitClass c)
        {
            var b = new MeshBuilder();
            if (GameRules.IsSiegeClass(c))
            {
                Siege(b, c);
                for (int i = 0; i < 4; i++) Figure(b, new Vector3(i < 2 ? -2.2f : 2.2f, 0f, (i & 1) == 0 ? -1.5f : -3.2f), UnitClass.FanteriaLeggera);
                return b.Build(c.ToString());
            }
            UnitClass look = c == UnitClass.Speciale ? UnitClass.FanteriaPesante : c;
            bool cav = IsCavalryClass(look);
            float sx = cav ? 2.4f : 1.3f, sz = cav ? 3.0f : 1.3f;
            var rng = new System.Random(17 + (int)c);
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                {
                    float jx = (float)(rng.NextDouble() - 0.5) * 0.25f, jz = (float)(rng.NextDouble() - 0.5) * 0.25f;
                    var o = new Vector3((col - 1.5f) * sx + jx, 0f, (row - 1.5f) * sz + jz);
                    Figure(b, o, look);
                }
            return b.Build(c.ToString());
        }

        static Mesh BuildFarBlock(UnitClass c)
        {
            var b = new MeshBuilder();
            if (GameRules.IsSiegeClass(c))
            {
                b.Box(SubDark, new Vector3(0f, 1.2f, 0f), new Vector3(3f, 2.4f, 5f));
                b.Box(SubTeam, new Vector3(0f, 2.6f, 0f), new Vector3(2f, 0.4f, 2f));
                return b.Build(c + " lontano");
            }
            bool cav = IsCavalryClass(c);
            float w = cav ? 9.6f : 5.2f, d = cav ? 12f : 5.2f, h = cav ? 2.6f : 1.8f;
            b.Box(SubTeam, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d));
            b.Box(SubLight, new Vector3(0f, h + 0.15f, 0f), new Vector3(w * 0.9f, 0.3f, d * 0.9f));
            return b.Build(c + " lontano");
        }

        static void Figure(MeshBuilder b, Vector3 o, UnitClass c)
        {
            bool cav = IsCavalryClass(c);
            float lift = 0f;
            if (cav)
            {
                // Cavallo
                b.Box(SubDark, o + new Vector3(0f, 1.25f, 0f), new Vector3(0.55f, 0.7f, 1.9f));
                for (int i = 0; i < 4; i++)
                    b.Box(SubDark, o + new Vector3((i & 1) == 0 ? -0.18f : 0.18f, 0.45f, (i & 2) == 0 ? -0.7f : 0.7f), new Vector3(0.14f, 0.9f, 0.14f));
                b.Box(SubDark, o + new Vector3(0f, 1.8f, 1.05f), new Vector3(0.28f, 0.45f, 0.75f), Quaternion.Euler(35f, 0f, 0f));
                b.Box(SubTeam, o + new Vector3(0f, 1.15f, 0f), new Vector3(0.62f, 0.4f, 1.4f));
                lift = 1.25f;
            }
            else b.Box(SubDark, o + new Vector3(0f, 0.42f, 0f), new Vector3(0.34f, 0.84f, 0.22f));
            bool armored = c == UnitClass.FanteriaPesante || c == UnitClass.CavalleriaPesante || c == UnitClass.Picchieri;
            b.Box(armored ? SubLight : SubTeam, o + new Vector3(0f, lift + 1.15f, 0f), new Vector3(0.44f, 0.66f, 0.28f));
            if (armored) b.Box(SubTeam, o + new Vector3(0f, lift + 1.0f, 0.02f), new Vector3(0.46f, 0.3f, 0.3f));
            b.Box(armored ? SubLight : SubDark, o + new Vector3(0f, lift + 1.62f, 0f), new Vector3(0.23f, 0.25f, 0.23f));
            switch (c)
            {
                case UnitClass.FanteriaPesante:
                    b.Box(SubTeam, o + new Vector3(-0.30f, 1.05f, 0.18f), new Vector3(0.07f, 0.75f, 0.55f));
                    b.Box(SubLight, o + new Vector3(0.30f, 1.0f, 0.32f), new Vector3(0.05f, 0.05f, 0.8f), Quaternion.Euler(-20f, 0f, 0f));
                    break;
                case UnitClass.FanteriaLeggera:
                    b.Box(SubDark, o + new Vector3(0.28f, 1.3f, 0.3f), new Vector3(0.04f, 0.04f, 1.8f), Quaternion.Euler(-35f, 0f, 0f));
                    break;
                case UnitClass.Picchieri:
                    b.Box(SubDark, o + new Vector3(0.24f, 1.55f, 1.4f), new Vector3(0.05f, 0.05f, 4.6f), Quaternion.Euler(-9f, 0f, 0f));
                    b.Box(SubLight, o + new Vector3(0.24f, 1.92f, 3.68f), new Vector3(0.08f, 0.08f, 0.3f), Quaternion.Euler(-9f, 0f, 0f));
                    break;
                case UnitClass.Arcieri:
                    b.Box(SubDark, o + new Vector3(-0.30f, 1.15f, 0.18f), new Vector3(0.04f, 1.35f, 0.06f));
                    b.Box(SubDark, o + new Vector3(0.14f, 1.30f, -0.20f), new Vector3(0.12f, 0.48f, 0.12f), Quaternion.Euler(15f, 0f, 0f));
                    break;
                case UnitClass.Balestrieri:
                    b.Box(SubDark, o + new Vector3(0f, 1.2f, 0.35f), new Vector3(0.08f, 0.08f, 0.7f));
                    b.Box(SubDark, o + new Vector3(0f, 1.22f, 0.62f), new Vector3(0.7f, 0.05f, 0.06f));
                    break;
                case UnitClass.CavalleriaPesante:
                    b.Box(SubLight, o + new Vector3(0.30f, 2.05f, 1.0f), new Vector3(0.05f, 0.05f, 3.2f), Quaternion.Euler(-8f, 0f, 0f));
                    break;
                case UnitClass.CavalleriaLeggera:
                    b.Box(SubLight, o + new Vector3(0.30f, 2.2f, 0.4f), new Vector3(0.04f, 0.04f, 1.0f), Quaternion.Euler(-30f, 0f, 0f));
                    break;
                case UnitClass.ArcieriACavallo:
                    b.Box(SubDark, o + new Vector3(-0.30f, 2.45f, 0.18f), new Vector3(0.04f, 1.2f, 0.06f));
                    break;
            }
        }

        static void Siege(MeshBuilder b, UnitClass c)
        {
            switch (c)
            {
                case UnitClass.Ariete:
                    b.Box(SubDark, new Vector3(0f, 1.6f, 0f), new Vector3(2.6f, 2.2f, 5.2f));
                    b.Box(SubTeam, new Vector3(0f, 2.9f, 0f), new Vector3(2.9f, 0.4f, 5.4f));
                    b.Box(SubLight, new Vector3(0f, 1.4f, 3.0f), new Vector3(0.5f, 0.5f, 1.4f));
                    for (int i = 0; i < 4; i++)
                        b.Box(SubDark, new Vector3(i < 2 ? -1.4f : 1.4f, 0.5f, (i & 1) == 0 ? -1.8f : 1.8f), new Vector3(0.25f, 1f, 1f));
                    break;
                case UnitClass.Mangano:
                    b.Box(SubDark, new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 0.4f, 4f));
                    b.Box(SubDark, new Vector3(-0.9f, 1.4f, 0f), new Vector3(0.25f, 2.2f, 0.25f));
                    b.Box(SubDark, new Vector3(0.9f, 1.4f, 0f), new Vector3(0.25f, 2.2f, 0.25f));
                    b.Box(SubDark, new Vector3(0f, 2.3f, -0.6f), new Vector3(0.2f, 0.2f, 4.2f), Quaternion.Euler(-35f, 0f, 0f));
                    b.Box(SubTeam, new Vector3(0f, 2.4f, 0f), new Vector3(2f, 0.2f, 0.3f));
                    break;
                default: // Balista
                    b.Box(SubDark, new Vector3(0f, 0.9f, 0f), new Vector3(0.4f, 0.4f, 3.2f));
                    b.Box(SubDark, new Vector3(0f, 1.1f, 1.2f), new Vector3(3.2f, 0.15f, 0.2f));
                    b.Box(SubDark, new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.9f, 0.4f));
                    b.Box(SubTeam, new Vector3(0f, 1.15f, -0.8f), new Vector3(0.8f, 0.2f, 0.8f));
                    break;
            }
        }

        static Mesh BuildBanner()
        {
            var b = new MeshBuilder();
            b.Box(SubDark, new Vector3(0f, 6f, 0f), new Vector3(0.25f, 12f, 0.25f));
            b.Box(SubTeam, new Vector3(1.9f, 10.6f, 0f), new Vector3(3.6f, 2.4f, 0.08f));
            b.Box(SubLight, new Vector3(0f, 12.2f, 0f), new Vector3(0.5f, 0.5f, 0.5f));
            return b.Build("Stendardo");
        }

        // ───────────── Edifici (dimensione dal raggio delle regole) ─────────────

        static Mesh BuildBuilding(BuildingKind k)
        {
            var b = new MeshBuilder();
            float r = GameRules.BuildingRadiusOf(k);
            switch (k)
            {
                case BuildingKind.Municipio:
                    b.Box(SubLight, new Vector3(0f, 5f, 0f), new Vector3(r * 1.3f, 10f, r * 1.3f));
                    b.Box(SubTeam, new Vector3(0f, 11.5f, 0f), new Vector3(r * 1.4f, 3f, r * 1.4f));
                    b.Box(SubLight, new Vector3(0f, 16f, 0f), new Vector3(r * 0.45f, 10f, r * 0.45f));
                    b.Box(SubTeam, new Vector3(0f, 22f, 0f), new Vector3(r * 0.55f, 2.5f, r * 0.55f));
                    for (int i = 0; i < 4; i++)
                        b.Box(SubLight, new Vector3((i & 1) == 0 ? -r * 0.8f : r * 0.8f, 6f, (i & 2) == 0 ? -r * 0.8f : r * 0.8f), new Vector3(3f, 12f, 3f));
                    break;
                case BuildingKind.Fattoria:
                    b.Box(SubDark, new Vector3(-r * 0.5f, 1.5f, -r * 0.5f), new Vector3(3f, 3f, 3f));
                    b.Box(SubTeam, new Vector3(-r * 0.5f, 3.3f, -r * 0.5f), new Vector3(3.4f, 0.6f, 3.4f));
                    break;
                case BuildingKind.Segheria:
                    b.Box(SubDark, new Vector3(0f, 2f, 0f), new Vector3(r * 1.2f, 4f, r * 0.9f));
                    b.Box(SubTeam, new Vector3(0f, 4.4f, 0f), new Vector3(r * 1.3f, 0.8f, r * 1.0f));
                    b.Box(SubDark, new Vector3(r * 0.9f, 0.6f, 0f), new Vector3(1.2f, 1.2f, r * 1.2f));
                    break;
                case BuildingKind.Miniera:
                    b.Box(SubLight, new Vector3(0f, 1.5f, 0f), new Vector3(r * 1.2f, 3f, r * 1.2f));
                    b.Box(SubDark, new Vector3(0f, 4f, 0f), new Vector3(0.4f, 5f, 0.4f));
                    b.Box(SubDark, new Vector3(0f, 6.4f, 0.6f), new Vector3(0.3f, 0.3f, 2.4f));
                    b.Box(SubTeam, new Vector3(0f, 3.2f, 0f), new Vector3(r * 1.3f, 0.5f, r * 1.3f));
                    break;
                case BuildingKind.Torre:
                    b.Box(SubLight, new Vector3(0f, 7f, 0f), new Vector3(r * 1.0f, 14f, r * 1.0f));
                    b.Box(SubLight, new Vector3(0f, 14.5f, 0f), new Vector3(r * 1.3f, 1.5f, r * 1.3f));
                    b.Box(SubTeam, new Vector3(0f, 16.5f, 0f), new Vector3(r * 0.9f, 2.5f, r * 0.9f));
                    break;
                case BuildingKind.Castello:
                    b.Box(SubLight, new Vector3(0f, 6f, 0f), new Vector3(r * 1.3f, 12f, r * 1.3f));
                    for (int i = 0; i < 4; i++)
                    {
                        var p = new Vector3((i & 1) == 0 ? -r * 0.75f : r * 0.75f, 0f, (i & 2) == 0 ? -r * 0.75f : r * 0.75f);
                        b.Box(SubLight, p + new Vector3(0f, 8f, 0f), new Vector3(5f, 16f, 5f));
                        b.Box(SubTeam, p + new Vector3(0f, 17f, 0f), new Vector3(5.6f, 2f, 5.6f));
                    }
                    b.Box(SubTeam, new Vector3(0f, 13f, 0f), new Vector3(r * 0.8f, 2f, r * 0.8f));
                    break;
                case BuildingKind.Muro:
                    b.Box(SubLight, new Vector3(0f, 3f, 0f), new Vector3(r * 2f, 6f, 2.5f));
                    b.Box(SubTeam, new Vector3(0f, 6.4f, 0f), new Vector3(r * 2f, 0.8f, 2.7f));
                    break;
                case BuildingKind.Fabbro:
                    b.Box(SubLight, new Vector3(0f, 2.5f, 0f), new Vector3(r * 1.3f, 5f, r * 1.0f));
                    b.Box(SubTeam, new Vector3(0f, 5.5f, 0f), new Vector3(r * 1.4f, 1f, r * 1.1f));
                    b.Box(SubLight, new Vector3(r * 0.45f, 7f, 0f), new Vector3(1.2f, 4f, 1.2f));
                    break;
                case BuildingKind.Granaio:
                    b.Box(SubDark, new Vector3(0f, 3f, 0f), new Vector3(r * 1.2f, 6f, r * 1.2f));
                    b.Box(SubTeam, new Vector3(0f, 6.8f, 0f), new Vector3(r * 1.3f, 1.6f, r * 1.3f));
                    break;
                case BuildingKind.Universita:
                    b.Box(SubLight, new Vector3(0f, 4f, 0f), new Vector3(r * 1.4f, 8f, r * 1.0f));
                    b.Box(SubTeam, new Vector3(0f, 8.8f, 0f), new Vector3(r * 1.5f, 1.6f, r * 1.1f));
                    b.Box(SubLight, new Vector3(0f, 11f, 0f), new Vector3(3f, 4f, 3f));
                    break;
                default: // Caserma, Tiro con l'arco, Scuderia, Laboratorio d'assedio
                    b.Box(SubDark, new Vector3(0f, 2.5f, 0f), new Vector3(r * 1.4f, 5f, r * 1.0f));
                    b.Box(SubTeam, new Vector3(0f, 5.6f, 0f), new Vector3(r * 1.5f, 1.2f, r * 1.1f));
                    if (k == BuildingKind.TiroConArco)
                        for (int i = 0; i < 3; i++) b.Box(SubLight, new Vector3((i - 1) * 3f, 1f, r * 0.9f), new Vector3(1.4f, 1.4f, 0.2f));
                    else if (k == BuildingKind.Scuderia)
                        b.Box(SubDark, new Vector3(0f, 0.6f, r * 0.9f), new Vector3(r * 1.4f, 1.2f, 0.15f));
                    else if (k == BuildingKind.LaboratorioAssedio)
                        b.Box(SubDark, new Vector3(r * 0.6f, 3f, r * 0.7f), new Vector3(0.3f, 0.3f, 6f), Quaternion.Euler(-40f, 0f, 0f));
                    else
                        b.Box(SubTeam, new Vector3(r * 0.7f, 4f, r * 0.6f), new Vector3(0.2f, 8f, 0.2f));
                    break;
            }
            return b.Build(GameRules.BuildingName(k));
        }

        static Mesh BuildTree()
        {
            var b = new MeshBuilder();
            b.Box(SubDark, new Vector3(0f, 1.5f, 0f), new Vector3(0.5f, 3f, 0.5f));
            b.Box(SubTeam, new Vector3(0f, 4.5f, 0f), new Vector3(3f, 3.5f, 3f));
            b.Box(SubTeam, new Vector3(0f, 7f, 0f), new Vector3(1.8f, 2f, 1.8f));
            return b.Build("Albero");
        }

        static Mesh BuildGoldRock()
        {
            var b = new MeshBuilder();
            b.Box(SubLight, new Vector3(0f, 1.2f, 0f), new Vector3(4f, 2.4f, 3.4f), Quaternion.Euler(0f, 20f, 8f));
            b.Box(SubLight, new Vector3(2.4f, 0.8f, 1.2f), new Vector3(2.2f, 1.6f, 2f), Quaternion.Euler(0f, -15f, 0f));
            b.Box(SubTeam, new Vector3(0.4f, 2.4f, 0.2f), new Vector3(1f, 0.5f, 0.8f), Quaternion.Euler(0f, 40f, 0f));
            b.Box(SubTeam, new Vector3(2.2f, 1.6f, 1.4f), new Vector3(0.6f, 0.4f, 0.6f));
            return b.Build("Oro");
        }

        static Mesh BuildQuad()
        {
            var m = new Mesh { name = "Quadrato" };
            m.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) });
            m.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.RecalculateBounds();
            return m;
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
