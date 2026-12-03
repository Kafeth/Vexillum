using System;
using System.IO;

namespace Vexillum.Core.Replay
{
    /// <summary>Interi a lunghezza variabile (LEB128) e zigzag per i valori con segno.</summary>
    public static class BinaryUtil
    {
        public static void WriteVarUInt(BinaryWriter w, ulong value)
        {
            while (value >= 0x80)
            {
                w.Write((byte)(value | 0x80));
                value >>= 7;
            }
            w.Write((byte)value);
        }

        public static void WriteVarInt(BinaryWriter w, int value)
        {
            WriteVarUInt(w, (uint)((value << 1) ^ (value >> 31)));
        }

        public static ulong ReadVarUInt(BinaryReader r)
        {
            ulong result = 0;
            int shift = 0;
            while (true)
            {
                byte b = r.ReadByte();
                result |= (ulong)(b & 0x7F) << shift;
                if ((b & 0x80) == 0) return result;
                shift += 7;
                if (shift > 63) throw new InvalidDataException("VarUInt troppo lungo");
            }
        }

        public static int ReadVarInt(BinaryReader r)
        {
            uint v = (uint)ReadVarUInt(r);
            return (int)(v >> 1) ^ -(int)(v & 1);
        }

        public static void WriteTag(BinaryWriter w, byte[] tag)
        {
            w.Write(tag, 0, 4);
        }

        public static bool TagEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length < 4 || b.Length < 4) return false;
            return a[0] == b[0] && a[1] == b[1] && a[2] == b[2] && a[3] == b[3];
        }

        public static short ClampShort(int v)
        {
            if (v > short.MaxValue) return short.MaxValue;
            if (v < short.MinValue) return short.MinValue;
            return (short)v;
        }
    }
}
