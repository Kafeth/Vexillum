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
        /// <summary>Privilegi della civiltà in frasi brevi, ricavati dalle statistiche (vedi <see cref="Civilizations.DescribeBonuses"/>).</summary>
        public string[] Bonuses = new string[0];
        public float FoodProduction = 1f;
        public float WoodProduction = 1f;
        public float GoldProduction = 1f;
        public float UpkeepMultiplier = 1f;
        /// <summary>
        /// Moltiplicatore del budget della battaglia campale (solo quella modalità): in uno scontro già schierato contano solo
        /// i modificatori delle unità e la carica iniziale, non l'economia che in partita bilancia le civiltà.
        /// </summary>
        public float BattleBudget = 1f;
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
            s.Archetype = ArchetypeOf(c);
            s.Tier = GameRules.TierOf(c);
            return s;
        }

        /// <summary>Classe base di cui un'unità usa comportamento, formazione e aspetto.</summary>
        public static UnitClass ArchetypeOf(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaLeggera: return UnitClass.FanteriaPesante;
                case UnitClass.Balestrieri: return UnitClass.Arcieri;
                case UnitClass.CavalleriaLeggera:
                case UnitClass.Esploratore:
                case UnitClass.ArcieriACavallo: return UnitClass.CavalleriaPesante;
                default: return c;
            }
        }

        /// <summary>Corazza di base per archetipo (unità speciali comprese).</summary>
        static float ArmorOfArchetype(UnitClass a)
        {
            switch (a)
            {
                case UnitClass.FanteriaPesante: return 0.30f;
                case UnitClass.Picchieri: return 0.15f;
                case UnitClass.Arcieri: return 0.05f;
                default: return 0.30f;
            }
        }

        static UnitStats RawBaseStats(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaPesante:
                    return new UnitStats
                    {
                        RegimentSize = 200, Health = 100f, MeleeDamage = 12f, MeleeInterval = 1.2f, MeleeRange = 1.6f,
                        Speed = 3.2f, ChargeBonus = 0f, BonusVsCavalry = 1f, RecruitTime = 20f, Armor = 0.30f,
                        CostFood = 120f, CostWood = 0f, CostGold = 60f, UpkeepFood = 0.0015f,
                    };
                case UnitClass.FanteriaLeggera:
                    return new UnitStats
                    {
                        RegimentSize = 180, Health = 70f, MeleeDamage = 9f, MeleeInterval = 1.0f, MeleeRange = 1.5f,
                        Speed = 4.0f, BonusVsCavalry = 1f, RecruitTime = 16f, Armor = 0.05f, BuildingMul = 1.25f,
                        // Costo alzato (dicembre 2026): per risorsa rendeva circa 1,7 volte ogni altra classe e decideva le partite
                        CostFood = 100f, CostWood = 0f, CostGold = 35f, UpkeepFood = 0.0012f,
                    };
                case UnitClass.Balestrieri:
                    return new UnitStats
                    {
                        RegimentSize = 120, Health = 80f, MeleeDamage = 5f, MeleeInterval = 1.4f, MeleeRange = 1.4f,
                        Speed = 3.0f, BonusVsCavalry = 1f, RecruitTime = 24f, Armor = 0.10f, Pierce = 0.35f,
                        RangedDamage = 16f, RangedRange = 75f, RangedInterval = 4.5f, Spread = 0.05f,
                        CostFood = 100f, CostWood = 80f, CostGold = 50f, UpkeepFood = 0.0015f,
                    };
                case UnitClass.CavalleriaLeggera:
                    return new UnitStats
                    {
                        RegimentSize = 100, Health = 100f, MeleeDamage = 12f, MeleeInterval = 1.3f, MeleeRange = 1.8f,
                        Speed = 9.5f, ChargeBonus = 0.6f, BonusVsCavalry = 1f, RecruitTime = 22f, Armor = 0.10f,
                        // Metà danno agli edifici (dicembre 2026, richiesta dei giocatori): da sola abbatteva una caserma in 80 s e
                        // con la sua velocità rendeva le incursioni sugli edifici troppo facili; contro i soldati non cambia nulla
                        BuildingMul = 0.5f,
                        // Costi ridotti (dicembre 2026): per risorsa spesa la cavalleria rendeva circa un terzo della fanteria
                        CostFood = 85f, CostWood = 0f, CostGold = 40f, UpkeepFood = 0.003f,
                    };
                case UnitClass.ArcieriACavallo:
                    return new UnitStats
                    {
                        RegimentSize = 90, Health = 80f, MeleeDamage = 6f, MeleeInterval = 1.4f, MeleeRange = 1.6f,
                        Speed = 8.5f, BonusVsCavalry = 1f, RecruitTime = 28f, Armor = 0.05f,
                        RangedDamage = 8f, RangedRange = 70f, RangedInterval = 3.0f, Spread = 0.09f,
                        CostFood = 80f, CostWood = 60f, CostGold = 50f, UpkeepFood = 0.003f,
                    };
                case UnitClass.Esploratore:
                    // Uno per addestramento (16 "uomini" = una figura): 80 cibo, 20 s, veloce, nessun attacco
                    return new UnitStats
                    {
                        RegimentSize = 16, Health = 55f, MeleeDamage = 0f, MeleeInterval = 2f, MeleeRange = 1.6f,
                        Speed = 10.5f, BonusVsCavalry = 1f, RecruitTime = 2.5f, Armor = 0.05f,
                        CostFood = 80f / GameRules.UnitCostScale, CostWood = 0f, CostGold = 0f, UpkeepFood = 0.002f,
                    };
                case UnitClass.Picchieri:
                    return new UnitStats
                    {
                        RegimentSize = 200, Health = 90f, MeleeDamage = 10f, MeleeInterval = 1.4f, MeleeRange = 2.6f,
                        Speed = 2.8f, ChargeBonus = 0f, BonusVsCavalry = 2f, RecruitTime = 20f, Armor = 0.15f,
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
                        Speed = 8f, ChargeBonus = 1f, BonusVsCavalry = 1f, RecruitTime = 30f, Armor = 0.30f,
                        CostFood = 110f, CostWood = 0f, CostGold = 80f, UpkeepFood = 0.004f,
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
                    Speed = 2.4f, BonusVsCavalry = 1f, BuildingMul = 8f, UnitMul = 0.3f, RecruitTime = 28f, Armor = 0.30f,
                    CostFood = 100f, CostWood = 180f, CostGold = 60f, UpkeepFood = 0.004f,
                };
            else if (c == UnitClass.Balista)
                s = new UnitStats
                {
                    RegimentSize = 10, Health = 90f, MeleeDamage = 4f, MeleeInterval = 1.5f, MeleeRange = 1.4f,
                    Speed = 2.2f, BonusVsCavalry = 1f, RangedDamage = 40f, RangedRange = 130f, RangedInterval = 4f, Spread = 0.03f,
                    SiegeMul = 5f, RecruitTime = 30f, Pierce = 0.5f,
                    CostFood = 80f, CostWood = 200f, CostGold = 100f, UpkeepFood = 0.004f,
                };
            else
                s = new UnitStats
                {
                    RegimentSize = 20, Health = 80f, MeleeDamage = 4f, MeleeInterval = 1.5f, MeleeRange = 1.4f,
                    Speed = 1.9f, BonusVsCavalry = 1f, RangedDamage = 60f, RangedRange = 150f, RangedInterval = 9f, Spread = 0.08f,
                    Splash = 7f, BuildingMul = 5f, RecruitTime = 34f, Pierce = 0.4f,
                    CostFood = 120f, CostWood = 220f, CostGold = 140f, UpkeepFood = 0.004f,
                };
            s.Archetype = UnitClass.FanteriaPesante;
            s.Tier = GameRules.TierOf(c);
            return s;
        }

        static CivDefinition NewCiv(string id, string name, string specialty, string description, string[] unitNames)
        {
            var civ = new CivDefinition { Id = id, Name = name, Specialty = specialty, Description = description, UnitNames = unitNames };
            for (int i = 0; i < UnitClasses.BaseCount; i++) civ.Units[i] = BaseStats((UnitClass)i);
            // Armi d'assedio: uguali per tutte le civiltà, con nomi propri
            // Varianti leggere e balestrieri: statistiche base comuni, nomi propri
            foreach (var nc in new[] { UnitClass.FanteriaLeggera, UnitClass.Balestrieri, UnitClass.CavalleriaLeggera, UnitClass.ArcieriACavallo, UnitClass.Esploratore })
                civ.Units[(int)nc] = BaseStats(nc);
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
                full[(int)UnitClass.FanteriaLeggera] = "Fanteria leggera";
                full[(int)UnitClass.Balestrieri] = "Balestrieri";
                full[(int)UnitClass.CavalleriaLeggera] = "Cavalleria leggera";
                full[(int)UnitClass.ArcieriACavallo] = "Arcieri a cavallo";
                full[(int)UnitClass.Esploratore] = "Esploratori";
                civ.UnitNames = full;
            }
            return civ;
        }

        /// <summary>Unità speciale (tier 4): statistiche finali esplicite, archetipo da una classe base.</summary>
        static UnitStats Special(UnitClass archetype, UnitStats s)
        {
            s.Archetype = archetype;
            if (s.Armor <= 0f) s.Armor = ArmorOfArchetype(archetype);
            s.Tier = GameRules.TierOf(UnitClass.Speciale);
            if (s.MeleeRange <= 0f) s.MeleeRange = 1.6f;
            if (s.BonusVsCavalry <= 0f) s.BonusVsCavalry = 1f;
            return s;
        }

        static void Names(CivDefinition civ, string fl, string bal, string cl, string ma)
        {
            civ.UnitNames[(int)UnitClass.FanteriaLeggera] = fl;
            civ.UnitNames[(int)UnitClass.Balestrieri] = bal;
            civ.UnitNames[(int)UnitClass.CavalleriaLeggera] = cl;
            civ.UnitNames[(int)UnitClass.ArcieriACavallo] = ma;
        }

        static void ScaleCosts(ref UnitStats s, float k)
        {
            s.CostFood *= k;
            s.CostWood *= k;
            s.CostGold *= k;
        }

        static CivDefinition[] Build()
        {
            const int F = (int)UnitClass.FanteriaPesante, P = (int)UnitClass.Picchieri, A = (int)UnitClass.Arcieri, C = (int)UnitClass.CavalleriaPesante, S = (int)UnitClass.Speciale;
            const int FL = (int)UnitClass.FanteriaLeggera, BA = (int)UnitClass.Balestrieri, CL = (int)UnitClass.CavalleriaLeggera, MA = (int)UnitClass.ArcieriACavallo;
            // Le unità speciali costano tutte 420 risorse in totale e richiedono il tier 4.

            // Ordine del Grifone: cavalleria.
            var grifone = NewCiv(Grifone, "Ordine del Grifone", "Cavalleria",
                "Ordine cavalleresco feudale: pochi, costosi, decisivi.",
                new[] { "Scudieri", "Lancieri feudali", "Arcieri feudali", "Cavalieri del Grifone", "Cavalieri corazzati" });
            Names(grifone, "Fanti di scorta", "Balestrieri del Grifone", "Cavalleggeri dell'Ordine", "Arcieri a cavallo dell'Ordine");
            foreach (int i in new[] { C, CL, MA })
            {
                grifone.Units[i].ChargeBonus *= 1.25f;
                grifone.Units[i].Speed *= 1.10f;
                grifone.Units[i].CostGold *= 0.85f;
            }
            grifone.Units[F].Health *= 0.95f;
            // Vassalli feudali: +5% di cibo (con le armi d'assedio al ritmo attuale i Grifoni non sono più il vincitore automatico di prima)
            grifone.FoodProduction = 1.05f;
            // Cavalleggeri dell'Ordine già al tier 1 (la scuderia si costruisce dal tier 1): la cavalleria del Grifone entra in gioco presto
            grifone.Units[CL].Tier = 1;
            grifone.Units[S] = Special(UnitClass.CavalleriaPesante, new UnitStats
            {
                RegimentSize = 60, Health = 260f, MeleeDamage = 26f, MeleeInterval = 1.4f, MeleeRange = 1.8f,
                Speed = 7.6f, ChargeBonus = 1.6f, RecruitTime = 40f,
                CostFood = 220f, CostWood = 0f, CostGold = 200f, UpkeepFood = 0.006f,
            });
            grifone.SpecialDescription = "Cavalleria pesante corazzata: la carica più forte del gioco.";
            grifone.AiComposition = new[] { 0.20f, 0.10f, 0.15f, 0.35f, 0.20f };
            // Battaglia campale (solo quella modalità): moltiplicatori del budget tarati a dicembre 2026 (6 mappe, 16 coppie a lati
            // scambiati); verifica su 1.152 battaglie con 12 semi: Grifone 48,4%, Comuni 52,6%, Selvascura 46,2%, Aldria 52,9%.
            grifone.BattleBudget = 1.14f;

            // Lega dei Liberi Comuni: fanteria.
            var comuni = NewCiv(Comuni, "Lega dei Liberi Comuni", "Fanteria",
                "Città libere che armano le proprie milizie.",
                new[] { "Fanti della Lega", "Picchieri comunali", "Arcieri comunali", "Cavalieri cittadini", "Guardia del Carroccio" });
            Names(comuni, "Milizia cittadina", "Balestrieri comunali", "Cavalleggeri cittadini", "Arcieri a cavallo comunali");
            foreach (int i in new[] { F, P, FL })
            {
                // Vita +10% solo a fanteria pesante e picchieri: la milizia leggera si addestra al Municipio dal primo minuto
                if (i != FL) comuni.Units[i].Health *= 1.03f;
                // Reggimenti più grandi a parità di costo per soldato (con le unità singole un reggimento più grande non è più uno sconto)
                comuni.Units[i].RegimentSize = (int)Math.Round(comuni.Units[i].RegimentSize * 1.2f);
                ScaleCosts(ref comuni.Units[i], 1.2f);
                comuni.Units[i].RecruitTime *= 1.2f; // stesso tempo per soldato: il vantaggio di addestramento è solo il −10% sotto
                // Fanteria −3% di costo: il vantaggio di addestramento non conta quando la produzione è limitata dal reddito
                ScaleCosts(ref comuni.Units[i], 0.97f);
            }
            foreach (int i in new[] { C, CL, MA })
            {
                comuni.Units[i].MeleeDamage *= 0.8f;
                ScaleCosts(ref comuni.Units[i], 1.2f);
            }
            comuni.Units[S] = Special(UnitClass.FanteriaPesante, new UnitStats
            {
                RegimentSize = 240, Health = 140f, MeleeDamage = 15f, MeleeInterval = 1.2f, MeleeRange = 1.7f,
                Speed = 3.0f, BonusVsCavalry = 1.3f, RecruitTime = 40f,
                CostFood = 220f, CostWood = 40f, CostGold = 160f, UpkeepFood = 0.002f,
            });
            comuni.SpecialDescription = "Fanteria scelta a difesa del carro-stendardo: non arretra.";
            for (int i = 0; i < UnitClasses.Count; i++) comuni.Units[i].RecruitTime *= 0.97f;
            comuni.AiComposition = new[] { 0.27f, 0.20f, 0.20f, 0.08f, 0.25f };
            comuni.BattleBudget = 0.88f;

            // Clan di Selvascura: arcieri.
            var selva = NewCiv(Selvascura, "Clan di Selvascura", "Arcieri",
                "Clan delle foreste, cacciatori e arcieri.",
                new[] { "Guerrieri del clan", "Lance di frassino", "Arcieri lunghi", "Cacciatori a cavallo", "Veterani dell'arco" });
            Names(selva, "Schermagliatori del clan", "Balestrieri del clan", "Cavalleggeri del clan", "Arcieri a cavallo del clan");
            foreach (int i in new[] { A, MA })
            {
                selva.Units[i].RangedRange *= 1.25f;
                selva.Units[i].RangedInterval /= 1.15f;
                selva.Units[i].Spread *= 0.7f;
                selva.Units[i].RegimentSize = (int)Math.Round(selva.Units[i].RegimentSize * 1.25f);
            }
            selva.Units[F].MeleeDamage *= 0.95f;
            selva.Units[P].MeleeDamage *= 0.95f;
            foreach (int i in new[] { A, BA, MA }) selva.Units[i].RangedDamage *= 1.1f;
            foreach (int i in new[] { C, CL })
                selva.Units[i].Health *= 0.8f;
            selva.Units[S] = Special(UnitClass.Arcieri, new UnitStats
            {
                RegimentSize = 180, Health = 85f, MeleeDamage = 8f, MeleeInterval = 1.4f, MeleeRange = 1.5f,
                Speed = 3.4f, RangedDamage = 13f, RangedRange = 125f, RangedInterval = 2.4f, Spread = 0.035f, RecruitTime = 40f,
                CostFood = 200f, CostWood = 180f, CostGold = 40f, UpkeepFood = 0.002f,
            });
            selva.SpecialDescription = "Arcieri veterani: gittata e precisione superiori a ogni altro tiratore.";
            selva.WoodProduction = 1.2f;
            selva.AiComposition = new[] { 0.15f, 0.15f, 0.40f, 0.10f, 0.20f };
            selva.BattleBudget = 0.78f;

            // Corona di Aldria: polivalente.
            var aldria = NewCiv(Aldria, "Corona di Aldria", "Polivalente",
                "Regno centralizzato, nessuna punta ma nessun buco.",
                new[] { "Fanteria regia", "Picchieri regi", "Arcieri regi", "Cavalleria regia", "Compagnia d'arme" });
            Names(aldria, "Fanteria leggera regia", "Balestrieri regi", "Cavalleria leggera regia", "Arcieri a cavallo regi");
            aldria.Units[S] = Special(UnitClass.Picchieri, new UnitStats
            {
                RegimentSize = 200, Health = 135f, MeleeDamage = 15f, MeleeInterval = 1.3f, MeleeRange = 2.4f,
                Speed = 3.1f, BonusVsCavalry = 1.8f, RecruitTime = 40f,
                CostFood = 210f, CostWood = 50f, CostGold = 160f, UpkeepFood = 0.002f,
            });
            aldria.SpecialDescription = "Uomini d'arme con alabarda: buoni contro fanteria e cavalleria.";
            // Nessun bonus economico: con produzione +3% e mantenimento −10% (un esercito più grande del 10–15% a parità di
            // reddito) Aldria vinceva l'81% delle partite decise dopo che l'IA ha cominciato a spendere tutte le risorse
            aldria.FoodProduction = aldria.WoodProduction = aldria.GoldProduction = 1.0f;
            aldria.UpkeepMultiplier = 1.0f;
            aldria.AiComposition = new[] { 0.25f, 0.20f, 0.20f, 0.15f, 0.20f };
            aldria.BattleBudget = 1.03f;

            // Composizione dell'IA: l'assedio pesa il 14% (5% arieti, 5% mangani, 4% baliste), il resto si rinormalizza
            foreach (var cv in new[] { grifone, comuni, selva, aldria })
            {
                var b5 = cv.AiComposition;
                var w = new float[UnitClasses.Count];
                // Le 5 voci storiche si dividono fra le varianti: fanteria 50/50, arcieri 50 arcieri/30 balestrieri/20 a cavallo, cavalleria 40 leggera/60 pesante
                w[F] = b5[0] * 0.5f * 0.86f; w[FL] = b5[0] * 0.5f * 0.86f;
                w[P] = b5[1] * 0.86f;
                w[A] = b5[2] * 0.5f * 0.86f; w[BA] = b5[2] * 0.3f * 0.86f; w[MA] = b5[2] * 0.2f * 0.86f;
                w[C] = b5[3] * 0.6f * 0.86f; w[CL] = b5[3] * 0.4f * 0.86f;
                w[S] = b5[4] * 0.86f;
                w[(int)UnitClass.Ariete] = 0.05f;
                w[(int)UnitClass.Mangano] = 0.05f;
                w[(int)UnitClass.Balista] = 0.04f;
                cv.AiComposition = w;
            }
            // Scala delle unità: i valori sopra sono "per uomo"; ogni unità simulata ne raggruppa SoldierScale.
            // Il reggimento conserva costo, tempo, vita totale, danno totale e mantenimento totale.
            foreach (var cv in new[] { grifone, comuni, selva, aldria }) ToSimScale(cv);
            // Riferimento neutro (nessun modificatore) per descrivere i privilegi di ciascuna civiltà
            var neutral = NewCiv("neutra", "", "", "", new[] { "", "", "", "", "" });
            ToSimScale(neutral);
            foreach (var cv in new[] { grifone, comuni, selva, aldria }) cv.Bonuses = DescribeBonuses(cv, neutral);
            return new[] { grifone, comuni, selva, aldria };
        }

        static void ToSimScale(CivDefinition cv)
        {
            for (int i = 0; i < cv.Units.Length; i++)
            {
                var u = cv.Units[i];
                int old = u.RegimentSize;
                int size = Math.Max(1, (int)Math.Round(old / (float)GameRules.SoldierScale, MidpointRounding.AwayFromZero));
                float f = old / (float)size;
                u.RegimentSize = size;
                u.Health *= f / GameRules.PointScale; u.MeleeDamage *= f / GameRules.PointScale; u.RangedDamage *= f / GameRules.PointScale; u.UpkeepFood *= f;
                cv.Units[i] = u;
            }
        }

        static string Pct(float ratio)
        {
            int p = (int)Math.Round((ratio - 1f) * 100f, MidpointRounding.AwayFromZero);
            return (p > 0 ? "+" : "−") + Math.Abs(p) + "%";
        }

        static bool Differs(float a, float b) { return b > 1e-6f && Math.Abs(a / b - 1f) >= 0.005f; }

        /// <summary>
        /// Privilegi e svantaggi di una civiltà rispetto alla civiltà neutra, per unità singola (vita, danno, costo e tempo come li vede il giocatore),
        /// raggruppati per classi con gli stessi modificatori, più economia e tecnologia unica. Si aggiorna da solo quando cambiano i numeri.
        /// </summary>
        public static string[] DescribeBonuses(CivDefinition civ, CivDefinition neutral)
        {
            var lines = new System.Collections.Generic.List<string>();
            var groups = new System.Collections.Generic.List<(string text, System.Collections.Generic.List<UnitClass> classes)>();
            for (int i = 0; i < UnitClasses.Count; i++)
            {
                var c = (UnitClass)i;
                if (c == UnitClass.Speciale) continue;
                var a = civ.Units[i]; var b = neutral.Units[i];
                var parts = new System.Collections.Generic.List<string>();
                if (Differs(a.Health, b.Health)) parts.Add("vita " + Pct(a.Health / b.Health));
                if (Differs(a.MeleeDamage, b.MeleeDamage)) parts.Add("danno in mischia " + Pct(a.MeleeDamage / b.MeleeDamage));
                if (Differs(a.RangedDamage, b.RangedDamage)) parts.Add("danno dei tiri " + Pct(a.RangedDamage / b.RangedDamage));
                if (Differs(a.RangedRange, b.RangedRange)) parts.Add("gittata " + Pct(a.RangedRange / b.RangedRange));
                if (Differs(b.RangedInterval, a.RangedInterval) && a.RangedInterval > 0f) parts.Add("cadenza di tiro " + Pct(b.RangedInterval / a.RangedInterval));
                if (Differs(b.Spread, a.Spread) && a.Spread > 0f) parts.Add("precisione " + Pct(b.Spread / a.Spread));
                if (Differs(a.Speed, b.Speed)) parts.Add("velocità " + Pct(a.Speed / b.Speed));
                if (Differs(a.ChargeBonus, b.ChargeBonus)) parts.Add("carica " + Pct(a.ChargeBonus / b.ChargeBonus));
                GameRules.UnitCost(a, out float af, out float aw, out float ag);
                GameRules.UnitCost(b, out float bf, out float bw, out float bg);
                float at = af + aw + ag, bt = bf + bw + bg;
                bool fd = Differs(af, bf), wd = Differs(aw, bw), gd = Differs(ag, bg);
                if (fd && !wd && !gd) parts.Add("cibo " + Pct(af / bf));
                else if (gd && !fd && !wd) parts.Add("oro " + Pct(ag / bg));
                else if (wd && !fd && !gd) parts.Add("legno " + Pct(aw / bw));
                else if (Differs(at, bt)) parts.Add("costo " + Pct(at / bt));
                float att = GameRules.UnitTrainTime(a), btt = GameRules.UnitTrainTime(b);
                if (Differs(att, btt)) parts.Add("addestramento " + Pct(att / btt) + " di tempo");
                if (a.Tier < b.Tier) parts.Add("disponibile già al tier " + a.Tier);
                else if (a.Tier > b.Tier) parts.Add("solo dal tier " + a.Tier);
                if (parts.Count == 0) continue;
                string text = string.Join(", ", parts);
                int gi = groups.FindIndex(g => g.text == text);
                if (gi < 0) groups.Add((text, new System.Collections.Generic.List<UnitClass> { c }));
                else groups[gi].classes.Add(c);
            }
            // Se un modificatore vale per tutte le classi (es. addestramento più rapido), lo si dice una volta sola
            int total = 0;
            for (int i = 0; i < UnitClasses.Count; i++) if ((UnitClass)i != UnitClass.Speciale) total++;
            foreach (var g in groups)
            {
                string who;
                if (g.classes.Count == total) who = "Tutte le unità";
                else
                {
                    var names = g.classes.ConvertAll(GameRules.ClassName);
                    string last = names[names.Count - 1];
                    who = names.Count == 1 ? last : string.Join(", ", names.GetRange(0, names.Count - 1)) + (last.StartsWith("e") ? " ed " : " e ") + last;
                    who = char.ToUpper(who[0]) + who.Substring(1);
                }
                lines.Add(who + ": " + g.text);
            }
            if (Differs(civ.FoodProduction, 1f)) lines.Add("Raccolta di cibo " + Pct(civ.FoodProduction));
            if (Differs(civ.WoodProduction, 1f)) lines.Add("Raccolta di legno " + Pct(civ.WoodProduction));
            if (Differs(civ.GoldProduction, 1f)) lines.Add("Raccolta di oro " + Pct(civ.GoldProduction));
            if (Differs(civ.UpkeepMultiplier, 1f)) lines.Add("Mantenimento dell'esercito " + Pct(civ.UpkeepMultiplier));
            if (lines.Count == 0) lines.Add("Nessun punto debole: unità ed economia nella media, senza modificatori");
            for (int t = 0; t < GameRules.TechCount; t++)
                if (GameRules.TechCiv(t) == civ.Id)
                {
                    string e = GameRules.TechEffect(t);
                    int colon = e.IndexOf(": ");
                    if (e.StartsWith("solo ") && colon > 0) e = e.Substring(colon + 2);
                    string n = GameRules.TechName(t);
                    lines.Add("Tecnologia unica al Castello, " + char.ToUpper(n[0]) + n.Substring(1) + ": " + e);
                }
            return lines.ToArray();
        }
    }
}
