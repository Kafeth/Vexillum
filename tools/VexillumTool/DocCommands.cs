using System;
using System.IO;
using System.Globalization;
using System.Text;
using Vexillum.Core;

namespace VexillumTool
{
    /// <summary>Genera la guida delle unità (docs/UNITS.md) dai dati reali del nucleo: numeri e nomi non possono divergere dal gioco.</summary>
    static class DocCommands
    {
        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        static string F(float v, string fmt = "0.##") { return v.ToString(fmt, Ci); }

        public static int Units(string[] args)
        {
            string path = args.Length > 1 ? args[1] : "UNITS.md";
            var sb = new StringBuilder();
            sb.AppendLine("# Guida alle unità");
            sb.AppendLine();
            sb.AppendLine("Questo documento è generato dai dati del gioco (`VexillumTool docs`): i numeri sono quelli usati dalla simulazione, già con i modificatori della civiltà applicati. Non modificarlo a mano.");
            sb.AppendLine();
            sb.AppendLine("## Come leggere le schede");
            sb.AppendLine();
            sb.AppendLine("- **Reggimento**: l'unità che comandi. Ha un numero fisso di unità simulate una per una (ognuna vale " + GameRules.SoldierScale + " uomini; vita e danno sono per uomo, quindi un'unità ha circa i punti di un soldato ma ne rappresenta " + GameRules.SoldierScale + ", e un reggimento ha meno unità); ordini, selezione e formazione valgono per l'intero reggimento. Nessun tetto di popolazione: l'esercito è limitato dal reddito e dal mantenimento.");
            sb.AppendLine("- **Tier**: livello del Municipio richiesto. Si sale evolvendo il Municipio (costo e tempo in fondo al documento).");
            sb.AppendLine("- **Danno mischia / intervallo**: danno per colpo e secondi tra due colpi di ogni unità. Il danno al secondo è il rapporto.");
            sb.AppendLine("- **Mantenimento**: cibo al secondo consumato da ogni unità viva; l'esercito intero consuma la somma.");
            sb.AppendLine("- **Terreno**: tutte le unità rallentano in salita e accelerano un po' in discesa; da un'altura infliggono fino al +15% di danno, da un fondovalle subiscono fino al −15% (10 m di dislivello = 15%).");
            sb.AppendLine("- **Edifici**: la mischia infligge il 50% del danno agli edifici, le frecce il 15%. Per abbatterli servono gli arieti.");
            sb.AppendLine("- **Armi d'assedio**: arieti (edifici), mangani (soldati ammassati, danno ad area) e baliste (anti-assedio, dardo singolo). Sono deboli da sole: vanno scortate.");
            sb.AppendLine();

            sb.AppendLine("## Le quattro classi base");
            sb.AppendLine();
            sb.AppendLine("| Classe | Ruolo | Forte contro | Debole contro |");
            sb.AppendLine("|---|---|---|---|");
            sb.AppendLine("| Fanteria | Linea di battaglia, regge e uccide in mischia | Arcieri a contatto, picchieri senza supporto | Cavalleria in carica sul fianco, frecce prolungate |");
            sb.AppendLine("| Picchieri | Muro anticavalleria (danno doppio contro i cavalli) | Cavalleria | Frecce, fanteria che li aggira |");
            sb.AppendLine("| Arcieri | Danno a distanza, volée coordinate del reggimento | Fanteria lenta che avanza allo scoperto | Cavalleria, qualsiasi contatto in mischia |");
            sb.AppendLine("| Cavalleria | Carica veloce, aggiramento dei fianchi e caccia agli arcieri | Arcieri, fanteria colta di fianco | Picchieri, fanteria in formazione |");
            sb.AppendLine();
            sb.AppendLine("La **carica** della cavalleria aggiunge un bonus al primo colpo dopo una corsa: funziona sul fianco e sul retro, molto meno contro un muro di picche.");
            sb.AppendLine();

            foreach (var civ in Civilizations.All)
            {
                sb.AppendLine("## " + civ.Name);
                sb.AppendLine();
                sb.AppendLine("*Specialità: " + civ.Specialty + ".* " + civ.Description);
                sb.AppendLine();
                var bonus = new StringBuilder();
                if (Math.Abs(civ.FoodProduction - 1f) > 1e-3f) bonus.Append("cibo ×" + F(civ.FoodProduction) + "; ");
                if (Math.Abs(civ.WoodProduction - 1f) > 1e-3f) bonus.Append("legno ×" + F(civ.WoodProduction) + "; ");
                if (Math.Abs(civ.GoldProduction - 1f) > 1e-3f) bonus.Append("oro ×" + F(civ.GoldProduction) + "; ");
                if (Math.Abs(civ.UpkeepMultiplier - 1f) > 1e-3f) bonus.Append("mantenimento ×" + F(civ.UpkeepMultiplier) + "; ");
                if (bonus.Length > 0) { sb.AppendLine("Economia: " + bonus.ToString().TrimEnd(' ', ';') + "."); sb.AppendLine(); }

                sb.AppendLine("| Unità | Tier | Unità per reggimento | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
                for (int c = 0; c < UnitClasses.Count; c++)
                {
                    var st = civ.Stats((UnitClass)c);
                    string melee = F(st.MeleeDamage) + " / " + F(st.MeleeInterval);
                    string ranged = st.RangedDamage > 0f ? F(st.RangedDamage) + " a " + F(st.RangedRange, "0") + " m / " + F(st.RangedInterval) : "—";
                    sb.AppendLine($"| {civ.UnitName((UnitClass)c)} | {st.Tier} | {st.RegimentSize} | {F(st.Health, "0")} | {melee} | {ranged} | {F(st.Speed)} m/s | {F(st.CostFood, "0")} / {F(st.CostWood, "0")} / {F(st.CostGold, "0")} | {F(st.RecruitTime, "0")} s | {F(st.UpkeepFood * GameRules.UpkeepScale, "0.####")} |");
                }
                sb.AppendLine();
                sb.AppendLine("Schede:");
                sb.AppendLine();
                for (int c = 0; c < UnitClasses.Count; c++)
                {
                    var st = civ.Stats((UnitClass)c);
                    var notes = new StringBuilder();
                    notes.Append("comportamento da " + GameRules.ClassName(st.Archetype).ToLowerInvariant());
                    if (st.BonusVsCavalry > 1.01f) notes.Append("; ×" + F(st.BonusVsCavalry) + " contro la cavalleria");
                    if (st.ChargeBonus > 0f) notes.Append("; carica +" + F(st.ChargeBonus * 100f, "0") + "% al primo colpo dopo una corsa");
                    float dps = st.MeleeDamage / st.MeleeInterval * st.RegimentSize;
                    notes.Append("; potenza di mischia teorica del reggimento " + F(dps, "0") + " danni/s");
                    if (st.Armor > 0f) notes.Append("; corazza " + F(st.Armor * 100f, "0") + "%");
                    if (st.Pierce > 0f) notes.Append("; perforante (ignora " + F(st.Pierce * 100f, "0") + "% di corazza)");
                    if (st.BuildingMul > 1f) notes.Append("; ×" + F(st.BuildingMul, "0") + " contro gli edifici");
                    if (st.UnitMul > 0f && st.UnitMul < 1f) notes.Append("; solo ×" + F(st.UnitMul) + " contro i soldati");
                    if (st.Splash > 0f) notes.Append("; danno ad area (raggio " + F(st.Splash, "0") + " m)");
                    if (st.SiegeMul > 1f) notes.Append("; ×" + F(st.SiegeMul, "0") + " contro le armi d'assedio nemiche (colpo singolo preciso)");
                    if (st.RangedDamage > 0f) notes.Append("; potenza a distanza teorica " + F(st.RangedDamage / st.RangedInterval * st.RegimentSize, "0") + " danni/s a bersaglio centrato (le frecce si disperdono con la distanza)");
                    sb.Append("- **" + civ.UnitName((UnitClass)c) + "** (tier " + st.Tier + "): " + notes + ".");
                    if (c == (int)UnitClass.Speciale) sb.Append(" " + civ.SpecialDescription);
                    sb.AppendLine();
                }
                sb.AppendLine();
            }

            sb.AppendLine("## Evoluzione del Municipio");
            sb.AppendLine();
            sb.AppendLine("| Verso | Nome | Cibo | Legno | Oro | Tempo |");
            sb.AppendLine("|---|---|---|---|---|---|");
            for (int t = 2; t <= GameRules.MaxTier; t++)
            {
                GameRules.TierUpgrade(t, out float f, out float w, out float g, out float secs);
                sb.AppendLine($"| Tier {t} | {GameRules.TierName(t)} | {F(f, "0")} | {F(w, "0")} | {F(g, "0")} | {F(secs, "0")} s |");
            }
            sb.AppendLine();
            sb.AppendLine("Sblocchi: tier 1 fanteria leggera e arcieri; tier 2 fanteria pesante, picchieri, balestrieri, cavalleria leggera e arieti; tier 3 cavalleria pesante, arcieri a cavallo, mangani e baliste; tier 4 l'unità speciale della civiltà.");
            sb.AppendLine();

            sb.AppendLine("## Edifici");
            sb.AppendLine();
            sb.AppendLine("| Edificio | Punti vita | Costo | Costruzione | Produzione |");
            sb.AppendLine("|---|---|---|---|---|---|");
            foreach (BuildingKind k in new[] { BuildingKind.Municipio, BuildingKind.Fattoria, BuildingKind.Segheria, BuildingKind.Miniera, BuildingKind.Torre, BuildingKind.Muro, BuildingKind.Castello, BuildingKind.Fabbro, BuildingKind.Caserma, BuildingKind.TiroConArco, BuildingKind.Scuderia, BuildingKind.LaboratorioAssedio, BuildingKind.Universita, BuildingKind.Granaio })
            {
                string cost = "—", time = "—", prod;
                if (k != BuildingKind.Municipio) { GameRules.BuildingCostFull(k, out float wood, out float gold, out float secs); cost = F(wood, "0") + " legno" + (gold > 0f ? " + " + F(gold, "0") + " oro" : "") + (GameRules.BuildingTier(k) > 1 ? " (tier " + GameRules.BuildingTier(k) + ")" : ""); time = F(secs, "0") + " s"; }
                switch (k)
                {
                    case BuildingKind.Municipio: prod = $"base {F(GameRules.TownFood)} cibo, {F(GameRules.TownWood)} legno, {F(GameRules.TownGold)} oro al secondo; addestra fanteria leggera e evolve"; break;
                    case BuildingKind.Fattoria: prod = F(GameRules.FarmFood) + " cibo/s, solo se entro " + F(GameRules.GranaryReach, "0") + " m da un granaio o dal Municipio che ne serve al massimo " + GameRules.GranaryCapacity; break;
                    case BuildingKind.Granaio: prod = "centro del cibo: serve fino a " + GameRules.GranaryCapacity + " fattorie entro " + F(GameRules.GranaryReach, "0") + " m (massimo " + GameRules.MaxGranaries + " granai)"; break;
                    case BuildingKind.Segheria: prod = F(GameRules.SawmillWood) + " legno/s (su un giacimento di legno)"; break;
                    case BuildingKind.Torre: prod = "tiro diretto, 3 dardi da " + F(GameRules.TowerDartDamage, "0.##") + " ogni 1,5 s fino a 75 m"; break;
                    case BuildingKind.Castello: prod = "8 dardi da " + F(GameRules.TowerDartDamage, "0.##") + " ogni 1,5 s fino a 95 m; rende serviti i cantieri entro " + F(GameRules.CastleSupportRadius, "0") + " m"; break;
                    case BuildingKind.Caserma: prod = "addestra fanteria leggera, fanteria pesante e picchieri (una unità alla volta, con coda e autoproduzione)"; break;
                    case BuildingKind.TiroConArco: prod = "addestra arcieri e balestrieri"; break;
                    case BuildingKind.Scuderia: prod = "addestra cavalleria leggera, cavalleria pesante e arcieri a cavallo"; break;
                    case BuildingKind.LaboratorioAssedio: prod = "costruisce arieti, mangani e baliste"; break;
                    case BuildingKind.Universita: prod = "ricerca le tecnologie maggiori (una alla volta, ciascuna una volta sola)"; break;
                    case BuildingKind.Fabbro: prod = "sblocca i potenziamenti di attacco e armatura (uno per giocatore)"; break;
                    case BuildingKind.Muro: prod = "sbarra il passo ai nemici (non ai propri soldati); si abbatte con gli arieti"; break;
                    default: prod = F(GameRules.MineGold) + " oro/s (su un giacimento d'oro)"; break;
                }
                sb.AppendLine($"| {GameRules.BuildingName(k)} | {F(GameRules.BuildingMaxHp(k), "0")} | {cost} | {time} | {prod} |");
            }
            sb.AppendLine();
            sb.AppendLine("L'unità unica di ogni civiltà (classe Speciale) si addestra solo nel Castello.");
            sb.AppendLine();
            sb.AppendLine("## Tecnologie");
            sb.AppendLine();
            sb.AppendLine("Una ricerca alla volta per tipo di edificio; edifici diversi ricercano in parallelo. Il Municipio vale anche come granaio. Le tecnologie del castello sono riservate alla civiltà indicata.");
            sb.AppendLine();
            sb.AppendLine("| Tecnologia | Edificio | Costo | Ricerca | Requisiti | Effetto |");
            sb.AppendLine("|---|---|---|---|---|---|");
            for (int t = 0; t < GameRules.TechCount; t++)
            {
                GameRules.TechCost(t, out float tw, out float tg, out float ts);
                string eff = GameRules.TechEffect(t);
                sb.AppendLine($"| {GameRules.TechName(t)} | {GameRules.BuildingName(GameRules.TechBuilding(t))} | {F(tw, "0")} legno + {F(tg, "0")} oro | {F(ts, "0")} s | tier {GameRules.TechTier(t)}{(GameRules.TechRequires(t) >= 0 ? ", dopo " + GameRules.TechName(GameRules.TechRequires(t)) : "")} | {eff} |");
            }
            sb.AppendLine();
            sb.AppendLine("## Potenziamenti del fabbro");
            sb.AppendLine();
            sb.AppendLine("Cinque linee, tre livelli ciascuna, una ricerca alla volta per giocatore. Il livello L richiede un Fabbro completo e un Municipio di tier L + 1. Armi: +" + F(GameRules.UpgradeAttackStep * 100f, "0") + "% di danno per livello; armature: +" + F(GameRules.UpgradeArmorStep * 100f, "0") + "% di corazza per livello (massimo " + F(GameRules.MaxArmor * 100f, "0") + "% in totale).");
            sb.AppendLine();
            sb.AppendLine("| Livello | Costo | Durata |");
            sb.AppendLine("|---|---|---|");
            for (int lv = 1; lv <= GameRules.MaxUpgradeLevel; lv++)
            {
                GameRules.UpgradeCost(lv, out float uw0, out float ug0, out float us0);
                sb.AppendLine($"| {lv} | {F(uw0, "0")} legno + {F(ug0, "0")} oro | {F(us0, "0")} s |");
            }
            sb.AppendLine();
            sb.AppendLine("Linee: " + string.Join(", ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, GameRules.UpgradeLines), l => GameRules.UpgradeName(l))) + ".");
            sb.AppendLine();
            sb.AppendLine("## Miglioramenti degli estrattori");
            sb.AppendLine();
            sb.AppendLine("| Livello | Municipio | Costo | Durata | Resa |");
            sb.AppendLine("|---|---|---|---|---|---|");
            for (int lv = 2; lv <= GameRules.MaxExtractorLevel; lv++)
            {
                GameRules.ExtractorUpgrade(lv, out float uw, out float ug, out float us);
                sb.AppendLine($"| {lv} | tier {lv} | {F(uw, "0")} legno + {F(ug, "0")} oro | {F(us, "0")} s | ×{F(GameRules.ExtractorYield(lv))} (segheria {F(GameRules.SawmillWood * GameRules.ExtractorYield(lv))} legno/s, miniera {F(GameRules.MineGold * GameRules.ExtractorYield(lv))} oro/s) |");
            }
            sb.AppendLine();
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine("Scritto " + path);
            return 0;
        }
    }
}
