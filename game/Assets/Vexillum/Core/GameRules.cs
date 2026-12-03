namespace Vexillum.Core
{
    /// <summary>Tipo di edificio. Il valore numerico è usato nel formato replay: non cambiarlo.</summary>
    public enum BuildingKind : byte
    {
        /// <summary>Edificio principale: uno per squadra, si evolve di tier. Se cade, la squadra perde.</summary>
        Municipio = 0,
        /// <summary>Produce cibo, costruibile quasi ovunque.</summary>
        Fattoria = 1,
        /// <summary>Estrattore di legno, solo su un giacimento di legno.</summary>
        Segheria = 2,
        /// <summary>Estrattore d'oro, solo su un giacimento d'oro.</summary>
        Miniera = 3,
    }

    /// <summary>Tipo di giacimento sulla mappa (infinito: conta chi ci costruisce sopra e lo tiene).</summary>
    public enum DepositKind : byte
    {
        Legno = 0,
        Oro = 1,
    }

    /// <summary>Costanti di gioco del prototipo (GDD sezioni 4–6). Da bilanciare.</summary>
    public static class GameRules
    {
        // ───────── Economia: tre risorse ─────────
        // Il cibo viene dalle fattorie (costruibili liberamente), legno e oro dai giacimenti fissi della mappa
        // tramite estrattori da costruire e difendere.
        public const float StartFood = 600f;
        public const float StartWood = 400f;
        public const float StartGold = 300f;

        // Produzione di base del Municipio (al secondo)
        public const float TownFood = 2f, TownWood = 1.5f, TownGold = 1f;

        // ───────── Edifici ─────────
        public const float MunicipioHp = 20000f, FattoriaHp = 800f, SegheriaHp = 1500f, MineHp = 1500f;
        public const float MunicipioRadius = 14f, BuildingRadius = 5f;
        public const float FarmCostWood = 60f, FarmBuildTime = 15f, FarmFood = 1.5f;
        public const float SawmillCostWood = 80f, SawmillBuildTime = 20f, SawmillWood = 3f;
        public const float MineCostWood = 100f, MineBuildTime = 20f, MineGold = 2f;
        /// <summary>Fattorie massime per squadra (freno di sicurezza: nel gioco il vero freno è il costo e il rischio).</summary>
        public const int MaxFarms = 24;
        /// <summary>Distanza minima tra i centri di due edifici (m).</summary>
        public const float BuildingSpacing = 11f;
        /// <summary>Per costruire un edificio e portarlo avanti serve un reggimento amico entro questo raggio (m), con almeno <see cref="BuilderMinSoldiers"/> soldati.</summary>
        public const float BuilderRadius = 45f;
        public const int BuilderMinSoldiers = 20;
        /// <summary>Le fattorie vicino al proprio Municipio completato (m) non richiedono presenza di truppe.</summary>
        public const float FarmSafeRadius = 110f;
        /// <summary>Un edificio in costruzione parte da questa frazione dei punti vita e cresce fino al massimo.</summary>
        public const float BuildingStartHpFraction = 0.35f;
        /// <summary>Le armi in mischia fanno questa frazione del danno contro gli edifici, le frecce molto meno.</summary>
        public const float BuildingMeleeFactor = 0.5f, BuildingArrowFactor = 0.15f;
        /// <summary>Distanza dal bordo di un edificio oltre la quale un reggimento non lo attacca da solo (m).</summary>
        public const float BuildingEngageDistance = 25f;

        // ───────── Terreno ─────────
        /// <summary>Altezza (m) da cui un punto è montagna impraticabile.</summary>
        public const float MountainHeight = 45f;
        /// <summary>Pendenza (dislivello su distanza) da cui il terreno è impraticabile.</summary>
        public const float CliffGrade = 0.75f;
        /// <summary>Vantaggio d'altura: ±15% di danno ogni 10 m di dislivello, fino a ±15%.</summary>
        public const float HeightAdvantagePer10m = 0.15f;
        public const float HeightAdvantageMax = 0.15f;

        // ───────── Municipio e tier ─────────
        public const int StartTier = 1;
        public const int MaxTier = 4;

        // ───────── Combattimento ─────────
        public const float EngageDistance = 45f;
        public const float SoldierSpacing = 1.4f;
        public const float CavalrySpacing = 2.6f;

        // ───────── Replay ─────────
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
        public static bool TierUpgrade(int toTier, out float food, out float wood, out float gold, out float seconds)
        {
            switch (toTier)
            {
                case 2: food = 300f; wood = 250f; gold = 100f; seconds = 45f; return true;
                case 3: food = 600f; wood = 400f; gold = 300f; seconds = 75f; return true;
                case 4: food = 900f; wood = 600f; gold = 600f; seconds = 105f; return true;
                default: food = wood = gold = seconds = 0f; return false;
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

        public static float BuildingMaxHp(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return MunicipioHp;
                case BuildingKind.Fattoria: return FattoriaHp;
                case BuildingKind.Segheria: return SegheriaHp;
                default: return MineHp;
            }
        }

        public static float BuildingRadiusOf(BuildingKind k) { return k == BuildingKind.Municipio ? MunicipioRadius : BuildingRadius; }

        /// <summary>Costo in legno e durata di costruzione (il Municipio non si costruisce: esiste dall'inizio).</summary>
        public static void BuildingCost(BuildingKind k, out float wood, out float seconds)
        {
            switch (k)
            {
                case BuildingKind.Fattoria: wood = FarmCostWood; seconds = FarmBuildTime; break;
                case BuildingKind.Segheria: wood = SawmillCostWood; seconds = SawmillBuildTime; break;
                case BuildingKind.Miniera: wood = MineCostWood; seconds = MineBuildTime; break;
                default: wood = 0f; seconds = 0f; break;
            }
        }

        public static string BuildingName(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return "municipio";
                case BuildingKind.Fattoria: return "fattoria";
                case BuildingKind.Segheria: return "segheria";
                default: return "miniera";
            }
        }

        public static string DepositName(DepositKind k) { return k == DepositKind.Legno ? "legno" : "oro"; }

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
                default: return "combattimento";
            }
        }
    }
}
