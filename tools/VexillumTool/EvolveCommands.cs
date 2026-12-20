using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace VexillumTool
{
    /// <summary>
    /// Apprendimento delle strategie per auto-gioco (ricerca evolutiva): per ogni civiltà una popolazione di strategie
    /// (apertura + moltiplicatore d'assalto + torri di avvistamento) gioca contro le migliori delle altre civiltà su mappe diverse;
    /// le migliori sopravvivono e producono mutazioni. Le vincenti si conservano nell'archivio (strategies/library.json,
    /// strategies/HALL_OF_FAME.md) e il campione di ogni civiltà finisce in StrategyLibraryData.cs, che l'IA usa.
    /// </summary>
    static class EvolveCommands
    {
        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
        static readonly string[] CivIds = { Civilizations.Grifone, Civilizations.Comuni, Civilizations.Selvascura, Civilizations.Aldria };
        static readonly string[] Maps = { MapLibrary.ValleDelFalco, MapLibrary.RocceSparse, MapLibrary.TreStrade, MapLibrary.Anello, MapLibrary.PassoDelCorvo, MapLibrary.Altopiano };

        sealed class Genome
        {
            public List<string> Steps = new List<string>();
            public float AssaultMul = 1f;
            public int VisionExtra;
            public float Score;
            public string Origin = "";

            public StrategyLibrary.Entry ToEntry(string civ)
            {
                return new StrategyLibrary.Entry { Civ = civ, Order = string.Join(" ", Steps), AssaultMul = AssaultMul, VisionExtra = VisionExtra, Score = Score };
            }

            public static Genome FromEntry(StrategyLibrary.Entry e, string origin)
            {
                return new Genome { Steps = e.Order.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(), AssaultMul = e.AssaultMul, VisionExtra = e.VisionExtra, Score = e.Score, Origin = origin };
            }

            public Genome Clone() { return new Genome { Steps = new List<string>(Steps), AssaultMul = AssaultMul, VisionExtra = VisionExtra, Origin = Origin }; }
            public string Key { get { return string.Join(" ", Steps) + "|" + AssaultMul.ToString("0.00", Ci) + "|" + VisionExtra; } }
        }

        static string Arg(string[] a, string n, string d) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }

        public static int Run(string[] args)
        {
            int gens = int.Parse(Arg(args, "--gens", "3"), Ci);
            int pop = int.Parse(Arg(args, "--pop", "6"), Ci);
            int threads = int.Parse(Arg(args, "--threads", "4"), Ci);
            float cap = float.Parse(Arg(args, "--cap", "6000"), Ci);
            int seed = int.Parse(Arg(args, "--seed", "1"), Ci);
            string dir = Arg(args, "--dir", "strategies");
            string coreDir = Arg(args, "--core", "");
            bool migrants = Arg(args, "--migrants", "1") != "0";
            Directory.CreateDirectory(dir);
            var rng = new Random(seed);
            _ = MapLibrary.All; // inizializza le mappe prima del parallelo

            // Archivio esistente
            string jsonPath = Path.Combine(dir, "library.json");
            var champions = new Genome[4];
            var hall = new List<Dictionary<string, string>>();
            int startGen = 0;
            if (File.Exists(jsonPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
                startGen = doc.RootElement.GetProperty("generations").GetInt32();
                foreach (var h in doc.RootElement.GetProperty("hall").EnumerateArray())
                {
                    var d = new Dictionary<string, string>();
                    foreach (var p in h.EnumerateObject()) d[p.Name] = p.Value.GetString();
                    hall.Add(d);
                }
                foreach (var c in doc.RootElement.GetProperty("champions").EnumerateArray())
                {
                    var e = StrategyLibrary.Entry.Parse(c.GetString());
                    int ci = Array.IndexOf(CivIds, e.Civ);
                    if (ci >= 0) champions[ci] = Genome.FromEntry(e, "archivio");
                }
            }

            var survivors = new List<Genome>[4];
            for (int c = 0; c < 4; c++)
            {
                survivors[c] = new List<Genome>();
                if (champions[c] != null) survivors[c].Add(champions[c]);
            }

            for (int gen = 0; gen < gens; gen++)
            {
                int g = startGen + gen;
                // Popolazione per civiltà
                var popu = new List<Genome>[4];
                for (int c = 0; c < 4; c++)
                {
                    var list = new List<Genome>();
                    foreach (var s in survivors[c]) list.Add(s.Clone());
                    // Migranti: le aperture campioni delle altre civiltà (tutte le classi esistono per tutte), così una scoperta
                    // fortunata di una civiltà non resta un vantaggio di strategia invece che di statistiche
                    if (migrants)
                        for (int c2 = 0; c2 < 4; c2++)
                        {
                            if (c2 == c || champions[c2] == null) continue;
                            var mg = champions[c2].Clone();
                            mg.Origin = "migrante da " + CivIds[c2];
                            if (list.All(x => x.Key != mg.Key)) list.Add(mg);
                        }
                    if (list.Count == 0)
                    {
                        for (int style = 0; style < SimMatch.BuildStyleCount; style++)
                            list.Add(new Genome { Steps = SimMatch.FormatOrder(CivIds[c], style).Split(' ').ToList(), Origin = "stile " + style });
                    }
                    int guard = 0;
                    while (list.Count < pop && guard++ < 200)
                    {
                        var parent = list[rng.Next(Math.Min(list.Count, 3))];
                        var child = Mutate(parent, CivIds[c], rng);
                        if (list.All(x => x.Key != child.Key)) list.Add(child);
                    }
                    popu[c] = list;
                }

                // Avversari: i campioni correnti delle altre civiltà (o la loro apertura di civiltà al primo giro)
                var oppLine = new string[4];
                for (int c = 0; c < 4; c++)
                    oppLine[c] = champions[c] != null ? champions[c].ToEntry(CivIds[c]).ToString()
                        : new StrategyLibrary.Entry { Civ = CivIds[c], Order = SimMatch.FormatOrder(CivIds[c], 0), Score = 0f }.ToString();

                // Partite: ogni genoma contro le altre tre civiltà su due mappe
                var jobs = new List<(int civ, int idx, int opp, string map)>();
                for (int c = 0; c < 4; c++)
                    for (int i = 0; i < popu[c].Count; i++)
                        for (int k = 1; k <= 3; k++)
                            for (int m = 0; m < 2; m++)
                                jobs.Add((c, i, (c + k) % 4, Maps[(k + g + m * 2) % Maps.Length]));
                var scores = new double[jobs.Count];
                Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, ji =>
                {
                    var j = jobs[ji];
                    var st = new SimSettings
                    {
                        Seed = 7, MapId = j.map, CivA = CivIds[j.civ], CivB = CivIds[j.opp], LevelA = AiLevel.Media, LevelB = AiLevel.Media,
                        GenomeA = popu[j.civ][j.idx].ToEntry(CivIds[j.civ]).ToString(), GenomeB = oppLine[j.opp], MaxSeconds = cap,
                    };
                    var r = new SimMatch(st).Run();
                    double s = r.Winner == 0 ? 1.0 + 0.15 * (1.0 - r.Time / cap) : (r.Winner < 0 ? 0.4 : 0.05 * r.Time / cap);
                    scores[ji] = s;
                });
                var sum = new Dictionary<(int, int), (double s, int n)>();
                for (int ji = 0; ji < jobs.Count; ji++)
                {
                    var key = (jobs[ji].civ, jobs[ji].idx);
                    sum.TryGetValue(key, out var v);
                    sum[key] = (v.s + scores[ji], v.n + 1);
                }
                Console.WriteLine($"Generazione {g + 1}: {jobs.Count} partite");
                for (int c = 0; c < 4; c++)
                {
                    for (int i = 0; i < popu[c].Count; i++) popu[c][i].Score = (float)(sum[(c, i)].s / sum[(c, i)].n);
                    popu[c].Sort((a, b) => b.Score.CompareTo(a.Score));
                    var best = popu[c][0];
                    bool changed = champions[c] == null || champions[c].Key != best.Key;
                    Console.WriteLine($"  {CivIds[c]}: campione {best.Score:F3} ({best.Origin}) {(changed ? "NUOVO" : "confermato")}  [{string.Join(" ", best.Steps)}] A{best.AssaultMul:F2} V{best.VisionExtra}; popolazione " + string.Join(" ", popu[c].Select(x => x.Score.ToString("F2", Ci))));
                    if (changed)
                        hall.Add(new Dictionary<string, string> { ["civ"] = CivIds[c], ["generation"] = (g + 1).ToString(), ["score"] = best.Score.ToString("0.000", Ci), ["entry"] = best.ToEntry(CivIds[c]).ToString(), ["origin"] = best.Origin });
                    champions[c] = best;
                    survivors[c] = popu[c].Take(2).ToList();
                    foreach (var sv in survivors[c]) sv.Origin = sv == best ? "campione g" + (g + 1) : "sopravvissuto g" + (g + 1);
                }
                Save(dir, coreDir, champions, hall, g + 1);
            }
            return 0;
        }

        /// <summary>Andamento di una partita ogni 100 s: soldati vivi, reggimenti, tier, risorse (diagnostica).</summary>
        static string Producers(SimMatch m, int team)
        {
            int n = 0, busy = 0;
            foreach (var b in m.Buildings)
                if (b.Team == team && !b.Destroyed && b.Complete && SimMatch.IsProducer(b)) { n++; if (b.Training >= 0) busy++; }
            return busy + ":" + n;
        }

        /// <summary>Edifici di produzione fermi con la coda vuota (diagnostica): tipo e, tra parentesi, se la squadra risparmia.</summary>
        static string IdleProducers(SimMatch m, int team)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var b in m.Buildings)
                if (b.Team == team && SimMatch.IsProducer(b) && b.Training < 0)
                    sb.Append(b.Kind).Append(b.TrainQueue.Count > 0 ? "(coda)" : "").Append(' ');
            return sb.Length == 0 ? "-" : sb.ToString().Trim();
        }

        public static int Timeline(string[] args)
        {
            var st = new SimSettings { Seed = int.Parse(Arg(args, "--seed", "7"), Ci), MapId = Arg(args, "--map", "anello"), CivA = Arg(args, "--civs", "comuni,selvascura").Split(',')[0], CivB = Arg(args, "--civs", "comuni,selvascura").Split(',')[1], LevelA = Arg(args, "--level", "media") == "difficile" ? AiLevel.Difficile : AiLevel.Media, LevelB = Arg(args, "--level", "media") == "difficile" ? AiLevel.Difficile : AiLevel.Media, MaxSeconds = float.Parse(Arg(args, "--duration", "3000"), Ci) };
            st.ClassicA = Arg(args, "--classic", "") == "0"; st.ClassicB = Arg(args, "--classic", "") == "1";
            st.CalmA = Arg(args, "--calm", "") == "0" || Arg(args, "--calm", "") == "both"; st.CalmB = Arg(args, "--calm", "") == "1" || Arg(args, "--calm", "") == "both";
            var m = new SimMatch(st);
            if (Arg(args, "--deaths", null) != null) m.DebugWorkerDeaths = new List<string>();
            float next = 0f;
            while (!m.Over && m.Time < st.MaxSeconds)
            {
                m.Step();
                if (m.Time >= next)
                {
                    next += 100f;
                    if (m.DebugWorkerDeaths != null) { foreach (var l in m.DebugWorkerDeaths) Console.WriteLine("   morto " + l); m.DebugWorkerDeaths.Clear(); }
                    int[] sol = new int[2], reg = new int[2], fight = new int[2];
                    foreach (var r in m.Regiments) if (r.Alive > 0) { sol[r.Team] += r.Alive; reg[r.Team]++; if (r.Mode == RegimentMode.Combattimento) fight[r.Team] += r.Alive; }
                    float dumpAt = float.Parse(Arg(args, "--dump", "-1"), Ci);
                    if (dumpAt > 0f && Math.Abs(m.Time - dumpAt) < 50f)
                        for (int dt2 = 0; dt2 < 2; dt2++)
                        {
                            Console.WriteLine($"  squadra {dt2}: corsia {(m.AiLaneOn(dt2) ? "attiva" : "no")} {m.AiLane(dt2).X:F0},{m.AiLane(dt2).Y:F0}");
                            foreach (var r in m.Regiments)
                                if (r.Team == dt2 && r.Alive > 0)
                                    Console.WriteLine($"    {r.Id} {r.Class} n={r.Alive} pos {r.Centroid.X:F0},{r.Centroid.Y:F0} modo {r.Mode} ondata {m.AiInWave(dt2, r.Id)} incursore {m.AiRaider(dt2, r.Id)} ordine {(r.Order.Active ? r.Order.Destination.X.ToString("F0") + "," + r.Order.Destination.Y.ToString("F0") : "-")} bersaglio {(r.Order.TargetBuilding != null ? r.Order.TargetBuilding.Kind.ToString() : (r.Order.Target != null ? "reggimento" : "-"))} forming {r.Forming}");
                        }
                    Console.WriteLine($"t={m.Time,5:F0} soldati {sol[0],6}/{sol[1],6} reggimenti {reg[0],3}/{reg[1],3} in combattimento {fight[0],6}/{fight[1],6} tier {m.Teams[0].Tier}/{m.Teams[1].Tier} cibo {m.Teams[0].Food:F0}/{m.Teams[1].Food:F0} legno {m.Teams[0].Wood:F0}/{m.Teams[1].Wood:F0} oro {m.Teams[0].Gold:F0}/{m.Teams[1].Gold:F0} ratecibo {m.Teams[0].FoodRate:F1}/{m.Teams[1].FoodRate:F1} municipio {m.Teams[0].Municipio.Hp:F0}/{m.Teams[1].Municipio.Hp:F0} dist {DistToEnemyTown(m, 0):F0}/{DistToEnemyTown(m, 1):F0} obiettivo {m.AiTargetOf(0)}{(m.AiWaveOf(0) ? "*" : "")}/{m.AiTargetOf(1)}{(m.AiWaveOf(1) ? "*" : "")} produttori {Producers(m, 0)}/{Producers(m, 1)} pop {m.PopulationOf(0)}/{m.PopulationOf(1)}");
                    if (Arg(args, "--eco", null) != null)
                        for (int et = 0; et < 2; et++)
                        {
                            var kinds = new SortedDictionary<string, int>();
                            foreach (var b in m.Buildings) if (b.Team == et && !b.Destroyed) { string k = b.Kind.ToString() + (b.Complete ? "" : "~"); kinds[k] = kinds.TryGetValue(k, out int v) ? v + 1 : 1; }
                            var sbk = new StringBuilder();
                            foreach (var kv in kinds) sbk.Append(kv.Key).Append(kv.Value).Append(' ');
                            int lostB = 0; foreach (var b in m.Buildings) if (b.Team == et && b.Destroyed) lostB++;
                            Console.WriteLine($"        [{et}] lavoratori {m.WorkerCount(et)} (liberi {m.IdleWorkerCount(et)}, persi {m.Teams[et].WorkersLost}) rese c/l/o {m.Teams[et].FoodRate:F1}/{m.Teams[et].WoodRate:F1}/{m.Teams[et].GoldRate:F1} edifici persi {lostB}: {sbk}");
                        }
                    if (Arg(args, "--debug", null) != null) Console.WriteLine("        " + m.AiDebug(0) + " | " + m.AiDebug(1) + "  " + m.NeedsDebug(0) + " | " + m.NeedsDebug(1) + "   fermi: " + IdleProducers(m, 0) + " | " + IdleProducers(m, 1));
                }
            }
            for (int t = 0; t < 2; t++)
            {
                var sb = new StringBuilder("legno speso squadra " + t + ":");
                for (int k = 0; k < SimMatch.SpentUnits; k++) if (m.WoodSpent[t, k] > 0) sb.Append(" " + GameRules.BuildingName((BuildingKind)k) + " " + m.WoodSpent[t, k].ToString("F0"));
                sb.Append(" unità " + m.WoodSpent[t, SimMatch.SpentUnits].ToString("F0") + " estrattori+ " + m.WoodSpent[t, SimMatch.SpentExtractorUpgrades].ToString("F0") + " tier " + m.WoodSpent[t, SimMatch.SpentTier].ToString("F0"));
                Console.WriteLine(sb.ToString());
            }
            return 0;
        }

        /// <summary>Distanza media dal Municipio nemico dei soldati della squadra (m).</summary>
        static float DistToEnemyTown(SimMatch m, int t)
        {
            float sum = 0f; int n = 0;
            foreach (var r in m.Regiments) if (r.Team == t && r.Alive > 0) { sum += Vec2.Distance(r.Centroid, m.Teams[1 - t].CapitalPos) * r.Alive; n += r.Alive; }
            return n > 0 ? sum / n : 0f;
        }

        static int TierBefore(List<string> steps, int pos)
        {
            int tier = 1;
            for (int i = 0; i < pos && i < steps.Count; i++)
                if (steps[i][0] == 'T') tier = Math.Max(tier, int.Parse(steps[i].Substring(1)));
            return tier;
        }

        static Genome Mutate(Genome parent, string civ, Random rng)
        {
            var g = parent.Clone();
            g.Origin = "mutazione";
            int ops = 1 + rng.Next(2);
            for (int o = 0; o < ops; o++)
            {
                switch (rng.Next(8))
                {
                    case 0: case 1: // ritocca un conteggio
                    {
                        int i = rng.Next(g.Steps.Count); var t = g.Steps[i];
                        if (t[0] == 'T') break;
                        int d = rng.Next(2) == 0 ? -1 : 1;
                        if (t[0] == 'F') g.Steps[i] = "F" + Math.Max(1, Math.Min(10, int.Parse(t.Substring(1)) + d));
                        else { var p = t.Substring(1).Split('x'); int max = t[0] == 'R' ? 6 : 3; g.Steps[i] = t[0] + p[0] + "x" + Math.Max(1, Math.Min(max, int.Parse(p[1]) + d)); }
                        break;
                    }
                    case 2: // cambia classe di un reclutamento
                    {
                        var idx = Enumerable.Range(0, g.Steps.Count).Where(i => g.Steps[i][0] == 'R').ToList();
                        if (idx.Count == 0) break;
                        int i = idx[rng.Next(idx.Count)];
                        int tier = TierBefore(g.Steps, i);
                        var ok = Enumerable.Range(0, UnitClasses.Count).Where(c => c != (int)UnitClass.Speciale && GameRules.TierOf((UnitClass)c) <= tier).ToList();
                        g.Steps[i] = "R" + ok[rng.Next(ok.Count)] + "x" + g.Steps[i].Split('x')[1];
                        break;
                    }
                    case 3: case 4: // inserisce un passo
                    {
                        if (g.Steps.Count >= 16) break;
                        int pos = rng.Next(g.Steps.Count + 1);
                        int tier = TierBefore(g.Steps, pos);
                        int r = rng.Next(8);
                        string tok;
                        if (r < 5)
                        {
                            var ok = Enumerable.Range(0, UnitClasses.Count).Where(c => c != (int)UnitClass.Speciale && GameRules.TierOf((UnitClass)c) <= tier).ToList();
                            tok = "R" + ok[rng.Next(ok.Count)] + "x" + (1 + rng.Next(3));
                        }
                        else if (r == 5) tok = "F" + (2 + rng.Next(5));
                        else
                        {
                            var kinds = new List<BuildingKind> { BuildingKind.Caserma, BuildingKind.Torre };
                            if (tier >= 2) kinds.Add(BuildingKind.Fabbro);
                            tok = "B" + (int)kinds[rng.Next(kinds.Count)] + "x" + (1 + rng.Next(2));
                        }
                        g.Steps.Insert(pos, tok);
                        break;
                    }
                    case 5: // toglie un passo
                        if (g.Steps.Count > 5) { int i = rng.Next(g.Steps.Count); if (g.Steps[i][0] != 'T') g.Steps.RemoveAt(i); }
                        break;
                    case 6: // scambia due passi adiacenti
                    {
                        int i = rng.Next(Math.Max(1, g.Steps.Count - 1));
                        if (i + 1 < g.Steps.Count) { var t = g.Steps[i]; g.Steps[i] = g.Steps[i + 1]; g.Steps[i + 1] = t; }
                        break;
                    }
                    default: // parametri di stile
                        if (rng.Next(2) == 0) g.AssaultMul = Math.Max(0.7f, Math.Min(1.5f, g.AssaultMul + (rng.Next(2) == 0 ? -0.1f : 0.1f)));
                        else g.VisionExtra = Math.Max(0, Math.Min(4, g.VisionExtra + (rng.Next(2) == 0 ? -1 : 1)));
                        break;
                }
            }
            return g;
        }

        static string Describe(string order)
        {
            var parts = new List<string>();
            foreach (var tok in order.Split(' '))
            {
                if (tok.Length == 0) continue;
                if (tok[0] == 'F') parts.Add("fattorie fino a " + tok.Substring(1));
                else if (tok[0] == 'T') parts.Add("Municipio al tier " + tok.Substring(1));
                else
                {
                    var p = tok.Substring(1).Split('x');
                    if (tok[0] == 'R') parts.Add(p[1] + " reggimenti di " + GameRules.ClassName((UnitClass)int.Parse(p[0])));
                    else parts.Add(GameRules.BuildingName((BuildingKind)int.Parse(p[0])) + " fino a " + p[1]);
                }
            }
            return string.Join(", ", parts);
        }

        static void Save(string dir, string coreDir, Genome[] champions, List<Dictionary<string, string>> hall, int generations)
        {
            var entries = new List<string>();
            for (int c = 0; c < 4; c++) if (champions[c] != null) entries.Add(champions[c].ToEntry(CivIds[c]).ToString());
            using (var ms = new MemoryStream())
            {
                using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
                {
                    w.WriteStartObject();
                    w.WriteNumber("generations", generations);
                    w.WriteStartArray("champions"); foreach (var e in entries) w.WriteStringValue(e); w.WriteEndArray();
                    w.WriteStartArray("hall");
                    foreach (var h in hall) { w.WriteStartObject(); foreach (var kv in h) w.WriteString(kv.Key, kv.Value); w.WriteEndObject(); }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }
                File.WriteAllBytes(Path.Combine(dir, "library.json"), ms.ToArray());
            }
            var md = new StringBuilder();
            md.AppendLine("# Strategie apprese dall'IA");
            md.AppendLine();
            md.AppendLine("Generato da `VexillumTool evolve` (ricerca evolutiva con auto-gioco, livello Media). Il punteggio è la media sulle partite della generazione (vittoria ≈ 1, pareggio per tempo 0,4, sconfitta ≈ 0): non è confrontabile tra generazioni, perché gli avversari cambiano.");
            md.AppendLine();
            md.AppendLine("## Campioni attuali (generazione " + generations + ")");
            for (int c = 0; c < 4; c++)
            {
                if (champions[c] == null) continue;
                var e = champions[c].ToEntry(CivIds[c]);
                md.AppendLine("- **" + CivIds[c] + "** (punteggio " + e.Score.ToString("0.000", Ci) + ", assalto ×" + e.AssaultMul.ToString("0.00", Ci) + ", torri di avvistamento +" + e.VisionExtra + "): " + Describe(e.Order) + ". `" + e.Order + "`");
            }
            md.AppendLine();
            md.AppendLine("## Archivio storico (ogni campione nuovo)");
            foreach (var h in hall)
                md.AppendLine("- g" + h["generation"] + " " + h["civ"] + " " + h["score"] + " (" + h["origin"] + "): `" + h["entry"] + "`");
            File.WriteAllText(Path.Combine(dir, "HALL_OF_FAME.md"), md.ToString());
            if (!string.IsNullOrEmpty(coreDir))
            {
                var cs = new StringBuilder();
                cs.AppendLine("namespace Vexillum.Core.Sim");
                cs.AppendLine("{");
                cs.AppendLine("    /// <summary>Generato da <c>VexillumTool evolve</c>: non modificare a mano.</summary>");
                cs.AppendLine("    public static class StrategyLibraryData");
                cs.AppendLine("    {");
                cs.AppendLine("        public static readonly string[] Entries =");
                cs.AppendLine("        {");
                foreach (var e in entries) cs.AppendLine("            \"" + e + "\",");
                cs.AppendLine("        };");
                cs.AppendLine("    }");
                cs.AppendLine("}");
                File.WriteAllText(Path.Combine(coreDir, "StrategyLibraryData.cs"), cs.ToString());
            }
        }
    }
}
