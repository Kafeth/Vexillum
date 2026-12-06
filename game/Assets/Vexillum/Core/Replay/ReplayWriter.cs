using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Vexillum.Core.Replay
{
    /// <summary>
    /// Scrive un replay in streaming. Ogni segmento (circa <c>segmentSeconds</c> di partita) è compresso
    /// indipendentemente e scritto appena chiuso: se il gioco si interrompe, il file resta leggibile
    /// fino all'ultimo segmento completo.
    /// </summary>
    public sealed class ReplayWriter : IDisposable
    {
        readonly Stream _out;
        readonly BinaryWriter _outW;
        readonly float _segmentSeconds;
        readonly bool _ownsStream;

        readonly MemoryStream _seg = new MemoryStream(1 << 20);
        readonly BinaryWriter _segW;
        readonly MemoryStream _rec = new MemoryStream(1 << 18);
        readonly BinaryWriter _recW;

        bool _segOpen;
        float _segStart, _segEnd;
        int _segFrames;
        bool _finished;

        SoldierSample[] _prev = new SoldierSample[0];
        int _prevCount;
        SoldierSample[] _sortBuffer = new SoldierSample[0];
        readonly List<ReplayEvent> _pending = new List<ReplayEvent>();

        static readonly Comparison<SoldierSample> ById = (a, b) => a.Id.CompareTo(b.Id);

        public long BytesWritten { get; private set; }
        public int FramesWritten { get; private set; }
        public int SegmentsWritten { get; private set; }

        public ReplayWriter(Stream output, string headerJson, float segmentSeconds = 10f, bool ownsStream = true)
        {
            _out = output ?? throw new ArgumentNullException(nameof(output));
            _ownsStream = ownsStream;
            _outW = new BinaryWriter(_out, Encoding.UTF8, true);
            _segW = new BinaryWriter(_seg, Encoding.UTF8, true);
            _recW = new BinaryWriter(_rec, Encoding.UTF8, true);
            _segmentSeconds = Math.Max(1f, segmentSeconds);

            var json = Encoding.UTF8.GetBytes(headerJson ?? "{}");
            BinaryUtil.WriteTag(_outW, ReplayFormat.Magic);
            _outW.Write(ReplayFormat.Version);
            _outW.Write((ushort)0);
            _outW.Write((uint)json.Length);
            _outW.Write(json);
            _outW.Flush();
            BytesWritten += 12 + json.Length;
        }

        public void AddEvent(ReplayEvent e)
        {
            if (_finished) return;
            _pending.Add(e);
        }

        public void WriteFrame(ReplayFrame frame)
        {
            if (_finished) throw new InvalidOperationException("Replay già chiuso");
            if (_segOpen && frame.Time - _segStart >= _segmentSeconds)
            {
                WritePendingEvents();
                CloseSegment();
            }
            if (!_segOpen) OpenSegment(frame.Time);

            WritePendingEvents();
            bool key = _segFrames == 0;
            BeginRecord();
            WriteFrameBody(frame, key);
            EndRecord(key ? ReplayFormat.RecordKeyframe : ReplayFormat.RecordDelta);
            _segFrames++;
            _segEnd = frame.Time;
            FramesWritten++;
        }

        /// <summary>Chiude il replay scrivendo il blocco risultato (JSON).</summary>
        public void Finish(string resultJson)
        {
            if (_finished) return;
            if (_pending.Count > 0)
            {
                if (!_segOpen) OpenSegment(_pending[0].Time);
                WritePendingEvents();
            }
            if (_segOpen) CloseSegment();
            var json = Encoding.UTF8.GetBytes(resultJson ?? "{}");
            BinaryUtil.WriteTag(_outW, ReplayFormat.ResultTag);
            _outW.Write((uint)json.Length);
            _outW.Write(json);
            _outW.Flush();
            _out.Flush();
            BytesWritten += 8 + json.Length;
            _finished = true;
        }

        public void Dispose()
        {
            if (!_finished)
            {
                if (_pending.Count > 0)
                {
                    if (!_segOpen) OpenSegment(_pending[0].Time);
                    WritePendingEvents();
                }
                if (_segOpen) CloseSegment();
                _finished = true;
            }
            _outW.Flush();
            if (_ownsStream) _out.Dispose();
        }

        void OpenSegment(float time)
        {
            _seg.SetLength(0);
            _segOpen = true;
            _segStart = time;
            _segEnd = time;
            _segFrames = 0;
            _prevCount = 0;
        }

        void CloseSegment()
        {
            _segW.Flush();
            int rawLength = (int)_seg.Length;
            byte[] compressed;
            using (var ms = new MemoryStream(rawLength / 2 + 64))
            {
                using (var gz = new GZipStream(ms, CompressionLevel.Optimal, true))
                    gz.Write(_seg.GetBuffer(), 0, rawLength);
                compressed = ms.ToArray();
            }
            BinaryUtil.WriteTag(_outW, ReplayFormat.SegmentTag);
            _outW.Write((uint)(16 + compressed.Length));
            _outW.Write(_segStart);
            _outW.Write(_segEnd);
            _outW.Write((uint)_segFrames);
            _outW.Write((uint)rawLength);
            _outW.Write(compressed);
            _outW.Flush();
            _out.Flush();
            BytesWritten += 24 + compressed.Length;
            SegmentsWritten++;
            _segOpen = false;
            _seg.SetLength(0);
            _prevCount = 0;
        }

        void BeginRecord()
        {
            _rec.SetLength(0);
        }

        void EndRecord(byte type)
        {
            _recW.Flush();
            _segW.Write(type);
            _segW.Write((uint)_rec.Length);
            _segW.Write(_rec.GetBuffer(), 0, (int)_rec.Length);
        }

        void WritePendingEvents()
        {
            if (_pending.Count == 0) return;
            int index = 0;
            while (index < _pending.Count)
            {
                int count = Math.Min(_pending.Count - index, ushort.MaxValue);
                BeginRecord();
                _recW.Write((ushort)count);
                for (int i = index; i < index + count; i++)
                {
                    var e = _pending[i];
                    var payload = e.Payload ?? new byte[0];
                    int len = Math.Min(payload.Length, 255);
                    _recW.Write(e.Time);
                    _recW.Write((byte)e.Kind);
                    _recW.Write((byte)len);
                    _recW.Write(payload, 0, len);
                }
                EndRecord(ReplayFormat.RecordEvents);
                index += count;
            }
            _pending.Clear();
        }

        void WriteFrameBody(ReplayFrame f, bool key)
        {
            var w = _recW;
            w.Write(f.Time);

            w.Write((ushort)f.Buildings.Count);
            for (int i = 0; i < f.Buildings.Count; i++)
            {
                var b = f.Buildings[i];
                w.Write(b.Id);
                w.Write(b.Team);
                w.Write(b.Kind);
                w.Write(b.X);
                w.Write(b.Z);
                w.Write(b.Hp);
                w.Write(b.Flags);
            }

            w.Write((byte)f.Teams.Count);
            for (int i = 0; i < f.Teams.Count; i++)
            {
                var t = f.Teams[i];
                w.Write(t.Food);
                w.Write(t.Wood);
                w.Write(t.Gold);
                w.Write(t.Flags);
            }

            w.Write((ushort)f.Regiments.Count);
            for (int i = 0; i < f.Regiments.Count; i++)
            {
                var g = f.Regiments[i];
                w.Write(g.Id);
                w.Write(g.Team);
                w.Write(g.UnitClass);
                w.Write(g.Mode);
                w.Write(g.Soldiers);
                w.Write(g.MaxSoldiers);
                w.Write(g.X);
                w.Write(g.Z);
                w.Write(g.Facing);
                w.Write(g.TargetX);
                w.Write(g.TargetZ);
            }

            // Soldati ordinati per Id
            int n = f.Soldiers.Count;
            if (_sortBuffer.Length < n) _sortBuffer = new SoldierSample[Math.Max(n, _sortBuffer.Length * 2)];
            f.Soldiers.CopyTo(_sortBuffer, 0);
            bool sorted = true;
            for (int i = 1; i < n; i++)
                if (_sortBuffer[i].Id <= _sortBuffer[i - 1].Id) { sorted = false; break; }
            if (!sorted)
            {
                Array.Sort(_sortBuffer, 0, n, Comparer<SoldierSample>.Create(ById));
                // Elimina eventuali duplicati
                int m = 0;
                for (int i = 0; i < n; i++)
                    if (m == 0 || _sortBuffer[i].Id != _sortBuffer[m - 1].Id) _sortBuffer[m++] = _sortBuffer[i];
                n = m;
            }

            w.Write((uint)n);
            uint lastId = 0;
            int p = 0;
            for (int i = 0; i < n; i++)
            {
                var s = _sortBuffer[i];
                uint delta = s.Id - lastId;
                if (key)
                {
                    BinaryUtil.WriteVarUInt(w, delta);
                    w.Write(s.X);
                    w.Write(s.Z);
                    w.Write(s.Regiment);
                    w.Write(s.Health);
                }
                else
                {
                    while (p < _prevCount && _prev[p].Id < s.Id) p++;
                    bool existed = p < _prevCount && _prev[p].Id == s.Id && _prev[p].Regiment == s.Regiment;
                    BinaryUtil.WriteVarUInt(w, ((ulong)delta << 1) | (existed ? 0UL : 1UL));
                    if (existed)
                    {
                        BinaryUtil.WriteVarInt(w, s.X - _prev[p].X);
                        BinaryUtil.WriteVarInt(w, s.Z - _prev[p].Z);
                        w.Write(s.Health);
                    }
                    else
                    {
                        w.Write(s.X);
                        w.Write(s.Z);
                        w.Write(s.Regiment);
                        w.Write(s.Health);
                    }
                }
                lastId = s.Id;
            }

            // Il frame corrente diventa il riferimento del prossimo delta
            if (_prev.Length < n) _prev = new SoldierSample[Math.Max(n, _prev.Length * 2)];
            Array.Copy(_sortBuffer, _prev, n);
            _prevCount = n;
        }
    }
}
