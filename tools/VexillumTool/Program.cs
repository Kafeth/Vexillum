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
                Console.WriteLine("  sample <file.vxr> [--battle] [--regiments N] [--duration S (0 = nessun limite, predefinito per le partite; 240 per --battle)] [--seed N] [--civs a,b]");
                Console.WriteLine("                               partita simulata dal simulatore headless, registrata in replay");
                Console.WriteLine("  balance [--mode battle|campaign|both] [--games N] [--threads T] [--regiments N] [--save-dir D] [--csv F]");
                Console.WriteLine("                               campagna di partite IA contro IA: tassi di vittoria per civiltà e per classe");
                Console.WriteLine("  info <file.vxr>              riepilogo di un replay");
                Console.WriteLine("  map [id]                     stampa in ASCII il rilievo di una mappa (valle-del-falco, passo-del-corvo, altopiano, tre-strade, anello, rocce-sparse)");
                return 1;
            }
            switch (args[0])
            {
                case "test": return Tests.Run();
                case "sample": return SimCommands.Sample(args);
                case "balance": return SimCommands.Balance(args);
                case "levels": return SimCommands.Levels(args);
                case "perf": return SimCommands.Perf(args);
                case "costs": // costi e tempi per unità di ogni civiltà
                    foreach (var civ in Civilizations.All)
                    {
                        Console.WriteLine(civ.Id);
                        for (int c = 0; c < Vexillum.Core.UnitClasses.Count; c++)
                        {
                            var st = civ.Stats((Vexillum.Core.UnitClass)c);
                            GameRules.UnitCost(st, out float f, out float w, out float g);
                            Console.WriteLine($"  {civ.UnitName((Vexillum.Core.UnitClass)c),-28} size {st.RegimentSize,4} cibo {f,4} legno {w,4} oro {g,4} tempo {GameRules.UnitTrainTime(st):F1}s tier {st.Tier}");
                        }
                    }
                    return 0;
                case "info": return Info(args[1]);
                case "map": return PrintMap(args.Length > 1 ? args[1] : MapLibrary.ValleDelFalco);
                case "pathdebug":
                {
                    var pm = MapLibrary.Get(args[1]);
                    var nav = new Vexillum.Core.Sim.NavGrid(pm);
                    var to = new Vec2(float.Parse(args[2]), float.Parse(args[3]));
                    var reach = nav.Reachable(new Vec2(pm.StartX[0], pm.StartZ[0]));
                    Console.WriteLine($"raggiungibile (riempimento): {nav.ReachableAt(reach, to.X, to.Y)} bloccato {pm.IsBlockedAt(to.X, to.Y)}");
                    var cur = new Vec2(pm.StartX[0], pm.StartZ[0]);
                    foreach (var p in nav.FindPath(cur, to)) { Console.WriteLine($"  {p.X:F0},{p.Y:F0} libero {nav.LineClear(cur, p)}"); cur = p; }
                    return 0;
                }
                case "mapdump": return DumpMap(args[1], args.Length > 2 ? int.Parse(args[2]) : 1, args.Length > 3 ? args[3] : args[1] + ".bin");
                case "digest": return Digest(args[1]);
                case "docs": return DocCommands.Units(args);
                case "evolve": return EvolveCommands.Run(args);
                case "timeline": return EvolveCommands.Timeline(args);
                case "duel": return DuelCommand.Run(args);
                case "harass": return HarassCommand.Run(args);
                case "civs": foreach (var cv in Civilizations.All) { Console.WriteLine(cv.Name); foreach (var l in cv.Bonuses) Console.WriteLine("  · " + l); } return 0;
                case "fingerprint": return SimCommands.Fingerprint(args);
                case "teams": return SimCommands.Teams(args);
                case "battletrace": return DuelCommand.Trace(args);
                case "idlecheck": return DuelCommand.IdleCheck(args);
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
        // Tempo in millesimi troncati: con due decimali i casi a metà (4280,625) si arrotondavano diversamente in C# e in JavaScript
        static long Ms(double t) => (long)Math.Floor(t * 1000.0);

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
                    foreach (var g in f.Buildings) gs = (gs * 31 + g.Id + g.Team + g.Kind + g.X + g.Z + g.Hp + g.Flags) % 1000000007L;
                    Console.WriteLine(string.Format(ci, "F {0} {1} {2} {3} {4} {5} {6}", Ms(f.Time), f.Soldiers.Count, sum, f.Regiments.Count, rs, ts, gs));
                }
                foreach (var e in el)
                {
                    int ps = 0;
                    foreach (var b in e.Payload) ps = ps * 31 + b & 0xFFFFFF;
                    Console.WriteLine(string.Format(ci, "E {0} {1} {2}", Ms(e.Time), (int)e.Kind, ps));
                }
            }
            return 0;
        }

        /// <summary>
        /// Esporta una mappa in binario per le anteprime (tools/maps/render.py): grid (i32), size (f32), altezze (f32), bloccato (u8),
        /// numero di giacimenti (i32) con tipo (u8), x, z (f32), numero di basi (i32) con x, z (f32).
        /// </summary>
        static int DumpMap(string id, int per, string path)
        {
            var map = MapLibrary.Get(id, per);
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(map.Grid); w.Write(map.Size);
                foreach (var h in map.Height) w.Write(h);
                foreach (var b in map.Blocked) w.Write((byte)(b ? 1 : 0));
                w.Write(map.Deposits.Length);
                foreach (var d in map.Deposits) { w.Write((byte)d.Kind); w.Write(d.X); w.Write(d.Z); }
                w.Write(map.StartX.Length);
                for (int i = 0; i < map.StartX.Length; i++) { w.Write(map.StartX[i]); w.Write(map.StartZ[i]); }
            }
            Console.WriteLine($"{map.Name}: {map.Deposits.Length} giacimenti, {map.StartX.Length} basi -> {path}");
            return 0;
        }

        /// <summary>Rilievo in ASCII: '#' impraticabile, cifre 0-9 per l'altezza (0 = bassa), 'L' legno, 'O' oro, 'A' e 'B' basi.</summary>
        static int PrintMap(string id)
        {
            var map = MapLibrary.Get(id);
            Console.WriteLine($"{map.Name} ({map.Id}) {map.Size:F0} m, griglia {map.Grid}");
            Console.WriteLine(map.Description);
            int step = 2;
            float minH = float.MaxValue, maxH = float.MinValue;
            foreach (var h in map.Height) { minH = Math.Min(minH, h); maxH = Math.Max(maxH, h); }
            Console.WriteLine($"altezze da {minH:F1} a {maxH:F1} m");
            int blocked = 0;
            foreach (var b in map.Blocked) if (b) blocked++;
            Console.WriteLine($"impraticabile: {100.0 * blocked / map.Blocked.Length:F1}%");
            int under = 0, deep = 0;
            foreach (var h in map.Height) { if (h < -0.3f) under++; if (h < GameRules.DeepWater) deep++; }
            Console.WriteLine($"sott'acqua: {100.0 * under / map.Height.Length:F1}% · acqua profonda: {100.0 * deep / map.Height.Length:F1}%");
            var rows = new List<string>();
            for (int iz = map.Grid - step; iz >= 0; iz -= step)
            {
                var sb = new System.Text.StringBuilder();
                for (int ix = 0; ix < map.Grid; ix += step)
                {
                    float x = map.WorldX(ix), z = map.WorldZ(iz);
                    char c;
                    if (map.Height[iz * map.Grid + ix] < GameRules.DeepWater) c = '~';
                    else if (map.Blocked[iz * map.Grid + ix]) c = '#';
                    else if (map.Height[iz * map.Grid + ix] < -0.3f) c = ',';
                    else
                    {
                        int lvl = (int)Math.Max(0, Math.Min(9, (map.Height[iz * map.Grid + ix] - minH) / Math.Max(1f, maxH - minH) * 10f));
                        c = (char)('0' + lvl);
                    }
                    foreach (var d in map.Deposits)
                        if (Math.Abs(d.X - x) < map.Cell * step * 0.5f && Math.Abs(d.Z - z) < map.Cell * step * 0.5f) c = d.Kind == DepositKind.Legno ? 'L' : 'O';
                    for (int t = 0; t < 2; t++)
                        if (Math.Abs(map.StartX[t] - x) < map.Cell * step * 0.5f && Math.Abs(map.StartZ[t] - z) < map.Cell * step * 0.5f) c = t == 0 ? 'A' : 'B';
                    sb.Append(c);
                }
                rows.Add(sb.ToString());
            }
            foreach (var r in rows) Console.WriteLine(r);
            return 0;
        }
    }

    static class Tests
    {
        static int _failures;
        static int _checks;

        /// <summary>VEXILLUM_TEST_VERBOSE=1 stampa anche le verifiche superate (con i valori misurati nei messaggi).</summary>
        static readonly bool Verbose = Environment.GetEnvironmentVariable("VEXILLUM_TEST_VERBOSE") == "1";

        static void Check(bool cond, string what)
        {
            _checks++;
            if (cond && Verbose) Console.WriteLine("ok: " + what);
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
            Check(MapLibrary.All.Length >= 3, "almeno tre mappe");
            // Varianti a squadre: basi a coppie speculari, praticabili, distanti tra loro; ogni base ha legno e oro vicini
            foreach (var bm in MapLibrary.All)
                for (int per = 2; per <= 4; per++)
                {
                    var tm = MapLibrary.Get(bm.Id, per);
                    Check(tm.StartX.Length == per * 2, "basi " + per + "v" + per + " " + bm.Id);
                    bool ok = true, far = true, res = true;
                    for (int i = 0; i < tm.StartX.Length; i++)
                    {
                        if (i % 2 == 0 && (Math.Abs(tm.StartX[i] + tm.StartX[i + 1]) > 1e-3f || Math.Abs(tm.StartZ[i] - tm.StartZ[i + 1]) > 1e-3f)) ok = false;
                        if (tm.IsBlockedAt(tm.StartX[i], tm.StartZ[i])) ok = false;
                        for (int j = 0; j < i; j++)
                        {
                            float dx = tm.StartX[i] - tm.StartX[j], dz = tm.StartZ[i] - tm.StartZ[j];
                            if (dx * dx + dz * dz < 160f * 160f) far = false;
                        }
                        bool wood = false, gold = false;
                        foreach (var d in tm.Deposits)
                        {
                            float dx = d.X - tm.StartX[i], dz = d.Z - tm.StartZ[i];
                            if (dx * dx + dz * dz > 125f * 125f) continue;
                            if (d.Kind == DepositKind.Legno) wood = true; else gold = true;
                        }
                        if (!wood || !gold) res = false;
                    }
                    Check(ok, "basi speculari e praticabili " + per + "v" + per + " " + bm.Id);
                    Check(far, "basi distanti " + per + "v" + per + " " + bm.Id);
                    Check(res, "legno e oro vicino a ogni base " + per + "v" + per + " " + bm.Id);
                }
            foreach (var m in MapLibrary.All)
            {
                string id = m.Id;
                int g = m.Grid;
                Check(g % 2 == 0 && m.Height.Length == g * g && m.Blocked.Length == g * g, "dimensioni " + id);
                // Simmetria esatta a specchio sull'asse x = 0 (l'indice ix si specchia in g-1-ix)
                bool sym = true, blockSym = true;
                for (int iz = 0; iz < g; iz++)
                    for (int ix = 0; ix < g; ix++)
                    {
                        float a = m.Height[iz * g + ix], b = m.Height[iz * g + (g - 1 - ix)];
                        if (Math.Abs(a - b) > 1e-3f) sym = false;
                        if (m.Blocked[iz * g + ix] != m.Blocked[iz * g + (g - 1 - ix)]) blockSym = false;
                    }
                Check(sym, "altezze simmetriche " + id);
                Check(blockSym, "zone impraticabili simmetriche " + id);
                Check(Math.Abs(m.StartX[0] + m.StartX[1]) < 1e-3f && Math.Abs(m.StartZ[0] - m.StartZ[1]) < 1e-3f, "basi speculari " + id);
                Check(!m.IsBlockedAt(m.StartX[0], m.StartZ[0]) && !m.IsBlockedAt(m.StartX[1], m.StartZ[1]), "basi non su zone impraticabili " + id);
                // Giacimenti: coppie speculari, libere; quelli sull'asse sono unici
                int onAxis = 0;
                foreach (var d in m.Deposits)
                {
                    Check(!m.IsBlockedAt(d.X, d.Z), $"giacimento libero {id} ({d.X:F0},{d.Z:F0})");
                    if (Math.Abs(d.X) < 1e-3f) { onAxis++; continue; }
                    bool found = false;
                    foreach (var e in m.Deposits)
                        if (e.Kind == d.Kind && Math.Abs(e.X + d.X) < 1e-3f && Math.Abs(e.Z - d.Z) < 1e-3f) found = true;
                    Check(found, $"giacimento speculare {id} ({d.X:F0},{d.Z:F0})");
                }
                int woods = 0, golds = 0;
                foreach (var d in m.Deposits) if (d.Kind == DepositKind.Legno) woods++; else golds++;
                Check(woods >= 4 && golds >= 3, "giacimenti sufficienti " + id);
                // Raggiungibilità: la base A raggiunge la base B e ogni giacimento senza attraversare zone impraticabili
                var nav = new Vexillum.Core.Sim.NavGrid(m);
                var pa = new Vec2(m.StartX[0], m.StartZ[0]);
                Check(PathReaches(nav, m, pa, new Vec2(m.StartX[1], m.StartZ[1])), "base B raggiungibile " + id);
                foreach (var d in m.Deposits)
                    Check(PathReaches(nav, m, pa, new Vec2(d.X, d.Z)), $"giacimento raggiungibile {id} ({d.X:F0},{d.Z:F0})");
                int blocked = 0;
                foreach (var b in m.Blocked) if (b) blocked++;
                double frac = (double)blocked / m.Blocked.Length;
                Check(frac > 0.05 && frac < 0.45, $"frazione impraticabile ragionevole {id} ({frac:P0})");
            }
        }

        /// <summary>true se ogni punto del percorso trovato sta su terreno praticabile e il tracciato arriva a meno di 25 m dalla meta.</summary>
        static bool PathReaches(Vexillum.Core.Sim.NavGrid nav, TerrainMap m, Vec2 from, Vec2 to)
        {
            var path = nav.FindPath(from, to);
            if (path.Count == 0) return false;
            var cur = from;
            foreach (var p in path)
            {
                if (!nav.LineClear(cur, p)) return false;
                cur = p;
            }
            return Vec2.Distance(cur, to) < 25f;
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
                for (int i = 0; i < UnitClasses.Count; i++)
                {
                    var s = civ.Units[i];
                    bool nonCombat = GameRules.IsNonCombat((UnitClass)i);
                    Check(s.RegimentSize > 0 && s.Health > 0 && s.Speed > 0 && (s.MeleeDamage > 0) != nonCombat && s.RecruitTime > 0, $"statistiche positive {civ.Id}/{i}");
                    bool earlyCav = civ.Id == Civilizations.Grifone && (UnitClass)i == UnitClass.CavalleriaLeggera; // eccezione voluta: cavalleggeri del Grifone al tier 1
                    Check(s.Tier == (earlyCav ? 1 : GameRules.TierOf((UnitClass)i)), $"tier coerente {civ.Id}/{i}");
                    Check((int)s.Archetype < UnitClasses.BaseCount, $"archetipo base {civ.Id}/{i}");
                    if (i < UnitClasses.BaseCount) Check(s.Archetype == (UnitClass)i, $"archetipo = classe {civ.Id}/{i}");
                }
                var sp = civ.Stats(UnitClass.Speciale);
                Check(Math.Abs(sp.CostFood + sp.CostWood + sp.CostGold - 420f) < 0.01f, "unità speciale: costo totale 420 " + civ.Id);
                Check(sp.Tier == 4, "unità speciale al tier 4 " + civ.Id);
            }
            Check(Civilizations.Get(Civilizations.Comuni).Stats(UnitClass.FanteriaPesante).RegimentSize == (int)Math.Round(240f / GameRules.SoldierScale, MidpointRounding.AwayFromZero), "Comuni: fanteria +20% soldati (240 uomini di progetto contro 200)");
            Check(Math.Abs(Civilizations.Get(Civilizations.Selvascura).Stats(UnitClass.Arcieri).RangedRange - 112.5f) < 0.01f, "Selvascura: gittata +25%");
            Check(Math.Abs(Civilizations.Get(Civilizations.Grifone).Stats(UnitClass.CavalleriaPesante).ChargeBonus - 1.25f) < 0.001f, "Grifone: carica +25%");
            { var afp = Civilizations.Get(Civilizations.Aldria).Stats(UnitClass.FanteriaPesante); Check(Math.Abs(afp.Health * afp.RegimentSize * GameRules.PointScale - 100f * 200f) < 1f, "Aldria: nessun modificatore di classe (vita totale del reggimento 200 × 100, in punti per uomo)"); }
            Check(Civilizations.Get(Civilizations.Grifone).Stats(UnitClass.Speciale).IsCavalry, "Grifone: speciale = cavalleria");
            Check(Civilizations.Get(Civilizations.Selvascura).Stats(UnitClass.Speciale).IsRanged, "Selvascura: speciale = tiratori");
            Check(Math.Abs(Civilizations.Get(Civilizations.Comuni).Stats(UnitClass.Speciale).RecruitTime - 38.8f) < 0.01f, "Comuni: reclutamento -3% anche sulla speciale");

            // Tier: sblocchi e costi di evoluzione crescenti, uguali per tutti
            Check(GameRules.TierOf(UnitClass.FanteriaLeggera) == 1 && GameRules.TierOf(UnitClass.Arcieri) == 1, "tier 1: fanteria leggera e arcieri");
            Check(GameRules.TierOf(UnitClass.FanteriaPesante) == 2 && GameRules.TierOf(UnitClass.Balestrieri) == 2 && GameRules.TierOf(UnitClass.CavalleriaLeggera) == 2, "tier 2: fanteria pesante, balestrieri, cavalleria leggera");
            Check(GameRules.TierOf(UnitClass.ArcieriACavallo) == 3, "tier 3: arcieri a cavallo");
            Check(GameRules.TierOf(UnitClass.Picchieri) == 2 && GameRules.TierOf(UnitClass.CavalleriaPesante) == 3 && GameRules.TierOf(UnitClass.Speciale) == 4, "tier 2/3/4");
            Check(!GameRules.TierUpgrade(1, out _, out _, out _, out _) && !GameRules.TierUpgrade(5, out _, out _, out _, out _), "nessuna evoluzione fuori da 2–4");
            float prev = 0f;
            for (int t = 2; t <= GameRules.MaxTier; t++)
            {
                Check(GameRules.TierUpgrade(t, out float uf, out float uw, out float ui, out float us), "evoluzione al tier " + t);
                float total = uf + uw + ui;
                Check(total > prev && us > 0f, "costo crescente al tier " + t);
                prev = total;
            }
            Check(new BuildingSample { Flags = 1 }.UnderConstruction && !new BuildingSample { Flags = 0 }.UnderConstruction, "flag edificio: in costruzione");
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
                for (int r = 0; r < 12; r++) fr.Buildings.Add(new BuildingSample { Id = (ushort)(r + 1), Team = (byte)(r % 2), Kind = (byte)(r % 4), X = (short)(r * 90 - 500), Z = (short)(f * 3), Hp = (byte)(255 - f % 200), Flags = (byte)(f % 9 == 0 ? 1 : 0) });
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
                if (f == 10) events.Add(ReplayEvent.BuildingDestroyed(fr.Time, 7, 1, 2, 0));
                if (f == 20) events.Add(ReplayEvent.Message(fr.Time, "Città conquistata: «Valbruna»"));
                if (f == 30) events.Add(ReplayEvent.TierReached(fr.Time, 0, 2));
            }
            events.Add(ReplayEvent.MatchEnded(count * 0.5f, 1));
            return frames;
        }

        static byte[] WriteReplay(List<ReplayFrame> frames, List<ReplayEvent> events, bool finish)
        {
            var map = MapLibrary.Get(MapLibrary.PassoDelCorvo);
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
                Check(root.GetProperty("map").GetProperty("deposits").GetArrayLength() == MapLibrary.Get(MapLibrary.PassoDelCorvo).Deposits.Length, "header: giacimenti");
                Check(Convert.FromBase64String(root.GetProperty("map").GetProperty("heights").GetString()).Length == MapLibrary.Get(MapLibrary.PassoDelCorvo).Grid * MapLibrary.Get(MapLibrary.PassoDelCorvo).Grid * 2, "header: altezze");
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
                bool ok = a.Time == b.Time && a.Buildings.Count == b.Buildings.Count && a.Regiments.Count == b.Regiments.Count && sorted.Count == b.Soldiers.Count;
                for (int k = 0; ok && k < a.Buildings.Count; k++) ok = a.Buildings[k].Equals(b.Buildings[k]);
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
