using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace VexillumTool
{
    static class Program
    {
        static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                Console.WriteLine("Uso:");
                Console.WriteLine("  test                         esegue i test del codice Core");
                Console.WriteLine("  sample <file.vxr> [--battle] [--regiments N] [--duration S] [--seed N] [--civs a,b]");
                Console.WriteLine("                               partita simulata dal simulatore headless, registrata in replay");
                Console.WriteLine("  balance [--mode battle|campaign|both] [--games N] [--threads T] [--regiments N] [--save-dir D] [--csv F]");
                Console.WriteLine("                               campagna di partite IA contro IA: tassi di vittoria per civiltà e per classe");
                Console.WriteLine("  info <file.vxr>              riepilogo di un replay");
                Console.WriteLine("  map [seed]                   stampa la mappa generata");
                return 1;
            }
            switch (args[0])
            {
                case "test": return Tests.Run();
                case "sample": return SimCommands.Sample(args);
                case "balance": return SimCommands.Balance(args);
                case "info": return Info(args[1]);
                case "map": return PrintMap(args.Length > 1 ? int.Parse(args[1]) : 7);
                case "digest": return Digest(args[1]);
                default: Console.WriteLine("Comando sconosciuto: " + args[0]); return 1;
            }
        }

        static int Info(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var r = ReplayReader.Open(bytes);
            using var doc = JsonDocument.Parse(r.HeaderJson);
            Console.WriteLine($"Formato v{r.Version}, {bytes.Length:N0} byte, {r.Segments.Count} segmenti, troncato={r.Truncated}");
            Console.WriteLine("Modalità: " + doc.RootElement.GetProperty("mode").GetString());
            foreach (var t in doc.RootElement.GetProperty("teams").EnumerateArray())
                Console.WriteLine($"  Squadra {t.GetProperty("id").GetInt32()}: {t.GetProperty("name").GetString()} ({t.GetProperty("civ").GetString()})");
            int frames = 0, events = 0, maxSoldiers = 0;
            long raw = 0;
            foreach (var seg in r.Segments)
            {
                var fl = new List<ReplayFrame>();
                var el = new List<ReplayEvent>();
                ReplayReader.DecodeSegment(seg, fl, el);
                frames += fl.Count; events += el.Count; raw += seg.UncompressedLength;
                foreach (var f in fl) maxSoldiers = Math.Max(maxSoldiers, f.Soldiers.Count);
            }
            Console.WriteLine($"Frame: {frames}, eventi: {events}, soldati max: {maxSoldiers}, dati non compressi: {raw:N0} byte");
            Console.WriteLine("Risultato: " + (r.ResultJson ?? "(assente)"));
            return 0;
        }

        /// <summary>
        /// Impronta di ogni frame (una riga per frame) per confrontare lettori in linguaggi diversi:
        /// tempo, regioni, squadre, reggimenti e una somma di controllo dei soldati.
        /// </summary>
        static int Digest(string path)
        {
            var r = ReplayReader.Open(File.ReadAllBytes(path));
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var seg in r.Segments)
            {
                var fl = new List<ReplayFrame>();
                var el = new List<ReplayEvent>();
                ReplayReader.DecodeSegment(seg, fl, el);
                foreach (var f in fl)
                {
                    long sum = 0;
                    foreach (var s in f.Soldiers) sum = (sum * 31 + s.Id + s.X * 7 + s.Z * 13 + s.Regiment * 17 + s.Health) % 1000000007L;
                    long rs = 0;
                    foreach (var g in f.Regiments) rs = (rs * 31 + g.Id + g.Team + g.UnitClass + g.Mode + g.Soldiers + g.X + g.Z + g.Facing) % 1000000007L;
                    long ts = 0;
                    foreach (var t in f.Teams) ts = (ts * 31 + (long)Math.Floor(t.Food) + (long)Math.Floor(t.Wood) + (long)Math.Floor(t.Gold) + t.Flags) % 1000000007L;
                    long gs = 0;
                    foreach (var g in f.Regions) gs = (gs * 31 + g.Owner + g.CapturingTeam + g.Progress + g.Flags) % 1000000007L;
                    Console.WriteLine(string.Format(ci, "F {0:F2} {1} {2} {3} {4} {5} {6}", f.Time, f.Soldiers.Count, sum, f.Regiments.Count, rs, ts, gs));
                }
                foreach (var e in el)
                {
                    int ps = 0;
                    foreach (var b in e.Payload) ps = ps * 31 + b & 0xFFFFFF;
                    Console.WriteLine(string.Format(ci, "E {0:F2} {1} {2}", e.Time, (int)e.Kind, ps));
                }
            }
            return 0;
        }

        static int PrintMap(int seed)
        {
            var map = MapGenerator.Generate(seed);
            foreach (var r in map.Regions)
                Console.WriteLine($"{r.Id,2} {r.Name,-14} {r.Kind,-9} ({r.X,7:F0},{r.Z,7:F0}) cap={r.CapitalOf,2} vicini=[{string.Join(",", r.Neighbors)}]");
            return 0;
        }
    }

    static class Tests
    {
        static int _failures;
        static int _checks;

        static void Check(bool cond, string what)
        {
            _checks++;
            if (!cond)
            {
                _failures++;
                Console.WriteLine("FALLITO: " + what);
            }
        }

        public static int Run()
        {
            MapTests();
            CivTests();
            VarIntTests();
            ReplayRoundTrip();
            ReplayTruncation();
            SimTests.Run(Check);
            Console.WriteLine(_failures == 0 ? $"OK: {_checks} verifiche superate" : $"{_failures} verifiche fallite su {_checks}");
            return _failures == 0 ? 0 : 1;
        }

        static void MapTests()
        {
            var a = MapGenerator.Generate(42);
            var b = MapGenerator.Generate(42);
            var c = MapGenerator.Generate(43);
            int n = a.Regions.Length;
            Check(n == 25, "25 regioni");
            bool same = true, differs = false;
            for (int i = 0; i < n; i++)
            {
                same &= a.Regions[i].X == b.Regions[i].X && a.Regions[i].Z == b.Regions[i].Z && a.Regions[i].Kind == b.Regions[i].Kind && a.Regions[i].Name == b.Regions[i].Name;
                differs |= a.Regions[i].X != c.Regions[i].X;
            }
            Check(same, "mappa deterministica a parità di seme");
            Check(differs, "semi diversi danno mappe diverse");
            for (int i = 0; i < n; i++)
            {
                var m = a.Regions[n - 1 - i];
                Check(Math.Abs(a.Regions[i].X + m.X) < 1e-3f && Math.Abs(a.Regions[i].Z + m.Z) < 1e-3f, "simmetria centrale regione " + i);
                Check(a.Regions[i].Kind == m.Kind, "simmetria dei tipi regione " + i);
                foreach (int nb in a.Regions[i].Neighbors)
                    Check(Array.IndexOf(a.Regions[nb].Neighbors, i) >= 0, $"adiacenza simmetrica {i}-{nb}");
                Check(a.Regions[i].Neighbors.Length >= 2, "almeno due vicini per regione " + i);
            }
            Check(a.Capitals.Length == 2 && a.Capitals[0] != a.Capitals[1], "due capitali distinte");
            Check(a.Regions[a.Capitals[0]].Kind == RegionKind.Rocca, "la capitale è una rocca");
            Check(a.Capitals[1] == n - 1 - a.Capitals[0], "capitali speculari");
            // Il grafo delle regioni è connesso (ogni regione raggiungibile dalla capitale)
            var seen = new bool[n];
            var stack = new Stack<int>();
            stack.Push(a.Capitals[0]); seen[a.Capitals[0]] = true;
            while (stack.Count > 0)
                foreach (int nb in a.Regions[stack.Pop()].Neighbors)
                    if (!seen[nb]) { seen[nb] = true; stack.Push(nb); }
            Check(Array.TrueForAll(seen, x => x), "grafo delle regioni connesso");
            // Seeds diversi: nessuna eccezione e capitali valide
            for (int s = 0; s < 200; s++)
            {
                var m = MapGenerator.Generate(s);
                Check(m.Capitals[0] != m.Capitals[1], "capitali distinte seme " + s);
                bool village = false;
                foreach (int nb in m.Regions[m.Capitals[0]].Neighbors) village |= m.Regions[nb].Kind == RegionKind.Villaggio;
                Check(village, "villaggio vicino alla capitale seme " + s);
            }
        }

        static void CivTests()
        {
            Check(Civilizations.All.Length == 4, "quattro civiltà");
            foreach (var civ in Civilizations.All)
            {
                Check(civ.UnitNames.Length == UnitClasses.Count && Array.TrueForAll(civ.UnitNames, s => !string.IsNullOrEmpty(s)), "nomi unità " + civ.Id);
                Check(civ.AiComposition.Length == UnitClasses.Count, "pesi IA per 5 classi " + civ.Id);
                Check(!string.IsNullOrEmpty(civ.SpecialDescription), "descrizione unità speciale " + civ.Id);
                float sum = 0; foreach (var w in civ.AiComposition) sum += w;
                Check(Math.Abs(sum - 1f) < 0.01f, "pesi IA sommano a 1 " + civ.Id);
                Check(civ.StartingArmy.Length >= 5, "esercito iniziale " + civ.Id);
                Check(Array.TrueForAll(civ.StartingArmy, c => civ.Stats(c).Tier == GameRules.StartTier), "esercito iniziale solo tier 1 " + civ.Id);
                for (int i = 0; i < UnitClasses.Count; i++)
                {
                    var s = civ.Units[i];
                    Check(s.RegimentSize > 0 && s.Health > 0 && s.Speed > 0 && s.MeleeDamage > 0 && s.RecruitTime > 0, $"statistiche positive {civ.Id}/{i}");
                    Check(s.Tier == GameRules.TierOf((UnitClass)i), $"tier coerente {civ.Id}/{i}");
                    Check((int)s.Archetype < UnitClasses.BaseCount, $"archetipo base {civ.Id}/{i}");
                    if (i < UnitClasses.BaseCount) Check(s.Archetype == (UnitClass)i, $"archetipo = classe {civ.Id}/{i}");
                }
                var sp = civ.Stats(UnitClass.Speciale);
                Check(Math.Abs(sp.CostFood + sp.CostWood + sp.CostGold - 420f) < 0.01f, "unità speciale: costo totale 420 " + civ.Id);
                Check(sp.Tier == 4, "unità speciale al tier 4 " + civ.Id);
            }
            Check(Civilizations.Get(Civilizations.Comuni).Stats(UnitClass.Fanteria).RegimentSize == 240, "Comuni: fanteria +20% soldati");
            Check(Math.Abs(Civilizations.Get(Civilizations.Selvascura).Stats(UnitClass.Arcieri).RangedRange - 112.5f) < 0.01f, "Selvascura: gittata +25%");
            Check(Math.Abs(Civilizations.Get(Civilizations.Grifone).Stats(UnitClass.Cavalleria).ChargeBonus - 1.25f) < 0.001f, "Grifone: carica +25%");
            Check(Civilizations.Get(Civilizations.Aldria).Stats(UnitClass.Fanteria).Health == 100f, "Aldria: nessun modificatore di classe");
            Check(Civilizations.Get(Civilizations.Grifone).Stats(UnitClass.Speciale).IsCavalry, "Grifone: speciale = cavalleria");
            Check(Civilizations.Get(Civilizations.Selvascura).Stats(UnitClass.Speciale).IsRanged, "Selvascura: speciale = tiratori");
            Check(Math.Abs(Civilizations.Get(Civilizations.Comuni).Stats(UnitClass.Speciale).RecruitTime - 32f) < 0.01f, "Comuni: reclutamento -20% anche sulla speciale");

            // Tier: sblocchi e costi di evoluzione crescenti, uguali per tutti
            Check(GameRules.TierOf(UnitClass.Fanteria) == 1 && GameRules.TierOf(UnitClass.Arcieri) == 1, "tier 1: fanteria e arcieri");
            Check(GameRules.TierOf(UnitClass.Picchieri) == 2 && GameRules.TierOf(UnitClass.Cavalleria) == 3 && GameRules.TierOf(UnitClass.Speciale) == 4, "tier 2/3/4");
            Check(!GameRules.TierUpgrade(1, out _, out _, out _, out _) && !GameRules.TierUpgrade(5, out _, out _, out _, out _), "nessuna evoluzione fuori da 2–4");
            float prev = 0f;
            for (int t = 2; t <= GameRules.MaxTier; t++)
            {
                Check(GameRules.TierUpgrade(t, out float uf, out float uw, out float ui, out float us), "evoluzione al tier " + t);
                float total = uf + uw + ui;
                Check(total > prev && us > 0f, "costo crescente al tier " + t);
                prev = total;
            }
            var rf = RegionSample.MakeFlags(5, true);
            Check(new RegionSample { Flags = rf }.Farms == 5 && (rf & 0x08) != 0, "flag regione: fattorie e costruzione");
            var flags = TeamSample.MakeFlags(true, 3, true);
            Check((flags & 1) == 1 && new TeamSample { Flags = flags }.Tier == 3 && (flags & 0x10) != 0, "flag squadra: tier ed evoluzione");
        }

        static void VarIntTests()
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            ulong[] us = { 0, 1, 127, 128, 255, 300, 16383, 16384, uint.MaxValue, ((ulong)uint.MaxValue << 1) | 1 };
            int[] ss = { 0, 1, -1, 63, -64, 64, -65, 1000, -1000, short.MaxValue * 2, short.MinValue * 2, int.MaxValue, int.MinValue };
            foreach (var u in us) BinaryUtil.WriteVarUInt(w, u);
            foreach (var s in ss) BinaryUtil.WriteVarInt(w, s);
            w.Flush();
            ms.Position = 0;
            var r = new BinaryReader(ms);
            foreach (var u in us) Check(BinaryUtil.ReadVarUInt(r) == u, "varuint " + u);
            foreach (var s in ss) Check(BinaryUtil.ReadVarInt(r) == s, "varint " + s);
        }

        static List<ReplayFrame> MakeFrames(int count, out List<ReplayEvent> events)
        {
            var rng = new Rng(99);
            var frames = new List<ReplayFrame>();
            events = new List<ReplayEvent>();
            var alive = new List<SoldierSample>();
            uint nextId = 1;
            for (int i = 0; i < 500; i++)
                alive.Add(new SoldierSample { Id = nextId++, X = (short)rng.Range(-8000, 8000), Z = (short)rng.Range(-8000, 8000), Regiment = (ushort)(1 + i / 100), Health = 255 });
            for (int f = 0; f < count; f++)
            {
                var fr = new ReplayFrame { Time = f * 0.5f };
                for (int r = 0; r < 25; r++) fr.Regions.Add(new RegionSample { Owner = (byte)(r % 3 == 2 ? 0xFF : r % 3), CapturingTeam = 0xFF, Progress = (byte)(f % 256), Flags = RegionSample.MakeFlags(r % 5, f % 9 == 0) });
                fr.Teams.Add(new TeamSample { Food = 800 + f, Wood = 400 - f, Gold = 12.5f * f, Flags = TeamSample.MakeFlags(false, 1 + f / 40, f % 40 > 30) });
                fr.Teams.Add(new TeamSample { Food = 1, Wood = 2, Gold = 3, Flags = (byte)(f > 50 ? 1 : 0) });
                for (int g = 1; g <= 6; g++)
                    fr.Regiments.Add(new RegimentSample { Id = (ushort)g, Team = (byte)(g % 2), UnitClass = (byte)(g % 5), Mode = (byte)(f % 3), Soldiers = (ushort)(100 - f / 2), MaxSoldiers = 100, X = (short)(g * 100 + f), Z = (short)(-g * 50 - f), Facing = (byte)(f * 3), TargetX = 1000, TargetZ = -1000 });

                // movimento, morti, nascite, cambio di reggimento
                for (int i = 0; i < alive.Count; i++)
                {
                    var s = alive[i];
                    s.X = BinaryUtil.ClampShort(s.X + rng.Range(-40, 41));
                    s.Z = BinaryUtil.ClampShort(s.Z + rng.Range(-40, 41));
                    if (f % 7 == 3 && i % 50 == 0) s.X = BinaryUtil.ClampShort(s.X + 3000); // salto grande
                    s.Health = (byte)Math.Max(1, s.Health - rng.Range(0, 3));
                    alive[i] = s;
                }
                for (int k = 0; k < 5 && alive.Count > 0; k++) alive.RemoveAt(rng.Range(0, alive.Count));
                if (f % 4 == 0)
                    for (int k = 0; k < 20; k++)
                        alive.Add(new SoldierSample { Id = nextId++, X = (short)rng.Range(-100, 100), Z = 0, Regiment = 7, Health = 255 });
                if (f == 30) { var s = alive[10]; s.Regiment = 9; alive[10] = s; }
                // Elenco mescolato: il writer deve ordinarlo
                var shuffled = new List<SoldierSample>(alive);
                if (f % 5 == 1)
                    for (int i = shuffled.Count - 1; i > 0; i--) { int j = rng.Range(0, i + 1); var t = shuffled[i]; shuffled[i] = shuffled[j]; shuffled[j] = t; }
                fr.Soldiers.AddRange(shuffled);
                frames.Add(fr);

                if (f % 3 == 0) events.Add(ReplayEvent.Volley(fr.Time, 2, 100, -200, 150));
                if (f == 10) events.Add(ReplayEvent.RegionCaptured(fr.Time, 300, 1, 0xFF));
                if (f == 20) events.Add(ReplayEvent.Message(fr.Time, "Città conquistata: «Valbruna»"));
                if (f == 30) events.Add(ReplayEvent.TierReached(fr.Time, 0, 2));
            }
            events.Add(ReplayEvent.MatchEnded(count * 0.5f, 1));
            return frames;
        }

        static byte[] WriteReplay(List<ReplayFrame> frames, List<ReplayEvent> events, bool finish)
        {
            var map = MapGenerator.Generate(5);
            var teams = new[]
            {
                new ReplayTeamInfo { Name = "Giocatore \"uno\"", CivId = "grifone", Color = "#3f7be0" },
                new ReplayTeamInfo { Name = "IA", CivId = "aldria", Color = "#d9483b", IsAI = true },
            };
            string header = ReplayHeader.Build(map, teams, "partita", new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));
            var ms = new MemoryStream();
            using (var w = new ReplayWriter(ms, header, 10f, ownsStream: false))
            {
                int e = 0;
                foreach (var f in frames)
                {
                    while (e < events.Count && events[e].Time <= f.Time) w.AddEvent(events[e++]);
                    w.WriteFrame(f);
                }
                while (e < events.Count) w.AddEvent(events[e++]);
                if (finish) w.Finish(ReplayHeader.BuildResult(1, frames.Count * 0.5f, "test"));
            }
            return ms.ToArray();
        }

        static void ReplayRoundTrip()
        {
            var frames = MakeFrames(80, out var events);
            var bytes = WriteReplay(frames, events, true);
            var reader = ReplayReader.Open(bytes);
            Check(!reader.Truncated, "file completo non troncato");
            Check(reader.Segments.Count == 4, "4 segmenti da 10 s per 40 s (" + reader.Segments.Count + ")");
            Check(reader.ResultJson != null && reader.ResultJson.Contains("\"winner\":1"), "risultato presente");

            using (var doc = JsonDocument.Parse(reader.HeaderJson))
            {
                var root = doc.RootElement;
                Check(root.GetProperty("format").GetString() == "vexillum-replay", "header: format");
                Check(root.GetProperty("formatVersion").GetInt32() == ReplayFormat.Version, "header: versione");
                Check(root.GetProperty("map").GetProperty("regions").GetArrayLength() == 25, "header: 25 regioni");
                Check(root.GetProperty("teams")[0].GetProperty("name").GetString() == "Giocatore \"uno\"", "header: escape JSON");
                Check(root.GetProperty("civs").GetArrayLength() == 4, "header: 4 civiltà");
                Check(Math.Abs(root.GetProperty("coordScale").GetDouble() - 0.1) < 1e-9, "header: scala coordinate");
            }

            var outFrames = new List<ReplayFrame>();
            var outEvents = new List<ReplayEvent>();
            foreach (var seg in reader.Segments) ReplayReader.DecodeSegment(seg, outFrames, outEvents);
            Check(outFrames.Count == frames.Count, $"numero di frame {outFrames.Count}/{frames.Count}");
            int n = Math.Min(outFrames.Count, frames.Count);
            bool allOk = true;
            for (int i = 0; i < n; i++)
            {
                var a = frames[i];
                var b = outFrames[i];
                var sorted = new List<SoldierSample>(a.Soldiers);
                sorted.Sort((x, y) => x.Id.CompareTo(y.Id));
                bool ok = a.Time == b.Time && a.Regions.Count == b.Regions.Count && a.Regiments.Count == b.Regiments.Count && sorted.Count == b.Soldiers.Count;
                for (int k = 0; ok && k < a.Regions.Count; k++) ok = a.Regions[k].Equals(b.Regions[k]);
                for (int k = 0; ok && k < a.Teams.Count; k++) ok = a.Teams[k].Equals(b.Teams[k]);
                for (int k = 0; ok && k < a.Regiments.Count; k++) ok = a.Regiments[k].Equals(b.Regiments[k]);
                for (int k = 0; ok && k < sorted.Count; k++) ok = sorted[k].Equals(b.Soldiers[k]);
                if (!ok) { Console.WriteLine("  frame diverso: " + i); allOk = false; }
            }
            Check(allOk, "tutti i frame identici dopo la rilettura");
            Check(outEvents.Count == events.Count, $"numero di eventi {outEvents.Count}/{events.Count}");
            bool evOk = outEvents.Count == events.Count;
            for (int i = 0; evOk && i < events.Count; i++)
                evOk = outEvents[i].Time == events[i].Time && outEvents[i].Kind == events[i].Kind && ((ReadOnlySpan<byte>)outEvents[i].Payload).SequenceEqual(events[i].Payload);
            Check(evOk, "eventi identici");
            var msg = outEvents.Find(e => e.Kind == ReplayEventKind.Message);
            Check(System.Text.Encoding.UTF8.GetString(msg.Payload) == "Città conquistata: «Valbruna»", "messaggio UTF-8");

            // Quantizzazioni
            Check(ReplayFormat.ToCoord(123.45f) == 1235 || ReplayFormat.ToCoord(123.45f) == 1234, "coordinata quantizzata");
            Check(ReplayFormat.ToCoord(99999f) == short.MaxValue, "coordinata saturata");
            Check(ReplayFormat.ToAngle(0f) == 0 && ReplayFormat.ToAngle((float)Math.PI) == 128 && ReplayFormat.ToAngle((float)(-Math.PI / 2)) == 192, "angolo quantizzato");
            Check(ReplayFormat.ToUnit(50f, 100f) == 128, "valore normalizzato");
        }

        static void ReplayTruncation()
        {
            var frames = MakeFrames(50, out var events);
            var full = WriteReplay(frames, events, false);
            var reader = ReplayReader.Open(full);
            Check(!reader.Truncated && reader.ResultJson == null, "file senza risultato ma integro");
            int segs = reader.Segments.Count;
            var cut = new byte[full.Length - 100];
            Array.Copy(full, cut, cut.Length);
            var r2 = ReplayReader.Open(cut);
            Check(r2.Truncated, "file tagliato riconosciuto come troncato");
            Check(r2.Segments.Count == segs - 1, "segmenti completi letti dal file tagliato");
            var fl = new List<ReplayFrame>(); var el = new List<ReplayEvent>();
            foreach (var s in r2.Segments) ReplayReader.DecodeSegment(s, fl, el);
            Check(fl.Count > 0, "frame leggibili dal file tagliato");
        }
    }
}
