using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    public enum MenuResult { None, Play, Spectate, Online, Options, Quit }

    /// <summary>Menu iniziale: mappa, civiltà, livello dell'IA, modalità.</summary>
    public sealed class Menu
    {
        public readonly MatchConfig Config = new MatchConfig();
        readonly string[] _maps;
        readonly string[] _civs;
        int _mapIndex, _civIndex = 0, _enemyIndex = 1;
        readonly TerrainMap[] _mapInfo;
        readonly AiLevel[] _levels = { AiLevel.Facile, AiLevel.Media, AiLevel.Difficile };

        public Menu()
        {
            _mapInfo = MapLibrary.All;
            _maps = new string[_mapInfo.Length];
            for (int i = 0; i < _maps.Length; i++) _maps[i] = _mapInfo[i].Id;
            var all = Civilizations.All;
            _civs = new string[all.Length];
            for (int i = 0; i < all.Length; i++) _civs[i] = all[i].Id;
            // Ultime scelte salvate
            if (Settings.LastMap != null && Array.IndexOf(_maps, Settings.LastMap) >= 0) _mapIndex = Array.IndexOf(_maps, Settings.LastMap);
            if (Settings.LastCiv != null && Array.IndexOf(_civs, Settings.LastCiv) >= 0) _civIndex = Array.IndexOf(_civs, Settings.LastCiv);
            if (Settings.LastEnemy != null && Array.IndexOf(_civs, Settings.LastEnemy) >= 0) _enemyIndex = Array.IndexOf(_civs, Settings.LastEnemy);
            Config.EnemyLevel = _levels[Math.Clamp(Settings.LastAi, 0, 2)];
            Config.BattleMode = Settings.LastBattle;
            Config.Seed = Math.Max(1, Settings.LastSeed);
            Sync();
        }

        void Remember()
        {
            Settings.LastMap = Config.MapId; Settings.LastCiv = Config.PlayerCiv; Settings.LastEnemy = Config.EnemyCiv;
            Settings.LastAi = Array.IndexOf(_levels, Config.EnemyLevel); Settings.LastBattle = Config.BattleMode; Settings.LastSeed = Config.Seed;
            Settings.Save();
        }

        public void SetFrom(MatchConfig c)
        {
            _mapIndex = Math.Max(0, Array.IndexOf(_maps, c.MapId));
            _civIndex = Math.Max(0, Array.IndexOf(_civs, c.PlayerCiv));
            _enemyIndex = Math.Max(0, Array.IndexOf(_civs, c.EnemyCiv));
            Config.Seed = c.Seed;
            Config.EnemyLevel = c.EnemyLevel;
            Config.BattleMode = c.BattleMode;
            Config.RecordReplay = c.RecordReplay;
            Sync();
        }

        void Sync()
        {
            Config.MapId = _maps[_mapIndex];
            Config.PlayerCiv = _civs[_civIndex];
            Config.EnemyCiv = _civs[_enemyIndex];
        }

        static int Wrap(int v, int n) { return ((v % n) + n) % n; }

        public static bool Selector(Rectangle r, string title, string value, ref int index, int count)
        {
            Ui.Label(title, r.X, r.Y, 13, Ui.Dim);
            var row = new Rectangle(r.X, r.Y + 18, r.Width, 32);
            Raylib.DrawRectangleRec(row, new Color(34, 38, 48, 255));
            Raylib.DrawRectangleLinesEx(row, 1f, Ui.PanelEdge);
            Ui.LabelCenter(value, row.X + row.Width * 0.5f, row.Y + 6, 17, Ui.Text);
            bool changed = false;
            if (Ui.Button(new Rectangle(row.X, row.Y, 32, 32), "<", true, null, 17)) { index = Wrap(index - 1, count); changed = true; }
            if (Ui.Button(new Rectangle(row.X + row.Width - 32, row.Y, 32, 32), ">", true, null, 17)) { index = Wrap(index + 1, count); changed = true; }
            return changed;
        }

        public MenuResult Draw()
        {
            int w = Ui.W, h = Ui.H;
            Raylib.ClearBackground(new Color(14, 16, 22, 255));
            // Fondo: stendardi
            for (int i = 0; i < 8; i++)
            {
                float x = w * (0.08f + i * 0.12f);
                Raylib.DrawRectangle((int)x - 2, 0, 4, h, new Color(24, 28, 38, 255));
            }
            var result = MenuResult.None;
            Ui.LabelCenter("VEXILLUM", w * 0.5f, 28, 54, Ui.Accent);
            Ui.LabelCenter("Strategia in tempo reale nel Medioevo", w * 0.5f, 92, 17, Ui.Dim);

            float pw = 440, x0 = w * 0.5f - pw - 20, y0 = 150;
            var left = new Rectangle(x0, y0, pw, 410);
            Raylib.DrawRectangleRec(left, Ui.PanelBg); Raylib.DrawRectangleLinesEx(left, 1f, Ui.PanelEdge);
            float cx = left.X + 24, cw = left.Width - 48;
            float y = left.Y + 18;
            if (Selector(new Rectangle(cx, y, cw, 50), "Mappa", _mapInfo[_mapIndex].Name, ref _mapIndex, _maps.Length)) Sync(); y += 62;
            if (Selector(new Rectangle(cx, y, cw, 50), "La tua civiltà", Civilizations.Get(_civs[_civIndex]).Name, ref _civIndex, _civs.Length)) Sync(); y += 62;
            if (Selector(new Rectangle(cx, y, cw, 50), "Civiltà avversaria", Civilizations.Get(_civs[_enemyIndex]).Name, ref _enemyIndex, _civs.Length)) Sync(); y += 62;
            int lvl = (int)Config.EnemyLevel;
            if (Selector(new Rectangle(cx, y, cw, 50), "Livello dell'IA", Config.EnemyLevel.ToString(), ref lvl, _levels.Length)) Config.EnemyLevel = _levels[lvl]; y += 62;
            int mode = Config.BattleMode ? 1 : 0;
            if (Selector(new Rectangle(cx, y, cw, 50), "Modalità", Config.BattleMode ? "Battaglia campale" : "Partita completa", ref mode, 2)) Config.BattleMode = mode == 1; y += 62;
            int seed = Config.Seed;
            Ui.Label("Seme", cx, y + 6, 14, Ui.Dim);
            if (Ui.Button(new Rectangle(cx + 80, y, 32, 28), "−", true, null, 16)) Config.Seed = Math.Max(1, seed - 1);
            Ui.LabelCenter(Config.Seed.ToString(), cx + 142, y + 5, 16, Ui.Text);
            if (Ui.Button(new Rectangle(cx + 172, y, 32, 28), "+", true, null, 16)) Config.Seed = seed + 1;
            Config.RecordReplay = Ui.Toggle(new Rectangle(cx + 230, y + 4, 200, 22), "Registra il replay", Config.RecordReplay);

            // Descrizioni
            var right = new Rectangle(w * 0.5f + 20, y0, pw, 410);
            Raylib.DrawRectangleRec(right, Ui.PanelBg); Raylib.DrawRectangleLinesEx(right, 1f, Ui.PanelEdge);
            var civ = Civilizations.Get(_civs[_civIndex]);
            var map = _mapInfo[_mapIndex];
            float ry = right.Y + 16;
            Ui.Label(civ.Name, right.X + 20, ry, 20, Ui.Accent); ry += 28;
            Ui.Label(civ.Specialty, right.X + 20, ry, 14, Ui.Good); ry += 22;
            ry = Wrapped(civ.Description, right.X + 20, ry, right.Width - 40, 14, Ui.Text) + 8;
            Ui.Label("Unità speciale: " + civ.UnitName(UnitClass.Speciale), right.X + 20, ry, 14, Ui.Dim); ry += 20;
            ry = Wrapped(civ.SpecialDescription, right.X + 20, ry, right.Width - 40, 13, Ui.Dim) + 18;
            Ui.Label(map.Name + " · " + map.Size.ToString("0") + " m", right.X + 20, ry, 20, Ui.Accent); ry += 28;
            Wrapped(map.Description, right.X + 20, ry, right.Width - 40, 14, Ui.Text);

            float by = left.Y + left.Height + 20;
            float bx = w * 0.5f - 300;
            bx = w * 0.5f - 400;
            if (OptionsMenu.MenuDefaultsChanged) { Config.EnemyLevel = _levels[Math.Clamp(Settings.LastAi, 0, 2)]; OptionsMenu.MenuDefaultsChanged = false; }
            if (Ui.Button(new Rectangle(bx, by, 160, 46), "Gioca", true, null, 20, new Color(70, 110, 70, 255))) { Config.HumanPlays = true; Remember(); result = MenuResult.Play; }
            if (Ui.Button(new Rectangle(bx + 170, by, 190, 46), "Multigiocatore", true, null, 18, new Color(70, 90, 130, 255))) result = MenuResult.Online;
            if (Ui.Button(new Rectangle(bx + 370, by, 190, 46), "Guarda IA contro IA", true, null, 15)) { Config.HumanPlays = false; Remember(); result = MenuResult.Spectate; }
            if (Ui.Button(new Rectangle(bx + 570, by, 120, 46), "Opzioni", true, null, 17)) result = MenuResult.Options;
            if (Ui.Button(new Rectangle(bx + 700, by, 100, 46), "Esci", true, null, 17)) result = MenuResult.Quit;
            string hint = Ui.ScaleLimited ? "Finestra piccola: caratteri al " + (Ui.Scale * 100f).ToString("0") + "%" : "Nel gioco: F1 mostra tutti i comandi";
            Ui.Label(hint, bx, by + 63, 13, Ui.ScaleLimited ? Ui.Accent : Ui.Dim);
            Ui.TextScaleSelector(new Rectangle(bx + 800 - 270, by + 56, 270, 30));
            if (Ui.Tooltip != null) { }
            return result;
        }

        static float Wrapped(string text, float x, float y, float width, float size, Color c)
        {
            if (string.IsNullOrEmpty(text)) return y;
            var words = text.Split(' ');
            string cur = "";
            foreach (var word in words)
            {
                string t = cur == "" ? word : cur + " " + word;
                if (Ui.Measure(t, size) > width && cur != "") { Ui.Label(cur, x, y, size, c); y += size + 5; cur = word; } else cur = t;
            }
            if (cur != "") { Ui.Label(cur, x, y, size, c); y += size + 5; }
            return y;
        }
    }
}
