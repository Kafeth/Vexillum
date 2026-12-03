using System;
using System.Collections.Generic;

namespace Vexillum.Core.Replay
{
    /// <summary>Costanti del formato replay. Specifica completa in docs/REPLAY_FORMAT.md.</summary>
    public static class ReplayFormat
    {
        public const ushort Version = 1;
        public const float CoordScale = 0.1f; // metri per unità di coordinata
        public const byte NoTeam = 0xFF;
        public const string FileExtension = ".vxr";

        // Tag dei blocchi (4 byte ASCII letti come u32 little-endian)
        public static readonly byte[] Magic = { (byte)'V', (byte)'X', (byte)'R', (byte)'P' };
        public static readonly byte[] SegmentTag = { (byte)'S', (byte)'E', (byte)'G', (byte)'M' };
        public static readonly byte[] ResultTag = { (byte)'R', (byte)'S', (byte)'L', (byte)'T' };

        // Tipi di record dentro un segmento
        public const byte RecordKeyframe = 1;
        public const byte RecordDelta = 2;
        public const byte RecordEvents = 3;

        public static short ToCoord(float meters)
        {
            float v = meters / CoordScale;
            if (v > short.MaxValue) return short.MaxValue;
            if (v < short.MinValue) return short.MinValue;
            return (short)Math.Round(v);
        }

        public static float FromCoord(short c) { return c * CoordScale; }

        /// <summary>Angolo in radianti (0 = +Z, senso orario visto dall'alto) → 0..255.</summary>
        public static byte ToAngle(float radians)
        {
            double turns = radians / (2.0 * Math.PI);
            turns -= Math.Floor(turns);
            return (byte)((int)Math.Round(turns * 256.0) & 0xFF);
        }

        public static float FromAngle(byte a) { return (float)(a / 256.0 * 2.0 * Math.PI); }

        /// <summary>Valore 0..max → 0..255.</summary>
        public static byte ToUnit(float value, float max)
        {
            if (max <= 0f) return 0;
            float v = value / max * 255f;
            if (v <= 0f) return 0;
            if (v >= 255f) return 255;
            return (byte)Math.Round(v);
        }
    }

    public struct RegionSample
    {
        /// <summary>Squadra proprietaria, 0xFF se neutrale.</summary>
        public byte Owner;
        /// <summary>Squadra che sta catturando, 0xFF se nessuna.</summary>
        public byte CapturingTeam;
        /// <summary>Avanzamento della cattura 0..255.</summary>
        public byte Progress;
        /// <summary>bit0: collegata alla capitale del proprietario; bit1–3: fattorie (0–7); bit4: fattoria in costruzione.</summary>
        public byte Flags;

        public static byte MakeFlags(bool connected, int farms, bool building)
        {
            return (byte)((connected ? 1 : 0) | ((farms & 7) << 1) | (building ? 0x10 : 0));
        }

        public int Farms { get { return (Flags >> 1) & 7; } }
    }

    public struct TeamSample
    {
        public float Food, Wood, Gold;
        /// <summary>bit0: eliminata; bit1–3: tier del municipio (1–4); bit4: evoluzione del municipio in corso.</summary>
        public byte Flags;

        public static byte MakeFlags(bool eliminated, int tier, bool upgrading)
        {
            return (byte)((eliminated ? 1 : 0) | ((tier & 7) << 1) | (upgrading ? 0x10 : 0));
        }

        public int Tier { get { return (Flags >> 1) & 7; } }
    }

    public struct RegimentSample
    {
        public ushort Id;
        public byte Team;
        public byte UnitClass;
        public byte Mode;
        /// <summary>Morale 0..255 (= 0..100).</summary>
        public byte Morale;
        public ushort Soldiers;
        public ushort MaxSoldiers;
        public short X, Z;
        public byte Facing;
        public short TargetX, TargetZ;
    }

    public struct SoldierSample
    {
        public uint Id;
        public short X, Z;
        public ushort Regiment;
        /// <summary>Vita 0..255 (= 0..vita massima).</summary>
        public byte Health;
    }

    /// <summary>Istantanea completa della partita. Le liste si riusano tra un campione e l'altro.</summary>
    public sealed class ReplayFrame
    {
        public float Time;
        public readonly List<RegionSample> Regions = new List<RegionSample>();
        public readonly List<TeamSample> Teams = new List<TeamSample>();
        public readonly List<RegimentSample> Regiments = new List<RegimentSample>();
        /// <summary>Ordinati per Id crescente (il writer li ordina se necessario).</summary>
        public readonly List<SoldierSample> Soldiers = new List<SoldierSample>();

        public void Clear()
        {
            Time = 0f;
            Regions.Clear();
            Teams.Clear();
            Regiments.Clear();
            Soldiers.Clear();
        }
    }

    public enum ReplayEventKind : byte
    {
        RegionCaptured = 1,
        RegimentRaised = 2,
        RegimentDestroyed = 3,
        RegimentRouted = 4,
        RegimentRallied = 5,
        Volley = 6,
        MatchEnded = 7,
        Message = 8,
        TierReached = 9,
        FarmBuilt = 10,
    }

    /// <summary>Evento puntuale. Il payload ha una struttura per tipo (vedi REPLAY_FORMAT.md).</summary>
    public struct ReplayEvent
    {
        public float Time;
        public ReplayEventKind Kind;
        public byte[] Payload;

        static ReplayEvent Make(float time, ReplayEventKind kind, params byte[] payload)
        {
            return new ReplayEvent { Time = time, Kind = kind, Payload = payload };
        }

        static byte Lo(int v) { return (byte)(v & 0xFF); }
        static byte Hi(int v) { return (byte)((v >> 8) & 0xFF); }

        public static ReplayEvent RegionCaptured(float time, int region, byte newOwner, byte previousOwner)
        {
            return Make(time, ReplayEventKind.RegionCaptured, Lo(region), Hi(region), newOwner, previousOwner);
        }

        public static ReplayEvent RegimentRaised(float time, ushort regiment, byte team, byte unitClass, ushort soldiers)
        {
            return Make(time, ReplayEventKind.RegimentRaised, Lo(regiment), Hi(regiment), team, unitClass, Lo(soldiers), Hi(soldiers));
        }

        public static ReplayEvent RegimentDestroyed(float time, ushort regiment, byte team)
        {
            return Make(time, ReplayEventKind.RegimentDestroyed, Lo(regiment), Hi(regiment), team);
        }

        public static ReplayEvent RegimentRouted(float time, ushort regiment)
        {
            return Make(time, ReplayEventKind.RegimentRouted, Lo(regiment), Hi(regiment));
        }

        public static ReplayEvent RegimentRallied(float time, ushort regiment)
        {
            return Make(time, ReplayEventKind.RegimentRallied, Lo(regiment), Hi(regiment));
        }

        public static ReplayEvent Volley(float time, ushort regiment, short x, short z, ushort arrows)
        {
            return Make(time, ReplayEventKind.Volley, Lo(regiment), Hi(regiment), Lo(x), Hi(x), Lo(z), Hi(z), Lo(arrows), Hi(arrows));
        }

        /// <summary>Il municipio della squadra ha completato l'evoluzione al tier indicato.</summary>
        public static ReplayEvent TierReached(float time, byte team, byte tier)
        {
            return Make(time, ReplayEventKind.TierReached, team, tier);
        }

        /// <summary>Fattoria completata nella regione (payload: regione u16, squadra, fattorie totali nella regione).</summary>
        public static ReplayEvent FarmBuilt(float time, int region, byte team, byte farms)
        {
            return Make(time, ReplayEventKind.FarmBuilt, Lo(region), Hi(region), team, farms);
        }

        public static ReplayEvent MatchEnded(float time, byte winner)
        {
            return Make(time, ReplayEventKind.MatchEnded, winner);
        }

        public static ReplayEvent Message(float time, string text)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(text ?? "");
            if (bytes.Length > 255) Array.Resize(ref bytes, 255);
            return Make(time, ReplayEventKind.Message, bytes);
        }
    }
}
