using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    public struct LogEntry
    {
        public float Time;
        public string Text;
        public Color Color;
    }

    public struct RegimentInfo
    {
        public byte Team;
        public UnitClass Class;
    }

    /// <summary>Anteprima di dove andrà un reggimento (trascinamento col tasto destro).</summary>
    public struct PlacementPreview
    {
        public float2 Position;
        public float2 Facing;
        public float Radius;
    }

    /// <summary>
    /// Stato "gestito" della partita condiviso tra sistemi gestiti, input e interfaccia
    /// (mappa, civiltà, selezione, registro eventi). I dati di simulazione stanno nelle entità.
    /// </summary>
    public static class MatchContext
    {
        public static bool Running;
        public static bool Over;
        public static int Winner = -1;
        public static string EndReason = "";

        public static MapDefinition Map;
        public static CivDefinition[] Civs = new CivDefinition[0];
        public static ReplayTeamInfo[] Teams = new ReplayTeamInfo[0];
        public static Color[] TeamColors = new Color[0];
        public static int PlayerTeam;
        public static bool BattleMode;
        public static int Seed;

        public static ushort NextRegimentId = 1;
        public static uint NextSoldierId = 1;

        public static Entity StateEntity;
        public static Entity[] TeamEntities = new Entity[0];

        public static readonly List<Entity> Selection = new List<Entity>();
        public static readonly List<Entity>[] Groups = NewGroups();
        public static readonly List<LogEntry> Log = new List<LogEntry>();
        public static readonly Dictionary<ushort, RegimentInfo> Regiments = new Dictionary<ushort, RegimentInfo>();
        public static readonly List<PlacementPreview> Preview = new List<PlacementPreview>();

        /// <summary>La proprietà delle regioni è cambiata: ridisegnare il terreno.</summary>
        public static bool TerritoryDirty;
        public static string ReplayPath = "";
        public static string ReplayError = "";

        public static readonly Color[] DefaultColors =
        {
            new Color(0.25f, 0.48f, 0.88f),
            new Color(0.85f, 0.28f, 0.23f),
            new Color(0.25f, 0.67f, 0.35f),
            new Color(0.84f, 0.63f, 0.13f),
        };

        public static EntityManager EntityManager
        {
            get { return World.DefaultGameObjectInjectionWorld.EntityManager; }
        }

        public static bool HasWorld
        {
            get { return World.DefaultGameObjectInjectionWorld != null && World.DefaultGameObjectInjectionWorld.IsCreated; }
        }

        static List<Entity>[] NewGroups()
        {
            var g = new List<Entity>[10];
            for (int i = 0; i < g.Length; i++) g[i] = new List<Entity>();
            return g;
        }

        public static void Reset()
        {
            Running = false;
            Over = false;
            Winner = -1;
            EndReason = "";
            Map = null;
            Civs = new CivDefinition[0];
            Teams = new ReplayTeamInfo[0];
            TeamColors = new Color[0];
            PlayerTeam = 0;
            BattleMode = false;
            NextRegimentId = 1;
            NextSoldierId = 1;
            StateEntity = Entity.Null;
            TeamEntities = new Entity[0];
            Selection.Clear();
            foreach (var g in Groups) g.Clear();
            Log.Clear();
            Regiments.Clear();
            Preview.Clear();
            TerritoryDirty = true;
            ReplayPath = "";
            ReplayError = "";
        }

        public static void AddLog(float time, string text, Color color)
        {
            Log.Add(new LogEntry { Time = time, Text = text, Color = color });
            if (Log.Count > 200) Log.RemoveRange(0, Log.Count - 200);
        }

        public static string TeamName(int team)
        {
            return team >= 0 && team < Teams.Length ? Teams[team].Name : "nessuno";
        }

        public static Color TeamColor(int team)
        {
            return team >= 0 && team < TeamColors.Length ? TeamColors[team] : new Color(0.6f, 0.6f, 0.6f);
        }

        public static string RegimentName(ushort id)
        {
            if (!Regiments.TryGetValue(id, out var info) || info.Team >= Civs.Length) return "Reggimento " + id;
            return Civs[info.Team].UnitName(info.Class) + " n. " + id;
        }

        public static string ColorHex(Color c)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant();
        }
    }
}
