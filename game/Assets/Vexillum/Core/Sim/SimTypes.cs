using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>Parametri di una partita simulata senza interfaccia.</summary>
    public sealed class SimSettings
    {
        public int Seed = 1;
        public string CivA = Civilizations.Grifone;
        public string CivB = Civilizations.Comuni;
        /// <summary>Battaglia campale: eserciti schierati, tutte le unità sbloccate.</summary>
        public bool BattleMode;
        public int BattleRegiments = 24;
        /// <summary>Passo di simulazione (s). Il gioco in tempo reale usa il passo dei fotogrammi, al massimo 0,1 s.</summary>
        public float Dt = 0.1f;
        /// <summary>Durata massima: oltre, la partita finisce in pareggio per tempo.</summary>
        public float MaxSeconds = 1800f;
        /// <summary>Se true, raccoglie gli eventi per il replay (costa memoria: spento nelle campagne di test).</summary>
        public bool RecordEvents;
    }

    public struct SimRecruit
    {
        public UnitClass Class;
        public float TimeLeft;
    }

    public struct SimOrder
    {
        public bool Active;
        public Vec2 Destination;
        public bool HasFacing;
        public Vec2 FinalFacing;
        /// <summary>Velocità massima (m/s) per marciare insieme all'armata; 0 = nessun limite.</summary>
        public float SpeedLimit;
        public SimRegiment Target;
    }

    public sealed class SimTeam
    {
        public int Index;
        public CivDefinition Civ;
        public bool Eliminated;
        public float Food, Wood, Gold;
        public float FoodRate, WoodRate, GoldRate;
        /// <summary>Cibo consumato al secondo dall'esercito.</summary>
        public float Upkeep;
        public int CapitalRegion;
        public Vec2 CapitalPos;
        public int Tier;
        public float TierTimeLeft;
        public float TierTotalTime;
        public int Soldiers, Regiments;
        public readonly List<SimRecruit> Queue = new List<SimRecruit>();
    }

    public sealed class SimRegion
    {
        public int Id;
        public RegionKind Kind;
        public Vec2 Pos;
        public int CapitalOf = -1;
        /// <summary>Proprietario, -1 se neutrale.</summary>
        public int Owner = -1;
        public int CapturingTeam = -1;
        public float Progress;
        public int Farms, FarmSlots;
        public float FarmBuildLeft;
    }

    public sealed class SimRegiment
    {
        public ushort Id;
        public int Team;
        public UnitClass Class;
        public UnitClass Archetype;
        public UnitStats St;
        public float UpkeepMul;
        public Vec2 Anchor, Facing, DesiredFacing, Centroid;
        public int Alive, MaxSoldiers, FormationSize, Columns;
        public float Spacing;
        public RegimentMode Mode;
        public bool Reform;
        public SimRegiment Enemy;
        public Vec2 EnemyPos;
        public float EnemyDistance;
        public float VolleyTimer;
        public int VolleyCounter;
        public Vec2 VolleyTarget;
        public float VolleySpread;
        public float Age;
        public SimOrder Order;
        public bool Destroyed;
        // Somme calcolate ogni passo dai soldati
        public bool AccValid;
        public int AccCount;
        public Vec2 AccSum;
        // Statistiche per l'analisi del bilanciamento
        public float DamageDealt;
        public int Kills, Lost;
    }

    /// <summary>Esito e statistiche di una partita simulata.</summary>
    public sealed class SimResult
    {
        /// <summary>Squadra vincitrice, -1 per pareggio.</summary>
        public int Winner = -1;
        public float Time;
        public string Reason = "";
        public bool TimedOut;
        public int[] SoldiersLeft = new int[2];
        public int[] RegionsHeld = new int[2];
        public int[] FinalTier = new int[2];
        /// <summary>Danno inflitto, uccisioni, soldati persi e reggimenti reclutati per squadra e classe reclutata.</summary>
        public float[,] Damage = new float[2, UnitClasses.Count];
        public int[,] Kills = new int[2, UnitClasses.Count];
        public int[,] SoldiersLost = new int[2, UnitClasses.Count];
        public int[,] RegimentsRaised = new int[2, UnitClasses.Count];
    }
}
