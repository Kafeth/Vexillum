using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Raylib_cs;

namespace Vexillum.Desktop
{
    /// <summary>Azioni da tastiera rimappabili dalle opzioni.</summary>
    public enum KeyAction
    {
        CamForward, CamBack, CamLeft, CamRight, RotateLeft, RotateRight,
        Hold, Stop, Merge, Pause, SpeedUp, SpeedDown,
        CenterSelection, JumpToAlert, IdleWorker, SelectArmy, BuildMenu, TrainWorker, Demolish,
        Fog, Help, ShowFps, Screenshot,
        // Pannello comandi in basso a sinistra: griglia 3×5, un tasto per casella (righe QWERT / ASDFG / ZXCVB)
        Grid0, Grid1, Grid2, Grid3, Grid4, Grid5, Grid6, Grid7, Grid8, Grid9, Grid10, Grid11, Grid12, Grid13, Grid14,
    }

    /// <summary>Impostazioni del giocatore salvate tra una sessione e l'altra (file di testo chiave=valore in %LOCALAPPDATA%\Vexillum).</summary>
    public static class Settings
    {
        // ───────── Interfaccia ─────────
        /// <summary>Dimensioni possibili di caratteri e interfaccia.</summary>
        public static readonly float[] TextScales = { 0.85f, 1f, 1.15f, 1.3f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 3f };
        /// <summary>Indice in <see cref="TextScales"/> scelto dal giocatore.</summary>
        /// <summary>-1 = automatica: l'interfaccia si ingrandisce quanto lo schermo permette (su 1920×1080 circa 160%).</summary>
        public static int TextScaleIndex = -1;
        public static bool AutoTextScale { get { return TextScaleIndex < 0; } }
        public static float TextScale { get { return TextScales[Math.Clamp(TextScaleIndex, 0, TextScales.Length - 1)]; } }
        public static bool ShowFps;
        public static bool ShowLog = true;
        public static bool Tooltips = true;
        /// <summary>Colori delle squadre per daltonici (blu/arancio invece di blu/rosso).</summary>
        public static bool ColorblindTeams;
        /// <summary>Etichette dei reggimenti: 0 sempre, 1 solo da vicino o selezionati.</summary>
        public static int RegimentTags;

        // ───────── Grafica ─────────
        /// <summary>0 finestra, 1 finestra senza bordi a schermo intero, 2 schermo intero esclusivo.</summary>
        public static int WindowMode;
        public static int WindowW = 1280, WindowH = 720;
        public static bool VSync = true;
        public static readonly int[] FpsLimits = { 30, 60, 120, 144, 240, 0 };
        public static int FpsLimitIndex = 2;
        public static int FpsLimit { get { return FpsLimits[Math.Clamp(FpsLimitIndex, 0, FpsLimits.Length - 1)]; } }
        /// <summary>Antialiasing 4× (si applica al riavvio).</summary>
        public static bool Msaa = true;
        /// <summary>Dettaglio delle truppe: 0 basso, 1 medio, 2 alto.</summary>
        public static int UnitDetail = 2;
        /// <summary>Fumo, fiamme e animazioni degli edifici.</summary>
        public static bool BuildingEffects = true;
        /// <summary>Ombre proiettate dal sole.</summary>
        public static bool Shadows = true;

        // ───────── Audio (0–100) ─────────
        public static int MasterVolume = 80, MusicVolume = 45, SfxVolume = 80, AlertVolume = 90;
        public static bool MuteWhenUnfocused = true;

        // ───────── Controlli ─────────
        public static bool EdgeScroll = true;
        /// <summary>Velocità della telecamera (tastiera e bordi), in percentuale.</summary>
        public static int CameraSpeed = 100, EdgeScrollSpeed = 100, RotateSpeed = 100, ZoomSpeed = 100;
        public static bool InvertDrag;
        public static readonly Dictionary<KeyAction, KeyboardKey> Keys = new Dictionary<KeyAction, KeyboardKey>();

        // ───────── Gioco ─────────
        /// <summary>Indice in <see cref="Session.Speeds"/> per le nuove partite.</summary>
        public static int DefaultSpeedIndex = 1;
        public static bool PauseWhenUnfocused;
        public static bool ConfirmDemolish = true;
        /// <summary>Riquadro: true = i lavoratori si selezionano insieme all'esercito; false = mai, solo tenendo Alt (come in AoE2).</summary>
        public static bool WorkersInBox = true;
        public static bool Hints = true;
        public static bool AutoGroup;
        public static bool AttackAlerts = true;

        // ───────── Ultime scelte del menu ─────────
        public static string LastMap, LastCiv, LastEnemy;
        public static int LastAi = 1, LastSeed = 1, LastPerSide = 1;
        public static bool LastBattle;

        public static KeyboardKey Default(KeyAction a)
        {
            switch (a)
            {
                // Le lettre QWERT/ASDFG/ZXCVB restano al pannello comandi: la telecamera va con le frecce
                case KeyAction.CamForward: return KeyboardKey.Up;
                case KeyAction.CamBack: return KeyboardKey.Down;
                case KeyAction.CamLeft: return KeyboardKey.Left;
                case KeyAction.CamRight: return KeyboardKey.Right;
                case KeyAction.RotateLeft: return KeyboardKey.PageUp;
                case KeyAction.RotateRight: return KeyboardKey.PageDown;
                case KeyAction.Hold: return KeyboardKey.H;
                case KeyAction.Stop: return KeyboardKey.Null;
                case KeyAction.Merge: return KeyboardKey.M;
                case KeyAction.Pause: return KeyboardKey.P;
                case KeyAction.SpeedUp: return KeyboardKey.Equal;
                case KeyAction.SpeedDown: return KeyboardKey.Minus;
                case KeyAction.CenterSelection: return KeyboardKey.Home;
                case KeyAction.JumpToAlert: return KeyboardKey.Space;
                case KeyAction.IdleWorker: return KeyboardKey.Period;
                case KeyAction.SelectArmy: return KeyboardKey.Comma;
                case KeyAction.BuildMenu: return KeyboardKey.B;
                case KeyAction.TrainWorker: return KeyboardKey.V;
                case KeyAction.Demolish: return KeyboardKey.Delete;
                case KeyAction.Fog: return KeyboardKey.F2;
                case KeyAction.Help: return KeyboardKey.F1;
                case KeyAction.ShowFps: return KeyboardKey.F3;
                case KeyAction.Screenshot: return KeyboardKey.F12;
                default:
                    if (a >= KeyAction.Grid0 && a <= KeyAction.Grid14) return GridDefaults[a - KeyAction.Grid0];
                    return KeyboardKey.Null;
            }
        }

        public static string ActionName(KeyAction a)
        {
            switch (a)
            {
                case KeyAction.CamForward: return "Telecamera avanti";
                case KeyAction.CamBack: return "Telecamera indietro";
                case KeyAction.CamLeft: return "Telecamera a sinistra";
                case KeyAction.CamRight: return "Telecamera a destra";
                case KeyAction.RotateLeft: return "Ruota a sinistra";
                case KeyAction.RotateRight: return "Ruota a destra";
                case KeyAction.Hold: return "Tieni la posizione";
                case KeyAction.Stop: return "Fermati";
                case KeyAction.Merge: return "Unisci i reggimenti";
                case KeyAction.Pause: return "Pausa";
                case KeyAction.SpeedUp: return "Più veloce";
                case KeyAction.SpeedDown: return "Più lenta";
                case KeyAction.CenterSelection: return "Centra sulla selezione";
                case KeyAction.JumpToAlert: return "Vai all'ultimo attacco";
                case KeyAction.IdleWorker: return "Lavoratore libero";
                case KeyAction.SelectArmy: return "Seleziona tutto l'esercito";
                case KeyAction.BuildMenu: return "Menu di costruzione";
                case KeyAction.TrainWorker: return "Addestra un lavoratore";
                case KeyAction.Demolish: return "Demolisci";
                case KeyAction.Fog: return "Nebbia di guerra";
                case KeyAction.Help: return "Aiuto";
                case KeyAction.ShowFps: return "Mostra FPS";
                case KeyAction.Screenshot: return "Istantanea";
                default:
                    if (a >= KeyAction.Grid0 && a <= KeyAction.Grid14) { int i = a - KeyAction.Grid0; return "Comandi: riga " + (i / 5 + 1) + ", casella " + (i % 5 + 1); }
                    return a.ToString();
            }
        }

        static readonly KeyboardKey[] GridDefaults =
        {
            KeyboardKey.Q, KeyboardKey.W, KeyboardKey.E, KeyboardKey.R, KeyboardKey.T,
            KeyboardKey.A, KeyboardKey.S, KeyboardKey.D, KeyboardKey.F, KeyboardKey.G,
            KeyboardKey.Z, KeyboardKey.X, KeyboardKey.C, KeyboardKey.V, KeyboardKey.B,
        };
        public static bool IsGrid(KeyAction a) { return a >= KeyAction.Grid0 && a <= KeyAction.Grid14; }
        public static KeyAction Grid(int slot) { return KeyAction.Grid0 + slot; }
        /// <summary>Tasti occupati in questo momento da una casella piena del pannello comandi: le azioni generali con lo stesso tasto tacciono.</summary>
        public static readonly HashSet<KeyboardKey> CardKeys = new HashSet<KeyboardKey>();

        public static KeyboardKey Key(KeyAction a) { return Keys.TryGetValue(a, out var k) ? k : Default(a); }
        public static bool Pressed(KeyAction a)
        {
            var k = Key(a);
            if (k == KeyboardKey.Null) return false;
            if (!IsGrid(a) && CardKeys.Contains(k)) return false;
            return Raylib.IsKeyPressed(k);
        }
        public static bool Down(KeyAction a) { var k = Key(a); return k != KeyboardKey.Null && Raylib.IsKeyDown(k); }

        public static string KeyName(KeyboardKey k)
        {
            switch (k)
            {
                case KeyboardKey.Null: return "—";
                case KeyboardKey.Space: return "Spazio";
                case KeyboardKey.Period: return ".";
                case KeyboardKey.Comma: return ",";
                case KeyboardKey.Equal: return "+";
                case KeyboardKey.Minus: return "−";
                case KeyboardKey.Delete: return "Canc";
                case KeyboardKey.Backspace: return "Backspace";
                case KeyboardKey.Tab: return "Tab";
                case KeyboardKey.Enter: return "Invio";
                case KeyboardKey.Home: return "Inizio";
                case KeyboardKey.End: return "Fine";
                case KeyboardKey.Insert: return "Ins";
                case KeyboardKey.PageUp: return "Pag su";
                case KeyboardKey.PageDown: return "Pag giù";
                case KeyboardKey.Up: return "Freccia su";
                case KeyboardKey.Down: return "Freccia giù";
                case KeyboardKey.Left: return "Freccia sinistra";
                case KeyboardKey.Right: return "Freccia destra";
                case KeyboardKey.Semicolon: return ";";
                case KeyboardKey.Apostrophe: return "'";
                case KeyboardKey.Slash: return "/";
                case KeyboardKey.Backslash: return "\\";
                case KeyboardKey.LeftBracket: return "[";
                case KeyboardKey.RightBracket: return "]";
                case KeyboardKey.Grave: return "\\ (sopra Tab)";
                case KeyboardKey.KpAdd: return "Tn +";
                case KeyboardKey.KpSubtract: return "Tn −";
            }
            string s = k.ToString();
            if (s.StartsWith("Kp")) return "Tn " + s.Substring(2);
            return s;
        }

        /// <summary>Colore di una squadra, secondo l'opzione per daltonici.</summary>
        public static Color TeamColor(int team)
        {
            if (team == 1 && ColorblindTeams) return new Color(236, 150, 40, 255);
            switch (team)
            {
                // Lato ovest (indici pari) in toni freddi, lato est (dispari) in toni caldi: gli alleati si riconoscono a colpo d'occhio
                case 0: return new Color(64, 122, 224, 255);   // blu
                case 1: return new Color(217, 71, 59, 255);    // rosso
                case 2: return new Color(40, 176, 170, 255);   // verde acqua
                case 3: return ColorblindTeams ? new Color(250, 225, 80, 255) : new Color(236, 150, 40, 255); // arancio
                case 4: return new Color(86, 170, 70, 255);    // verde
                case 5: return new Color(196, 70, 170, 255);   // porpora
                case 6: return new Color(140, 110, 230, 255);  // viola
                default: return new Color(222, 196, 60, 255);  // giallo
            }
        }

        /// <summary>Nel browser le impostazioni stanno nello storage della pagina (localStorage) invece che in un file.</summary>
        public static Func<string> WebRead;
        public static Action<string> WebWrite;

        static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vexillum", "impostazioni.txt"); }
        }

        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        static int Int(string v, int def, int min, int max) { return int.TryParse(v, NumberStyles.Integer, Ci, out int x) ? Math.Clamp(x, min, max) : def; }
        static bool Bool(string v, bool def) { return v == "1" || v == "si" || v == "true" ? true : v == "0" || v == "no" || v == "false" ? false : def; }

        public static void Load()
        {
            try
            {
                string[] lines;
                if (WebRead != null)
                {
                    string t = WebRead();
                    if (string.IsNullOrEmpty(t)) return;
                    lines = t.Split('\n');
                }
                else
                {
                    if (!File.Exists(FilePath)) return;
                    lines = File.ReadAllLines(FilePath);
                }
                foreach (var raw in lines)
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    if (key.StartsWith("tasto."))
                    {
                        if (Enum.TryParse(key.Substring(6), out KeyAction a) && Enum.TryParse(v, out KeyboardKey kk)) Keys[a] = kk;
                        continue;
                    }
                    switch (key)
                    {
                        case "scala_interfaccia":
                            if (v == "auto") { TextScaleIndex = -1; break; }
                            if (float.TryParse(v, NumberStyles.Float, Ci, out float s))
                            {
                                // Il valore salvato è la scala: si sceglie la voce più vicina
                                int best = 1;
                                for (int i = 0; i < TextScales.Length; i++) if (Math.Abs(TextScales[i] - s) < Math.Abs(TextScales[best] - s)) best = i;
                                TextScaleIndex = best;
                            }
                            break;
                        case "mostra_fps": ShowFps = Bool(v, ShowFps); break;
                        case "registro": ShowLog = Bool(v, ShowLog); break;
                        case "suggerimenti_tooltip": Tooltips = Bool(v, Tooltips); break;
                        case "colori_daltonici": ColorblindTeams = Bool(v, ColorblindTeams); break;
                        case "etichette_reggimenti": RegimentTags = Int(v, RegimentTags, 0, 1); break;
                        case "finestra": WindowMode = Int(v, WindowMode, 0, 2); break;
                        case "larghezza": WindowW = Int(v, WindowW, 960, 7680); break;
                        case "altezza": WindowH = Int(v, WindowH, 600, 4320); break;
                        case "vsync": VSync = Bool(v, VSync); break;
                        case "limite_fps": FpsLimitIndex = Int(v, FpsLimitIndex, 0, FpsLimits.Length - 1); break;
                        case "antialiasing": Msaa = Bool(v, Msaa); break;
                        case "dettaglio_truppe": UnitDetail = Int(v, UnitDetail, 0, 2); break;
                        case "effetti_edifici": BuildingEffects = Bool(v, BuildingEffects); break;
                        case "ombre": Shadows = Bool(v, Shadows); break;
                        case "volume_generale": MasterVolume = Int(v, MasterVolume, 0, 100); break;
                        case "volume_musica": MusicVolume = Int(v, MusicVolume, 0, 100); break;
                        case "volume_effetti": SfxVolume = Int(v, SfxVolume, 0, 100); break;
                        case "volume_avvisi": AlertVolume = Int(v, AlertVolume, 0, 100); break;
                        case "muto_in_background": MuteWhenUnfocused = Bool(v, MuteWhenUnfocused); break;
                        case "scorrimento_bordi": EdgeScroll = Bool(v, EdgeScroll); break;
                        case "velocita_telecamera": CameraSpeed = Int(v, CameraSpeed, 25, 300); break;
                        case "velocita_bordi": EdgeScrollSpeed = Int(v, EdgeScrollSpeed, 25, 300); break;
                        case "velocita_rotazione": RotateSpeed = Int(v, RotateSpeed, 25, 300); break;
                        case "velocita_zoom": ZoomSpeed = Int(v, ZoomSpeed, 25, 300); break;
                        case "trascina_invertito": InvertDrag = Bool(v, InvertDrag); break;
                        case "velocita_partita": DefaultSpeedIndex = Int(v, DefaultSpeedIndex, 0, Session.Speeds.Length - 1); break;
                        case "pausa_in_background": PauseWhenUnfocused = Bool(v, PauseWhenUnfocused); break;
                        case "conferma_demolizione": ConfirmDemolish = Bool(v, ConfirmDemolish); break;
                        case "lavoratori_nel_riquadro": WorkersInBox = Bool(v, WorkersInBox); break;
                        case "consigli": Hints = Bool(v, Hints); break;
                        case "raggruppa_da_solo": AutoGroup = Bool(v, AutoGroup); break;
                        case "avvisi_attacco": AttackAlerts = Bool(v, AttackAlerts); break;
                        case "ultima_mappa": LastMap = v; break;
                        case "ultima_civilta": LastCiv = v; break;
                        case "ultimo_nemico": LastEnemy = v; break;
                        case "ultima_ia": LastAi = Int(v, LastAi, 0, 2); break;
                        case "ultimo_seme": LastSeed = Int(v, LastSeed, 1, int.MaxValue); break;
                        case "ultima_battaglia": LastBattle = Bool(v, LastBattle); break;
                        case "ultimo_formato": LastPerSide = Int(v, LastPerSide, 1, 4); break;
                    }
                }
            }
            catch (Exception) { }
        }

        public static void Save()
        {
            try
            {
                var w = new System.Text.StringBuilder();
                void P(string k, object v) { w.Append(k).Append('=').Append(Convert.ToString(v, Ci)).Append('\n'); }
                void B(string k, bool v) { P(k, v ? "1" : "0"); }
                P("scala_interfaccia", AutoTextScale ? "auto" : TextScale.ToString("0.##", Ci));
                B("mostra_fps", ShowFps); B("registro", ShowLog); B("suggerimenti_tooltip", Tooltips); B("colori_daltonici", ColorblindTeams); P("etichette_reggimenti", RegimentTags);
                P("finestra", WindowMode); P("larghezza", WindowW); P("altezza", WindowH); B("vsync", VSync); P("limite_fps", FpsLimitIndex); B("antialiasing", Msaa);
                P("dettaglio_truppe", UnitDetail); B("effetti_edifici", BuildingEffects); B("ombre", Shadows);
                P("volume_generale", MasterVolume); P("volume_musica", MusicVolume); P("volume_effetti", SfxVolume); P("volume_avvisi", AlertVolume); B("muto_in_background", MuteWhenUnfocused);
                B("scorrimento_bordi", EdgeScroll); P("velocita_telecamera", CameraSpeed); P("velocita_bordi", EdgeScrollSpeed); P("velocita_rotazione", RotateSpeed); P("velocita_zoom", ZoomSpeed); B("trascina_invertito", InvertDrag);
                P("velocita_partita", DefaultSpeedIndex); B("pausa_in_background", PauseWhenUnfocused); B("conferma_demolizione", ConfirmDemolish); B("lavoratori_nel_riquadro", WorkersInBox); B("consigli", Hints); B("raggruppa_da_solo", AutoGroup); B("avvisi_attacco", AttackAlerts);
                if (LastMap != null) P("ultima_mappa", LastMap);
                if (LastCiv != null) P("ultima_civilta", LastCiv);
                if (LastEnemy != null) P("ultimo_nemico", LastEnemy);
                P("ultima_ia", LastAi); P("ultimo_seme", LastSeed); B("ultima_battaglia", LastBattle); P("ultimo_formato", LastPerSide);
                foreach (var kv in Keys) if (kv.Value != Default(kv.Key)) P("tasto." + kv.Key, kv.Value);
                if (WebWrite != null) { WebWrite(w.ToString()); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, w.ToString());
            }
            catch (Exception) { }
        }

        // ───────── Applicazione delle impostazioni grafiche ─────────

        public static void ApplyFrameRate()
        {
            if (VSync) Raylib.SetWindowState(ConfigFlags.VSyncHint); else Raylib.ClearWindowState(ConfigFlags.VSyncHint);
            Raylib.SetTargetFPS(FpsLimit);
        }

        /// <summary>Applica modalità e dimensione della finestra.</summary>
        public static void ApplyWindow()
        {
            try
            {
                bool borderless = Raylib.IsWindowState(ConfigFlags.BorderlessWindowMode);
                bool full = Raylib.IsWindowFullscreen();
                if (full && WindowMode != 2) Raylib.ToggleFullscreen();
                if (borderless && WindowMode != 1) Raylib.ToggleBorderlessWindowed();
                if (WindowMode == 0)
                {
                    int mon = Raylib.GetCurrentMonitor();
                    int mw = Raylib.GetMonitorWidth(mon), mh = Raylib.GetMonitorHeight(mon);
                    int w = mw > 0 ? Math.Min(WindowW, mw) : WindowW, h = mh > 0 ? Math.Min(WindowH, mh) : WindowH;
                    Raylib.SetWindowSize(w, h);
                    if (mw > 0) Raylib.SetWindowPosition(Math.Max(0, (mw - w) / 2), Math.Max(30, (mh - h) / 2));
                }
                else if (WindowMode == 1 && !Raylib.IsWindowState(ConfigFlags.BorderlessWindowMode)) Raylib.ToggleBorderlessWindowed();
                else if (WindowMode == 2 && !Raylib.IsWindowFullscreen())
                {
                    int mon = Raylib.GetCurrentMonitor();
                    Raylib.SetWindowSize(Raylib.GetMonitorWidth(mon), Raylib.GetMonitorHeight(mon));
                    Raylib.ToggleFullscreen();
                }
            }
            catch (Exception) { }
        }

        /// <summary>Risoluzioni proposte per la finestra (solo quelle che stanno nello schermo).</summary>
        public static List<(int, int)> Resolutions()
        {
            var all = new[] { (1024, 640), (1280, 720), (1366, 768), (1440, 900), (1600, 900), (1680, 1050), (1920, 1080), (2560, 1440), (3840, 2160) };
            var list = new List<(int, int)>();
            int mon = Raylib.GetCurrentMonitor();
            int mw = Raylib.GetMonitorWidth(mon), mh = Raylib.GetMonitorHeight(mon);
            foreach (var r in all) if (mw <= 0 || (r.Item1 <= mw && r.Item2 <= mh)) list.Add(r);
            if (list.Count == 0) list.Add((1280, 720));
            return list;
        }
    }
}
