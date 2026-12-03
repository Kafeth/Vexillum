namespace Vexillum.Core
{
    /// <summary>
    /// Le quattro classi base più l'unità speciale della civiltà (tier 4).
    /// Il valore numerico è usato nel formato replay: non cambiarlo.
    /// </summary>
    public enum UnitClass : byte
    {
        Fanteria = 0,
        Picchieri = 1,
        Arcieri = 2,
        Cavalleria = 3,
        /// <summary>Unità propria della civiltà; si comporta come la classe base indicata da <see cref="UnitStats.Archetype"/>.</summary>
        Speciale = 4,
        /// <summary>Arma d'assedio: abbatte gli edifici (tier 2). Per comportamento e formazione si comporta come la fanteria.</summary>
        Ariete = 5,
        /// <summary>Arma d'assedio a lungo raggio con danno ad area (tier 3).</summary>
        Mangano = 6,
        /// <summary>Arma d'assedio anti-assedio: tiro singolo preciso, devastante contro arieti e mangani (tier 3).</summary>
        Balista = 7,
    }

    public static class UnitClasses
    {
        /// <summary>Classi reclutabili per civiltà (4 base + speciale).</summary>
        public const int Count = 8;
        /// <summary>Classi base, che determinano comportamento e aspetto.</summary>
        public const int BaseCount = 4;
    }

    /// <summary>Stato di un reggimento. Il valore numerico è usato nel formato replay: non cambiarlo.</summary>
    public enum RegimentMode : byte
    {
        Fermo = 0,
        Marcia = 1,
        Combattimento = 2,
    }

    /// <summary>Statistiche di una classe di unità per una civiltà, già con i modificatori applicati.</summary>
    public struct UnitStats
    {
        /// <summary>Soldati per reggimento.</summary>
        public int RegimentSize;
        public float Health;
        /// <summary>Danno in mischia per colpo.</summary>
        public float MeleeDamage;
        /// <summary>Secondi tra due colpi in mischia.</summary>
        public float MeleeInterval;
        /// <summary>Distanza di colpo in mischia (m).</summary>
        public float MeleeRange;
        /// <summary>Velocità di marcia (m/s).</summary>
        public float Speed;
        /// <summary>Moltiplicatore aggiuntivo del danno al primo impatto dopo una corsa (0 = nessuna carica).</summary>
        public float ChargeBonus;
        /// <summary>Moltiplicatore del danno contro la cavalleria (1 = neutro).</summary>
        public float BonusVsCavalry;
        /// <summary>Danno della freccia (0 = nessun tiro).</summary>
        public float RangedDamage;
        /// <summary>Gittata massima (m).</summary>
        public float RangedRange;
        /// <summary>Secondi tra due tiri.</summary>
        public float RangedInterval;
        /// <summary>Dispersione del tiro come frazione della distanza.</summary>
        public float Spread;
        /// <summary>Secondi di addestramento.</summary>
        public float RecruitTime;
        public float CostFood;
        public float CostWood;
        public float CostGold;
        /// <summary>Grano consumato al secondo da ogni soldato.</summary>
        public float UpkeepFood;
        /// <summary>Classe base di cui l'unità usa comportamento, formazione e aspetto (per le classi base è la classe stessa).</summary>
        public UnitClass Archetype;
        /// <summary>Livello del municipio richiesto (1–4).</summary>
        public int Tier;

        /// <summary>Raggio (m) del danno ad area dei proiettili; 0 = colpo singolo.</summary>
        public float Splash;
        /// <summary>Moltiplicatore del danno contro gli edifici (0 = neutro, come 1). Si applica dopo i fattori generali di mischia e frecce.</summary>
        public float BuildingMul;
        /// <summary>Moltiplicatore del danno contro i soldati (0 = neutro, come 1).</summary>
        public float UnitMul;
        /// <summary>Moltiplicatore del danno contro le armi d'assedio nemiche, a colpo singolo (0 = neutro, come 1).</summary>
        public float SiegeMul;

        public float BuildingFactor { get { return BuildingMul > 0f ? BuildingMul : 1f; } }
        public float UnitFactor { get { return UnitMul > 0f ? UnitMul : 1f; } }
        public float SiegeFactor { get { return SiegeMul > 0f ? SiegeMul : 1f; } }
        public bool IsSiege { get { return BuildingMul > 1f; } }

        public bool IsRanged { get { return RangedDamage > 0f; } }
        public bool IsCavalry { get { return Archetype == UnitClass.Cavalleria; } }
    }
}
