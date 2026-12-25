using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>Livello dell'IA: cambia reattività, decisione e cura dell'economia, senza risorse in più.</summary>
    public enum AiLevel { Facile = 0, Media = 1, Difficile = 2 }

    /// <summary>Un giocatore di una partita a squadre: civiltà, chi lo comanda e lato (alleanza).</summary>
    public sealed class SimPlayer
    {
        public string Civ = Civilizations.Grifone;
        public AiLevel Level = AiLevel.Media;
        public bool Human;
        /// <summary>Lato: 0 ovest, 1 est. I giocatori dello stesso lato sono alleati.</summary>
        public int Side;
        public int Style = -1;
        public string Genome;
        /// <summary>IA senza diagnosi dei bisogni (solo per le misure).</summary>
        public bool Legacy;
        /// <summary>IA com'era prima delle correzioni di dicembre 2026 (espansione, lavoratori al sicuro, assedio): solo per le misure A/B.</summary>
        public bool Classic;
        /// <summary>IA com'era prima della spinta all'aggressività (incursioni precoci, ondate continue): solo per le misure A/B.</summary>
        public bool Calm;
        /// <summary>IA senza formazioni (come prima di dicembre 2026): solo per le misure A/B.</summary>
        public bool NoForm;
    }

    /// <summary>Parametri di una partita simulata senza interfaccia.</summary>
    public sealed class SimSettings
    {
        /// <summary>Giocatori massimi (4 contro 4).</summary>
        public const int MaxPlayers = 8;
        /// <summary>
        /// Partita a squadre: un elemento per giocatore, con i lati alternati (indice pari ovest, dispari est), così il giocatore 0 e il 1
        /// sono avversari come nel 1 contro 1. null = 1 contro 1 descritto dai campi A/B.
        /// </summary>
        public SimPlayer[] Players;
        public int PlayerCount { get { return Players != null ? Players.Length : 2; } }
        /// <summary>Giocatori per lato (1 nel 1 contro 1, fino a 4).</summary>
        public int PerSide { get { return Math.Max(1, PlayerCount / 2); } }
        public string CivOf(int p) { return Players != null ? Players[p].Civ : (p == 0 ? CivA : CivB); }
        public bool HumanOf(int p) { return Players != null ? Players[p].Human : (p == 0 ? HumanA : HumanB); }
        public int SideOfPlayer(int p) { return Players != null ? Players[p].Side : p; }
        public int StyleOf(int p) { return Players != null ? Players[p].Style : (p == 0 ? StyleA : StyleB); }
        public string GenomeOf(int p) { return Players != null ? Players[p].Genome : (p == 0 ? GenomeA : GenomeB); }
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
        /// <summary>Solo per le prove dei ruoli delle unità: tutti vedono tutto (niente nebbia, niente bisogno di vedette per i tiratori).</summary>
        public bool RevealAll;
        /// <summary>Squadre comandate da un giocatore umano: l'IA non le tocca e i gruppi non si raggruppano da soli.</summary>
        public bool HumanA, HumanB;
        /// <summary>Se true l'IA della squadra ignora la diagnosi dei bisogni (cibo/legno/oro): serve a misurarne l'effetto.</summary>
        public bool LegacyA, LegacyB;
        public bool Legacy(int team) { return Players != null ? Players[team].Legacy : (team == 0 ? LegacyA : LegacyB); }
        /// <summary>Se true l'IA della squadra gioca com'era prima delle correzioni di dicembre 2026 (vedi SimMatch.Expand.cs): serve alle misure A/B.</summary>
        public bool ClassicA, ClassicB;
        public bool Classic(int team) { return Legacy(team) || (Players != null ? Players[team].Classic : (team == 0 ? ClassicA : ClassicB)); }
        /// <summary>Se true l'IA della squadra gioca com'era prima della spinta all'aggressività (vedi SimMatch.Aggro.cs): serve alle misure A/B.</summary>
        public bool CalmA, CalmB;
        public bool Calm(int team) { return Classic(team) || (Players != null ? Players[team].Calm : (team == 0 ? CalmA : CalmB)); }
        /// <summary>Se true l'IA della squadra non cambia formazione (come prima di dicembre 2026): serve alle misure A/B (<c>levels --noform</c>).</summary>
        public bool NoFormA, NoFormB;
        public bool NoForm(int team) { return Classic(team) || (Players != null ? Players[team].NoForm : (team == 0 ? NoFormA : NoFormB)); }
        /// <summary>L'IA comanda questa squadra?</summary>
        public bool AiControls(int team) { return !NoAi && !HumanOf(team); }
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
        public AiLevel LevelOf(int team) { return Players != null ? Players[team].Level : (team == 0 ? LevelA : LevelB); }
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
        /// <summary>Lato (alleanza): 0 ovest, 1 est. Nel 1 contro 1 coincide con l'indice.</summary>
        public int Side;
        public CivDefinition Civ;
        public bool Eliminated;
        /// <summary>Secondo della partita in cui il giocatore è stato eliminato.</summary>
        public float EliminatedAt;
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
        /// <summary>Costo intero del cantiere (legno, oro): si consuma man mano che la costruzione avanza (stile Planetary Annihilation).</summary>
        public float CostWood, CostGold;
        /// <summary>Addestramento di unità singole (Municipio e Caserma): coda, unità in corso, secondi rimasti e durata intera.
        /// Il costo dell'unità in corso si consuma man mano che l'addestramento avanza.</summary>
        public readonly List<UnitClass> TrainQueue = new List<UnitClass>();
        public int Training = -1;
        public float TrainLeft, TrainTotal;
        /// <summary>
        /// Produzione automatica (dicembre 2026): il primo clic la accende vuota, poi ogni clic su un'unità la aggiunge alla sequenza,
        /// che si ripete in ordine (2 clic su A e 1 su B = A, A, B, A, A, B…). <see cref="AutoIndex"/> è la prossima voce.
        /// </summary>
        public bool AutoOn;
        public readonly List<UnitClass> AutoPattern = new List<UnitClass>();
        public int AutoIndex;
        /// <summary>Prossima classe dell'autoproduzione, -1 se spenta o vuota.</summary>
        public int AutoClass { get { return AutoOn && AutoPattern.Count > 0 ? (int)AutoPattern[AutoIndex % AutoPattern.Count] : -1; } }
        /// <summary>Punto di raduno di questo edificio: ci vanno solo le unità (o i lavoratori, per il Municipio) che escono da qui.</summary>
        public bool HasRally;
        public Vec2 Rally;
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
        /// <summary>Istante dell'ultimo cambio di formazione deciso dall'IA (isteresi).</summary>
        public float FormChangedAt = -1000f;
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
        public SimResult() : this(2) { }
        public SimResult(int n)
        {
            SoldiersLeft = new int[n]; ExtractorsHeld = new int[n]; FarmsHeld = new int[n]; Flanks = new int[n];
            Upgrades = new int[n, GameRules.UpgradeLines]; Techs = new bool[n, GameRules.TechCount]; Buildings = new int[n, 14]; BuildingsBuilt = new int[n, 14];
            MunicipioHp = new float[n]; FinalTier = new int[n];
            Damage = new float[n, UnitClasses.Count]; Kills = new int[n, UnitClasses.Count]; SoldiersLost = new int[n, UnitClasses.Count]; RegimentsRaised = new int[n, UnitClasses.Count];
            AvgStock = new float[n]; IdleProducers = new float[n]; IdleAfford = new float[n]; Traded = new float[n]; TierAt = new float[n, 5];
            TownHitAt = new float[n]; TownHalfAt = new float[n];
            FirstHitAt = new float[n]; WorkersLost = new int[n]; BuildingsLost = new int[n];
            for (int i = 0; i < n; i++) { TownHitAt[i] = -1f; TownHalfAt[i] = -1f; FirstHitAt[i] = -1f; }
        }
        /// <summary>Lato vincitore (nel 1 contro 1 coincide con la squadra), -1 per pareggio.</summary>
        public int Winner = -1;
        public float Time;
        public string Reason = "";
        public bool TimedOut;
        public int[] SoldiersLeft;
        /// <summary>Estrattori completati posseduti a fine partita.</summary>
        public int[] ExtractorsHeld;
        public int[] FarmsHeld;
        /// <summary>Ondate d'assalto lanciate per una corsia di aggiramento (non diretta), per squadra.</summary>
        public int[] Flanks;
        /// <summary>Edifici completati a fine partita per squadra e tipo.</summary>
        /// <summary>Livelli dei potenziamenti del fabbro a fine partita, per squadra e linea.</summary>
        public int[,] Upgrades;
        /// <summary>Tecnologie completate a fine partita.</summary>
        public bool[,] Techs;
        public int[,] Buildings;
        /// <summary>Edifici completati in tutta la partita per squadra e tipo (compresi i distrutti).</summary>
        public int[,] BuildingsBuilt;
        /// <summary>Punti vita residui del Municipio (0..1).</summary>
        public float[] MunicipioHp;
        public int[] FinalTier;
        /// <summary>Danno inflitto, uccisioni, soldati persi e reggimenti reclutati per squadra e classe reclutata.</summary>
        public float[,] Damage;
        public int[,] Kills;
        public int[,] SoldiersLost;
        public int[,] RegimentsRaised;
        /// <summary>Gestione: scorte medie (cibo+legno+oro), quota media di edifici di produzione fermi.</summary>
        public float[] AvgStock, IdleProducers;
        /// <summary>Frazione media di edifici di produzione fermi pur potendo pagare un'unità che addestrano (risorse sprecate).</summary>
        public float[] IdleAfford;
        /// <summary>Perché gli edifici restano fermi con risorse (frazione media degli edifici, somma delle due squadre / 2): 0 riserva per l'evoluzione, 1 coda bloccata da un'unità non pagabile, 2 nessun ordine.</summary>
        public float[] IdleWhy = new float[3];
        /// <summary>Massimo di unità vive sulla mappa (entrambe le squadre): misura del carico di simulazione.</summary>
        public int PeakUnits;
        /// <summary>Risorse cedute con il commercio in tutta la partita, per squadra.</summary>
        public float[] Traded;
        /// <summary>Ritmo della partita, per squadra (s; -1 = mai): arrivo ai tier 2–4, primo danno al Municipio (sotto il 98%), Municipio sotto metà vita.</summary>
        public float[,] TierAt;
        public float[] TownHitAt, TownHalfAt;
        /// <summary>Pressione subita, per squadra: primo danno nemico a un suo edificio qualsiasi (s; -1 = mai), lavoratori ed edifici persi.</summary>
        public float[] FirstHitAt;
        public int[] WorkersLost, BuildingsLost;
    }
}
