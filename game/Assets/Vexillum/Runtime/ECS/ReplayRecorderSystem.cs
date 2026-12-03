using System;
using System.IO;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Registra la partita nel formato .vxr (docs/REPLAY_FORMAT.md) e smista gli eventi di gioco
    /// verso il registro dell'interfaccia. La compressione avviene su un thread separato.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(AISystem))]
    public partial class ReplayRecorderSystem : SystemBase
    {
        static ReplayRecorderSystem _active;

        AsyncReplayWriter _writer;
        bool _pendingBegin;
        bool _finished;
        float _nextSample;
        EntityQuery _stateQuery, _regionQuery, _teamQuery, _regimentQuery, _soldierQuery;

        public static string ReplayDirectory
        {
            get { return Path.Combine(Application.persistentDataPath, "Replays"); }
        }

        /// <summary>Chiamato dal setup della partita: la registrazione parte al primo aggiornamento.</summary>
        public static void BeginNew()
        {
            if (_active != null)
            {
                _active._pendingBegin = true;
                _active._finished = false;
                _active._nextSample = 0f;
            }
        }

        /// <summary>Chiude l'eventuale registrazione in corso (partita interrotta).</summary>
        public static void StopActive(string reason)
        {
            if (_active != null) _active.Stop(reason);
        }

        protected override void OnCreate()
        {
            _active = this;
            _stateQuery = GetEntityQuery(ComponentType.ReadOnly<GameState>());
            _regionQuery = GetEntityQuery(ComponentType.ReadOnly<RegionData>());
            _teamQuery = GetEntityQuery(ComponentType.ReadOnly<TeamData>());
            _regimentQuery = GetEntityQuery(ComponentType.ReadOnly<Regiment>());
            _soldierQuery = GetEntityQuery(ComponentType.ReadOnly<Soldier>(), ComponentType.ReadOnly<SoldierMotion>(), ComponentType.ReadOnly<SoldierCombat>());
            RequireForUpdate<GameState>();
        }

        protected override void OnDestroy()
        {
            Stop("applicazione chiusa");
            if (_active == this) _active = null;
        }

        protected override void OnUpdate()
        {
            if (MatchContext.Map == null) return;
            var gs = _stateQuery.GetSingleton<GameState>();

            if (_pendingBegin)
            {
                _pendingBegin = false;
                Begin();
            }

            // Eventi: al replay e al registro dell'interfaccia
            var stateEntity = _stateQuery.GetSingletonEntity();
            var buffer = EntityManager.GetBuffer<GameEvent>(stateEntity);
            if (buffer.Length > 0)
            {
                var copy = buffer.ToNativeArray(Allocator.Temp);
                buffer.Clear();
                foreach (var e in copy)
                {
                    if (_writer != null) _writer.AddEvent(ToReplay(e));
                    Log(e);
                }
            }

            if (_writer == null) return;
            if (_writer.Error != null && string.IsNullOrEmpty(MatchContext.ReplayError))
                MatchContext.ReplayError = _writer.Error.Message;

            if (gs.Time >= _nextSample)
            {
                Sample(gs.Time);
                _nextSample = math.max(_nextSample + GameRules.ReplaySampleInterval, gs.Time);
            }

            if (gs.Winner != ReplayFormat.NoTeam || MatchContext.Over)
            {
                Sample(gs.Time);
                int winner = gs.Winner == ReplayFormat.NoTeam ? -1 : gs.Winner;
                Finish(ReplayHeader.BuildResult(winner, gs.Time, MatchContext.EndReason));
            }
        }

        void Begin()
        {
            Stop("nuova registrazione");
            _finished = false;
            try
            {
                Directory.CreateDirectory(ReplayDirectory);
                string mode = MatchContext.BattleMode ? "battaglia" : "partita";
                string name = "vexillum_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + mode + ReplayFormat.FileExtension;
                string path = Path.Combine(ReplayDirectory, name);
                string header = ReplayHeader.Build(MatchContext.Map, MatchContext.Teams, mode, DateTime.UtcNow);
                _writer = new AsyncReplayWriter(File.Create(path), header, GameRules.ReplaySegmentSeconds);
                MatchContext.ReplayPath = path;
                _nextSample = 0f;
            }
            catch (Exception ex)
            {
                _writer = null;
                MatchContext.ReplayError = ex.Message;
                Debug.LogWarning("Vexillum: impossibile creare il replay: " + ex.Message);
            }
        }

        void Stop(string reason)
        {
            if (_writer == null) return;
            float time = 0f;
            if (_stateQuery.CalculateEntityCount() == 1) time = _stateQuery.GetSingleton<GameState>().Time;
            Finish(ReplayHeader.BuildResult(-1, time, reason));
        }

        void Finish(string resultJson)
        {
            if (_writer == null || _finished) return;
            _finished = true;
            try
            {
                _writer.Finish(resultJson);
            }
            catch (Exception ex)
            {
                MatchContext.ReplayError = ex.Message;
            }
            _writer = null;
        }

        void Sample(float time)
        {
            CompleteDependency();
            var frame = _writer.RentFrame();
            frame.Time = time;

            var regions = _regionQuery.ToComponentDataArray<RegionData>(Allocator.Temp);
            var ordered = new RegionData[regions.Length];
            foreach (var r in regions) if (r.Id >= 0 && r.Id < ordered.Length) ordered[r.Id] = r;
            foreach (var r in ordered)
            {
                frame.Regions.Add(new RegionSample
                {
                    Owner = r.Owner, CapturingTeam = r.CapturingTeam,
                    Progress = ReplayFormat.ToUnit(r.Progress, 1f), Flags = RegionSample.MakeFlags(r.Connected, r.Farms, r.FarmBuildLeft > 0f),
                });
            }

            var teams = _teamQuery.ToComponentDataArray<TeamData>(Allocator.Temp);
            var teamOrdered = new TeamData[teams.Length];
            foreach (var t in teams) if (t.Team < teamOrdered.Length) teamOrdered[t.Team] = t;
            foreach (var t in teamOrdered)
                frame.Teams.Add(new TeamSample { Food = t.Food, Wood = t.Wood, Gold = t.Gold, Flags = TeamSample.MakeFlags(t.Eliminated, t.Tier, t.TierTimeLeft > 0f) });

            var regs = _regimentQuery.ToComponentDataArray<Regiment>(Allocator.Temp);
            foreach (var r in regs)
            {
                if (r.Alive <= 0) continue;
                frame.Regiments.Add(new RegimentSample
                {
                    Id = r.Id, Team = r.Team, UnitClass = (byte)r.Class, Mode = (byte)r.Mode,
                    Morale = ReplayFormat.ToUnit(r.Morale, 100f),
                    Soldiers = (ushort)math.min(r.Alive, 65535), MaxSoldiers = (ushort)math.min(r.MaxSoldiers, 65535),
                    X = ReplayFormat.ToCoord(r.Centroid.x), Z = ReplayFormat.ToCoord(r.Centroid.y),
                    Facing = ReplayFormat.ToAngle(Formation.HeadingOf(r.Facing)),
                    TargetX = ReplayFormat.ToCoord(r.Anchor.x), TargetZ = ReplayFormat.ToCoord(r.Anchor.y),
                });
            }

            var soldiers = _soldierQuery.ToComponentDataArray<Soldier>(Allocator.Temp);
            var motions = _soldierQuery.ToComponentDataArray<SoldierMotion>(Allocator.Temp);
            var combats = _soldierQuery.ToComponentDataArray<SoldierCombat>(Allocator.Temp);
            for (int i = 0; i < soldiers.Length; i++)
            {
                if (combats[i].Health <= 0f) continue;
                frame.Soldiers.Add(new SoldierSample
                {
                    Id = soldiers[i].Id,
                    X = ReplayFormat.ToCoord(motions[i].Position.x), Z = ReplayFormat.ToCoord(motions[i].Position.y),
                    Regiment = soldiers[i].RegimentId,
                    Health = ReplayFormat.ToUnit(combats[i].Health, combats[i].MaxHealth),
                });
            }
            _writer.Submit(frame);
        }

        static ReplayEvent ToReplay(GameEvent e)
        {
            switch (e.Kind)
            {
                case ReplayEventKind.RegionCaptured: return ReplayEvent.RegionCaptured(e.Time, e.Region, e.Team, e.Other);
                case ReplayEventKind.RegimentRaised: return ReplayEvent.RegimentRaised(e.Time, e.Regiment, e.Team, e.UnitClass, e.Count);
                case ReplayEventKind.RegimentDestroyed: return ReplayEvent.RegimentDestroyed(e.Time, e.Regiment, e.Team);
                case ReplayEventKind.RegimentRouted: return ReplayEvent.RegimentRouted(e.Time, e.Regiment);
                case ReplayEventKind.RegimentRallied: return ReplayEvent.RegimentRallied(e.Time, e.Regiment);
                case ReplayEventKind.Volley: return ReplayEvent.Volley(e.Time, e.Regiment, e.X, e.Z, e.Count);
                case ReplayEventKind.MatchEnded: return ReplayEvent.MatchEnded(e.Time, e.Team);
                case ReplayEventKind.TierReached: return ReplayEvent.TierReached(e.Time, e.Team, (byte)e.Count);
                case ReplayEventKind.FarmBuilt: return ReplayEvent.FarmBuilt(e.Time, e.Region, e.Team, (byte)math.min(255, (int)e.Count));
                default: return ReplayEvent.Message(e.Time, e.Kind.ToString());
            }
        }

        static void Log(GameEvent e)
        {
            var map = MatchContext.Map;
            switch (e.Kind)
            {
                case ReplayEventKind.RegionCaptured:
                {
                    string name = e.Region < map.Regions.Length ? map.Regions[e.Region].Name : "Regione";
                    MatchContext.AddLog(e.Time, name + " conquistata da " + MatchContext.TeamName(e.Team), MatchContext.TeamColor(e.Team));
                    break;
                }
                case ReplayEventKind.RegimentRaised:
                    if (e.Time > 0.5f)
                        MatchContext.AddLog(e.Time, MatchContext.RegimentName(e.Regiment) + ": reclutati (" + MatchContext.TeamName(e.Team) + ")", MatchContext.TeamColor(e.Team));
                    break;
                case ReplayEventKind.RegimentDestroyed:
                    MatchContext.AddLog(e.Time, MatchContext.RegimentName(e.Regiment) + ": annientati", MatchContext.TeamColor(e.Team));
                    break;
                case ReplayEventKind.RegimentRouted:
                    MatchContext.AddLog(e.Time, MatchContext.RegimentName(e.Regiment) + ": in rotta!", MatchContext.TeamColor(e.Team));
                    break;
                case ReplayEventKind.RegimentRallied:
                    MatchContext.AddLog(e.Time, MatchContext.RegimentName(e.Regiment) + ": si riorganizzano", MatchContext.TeamColor(e.Team));
                    break;
                case ReplayEventKind.TierReached:
                    MatchContext.AddLog(e.Time, MatchContext.TeamName(e.Team) + ": municipio al tier " + e.Count + " (" + GameRules.TierName(e.Count) + ")", MatchContext.TeamColor(e.Team));
                    break;
                case ReplayEventKind.FarmBuilt:
                    if (e.Team == MatchContext.PlayerTeam)
                    {
                        string rn = e.Region < map.Regions.Length ? map.Regions[e.Region].Name : "regione";
                        MatchContext.AddLog(e.Time, "Fattoria pronta a " + rn + " (" + e.Count + ")", MatchContext.TeamColor(e.Team));
                    }
                    break;
                case ReplayEventKind.MatchEnded:
                    MatchContext.AddLog(e.Time, e.Team == ReplayFormat.NoTeam ? "Partita finita: pareggio" : "Vittoria: " + MatchContext.TeamName(e.Team), Color.white);
                    break;
            }
        }
    }
}
