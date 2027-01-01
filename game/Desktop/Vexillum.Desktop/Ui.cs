using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace Vexillum.Desktop
{
    /// <summary>Interfaccia a modo immediato: testo, pannelli, pulsanti. Registra i riquadri dei pannelli per sapere se il mouse è sull'interfaccia.</summary>
    public static class Ui
    {
        public static Font Font;
        static bool _fontLoaded;
        public static readonly Color PanelBg = new Color(24, 26, 32, 225);
        public static readonly Color PanelEdge = new Color(70, 76, 90, 255);
        public static readonly Color Text = new Color(232, 232, 236, 255);
        public static readonly Color Dim = new Color(165, 170, 182, 255);
        public static readonly Color Accent = new Color(255, 214, 102, 255);
        public static readonly Color Good = new Color(150, 220, 150, 255);
        public static readonly Color Bad = new Color(255, 130, 110, 255);
        public static readonly Color BtnBg = new Color(52, 58, 72, 255);
        public static readonly Color BtnHover = new Color(78, 88, 110, 255);
        public static readonly Color BtnOff = new Color(38, 40, 48, 255);

        /// <summary>Riquadri dei pannelli disegnati nel fotogramma precedente e in quello corrente.</summary>
        static List<Rectangle> _prev = new List<Rectangle>(), _cur = new List<Rectangle>();
        public static string Tooltip;
        /// <summary>Posizione del mouse in coordinate dell'interfaccia (divise per la scala).</summary>
        public static Vector2 Mouse;
        /// <summary>Posizione del mouse in pixel reali della finestra (per il mondo 3D).</summary>
        public static Vector2 ScreenMouse;
        /// <summary>Scala effettiva di caratteri e pannelli in questo fotogramma.</summary>
        public static float Scale = 1f;
        /// <summary>La scala scelta non entra nella finestra ed è stata ridotta.</summary>
        public static bool ScaleLimited;
        /// <summary>Larghezza e altezza dell'area d'interfaccia (pixel della finestra divisi per la scala).</summary>
        public static int W, H;
        /// <summary>Area minima su cui sono disegnati i menu: la scala non la riduce oltre.</summary>
        const float MinW = 960f, MinH = 680f;
        public static bool LeftPressed, LeftReleased, LeftDown;
        /// <summary>Un pulsante ha già consumato il clic di questo fotogramma.</summary>
        public static bool ClickUsed;

        /// <summary>Dimensione in pixel con cui è rasterizzato il carattere attuale (0 = carattere di riserva di raylib).</summary>
        static int _fontPx;

        public static void LoadFont() { LoadFont(32); }

        /// <summary>Rasterizza il carattere a <paramref name="px"/> pixel: con l'interfaccia ingrandita si ricarica più grande, così resta nitido.</summary>
        static void LoadFont(int px)
        {
            if (_fontLoaded && px == _fontPx) return;
            if (_fontLoaded && _fontPx > 0) Raylib.UnloadFont(Font);
            _fontLoaded = true;
            _fontPx = 0;
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "font.ttf"), "/font.ttf",
                @"C:\Windows\Fonts\segoeui.ttf", @"C:\Windows\Fonts\arial.ttf",
                "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/dejavu/DejaVuSans.ttf",
                "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
                "/System/Library/Fonts/Supplemental/Arial.ttf", "/Library/Fonts/Arial.ttf",
            };
            foreach (var path in candidates)
            {
                if (!File.Exists(path)) continue;
                var list = new List<int>();
                for (int i = 32; i < 0x250; i++) list.Add(i);
                // Segni usati dall'interfaccia fuori dal blocco latino: meno, puntini, frecce, ×, ·
                foreach (int extra in new[] { 0x2212, 0x2026, 0x2192, 0x2190, 0x2013, 0x2014, 0x2022, 0x2605 }) list.Add(extra);
                var cps = list.ToArray();
                // Il carattere ▶ e ❚ non esistono in tutti i font: i pulsanti usano solo lettere e simboli latini
                Font = Raylib.LoadFontEx(path, px, cps, cps.Length);
                _fontPx = px;
                Raylib.SetTextureFilter(Font.Texture, TextureFilter.Bilinear);
                return;
            }
            Font = Raylib.GetFontDefault();
        }

        public static void BeginFrame()
        {
            var t = _prev; _prev = _cur; _cur = t; _cur.Clear();
            int sw = Raylib.GetScreenWidth(), sh = Raylib.GetScreenHeight();
            float fit = Math.Max(1f, Math.Min(sw / MinW, sh / MinH));
            float want = Settings.AutoTextScale ? fit : Settings.TextScale;
            Scale = want > 1f ? Math.Min(want, fit) : want;
            ScaleLimited = Scale < want - 0.001f;
            Fit = fit;
            W = (int)MathF.Floor(sw / Scale);
            H = (int)MathF.Floor(sh / Scale);
            ScreenMouse = Raylib.GetMousePosition();
            Mouse = ScreenMouse / Scale;
            if (_fontLoaded && _fontPx > 0) LoadFont(8 * (int)MathF.Round(4f * Math.Max(1f, Scale)));
            LeftPressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
            LeftReleased = Raylib.IsMouseButtonReleased(MouseButton.Left);
            LeftDown = Raylib.IsMouseButtonDown(MouseButton.Left);
            ClickUsed = false;
            Tooltip = null;
        }

        /// <summary>Da qui in poi tutto il disegno 2D è ingrandito della scala dell'interfaccia.</summary>
        public static void BeginScaled()
        {
            Rlgl.DrawRenderBatchActive();
            Rlgl.PushMatrix();
            Rlgl.Scalef(Scale, Scale, 1f);
        }

        public static void EndScaled()
        {
            Rlgl.DrawRenderBatchActive();
            Rlgl.PopMatrix();
        }

        /// <summary>Il punto (in pixel reali della finestra) è sopra un pannello dell'ultimo fotogramma completo.</summary>
        public static bool OverUi(Vector2 screen)
        {
            var p = screen / Scale;
            foreach (var r in _prev) if (Contains(r, p)) return true;
            foreach (var r in _cur) if (Contains(r, p)) return true;
            return false;
        }

        public static bool Contains(Rectangle r, Vector2 p) { return p.X >= r.X && p.X < r.X + r.Width && p.Y >= r.Y && p.Y < r.Y + r.Height; }

        /// <summary>Prima lettera maiuscola (i nomi delle regole sono in minuscolo).</summary>
        public static string Cap(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        /// <summary>Scala massima che lo schermo permette (l'interfaccia deve restare almeno 960×680 punti).</summary>
        public static float Fit = 1f;

        /// <summary>I testi piccoli (sotto 16 punti) si disegnano un po' più grandi, perché restino leggibili anche a scala 100%.</summary>
        static float Sz(float size) { return size < 16f ? size * Math.Min(1.15f, 16f / size) : size; }

        public static void Label(string s, float x, float y, float size, Color c)
        {
            float z = Sz(size);
            Raylib.DrawTextEx(Font, s, new Vector2(MathF.Round(x), MathF.Round(y - (z - size) * 0.5f)), z, 0f, c);
        }

        public static float Measure(string s, float size) { return Raylib.MeasureTextEx(Font, s, Sz(size), 0f).X; }

        public static void LabelRight(string s, float xRight, float y, float size, Color c) { Label(s, xRight - Measure(s, size), y, size, c); }

        public static void LabelCenter(string s, float xCenter, float y, float size, Color c) { Label(s, xCenter - Measure(s, size) * 0.5f, y, size, c); }

        // ───────────── Pelle dell'interfaccia (Assets/ui, resa in Blender da tools/icons/ui_skin.py) ─────────────

        static readonly Dictionary<string, Texture2D> _skin = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> _noSkin = new HashSet<string>();
        /// <summary>Bordo fisso in pixel di ogni immagine a 9 sezioni (come in ui_skin.py).</summary>
        static int SkinBorder(string name)
        {
            if (name.StartsWith("panel")) return 24;
            if (name.StartsWith("topbar")) return 16;
            if (name.StartsWith("button")) return 12;
            return 11;
        }

        static float SkinScale(string name) { return name.StartsWith("panel") ? 0.5f : name.StartsWith("topbar") ? 0.62f : name.StartsWith("button") ? 0.6f : 0.5f; }

        static bool Skin(string name, out Texture2D tex)
        {
            if (_skin.TryGetValue(name, out tex)) return true;
            tex = default;
            if (_noSkin.Contains(name) || Environment.GetEnvironmentVariable("VEXILLUM_FLAT_UI") == "1") return false;
            using (var st = typeof(Ui).Assembly.GetManifestResourceStream("ui/" + name + ".png"))
            {
                if (st == null) { _noSkin.Add(name); return false; }
                var ms = new MemoryStream(); st.CopyTo(ms);
                var img = Raylib.LoadImageFromMemory(".png", ms.ToArray());
                tex = Raylib.LoadTextureFromImage(img);
                Raylib.UnloadImage(img);
                Raylib.SetTextureFilter(tex, TextureFilter.Bilinear);
                _skin[name] = tex;
                return true;
            }
        }

        /// <summary>Disegna l'immagine a 9 sezioni <paramref name="name"/> su <paramref name="r"/>; il bordo si riduce se il riquadro è piccolo. Falso se manca.</summary>
        public static bool SkinRect(Rectangle r, string name, Color? tint = null)
        {
            if (!Skin(name, out var tex)) return false;
            int bd = SkinBorder(name);
            // le immagini sono rese al doppio della risoluzione: i bordi a schermo sono la metà (più nitidi)
            float k = Math.Min(SkinScale(name), Math.Min(r.Width, r.Height) / (bd * 2.6f));
            var dst = r;
            if (k < 1f)
            {
                // riquadro più piccolo dei bordi: si disegna in scala ridotta dentro una matrice
                Rlgl.PushMatrix();
                Rlgl.Translatef(r.X, r.Y, 0); Rlgl.Scalef(k, k, 1f);
                dst = new Rectangle(0, 0, r.Width / k, r.Height / k);
            }
            var info = new NPatchInfo { Source = new Rectangle(0, 0, tex.Width, tex.Height), Left = bd, Top = bd, Right = bd, Bottom = bd, Layout = NPatchLayout.NinePatch };
            Raylib.DrawTextureNPatch(tex, info, dst, Vector2.Zero, 0f, tint ?? Color.White);
            if (k < 1f) Rlgl.PopMatrix();
            return true;
        }

        /// <summary>Cornice di pannello (legno e ferro), senza registrarla come area d'interfaccia.</summary>
        public static void Frame(Rectangle r)
        {
            if (SkinRect(r, "panel")) return;
            Raylib.DrawRectangleRec(r, PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, PanelEdge);
        }

        /// <summary>Riquadro scuro con bordo, registrato come area d'interfaccia.</summary>
        public static Rectangle Panel(Rectangle r)
        {
            _cur.Add(r);
            Frame(r);
            return r;
        }

        /// <summary>Barra in alto: listello lungo di legno chiodato.</summary>
        public static Rectangle Bar(Rectangle r)
        {
            _cur.Add(r);
            if (!SkinRect(r, "topbar")) { Raylib.DrawRectangleRec(r, PanelBg); Raylib.DrawRectangleLinesEx(r, 1f, PanelEdge); }
            return r;
        }

        /// <summary>Fondo di un pulsante nello stato dato; una tinta facoltativa si stende sopra a velo.</summary>
        static void ButtonBg(Rectangle r, bool enabled, bool hover, Color? tint, bool slot, bool active = false)
        {
            string n = slot ? (active ? "slot_active" : hover && enabled ? "slot_hover" : "slot") : (!enabled ? "button_off" : hover ? "button_hover" : "button");
            if (SkinRect(r, n))
            {
                if (slot && !enabled) Raylib.DrawRectangleRec(r, new Color(0, 0, 0, 110));
                if (tint.HasValue && enabled) { var c = tint.Value; Raylib.DrawRectangleRec(new Rectangle(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), new Color(c.R, c.G, c.B, (byte)80)); }
                return;
            }
            Raylib.DrawRectangleRec(r, !enabled ? BtnOff : hover ? BtnHover : (tint ?? BtnBg));
            Raylib.DrawRectangleLinesEx(r, active ? 2f : 1f, active ? Accent : enabled ? PanelEdge : new Color(52, 54, 62, 255));
        }

        public static void Register(Rectangle r) { _cur.Add(r); }

        public static bool Button(Rectangle r, string label, bool enabled = true, string tip = null, float size = 15f, Color? tint = null)
        {
            bool hover = Contains(r, Mouse);
            ButtonBg(r, enabled, hover, tint, false);
            var col = enabled ? Text : new Color(110, 112, 122, 255);
            // Due righe: la seconda, dopo '\n', è più piccola e attenuata
            int nl = label.IndexOf('\n');
            // Il testo troppo largo per il pulsante si rimpicciolisce
            string first = nl < 0 ? label : label.Substring(0, nl);
            while (size > 10f && Measure(first, size) > r.Width - 8f) size -= 1f;
            if (nl < 0) LabelCenter(label, r.X + r.Width * 0.5f, r.Y + (r.Height - size) * 0.5f - 1f, size, col);
            else
            {
                float s2 = size - 3f;
                float total = size + s2 + 2f;
                float y0 = r.Y + (r.Height - total) * 0.5f - 1f;
                LabelCenter(label.Substring(0, nl), r.X + r.Width * 0.5f, y0, size, col);
                LabelCenter(label.Substring(nl + 1), r.X + r.Width * 0.5f, y0 + size + 2f, s2, enabled ? Dim : new Color(100, 102, 112, 255));
            }
            if (hover && tip != null) Tooltip = tip;
            if (hover && enabled && LeftPressed && !ClickUsed) { ClickUsed = true; Audio.Play(Sfx.Click); return true; }
            return false;
        }


        static readonly string[] SmallWords = { "di", "del", "della", "delle", "dei", "degli", "dello", "a", "e", "il", "la", "lo", "le", "i", "al", "con", "in", "da" };

        /// <summary>Sigla di una o due lettere per il quadratino: iniziali delle prime due parole significative, o le prime due lettere.</summary>
        public static string Glyph(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            var words = new List<string>();
            foreach (var w in name.Split(new[] { ' ', '-', '\'' }, StringSplitOptions.RemoveEmptyEntries))
                if (Array.IndexOf(SmallWords, w.ToLowerInvariant()) < 0 && char.IsLetter(w[0])) words.Add(w);
            if (words.Count == 0) return Cap(name.Substring(0, Math.Min(2, name.Length)));
            if (words.Count == 1) return Cap(words[0].Substring(0, Math.Min(2, words[0].Length)).ToLowerInvariant());
            return char.ToUpperInvariant(words[0][0]).ToString() + char.ToUpperInvariant(words[1][0]);
        }

        /// <summary>Quadratino di comando: solo una sigla (e un'etichetta piccola opzionale); nome, costo e descrizione compaiono nel riquadro grande al passaggio del mouse.</summary>
        public static bool Icon(Rectangle r, string glyph, bool enabled, string tip, Color? tint = null, bool active = false, string badge = null)
        {
            bool hover = Contains(r, Mouse);
            ButtonBg(r, enabled, hover, tint, true, active);
            var col = enabled ? Text : new Color(110, 112, 122, 255);
            bool skinned = Skin("slot", out _);
            float pad = glyph.StartsWith("@") && Icons.IsPortrait(glyph.Substring(1)) ? (skinned ? 4f : 1f) : (skinned ? 5f : 4f);
            if (glyph.StartsWith("@") && Icons.Draw(glyph.Substring(1), new Rectangle(r.X + pad, r.Y + pad, r.Width - 2 * pad, r.Height - 2 * pad), enabled))
            {
                if (pad < 2f) Raylib.DrawRectangleLinesEx(r, active ? 2f : 1f, active ? Accent : enabled ? PanelEdge : new Color(52, 54, 62, 255));
                else if (active && skinned) Raylib.DrawRectangleLinesEx(new Rectangle(r.X + pad - 1, r.Y + pad - 1, r.Width - 2 * pad + 2, r.Height - 2 * pad + 2), 2f, Accent);
            }
            else
            {
                float size = 17f;
                while (size > 10f && Measure(glyph, size) > r.Width - 6f) size -= 1f;
                LabelCenter(glyph, r.X + r.Width * 0.5f, r.Y + (r.Height - size) * 0.5f - (badge != null ? 3f : 1f), size, col);
            }
            if (badge != null)
            {
                // targhetta scura sotto il numero, leggibile anche sui ritratti chiari
                float bw = Measure(badge, 10f) + 5f;
                Raylib.DrawRectangleRec(new Rectangle(r.X + r.Width - bw - 1f, r.Y + r.Height - 14f, bw, 13f), new Color(16, 18, 24, 190));
                LabelRight(badge, r.X + r.Width - 3f, r.Y + r.Height - 13f, 10f, enabled ? Text : new Color(100, 102, 112, 255));
            }
            if (hover && tip != null) Tooltip = tip;
            if (hover && enabled && LeftPressed && !ClickUsed) { ClickUsed = true; Audio.Play(Sfx.Click); return true; }
            return false;
        }

        static int _sliderId = -1;

        /// <summary>Cursore orizzontale da <paramref name="min"/> a <paramref name="max"/>: si trascina col sinistro. <paramref name="id"/> distingue i cursori.</summary>
        public static int Slider(Rectangle r, int id, string label, int value, int min, int max, string suffix = "%")
        {
            Label(label, r.X, r.Y + (r.Height - 14f) * 0.5f, 14f, Text);
            float tx = r.X + r.Width * 0.45f, tw = r.Width * 0.55f - 60f;
            var track = new Rectangle(tx, r.Y + r.Height * 0.5f - 3f, tw, 6f);
            Raylib.DrawRectangleRec(track, BtnOff);
            float f = (value - min) / (float)Math.Max(1, max - min);
            Raylib.DrawRectangle((int)track.X, (int)track.Y, (int)(tw * f), 6, Accent);
            Raylib.DrawCircleV(new Vector2(tx + tw * f, r.Y + r.Height * 0.5f), 8f, Contains(new Rectangle(tx - 10, r.Y, tw + 20, r.Height), Mouse) || _sliderId == id ? Accent : Text);
            LabelRight(value + suffix, r.X + r.Width, r.Y + (r.Height - 14f) * 0.5f, 14f, Dim);
            var hit = new Rectangle(tx - 10, r.Y, tw + 20, r.Height);
            if (LeftPressed && !ClickUsed && Contains(hit, Mouse)) { _sliderId = id; ClickUsed = true; }
            if (!LeftDown) { if (_sliderId == id) _sliderId = -1; }
            if (_sliderId == id)
            {
                float nf = Math.Clamp((Mouse.X - tx) / tw, 0f, 1f);
                value = min + (int)MathF.Round(nf * (max - min));
            }
            return value;
        }

        public static bool Toggle(Rectangle r, string label, bool on)
        {
            var box = new Rectangle(r.X, r.Y + 2, 16, 16);
            Raylib.DrawRectangleRec(box, BtnBg);
            Raylib.DrawRectangleLinesEx(box, 1f, PanelEdge);
            if (on) Raylib.DrawRectangle((int)box.X + 4, (int)box.Y + 4, 8, 8, Accent);
            Label(label, r.X + 24, r.Y, 14f, Text);
            if (Contains(r, Mouse) && LeftPressed && !ClickUsed) { ClickUsed = true; Audio.Play(Sfx.Click); return !on; }
            return on;
        }

        /// <summary>Riga "Dimensione caratteri  &lt; 100% &gt;": cambia la scala e la salva subito.</summary>
        public static void TextScaleSelector(Rectangle r)
        {
            const float vw = 56f;
            float bw = r.Height;
            Label("Dimensione caratteri", r.X, r.Y + (r.Height - 14f) * 0.5f, 14f, Dim);
            float vx = r.X + r.Width - bw * 2 - vw;
            // Scala automatica: equivale alla voce più vicina sotto la scala attuale; "+" oltre il massimo dello schermo torna ad "auto"
            int i = Settings.TextScaleIndex;
            if (i < 0) { i = 0; for (int k = 0; k < Settings.TextScales.Length; k++) if (Settings.TextScales[k] <= Scale + 0.001f) i = k; }
            bool atMax = Settings.AutoTextScale || Settings.TextScales[i] >= Fit - 0.001f;
            if (Button(new Rectangle(vx, r.Y, bw, r.Height), "−", i > 0 || Settings.AutoTextScale, "Caratteri più piccoli", 16f))
            { Settings.TextScaleIndex = Settings.AutoTextScale && Settings.TextScales[i] < Scale - 0.001f ? i : Math.Max(0, i - 1); Settings.Save(); }
            string v = Settings.AutoTextScale ? "Auto" : (Settings.TextScale * 100f).ToString("0") + "%";
            LabelCenter(v, vx + bw + vw * 0.5f, r.Y + (r.Height - 16f) * 0.5f, 16f, ScaleLimited ? Accent : Text);
            if (Button(new Rectangle(vx + bw + vw, r.Y, bw, r.Height), "+", !Settings.AutoTextScale, atMax ? "Automatica: grande quanto lo schermo permette" : "Caratteri più grandi", 16f))
            { Settings.TextScaleIndex = atMax || i >= Settings.TextScales.Length - 1 ? -1 : i + 1; Settings.Save(); }
        }

        public static void Bar(Rectangle r, float fraction, Color fill, Color? back = null)
        {
            Raylib.DrawRectangleRec(r, back ?? new Color(20, 20, 24, 220));
            Raylib.DrawRectangle((int)r.X, (int)r.Y, (int)(r.Width * Math.Clamp(fraction, 0f, 1f)), (int)r.Height, fill);
            Raylib.DrawRectangleLinesEx(r, 1f, new Color(0, 0, 0, 160));
        }

        public static string Cost(float f, float w, float g)
        {
            var parts = new List<string>();
            if (f > 0.5f) parts.Add(f.ToString("0") + "C");
            if (w > 0.5f) parts.Add(w.ToString("0") + "L");
            if (g > 0.5f) parts.Add(g.ToString("0") + "O");
            return string.Join(" ", parts);
        }

        public static string Clock(float t)
        {
            int s = (int)t;
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
    }
}
