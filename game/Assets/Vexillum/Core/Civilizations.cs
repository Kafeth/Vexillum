using System;

namespace Vexillum.Core
{
    /// <summary>
    /// Definizione di una civiltà: nomi delle unità, statistiche con i modificatori già applicati,
    /// modificatori economici e preferenze dell'IA. Valori di partenza dal GDD (sezione 7), da bilanciare.
    /// </summary>
    public sealed class CivDefinition
    {
        public string Id;
        public string Name;
        public string Specialty;
        public string Description;
        /// <summary>Nomi delle unità, indicizzati per <see cref="UnitClass"/> (5 voci, l'ultima è l'unità speciale).</summary>
        public string[] UnitNames = new string[UnitClasses.Count];
        /// <summary>Statistiche finali, indicizzate per <see cref="UnitClass"/>.</summary>
        public UnitStats[] Units = new UnitStats[UnitClasses.Count];
        /// <summary>Descrizione breve dell'unità speciale.</summary>
        public string SpecialDescription = "";
        public float FoodProduction = 1f;
        public float WoodProduction = 1f;
        public float GoldProduction = 1f;
        public float UpkeepMultiplier = 1f;
        /// <summary>Pesi della composizione preferita dall'IA, indicizzati per <see cref="UnitClass"/>.</summary>
        public float[] AiComposition = { 0.2f, 0.2f, 0.2f, 0.2f, 0.2f };

        public UnitStats Stats(UnitClass c) { return Units[(int)c]; }
        public string UnitName(UnitClass c) { return UnitNames[(int)c]; }
    }

    public static class Civilizations
    {
        public const string Grifone = "grifone";
        public const string Comuni = "comuni";
        public const string Selvascura = "selvascura";
        public const string Aldria = "aldria";

        static CivDefinition[] _all;

        public static CivDefinition[] All
        {
            get
            {
                if (_all == null) _all = Build();
                return _all;
            }
        }

        public static CivDefinition Get(string id)
        {
            foreach (var c in All)
                if (c.Id == id) return c;
            throw new ArgumentException("Civiltà sconosciuta: " + id);
        }

        public static int IndexOf(string id)
        {
            var all = All;
            for (int i = 0; i < all.Length; i++)
                if (all[i].Id == id) return i;
            return -1;
        }

        /// <summary>Statistiche base comuni a tutte le civiltà (GDD 6.3), con archetipo e tier.</summary>
        public static UnitStats BaseStats(UnitClass c)
        {
            var s = RawBaseStats(c);
            s.Archetype = c;
            s.Tier = GameRules.TierOf(c);
            return s;
        }

        static UnitStats RawBaseStats(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.Fanteria:
                    return new UnitStats
                    {
                        RegimentSize = 200, Health = 100f, MeleeDamage = 12f, MeleeInterval = 1.2f, MeleeRange = 1.6f,
                        Speed = 3.2f, ChargeBonus = 0f, BonusVsCavalry = 1f, RecruitTime = 20f,
                        CostFood = 120f, CostWood = 0f, CostGold = 60f, UpkeepFood = 0.0015f,
                    };
                case UnitClass.Picchieri:
                    return new UnitStats
                    {
                        RegimentSize = 200, Health = 90f, MeleeDamage = 10f, MeleeInterval = 1.4f, MeleeRange = 2.6f,
                        Speed = 2.8f, ChargeBonus = 0f, BonusVsCavalry = 2f, RecruitTime = 20f,
                        CostFood = 110f, CostWood = 40f, CostGold = 30f, UpkeepFood = 0.0015f,
                    };
                case UnitClass.Arcieri:
                    return new UnitStats
                    {
                        RegimentSize = 150, Health = 70f, MeleeDamage = 5f, MeleeInterval = 1.4f, MeleeRange = 1.4f,
                        Speed = 3.2f, ChargeBonus = 0f, BonusVsCavalry = 1f,
                        RangedDamage = 9f, RangedRange = 90f, RangedInterval = 3f, Spread = 0.06f, RecruitTime = 22f,
                        CostFood = 90f, CostWood = 90f, CostGold = 0f, UpkeepFood = 0.0015f,
                    };
                default:
                    return new UnitStats
                    {
                        RegimentSize = 80, Health = 160f, MeleeDamage = 18f, MeleeInterval = 1.4f, MeleeRange = 1.8f,
                        Speed = 8f, ChargeBonus = 1f, BonusVsCavalry = 1f, RecruitTime = 30f,
                        CostFood = 160f, CostWood = 0f, CostGold = 120f, UpkeepFood = 0.004f,
                    };
            }
        }

        static string SiegeSuffix(string id)
        {
            switch (id)
            {
                case Grifone: return "dell'Ordine";
                case Comuni: return "comunali";
                case Selvascura: return "del clan";
                default: return "regi";
            }
        }

        /// <summary>Arieti (abbattono gli edifici, quasi inutili contro i soldati), mangani (pietre ad area contro i soldati ammassati, lenti e fragili) e baliste (dardo singolo preciso, anti-assedio).</summary>
        static UnitStats SiegeStats(UnitClass c)
        {
            UnitStats s;
            if (c == UnitClass.Ariete)
                s = new UnitStats
                {
                    RegimentSize = 12, Health = 220f, MeleeDamage = 22f, MeleeInterval = 2.2f, MeleeRange = 3.0f,
                    Speed = 2.4f, BonusVsCavalry = 1f, BuildingMul = 8f, UnitMul = 0.3f, RecruitTime = 28f,
                    CostFood = 100f, CostWood = 180f, CostGold = 60f, UpkeepFood = 0.004f,
                };
            else if (c == UnitClass.Balista)
                s = new UnitStats
                {
                    RegimentSize = 10, Health = 90f, MeleeDamage = 4f, MeleeInterval = 1.5f, MeleeRange = 1.4f,
                    Speed = 2.2f, BonusVsCavalry = 1f, RangedDamage = 40f, RangedRange = 130f, RangedInterval = 4f, Spread = 0.03f,
                    SiegeMul = 5f, RecruitTime = 30f,
                    CostFood = 80f, CostWood = 200f, CostGold = 100f, UpkeepFood = 0.004f,
                };
            else
                s = new UnitStats
                {
                    RegimentSize = 20, Health = 80f, MeleeDamage = 4f, MeleeInterval = 1.5f, MeleeRange = 1.4f,
                    Speed = 1.9f, BonusVsCavalry = 1f, RangedDamage = 60f, RangedRange = 150f, RangedInterval = 9f, Spread = 0.08f,
                    Splash = 7f, BuildingMul = 5f, RecruitTime = 34f,
                    CostFood = 120f, CostWood = 220f, CostGold = 140f, UpkeepFood = 0.004f,
                };
            s.Archetype = UnitClass.Fanteria;
            s.Tier = GameRules.TierOf(c);
            return s;
        }

        static CivDefinition NewCiv(string id, string name, string specialty, string description, string[] unitNames)
        {
            var civ = new CivDefinition { Id = id, Name = name, Specialty = specialty, Description = description, UnitNames = unitNames };
            for (int i = 0; i < UnitClasses.BaseCount; i++) civ.Units[i] = BaseStats((UnitClass)i);
            // Armi d'assedio: uguali per tutte le civiltà, con nomi propri
            civ.Units[(int)UnitClass.Ariete] = SiegeStats(UnitClass.Ariete);
            civ.Units[(int)UnitClass.Mangano] = SiegeStats(UnitClass.Mangano);
            civ.Units[(int)UnitClass.Balista] = SiegeStats(UnitClass.Balista);
            if (unitNames.Length == 5)
            {
                var full = new string[UnitClasses.Count];
                Array.Copy(unitNames, full, 5);
                full[(int)UnitClass.Ariete] = "Arieti " + SiegeSuffix(id);
                full[(int)UnitClass.Mangano] = "Mangani " + SiegeSuffix(id);
                full[(int)UnitClass.Balista] = "Baliste " + SiegeSuffix(id);
                civ.UnitNames = full;
            }
            return civ;
        }

        /// <summary>Unità speciale (tier 4): statistiche finali esplicite, archetipo da una classe base.</summary>
        static UnitStats Special(UnitClass archetype, UnitStats s)
        {
            s.Archetype = archetype;
            s.Tier = GameRules.TierOf(UnitClass.Speciale);
            if (s.MeleeRange <= 0f) s.MeleeRange = 1.6f;
            if (s.BonusVsCavalry <= 0f) s.BonusVsCavalry = 1f;
            return s;
        }

        static void ScaleCosts(ref UnitStats s, float k)
        {
            s.CostFood *= k;
            s.CostWood *= k;
            s.CostGold *= k;
        }

        static CivDefinition[] Build()
        {
            const int F = (int)UnitClass.Fanteria, P = (int)UnitClass.Picchieri, A = (int)UnitClass.Arcieri, C = (int)UnitClass.Cavalleria, S = (int)UnitClass.Speciale;
            // Le unità speciali costano tutte 420 risorse in totale e richiedono il tier 4.

            // Ordine del Grifone: cavalleria.
            var grifone = NewCiv(Grifone, "Ordine del Grifone", "Cavalleria",
                "Ordine cavalleresco feudale: pochi, costosi, decisivi.",
                new[] { "Scudieri", "Lancieri feudali", "Balestrieri", "Cavalieri del Grifone", "Cavalieri corazzati" });
            grifone.Units[C].ChargeBonus *= 1.25f;
            grifone.Units[C].Speed *= 1.10f;
            grifone.Units[C].CostGold *= 0.85f;
            grifone.Units[C].UpkeepFood *= 1.30f;
            grifone.Units[F].Health *= 0.85f;
            grifone.Units[S] = Special(UnitClass.Cavalleria, new UnitStats
            {
                RegimentSize = 60, Health = 260f, MeleeDamage = 26f, MeleeInterval = 1.4f, MeleeRange = 1.8f,
                Speed = 7.6f, ChargeBonus = 1.6f, RecruitTime = 40f,
                CostFood = 220f, CostWood = 0f, CostGold = 200f, UpkeepFood = 0.006f,
            });
            grifone.SpecialDescription = "Cavalleria pesante corazzata: la carica più forte del gioco.";
            grifone.AiComposition = new[] { 0.20f, 0.10f, 0.15f, 0.35f, 0.20f };

            // Lega dei Liberi Comuni: fanteria.
            var comuni = NewCiv(Comuni, "Lega dei Liberi Comuni", "Fanteria",
                "Città libere che armano le proprie milizie.",
                new[] { "Fanti della Lega", "Picchieri comunali", "Balestrieri comunali", "Cavalieri cittadini", "Guardia del Carroccio" });
            foreach (int i in new[] { F, P })
            {
                comuni.Units[i].Health *= 1.20f;
                comuni.Units[i].RegimentSize = (int)Math.Round(comuni.Units[i].RegimentSize * 1.2f);
            }
            comuni.Units[C].MeleeDamage *= 0.8f;
            ScaleCosts(ref comuni.Units[C], 1.2f);
            comuni.Units[S] = Special(UnitClass.Fanteria, new UnitStats
            {
                RegimentSize = 240, Health = 140f, MeleeDamage = 15f, MeleeInterval = 1.2f, MeleeRange = 1.7f,
                Speed = 3.0f, BonusVsCavalry = 1.3f, RecruitTime = 40f,
                CostFood = 220f, CostWood = 40f, CostGold = 160f, UpkeepFood = 0.002f,
            });
            comuni.SpecialDescription = "Fanteria scelta a difesa del carro-stendardo: non arretra.";
            for (int i = 0; i < UnitClasses.Count; i++) comuni.Units[i].RecruitTime *= 0.8f;
            comuni.AiComposition = new[] { 0.30f, 0.25f, 0.15f, 0.05f, 0.25f };

            // Clan di Selvascura: arcieri.
            var selva = NewCiv(Selvascura, "Clan di Selvascura", "Arcieri",
                "Clan delle foreste, cacciatori e arcieri.",
                new[] { "Guerrieri del clan", "Lance di frassino", "Arcieri lunghi", "Cacciatori a cavallo", "Veterani dell'arco" });
            selva.Units[A].RangedRange *= 1.25f;
            selva.Units[A].RangedInterval /= 1.15f;
            selva.Units[A].Spread *= 0.7f;
            selva.Units[A].RegimentSize = (int)Math.Round(selva.Units[A].RegimentSize * 1.25f);
            selva.Units[F].MeleeDamage *= 0.9f;
            selva.Units[P].MeleeDamage *= 0.9f;
            selva.Units[C].Health *= 0.8f;
            selva.Units[S] = Special(UnitClass.Arcieri, new UnitStats
            {
                RegimentSize = 180, Health = 85f, MeleeDamage = 8f, MeleeInterval = 1.4f, MeleeRange = 1.5f,
                Speed = 3.4f, RangedDamage = 13f, RangedRange = 125f, RangedInterval = 2.4f, Spread = 0.035f, RecruitTime = 40f,
                CostFood = 200f, CostWood = 180f, CostGold = 40f, UpkeepFood = 0.002f,
            });
            selva.SpecialDescription = "Arcieri veterani: gittata e precisione superiori a ogni altro tiratore.";
            selva.WoodProduction = 1.2f;
            selva.AiComposition = new[] { 0.15f, 0.15f, 0.40f, 0.10f, 0.20f };

            // Corona di Aldria: polivalente.
            var aldria = NewCiv(Aldria, "Corona di Aldria", "Polivalente",
                "Regno centralizzato, nessuna punta ma nessun buco.",
                new[] { "Fanteria regia", "Picchieri regi", "Arcieri regi", "Cavalleria regia", "Compagnia d'arme" });
            aldria.Units[S] = Special(UnitClass.Picchieri, new UnitStats
            {
                RegimentSize = 200, Health = 135f, MeleeDamage = 15f, MeleeInterval = 1.3f, MeleeRange = 2.4f,
                Speed = 3.1f, BonusVsCavalry = 1.8f, RecruitTime = 40f,
                CostFood = 210f, CostWood = 50f, CostGold = 160f, UpkeepFood = 0.002f,
            });
            aldria.SpecialDescription = "Uomini d'arme con alabarda: buoni contro fanteria e cavalleria.";
            aldria.FoodProduction = aldria.WoodProduction = aldria.GoldProduction = 1.15f;
            aldria.UpkeepMultiplier = 0.85f;
            aldria.AiComposition = new[] { 0.25f, 0.20f, 0.20f, 0.15f, 0.20f };

            // Composizione dell'IA: l'assedio pesa il 14% (5% arieti, 5% mangani, 4% baliste), il resto si rinormalizza
            foreach (var cv in new[] { grifone, comuni, selva, aldria })
            {
                var w = new float[UnitClasses.Count];
                for (int i = 0; i < 5; i++) w[i] = cv.AiComposition[i] * 0.86f;
                w[(int)UnitClass.Ariete] = 0.05f;
                w[(int)UnitClass.Mangano] = 0.05f;
                w[(int)UnitClass.Balista] = 0.04f;
                cv.AiComposition = w;
            }
            return new[] { grifone, comuni, selva, aldria };
        }
    }
}
