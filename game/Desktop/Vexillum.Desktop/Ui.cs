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
        public static Vector2 Mouse;
        public static bool LeftPressed, LeftReleased, LeftDown;
        /// <summary>Un pulsante ha già consumato il clic di questo fotogramma.</summary>
        public static bool ClickUsed;

        public static void LoadFont()
        {
            if (_fontLoaded) return;
            _fontLoaded = true;
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "font.ttf"),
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
                Font = Raylib.LoadFontEx(path, 32, cps, cps.Length);
                Raylib.SetTextureFilter(Font.Texture, TextureFilter.Bilinear);
                return;
            }
            Font = Raylib.GetFontDefault();
        }

        public static void BeginFrame()
        {
            var t = _prev; _prev = _cur; _cur = t; _cur.Clear();
            Mouse = Raylib.GetMousePosition();
            LeftPressed = Raylib.IsMouseButtonPressed(MouseButton.Left);
            LeftReleased = Raylib.IsMouseButtonReleased(MouseButton.Left);
            LeftDown = Raylib.IsMouseButtonDown(MouseButton.Left);
            ClickUsed = false;
            Tooltip = null;
        }

        /// <summary>Il mouse è sopra un pannello (dell'ultimo fotogramma completo).</summary>
        public static bool OverUi(Vector2 p)
        {
            foreach (var r in _prev) if (Contains(r, p)) return true;
            foreach (var r in _cur) if (Contains(r, p)) return true;
            return false;
        }

        public static bool Contains(Rectangle r, Vector2 p) { return p.X >= r.X && p.X < r.X + r.Width && p.Y >= r.Y && p.Y < r.Y + r.Height; }

        /// <summary>Prima lettera maiuscola (i nomi delle regole sono in minuscolo).</summary>
        public static string Cap(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        public static void Label(string s, float x, float y, float size, Color c)
        {
            Raylib.DrawTextEx(Font, s, new Vector2(MathF.Round(x), MathF.Round(y)), size, 0f, c);
        }

        public static float Measure(string s, float size) { return Raylib.MeasureTextEx(Font, s, size, 0f).X; }

        public static void LabelRight(string s, float xRight, float y, float size, Color c) { Label(s, xRight - Measure(s, size), y, size, c); }

        public static void LabelCenter(string s, float xCenter, float y, float size, Color c) { Label(s, xCenter - Measure(s, size) * 0.5f, y, size, c); }

        /// <summary>Riquadro scuro con bordo, registrato come area d'interfaccia.</summary>
        public static Rectangle Panel(Rectangle r)
        {
            _cur.Add(r);
            Raylib.DrawRectangleRec(r, PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, PanelEdge);
            return r;
        }

        public static void Register(Rectangle r) { _cur.Add(r); }

        public static bool Button(Rectangle r, string label, bool enabled = true, string tip = null, float size = 15f, Color? tint = null)
        {
            bool hover = Contains(r, Mouse);
            var bg = !enabled ? BtnOff : hover ? BtnHover : (tint ?? BtnBg);
            Raylib.DrawRectangleRec(r, bg);
            Raylib.DrawRectangleLinesEx(r, 1f, enabled ? PanelEdge : new Color(52, 54, 62, 255));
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
            if (hover && enabled && LeftPressed && !ClickUsed) { ClickUsed = true; return true; }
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
            var bg = !enabled ? BtnOff : hover ? BtnHover : (tint ?? BtnBg);
            Raylib.DrawRectangleRec(r, bg);
            Raylib.DrawRectangleLinesEx(r, active ? 2f : 1f, active ? Accent : enabled ? PanelEdge : new Color(52, 54, 62, 255));
            var col = enabled ? Text : new Color(110, 112, 122, 255);
            if (glyph.StartsWith("@") && Icons.Draw(glyph.Substring(1), new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), enabled)) { }
            else
            {
                float size = 17f;
                while (size > 10f && Measure(glyph, size) > r.Width - 6f) size -= 1f;
                LabelCenter(glyph, r.X + r.Width * 0.5f, r.Y + (r.Height - size) * 0.5f - (badge != null ? 3f : 1f), size, col);
            }
            if (badge != null) LabelRight(badge, r.X + r.Width - 3f, r.Y + r.Height - 13f, 10f, enabled ? Dim : new Color(100, 102, 112, 255));
            if (hover && tip != null) Tooltip = tip;
            if (hover && enabled && LeftPressed && !ClickUsed) { ClickUsed = true; return true; }
            return false;
        }

        public static bool Toggle(Rectangle r, string label, bool on)
        {
            var box = new Rectangle(r.X, r.Y + 2, 16, 16);
            Raylib.DrawRectangleRec(box, BtnBg);
            Raylib.DrawRectangleLinesEx(box, 1f, PanelEdge);
            if (on) Raylib.DrawRectangle((int)box.X + 4, (int)box.Y + 4, 8, 8, Accent);
            Label(label, r.X + 24, r.Y, 14f, Text);
            if (Contains(r, Mouse) && LeftPressed && !ClickUsed) { ClickUsed = true; return !on; }
            return on;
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
