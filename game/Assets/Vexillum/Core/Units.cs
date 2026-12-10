namespace Vexillum.Core
{
    /// <summary>
    /// Formazione di un reggimento (GDD 6.5). Linea per tutti; colonna di marcia (più veloce fuori dal combattimento, più vulnerabile)
    /// per tutti tranne l'assedio; quadrato (lento, regge la cavalleria, soffre i tiri) per fanteria e picchieri; cuneo (carica più
    /// forte, fianchi esposti) per la cavalleria; ordine sparso (spaziatura larga: meno colpi dalle frecce, debole in mischia) per i tiratori.
    /// </summary>
    public enum FormationKind : byte { Linea = 0, Colonna = 1, Quadrato = 2, Cuneo = 3, Sparso = 4 }

    /// <summary>
    /// Le quattro classi base più l'unità speciale della civiltà (tier 4).
    /// Il valore numerico è usato nel formato replay: non cambiarlo.
    /// </summary>
    public enum UnitClass : byte
    {
        /// <summary>Fanteria pesante: corazzata, regge la linea.</summary>
        FanteriaPesante = 0,
        Picchieri = 1,
        Arcieri = 2,
        /// <summary>Cavalleria pesante: carica devastante, corazzata.</summary>
        CavalleriaPesante = 3,
        /// <summary>Unità propria della civiltà; si comporta come la classe base indicata da <see cref="UnitStats.Archetype"/>.</summary>
        Speciale = 4,
        /// <summary>Arma d'assedio: abbatte gli edifici (tier 2). Per comportamento e formazione si comporta come la fanteria.</summary>
        Ariete = 5,
        /// <summary>Arma d'assedio a lungo raggio con danno ad area (tier 3).</summary>
        Mangano = 6,
        /// <summary>Arma d'assedio anti-assedio: tiro singolo preciso, devastante contro arieti e mangani (tier 3).</summary>
        Balista = 7,
        /// <summary>Fanteria leggera: veloce, economica, ottima contro gli edifici.</summary>
        FanteriaLeggera = 8,
        /// <summary>Balestrieri: tiro lento e perforante, per abbattere la fanteria e la cavalleria pesanti.</summary>
        Balestrieri = 9,
        /// <summary>Cavalleria leggera: velocissima, per inseguire arcieri e distruggere le armi d'assedio.</summary>
        CavalleriaLeggera = 10,
        /// <summary>Arcieri a cavallo: tiratori mobili, fragili e costosi.</summary>
        ArcieriACavallo = 11,
        /// <summary>Esploratore a cavallo: non combatte, vede lontano e sopra le alture (Municipio e Scuderia, tier 1).</summary>
        Esploratore = 12,
    }

    public static class UnitClasses
    {
        /// <summary>Classi reclutabili per civiltà (base, assedio, varianti leggere e speciale).</summary>
        public const int Count = 13;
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
        /// <summary>Riduzione del danno subito da frecce, mischia e pietre (0–0,8); le armi d'assedio e i potenziamenti del fabbro la modificano.</summary>
        public float Armor;
        /// <summary>Quota di corazza nemica ignorata dai colpi di questa unità (0–1).</summary>
        public float Pierce;

        public float BuildingFactor { get { return BuildingMul > 0f ? BuildingMul : 1f; } }
        public float UnitFactor { get { return UnitMul > 0f ? UnitMul : 1f; } }
        public float SiegeFactor { get { return SiegeMul > 0f ? SiegeMul : 1f; } }
        public bool IsSiege { get { return BuildingMul > 1f; } }

        public bool IsRanged { get { return RangedDamage > 0f; } }
        public bool IsCavalry { get { return Archetype == UnitClass.CavalleriaPesante; } }
    }
}
