using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Vexillum.Core.Replay
{
    /// <summary>
    /// Lettore di riferimento del formato replay (usato dai test e dagli strumenti).
    /// Il visualizzatore web ha un lettore equivalente in TypeScript.
    /// </summary>
    public sealed class ReplayReader
    {
        public sealed class Segment
        {
            public float StartTime, EndTime;
            public int FrameCount;
            public byte[] Compressed;
            public int UncompressedLength;
        }

        public ushort Version { get; private set; }
        public string HeaderJson { get; private set; }
        public string ResultJson { get; private set; }
        public readonly List<Segment> Segments = new List<Segment>();
        /// <summary>true se il file termina con un blocco incompleto (partita interrotta).</summary>
        public bool Truncated { get; private set; }

        public static ReplayReader Open(byte[] data)
        {
            var reader = new ReplayReader();
            using (var ms = new MemoryStream(data, false))
            using (var r = new BinaryReader(ms))
            {
                var magic = r.ReadBytes(4);
                if (!BinaryUtil.TagEquals(magic, ReplayFormat.Magic)) throw new InvalidDataException("Non è un replay Vexillum");
                reader.Version = r.ReadUInt16();
                if (reader.Version != ReplayFormat.Version) throw new InvalidDataException("Versione del formato non supportata: " + reader.Version + " (attesa " + ReplayFormat.Version + ")");
                r.ReadUInt16();
                uint headerLen = r.ReadUInt32();
                reader.HeaderJson = Encoding.UTF8.GetString(r.ReadBytes((int)headerLen));

                while (ms.Position < ms.Length)
                {
                    if (ms.Length - ms.Position < 8) { reader.Truncated = true; break; }
                    var tag = r.ReadBytes(4);
                    uint len = r.ReadUInt32();
                    if (ms.Length - ms.Position < len) { reader.Truncated = true; break; }
                    if (BinaryUtil.TagEquals(tag, ReplayFormat.SegmentTag))
                    {
                        var seg = new Segment
                        {
                            StartTime = r.ReadSingle(),
                            EndTime = r.ReadSingle(),
                            FrameCount = (int)r.ReadUInt32(),
                            UncompressedLength = (int)r.ReadUInt32(),
                        };
                        seg.Compressed = r.ReadBytes((int)len - 16);
                        reader.Segments.Add(seg);
                    }
                    else if (BinaryUtil.TagEquals(tag, ReplayFormat.ResultTag))
                    {
                        reader.ResultJson = Encoding.UTF8.GetString(r.ReadBytes((int)len));
                    }
                    else
                    {
                        r.ReadBytes((int)len); // blocco sconosciuto: ignorato (compatibilità in avanti)
                    }
                }
            }
            return reader;
        }

        public static byte[] Decompress(Segment seg)
        {
            using (var input = new MemoryStream(seg.Compressed))
            using (var gz = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream(Math.Max(seg.UncompressedLength, 16)))
            {
                gz.CopyTo(output);
                return output.ToArray();
            }
        }

        /// <summary>Decodifica un segmento in frame completi ed eventi.</summary>
        public static void DecodeSegment(Segment seg, List<ReplayFrame> frames, List<ReplayEvent> events)
        {
            var raw = Decompress(seg);
            ReplayFrame prev = null;
            using (var ms = new MemoryStream(raw, false))
            using (var r = new BinaryReader(ms))
            {
                while (ms.Position < ms.Length)
                {
                    byte type = r.ReadByte();
                    uint len = r.ReadUInt32();
                    long end = ms.Position + len;
                    if (type == ReplayFormat.RecordKeyframe || type == ReplayFormat.RecordDelta)
                    {
                        var f = ReadFrame(r, type == ReplayFormat.RecordKeyframe ? null : prev);
                        frames.Add(f);
                        prev = f;
                    }
                    else if (type == ReplayFormat.RecordEvents)
                    {
                        int count = r.ReadUInt16();
                        for (int i = 0; i < count; i++)
                        {
                            float t = r.ReadSingle();
                            var kind = (ReplayEventKind)r.ReadByte();
                            int plen = r.ReadByte();
                            events.Add(new ReplayEvent { Time = t, Kind = kind, Payload = r.ReadBytes(plen) });
                        }
                    }
                    ms.Position = end;
                }
            }
        }

        static ReplayFrame ReadFrame(BinaryReader r, ReplayFrame prev)
        {
            var f = new ReplayFrame { Time = r.ReadSingle() };
            int buildings = r.ReadUInt16();
            for (int i = 0; i < buildings; i++)
                f.Buildings.Add(new BuildingSample { Id = r.ReadUInt16(), Team = r.ReadByte(), Kind = r.ReadByte(), X = r.ReadInt16(), Z = r.ReadInt16(), Hp = r.ReadByte(), Flags = r.ReadByte() });
            int teams = r.ReadByte();
            for (int i = 0; i < teams; i++)
                f.Teams.Add(new TeamSample { Food = r.ReadSingle(), Wood = r.ReadSingle(), Gold = r.ReadSingle(), Flags = r.ReadByte() });
            int regiments = r.ReadUInt16();
            for (int i = 0; i < regiments; i++)
            {
                f.Regiments.Add(new RegimentSample
                {
                    Id = r.ReadUInt16(), Team = r.ReadByte(), UnitClass = r.ReadByte(), Mode = r.ReadByte(),
                    Soldiers = r.ReadUInt16(), MaxSoldiers = r.ReadUInt16(), X = r.ReadInt16(), Z = r.ReadInt16(), Facing = r.ReadByte(),
                    TargetX = r.ReadInt16(), TargetZ = r.ReadInt16(),
                });
            }
            uint soldiers = r.ReadUInt32();
            uint lastId = 0;
            int p = 0;
            for (uint i = 0; i < soldiers; i++)
            {
                SoldierSample s;
                if (prev == null)
                {
                    lastId += (uint)BinaryUtil.ReadVarUInt(r);
                    s = new SoldierSample { Id = lastId, X = r.ReadInt16(), Z = r.ReadInt16(), Regiment = r.ReadUInt16(), Health = r.ReadByte() };
                }
                else
                {
                    ulong v = BinaryUtil.ReadVarUInt(r);
                    lastId += (uint)(v >> 1);
                    bool isNew = (v & 1) != 0;
                    while (p < prev.Soldiers.Count && prev.Soldiers[p].Id < lastId) p++;
                    if (isNew)
                    {
                        s = new SoldierSample { Id = lastId, X = r.ReadInt16(), Z = r.ReadInt16(), Regiment = r.ReadUInt16(), Health = r.ReadByte() };
                    }
                    else
                    {
                        if (p >= prev.Soldiers.Count || prev.Soldiers[p].Id != lastId)
                            throw new InvalidDataException("Delta riferito a un soldato inesistente: " + lastId);
                        var old = prev.Soldiers[p];
                        int dx = BinaryUtil.ReadVarInt(r), dz = BinaryUtil.ReadVarInt(r);
                        s = new SoldierSample
                        {
                            Id = lastId, X = (short)(old.X + dx), Z = (short)(old.Z + dz), Regiment = old.Regiment, Health = r.ReadByte(),
                        };
                    }
                }
                f.Soldiers.Add(s);
            }
            return f;
        }
    }
}
