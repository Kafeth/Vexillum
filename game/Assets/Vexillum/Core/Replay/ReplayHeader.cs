using System;
using System.Globalization;
using System.Text;

namespace Vexillum.Core.Replay
{
    /// <summary>Squadra descritta nell'intestazione del replay.</summary>
    public struct ReplayTeamInfo
    {
        public string Name;
        public string CivId;
        /// <summary>Colore "#rrggbb".</summary>
        public string Color;
        public bool IsAI;
    }

    /// <summary>Costruisce il JSON di intestazione e di risultato del replay.</summary>
    public static class ReplayHeader
    {
        public const string GameVersion = "0.1.0";

        public static string Build(TerrainMap map, ReplayTeamInfo[] teams, string mode, DateTime recordedAtUtc,
            float sampleInterval = GameRules.ReplaySampleInterval, float segmentSeconds = GameRules.ReplaySegmentSeconds)
        {
            var j = new JsonBuilder();
            j.BeginObject();
            j.Prop("format", "vexillum-replay");
            j.Prop("formatVersion", ReplayFormat.Version);
            j.Prop("game", "Vexillum");
            j.Prop("gameVersion", GameVersion);
            j.Prop("recordedAt", recordedAtUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            j.Prop("mode", mode);
            j.Prop("coordScale", ReplayFormat.CoordScale);
            j.Prop("sampleInterval", sampleInterval);
            j.Prop("segmentSeconds", segmentSeconds);

            j.Key("unitClasses"); j.BeginArray();
            for (int i = 0; i < UnitClasses.Count; i++) j.Value(GameRules.ClassName((UnitClass)i));
            j.EndArray();
            j.Key("regimentModes"); j.BeginArray();
            for (int i = 0; i < 3; i++) j.Value(GameRules.ModeName((RegimentMode)i));
            j.EndArray();

            j.Key("buildingKinds"); j.BeginArray();
            for (int i = 0; i < 4; i++) j.Value(GameRules.BuildingName((BuildingKind)i));
            j.EndArray();

            j.Key("map"); j.BeginObject();
            j.Prop("id", map.Id);
            j.Prop("name", map.Name);
            j.Prop("size", map.Size);
            j.Prop("grid", map.Grid);
            j.Prop("mountainHeight", GameRules.MountainHeight);
            // Altezze in decimetri, i16 little-endian, righe da z crescente, in base64
            var hs = map.HeightsDecimeters();
            var bytes = new byte[hs.Length * 2];
            for (int i = 0; i < hs.Length; i++) { bytes[i * 2] = (byte)(hs[i] & 0xFF); bytes[i * 2 + 1] = (byte)((hs[i] >> 8) & 0xFF); }
            j.Prop("heights", Convert.ToBase64String(bytes));
            j.Key("deposits"); j.BeginArray();
            foreach (var d in map.Deposits)
            {
                j.BeginObject();
                j.Prop("kind", GameRules.DepositName(d.Kind));
                j.Prop("x", d.X);
                j.Prop("z", d.Z);
                j.EndObject();
            }
            j.EndArray();
            j.Key("starts"); j.BeginArray();
            for (int t = 0; t < map.StartX.Length; t++)
            {
                j.BeginObject();
                j.Prop("team", t);
                j.Prop("x", map.StartX[t]);
                j.Prop("z", map.StartZ[t]);
                j.EndObject();
            }
            j.EndArray();
            j.EndObject();

            j.Key("teams"); j.BeginArray();
            for (int t = 0; t < teams.Length; t++)
            {
                j.BeginObject();
                j.Prop("id", t);
                j.Prop("name", teams[t].Name);
                j.Prop("civ", teams[t].CivId);
                j.Prop("color", teams[t].Color);
                j.Prop("ai", teams[t].IsAI);
                j.EndObject();
            }
            j.EndArray();

            j.Key("civs"); j.BeginArray();
            foreach (var civ in Civilizations.All)
            {
                j.BeginObject();
                j.Prop("id", civ.Id);
                j.Prop("name", civ.Name);
                j.Prop("specialty", civ.Specialty);
                j.Key("units"); j.BeginArray();
                for (int i = 0; i < UnitClasses.Count; i++)
                {
                    var st = civ.Units[i];
                    j.BeginObject();
                    j.Prop("name", civ.UnitNames[i]);
                    j.Prop("class", GameRules.ClassName((UnitClass)i));
                    j.Prop("archetype", GameRules.ClassName(st.Archetype));
                    j.Prop("tier", st.Tier);
                    j.Prop("soldiers", st.RegimentSize);
                    j.EndObject();
                }
                j.EndArray();
                j.EndObject();
            }
            j.EndArray();

            j.EndObject();
            return j.ToString();
        }

        public static string BuildResult(int winner, float duration, string reason)
        {
            var j = new JsonBuilder();
            j.BeginObject();
            j.Prop("winner", winner);
            j.Prop("duration", duration);
            j.Prop("reason", reason);
            j.EndObject();
            return j.ToString();
        }
    }

    /// <summary>Scrittore JSON minimale (il nucleo non dipende da librerie esterne).</summary>
    public sealed class JsonBuilder
    {
        readonly StringBuilder _sb = new StringBuilder(4096);
        bool _needComma;

        void Comma()
        {
            if (_needComma) _sb.Append(',');
            _needComma = false;
        }

        public void BeginObject() { Comma(); _sb.Append('{'); }
        public void EndObject() { _sb.Append('}'); _needComma = true; }
        public void BeginArray() { Comma(); _sb.Append('['); }
        public void EndArray() { _sb.Append(']'); _needComma = true; }

        public void Key(string key)
        {
            Comma();
            WriteString(key);
            _sb.Append(':');
        }

        public void Value(string v) { Comma(); if (v == null) _sb.Append("null"); else WriteString(v); _needComma = true; }
        public void Value(int v) { Comma(); _sb.Append(v.ToString(CultureInfo.InvariantCulture)); _needComma = true; }
        public void Value(bool v) { Comma(); _sb.Append(v ? "true" : "false"); _needComma = true; }

        public void Value(float v)
        {
            Comma();
            if (float.IsNaN(v) || float.IsInfinity(v)) _sb.Append('0');
            else _sb.Append(Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture));
            _needComma = true;
        }

        public void Prop(string key, string v) { Key(key); Value(v); }
        public void Prop(string key, int v) { Key(key); Value(v); }
        public void Prop(string key, float v) { Key(key); Value(v); }
        public void Prop(string key, bool v) { Key(key); Value(v); }

        void WriteString(string s)
        {
            _sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }

        public override string ToString() { return _sb.ToString(); }
    }
}
