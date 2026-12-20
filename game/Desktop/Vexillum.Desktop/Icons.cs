using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;

namespace Vexillum.Desktop
{
    /// <summary>
    /// Icone dei quadratini. Unità ed edifici sono rendering dei loro stessi modelli 3D (disegnati una volta all'avvio in una texture);
    /// ordini, formazioni, risorse e ricerche sono simboli vettoriali disegnati in 2D.
    /// </summary>
    public static class Icons
    {
        const int Size = 96;
        static readonly Dictionary<string, RenderTexture2D> _rt = new Dictionary<string, RenderTexture2D>();

        // Icone disegnate con Blender (tools/icons), incorporate come risorse; se mancano si usa il disegno vettoriale.
        static readonly Dictionary<string, Texture2D> _png = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> _missing = new HashSet<string>();

        /// <summary>L'unità speciale della civiltà del giocatore va a cavallo (icona del cavaliere invece del campione a piedi).</summary>
        public static bool SpecialCav;

        static string PngName(string key)
        {
            string[] p = key.Split(':');
            if (p[0] == "tech") return "tech_" + TechCategory(p[1]);
            if (key == "unit:Speciale:cav") return "unit_SpecialeCav";
            return string.Join("_", p);
        }

        static bool TryPng(string key, out Texture2D tex)
        {
            tex = default;
            if (key == "unit:Speciale" && SpecialCav) key = "unit:Speciale:cav";
            if (_png.TryGetValue(key, out tex)) return true;
            if (_missing.Contains(key)) return false;
            string name = "icons/" + PngName(key) + ".png";
            using (var st = typeof(Icons).Assembly.GetManifestResourceStream(name))
            {
                if (st == null) { _missing.Add(key); return false; }
                var ms = new System.IO.MemoryStream();
                st.CopyTo(ms);
                var bytes = ms.ToArray();
                var img = Raylib.LoadImageFromMemory(".png", bytes);
                tex = Raylib.LoadTextureFromImage(img);
                Raylib.UnloadImage(img);
                Raylib.GenTextureMipmaps(ref tex);
                Raylib.SetTextureFilter(tex, TextureFilter.Trilinear);
                _png[key] = tex;
                return true;
            }
        }

        /// <summary>Categoria dell'icona di una tecnologia (dal nome).</summary>
        public static string TechCategory(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("torre") || n.Contains("mura") || n.Contains("muratura") || n.Contains("bastione") || n.Contains("caditoie") || n.Contains("architettura") || n.Contains("argano")) return "tower";
            if (n.Contains("balistica") || n.Contains("ingegneria")) return "gear";
            if (n.Contains("chimica")) return "flask";
            if (n.Contains("rotazione") || n.Contains("aratro")) return "wheat";
            if (n.Contains("sergenti")) return "sword";
            if (n.Contains("arco") || n.Contains("archi")) return "bow";
            if (n.Contains("stalli") || n.Contains("allevamento") || n.Contains("grifone")) return "horseshoe";
            if (n.Contains("marcia")) return "march";
            if (n.Contains("carroccio")) return "flag";
            if (n.Contains("tesoro")) return "coin";
            if (n.Contains("medicina")) return "cross";
            return "scroll";
        }

        public static void Init()
        {
            Rlgl.SetClipPlanes(1.0, 1000.0);
            Rlgl.DisableBackfaceCulling();
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var cls = (UnitClass)c;
                Render("unit:" + cls, Models.Unit(cls, cls == UnitClass.Speciale ? UnitClass.FanteriaPesante : cls, 0), 0.6f, 0.5f, GameRules.IsSiegeClass(cls) ? 1.25f : 1.9f);
            }
            for (int k = 0; k < 14; k++)
                Render("bld:" + (BuildingKind)k, Models.Building((BuildingKind)k, 0), 0.65f, 0.6f, 1.12f);
        }

        static void Render(string key, Mesh mesh, float yaw, float pitch, float zoomMul)
        {
            var bb = Raylib.GetMeshBoundingBox(mesh);
            var center = (bb.Min + bb.Max) * 0.5f;
            float dx = bb.Max.X - bb.Min.X, dy = bb.Max.Y - bb.Min.Y, dz = bb.Max.Z - bb.Min.Z;
            float size = Math.Max(MathF.Sqrt(dx * dx + dz * dz) * 0.78f + dy * 0.25f, dy * 1.15f) * 1.12f / zoomMul;
            float dist = size * 3f + 10f;
            var pos = center + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)) * dist;
            var cam = new Camera3D(pos, center, new Vector3(0, 1, 0), size, CameraProjection.Orthographic);
            var rt = Raylib.LoadRenderTexture(Size, Size);
            Raylib.SetTextureFilter(rt.Texture, TextureFilter.Bilinear);
            Raylib.BeginTextureMode(rt);
            Raylib.ClearBackground(new Color(0, 0, 0, 0));
            Raylib.BeginMode3D(cam);
            Models.PlainLighting(pos);
            Models.Draw(mesh, Matrix4x4.Identity, Color.White);
            Raylib.EndMode3D();
            Raylib.EndTextureMode();
            _rt[key] = rt;
        }

        /// <summary>Diagnostica (--icons): disegna tutte le icone in una griglia.</summary>
        public static void Sheet(float x0, float y0)
        {
            var keys = new List<string>(_rt.Keys);
            keys.AddRange(new[] { "hold", "stop", "merge", "fmt:linea", "fmt:colonna", "fmt:quadrato", "fmt:cuneo", "fmt:sparso", "group", "undo", "clear", "auto", "tier", "upg", "rally", "rallyoff", "demolish", "trade:f:l", "trade:l:o", "trade:o:f", "up:0", "up:1", "up:2", "up:3", "up:4" });
            foreach (var t in new[] { "architettura", "balistica", "torre di guardia", "chimica", "rotazione delle colture", "sergenti istruttori", "maestri d'arco", "stallieri", "marcia forzata", "carroccio", "tesoro della Corona", "medicina", "ingegneria" }) keys.Add("tech:" + t);
            for (int i = 0; i < keys.Count; i++)
            {
                var r = new Rectangle(x0 + (i % 10) * 70, y0 + (i / 10) * 70, 64, 64);
                Raylib.DrawRectangleRec(r, new Color(52, 58, 72, 255));
                Draw(keys[i], new Rectangle(r.X + 4, r.Y + 4, 56, 56), true);
            }
        }

        // ───────────── Disegno ─────────────

        static bool _on;

        static Color Col(int r, int g, int b, int a = 255)
        {
            if (_on) return new Color(r, g, b, a);
            int gr = (r + g + b) / 3;
            return new Color((int)(gr * 0.55f + 40), (int)(gr * 0.55f + 42), (int)(gr * 0.55f + 48), a);
        }

        static Vector2 P(Rectangle r, float u, float v) { return new Vector2(r.X + u * r.Width, r.Y + v * r.Height); }

        static void Tri(Rectangle r, float u1, float v1, float u2, float v2, float u3, float v3, Color c)
        {
            var a = P(r, u1, v1); var b = P(r, u2, v2); var d = P(r, u3, v3);
            float cross = (b.X - a.X) * (d.Y - a.Y) - (b.Y - a.Y) * (d.X - a.X);
            if (cross > 0) Raylib.DrawTriangle(a, d, b, c); else Raylib.DrawTriangle(a, b, d, c);
        }

        static void Line(Rectangle r, float u1, float v1, float u2, float v2, float th, Color c) { Raylib.DrawLineEx(P(r, u1, v1), P(r, u2, v2), Math.Max(1.5f, th * r.Width), c); }

        static void Box(Rectangle r, float u1, float v1, float u2, float v2, Color c)
        {
            var a = P(r, u1, v1); var b = P(r, u2, v2);
            Raylib.DrawRectangleRec(new Rectangle(a.X, a.Y, b.X - a.X, b.Y - a.Y), c);
        }

        static void Dot(Rectangle r, float u, float v, float rad, Color c) { Raylib.DrawCircleV(P(r, u, v), Math.Max(1.5f, rad * r.Width), c); }

        static Rectangle Sub(Rectangle r, float u, float v, float w, float h) { return new Rectangle(r.X + u * r.Width, r.Y + v * r.Height, w * r.Width, h * r.Height); }

        /// <summary>Ritratto a tutto riquadro (unità e lavoratore, con il fondo colorato per ruolo): va disegnato senza margine.</summary>
        public static bool IsPortrait(string key) { return key.StartsWith("unit:") || key == "worker"; }

        /// <summary>Disegna l'icona <paramref name="key"/> nel riquadro; false se la chiave non esiste.</summary>
        public static bool Draw(string key, Rectangle r, bool enabled)
        {
            _on = enabled;
            if (TryPng(key, out var png))
            {
                var tint = enabled ? Color.White : new Color(110, 112, 122, 200);
                Raylib.DrawTexturePro(png, new Rectangle(0, 0, png.Width, png.Height), r, Vector2.Zero, 0f, tint);
                return true;
            }
            if (_rt.TryGetValue(key, out var rt))
            {
                var tint = enabled ? Color.White : new Color(110, 112, 122, 200);
                Raylib.DrawTexturePro(rt.Texture, new Rectangle(0, 0, rt.Texture.Width, -rt.Texture.Height), r, Vector2.Zero, 0f, tint);
                return true;
            }
            string[] p = key.Split(':');
            switch (p[0])
            {
                case "hold": Shield(r, Col(200, 210, 230)); Line(r, 0.5f, 0.3f, 0.5f, 0.7f, 0.07f, Col(60, 70, 100)); Line(r, 0.32f, 0.42f, 0.68f, 0.42f, 0.07f, Col(60, 70, 100)); break;
                case "stop": Raylib.DrawPoly(P(r, 0.5f, 0.5f), 8, r.Width * 0.4f, 22.5f, Col(214, 78, 66)); Box(r, 0.28f, 0.44f, 0.72f, 0.56f, Col(255, 255, 255)); break;
                case "merge": Arrow(r, 0.08f, 0.5f, 0.42f, 0.5f, Col(150, 210, 255)); Arrow(r, 0.92f, 0.5f, 0.58f, 0.5f, Col(150, 210, 255)); Dot(r, 0.5f, 0.5f, 0.07f, Col(255, 255, 255)); break;
                case "fmt": Formation(r, p[1]); break;
                case "group": Raylib.DrawRing(P(r, 0.5f, 0.5f), r.Width * 0.36f, r.Width * 0.41f, 0, 360, 32, Col(150, 210, 255)); Dot(r, 0.38f, 0.58f, 0.07f, Col(255, 255, 255)); Dot(r, 0.62f, 0.58f, 0.07f, Col(255, 255, 255)); Dot(r, 0.5f, 0.36f, 0.07f, Col(255, 255, 255)); break;
                case "undo": Arrow(r, 0.85f, 0.5f, 0.2f, 0.5f, Col(240, 220, 150)); Line(r, 0.85f, 0.5f, 0.85f, 0.8f, 0.07f, Col(240, 220, 150)); break;
                case "clear": Box(r, 0.28f, 0.34f, 0.72f, 0.86f, Col(190, 195, 205)); Box(r, 0.22f, 0.22f, 0.78f, 0.31f, Col(150, 156, 168)); Box(r, 0.4f, 0.14f, 0.6f, 0.22f, Col(150, 156, 168)); Line(r, 0.4f, 0.42f, 0.4f, 0.78f, 0.05f, Col(80, 84, 94)); Line(r, 0.6f, 0.42f, 0.6f, 0.78f, 0.05f, Col(80, 84, 94)); break;
                case "auto": Raylib.DrawRing(P(r, 0.5f, 0.5f), r.Width * 0.28f, r.Width * 0.36f, 40, 330, 32, Col(150, 230, 160)); Tri(r, 0.86f, 0.32f, 0.5f, 0.2f, 0.78f, 0.52f, Col(150, 230, 160)); break;
                case "tier": Tri(r, 0.5f, 0.1f, 0.14f, 0.5f, 0.86f, 0.5f, Col(255, 214, 102)); Box(r, 0.38f, 0.5f, 0.62f, 0.9f, Col(255, 214, 102)); break;
                case "upg": Tri(r, 0.5f, 0.12f, 0.2f, 0.45f, 0.8f, 0.45f, Col(150, 230, 160)); Box(r, 0.4f, 0.45f, 0.6f, 0.7f, Col(150, 230, 160)); Box(r, 0.25f, 0.78f, 0.75f, 0.88f, Col(150, 230, 160)); break;
                case "rally": Flag(r, Col(90, 150, 255)); break;
                case "rallyoff": Flag(r, Col(120, 126, 140)); Line(r, 0.15f, 0.15f, 0.85f, 0.85f, 0.08f, Col(230, 90, 80)); break;
                case "demolish": Hammer(r); break;
                case "worker":
                case "idle":
                {
                    var team = Session.TeamColors[0];
                    var tc = Col(team.R, team.G, team.B);
                    Dot(r, 0.42f, 0.24f, 0.11f, Col(226, 184, 150));
                    Tri(r, 0.42f, 0.08f, 0.28f, 0.22f, 0.56f, 0.22f, tc);
                    Box(r, 0.28f, 0.36f, 0.56f, 0.7f, Col(150, 120, 80));
                    Box(r, 0.28f, 0.36f, 0.56f, 0.45f, tc);
                    Box(r, 0.3f, 0.7f, 0.39f, 0.9f, Col(96, 68, 44));
                    Box(r, 0.45f, 0.7f, 0.54f, 0.9f, Col(96, 68, 44));
                    Line(r, 0.6f, 0.62f, 0.78f, 0.3f, 0.05f, Col(128, 90, 54));
                    Box(r, 0.7f, 0.22f, 0.88f, 0.34f, Col(170, 176, 186));
                    if (p[0] == "idle") { Line(r, 0.66f, 0.5f, 0.86f, 0.5f, 0.04f, Col(255, 214, 102)); Line(r, 0.86f, 0.5f, 0.66f, 0.68f, 0.04f, Col(255, 214, 102)); Line(r, 0.66f, 0.68f, 0.86f, 0.68f, 0.04f, Col(255, 214, 102)); }
                    break;
                }
                case "res": Res(r, p[1]); break;
                case "trade": Res(Sub(r, 0.0f, 0.15f, 0.5f, 0.5f), p[1]); Res(Sub(r, 0.5f, 0.35f, 0.5f, 0.5f), p[2]); Arrow(r, 0.2f, 0.78f, 0.8f, 0.78f, Col(240, 240, 240)); Line(r, 0.5f, 0.12f, 0.5f, 0.12f, 0.01f, Col(0, 0, 0, 0)); break;
                case "up":
                    switch (p[1])
                    {
                        case "0": Sword(r); break;
                        case "1": Bow(r); break;
                        case "2": Shield(r, Col(160, 190, 235)); Sword(Sub(r, 0.45f, 0.45f, 0.55f, 0.55f)); break;
                        case "3": Shield(r, Col(160, 190, 235)); Horseshoe(Sub(r, 0.45f, 0.45f, 0.55f, 0.55f)); break;
                        default: Shield(r, Col(160, 190, 235)); Bow(Sub(r, 0.45f, 0.45f, 0.55f, 0.55f)); break;
                    }
                    break;
                case "tech": Tech(r, p[1]); break;
                default: return false;
            }
            return true;
        }

        static void Shield(Rectangle r, Color c)
        {
            var dark = Col(40, 48, 70);
            Tri(r, 0.16f, 0.14f, 0.84f, 0.14f, 0.84f, 0.55f, dark); Tri(r, 0.16f, 0.14f, 0.84f, 0.55f, 0.16f, 0.55f, dark); Tri(r, 0.16f, 0.55f, 0.84f, 0.55f, 0.5f, 0.92f, dark);
            Tri(r, 0.22f, 0.2f, 0.78f, 0.2f, 0.78f, 0.54f, c); Tri(r, 0.22f, 0.2f, 0.78f, 0.54f, 0.22f, 0.54f, c); Tri(r, 0.22f, 0.54f, 0.78f, 0.54f, 0.5f, 0.84f, c);
        }

        static void Sword(Rectangle r)
        {
            Line(r, 0.22f, 0.8f, 0.78f, 0.22f, 0.1f, Col(225, 230, 240));
            Line(r, 0.3f, 0.5f, 0.5f, 0.7f, 0.08f, Col(150, 110, 60));
            Line(r, 0.2f, 0.82f, 0.3f, 0.72f, 0.1f, Col(150, 110, 60));
            Tri(r, 0.78f, 0.22f, 0.9f, 0.1f, 0.7f, 0.2f, Col(245, 248, 255));
        }

        static void Bow(Rectangle r)
        {
            Raylib.DrawRing(P(r, 0.15f, 0.5f), r.Width * 0.5f, r.Width * 0.57f, -62, 62, 24, Col(170, 120, 70));
            var a = P(r, 0.15f + 0.535f * MathF.Cos(-62 * MathF.PI / 180f), 0.5f + 0.535f * MathF.Sin(-62 * MathF.PI / 180f) * 1f);
            Line(r, 0.4f, 0.1f, 0.4f, 0.9f, 0.03f, Col(235, 232, 215));
            Arrow(r, 0.2f, 0.5f, 0.95f, 0.5f, Col(220, 220, 225));
        }

        static void Horseshoe(Rectangle r)
        {
            Raylib.DrawRing(P(r, 0.5f, 0.52f), r.Width * 0.2f, r.Width * 0.34f, 300, 600, 32, Col(210, 215, 225));
            Dot(r, 0.2f, 0.28f, 0.05f, Col(210, 215, 225)); Dot(r, 0.8f, 0.28f, 0.05f, Col(210, 215, 225));
        }

        static void Arrow(Rectangle r, float u1, float v1, float u2, float v2, Color c)
        {
            Line(r, u1, v1, u2, v2, 0.07f, c);
            float dx = u2 - u1, dy = v2 - v1, len = MathF.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) return;
            dx /= len; dy /= len;
            float hx = u2, hy = v2, s = 0.17f;
            Tri(r, hx + dx * 0.06f, hy + dy * 0.06f, hx - dx * s - dy * s * 0.7f, hy - dy * s + dx * s * 0.7f, hx - dx * s + dy * s * 0.7f, hy - dy * s - dx * s * 0.7f, c);
        }

        static void Flag(Rectangle r, Color c)
        {
            Line(r, 0.3f, 0.92f, 0.3f, 0.12f, 0.06f, Col(150, 110, 60));
            Tri(r, 0.3f, 0.12f, 0.88f, 0.28f, 0.3f, 0.46f, c);
        }

        static void Hammer(Rectangle r)
        {
            Line(r, 0.25f, 0.85f, 0.65f, 0.3f, 0.09f, Col(160, 112, 66));
            var c = P(r, 0.62f, 0.26f);
            Raylib.DrawRectanglePro(new Rectangle(c.X, c.Y, r.Width * 0.5f, r.Width * 0.26f), new Vector2(r.Width * 0.25f, r.Width * 0.13f), -36f, Col(190, 196, 208));
            Line(r, 0.55f, 0.9f, 0.9f, 0.9f, 0.05f, Col(230, 90, 80));
        }

        static void Formation(Rectangle r, string kind)
        {
            var c = Col(150, 210, 255);
            float d = 0.075f;
            switch (kind)
            {
                case "linea": for (int row = 0; row < 2; row++) for (int i = 0; i < 5; i++) Dot(r, 0.14f + i * 0.18f, 0.4f + row * 0.2f, d, c); break;
                case "colonna": for (int row = 0; row < 5; row++) for (int i = 0; i < 2; i++) Dot(r, 0.38f + i * 0.24f, 0.14f + row * 0.18f, d, c); break;
                case "quadrato": for (int i = 0; i < 4; i++) { Dot(r, 0.2f + i * 0.2f, 0.2f, d, c); Dot(r, 0.2f + i * 0.2f, 0.8f, d, c); } for (int i = 1; i < 3; i++) { Dot(r, 0.2f, 0.2f + i * 0.2f, d, c); Dot(r, 0.8f, 0.2f + i * 0.2f, d, c); } break;
                case "cuneo": Dot(r, 0.5f, 0.14f, d, c); for (int i = 0; i < 2; i++) Dot(r, 0.37f + i * 0.26f, 0.34f, d, c); for (int i = 0; i < 3; i++) Dot(r, 0.24f + i * 0.26f, 0.54f, d, c); for (int i = 0; i < 4; i++) Dot(r, 0.11f + i * 0.26f, 0.74f, d, c); break;
                default:
                    float[,] pts = { { 0.2f, 0.2f }, { 0.6f, 0.14f }, { 0.82f, 0.4f }, { 0.4f, 0.4f }, { 0.16f, 0.64f }, { 0.58f, 0.7f }, { 0.84f, 0.86f }, { 0.34f, 0.88f } };
                    for (int i = 0; i < pts.GetLength(0); i++) Dot(r, pts[i, 0], pts[i, 1], d, c);
                    break;
            }
        }

        static void Res(Rectangle r, string res)
        {
            switch (res)
            {
                case "f": Wheat(r); break;
                case "l": Box(r, 0.1f, 0.3f, 0.9f, 0.7f, Col(140, 98, 58)); Dot(r, 0.12f, 0.5f, 0.2f, Col(196, 150, 96)); Dot(r, 0.12f, 0.5f, 0.08f, Col(140, 98, 58)); break;
                default: Dot(r, 0.5f, 0.5f, 0.4f, Col(210, 160, 30)); Dot(r, 0.5f, 0.5f, 0.32f, Col(250, 210, 70)); Line(r, 0.5f, 0.32f, 0.5f, 0.68f, 0.07f, Col(190, 140, 20)); break;
            }
        }

        static void Wheat(Rectangle r)
        {
            var c = Col(236, 200, 80);
            Line(r, 0.5f, 0.95f, 0.5f, 0.15f, 0.05f, Col(190, 160, 60));
            for (int i = 0; i < 3; i++)
            {
                float y = 0.28f + i * 0.17f;
                Raylib.DrawEllipse((int)P(r, 0.36f, y).X, (int)P(r, 0.36f, y).Y, r.Width * 0.12f, r.Width * 0.07f, c);
                Raylib.DrawEllipse((int)P(r, 0.64f, y).X, (int)P(r, 0.64f, y).Y, r.Width * 0.12f, r.Width * 0.07f, c);
            }
            Raylib.DrawEllipse((int)P(r, 0.5f, 0.14f).X, (int)P(r, 0.5f, 0.14f).Y, r.Width * 0.07f, r.Width * 0.1f, c);
        }

        static void Tower(Rectangle r, Color c)
        {
            Box(r, 0.28f, 0.3f, 0.72f, 0.92f, c);
            Box(r, 0.22f, 0.2f, 0.78f, 0.32f, Col(180, 176, 168));
            for (int i = 0; i < 3; i++) Box(r, 0.22f + i * 0.26f, 0.08f, 0.32f + i * 0.26f, 0.2f, Col(180, 176, 168));
            Box(r, 0.42f, 0.62f, 0.58f, 0.92f, Col(50, 40, 34));
        }

        static void Gear(Rectangle r, Color c)
        {
            var ctr = P(r, 0.5f, 0.5f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.PI / 4f;
                var t = ctr + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r.Width * 0.36f;
                Raylib.DrawCircleV(t, r.Width * 0.09f, c);
            }
            Raylib.DrawCircleV(ctr, r.Width * 0.33f, c);
            Raylib.DrawCircleV(ctr, r.Width * 0.13f, Col(40, 44, 54));
        }

        static void Flask(Rectangle r)
        {
            Box(r, 0.42f, 0.1f, 0.58f, 0.4f, Col(200, 220, 235));
            Tri(r, 0.5f, 0.36f, 0.14f, 0.88f, 0.86f, 0.88f, Col(200, 220, 235));
            Tri(r, 0.5f, 0.58f, 0.24f, 0.84f, 0.76f, 0.84f, Col(110, 220, 130));
        }

        static void Cross(Rectangle r)
        {
            Box(r, 0.4f, 0.12f, 0.6f, 0.88f, Col(230, 80, 76)); Box(r, 0.12f, 0.4f, 0.88f, 0.6f, Col(230, 80, 76));
        }

        static void Anvil(Rectangle r)
        {
            var c = Col(170, 176, 188);
            Box(r, 0.2f, 0.3f, 0.82f, 0.52f, c); Tri(r, 0.2f, 0.3f, 0.2f, 0.5f, 0.02f, 0.34f, c);
            Box(r, 0.38f, 0.52f, 0.64f, 0.7f, c); Box(r, 0.26f, 0.7f, 0.76f, 0.84f, c);
        }

        static void Coin(Rectangle r) { Res(r, "o"); }

        static void March(Rectangle r)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = 0.12f + i * 0.26f;
                Line(r, x, 0.22f, x + 0.2f, 0.5f, 0.09f, Col(255, 214, 102)); Line(r, x + 0.2f, 0.5f, x, 0.78f, 0.09f, Col(255, 214, 102));
            }
        }

        static void Scroll(Rectangle r)
        {
            Box(r, 0.2f, 0.18f, 0.8f, 0.82f, Col(236, 224, 190));
            for (int i = 0; i < 4; i++) Line(r, 0.3f, 0.32f + i * 0.14f, 0.7f, 0.32f + i * 0.14f, 0.04f, Col(120, 100, 70));
        }

        static void Tech(Rectangle r, string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("torre") || n.Contains("mura") || n.Contains("muratura") || n.Contains("bastione") || n.Contains("caditoie") || n.Contains("architettura") || n.Contains("argano")) Tower(r, Col(200, 196, 188));
            else if (n.Contains("balistica") || n.Contains("ingegneria")) Gear(r, Col(190, 196, 208));
            else if (n.Contains("chimica")) Flask(r);
            else if (n.Contains("rotazione") || n.Contains("aratro")) Wheat(r);
            else if (n.Contains("sergenti")) { Sword(r); }
            else if (n.Contains("arco") || n.Contains("archi")) Bow(r);
            else if (n.Contains("stalli") || n.Contains("allevamento") || n.Contains("grifone")) Horseshoe(r);
            else if (n.Contains("marcia")) March(r);
            else if (n.Contains("carroccio")) Flag(r, Col(200, 60, 56));
            else if (n.Contains("tesoro")) Coin(r);
            else if (n.Contains("medicina")) Cross(r);
            else Scroll(r);
        }
    }
}
