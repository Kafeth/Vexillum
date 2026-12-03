namespace Vexillum.Core
{
    /// <summary>
    /// Tipo di nodo di una regione. Il nome in minuscolo è usato nel formato replay.
    /// Segheria e miniera (d'oro) sono giacimenti infiniti da conquistare e tenere;
    /// il villaggio è terra fertile con molti posti per le fattorie.
    /// </summary>
    public enum RegionKind : byte
    {
        Villaggio = 0,
        Segheria = 1,
        Miniera = 2,
        Rocca = 3,
    }

    /// <summary>Costanti di gioco del prototipo (GDD sezioni 4–6). Da bilanciare.</summary>
    public static class GameRules
    {
        public const float MapSize = 1600f;
        public const int RegionGrid = 5;

        // Cattura dei nodi
        public const float CaptureRadius = 45f;
        public const float CaptureTimeNeutral = 12f;
        public const float CaptureTimeEnemy = 25f;
        /// <summary>Soldati minimi entro il raggio per far avanzare la cattura.</summary>
        public const int CaptureMinSoldiers = 20;

        // Economia: tre risorse. Il cibo viene dalle fattorie (costruibili in qualunque regione propria),
        // legno e oro dai giacimenti fissi della mappa.
        public const float StartFood = 600f;
        public const float StartWood = 400f;
        public const float StartGold = 300f;
        public const float FarmCostWood = 60f;
        public const float FarmBuildTime = 15f;
        /// <summary>Cibo al secondo prodotto da una fattoria in una regione collegata.</summary>
        public const float FarmFood = 1.5f;
        /// <summary>Fattorie già pronte nella capitale a inizio partita.</summary>
        public const int StartFarms = 2;

        // Morale
        public const float RoutThreshold = 25f;
        public const float RallyThreshold = 50f;
        public const float MoraleRecoveryPerSecond = 1.5f;
        public const float MoraleLossPerCasualtyFraction = 120f;
        public const float MoraleLossOutOfSupplyPerSecond = 0.25f;
        public const float MoraleLossStarvingPerSecond = 0.5f;

        // Municipio e tier
        public const int StartTier = 1;
        public const int MaxTier = 4;

        // Combattimento
        public const float EngageDistance = 45f;
        public const float SoldierSpacing = 1.4f;
        public const float CavalrySpacing = 2.6f;

        // Replay
        public const float ReplaySampleInterval = 0.5f;
        public const float ReplaySegmentSeconds = 10f;

        /// <summary>
        /// Tier del municipio che sblocca una classe. Uguale per tutte le civiltà:
        /// 1 fanteria e arcieri, 2 picchieri, 3 cavalleria, 4 unità speciale.
        /// </summary>
        public static int TierOf(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.Fanteria:
                case UnitClass.Arcieri: return 1;
                case UnitClass.Picchieri: return 2;
                case UnitClass.Cavalleria: return 3;
                default: return 4;
            }
        }

        /// <summary>Costo e durata dell'evoluzione del municipio al tier indicato (2–4). Uguali per tutte le civiltà.</summary>
        public static bool TierUpgrade(int toTier, out float food, out float wood, out float iron, out float seconds)
        {
            switch (toTier)
            {
                case 2: food = 300f; wood = 250f; iron = 100f; seconds = 45f; return true;
                case 3: food = 600f; wood = 400f; iron = 300f; seconds = 75f; return true;
                case 4: food = 900f; wood = 600f; iron = 600f; seconds = 105f; return true;
                default: food = wood = iron = seconds = 0f; return false;
            }
        }

        public static string TierName(int tier)
        {
            switch (tier)
            {
                case 1: return "Borgo";
                case 2: return "Castello";
                case 3: return "Città murata";
                default: return "Capitale";
            }
        }

        /// <summary>
        /// Produzione al secondo del nodo di una regione, fattorie escluse: cibo, legno, oro.
        /// Il cibo dei nodi è solo quello di base della capitale; il resto viene dalle fattorie.
        /// </summary>
        public static void Production(RegionKind kind, bool capital, out float food, out float wood, out float gold)
        {
            if (capital)
            {
                food = 2f; wood = 1.5f; gold = 1f;
                return;
            }
            switch (kind)
            {
                case RegionKind.Segheria: food = 0f; wood = 3f; gold = 0f; break;
                case RegionKind.Miniera: food = 0f; wood = 0f; gold = 2f; break;
                case RegionKind.Rocca: food = 0f; wood = 1f; gold = 1f; break;
                default: food = 0f; wood = 0f; gold = 0f; break;
            }
        }

        /// <summary>Posti per fattorie in una regione.</summary>
        public static int FarmSlots(RegionKind kind, bool capital)
        {
            if (capital) return 4;
            return kind == RegionKind.Villaggio ? 6 : 2;
        }

        public static string KindName(RegionKind kind)
        {
            switch (kind)
            {
                case RegionKind.Villaggio: return "villaggio";
                case RegionKind.Segheria: return "segheria";
                case RegionKind.Miniera: return "miniera";
                default: return "rocca";
            }
        }

        public static string ClassName(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.Fanteria: return "fanteria";
                case UnitClass.Picchieri: return "picchieri";
                case UnitClass.Arcieri: return "arcieri";
                case UnitClass.Cavalleria: return "cavalleria";
                default: return "speciale";
            }
        }

        public static string ModeName(RegimentMode m)
        {
            switch (m)
            {
                case RegimentMode.Fermo: return "fermo";
                case RegimentMode.Marcia: return "marcia";
                case RegimentMode.Combattimento: return "combattimento";
                default: return "rotta";
            }
        }
    }
}
