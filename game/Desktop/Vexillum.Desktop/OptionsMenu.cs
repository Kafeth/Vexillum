using System;
using System.Numerics;
using Raylib_cs;

namespace Vexillum.Desktop
{
    /// <summary>
    /// Schermata delle opzioni, come negli RTS classici: Grafica, Audio, Controlli (con rimappatura dei tasti), Gioco, Interfaccia.
    /// Ogni modifica si applica subito e si salva in impostazioni.txt.
    /// </summary>
    public sealed class OptionsMenu
    {
        enum Tab { Grafica, Audio, Controlli, Gioco, Interfaccia }
        static readonly string[] TabNames = { "Grafica", "Audio", "Controlli", "Gioco", "Interfaccia" };
        /// <summary>Vero mentre la schermata delle opzioni è aperta (dal menu iniziale o da quello di pausa).</summary>
        public static bool Open;
        Tab _tab = Tab.Grafica;
        int _rebinding = -1;
        float _scroll;
        bool _dirty;

        /// <summary>Disegna sopra quello che c'è; ritorna vero quando il giocatore chiude.</summary>
        public bool Draw()
        {
            int w = Ui.W, h = Ui.H;
            Raylib.DrawRectangle(0, 0, w, h, new Color(0, 0, 0, 170));
            Ui.Register(new Rectangle(0, 0, w, h));
            float pw = Math.Min(760, w - 40), ph = Math.Min(600, h - 40);
            var r = new Rectangle(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            Raylib.DrawRectangleRec(r, new Color(24, 26, 32, 250));
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            Ui.Label("Opzioni", r.X + 20, r.Y + 14, 24, Ui.Accent);

            float tx = r.X + 20, ty = r.Y + 52, tw = (pw - 40) / TabNames.Length;
            for (int i = 0; i < TabNames.Length; i++)
            {
                var tr = new Rectangle(tx + i * tw, ty, tw - 4, 32);
                bool on = (int)_tab == i;
                if (Ui.Button(tr, TabNames[i], true, null, 15, on ? new Color(84, 96, 126, 255) : (Color?)null)) { _tab = (Tab)i; _rebinding = -1; _scroll = 0; }
                if (on) Raylib.DrawRectangle((int)tr.X, (int)(tr.Y + tr.Height - 3), (int)tr.Width, 3, Ui.Accent);
            }

            var body = new Rectangle(r.X + 24, ty + 48, pw - 48, ph - 150);
            switch (_tab)
            {
                case Tab.Grafica: Graphics(body); break;
                case Tab.Audio: AudioTab(body); break;
                case Tab.Controlli: ControlsTab(body); break;
                case Tab.Gioco: Game(body); break;
                case Tab.Interfaccia: Interface(body); break;
            }

            bool close = false;
            if (Ui.Button(new Rectangle(r.X + pw - 180, r.Y + ph - 54, 160, 38), "Chiudi", true, "Esc", 16, new Color(70, 110, 70, 255))) close = true;
            if (Ui.Button(new Rectangle(r.X + 20, r.Y + ph - 54, 220, 38), "Ripristina predefiniti", true, "Riporta ai valori iniziali solo la scheda aperta", 14)) Defaults();
            if (_rebinding < 0 && Raylib.IsKeyPressed(KeyboardKey.Escape)) close = true;
            if (_dirty) { Settings.Save(); _dirty = false; }
            if (close) { _rebinding = -1; Settings.Save(); }
            return close;
        }

        float _y;
        Rectangle Row(Rectangle body, float height = 34f) { var rr = new Rectangle(body.X, _y, body.Width, height - 4); _y += height; return rr; }

        void Choice(Rectangle body, string label, string[] values, ref int index, string note = null)
        {
            var row = Row(body, 38);
            Ui.Label(label, row.X, row.Y + 8, 14, Ui.Text);
            float vx = row.X + row.Width * 0.45f, vw = row.Width * 0.55f;
            var box = new Rectangle(vx, row.Y, vw, 30);
            Raylib.DrawRectangleRec(box, new Color(34, 38, 48, 255));
            Raylib.DrawRectangleLinesEx(box, 1f, Ui.PanelEdge);
            Ui.LabelCenter(values[Math.Clamp(index, 0, values.Length - 1)], box.X + vw * 0.5f, box.Y + 7, 15, Ui.Text);
            if (Ui.Button(new Rectangle(vx, row.Y, 30, 30), "<", true, null, 15)) { index = (index - 1 + values.Length) % values.Length; _dirty = true; }
            if (Ui.Button(new Rectangle(vx + vw - 30, row.Y, 30, 30), ">", true, null, 15)) { index = (index + 1) % values.Length; _dirty = true; }
            if (note != null) { Ui.Label(note, vx, _y - 4, 11, Ui.Dim); _y += 12; }
        }

        void Check(Rectangle body, string label, ref bool value, string note = null)
        {
            var row = Row(body, 30);
            bool v = Ui.Toggle(new Rectangle(row.X, row.Y + 4, row.Width, 22), label, value);
            if (v != value) { value = v; _dirty = true; }
            if (note != null) { Ui.Label(note, row.X + 24, _y - 6, 11, Ui.Dim); _y += 10; }
        }

        void Slide(Rectangle body, int id, string label, ref int value, int min, int max, string suffix = "%")
        {
            var row = Row(body, 34);
            int v = Ui.Slider(row, id, label, value, min, max, suffix);
            if (v != value) { value = v; _dirty = true; }
        }

        void Section(Rectangle body, string title)
        {
            _y += 4;
            Ui.Label(title, body.X, _y, 13, Ui.Accent);
            _y += 22;
        }

        // ───────────── Schede ─────────────

        void Graphics(Rectangle body)
        {
            _y = body.Y;
            int mode = Settings.WindowMode;
            Choice(body, "Modalità di visualizzazione", new[] { "Finestra", "Schermo intero (senza bordi)", "Schermo intero" }, ref mode);
            if (mode != Settings.WindowMode) { Settings.WindowMode = mode; Settings.ApplyWindow(); }
            var res = Settings.Resolutions();
            var names = new string[res.Count];
            int cur = 0;
            for (int i = 0; i < res.Count; i++)
            {
                names[i] = res[i].Item1 + " × " + res[i].Item2;
                if (res[i].Item1 == Settings.WindowW && res[i].Item2 == Settings.WindowH) cur = i;
            }
            int sel = cur;
            Choice(body, "Risoluzione della finestra", names, ref sel, Settings.WindowMode != 0 ? "A schermo intero si usa la risoluzione dello schermo." : null);
            if (sel != cur) { Settings.WindowW = res[sel].Item1; Settings.WindowH = res[sel].Item2; Settings.ApplyWindow(); }
            bool vs = Settings.VSync;
            Check(body, "Sincronizzazione verticale (VSync)", ref Settings.VSync);
            if (vs != Settings.VSync) Settings.ApplyFrameRate();
            int fi = Settings.FpsLimitIndex;
            var fps = new string[Settings.FpsLimits.Length];
            for (int i = 0; i < fps.Length; i++) fps[i] = Settings.FpsLimits[i] == 0 ? "Nessun limite" : Settings.FpsLimits[i] + " fotogrammi/s";
            Choice(body, "Limite di fotogrammi", fps, ref Settings.FpsLimitIndex);
            if (fi != Settings.FpsLimitIndex) Settings.ApplyFrameRate();
            Check(body, "Antialiasing 4× (bordi più morbidi)", ref Settings.Msaa, "Si applica al prossimo avvio del gioco.");
            Choice(body, "Dettaglio delle truppe", new[] { "Basso (meno figure da lontano)", "Medio", "Alto (tutte le figure)" }, ref Settings.UnitDetail);
            Check(body, "Effetti degli edifici (fumo, fiamme, animazioni)", ref Settings.BuildingEffects);
            Check(body, "Ombre del sole", ref Settings.Shadows);
        }

        void AudioTab(Rectangle body)
        {
            _y = body.Y;
            if (!Audio.Ready) { Ui.Label("Nessun dispositivo audio disponibile: il gioco resta muto.", body.X, _y, 14, Ui.Bad); _y += 28; }
            Slide(body, 1, "Volume generale", ref Settings.MasterVolume, 0, 100);
            Slide(body, 2, "Musica", ref Settings.MusicVolume, 0, 100);
            int before = Settings.SfxVolume;
            Slide(body, 3, "Effetti sonori", ref Settings.SfxVolume, 0, 100);
            if (before != Settings.SfxVolume && Ui.LeftReleased) Audio.Play(Sfx.Select);
            int ab = Settings.AlertVolume;
            Slide(body, 4, "Avvisi (attacchi, vittoria)", ref Settings.AlertVolume, 0, 100);
            if (Ui.Button(new Rectangle(body.X + body.Width * 0.45f, _y, 160, 30), "Prova l'avviso", Audio.Ready, null, 14)) Audio.Play(Sfx.Alert);
            _y += 40;
            Check(body, "Silenzia quando la finestra non è in primo piano", ref Settings.MuteWhenUnfocused);
            Audio.ApplyVolumes();
            _y += 10;
            Ui.Label("Musica ed effetti sono generati dal gioco stesso (nessun file audio).", body.X, _y, 12, Ui.Dim);
        }

        void ControlsTab(Rectangle body)
        {
            _y = body.Y;
            Check(body, "Scorrimento della vista ai bordi dello schermo", ref Settings.EdgeScroll);
            Slide(body, 10, "Velocità dello scorrimento ai bordi", ref Settings.EdgeScrollSpeed, 25, 300);
            Slide(body, 11, "Velocità della telecamera (tasti)", ref Settings.CameraSpeed, 25, 300);
            Slide(body, 12, "Velocità di rotazione", ref Settings.RotateSpeed, 25, 300);
            Slide(body, 13, "Velocità dello zoom", ref Settings.ZoomSpeed, 25, 300);
            Check(body, "Trascinamento col tasto centrale invertito", ref Settings.InvertDrag);
            _y += 6;
            Ui.Label("Tasti (clic su un tasto per cambiarlo, Esc annulla · rotellina per scorrere)", body.X, _y, 13, Ui.Accent);
            _y += 22;

            // Elenco scorrevole delle azioni
            var list = new Rectangle(body.X, _y, body.Width, Math.Max(60f, body.Y + body.Height - _y));
            Raylib.DrawRectangleLinesEx(new Rectangle(list.X - 4, list.Y - 2, list.Width + 8, list.Height + 4), 1f, Ui.PanelEdge);
            var actions = (KeyAction[])Enum.GetValues(typeof(KeyAction));
            float rowH = 28f;
            float content = (actions.Length + 1) / 2 * rowH;
            if (Ui.Contains(list, Ui.Mouse)) _scroll -= Raylib.GetMouseWheelMove() * 40f;
            _scroll = Math.Clamp(_scroll, 0f, Math.Max(0f, content - list.Height));
            Raylib.BeginScissorMode((int)(list.X * Ui.Scale), (int)(list.Y * Ui.Scale), (int)(list.Width * Ui.Scale), (int)(list.Height * Ui.Scale));
            float colW = list.Width * 0.5f - 6f;
            for (int i = 0; i < actions.Length; i++)
            {
                var a = actions[i];
                float x = list.X + (i % 2) * (colW + 12f), y = list.Y + (i / 2) * rowH - _scroll;
                if (y + rowH < list.Y || y > list.Y + list.Height) continue;
                Ui.Label(Settings.ActionName(a), x, y + 6, 13, Ui.Text);
                var kb = new Rectangle(x + colW - 110, y + 1, 110, rowH - 4);
                bool waiting = _rebinding == i;
                bool visible = y >= list.Y - 2 && y + rowH <= list.Y + list.Height + 2;
                string label = waiting ? "premi un tasto…" : Settings.KeyName(Settings.Key(a));
                if (visible && Ui.Button(kb, label, true, null, 13, waiting ? new Color(110, 90, 40, 255) : (Color?)null)) _rebinding = i;
            }
            Raylib.EndScissorMode();
            if (_rebinding >= 0)
            {
                int k = Raylib.GetKeyPressed();
                if (k != 0)
                {
                    var key = (KeyboardKey)k;
                    var a = actions[_rebinding];
                    if (key != KeyboardKey.Escape)
                    {
                        // Un tasto per azione: chi lo usava prende il tasto vecchio (scambio). Le caselle del pannello comandi
                        // possono condividere un tasto con un'azione generale: quando la casella è piena vince lei.
                        var old = Settings.Key(a);
                        foreach (var other in actions)
                            if (other != a && Settings.IsGrid(other) == Settings.IsGrid(a) && Settings.Key(other) == key) Settings.Keys[other] = old;
                        Settings.Keys[a] = key;
                        _dirty = true;
                    }
                    _rebinding = -1;
                }
            }
        }

        void Game(Rectangle body)
        {
            _y = body.Y;
            var speeds = new string[Session.Speeds.Length];
            for (int i = 0; i < speeds.Length; i++) speeds[i] = "×" + Session.Speeds[i].ToString("0.#");
            Choice(body, "Velocità iniziale delle partite", speeds, ref Settings.DefaultSpeedIndex, "In partita: tasti + e −. Le partite online sono sempre a ×1.");
            int ai = Settings.LastAi;
            Choice(body, "Livello dell'IA predefinito", new[] { "Facile", "Media", "Difficile" }, ref Settings.LastAi);
            if (ai != Settings.LastAi) MenuDefaultsChanged = true;
            Check(body, "Avvisi di attacco (suono, minimappa, tasto per andarci)", ref Settings.AttackAlerts);
            Check(body, "Consigli per iniziare (obiettivi della prima partita)", ref Settings.Hints);
            Check(body, "Le reclute formano da sole un reggimento quando sono abbastanza", ref Settings.AutoGroup);
            Check(body, "Chiedi conferma prima di demolire", ref Settings.ConfirmDemolish);
            Check(body, "Riquadro: lavoratori insieme all'esercito (spento: solo con Alt premuto)", ref Settings.WorkersInBox);
            Check(body, "Pausa quando la finestra non è in primo piano (non online)", ref Settings.PauseWhenUnfocused);
        }

        /// <summary>Vero quando un'opzione cambia una scelta del menu iniziale (livello dell'IA).</summary>
        public static bool MenuDefaultsChanged;

        void Interface(Rectangle body)
        {
            _y = body.Y;
            var row = Row(body, 40);
            Ui.TextScaleSelector(new Rectangle(row.X, row.Y, Math.Min(row.Width, 380), 30));
            Check(body, "Mostra i fotogrammi al secondo", ref Settings.ShowFps);
            Check(body, "Mostra il registro degli eventi", ref Settings.ShowLog);
            Check(body, "Riquadri informativi al passaggio del mouse", ref Settings.Tooltips);
            Choice(body, "Etichette dei reggimenti", new[] { "Sempre", "Solo da vicino o selezionati" }, ref Settings.RegimentTags);
            Check(body, "Colori per daltonici (rosso → arancio)", ref Settings.ColorblindTeams, "Si applica al prossimo avvio del gioco.");
        }

        void Defaults()
        {
            switch (_tab)
            {
                case Tab.Grafica:
                    Settings.WindowMode = 0; Settings.WindowW = 1280; Settings.WindowH = 720; Settings.VSync = true; Settings.FpsLimitIndex = 2;
                    Settings.Msaa = true; Settings.UnitDetail = 2; Settings.BuildingEffects = true; Settings.Shadows = true;
                    Settings.ApplyWindow(); Settings.ApplyFrameRate();
                    break;
                case Tab.Audio:
                    Settings.MasterVolume = 80; Settings.MusicVolume = 45; Settings.SfxVolume = 80; Settings.AlertVolume = 90; Settings.MuteWhenUnfocused = true;
                    break;
                case Tab.Controlli:
                    Settings.EdgeScroll = true; Settings.EdgeScrollSpeed = 100; Settings.CameraSpeed = 100; Settings.RotateSpeed = 100; Settings.ZoomSpeed = 100; Settings.InvertDrag = false;
                    Settings.Keys.Clear();
                    break;
                case Tab.Gioco:
                    Settings.DefaultSpeedIndex = 1; Settings.AttackAlerts = true; Settings.Hints = true; Settings.AutoGroup = false; Settings.ConfirmDemolish = true; Settings.WorkersInBox = true; Settings.PauseWhenUnfocused = false;
                    break;
                case Tab.Interfaccia:
                    Settings.TextScaleIndex = -1; Settings.ShowFps = false; Settings.ShowLog = true; Settings.Tooltips = true; Settings.RegimentTags = 0; Settings.ColorblindTeams = false;
                    break;
            }
            _dirty = true;
        }
    }
}
