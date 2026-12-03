using Unity.Entities;
using Unity.Mathematics;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    // ───────────────────────── Partita ─────────────────────────

    /// <summary>Singleton dello stato della partita. Esiste solo durante una partita.</summary>
    public struct GameState : IComponentData
    {
        /// <summary>Secondi di gioco trascorsi.</summary>
        public float Time;
        /// <summary>Squadra vincitrice, 0xFF se la partita è in corso.</summary>
        public byte Winner;
        public byte PlayerTeam;
        public byte TeamCount;
        /// <summary>true in modalità "battaglia campale" (vince chi distrugge o mette in rotta l'esercito nemico).</summary>
        public bool BattleMode;
    }

    /// <summary>
    /// Evento di gioco, accodato nel buffer del singleton <see cref="GameState"/> dai sistemi (anche Burst)
    /// e consumato dal registratore di replay e dal registro eventi dell'interfaccia.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct GameEvent : IBufferElementData
    {
        public float Time;
        public ReplayEventKind Kind;
        public ushort Regiment;
        public ushort Region;
        public byte Team;
        public byte Other;
        public byte UnitClass;
        public short X, Z;
        public ushort Count;
    }

    /// <summary>Una entità per squadra.</summary>
    public struct TeamData : IComponentData
    {
        public byte Team;
        public byte CivIndex;
        public bool IsAI;
        public bool Eliminated;
        public float Food, Wood, Gold;
        /// <summary>Variazione netta al secondo (per l'interfaccia).</summary>
        public float FoodRate, WoodRate, GoldRate;
        public float Upkeep;
        public float FoodMul, WoodMul, GoldMul, UpkeepMul, MoraleRecovery;
        public int CapitalRegion;
        public float2 CapitalPos;
        /// <summary>Livello del municipio (1–4): sblocca le classi del tier corrispondente.</summary>
        public int Tier;
        /// <summary>Secondi mancanti all'evoluzione in corso (0 = nessuna). Il costo è già pagato.</summary>
        public float TierTimeLeft;
        public float TierTotalTime;
        public int Soldiers;
        public int Regiments;
    }

    /// <summary>Coda di reclutamento della squadra (sull'entità della squadra). Il costo è già pagato.</summary>
    public struct RecruitOrder : IBufferElementData
    {
        public UnitClass Class;
        public float TimeLeft;
        public float TotalTime;
    }

    /// <summary>Una entità per regione.</summary>
    public struct RegionData : IComponentData
    {
        public int Id;
        public RegionKind Kind;
        public float2 Position;
        /// <summary>Squadra di cui è la capitale, 0xFF se nessuna.</summary>
        public byte CapitalOf;
        /// <summary>Proprietario, 0xFF se neutrale.</summary>
        public byte Owner;
        public byte CapturingTeam;
        /// <summary>Avanzamento della cattura 0..1.</summary>
        public float Progress;
        /// <summary>Collegata alla capitale del proprietario.</summary>
        public bool Connected;
        /// <summary>Fattorie costruite (distrutte se la regione cambia proprietario).</summary>
        public int Farms;
        public int FarmSlots;
        /// <summary>Secondi mancanti alla fattoria in costruzione (0 = nessuna). Il costo è già pagato.</summary>
        public float FarmBuildLeft;
    }

    // ───────────────────────── Reggimenti ─────────────────────────

    public struct Regiment : IComponentData
    {
        public ushort Id;
        public byte Team;
        /// <summary>Classe reclutata (identità: nome, statistiche, replay).</summary>
        public UnitClass Class;
        /// <summary>Classe base di cui usa comportamento e formazione (diversa da Class solo per l'unità speciale).</summary>
        public UnitClass Archetype;
        /// <summary>Centro della formazione (posizione ideale).</summary>
        public float2 Anchor;
        /// <summary>Fronte della formazione (versore).</summary>
        public float2 Facing;
        /// <summary>Fronte desiderato a fine movimento.</summary>
        public float2 DesiredFacing;
        /// <summary>Baricentro reale dei soldati vivi.</summary>
        public float2 Centroid;
        public int Alive;
        public int LastAlive;
        public int MaxSoldiers;
        /// <summary>Soldati per cui è disegnata la formazione attuale.</summary>
        public int FormationSize;
        public int Columns;
        public float Spacing;
        public float Morale;
        public RegimentMode Mode;
        /// <summary>Impulso di un frame: i soldati riprendono posti contigui nella formazione.</summary>
        public bool Reform;
        public Entity Enemy;
        public float2 EnemyPos;
        public float EnemyDistance;
        public float VolleyTimer;
        public int VolleyCounter;
        public float2 VolleyTarget;
        public float VolleySpread;
        public float Age;
    }

    /// <summary>Ordine corrente di un reggimento (giocatore o IA).</summary>
    public struct RegimentOrder : IComponentData
    {
        public bool Active;
        public float2 Destination;
        public bool HasFacing;
        public float2 FinalFacing;
        /// <summary>Velocità massima (m/s) per marciare insieme all'armata; 0 = nessun limite.</summary>
        public float SpeedLimit;
        /// <summary>Reggimento nemico da attaccare (Entity.Null = movimento semplice).</summary>
        public Entity Target;
    }

    /// <summary>Statistiche della classe per la civiltà del reggimento, copiate alla creazione.</summary>
    public struct RegimentStats : IComponentData
    {
        public UnitStats Value;
        public float MoraleRecovery;
        public float UpkeepMul;
    }

    /// <summary>Somme calcolate ogni frame dai soldati (conteggio e baricentro).</summary>
    public struct RegimentAccum : IComponentData
    {
        public bool Valid;
        public int Count;
        public float2 Sum;
        public int InMelee;
    }

    // ───────────────────────── Soldati ─────────────────────────

    public struct Soldier : IComponentData
    {
        public Entity Regiment;
        public uint Id;
        public ushort RegimentId;
        public int Slot;
        public byte Team;
        /// <summary>Classe base (comportamento e aspetto).</summary>
        public UnitClass Archetype;
        /// <summary>Appartiene all'unità speciale della civiltà (aspetto distinto).</summary>
        public bool Special;
    }

    public struct SoldierMotion : IComponentData
    {
        /// <summary>Posizione sul piano (x, z).</summary>
        public float2 Position;
        public float2 Velocity;
        /// <summary>Direzione in radianti, atan2(x, z).</summary>
        public float Heading;
        /// <summary>Metri percorsi di corsa senza fermarsi (per la carica).</summary>
        public float RunDistance;
        /// <summary>0..1, animazione dell'affondo dopo un colpo.</summary>
        public float Lunge;
    }

    public struct SoldierCombat : IComponentData
    {
        public float Health;
        public float MaxHealth;
        public float Cooldown;
        public int LastVolley;
        public bool InMelee;
    }

    // ───────────────────────── Frecce ─────────────────────────

    /// <summary>Singleton che contiene le frecce in volo.</summary>
    public struct ArrowStore : IComponentData { }

    [InternalBufferCapacity(0)]
    public struct ArrowElement : IBufferElementData
    {
        public float3 Position;
        public float3 Velocity;
        public float Delay;
        public float Damage;
        public byte Team;
    }
}
