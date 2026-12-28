using System;
using System.Collections.Generic;
using System.IO;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Replay;
using Vexillum.Core.Sim;
using Vexillum.Desktop.Net;

namespace Vexillum.Desktop
{
    /// <summary>Scelte del menu iniziale.</summary>
    public sealed class MatchConfig
    {
        public string MapId = MapLibrary.ValleDelFalco;
        public string PlayerCiv = Civilizations.Grifone;
        public string EnemyCiv = Civilizations.Comuni;
        public AiLevel EnemyLevel = AiLevel.Media;
        public bool BattleMode;
        public int Seed = 1;
        /// <summary>Se false la squadra 0 è comandata dall'IA (partita da guardare).</summary>
        public bool HumanPlays = true;
        public bool RecordReplay = true;
        /// <summary>Partita online (due giocatori umani in lockstep); null = partita locale.</summary>
        public NetSetup Net;
        /// <summary>Tutorial guidato: avversario facile e pannello con i passi da seguire.</summary>
        public bool Tutorial;
        /// <summary>Giocatori per lato: 1 = 1 contro 1, 2–4 = partita a squadre.</summary>
        public int PerSide = 1;
        /// <summary>Partita a squadre: civiltà e livello dell'IA per giocatore (indice pari = tuo lato, ovest; dispari = avversari). Il giocatore 0 sei tu.</summary>
        public string[] Civs = new string[SimSettings.MaxPlayers];
        public AiLevel[] Levels = { AiLevel.Media, AiLevel.Media, AiLevel.Media, AiLevel.Media, AiLevel.Media, AiLevel.Media, AiLevel.Media, AiLevel.Media };

        /// <summary>Giocatori della partita a squadre (null nel 1 contro 1).</summary>
        public SimPlayer[] BuildPlayers(bool humanPlays)
        {
            if (PerSide <= 1) return null;
            var players = new SimPlayer[PerSide * 2];
            for (int p = 0; p < players.Length; p++)
            {
                string civ = p == 0 ? PlayerCiv : (Civs[p] ?? (p % 2 == 1 ? EnemyCiv : PlayerCiv));
                players[p] = new SimPlayer { Civ = civ, Side = p % 2, Level = p == 0 ? AiLevel.Media : Levels[p], Human = p == 0 && humanPlays };
            }
            return players;
        }
    }

    /// <summary>
    /// Partita in corso: possiede il <see cref="SimMatch"/> del nucleo (la stessa simulazione dello strumento a riga di comando),
    /// lo fa avanzare a passo fisso secondo la velocità scelta e applica gli ordini del giocatore tra un passo e l'altro.
    /// La parte grafica legge lo stato del simulatore e non lo modifica mai.
    /// </summary>
    public sealed class Session
    {
        /// <summary>Squadra comandata da questo computer (0 in locale; nella partita online 0 per l'host e 1 per l'ospite).</summary>
        public static int PlayerTeam = 0;
        public static bool Human(SimMatch m) { return m.Settings.HumanOf(PlayerTeam); }
        /// <summary>Lato del giocatore locale (nel 1 contro 1 coincide con la squadra).</summary>
        public static int PlayerSide(SimMatch m) { return m.SideOf(PlayerTeam); }
        /// <summary>La squadra è alleata del giocatore locale (o è la sua)?</summary>
        public static bool Friendly(SimMatch m, int team) { return m.Allied(team, PlayerTeam); }
        /// <summary>Colore di un giocatore.</summary>
        public static Color ColorOf(int team) { return TeamColors[Math.Clamp(team, 0, TeamColors.Length - 1)]; }
        static readonly string[] ColorNames = { "blu", "rosso", "verde acqua", "arancio", "verde", "porpora", "viola", "giallo" };
        public static string ColorName(int team) { return ColorNames[Math.Clamp(team, 0, ColorNames.Length - 1)]; }
        /// <summary>Nome breve di un giocatore per registro e pannelli.</summary>
        public static string PlayerName(SimMatch m, int team)
        {
            if (team == PlayerTeam && Human(m)) return "Tu";
            string who = m.Settings.HumanOf(team) ? "Giocatore" : "IA " + m.Settings.LevelOf(team);
            return who + " (" + ColorName(team) + ", " + m.Teams[team].Civ.Name + ")";
        }
        public static readonly float[] Speeds = { 0.5f, 1f, 2f, 4f, 8f };
        /// <summary>Colori delle squadre: fissati all'avvio dalle impostazioni (opzione per daltonici).</summary>
        public static Color[] TeamColors = { new Color(64, 122, 224, 255), new Color(217, 71, 59, 255) };

        public MatchConfig Config { get; private set; }
        public SimMatch Match { get; private set; }
        public float Speed = 1f;
        public bool Paused;
        public float Alpha { get; private set; } = 1f;
        public string ReplayPath { get; private set; } = "";
        public string ReplayError { get; private set; } = "";
        public long Version { get; private set; }
        /// <summary>Vero mentre un menu o una conferma blocca la simulazione.</summary>
        public bool Blocked;

        public readonly List<LogEntry> Log = new List<LogEntry>();
        public struct LogEntry { public float Time; public string Text; public Color Color; }
        public readonly List<Notice> Notices = new List<Notice>();
        public struct Notice { public string Text; public double Until; public bool Info; }

        /// <summary>Avvisi di attacco: dove e quando (tempo reale). Servono a minimappa, suono e tasto «vai all'ultimo attacco».</summary>
        public readonly List<Alert> Alerts = new List<Alert>();
        public struct Alert { public Vec2 Pos; public double At; }
        readonly Dictionary<ushort, float> _bHp = new Dictionary<ushort, float>();
        readonly Dictionary<ushort, int> _rAlive = new Dictionary<ushort, int>();
        readonly Dictionary<ushort, float> _wHp = new Dictionary<ushort, float>();
        readonly Dictionary<ushort, Vec2> _wPos = new Dictionary<ushort, Vec2>();
        double _lastAlertSound = -100;
        /// <summary>Vero se il punto è già sullo schermo: lì l'attacco si vede, niente suono d'allarme.</summary>
        public Func<Vec2, bool> IsOnScreen;
        int _workersLostSeen;
        /// <summary>Ultimo avviso ancora recente (30 s), se c'è.</summary>
        public Alert? LastAlert
        {
            get
            {
                if (Alerts.Count == 0) return null;
                var a = Alerts[Alerts.Count - 1];
                return Raylib.GetTime() - a.At < 30.0 ? a : (Alert?)null;
            }
        }

        /// <summary>Non nullo nelle partite online.</summary>
        public Lockstep Lock { get; private set; }
        NetSetup _net;
        public bool Online { get { return Lock != null; } }
        /// <summary>Vero mentre si aspettano i comandi dell'altro giocatore.</summary>
        public bool Waiting { get; private set; }
        bool _netEndLogged;

        MatchRecorder _recorder;
        FileStream _replayStream;
        readonly Queue<GameCommand> _pending = new Queue<GameCommand>();
        float _accumulator;
        int _eventCursor;
        bool _endLogged;

        public void Start(MatchConfig config)
        {
            CloseReplay();
            Lock = null; _net?.Dispose(); _net = null; Waiting = false; _netEndLogged = false;
            Config = config;
            var net = config.Net;
            PlayerTeam = net != null ? net.LocalTeam : 0;
            var settings = new SimSettings
            {
                Seed = net != null ? net.Seed : config.Seed,
                MapId = net != null ? net.MapId : config.MapId,
                CivA = net != null ? net.CivA : config.PlayerCiv,
                CivB = net != null ? net.CivB : config.EnemyCiv,
                LevelA = AiLevel.Media,
                LevelB = config.EnemyLevel,
                BattleMode = net != null ? net.Battle : config.BattleMode,
                HumanA = net != null || config.HumanPlays,
                HumanB = net != null,
                RecordEvents = true,
                Players = net != null ? net.Players : config.BuildPlayers(config.HumanPlays),
            };
            Match = new SimMatch(settings);
            Models.EnsureColors(Match.N);
            if (net != null) { _net = net; Lock = new Lockstep(net.Peer, net.LocalTeam, net.RemoteTeam, Match); }
            _pending.Clear();
            _accumulator = 0f;
            _eventCursor = 0;
            _endLogged = false;
            Log.Clear();
            Notices.Clear();
            Paused = false;
            Speed = net != null ? 1f : Speeds[Math.Clamp(Settings.DefaultSpeedIndex, 0, Speeds.Length - 1)];
            Alerts.Clear(); _bHp.Clear(); _rAlive.Clear(); _wHp.Clear(); _wPos.Clear(); _workersLostSeen = 0;
            Version++;
            if (Settings.AutoGroup && Human(Match) && !settings.BattleMode) Issue(GameCommand.AutoGroup(PlayerTeam, true));
            if (Match.TeamGame)
            {
                int per = Match.N / 2;
                AddLog((net != null ? "Partita online " : "Partita ") + per + " contro " + per + " su " + Match.Map.Name + ". Sei il " + ColorName(PlayerTeam) + ". Vince il lato che distrugge tutti i Municipi avversari.", Color.White);
                var allies = new List<string>(); var foes = new List<string>();
                for (int t = 0; t < Match.N; t++) { if (t == PlayerTeam) continue; (Friendly(Match, t) ? allies : foes).Add(PlayerName(Match, t)); }
                AddLog("Alleati: " + string.Join(", ", allies) + ".", new Color(170, 210, 255, 255));
                AddLog("Avversari: " + string.Join(", ", foes) + ".", new Color(255, 180, 160, 255));
            }
            else if (net != null) AddLog("Partita online su " + Match.Map.Name + ": " + Match.Teams[0].Civ.Name + " contro " + Match.Teams[1].Civ.Name + ". Sei la squadra " + (PlayerTeam == 0 ? "blu" : "rossa") + ".", Color.White);
            else AddLog("Partita su " + Match.Map.Name + ": " + Match.Teams[0].Civ.Name + " contro " + Match.Teams[1].Civ.Name + " (IA " + config.EnemyLevel + ")", Color.White);
            if (!settings.BattleMode) AddLog("Obiettivo: distruggi il Municipio nemico e difendi il tuo.", new Color(255, 230, 128, 255));
            if (config.RecordReplay) OpenReplay(settings);
        }

        public void End()
        {
            CloseReplay();
            Lock?.SayBye();
            Lock = null; _net?.Dispose(); _net = null; Waiting = false;
            Match = null;
            _pending.Clear();
            Version++;
        }

        /// <summary>Accoda un ordine: viene applicato prima del prossimo passo di simulazione (anche in pausa).</summary>
        public void Issue(GameCommand c)
        {
            if (Match == null) return;
            if (Lock != null) Lock.Issue(c); else _pending.Enqueue(c);
        }

        public void Notify(string text, bool info = false)
        {
            if (!info) Audio.Play(Sfx.Error, 0.8f, 1f, 0.5f, 0.3);
            Notices.Add(new Notice { Text = text, Until = Raylib.GetTime() + 3.5, Info = info });
            if (Notices.Count > 4) Notices.RemoveAt(0);
        }

        public void Update(float frameSeconds)
        {
            var match = Match;
            if (match == null) return;
            if (Lock != null) { UpdateOnline(frameSeconds); return; }
            ApplyPending();
            if (match.Over)
            {
                Alpha = 1f;
                if (!_endLogged)
                {
                    _endLogged = true;
                    bool won = match.Winner == PlayerSide(match);
                    string who = match.Winner < 0 ? "Pareggio" : won ? "Vittoria" : "Sconfitta";
                    AddLog(who + ": " + match.EndReason, won ? new Color(255, 230, 100, 255) : new Color(255, 130, 100, 255));
                    if (Human(match)) Audio.Play(won ? Sfx.Victory : Sfx.Defeat);
                    CloseReplay();
                }
                return;
            }
            if (Paused || Blocked || (Settings.PauseWhenUnfocused && !Raylib.IsWindowFocused())) { Alpha = 1f; return; }

            float dt = match.Settings.Dt;
            _accumulator += Math.Min(frameSeconds, 0.25f) * Speed;
            // Tetto di passi per fotogramma: a velocità alte su macchine lente il gioco rallenta invece di bloccarsi.
            int maxSteps = Math.Max(4, (int)Math.Ceiling(Speed * 3f));
            int steps = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (_accumulator >= dt && steps < maxSteps && !match.Over)
            {
                match.Step();
                ReadEvents();
                if (_recorder != null) _recorder.AfterStep();
                else match.Events.Clear();
                if (match.Events.Count < _eventCursor) _eventCursor = 0;
                _accumulator -= dt;
                steps++;
                Version++;
                if (watch.ElapsedMilliseconds > 40) break;
            }
            if (_accumulator > dt * maxSteps) _accumulator = dt * maxSteps;
            Alpha = Math.Clamp(_accumulator / dt, 0f, 1f);
            if (steps > 0) DetectAttacks();
        }

        /// <summary>
        /// Confronta lo stato con quello del fotogramma precedente: edifici che perdono punti vita, reggimenti che perdono soldati,
        /// lavoratori feriti o uccisi. Ogni zona colpita dà un avviso (al massimo uno ogni 20 s per zona); il suono al massimo ogni 8 s.
        /// </summary>
        void DetectAttacks()
        {
            var m = Match;
            if (m == null || !Human(m)) return;
            int team = PlayerTeam;
            var hits = new List<Vec2>();
            foreach (var b in m.Buildings)
            {
                if (b.Team != team) continue;
                if (b.Destroyed) { if (_bHp.Remove(b.Id) && !b.Demolished) hits.Add(b.Pos); continue; }
                if (_bHp.TryGetValue(b.Id, out float hp) && b.Hp < hp - 0.5f / GameRules.PointScale) hits.Add(b.Pos);
                _bHp[b.Id] = b.Hp;
            }
            foreach (var r in m.Regiments)
            {
                if (r.Team != team) continue;
                if (_rAlive.TryGetValue(r.Id, out int alive) && r.Alive < alive && r.Mode == RegimentMode.Combattimento) hits.Add(r.Centroid);
                _rAlive[r.Id] = r.Alive;
            }
            var seen = new HashSet<ushort>();
            foreach (var w in m.Workers)
            {
                if (w.Team != team) continue;
                seen.Add(w.Id);
                if (_wHp.TryGetValue(w.Id, out float hp) && w.Hp < hp - 0.1f / GameRules.PointScale) hits.Add(w.Pos);
                _wHp[w.Id] = w.Hp; _wPos[w.Id] = w.Pos;
            }
            var lost = m.Teams[team].WorkersLost;
            if (lost > _workersLostSeen)
            {
                foreach (var kv in _wPos) if (!seen.Contains(kv.Key)) hits.Add(kv.Value);
                AddLog((lost - _workersLostSeen == 1 ? "Un lavoratore è stato ucciso." : (lost - _workersLostSeen) + " lavoratori uccisi."), new Color(255, 140, 115, 255));
                _workersLostSeen = lost;
            }
            foreach (var id in new List<ushort>(_wHp.Keys)) if (!seen.Contains(id)) { _wHp.Remove(id); _wPos.Remove(id); }
            if (hits.Count == 0 || !Settings.AttackAlerts) return;
            double now = Raylib.GetTime();
            foreach (var p in hits)
            {
                bool known = false;
                for (int i = Alerts.Count - 1; i >= 0; i--)
                {
                    if (now - Alerts[i].At > 20.0) break;
                    if (Vec2.Distance(Alerts[i].Pos, p) < 140f) { known = true; break; }
                }
                if (known) continue;
                if (IsOnScreen != null && IsOnScreen(p)) continue;
                Alerts.Add(new Alert { Pos = p, At = now });
                if (Alerts.Count > 30) Alerts.RemoveAt(0);
                if (now - _lastAlertSound > 8.0)
                {
                    _lastAlertSound = now;
                    Audio.Play(Sfx.Alert, 1f, 1f, 0.5f, 0.5);
                    Notices.Add(new Notice { Text = "Sei sotto attacco! " + Settings.KeyName(Settings.Key(KeyAction.JumpToAlert)) + ": vai sul posto", Until = now + 4.0, Info = false });
                    if (Notices.Count > 4) Notices.RemoveAt(0);
                }
            }
        }

        /// <summary>Partita online: si avanza solo quando sono arrivati i comandi dell'altro giocatore (velocità fissa, nessuna pausa).</summary>
        void UpdateOnline(float frameSeconds)
        {
            var match = Match;
            Speed = 1f; Paused = false;
            Lock.Pump();
            if (match.Over)
            {
                Alpha = 1f; Waiting = false;
                if (!_endLogged)
                {
                    _endLogged = true;
                    bool won = match.Winner == PlayerSide(match);
                    string who = match.Winner < 0 ? "Pareggio" : won ? "Vittoria" : "Sconfitta";
                    AddLog(who + ": " + match.EndReason, won ? new Color(255, 230, 100, 255) : new Color(255, 130, 100, 255));
                    Audio.Play(won ? Sfx.Victory : Sfx.Defeat);
                    CloseReplay();
                }
                return;
            }
            if (Lock.Status != NetStatus.Running)
            {
                Alpha = 1f; Waiting = false;
                if (!_netEndLogged)
                {
                    _netEndLogged = true;
                    AddLog((Lock.Status == NetStatus.Desync ? "Desincronizzazione: " : "Connessione: ") + Lock.Message, new Color(255, 130, 100, 255));
                    CloseReplay();
                }
                return;
            }
            float dt = match.Settings.Dt;
            _accumulator += Math.Min(frameSeconds, 0.25f);
            int steps = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Waiting = false;
            while (_accumulator >= dt && steps < 6 && !match.Over)
            {
                if (!Lock.CanStep) { Waiting = true; break; }
                foreach (var c in Lock.TakeCommands())
                    if (!match.Apply(c) && c.Team == PlayerTeam) Notify(RefusalText(c));
                match.Step();
                ReadEvents();
                if (_recorder != null) _recorder.AfterStep(); else match.Events.Clear();
                if (match.Events.Count < _eventCursor) _eventCursor = 0;
                Lock.AfterStep();
                _accumulator -= dt;
                steps++;
                Version++;
                if (watch.ElapsedMilliseconds > 40) break;
            }
            if (_accumulator > dt * 6) _accumulator = dt * 6;
            Alpha = Waiting ? 1f : Math.Clamp(_accumulator / dt, 0f, 1f);
            if (steps > 0) DetectAttacks();
        }

        void ApplyPending()
        {
            while (_pending.Count > 0)
            {
                var c = _pending.Dequeue();
                if (!Match.Apply(c) && c.Team == PlayerTeam) Notify(RefusalText(c));
                Version++;
            }
        }

        void ReadEvents()
        {
            var ev = Match.Events;
            for (int i = _eventCursor; i < ev.Count; i++)
            {
                var e = ev[i];
                var p = e.Payload;
                switch (e.Kind)
                {
                    case ReplayEventKind.BuildingCompleted:
                        if (p[2] == PlayerTeam) { AddLog(Cap(GameRules.BuildingName((BuildingKind)p[3])) + " completato.", new Color(190, 230, 190, 255)); Audio.Play(Sfx.Complete, 0.8f); }
                        break;
                    case ReplayEventKind.BuildingDestroyed:
                        if (p[2] == PlayerTeam && p[4] != PlayerTeam) AddLog(Cap(GameRules.BuildingName((BuildingKind)p[3])) + " distrutto dal nemico!", new Color(255, 140, 115, 255));
                        else if (p[2] < Match.N && !Friendly(Match, p[2]))
                        {
                            if ((BuildingKind)p[3] == BuildingKind.Municipio) AddLog("Municipio di " + PlayerName(Match, p[2]) + " distrutto: è fuori dalla partita!", new Color(255, 230, 128, 255));
                            else if (!Match.TeamGame || !Match.Teams[p[2]].Eliminated) AddLog(Cap(GameRules.BuildingName((BuildingKind)p[3])) + " nemico distrutto.", new Color(255, 230, 128, 255));
                        }
                        else if (p[2] < Match.N && p[2] != PlayerTeam && (BuildingKind)p[3] == BuildingKind.Municipio) AddLog("L'alleato " + PlayerName(Match, p[2]) + " ha perso il Municipio!", new Color(255, 140, 115, 255));
                        break;
                    case ReplayEventKind.RegimentRaised:
                        // Ogni soldato addestrato è un'unità a sé: niente riga nel registro per ciascuno, solo il suono (limitato)
                        if (p[2] == PlayerTeam) Audio.Play(Sfx.Regiment, 0.5f, 1f, 0.5f, 1.0);
                        break;
                    case ReplayEventKind.RegimentDestroyed:
                        // Con i soldati singoli (e le fusioni dell'IA, che svuotano i reggimenti uniti) una riga per ogni caduto riempiva il
                        // registro di «reggimento annientato» anche senza combattimenti: le perdite si vedono nei conteggi e nelle statistiche.
                        break;
                    case ReplayEventKind.TierReached:
                        if (p[0] == PlayerTeam) { AddLog("Municipio evoluto: " + GameRules.TierName(p[1]) + ".", new Color(255, 230, 128, 255)); Audio.Play(Sfx.Victory, 0.6f); }
                        else if (p[0] < Match.N && !Friendly(Match, p[0])) AddLog((Match.TeamGame ? PlayerName(Match, p[0]) + " ha raggiunto " : "Il nemico ha raggiunto ") + GameRules.TierName(p[1]) + ".", new Color(255, 190, 128, 255));
                        break;
                    case ReplayEventKind.ExtractorUpgraded:
                        if (p[2] == PlayerTeam)
                        {
                            var ub = Match.Buildings.Find(x => x.Id == (p[0] | (p[1] << 8)));
                            if (ub != null && ub.Kind == BuildingKind.Muro) AddLog("Muro migliorato: " + GameRules.WallLevelName(p[3]) + ".", new Color(190, 230, 190, 255));
                            else AddLog("Estrattore migliorato al livello " + p[3] + ".", new Color(190, 230, 190, 255));
                        }
                        break;
                    case ReplayEventKind.UpgradeResearched:
                        if (p[0] == PlayerTeam) AddLog(Cap(GameRules.UpgradeName(p[1])) + " " + p[2] + " completato.", new Color(190, 230, 190, 255));
                        break;
                }
            }
            _eventCursor = ev.Count;
        }

        static string Cap(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        static string RefusalText(GameCommand c)
        {
            switch (c.Type)
            {
                case CommandType.Build: return "Impossibile costruire qui (terreno, distanza, risorse, tier o nessun lavoratore).";
                case CommandType.TrainWorker: return "Lavoratore non addestrabile (cibo insufficiente o coda piena).";
                case CommandType.Train: return "Addestramento non possibile (risorse o tier).";
                case CommandType.UpgradeTier: return "Evoluzione del Municipio non possibile.";
                case CommandType.Research:
                case CommandType.ResearchTech: return "Ricerca non possibile.";
                case CommandType.UpgradeExtractor: return "Miglioramento non possibile.";
                case CommandType.Trade: return "Scambio non possibile.";
                case CommandType.Group: return "Unità insufficienti per formare il reggimento.";
                case CommandType.Merge: return "Unione non possibile: stessa classe e vicini.";
                case CommandType.Demolish: return "Non si può demolire.";
                default: return "Ordine non eseguibile.";
            }
        }

        public void AddLog(string text, Color color)
        {
            Log.Add(new LogEntry { Time = Match != null ? Match.Time : 0f, Text = text, Color = color });
            if (Log.Count > 200) Log.RemoveRange(0, Log.Count - 200);
        }

        // ───────────── Replay ─────────────

        void OpenReplay(SimSettings settings)
        {
            ReplayPath = "";
            ReplayError = "";
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vexillum", "Replay");
                Directory.CreateDirectory(dir);
                string name = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + settings.MapId + ReplayFormat.FileExtension;
                ReplayPath = Path.Combine(dir, name);
                _replayStream = File.Create(ReplayPath);
                var teams = new ReplayTeamInfo[Match.N];
                for (int t = 0; t < Match.N; t++)
                {
                    bool hu = settings.HumanOf(t);
                    teams[t] = new ReplayTeamInfo { Name = hu ? (t == 0 ? "Giocatore" : "Giocatore " + (t + 1)) : "IA " + settings.LevelOf(t), CivId = settings.CivOf(t), Color = Hex(ColorOf(t)), IsAI = !hu };
                }
                _recorder = new MatchRecorder(Match, _replayStream, teams, settings.BattleMode ? "battaglia" : (Match.TeamGame ? (Match.N / 2) + "v" + (Match.N / 2) : "partita"), DateTime.UtcNow);
            }
            catch (Exception e)
            {
                ReplayError = e.Message;
                _recorder = null;
                _replayStream?.Dispose();
                _replayStream = null;
            }
        }

        public void CloseReplay()
        {
            try
            {
                if (_recorder != null && Match != null)
                    _recorder.Finish(Match.Winner, Match.Time, Match.Over ? Match.EndReason : "interrotta");
                _recorder?.Dispose();
            }
            catch (Exception e) { ReplayError = e.Message; }
            _recorder = null;
            _replayStream?.Dispose();
            _replayStream = null;
        }

        static string Hex(Color c) { return "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2"); }
    }
}
