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
    }

    public static class UnitClasses
    {
        /// <summary>Classi reclutabili per civiltà (4 base + speciale).</summary>
        public const int Count = 5;
        /// <summary>Classi base, che determinano comportamento e aspetto.</summary>
        public const int BaseCount = 4;
    }

    /// <summary>Stato di un reggimento. Il valore numerico è usato nel formato replay: non cambiarlo.</summary>
    public enum RegimentMode : byte
    {
        Fermo = 0,
        Marcia = 1,
        Combattimento = 2,
        Rotta = 3,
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
        /// <summary>Morale iniziale e massimo (0–100).</summary>
        public float MoraleMax;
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

        public bool IsRanged { get { return RangedDamage > 0f; } }
        public bool IsCavalry { get { return Archetype == UnitClass.Cavalleria; } }
    }
}
