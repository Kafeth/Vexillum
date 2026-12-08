using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>Livello dell'IA: cambia reattività, decisione e cura dell'economia, senza risorse in più.</summary>
    public enum AiLevel { Facile = 0, Media = 1, Difficile = 2 }

    /// <summary>Parametri di una partita simulata senza interfaccia.</summary>
    public sealed class SimSettings
    {
        public int Seed = 1;
        /// <summary>Mappa fissa da <see cref="MapLibrary"/>.</summary>
        public string MapId = MapLibrary.ValleDelFalco;
        public string CivA = Civilizations.Grifone;
        public string CivB = Civilizations.Comuni;
        public AiLevel LevelA = AiLevel.Media, LevelB = AiLevel.Media;
        /// <summary>Stile di apertura dell'IA per squadra (vedi <c>SimMatch.BuildStyles</c>); -1 = quello scelto per la civiltà.</summary>
        public int StyleA = -1, StyleB = -1;
        /// <summary>Strategia completa (riga di <see cref="StrategyLibrary.Entry"/>) per squadra; ha la precedenza su stile e archivio. Serve all'evoluzione.</summary>
        public string GenomeA, GenomeB;
        /// <summary>Battaglia campale: eserciti schierati, tutte le unità sbloccate.</summary>
        public bool BattleMode;
        /// <summary>Se true l'IA non decide nulla: serve alle prove, dove i reggimenti ricevono solo gli ordini dati a mano.</summary>
        public bool NoAi;
        /// <summary>Squadre comandate da un giocatore umano: l'IA non le tocca e i gruppi non si raggruppano da soli.</summary>
        public bool HumanA, HumanB;
        /// <summary>L'IA comanda questa squadra?</summary>
        public bool AiControls(int team) { return !NoAi && !(team == 0 ? HumanA : HumanB); }
        public int BattleRegiments = 24;
        /// <summary>Battaglia campale con la stessa composizione per le due squadre (media delle quattro civiltà): misura solo i modificatori delle civiltà.</summary>
        public bool BattleSameMix;
        /// <summary>Passo di simulazione (s). Il gioco in tempo reale usa il passo dei fotogrammi, al massimo 0,1 s.</summary>
        public float Dt = 0.1f;
        /// <summary>Durata massima: oltre, la partita finisce in pareggio per tempo.</summary>
        /// <summary>Limite di durata in secondi simulati; 0 = nessun limite (la partita finisce solo con la distruzione di un Municipio). Solo le prove e le battaglie campali lo usano.</summary>
        public float MaxSeconds = 0f;
        /// <summary>Se true, raccoglie gli eventi per il replay (costa memoria: spento nelle campagne di test).</summary>
        public bool RecordEvents;
        public AiLevel LevelOf(int team) { return team == 0 ? LevelA : LevelB; }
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
        public SimBuilding TargetBuilding;
    }

    public sealed class SimTeam
    {
        public int Index;
        public CivDefinition Civ;
        public bool Eliminated;
        public float Food, Wood, Gold;
        public float FoodRate, WoodRate, GoldRate;
        /// <summary>Prezzi del commercio (0 cibo, 1 legno, 2 oro), 1 = base.</summary>
        public readonly float[] Price = { 1f, 1f, 1f };
        /// <summary>Totale ceduto con il commercio, per risorsa (statistiche).</summary>
        public readonly float[] Traded = new float[3];
        public float GetRes(int r) { return r == 0 ? Food : r == 1 ? Wood : Gold; }
        public void AddRes(int r, float v) { if (r == 0) Food += v; else if (r == 1) Wood += v; else Gold += v; }
        /// <summary>Cibo consumato al secondo dall'esercito.</summary>
        public float Upkeep;
        public Vec2 CapitalPos;
        public SimBuilding Municipio;
        public int Tier;
        public float TierTimeLeft;
        public float TierTotalTime;
        public int Soldiers, Regiments;
        /// <summary>Livelli dei potenziamenti del fabbro (vedi <see cref="GameRules.UpgradeName"/>) e ricerca in corso (-1 = nessuna).</summary>
        public readonly int[] Upgrade = new int[GameRules.UpgradeLines];
        public int ResearchLine = -1;
        /// <summary>Tecnologie dell'Università già ricercate e ricerca in corso (-1 = nessuna).</summary>
        public readonly bool[] Techs = new bool[GameRules.TechCount];
        /// <summary>Tecnologie in ricerca (una per tipo di edificio) e secondi rimanenti.</summary>
        public readonly bool[] TechRunning = new bool[GameRules.TechCount];
        public readonly float[] TechLeft = new float[GameRules.TechCount];
        public float ResearchLeft, ResearchTotal;
        /// <summary>Unità singole addestrate in attesa di essere raggruppate in un reggimento, per classe.</summary>
        public readonly int[] Pool = new int[UnitClasses.Count];
        /// <summary>Riserva: l'addestramento non scende sotto queste scorte (l'IA la usa quando risparmia per l'evoluzione del Municipio).</summary>
        public float ReserveFood, ReserveWood, ReserveGold;
        /// <summary>Reggimento in formazione per classe: le unità addestrate compaiono una a una e restano qui finché non si raggruppano.</summary>
        public readonly SimRegiment[] Forming = new SimRegiment[UnitClasses.Count];
        /// <summary>Se vero, quando il gruppo di una classe raggiunge un reggimento pieno questo si forma da solo.</summary>
        public bool AutoGroup;
        /// <summary>Punto di raduno: i reggimenti appena formati ci vanno da soli.</summary>
        public bool HasRally;
        public Vec2 Rally;
        public readonly List<SimRecruit> Queue = new List<SimRecruit>();
        /// <summary>Lavoratori in coda al Municipio, secondi rimasti per quello in addestramento, lavoratori persi.</summary>
        public int WorkerQueue;
        public float WorkerLeft;
        public int WorkersLost;
    }

    public enum WorkerState : byte { Idle = 0, Moving = 1, Building = 2 }

    /// <summary>Lavoratore: costruisce e ripara gli edifici della sua squadra. Non combatte.</summary>
    public sealed class SimWorker
    {
        public ushort Id;
        public int Team;
        public Vec2 Pos, PrevPos;
        public float Hp;
        public WorkerState State;
        /// <summary>Edificio a cui lavorare (0 = nessuno).</summary>
        public ushort Site;
        /// <summary>Destinazione finale e percorso (punti da raggiungere in ordine).</summary>
        public Vec2 Dest;
        public readonly List<Vec2> Path = new List<Vec2>();
        public int PathIndex;
        /// <summary>Direzione dello sguardo (radianti, per la grafica).</summary>
        public float Heading;
        public bool Dead;
    }

    public sealed class SimBuilding
    {
        public ushort Id;
        public int Team;
        public BuildingKind Kind;
        public Vec2 Pos;
        public float Hp, MaxHp, Radius;
        public bool Complete;
        public float BuildLeft, BuildTime;
        /// <summary>Indice del giacimento occupato (estrattori), -1 altrimenti.</summary>
        public int Deposit = -1;
        public bool Destroyed;
        /// <summary>Demolito dal proprietario (comando Demolisci).</summary>
        public bool Demolished;
        /// <summary>Fattoria: granaio (o Municipio) che la serve; null = non produce cibo.</summary>
        public SimBuilding Granary;
        /// <summary>Secondi alla prossima raffica (torri e castelli).</summary>
        public float FireTimer;
        /// <summary>Livello dell'estrattore (1–3) e miglioramento in corso (secondi rimasti e livello di arrivo, 0 = nessuno).</summary>
        public int Level = 1;
        public float UpgradeLeft, UpgradeTotal;
        public int UpgradeTo;
        /// <summary>Addestramento di unità singole (Municipio e Caserma): coda, unità in corso e secondi rimasti, autoproduzione (-1 = spenta).</summary>
        public readonly List<UnitClass> TrainQueue = new List<UnitClass>();
        public int Training = -1;
        public float TrainLeft;
        public int AutoClass = -1;
    }

    public sealed class SimRegiment
    {
        /// <summary>Formazione scelta (vedi <see cref="FormationKind"/>); i reggimenti nascono in linea.</summary>
        public FormationKind Kind;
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
        /// <summary>Pattuglia tra due punti, e tieni la posizione (non insegue oltre ~40 m dal punto).</summary>
        /// <summary>Secondi in cui l'ancora aspetta i soldati e secondi in cui il ritardo resta grande (anti-stallo contro gli ostacoli).</summary>
        public float WaitTimer, StuckTimer;
        public bool Patrol, PatrolToB, Hold;
        /// <summary>Reggimento in formazione (le unità addestrate si aggiungono una a una); l'IA non lo comanda finché non è raggruppato.</summary>
        public bool Forming;
        /// <summary>Transitorio: il reggimento si cura in questo passo economico (medicina).</summary>
        public bool Healing;
        public Vec2 PatrolA, PatrolB, HoldPos;
        public SimBuilding EnemyBuilding;
        // Percorso corrente sul terreno
        public List<Vec2> Path;
        public int PathIndex;
        public Vec2 PathGoal;
        public float PathTimer;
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
        /// <summary>Estrattori completati posseduti a fine partita.</summary>
        public int[] ExtractorsHeld = new int[2];
        public int[] FarmsHeld = new int[2];
        /// <summary>Ondate d'assalto lanciate per una corsia di aggiramento (non diretta), per squadra.</summary>
        public int[] Flanks = new int[2];
        /// <summary>Edifici completati a fine partita per squadra e tipo.</summary>
        /// <summary>Livelli dei potenziamenti del fabbro a fine partita, per squadra e linea.</summary>
        public int[,] Upgrades = new int[2, GameRules.UpgradeLines];
        /// <summary>Tecnologie completate a fine partita.</summary>
        public bool[,] Techs = new bool[2, GameRules.TechCount];
        public int[,] Buildings = new int[2, 14];
        /// <summary>Edifici completati in tutta la partita per squadra e tipo (compresi i distrutti).</summary>
        public int[,] BuildingsBuilt = new int[2, 14];
        /// <summary>Punti vita residui del Municipio (0..1).</summary>
        public float[] MunicipioHp = new float[2];
        public int[] FinalTier = new int[2];
        /// <summary>Danno inflitto, uccisioni, soldati persi e reggimenti reclutati per squadra e classe reclutata.</summary>
        public float[,] Damage = new float[2, UnitClasses.Count];
        public int[,] Kills = new int[2, UnitClasses.Count];
        public int[,] SoldiersLost = new int[2, UnitClasses.Count];
        public int[,] RegimentsRaised = new int[2, UnitClasses.Count];
        /// <summary>Gestione: scorte medie (cibo+legno+oro), quota media di edifici di produzione fermi.</summary>
        public float[] AvgStock = new float[2], IdleProducers = new float[2];
        /// <summary>Frazione media di edifici di produzione fermi pur potendo pagare un'unità che addestrano (risorse sprecate).</summary>
        public float[] IdleAfford = new float[2];
        /// <summary>Perché gli edifici restano fermi con risorse (frazione media degli edifici, somma delle due squadre / 2): 0 riserva per l'evoluzione, 1 coda bloccata da un'unità non pagabile, 2 nessun ordine.</summary>
        public float[] IdleWhy = new float[3];
        /// <summary>Massimo di unità vive sulla mappa (entrambe le squadre): misura del carico di simulazione.</summary>
        public int PeakUnits;
        /// <summary>Risorse cedute con il commercio in tutta la partita, per squadra.</summary>
        public float[] Traded = new float[2];
        /// <summary>Ritmo della partita, per squadra (s; -1 = mai): arrivo ai tier 2–4, primo danno al Municipio (sotto il 98%), Municipio sotto metà vita.</summary>
        public float[,] TierAt = new float[2, 5];
        public float[] TownHitAt = { -1f, -1f }, TownHalfAt = { -1f, -1f };
    }
}
