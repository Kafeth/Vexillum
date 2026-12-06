using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Vexillum.Core.Replay
{
    /// <summary>
    /// Avvolge <see cref="ReplayWriter"/> su un thread dedicato: il gioco consegna copie dei frame
    /// e la compressione non blocca il thread principale. Tutti i metodi pubblici sono thread-safe.
    /// </summary>
    public sealed class AsyncReplayWriter : IDisposable
    {
        readonly ReplayWriter _writer;
        readonly Thread _thread;
        readonly Queue<Action> _work = new Queue<Action>();
        readonly Stack<ReplayFrame> _pool = new Stack<ReplayFrame>();
        readonly object _lock = new object();
        bool _closing;
        Exception _error;

        /// <summary>Errore avvenuto sul thread di scrittura (null se nessuno).</summary>
        public Exception Error { get { lock (_lock) return _error; } }

        public AsyncReplayWriter(Stream output, string headerJson, float segmentSeconds)
        {
            _writer = new ReplayWriter(output, headerJson, segmentSeconds, ownsStream: true);
            _thread = new Thread(Loop) { IsBackground = true, Name = "Vexillum replay" };
            _thread.Start();
        }

        /// <summary>Restituisce un frame vuoto da riempire e poi passare a <see cref="Submit"/>.</summary>
        public ReplayFrame RentFrame()
        {
            lock (_lock)
            {
                var f = _pool.Count > 0 ? _pool.Pop() : new ReplayFrame();
                f.Clear();
                return f;
            }
        }

        public void Submit(ReplayFrame frame)
        {
            Enqueue(() =>
            {
                _writer.WriteFrame(frame);
                lock (_lock) _pool.Push(frame);
            });
        }

        public void AddEvent(ReplayEvent e)
        {
            Enqueue(() => _writer.AddEvent(e));
        }

        /// <summary>Scrive il risultato, svuota la coda e chiude il file (attende il thread).</summary>
        public void Finish(string resultJson)
        {
            Enqueue(() => _writer.Finish(resultJson));
            Close();
        }

        public void Dispose()
        {
            Close();
        }

        void Close()
        {
            lock (_lock)
            {
                if (_closing) return;
                _closing = true;
                Monitor.PulseAll(_lock);
            }
            _thread.Join();
            _writer.Dispose();
        }

        void Enqueue(Action a)
        {
            lock (_lock)
            {
                if (_closing) return;
                _work.Enqueue(a);
                Monitor.PulseAll(_lock);
            }
        }

        void Loop()
        {
            while (true)
            {
                Action a;
                lock (_lock)
                {
                    while (_work.Count == 0 && !_closing) Monitor.Wait(_lock);
                    if (_work.Count == 0 && _closing) return;
                    a = _work.Dequeue();
                }
                try
                {
                    a();
                }
                catch (Exception ex)
                {
                    lock (_lock)
                    {
                        if (_error == null) _error = ex;
                    }
                }
            }
        }
    }
}
