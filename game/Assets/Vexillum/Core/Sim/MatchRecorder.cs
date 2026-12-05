using System;
using System.IO;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Registra una partita del simulatore in un file replay: un'istantanea ogni <c>interval</c> secondi di gioco e tutti gli
    /// eventi. Lo usano lo strumento a riga di comando e il gioco Unity, così i due file hanno lo stesso contenuto.
    /// Chiamare <see cref="AfterStep"/> dopo ogni <see cref="SimMatch.Step"/> e <see cref="Finish"/> alla fine.
    /// </summary>
    public sealed class MatchRecorder : IDisposable
    {
        readonly SimMatch _match;
        readonly ReplayWriter _writer;
        readonly ReplayFrame _frame = new ReplayFrame();
        readonly float _interval;
        float _nextSample;
        bool _finished;

        public MatchRecorder(SimMatch match, Stream output, ReplayTeamInfo[] teams, string mode, DateTime startedUtc, float interval = GameRules.ReplaySampleInterval)
        {
            if (!match.Settings.RecordEvents) throw new InvalidOperationException("SimSettings.RecordEvents deve essere attivo prima di creare la partita.");
            _match = match;
            _interval = interval;
            string header = ReplayHeader.Build(match.Map, teams, mode, startedUtc, interval);
            _writer = new ReplayWriter(output, header, GameRules.ReplaySegmentSeconds, ownsStream: false);
        }

        public int FramesWritten { get { return _writer.FramesWritten; } }
        public int SegmentsWritten { get { return _writer.SegmentsWritten; } }
        public long BytesWritten { get { return _writer.BytesWritten; } }

        /// <summary>Scrive un'istantanea se è passato l'intervallo; gli eventi accumulati vanno sempre nel file.</summary>
        public void AfterStep()
        {
            if (_finished) return;
            if (_match.Time >= _nextSample) Sample();
        }

        void Sample()
        {
            Drain();
            _match.FillFrame(_frame);
            _writer.WriteFrame(_frame);
            _nextSample += _interval;
            while (_nextSample <= _match.Time) _nextSample += _interval;
        }

        void Drain()
        {
            foreach (var e in _match.Events) _writer.AddEvent(e);
            _match.Events.Clear();
        }

        /// <summary>Ultima istantanea ed esito. <paramref name="winner"/> -1 = pareggio o partita interrotta.</summary>
        public void Finish(int winner, float time, string reason)
        {
            if (_finished) return;
            Drain();
            _match.FillFrame(_frame);
            _writer.WriteFrame(_frame);
            _writer.Finish(ReplayHeader.BuildResult(winner, time, reason));
            _finished = true;
        }

        public void Dispose()
        {
            if (!_finished) Finish(_match.Winner, _match.Time, _match.Over ? _match.EndReason : "interrotta");
            _writer.Dispose();
        }
    }
}
