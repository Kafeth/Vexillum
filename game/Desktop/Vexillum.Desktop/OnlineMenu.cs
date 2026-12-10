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
        /// <summary>Partita a squadre: giocatori per lato (1–4), l'amico nel tuo lato, livello dell'IA che riempie gli altri posti.</summary>
        int _perSide = 1, _level = 1;
        bool _ally = true;
        static readonly string[] Formats = { "1 contro 1", "2 contro 2", "3 contro 3", "4 contro 4" };
        static readonly AiLevel[] Levels = { AiLevel.Facile, AiLevel.Media, AiLevel.Difficile };
        int _seed = Environment.TickCount & 0x7FFFFFFF;
        readonly TerrainMap[] _maps = MapLibrary.All;
        readonly CivDefinition[] _civs = Civilizations.All;
        double _copiedAt;
        int _copied;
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
            int w = Ui.W, h = Ui.H;
            Raylib.ClearBackground(new Color(14, 16, 22, 255));
            for (int i = 0; i < 8; i++) Raylib.DrawRectangle((int)(w * (0.08f + i * 0.12f)) - 2, 0, 4, h, new Color(24, 28, 38, 255));
            Ui.LabelCenter("MULTIGIOCATORE", w * 0.5f, 40, 40, Ui.Accent);
            Ui.LabelCenter("Due giocatori: connessione diretta (uno fa da host) o link Cloudflare", w * 0.5f, 92, 16, Ui.Dim);
            var r = new Rectangle(w * 0.5f - 350, 124, 700, Math.Min(560, h - 140));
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
            float half = (cw - 20) * 0.5f;
            if (Menu.Selector(new Rectangle(cx, y, half, 50), "Modalità (la sceglie l'host)", _battle ? "Battaglia campale" : "Partita completa", ref mode, 2)) _battle = mode == 1;
            int fmt = _perSide - 1;
            if (Menu.Selector(new Rectangle(cx + half + 20, y, half, 50), "Formato (lo sceglie l'host)", Formats[fmt], ref fmt, Formats.Length)) _perSide = fmt + 1;
            y += 62;
            if (_perSide > 1)
            {
                int al = _ally ? 0 : 1;
                if (Menu.Selector(new Rectangle(cx, y, half, 50), "Il tuo amico gioca", _ally ? "con te (alleato)" : "contro di te", ref al, 2)) _ally = al == 0;
                Menu.Selector(new Rectangle(cx + half + 20, y, half, 50), "IA negli altri posti", Levels[_level].ToString(), ref _level, Levels.Length);
                y += 62;
            }
            y += 14;
            Ui.Label(_perSide == 1 ? "Chi crea la partita gioca con i blu; chi entra gioca con i rossi."
                : "Host: blu, lato ovest. L'amico: " + (_ally ? "verde acqua, nel tuo lato." : "rosso, lato est.") + " Gli altri posti sono dell'IA.", cx, y - 14, 13, Ui.Dim);
            y += 14;
            if (Ui.Button(new Rectangle(cx, y, cw, 50), "Crea una partita (fai da host)", true, null, 18, new Color(70, 110, 70, 255)))
            {
                _host = new HostLobby(_maps[_map].Id, _civs[_civ].Id, _battle, _seed, _perSide, _ally, Levels[_level]);
                if (_host.Open()) { _mode = Mode.Host; _message = ""; }
                else { _message = _host.Error; _host.Dispose(); _host = null; }
            }
            y += 62;
            if (Ui.Button(new Rectangle(cx, y, cw, 50), "Entra nella partita di un amico", true, null, 18, new Color(70, 90, 130, 255))) { _mode = Mode.Join; _message = ""; if (_link == "") _link = ClipLink(); }
            y += 62;
            if (!string.IsNullOrEmpty(_message)) Ui.LabelCenter(_message, r.X + r.Width * 0.5f, y, 14, Ui.Bad);
            if (Ui.Button(new Rectangle(cx, r.Y + r.Height - 58, 160, 38), "Indietro", true, null, 16)) return OnlineResult.Back;
            return OnlineResult.None;
        }

        static string ClipLink()
        {
            try { string c = Raylib.GetClipboardText_() ?? ""; c = c.Trim(); return c.Length < 200 && (c.Contains("trycloudflare") || c.StartsWith("http") || c.StartsWith("ws") || System.Text.RegularExpressions.Regex.IsMatch(c, @"^[0-9a-zA-Z.\-]+:[0-9]{2,5}$")) ? c : ""; }
            catch (Exception) { return ""; }
        }

        OnlineResult DrawHost(Rectangle r)
        {
            float cx = r.X + 24, cw = r.Width - 48, y = r.Y + 16;
            var setup = _host.Poll();
            if (setup != null) { Result = setup; _host = null; return OnlineResult.Start; }
            int port = _host.Listener.Port;
            var direct = _host.Direct;

            // 1) Connessione diretta: indirizzo pubblico e porta
            Ui.Label("Connessione diretta (senza Cloudflare): dai al tuo amico questo indirizzo", cx, y, 15, Ui.Accent); y += 24;
            string ip = direct?.PublicIp;
            string addr = ip != null ? ip + ":" + port : null;
            var box = new Rectangle(cx, y, cw, 40);
            Raylib.DrawRectangleRec(box, new Color(34, 38, 48, 255)); Raylib.DrawRectangleLinesEx(box, 1f, addr != null ? Ui.Accent : Ui.PanelEdge);
            Ui.LabelCenter(addr ?? (direct != null && direct.LookupDone ? "Indirizzo pubblico non trovato: cercalo con «qual è il mio IP» e aggiungi :" + port : "Cerco il tuo indirizzo pubblico…"), box.X + box.Width * 0.5f - 40, box.Y + (addr != null ? 10 : 12), addr != null ? 18 : 14, addr != null ? Ui.Accent : Ui.Dim);
            if (addr != null && Ui.Button(new Rectangle(box.X + box.Width - 90, box.Y + 4, 84, 32), Raylib.GetTime() - _copiedAt < 1.5 && _copied == 1 ? "Copiato" : "Copia", true, null, 14))
            { Raylib.SetClipboardText(addr); _copiedAt = Raylib.GetTime(); _copied = 1; }
            y += 48;
            if (direct != null)
            {
                var col = direct.UpnpState == 1 ? Ui.Good : direct.UpnpState == 2 ? Ui.Bad : Ui.Dim;
                Ui.Label(direct.Status, cx, y, 13, col); y += 19;
                if (direct.UpnpState == 2)
                {
                    var lan = HostLobby.LocalAddresses();
                    string me = lan.Count > 0 ? lan[0].Split(' ')[0] : "questo computer";
                    Ui.Label("Apri a mano sul router la porta TCP " + port + " verso " + me + " (\"port forwarding\" o \"virtual server\").", cx, y, 13, Ui.Text); y += 18;
                }
                Ui.Label("Se Windows chiede il permesso del firewall, consenti Vexillum sulle reti private e pubbliche.", cx, y, 12, Ui.Dim); y += 17;
                if (ip != null && direct.UpnpState == 2)
                {
                    Ui.Label("Se non funziona (alcuni operatori non danno un IP pubblico), usate una VPN qui sotto o il link Cloudflare.", cx, y, 12, Ui.Dim); y += 17;
                }
            }
            y += 8;

            // 2) Stessa rete o VPN
            var addrs = HostLobby.LocalAddresses();
            Ui.Label("Stessa rete di casa, oppure VPN (Radmin VPN, ZeroTier, Tailscale): l'amico usa uno di questi", cx, y, 14, Ui.Accent); y += 22;
            string lanText = addrs.Count == 0 ? "localhost:" + port : string.Join("   ", addrs.ConvertAll(a => a.Contains(" ") ? a.Insert(a.IndexOf(' '), ":" + port) : a + ":" + port));
            Ui.Label(lanText.Length > 110 ? lanText.Substring(0, 110) + "…" : lanText, cx, y, 14, Ui.Text); y += 28;

            // 3) Cloudflare (facoltativo)
            string url = _host.Tunnel.Url;
            Ui.Label("Alternativa: link Cloudflare (non serve aprire porte)", cx, y, 14, Ui.Accent); y += 22;
            var cbox = new Rectangle(cx, y, cw, 34);
            Raylib.DrawRectangleRec(cbox, new Color(34, 38, 48, 255)); Raylib.DrawRectangleLinesEx(cbox, 1f, url != null ? Ui.Accent : Ui.PanelEdge);
            if (url != null)
            {
                Ui.LabelCenter(url, cbox.X + cbox.Width * 0.5f - 40, cbox.Y + 8, 15, Ui.Accent);
                if (Ui.Button(new Rectangle(cbox.X + cbox.Width - 90, cbox.Y + 3, 84, 28), Raylib.GetTime() - _copiedAt < 1.5 && _copied == 2 ? "Copiato" : "Copia", true, null, 13))
                { Raylib.SetClipboardText(url); _copiedAt = Raylib.GetTime(); _copied = 2; }
            }
            else Ui.LabelCenter(_host.Tunnel.Found ? _host.Tunnel.Status : "cloudflared non trovato accanto a Vexillum.exe: si gioca con la connessione diretta", cbox.X + cbox.Width * 0.5f, cbox.Y + 9, 13, Ui.Dim);
            y += 46;

            Ui.Label(_maps[_map].Name + " · " + _civs[_civ].Name + " · " + (_battle ? "battaglia campale" : "partita completa"), cx, y, 14, Ui.Text); y += 26;
            string status = string.IsNullOrEmpty(_host.GuestInfo) ? "In attesa dell'altro giocatore…" : _host.GuestInfo;
            Ui.LabelCenter(status, r.X + r.Width * 0.5f, y, 18, Ui.Good);
            if (Ui.Button(new Rectangle(cx, r.Y + r.Height - 50, 160, 36), "Annulla", true, null, 16)) { _host.Dispose(); _host = null; _mode = Mode.Choose; }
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
            Ui.Label("Indirizzo dell'host (es. 93.45.12.7:7777) oppure link Cloudflare (https://….trycloudflare.com)", cx, y, 14, Ui.Text); y += 24;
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
