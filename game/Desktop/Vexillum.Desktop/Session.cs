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
        public static bool Human(SimMatch m) { return PlayerTeam == 0 ? m.Settings.HumanA : m.Settings.HumanB; }
        public static readonly float[] Speeds = { 0.5f, 1f, 2f, 4f, 8f };
        public static readonly Color[] TeamColors = { new Color(64, 122, 224, 255), new Color(217, 71, 59, 255) };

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
            };
            Match = new SimMatch(settings);
            if (net != null) { _net = net; Lock = new Lockstep(net.Peer, net.LocalTeam, Match); }
            _pending.Clear();
            _accumulator = 0f;
            _eventCursor = 0;
            _endLogged = false;
            Log.Clear();
            Notices.Clear();
            Paused = false;
            Speed = 1f;
            Version++;
            if (net != null) AddLog("Partita online su " + Match.Map.Name + ": " + Match.Teams[0].Civ.Name + " contro " + Match.Teams[1].Civ.Name + ". Sei la squadra " + (PlayerTeam == 0 ? "blu" : "rossa") + ".", Color.White);
            else AddLog("Partita su " + Match.Map.Name + ": " + Match.Teams[0].Civ.Name + " contro " + Match.Teams[1].Civ.Name + " (IA " + config.EnemyLevel + ")", Color.White);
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
                    string who = match.Winner < 0 ? "Pareggio" : match.Winner == PlayerTeam ? "Vittoria" : "Sconfitta";
                    AddLog(who + ": " + match.EndReason, match.Winner == PlayerTeam ? new Color(255, 230, 100, 255) : new Color(255, 130, 100, 255));
                    CloseReplay();
                }
                return;
            }
            if (Paused || Blocked) { Alpha = 1f; return; }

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
                    string who = match.Winner < 0 ? "Pareggio" : match.Winner == PlayerTeam ? "Vittoria" : "Sconfitta";
                    AddLog(who + ": " + match.EndReason, match.Winner == PlayerTeam ? new Color(255, 230, 100, 255) : new Color(255, 130, 100, 255));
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
                        if (p[2] == PlayerTeam) AddLog(Cap(GameRules.BuildingName((BuildingKind)p[3])) + " completato.", new Color(190, 230, 190, 255));
                        break;
                    case ReplayEventKind.BuildingDestroyed:
                        if (p[2] == PlayerTeam && p[4] != PlayerTeam) AddLog(Cap(GameRules.BuildingName((BuildingKind)p[3])) + " distrutto dal nemico!", new Color(255, 140, 115, 255));
                        else if (p[2] != PlayerTeam) AddLog(Cap(GameRules.BuildingName((BuildingKind)p[3])) + " nemico distrutto.", new Color(255, 230, 128, 255));
                        break;
                    case ReplayEventKind.RegimentRaised:
                        if (p[2] == PlayerTeam) AddLog("Nuovo reggimento: " + Match.Teams[PlayerTeam].Civ.UnitName((UnitClass)p[3]) + ".", new Color(190, 215, 255, 255));
                        break;
                    case ReplayEventKind.RegimentDestroyed:
                        if (p[2] == PlayerTeam) AddLog("Un reggimento è stato annientato.", new Color(255, 140, 115, 255));
                        else AddLog("Reggimento nemico annientato.", new Color(255, 230, 128, 255));
                        break;
                    case ReplayEventKind.TierReached:
                        if (p[0] == PlayerTeam) AddLog("Municipio evoluto: " + GameRules.TierName(p[1]) + ".", new Color(255, 230, 128, 255));
                        else AddLog("Il nemico ha raggiunto " + GameRules.TierName(p[1]) + ".", new Color(255, 190, 128, 255));
                        break;
                    case ReplayEventKind.ExtractorUpgraded:
                        if (p[2] == PlayerTeam) AddLog("Estrattore migliorato al livello " + p[3] + ".", new Color(190, 230, 190, 255));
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
                case CommandType.Build: return "Impossibile costruire qui (terreno, distanza, risorse, tier o truppe vicine).";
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
                var teams = new[]
                {
                    new ReplayTeamInfo { Name = settings.HumanA ? "Giocatore" : "IA " + settings.LevelA, CivId = settings.CivA, Color = Hex(TeamColors[0]), IsAI = !settings.HumanA },
                    new ReplayTeamInfo { Name = settings.HumanB ? "Giocatore 2" : "IA " + settings.LevelB, CivId = settings.CivB, Color = Hex(TeamColors[1]), IsAI = !settings.HumanB },
                };
                _recorder = new MatchRecorder(Match, _replayStream, teams, settings.BattleMode ? "battaglia" : "partita", DateTime.UtcNow);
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
