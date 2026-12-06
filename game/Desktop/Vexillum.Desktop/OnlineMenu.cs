using System;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;
using Vexillum.Desktop.Net;

namespace Vexillum.Desktop
{
    public enum OnlineResult { None, Back, Start }

    /// <summary>Schermata del multigiocatore: crea una partita (e ottieni il link Cloudflare) oppure entra con il link di un amico.</summary>
    public sealed class OnlineMenu
    {
        enum Mode { Choose, Host, Join }
        Mode _mode = Mode.Choose;
        HostLobby _host;
        GuestLobby _guest;
        string _link = "";
        string _message = "";
        int _map, _civ;
        bool _battle;
        int _seed = Environment.TickCount & 0x7FFFFFFF;
        readonly TerrainMap[] _maps = MapLibrary.All;
        readonly CivDefinition[] _civs = Civilizations.All;
        double _copiedAt;
        public NetSetup Result;

        public void Reset()
        {
            CloseLobbies();
            _mode = Mode.Choose;
            _message = "";
        }

        /// <summary>Avvio diretto (--host / --join): salta le scelte del menu.</summary>
        public void AutoHost(string mapId, string civ, bool battle, int seed, bool tunnel)
        {
            _host = new HostLobby(mapId, civ, battle, seed);
            _map = Math.Max(0, Array.FindIndex(_maps, m => m.Id == mapId)); _civ = Math.Max(0, Array.FindIndex(_civs, c => c.Id == civ)); _battle = battle;
            if (_host.Open(tunnel)) _mode = Mode.Host; else { _message = _host.Error; _host = null; }
        }

        public void AutoJoin(string link, string civ)
        {
            _civ = Math.Max(0, Array.FindIndex(_civs, c => c.Id == civ)); _link = link;
            _mode = Mode.Join;
            _guest = new GuestLobby(link, civ);
        }

        void CloseLobbies()
        {
            _host?.Dispose(); _host = null;
            _guest?.Dispose(); _guest = null;
        }

        public OnlineResult Draw()
        {
            int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
            Raylib.ClearBackground(new Color(14, 16, 22, 255));
            for (int i = 0; i < 8; i++) Raylib.DrawRectangle((int)(w * (0.08f + i * 0.12f)) - 2, 0, 4, h, new Color(24, 28, 38, 255));
            Ui.LabelCenter("MULTIGIOCATORE", w * 0.5f, 40, 40, Ui.Accent);
            Ui.LabelCenter("Due giocatori, un link Cloudflare", w * 0.5f, 92, 16, Ui.Dim);
            var r = new Rectangle(w * 0.5f - 330, 140, 660, 500);
            Raylib.DrawRectangleRec(r, Ui.PanelBg); Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            var res = OnlineResult.None;
            switch (_mode)
            {
                case Mode.Choose: res = DrawChoose(r); break;
                case Mode.Host: res = DrawHost(r); break;
                case Mode.Join: res = DrawJoin(r); break;
            }
            if (res == OnlineResult.Back) CloseLobbies();
            return res;
        }

        OnlineResult DrawChoose(Rectangle r)
        {
            float cx = r.X + 30, cw = r.Width - 60, y = r.Y + 24;
            Menu.Selector(new Rectangle(cx, y, cw, 50), "Mappa", _maps[_map].Name, ref _map, _maps.Length); y += 62;
            Menu.Selector(new Rectangle(cx, y, cw, 50), "La tua civiltà", _civs[_civ].Name, ref _civ, _civs.Length); y += 62;
            int mode = _battle ? 1 : 0;
            if (Menu.Selector(new Rectangle(cx, y, cw, 50), "Modalità (la sceglie chi crea la partita)", _battle ? "Battaglia campale" : "Partita completa", ref mode, 2)) _battle = mode == 1; y += 76;
            Ui.Label("Chi crea la partita gioca con i blu; chi entra gioca con i rossi.", cx, y - 14, 13, Ui.Dim);
            y += 14;
            if (Ui.Button(new Rectangle(cx, y, cw, 50), "Crea una partita e ottieni il link", true, null, 18, new Color(70, 110, 70, 255)))
            {
                _host = new HostLobby(_maps[_map].Id, _civs[_civ].Id, _battle, _seed);
                if (_host.Open()) { _mode = Mode.Host; _message = ""; }
                else { _message = _host.Error; _host.Dispose(); _host = null; }
            }
            y += 62;
            if (Ui.Button(new Rectangle(cx, y, cw, 50), "Entra con il link di un amico", true, null, 18, new Color(70, 90, 130, 255))) { _mode = Mode.Join; _message = ""; if (_link == "") _link = ClipLink(); }
            y += 62;
            if (!string.IsNullOrEmpty(_message)) Ui.LabelCenter(_message, r.X + r.Width * 0.5f, y, 14, Ui.Bad);
            if (Ui.Button(new Rectangle(cx, r.Y + r.Height - 58, 160, 38), "Indietro", true, null, 16)) return OnlineResult.Back;
            return OnlineResult.None;
        }

        static string ClipLink()
        {
            try { string c = Raylib.GetClipboardText_() ?? ""; c = c.Trim(); return c.Length < 200 && (c.Contains("trycloudflare") || c.StartsWith("http") || c.StartsWith("ws")) ? c : ""; }
            catch (Exception) { return ""; }
        }

        OnlineResult DrawHost(Rectangle r)
        {
            float cx = r.X + 30, cw = r.Width - 60, y = r.Y + 24;
            var setup = _host.Poll();
            if (setup != null) { Result = setup; _host = null; return OnlineResult.Start; }
            Ui.Label("Dai questo link al tuo amico:", cx, y, 16, Ui.Text); y += 30;
            string url = _host.Tunnel.Url;
            var box = new Rectangle(cx, y, cw, 46);
            Raylib.DrawRectangleRec(box, new Color(34, 38, 48, 255)); Raylib.DrawRectangleLinesEx(box, 1f, url != null ? Ui.Accent : Ui.PanelEdge);
            if (url != null) Ui.LabelCenter(url, box.X + box.Width * 0.5f - 40, box.Y + 12, 18, Ui.Accent);
            else Ui.LabelCenter(_host.Tunnel.Found ? _host.Tunnel.Status : "Nessun tunnel attivo", box.X + box.Width * 0.5f, box.Y + 13, 16, Ui.Dim);
            if (url != null && Ui.Button(new Rectangle(box.X + box.Width - 90, box.Y + 6, 84, 34), Raylib.GetTime() - _copiedAt < 1.5 ? "Copiato" : "Copia", true, null, 14))
            { Raylib.SetClipboardText(url); _copiedAt = Raylib.GetTime(); }
            y += 62;
            if (!_host.Tunnel.Found)
            {
                Ui.Label("cloudflared non è stato trovato. Per avere un link pubblico:", cx, y, 14, Ui.Bad); y += 22;
                Ui.Label("1) metti cloudflared.exe nella stessa cartella di Vexillum.exe", cx, y, 14, Ui.Text); y += 20;
                Ui.Label("   (si scarica da github.com/cloudflare/cloudflared/releases)", cx, y, 13, Ui.Dim); y += 20;
                Ui.Label("2) riapri la partita; oppure avvia a mano e dai il link che stampa:", cx, y, 14, Ui.Text); y += 20;
                Ui.Label("   cloudflared tunnel --url http://localhost:" + _host.Listener.Port, cx, y, 14, Ui.Accent); y += 30;
            }
            else
            {
                y += 6;
                Ui.Label("Il tunnel è gratuito e temporaneo: il link vale solo per questa partita.", cx, y, 13, Ui.Dim); y += 30;
            }
            Ui.Label("Stessa rete locale (senza Cloudflare): " + HostLobby.LanAddress(_host.Listener.Port), cx, y, 14, Ui.Dim); y += 34;
            Ui.Label(_maps[_map].Name + " · " + _civs[_civ].Name + " · " + (_battle ? "battaglia campale" : "partita completa"), cx, y, 14, Ui.Text); y += 30;
            string status = string.IsNullOrEmpty(_host.GuestInfo) ? "In attesa dell'altro giocatore…" : _host.GuestInfo;
            Ui.LabelCenter(status, r.X + r.Width * 0.5f, y + 4, 18, Ui.Good);
            if (Ui.Button(new Rectangle(cx, r.Y + r.Height - 58, 160, 38), "Annulla", true, null, 16)) { _host.Dispose(); _host = null; _mode = Mode.Choose; }
            return OnlineResult.None;
        }

        OnlineResult DrawJoin(Rectangle r)
        {
            float cx = r.X + 30, cw = r.Width - 60, y = r.Y + 24;
            if (_guest != null)
            {
                var setup = _guest.Poll();
                if (setup != null) { Result = setup; _guest = null; return OnlineResult.Start; }
                Ui.LabelCenter(_guest.Status, r.X + r.Width * 0.5f, r.Y + 200, 18, _guest.Failed ? Ui.Bad : Ui.Good);
                if (Ui.Button(new Rectangle(cx, r.Y + r.Height - 58, 160, 38), _guest.Failed ? "Indietro" : "Annulla", true, null, 16)) { _guest.Dispose(); _guest = null; }
                return OnlineResult.None;
            }
            Menu.Selector(new Rectangle(cx, y, cw, 50), "La tua civiltà", _civs[_civ].Name, ref _civ, _civs.Length); y += 70;
            Ui.Label("Link dell'amico (https://….trycloudflare.com oppure indirizzo:porta)", cx, y, 14, Ui.Text); y += 24;
            var box = new Rectangle(cx, y, cw - 100, 40);
            TextInput(box, ref _link);
            if (Ui.Button(new Rectangle(box.X + box.Width + 8, y, 92, 40), "Incolla", true, null, 14)) _link = ClipLink() != "" ? ClipLink() : _link;
            y += 60;
            if (Ui.Button(new Rectangle(cx, y, cw, 50), "Entra nella partita", _link.Trim().Length > 3, null, 18, new Color(70, 110, 70, 255)))
            {
                _guest = new GuestLobby(_link, _civs[_civ].Id);
            }
            y += 70;
            Ui.Label("Quando ti colleghi, la mappa e la modalità sono quelle scelte da chi ha creato la partita.", cx, y, 13, Ui.Dim);
            if (Ui.Button(new Rectangle(cx, r.Y + r.Height - 58, 160, 38), "Indietro", true, null, 16)) _mode = Mode.Choose;
            return OnlineResult.None;
        }

        static void TextInput(Rectangle box, ref string text)
        {
            Raylib.DrawRectangleRec(box, new Color(34, 38, 48, 255));
            Raylib.DrawRectangleLinesEx(box, 1f, Ui.Accent);
            bool ctrl = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl) || Raylib.IsKeyDown(KeyboardKey.LeftSuper) || Raylib.IsKeyDown(KeyboardKey.RightSuper);
            if (ctrl && Raylib.IsKeyPressed(KeyboardKey.V))
            {
                try { string c = (Raylib.GetClipboardText_() ?? "").Trim(); if (c.Length > 0 && c.Length < 300) text = c; } catch (Exception) { }
            }
            int ch;
            while ((ch = Raylib.GetCharPressed()) > 0)
                if (ch >= 32 && ch < 127 && text.Length < 200 && !ctrl) text += (char)ch;
            if ((Raylib.IsKeyPressed(KeyboardKey.Backspace) || Raylib.IsKeyPressedRepeat(KeyboardKey.Backspace)) && text.Length > 0) text = text.Substring(0, text.Length - 1);
            string shown = text;
            while (shown.Length > 1 && Ui.Measure(shown, 16) > box.Width - 20) shown = shown.Substring(1);
            Ui.Label(shown + (((int)(Raylib.GetTime() * 2)) % 2 == 0 ? "|" : ""), box.X + 10, box.Y + 10, 16, Ui.Text);
        }
    }
}
