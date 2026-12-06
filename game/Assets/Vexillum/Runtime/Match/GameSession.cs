using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Replay;
using Vexillum.Core.Sim;

namespace Vexillum.Runtime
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
    }

    /// <summary>
    /// Partita in corso: possiede il <see cref="SimMatch"/> del nucleo (la stessa simulazione dello strumento a riga di comando),
    /// lo fa avanzare a passo fisso <see cref="SimSettings.Dt"/> secondo la velocità scelta e applica gli ordini del giocatore
    /// tra un passo e l'altro. La presentazione legge lo stato del simulatore e non lo modifica mai.
    /// </summary>
    [DefaultExecutionOrder(0)]
    public sealed class GameSession : MonoBehaviour
    {
        public static GameSession Instance { get; private set; }
        public static SimMatch Match { get { return Instance != null ? Instance._match : null; } }
        public static bool Running { get { return Instance != null && Instance._match != null; } }

        /// <summary>Squadra del giocatore (0).</summary>
        public const int PlayerTeam = 0;
        public static readonly float[] Speeds = { 0.5f, 1f, 2f, 4f, 8f };

        public static readonly Color[] TeamColors =
        {
            new Color(0.25f, 0.48f, 0.88f),
            new Color(0.85f, 0.28f, 0.23f),
        };

        public MatchConfig Config { get; private set; }
        public float Speed = 1f;
        public bool Paused;
        /// <summary>Tempo reale da interpolare tra l'ultimo passo e il prossimo (0..1).</summary>
        public float Alpha { get; private set; }
        public string ReplayPath { get; private set; } = "";
        public string ReplayError { get; private set; } = "";
        /// <summary>Contatore dei passi di simulazione: la presentazione lo usa per sapere se lo stato è cambiato.</summary>
        public long Version { get; private set; }

        public readonly List<LogEntry> Log = new List<LogEntry>();
        public struct LogEntry { public float Time; public string Text; public Color Color; }

        SimMatch _match;
        MatchRecorder _recorder;
        FileStream _replayStream;
        readonly Queue<GameCommand> _pending = new Queue<GameCommand>();
        float _accumulator;
        int _eventCursor;
        bool _endLogged;

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            CloseReplay();
            if (Instance == this) Instance = null;
        }

        void OnApplicationQuit() { CloseReplay(); }

        public void StartMatch(MatchConfig config)
        {
            CloseReplay();
            Config = config;
            var settings = new SimSettings
            {
                Seed = config.Seed,
                MapId = config.MapId,
                CivA = config.PlayerCiv,
                CivB = config.EnemyCiv,
                LevelA = AiLevel.Media,
                LevelB = config.EnemyLevel,
                BattleMode = config.BattleMode,
                HumanA = config.HumanPlays,
                RecordEvents = true,
            };
            _match = new SimMatch(settings);
            _pending.Clear();
            _accumulator = 0f;
            _eventCursor = 0;
            _endLogged = false;
            Log.Clear();
            Paused = false;
            Speed = 1f;
            Version++;
            AddLog("Partita su " + _match.Map.Name + ": " + _match.Teams[0].Civ.Name + " contro " + _match.Teams[1].Civ.Name + " (IA " + config.EnemyLevel + ")", Color.white);
            if (config.RecordReplay) OpenReplay(settings);
        }

        public void EndMatch()
        {
            CloseReplay();
            _match = null;
            _pending.Clear();
            Version++;
        }

        /// <summary>Accoda un ordine: viene applicato prima del prossimo passo di simulazione (anche in pausa).</summary>
        public static void Issue(GameCommand c)
        {
            if (Instance == null || Instance._match == null) return;
            Instance._pending.Enqueue(c);
        }

        void Update()
        {
            if (_match == null) return;
            ApplyPending();
            if (_match.Over)
            {
                Alpha = 1f;
                if (!_endLogged)
                {
                    _endLogged = true;
                    string who = _match.Winner < 0 ? "Pareggio" : _match.Winner == PlayerTeam ? "Vittoria" : "Sconfitta";
                    AddLog(who + ": " + _match.EndReason, _match.Winner == PlayerTeam ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.5f, 0.4f));
                    CloseReplay();
                }
                return;
            }
            if (Paused || Hud.MenuOpen) { Alpha = 1f; return; }

            float dt = _match.Settings.Dt;
            _accumulator += Mathf.Min(Time.unscaledDeltaTime, 0.25f) * Speed;
            // Tetto di passi per fotogramma: a velocità alte su macchine lente il gioco rallenta invece di bloccarsi.
            int maxSteps = Mathf.Max(4, Mathf.CeilToInt(Speed * 3f));
            int steps = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (_accumulator >= dt && steps < maxSteps && !_match.Over)
            {
                _match.Step();
                ReadEvents();
                if (_recorder != null) _recorder.AfterStep();
                else _match.Events.Clear();
                if (_match.Events.Count < _eventCursor) _eventCursor = 0;
                _accumulator -= dt;
                steps++;
                Version++;
                if (watch.ElapsedMilliseconds > 40) break;
            }
            if (_accumulator > dt * maxSteps) _accumulator = dt * maxSteps;
            Alpha = Mathf.Clamp01(_accumulator / dt);
        }

        void ApplyPending()
        {
            while (_pending.Count > 0)
            {
                var c = _pending.Dequeue();
                if (!_match.Apply(c) && c.Team == PlayerTeam) Hud.Notify(RefusalText(c));
                Version++;
            }
        }

        /// <summary>
        /// Eventi del simulatore da mostrare nel registro (completamenti, perdite, tier). Si leggono prima che il registratore
        /// del replay li svuoti; <see cref="_eventCursor"/> ricorda fin dove sono stati letti.
        /// </summary>
        void ReadEvents()
        {
            var ev = _match.Events;
            for (int i = _eventCursor; i < ev.Count; i++)
            {
                var e = ev[i];
                var p = e.Payload;
                switch (e.Kind)
                {
                    case ReplayEventKind.BuildingCompleted:
                        if (p[2] == PlayerTeam) AddLog(GameRules.BuildingName((BuildingKind)p[3]) + " completato.", new Color(0.75f, 0.9f, 0.75f));
                        break;
                    case ReplayEventKind.BuildingDestroyed:
                        if (p[2] == PlayerTeam && p[4] != PlayerTeam) AddLog(GameRules.BuildingName((BuildingKind)p[3]) + " distrutto dal nemico!", new Color(1f, 0.55f, 0.45f));
                        else if (p[2] != PlayerTeam) AddLog(GameRules.BuildingName((BuildingKind)p[3]) + " nemico distrutto.", new Color(1f, 0.9f, 0.5f));
                        break;
                    case ReplayEventKind.RegimentRaised:
                        if (p[2] == PlayerTeam) AddLog("Nuovo reggimento: " + _match.Teams[PlayerTeam].Civ.UnitName((UnitClass)p[3]) + ".", new Color(0.75f, 0.85f, 1f));
                        break;
                    case ReplayEventKind.RegimentDestroyed:
                        if (p[2] == PlayerTeam) AddLog("Un reggimento è stato annientato.", new Color(1f, 0.55f, 0.45f));
                        else AddLog("Reggimento nemico annientato.", new Color(1f, 0.9f, 0.5f));
                        break;
                    case ReplayEventKind.TierReached:
                        if (p[0] == PlayerTeam) AddLog("Municipio evoluto: " + GameRules.TierName(p[1]) + ".", new Color(1f, 0.9f, 0.5f));
                        else AddLog("Il nemico ha raggiunto " + GameRules.TierName(p[1]) + ".", new Color(1f, 0.75f, 0.5f));
                        break;
                    case ReplayEventKind.ExtractorUpgraded:
                        if (p[2] == PlayerTeam) AddLog("Estrattore migliorato al livello " + p[3] + ".", new Color(0.75f, 0.9f, 0.75f));
                        break;
                    case ReplayEventKind.UpgradeResearched:
                        if (p[0] == PlayerTeam) AddLog(GameRules.UpgradeName(p[1]) + " " + p[2] + " completato.", new Color(0.75f, 0.9f, 0.75f));
                        break;
                }
            }
            _eventCursor = ev.Count;
        }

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
            Log.Add(new LogEntry { Time = _match != null ? _match.Time : 0f, Text = text, Color = color });
            if (Log.Count > 200) Log.RemoveRange(0, Log.Count - 200);
        }

        // ───────────── Replay ─────────────

        void OpenReplay(SimSettings settings)
        {
            ReplayPath = "";
            ReplayError = "";
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "Replay");
                Directory.CreateDirectory(dir);
                string name = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + settings.MapId + ReplayFormat.FileExtension;
                ReplayPath = Path.Combine(dir, name);
                _replayStream = File.Create(ReplayPath);
                var teams = new[]
                {
                    new ReplayTeamInfo { Name = settings.HumanA ? "Giocatore" : "IA " + settings.LevelA, CivId = settings.CivA, Color = Hex(TeamColors[0]), IsAI = !settings.HumanA },
                    new ReplayTeamInfo { Name = "IA " + settings.LevelB, CivId = settings.CivB, Color = Hex(TeamColors[1]), IsAI = true },
                };
                _recorder = new MatchRecorder(_match, _replayStream, teams, settings.BattleMode ? "battaglia" : "partita", DateTime.UtcNow);
            }
            catch (Exception e)
            {
                ReplayError = e.Message;
                _recorder = null;
                _replayStream?.Dispose();
                _replayStream = null;
            }
        }

        void CloseReplay()
        {
            try
            {
                if (_recorder != null && _match != null)
                    _recorder.Finish(_match.Winner, _match.Time, _match.Over ? _match.EndReason : "interrotta");
                _recorder?.Dispose();
            }
            catch (Exception e) { ReplayError = e.Message; }
            _recorder = null;
            _replayStream?.Dispose();
            _replayStream = null;
        }

        static string Hex(Color c)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant();
        }
    }
}
