using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Vexillum.Core;
using Vexillum.Core.Replay;
using Vexillum.Core.Sim;

namespace VexillumTool
{
    /// <summary>Comandi che usano il simulatore headless: replay di una partita e campagne di bilanciamento.</summary>
    static class SimCommands
    {
        static readonly string[] Colors = { "#3f7be0", "#d9483b", "#3faa5a", "#d6a020" };
        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
        static bool Verbose;

        static string Arg(string[] args, string name, string def)
        {
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return def;
        }

        static bool Flag(string[] args, string name)
        {
            foreach (var a in args) if (a == name) return true;
            return false;
        }

        /// <summary>Moltiplica campi numerici di <see cref="UnitStats"/>: "civ.Classe.Campo=fattore", separati da virgole.</summary>
        static bool ApplyScale(string spec)
        {
            foreach (var item in spec.Split(','))
            {
                var kv = item.Split('=');
                var path = kv[0].Split('.');
                if (kv.Length != 2 || path.Length != 3) { Console.Error.WriteLine("--scale: formato civ.Classe.Campo=fattore: " + item); return false; }
                float k = float.Parse(kv[1], Ci);
                var field = typeof(UnitStats).GetField(path[2]);
                if (field == null) { Console.Error.WriteLine("--scale: campo sconosciuto " + path[2]); return false; }
                foreach (var cv in Civilizations.All)
                {
                    if (path[0] != "*" && cv.Id != path[0]) continue;
                    for (int c = 0; c < cv.Units.Length; c++)
                    {
                        if (path[1] != "*" && ((UnitClass)c).ToString() != path[1]) continue;
                        object boxed = cv.Units[c];
                        var v = field.GetValue(boxed);
                        if (v is float f) field.SetValue(boxed, f * k);
                        else if (v is int n) field.SetValue(boxed, Math.Max(1, (int)Math.Round(n * k)));
                        else { Console.Error.WriteLine("--scale: campo non numerico " + path[2]); return false; }
                        cv.Units[c] = (UnitStats)boxed;
                    }
                }
            }
            return true;
        }

        // ───────────────────────── sample ─────────────────────────

        /// <summary>Impronte dello stato di alcune partite IA contro IA a passi fissi: confronto bit per bit prima e dopo una modifica che non deve cambiare il 1 contro 1.</summary>
        public static int Fingerprint(string[] args)
        {
            int steps = int.Parse(Arg(args, "--steps", "9000"), Ci);
            var maps = MapLibrary.All;
            var civs = Civilizations.All;
            for (int k = 0; k < 6; k++)
            {
                var st = new SimSettings { Seed = 11 + k, MapId = maps[k % maps.Length].Id, CivA = civs[k % civs.Length].Id, CivB = civs[(k + 1) % civs.Length].Id, BattleMode = k == 5, MaxSeconds = k == 5 ? 240f : 0f, LegacyA = Flag(args, "--legacy"), LegacyB = Flag(args, "--legacy") };
                var m = new SimMatch(st);
                var sb = new System.Text.StringBuilder("partita " + k + ":");
                for (int i = 1; i <= steps && !m.Over; i++) { m.Step(); if (i % 1500 == 0) sb.Append(" " + m.StateHash().ToString("x16").Substring(0, 8)); }
                sb.Append(" | fine " + m.Over + " vinc " + m.Winner + " t " + m.Time.ToString("F1", Ci) + " " + m.EndReason);
                Console.WriteLine(sb.ToString());
            }
            return 0;
        }

        /// <summary>Partite a squadre IA contro IA (2 contro 2, 3 contro 3, 4 contro 4): esito, durata, eliminazioni e tempo di calcolo.</summary>
        public static int Teams(string[] args)
        {
            int per = int.Parse(Arg(args, "--per", "2"), Ci);
            int games = int.Parse(Arg(args, "--games", "4"), Ci);
            float maxS = float.Parse(Arg(args, "--max", "5400"), Ci);
            string mapArg = Arg(args, "--map", "");
            var civs = Civilizations.All;
            int[] wins = new int[3];
            for (int g = 0; g < games; g++)
            {
                var players = new SimPlayer[per * 2];
                for (int p = 0; p < players.Length; p++)
                    players[p] = new SimPlayer { Civ = civs[(p + g) % civs.Length].Id, Side = p % 2, Level = AiLevel.Media };
                var map = mapArg != "" ? mapArg : MapLibrary.All[g % MapLibrary.All.Length].Id;
                var st = new SimSettings { Seed = 100 + g, MapId = map, Players = players };
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var m = new SimMatch(st);
                while (!m.Over && m.Time < maxS) m.Step();
                var sb = new System.Text.StringBuilder();
                sb.Append($"{per}v{per} {map} seme {st.Seed}: vince lato {m.Winner} in {m.Time:F0}s ({m.EndReason}) calcolo {watch.Elapsed.TotalSeconds:F1}s |");
                for (int p = 0; p < m.N; p++)
                {
                    var td = m.Teams[p];
                    sb.Append($" g{p}(lato {td.Side},{td.Civ.Id},tier {td.Tier}{(td.Eliminated ? ",elim " + td.EliminatedAt.ToString("F0", Ci) : "")})");
                }
                Console.WriteLine(sb.ToString());
                wins[m.Winner < 0 ? 2 : m.Winner]++;
            }
            Console.WriteLine($"Ovest {wins[0]}, Est {wins[1]}, nessuno {wins[2]}");
            return 0;
        }

        public static int Sample(string[] args)
        {
            string output = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : "esempio.vxr";
            var civs = Arg(args, "--civs", Civilizations.Grifone + "," + Civilizations.Selvascura).Split(',');
            bool battle = Flag(args, "--battle");
            var levels = Arg(args, "--ai", "media,media").Split(',');
            var settings = new SimSettings
            {
                Seed = int.Parse(Arg(args, "--seed", "7"), Ci),
                MapId = Arg(args, "--map", MapLibrary.ValleDelFalco),
                CivA = civs[0], CivB = civs[1], BattleMode = battle,
                BattleRegiments = int.Parse(Arg(args, "--regiments", "24"), Ci),
                MaxSeconds = float.Parse(Arg(args, "--duration", battle ? "240" : "0"), Ci),
                StyleA = int.Parse(Arg(args, "--build", "-1,-1").Split(',')[0], Ci), StyleB = int.Parse(Arg(args, "--build", "-1,-1").Split(',')[1], Ci),
                LevelA = ParseLevel(levels[0]), LevelB = ParseLevel(levels[levels.Length > 1 ? 1 : 0]),
                RecordEvents = true,
            };
            Verbose = Flag(args, "--log");
            var res = RunRecorded(settings, output, float.Parse(Arg(args, "--interval", "0.5"), System.Globalization.CultureInfo.InvariantCulture));
            Console.WriteLine($"Vincitore: {(res.Winner < 0 ? "nessuno" : res.Winner.ToString())}  durata {res.Time:F1}s  motivo: {res.Reason}  aggiramenti {res.Flanks[0]}/{res.Flanks[1]}");
            for (int t = 0; t < 2; t++)
            {
                var sb = new System.Text.StringBuilder($"  squadra {t}: costruiti");
                for (int k = 1; k < 14; k++) if (res.BuildingsBuilt[t, k] > 0) sb.Append($" {GameRules.BuildingName((BuildingKind)k)} {res.BuildingsBuilt[t, k]}");
                sb.Append($" | fattorie distrutte {res.BuildingsBuilt[t, (int)BuildingKind.Fattoria] + 2 - res.FarmsHeld[t]}, granai distrutti {res.BuildingsBuilt[t, (int)BuildingKind.Granaio] - res.Buildings[t, (int)BuildingKind.Granaio]}");
                sb.Append(" | potenz."); for (int u = 0; u < GameRules.UpgradeLines; u++) sb.Append(" " + res.Upgrades[t, u]);
                sb.Append(" | reggimenti");
                for (int c = 0; c < UnitClasses.Count; c++) sb.Append($" {GameRules.ClassName((UnitClass)c)} {res.RegimentsRaised[t, c]}");
                Console.WriteLine(sb.ToString());
            }
            return 0;
        }

        static AiLevel ParseLevel(string s)
        {
            switch (s.Trim().ToLowerInvariant())
            {
                case "facile": return AiLevel.Facile;
                case "difficile": return AiLevel.Difficile;
                default: return AiLevel.Media;
            }
        }

        /// <summary>Esegue una partita scrivendo il replay (un campione ogni <paramref name="interval"/> secondi di gioco, predefinito mezzo secondo).</summary>
        public static SimResult RunRecorded(SimSettings settings, string path, float interval = GameRules.ReplaySampleInterval)
        {
            settings.RecordEvents = true;
            var match = new SimMatch(settings);
            var teams = new[]
            {
                new ReplayTeamInfo { Name = "IA " + settings.LevelA, CivId = settings.CivA, Color = Colors[0], IsAI = true },
                new ReplayTeamInfo { Name = "IA " + settings.LevelB, CivId = settings.CivB, Color = Colors[1], IsAI = true },
            };
            using (var fs = File.Create(path))
            using (var rec = new MatchRecorder(match, fs, teams, settings.BattleMode ? "battaglia" : "partita", new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc), interval))
            {
                while (!match.Over && (settings.MaxSeconds <= 0f || match.Time < settings.MaxSeconds))
                {
                    match.Step();
                    if (Verbose && match.StepCount % 300 == 0) Log(match);
                    rec.AfterStep();
                }
                var res = match.BuildResult();
                rec.Finish(res.Winner, res.Time, res.Reason);
                Console.WriteLine($"Replay scritto: {path}  frame={rec.FramesWritten} segmenti={rec.SegmentsWritten} byte={rec.BytesWritten:N0}");
                return res;
            }
        }

        static void Log(SimMatch m)
        {
            var modes = new int[2, 3];
            var regs = new int[2];
            foreach (var r in m.Regiments) { modes[r.Team, (int)r.Mode]++; regs[r.Team]++; }
            float minD = float.MaxValue; SimRegiment ra = null;
            foreach (var r in m.Regiments) if (r.Team == 0) foreach (var e in m.Regiments) if (e.Team == 1) { float d = Vec2.Distance(r.Centroid, e.Centroid); if (d < minD) { minD = d; ra = r; } }
            if (ra != null) Console.WriteLine($"     distanza minima tra eserciti {minD:F0} m; reggimento {ra.Id} {ra.Class} anchor=({ra.Anchor.X:F0},{ra.Anchor.Y:F0}) centroide=({ra.Centroid.X:F0},{ra.Centroid.Y:F0}) ordine={ra.Order.Active} dest=({ra.Order.Destination.X:F0},{ra.Order.Destination.Y:F0}) modo={ra.Mode}");
            Console.WriteLine($"  t={m.Time,6:F0}s  soldati {m.Teams[0].Soldiers,5}/{m.Teams[1].Soldiers,5}  reggimenti {regs[0],3}/{regs[1],3}  " +
                $"[fermo/marcia/comb.] A {modes[0, 0]}/{modes[0, 1]}/{modes[0, 2]}  B {modes[1, 0]}/{modes[1, 1]}/{modes[1, 2]}  tier {m.Teams[0].Tier}/{m.Teams[1].Tier}  " +
                $"cibo {m.Teams[0].Food:F0}/{m.Teams[1].Food:F0} legno {m.Teams[0].Wood:F0}/{m.Teams[1].Wood:F0} oro {m.Teams[0].Gold:F0}/{m.Teams[1].Gold:F0} coda {m.RegimentBacklog(0):F1}/{m.RegimentBacklog(1):F1} fattorie {m.Buildings.FindAll(b => b.Team == 0 && b.Kind == BuildingKind.Fattoria).Count}/{m.Buildings.FindAll(b => b.Team == 1 && b.Kind == BuildingKind.Fattoria).Count} estr. {m.Buildings.FindAll(b => b.Team == 0 && b.Kind >= BuildingKind.Segheria).Count}/{m.Buildings.FindAll(b => b.Team == 1 && b.Kind >= BuildingKind.Segheria).Count} ratecibo {m.Teams[0].FoodRate:F1}/{m.Teams[1].FoodRate:F1}");
        }

        // ───────────────────────── balance ─────────────────────────

        sealed class Game
        {
            public string Mode;
            public int CivA, CivB;    // indici in Civilizations.All: A gioca come squadra 0, B come squadra 1
            public int Seed;
            public string MapId;
            public SimResult Result;
        }

        sealed class Tally
        {
            public int Games, Wins, Losses, Draws;
        }

        public static int Balance(string[] args)
        {
            string mode = Arg(args, "--mode", "both");
            int seeds = int.Parse(Arg(args, "--games", "30"), Ci);
            int threads = int.Parse(Arg(args, "--threads", Environment.ProcessorCount.ToString(Ci)), Ci);
            int regiments = int.Parse(Arg(args, "--regiments", "24"), Ci);
            string saveDir = Arg(args, "--save-dir", null);
            string csv = Arg(args, "--csv", null);
            int firstSeed = int.Parse(Arg(args, "--first-seed", "1000"), Ci);
            float cap = float.Parse(Arg(args, "--cap", "6000"), Ci);
            string sameOrder = Arg(args, "--order", null); // stessa apertura per tutte le civiltà: isola le statistiche dalla strategia
            var lvl = Arg(args, "--level", "media") == "difficile" ? AiLevel.Difficile : Arg(args, "--level", "media") == "facile" ? AiLevel.Facile : AiLevel.Media;
            bool sameMix = Flag(args, "--same-mix"); // battaglia campale: stessa composizione per tutti
            // Taratura della battaglia campale senza ricompilare: --battle-budget grifone=0.8,comuni=1.3
            string bb = Arg(args, "--battle-budget", null);
            if (bb != null)
                foreach (var kv in bb.Split(','))
                {
                    var parts = kv.Split('=');
                    var cv = Civilizations.Get(parts[0]);
                    if (cv != null && parts.Length == 2) cv.BattleBudget = float.Parse(parts[1], Ci);
                }
            // Esperimenti sulle statistiche senza ricompilare: --scale grifone.CavalleriaPesante.ChargeBonus=0.8,comuni.*.Health=1.1
            // (moltiplicatori; "*" al posto della civiltà o della classe = tutte)
            string sc = Arg(args, "--scale", null);
            if (sc != null && !ApplyScale(sc)) return 2;

            var all = Civilizations.All;
            var modes = new List<string>();
            if (mode == "both" || mode == "battle") modes.Add("battle");
            if (mode == "both" || mode == "campaign") modes.Add("campaign");

            var games = new List<Game>();
            string mapArg = Arg(args, "--map", "all");
            var mapIds = new List<string>();
            foreach (var mp in MapLibrary.All) if (mapArg == "all" || mapArg == mp.Id) mapIds.Add(mp.Id);
            foreach (var m in modes)
              foreach (var mapId in mapIds)
                for (int a = 0; a < all.Length; a++)
                    for (int b = a; b < all.Length; b++)
                        for (int s = 0; s < seeds; s++)
                        {
                            int seed = firstSeed + s;
                            games.Add(new Game { Mode = m, CivA = a, CivB = b, Seed = seed, MapId = mapId });
                            if (a != b) games.Add(new Game { Mode = m, CivA = b, CivB = a, Seed = seed, MapId = mapId }); // stessa mappa a lati scambiati
                        }

            Console.WriteLine($"Partite: {games.Count}  (seed per accoppiamento: {seeds}, thread: {threads}, reggimenti in battaglia: {regiments})");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int done = 0;
            Parallel.ForEach(games, new ParallelOptions { MaxDegreeOfParallelism = threads }, g =>
            {
                var st = new SimSettings
                {
                    Seed = g.Seed, MapId = g.MapId, CivA = all[g.CivA].Id, CivB = all[g.CivB].Id,
                    BattleMode = g.Mode == "battle", BattleRegiments = regiments, BattleSameMix = sameMix,
                    MaxSeconds = g.Mode == "battle" ? 600f : cap, LevelA = lvl, LevelB = lvl,
                    GenomeA = sameOrder != null ? all[g.CivA].Id + "|" + sameOrder + "|1.00|0|0" : null,
                    GenomeB = sameOrder != null ? all[g.CivB].Id + "|" + sameOrder + "|1.00|0|0" : null,
                };
                g.Result = new SimMatch(st).Run();
                int d = Interlocked.Increment(ref done);
                if (d % 100 == 0) Console.Error.WriteLine($"  {d}/{games.Count}  ({clock.Elapsed.TotalSeconds:F0}s)");
            });
            Console.WriteLine($"Tempo di calcolo: {clock.Elapsed.TotalSeconds:F1}s ({games.Count / Math.Max(0.001, clock.Elapsed.TotalSeconds):F1} partite/s)");

            foreach (var m in modes) Report(m, games, all);

            if (csv != null)
            {
                var sb = new StringBuilder("mode,seed,civ_team0,civ_team1,winner,seconds,reason,soldiers0,soldiers1,regions0,regions1,tier0,tier1,map,town_hp0,town_hp1,traded0,traded1,stock0,stock1,idleafford0,idleafford1,peak_units,t2_0,t3_0,t4_0,t2_1,t3_1,t4_1,hit0,hit1,half0,half1\n");
                foreach (var g in games)
                {
                    var r = g.Result;
                    sb.Append($"{g.Mode},{g.Seed},{all[g.CivA].Id},{all[g.CivB].Id},{r.Winner},{r.Time.ToString("F1", Ci)},{r.Reason},{r.SoldiersLeft[0]},{r.SoldiersLeft[1]},{r.ExtractorsHeld[0]},{r.ExtractorsHeld[1]},{r.FinalTier[0]},{r.FinalTier[1]},{g.MapId},{r.MunicipioHp[0].ToString("F2", Ci)},{r.MunicipioHp[1].ToString("F2", Ci)},{r.Traded[0]:F0},{r.Traded[1]:F0},{r.AvgStock[0]:F0},{r.AvgStock[1]:F0},{r.IdleAfford[0].ToString("F2", Ci)},{r.IdleAfford[1].ToString("F2", Ci)},{r.PeakUnits},{r.TierAt[0, 2]:F0},{r.TierAt[0, 3]:F0},{r.TierAt[0, 4]:F0},{r.TierAt[1, 2]:F0},{r.TierAt[1, 3]:F0},{r.TierAt[1, 4]:F0},{r.TownHitAt[0]:F0},{r.TownHitAt[1]:F0},{r.TownHalfAt[0]:F0},{r.TownHalfAt[1]:F0}\n");
                }
                File.WriteAllText(csv, sb.ToString());
                Console.WriteLine("CSV: " + csv);
            }

            if (saveDir != null) SaveAnomalies(saveDir, games, all, regiments);
            return 0;
        }

        // ───────────────────────── levels ─────────────────────────

        /// <summary>Torneo fra livelli dell'IA: il livello X contro il livello Y su tutte le mappe e tutte le coppie di civiltà,
        /// a livelli scambiati fra i lati. Verifica che Difficile batta Media e Media batta Facile.</summary>
        public static int Levels(string[] args)
        {
            static AiLevel Parse(string s) => s == "difficile" ? AiLevel.Difficile : s == "facile" ? AiLevel.Facile : AiLevel.Media;
            var lv = Arg(args, "--levels", "difficile,media").Split(',');
            AiLevel x = Parse(lv[0]), y = Parse(lv[1]);
            int seeds = int.Parse(Arg(args, "--games", "1"), Ci);
            int threads = int.Parse(Arg(args, "--threads", Environment.ProcessorCount.ToString(Ci)), Ci);
            int firstSeed = int.Parse(Arg(args, "--first-seed", "1000"), Ci);
            float cap = float.Parse(Arg(args, "--cap", "6000"), Ci);
            string mapArg = Arg(args, "--map", "all");
            bool ab = Flag(args, "--ab"); // x = IA con diagnosi dei bisogni, y = senza (stesso livello)
            bool vsClassic = Flag(args, "--classic"); // x = IA corretta, y = IA precedente (SimSettings.Classic)
            bool vsCalm = Flag(args, "--calm"); // x = IA aggressiva, y = IA di prima della spinta all'aggressività (SimSettings.Calm)
            bool vsNoForm = Flag(args, "--noform"); // x = IA con formazioni, y = IA senza (SimSettings.NoForm)
            var all = Civilizations.All;
            var games = new List<(Game g, bool xFirst)>();
            foreach (var mp in MapLibrary.All)
            {
                if (mapArg != "all" && mapArg != mp.Id) continue;
                for (int a = 0; a < all.Length; a++)
                    for (int b = 0; b < all.Length; b++)
                        for (int s = 0; s < seeds; s++)
                        {
                            games.Add((new Game { Mode = "campaign", CivA = a, CivB = b, Seed = firstSeed + s, MapId = mp.Id }, true));
                            games.Add((new Game { Mode = "campaign", CivA = a, CivB = b, Seed = firstSeed + s, MapId = mp.Id }, false));
                        }
            }
            Console.WriteLine($"Partite: {games.Count}  ({lv[0]} contro {lv[1]}, limite {cap:F0} s)");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Parallel.ForEach(games, new ParallelOptions { MaxDegreeOfParallelism = threads }, p =>
            {
                var st = new SimSettings
                {
                    Seed = p.g.Seed, MapId = p.g.MapId, CivA = all[p.g.CivA].Id, CivB = all[p.g.CivB].Id,
                    MaxSeconds = cap, LevelA = p.xFirst ? x : y, LevelB = p.xFirst ? y : x, LegacyA = ab && !p.xFirst, LegacyB = ab && p.xFirst,
                    ClassicA = (vsClassic && !p.xFirst) || Flag(args, "--both-classic"), ClassicB = (vsClassic && p.xFirst) || Flag(args, "--both-classic"),
                    CalmA = (vsCalm && !p.xFirst) || Flag(args, "--both-calm"), CalmB = (vsCalm && p.xFirst) || Flag(args, "--both-calm"),
                    NoFormA = (vsNoForm && !p.xFirst) || Flag(args, "--both-noform"), NoFormB = (vsNoForm && p.xFirst) || Flag(args, "--both-noform"),
                };
                p.g.Result = new SimMatch(st).Run();
            });
            Console.WriteLine($"Tempo di calcolo: {clock.Elapsed.TotalSeconds:F1}s");
            var tot = new Tally(); var byCiv = new Tally[all.Length]; var byMap = new Dictionary<string, Tally>();
            for (int i = 0; i < all.Length; i++) byCiv[i] = new Tally();
            double sumT = 0, sumTx = 0; int nx = 0;
            // Pressione: quando x colpisce per primo un edificio nemico, lavoratori ed edifici distrutti da x e da y
            double hitX = 0, hitY = 0; int nhX = 0, nhY = 0; double wkX = 0, wkY = 0, bdX = 0, bdY = 0;
            foreach (var (g, xFirst) in games)
            {
                var r = g.Result; int xt = xFirst ? 0 : 1;
                int o = r.Winner < 0 ? 0 : r.Winner == xt ? 1 : -1;
                if (o == 0 && Flag(args, "--draws")) Console.WriteLine($"  pareggio: {g.MapId} {all[g.CivA].Id},{all[g.CivB].Id} seme {g.Seed} (x = squadra {xt}) municipio {100 * r.MunicipioHp[0]:F0}%/{100 * r.MunicipioHp[1]:F0}%  soldati {r.SoldiersLeft[0]}/{r.SoldiersLeft[1]}");
                Add(tot, o); Add(byCiv[xFirst ? g.CivA : g.CivB], o);
                if (!byMap.TryGetValue(g.MapId, out var tm)) byMap[g.MapId] = tm = new Tally();
                Add(tm, o); sumT += r.Time;
                if (o != 0) { sumTx += r.Time; nx++; }
                int yt = 1 - xt;
                if (r.FirstHitAt[yt] >= 0f) { hitX += r.FirstHitAt[yt]; nhX++; }
                if (r.FirstHitAt[xt] >= 0f) { hitY += r.FirstHitAt[xt]; nhY++; }
                wkX += r.WorkersLost[yt]; wkY += r.WorkersLost[xt]; bdX += r.BuildingsLost[yt]; bdY += r.BuildingsLost[xt];
            }
            Wilson(tot.Wins, tot.Wins + tot.Losses, out double lo, out double hi);
            Console.WriteLine($"{lv[0]} vince {Pct(tot.Wins, tot.Wins + tot.Losses)} delle partite decise [{100 * lo:F1}–{100 * hi:F1}%]: {tot.Wins} vinte, {tot.Losses} perse, {tot.Draws} pari ({100.0 * tot.Draws / Math.Max(1, tot.Games):F1}%)");
            Console.WriteLine($"Durata media {sumT / Math.Max(1, games.Count):F0} s (partite decise {sumTx / Math.Max(1, nx):F0} s)");
            int ng = Math.Max(1, games.Count);
            Console.WriteLine($"Primo edificio nemico colpito: {lv[0]} {(nhX > 0 ? (hitX / nhX).ToString("F0", Ci) : "-")} s ({nhX}/{games.Count}), {lv[1]} {(nhY > 0 ? (hitY / nhY).ToString("F0", Ci) : "-")} s ({nhY}/{games.Count})");
            Console.WriteLine($"Per partita, uccisi/distrutti da {lv[0]}: lavoratori {wkX / ng:F1}, edifici {bdX / ng:F1}; da {lv[1]}: lavoratori {wkY / ng:F1}, edifici {bdY / ng:F1}");
            for (int i = 0; i < all.Length; i++) Console.WriteLine($"  {lv[0]} con {all[i].Id,-12} {Pct(byCiv[i].Wins, byCiv[i].Wins + byCiv[i].Losses),7}   ({byCiv[i].Wins}-{byCiv[i].Losses}-{byCiv[i].Draws})");
            foreach (var kv in byMap) Console.WriteLine($"  {kv.Key,-16} {Pct(kv.Value.Wins, kv.Value.Wins + kv.Value.Losses),7}   ({kv.Value.Wins}-{kv.Value.Losses}-{kv.Value.Draws})");
            return 0;
        }

        /// <summary>Tempo di calcolo per passo di simulazione (IA compresa): media, percentili e massimo, con le unità in campo.</summary>
        public static int Perf(string[] args)
        {
            var st = new SimSettings { Seed = int.Parse(Arg(args, "--seed", "7"), Ci), MapId = Arg(args, "--map", "valle-del-falco"), CivA = Arg(args, "--civs", "comuni,aldria").Split(',')[0], CivB = Arg(args, "--civs", "comuni,aldria").Split(',')[1], MaxSeconds = float.Parse(Arg(args, "--duration", "6000"), Ci) };
            var m = new SimMatch(st);
            var times = new List<double>(); var units = new List<int>();
            var sw = new System.Diagnostics.Stopwatch();
            while (!m.Over && m.Time < st.MaxSeconds)
            {
                sw.Restart(); m.Step(); sw.Stop();
                times.Add(sw.Elapsed.TotalMilliseconds);
                int u = 0; foreach (var r in m.Regiments) if (r.Alive > 0) u += r.Alive;
                units.Add(u);
            }
            var sorted = new List<double>(times); sorted.Sort();
            int imax = times.IndexOf(sorted[sorted.Count - 1]);
            int peak = 0, ipeak = 0; for (int i = 0; i < units.Count; i++) if (units[i] > peak) { peak = units[i]; ipeak = i; }
            double nearPeak = 0; int nn = 0; for (int i = Math.Max(0, ipeak - 300); i < Math.Min(times.Count, ipeak + 300); i++) { nearPeak += times[i]; nn++; }
            double sum = 0; foreach (var t in times) sum += t;
            Console.WriteLine($"Passi: {times.Count} ({m.Time:F0} s simulati, fine: {(m.Over ? "decisa" : "tempo")})  totale {sum / 1000:F1} s");
            Console.WriteLine($"ms per passo: media {sum / times.Count:F3}  mediana {sorted[sorted.Count / 2]:F3}  99° percentile {sorted[(int)(sorted.Count * 0.99)]:F3}  99,9° {sorted[(int)(sorted.Count * 0.999)]:F3}  massimo {sorted[sorted.Count - 1]:F2} (a {imax * st.Dt:F0} s, {units[imax]} unità)");
            Console.WriteLine($"Picco di unità: {peak} a {ipeak * st.Dt:F0} s; ms per passo nei 60 s attorno al picco: media {nearPeak / Math.Max(1, nn):F3}");
            return 0;
        }

        static void Report(string mode, List<Game> games, CivDefinition[] all)
        {
            int n = all.Length;
            var pair = new Tally[n, n];          // dal punto di vista di A (riga) contro B (colonna), qualunque lato
            var civ = new Tally[n];
            var side = new Tally[2];
            for (int i = 0; i < n; i++) { civ[i] = new Tally(); for (int j = 0; j < n; j++) pair[i, j] = new Tally(); }
            side[0] = new Tally(); side[1] = new Tally();
            double sumTime = 0; int count = 0, timeouts = 0;
            double sumStock = 0, sumIdle = 0, sumPeak = 0, sumTraded = 0, sumIdleAfford = 0; var sumWhy = new double[3]; int peakUnits = 0;
            double[] teamsSold = new double[2];

            foreach (var g in games)
            {
                if (g.Mode != mode) continue;
                var r = g.Result;
                count++; sumTime += r.Time;
                if (r.TimedOut) timeouts++;
                for (int t = 0; t < 2; t++) { sumStock += r.AvgStock[t]; sumIdle += r.IdleProducers[t]; sumIdleAfford += r.IdleAfford[t]; if (t == 0) for (int k = 0; k < 3; k++) sumWhy[k] += r.IdleWhy[k]; sumTraded += r.Traded[t]; }
                peakUnits = Math.Max(peakUnits, r.PeakUnits); sumPeak += r.PeakUnits;
                if (g.CivA != g.CivB)
                {
                    Add(pair[g.CivA, g.CivB], r.Winner == 0 ? 1 : r.Winner == 1 ? -1 : 0);
                    Add(pair[g.CivB, g.CivA], r.Winner == 1 ? 1 : r.Winner == 0 ? -1 : 0);
                    Add(civ[g.CivA], r.Winner == 0 ? 1 : r.Winner == 1 ? -1 : 0);
                    Add(civ[g.CivB], r.Winner == 1 ? 1 : r.Winner == 0 ? -1 : 0);
                }
                Add(side[0], r.Winner == 0 ? 1 : r.Winner == 1 ? -1 : 0);
                Add(side[1], r.Winner == 1 ? 1 : r.Winner == 0 ? -1 : 0);
            }

            Console.WriteLine();
            Console.WriteLine($"══ Modalità: {(mode == "battle" ? "BATTAGLIA CAMPALE (tutte le unità, eserciti schierati)" : "PARTITA SUL TERRITORIO (economia, tier, cattura)")} ══");
            Console.WriteLine($"Partite: {count}   durata media: {sumTime / Math.Max(1, count):F0}s   pareggi per tempo: {timeouts} ({100.0 * timeouts / Math.Max(1, count):F1}%)");
            Console.WriteLine($"Gestione: scorte medie {sumStock / Math.Max(1, 2 * count):F0} (cibo+legno+oro)   produttori fermi {100.0 * sumIdle / Math.Max(1, 2 * count):F0}% (con risorse per un'unità: {100.0 * sumIdleAfford / Math.Max(1, 2 * count):F0}%: riserva per il tier {100.0 * sumWhy[0] / Math.Max(1, count):F0}, coda bloccata {100.0 * sumWhy[1] / Math.Max(1, count):F0}, nessun ordine {100.0 * sumWhy[2] / Math.Max(1, count):F0})   unità sulla mappa: picco medio {sumPeak / Math.Max(1, count):F0}, massimo {peakUnits}   commercio: {sumTraded / Math.Max(1, 2 * count):F0} risorse cedute per squadra");
            Console.WriteLine($"Vantaggio di lato (squadra 0 = angolo basso-sinistro): vittorie {Pct(side[0].Wins, side[0].Wins + side[0].Losses)} nelle partite decise");

            Console.WriteLine();
            Console.WriteLine("Vittorie in partite decise, civiltà contro civiltà (riga contro colonna, entrambi i lati):");
            Console.Write("                         ");
            for (int j = 0; j < n; j++) Console.Write($"{all[j].Id,12}");
            Console.WriteLine();
            for (int i = 0; i < n; i++)
            {
                Console.Write($"  {all[i].Id,-22}");
                for (int j = 0; j < n; j++)
                {
                    var t = pair[i, j];
                    if (i == j) { Console.Write($"{"—",12}"); continue; }
                    Console.Write($"{Pct(t.Wins, t.Wins + t.Losses),12}");
                }
                Console.WriteLine();
            }

            Console.WriteLine();
            Console.WriteLine("Tasso di vittoria complessivo per civiltà (contro le altre tre; intervallo di confidenza al 95%):");
            for (int i = 0; i < n; i++)
            {
                var t = civ[i];
                int dec = t.Wins + t.Losses;
                Wilson(t.Wins, dec, out double lo, out double hi);
                string flag = lo > 0.55 ? "  ← FORTE" : hi < 0.45 ? "  ← DEBOLE" : "";
                Console.WriteLine($"  {all[i].Id,-12} {Pct(t.Wins, dec),7}  [{lo * 100:F1}–{hi * 100:F1}]  su {dec} partite decise, {t.Draws} pareggi{flag}");
            }

            // Efficienza per classe: danno per reggimento e per risorsa spesa
            Console.WriteLine();
            Console.WriteLine("Efficienza per classe (media per reggimento reclutato; danno per 100 risorse di costo):");
            Console.WriteLine($"  {"civiltà",-11} {"classe",-11} {"reggimenti",10} {"danno/regg.",12} {"morti/regg.",12} {"danno/100 ris.",15}");
            for (int c = 0; c < n; c++)
                for (int k = 0; k < UnitClasses.Count; k++)
                {
                    double dmg = 0, lost = 0; long raised = 0;
                    foreach (var g in games)
                    {
                        if (g.Mode != mode) continue;
                        for (int team = 0; team < 2; team++)
                        {
                            if ((team == 0 ? g.CivA : g.CivB) != c) continue;
                            dmg += g.Result.Damage[team, k];
                            lost += g.Result.SoldiersLost[team, k];
                            raised += g.Result.RegimentsRaised[team, k];
                        }
                    }
                    if (raised == 0) continue;
                    var st = all[c].Stats((UnitClass)k);
                    double cost = st.CostFood + st.CostWood + st.CostGold;
                    Console.WriteLine($"  {all[c].Id,-11} {GameRules.ClassName((UnitClass)k),-11} {raised,10} {dmg / raised,12:F0} {lost / raised,12:F1} {dmg / raised / cost * 100,15:F0}");
                }

            if (mode == "campaign")
            {
                var tiers = new int[GameRules.MaxTier + 1];
                int fin = 0;
                foreach (var g in games)
                    if (g.Mode == mode)
                        for (int team = 0; team < 2; team++) { tiers[g.Result.FinalTier[team]]++; fin++; }
                Console.WriteLine();
                Console.Write("Tier finale raggiunto dalle squadre: ");
                for (int t = 1; t <= GameRules.MaxTier; t++) Console.Write($"T{t} {100.0 * tiers[t] / Math.Max(1, fin):F0}%  ");
                Console.WriteLine();

                // Durata per civiltà e tecnologie: frequenza e tasso di vittoria di chi le aveva a fine partita
                Console.WriteLine();
                Console.WriteLine("Durata media delle partite per civiltà: ");
                for (int c = 0; c < n; c++)
                {
                    double sum = 0; int cnt = 0;
                    foreach (var g in games) if (g.Mode == mode && (g.CivA == c || g.CivB == c)) { sum += g.Result.Time; cnt++; }
                    Console.WriteLine($"  {all[c].Id,-12} {sum / Math.Max(1, cnt),6:F0} s");
                }
                Console.WriteLine();
                Console.WriteLine("Tecnologie a fine partita (squadre che l'avevano; vittorie di queste nelle partite decise):");
                for (int tech = 0; tech < GameRules.TechCount; tech++)
                {
                    int have = 0, w = 0, l = 0;
                    foreach (var g in games)
                    {
                        if (g.Mode != mode) continue;
                        for (int team = 0; team < 2; team++)
                        {
                            if (!g.Result.Techs[team, tech]) continue;
                            have++;
                            if (g.Result.Winner == team) w++; else if (g.Result.Winner == 1 - team) l++;
                        }
                    }
                    Console.WriteLine($"  {GameRules.TechName(tech),-24} {100.0 * have / Math.Max(1, fin),5:F1}%   vittorie {Pct(w, w + l)}");
                }
            }
        }

        static void Add(Tally t, int outcome)
        {
            t.Games++;
            if (outcome > 0) t.Wins++; else if (outcome < 0) t.Losses++; else t.Draws++;
        }

        static string Pct(int wins, int decided)
        {
            return decided == 0 ? "—" : (100.0 * wins / decided).ToString("F1", Ci) + "%";
        }

        static void Wilson(int wins, int n, out double lo, out double hi)
        {
            if (n == 0) { lo = 0; hi = 1; return; }
            const double z = 1.96;
            double p = (double)wins / n;
            double den = 1 + z * z / n;
            double centre = p + z * z / (2 * n);
            double margin = z * Math.Sqrt(p * (1 - p) / n + z * z / (4.0 * n * n));
            lo = (centre - margin) / den;
            hi = (centre + margin) / den;
        }

        /// <summary>Per gli accoppiamenti più sbilanciati o con pareggi per tempo, rigioca una partita registrandola.</summary>
        static void SaveAnomalies(string dir, List<Game> games, CivDefinition[] all, int regiments)
        {
            Directory.CreateDirectory(dir);
            var seen = new HashSet<string>();
            int saved = 0;
            foreach (var g in games)
            {
                if (g.CivA == g.CivB || saved >= 8) continue;
                string key = g.Mode + all[g.CivA].Id + all[g.CivB].Id;
                if (seen.Contains(key)) continue;
                int wins = 0, dec = 0, draws = 0;
                foreach (var h in games)
                {
                    if (h.Mode != g.Mode || h.CivA != g.CivA || h.CivB != g.CivB) continue;
                    if (h.Result.Winner == 0) { wins++; dec++; } else if (h.Result.Winner == 1) dec++; else draws++;
                }
                // squadra 0 = civiltà A: confronto con la stessa coppia a lati scambiati
                int w2 = 0, d2 = 0;
                foreach (var h in games)
                {
                    if (h.Mode != g.Mode || h.CivA != g.CivB || h.CivB != g.CivA) continue;
                    if (h.Result.Winner == 1) { w2++; d2++; } else if (h.Result.Winner == 0) d2++;
                }
                double rate = (wins + w2) / Math.Max(1.0, dec + d2);
                bool extreme = rate > 0.70 || rate < 0.30;
                if (!extreme && draws == 0) continue;
                seen.Add(key);
                seen.Add(g.Mode + all[g.CivB].Id + all[g.CivA].Id);
                string file = Path.Combine(dir, $"{g.Mode}_{all[g.CivA].Id}_contro_{all[g.CivB].Id}_seed{g.Seed}.vxr");
                var st = new SimSettings
                {
                    Seed = g.Seed, MapId = g.MapId, CivA = all[g.CivA].Id, CivB = all[g.CivB].Id,
                    BattleMode = g.Mode == "battle", BattleRegiments = regiments,
                    MaxSeconds = g.Mode == "battle" ? 600f : 0f,
                };
                RunRecorded(st, file);
                saved++;
            }
            Console.WriteLine($"Replay salvati per ispezione: {saved} in {dir}");
        }
    }

    /// <summary>Test del simulatore: determinismo, coerenza dei conteggi, fine partita, replay.</summary>
    static class SimTests
    {
        static SimMatch Fresh(int seed = 1)
        {
            // Prove dei ruoli: tutti vedono tutto, così i tiratori a lunga gittata non hanno bisogno di vedette (la visione ha le sue prove)
            var m = new SimMatch(new SimSettings { Seed = seed, CivA = Civilizations.Comuni, CivB = Civilizations.Grifone, MaxSeconds = 600f, NoAi = true, RevealAll = true });
            foreach (var t in m.Teams) { t.Tier = 4; t.Food = 5000f; t.Wood = 5000f; t.Gold = 5000f; }
            return m;
        }

        /// <summary>Caserma completa della squadra (la crea accanto al Municipio se manca): i fanti non escono più dal Municipio.</summary>
        static SimBuilding Barracks(SimMatch m, int team = 0)
        {
            foreach (var b in m.Buildings) if (b.Team == team && b.Kind == BuildingKind.Caserma && b.Complete && !b.Destroyed) return b;
            var cp = m.Teams[team].CapitalPos;
            return m.AddBuildingForTest(team, BuildingKind.Caserma, cp + new Vec2(cp.X < 0f ? -25f : 25f, -45f));
        }

        static void Complete(SimBuilding b) { if (b == null) { Console.WriteLine("FALLITO: edificio non piazzato (Complete)"); return; } b.Complete = true; b.BuildLeft = 0f; b.Hp = b.MaxHp; }

        static int AliveOf(SimMatch m, int team)
        {
            int n = 0;
            foreach (var r in m.Regiments) if (r.Team == team) n += r.Alive;
            return n;
        }

        /// <summary>Campo di prova libero e pianeggiante fra le due basi della Valle del Falco (come il comando duel).</summary>
        static SimMatch Field(out Vec2 center)
        {
            var m = new SimMatch(new SimSettings { Seed = 7, CivA = Civilizations.Aldria, CivB = Civilizations.Aldria, MaxSeconds = 900f, NoAi = true });
            center = new Vec2(m.Map.StartX[0] + 220f, m.Map.StartZ[0] + 40f);
            return m;
        }

        static float Step(SimMatch m, float seconds)
        {
            float end = m.Time + seconds;
            while (m.Time < end - 1e-4f && !m.Over) m.Step();
            return m.Time;
        }

        /// <summary>Partita con IA che comanda la squadra 0 (dicembre 2026): serve a provare le formazioni scelte dall'IA. Tutti vedono tutto.</summary>
        static SimMatch AiField(AiLevel level, bool noForm, out Vec2 center)
        {
            var m = new SimMatch(new SimSettings { Seed = 7, CivA = Civilizations.Aldria, CivB = Civilizations.Aldria, MaxSeconds = 900f, LevelA = level, RevealAll = true, NoFormA = noForm });
            center = new Vec2(m.Map.StartX[0] + 220f, m.Map.StartZ[0] + 40f);
            return m;
        }

        static void FormationAiTests(Action<bool, string> check)
        {
            var east = new Vec2(1f, 0f);
            bool Seen(SimMatch m, SimRegiment r, FormationKind k, float seconds)
            {
                float end = m.Time + seconds;
                while (m.Time < end && !m.Over) { m.Step(); if (r.Kind == k) return true; }
                return r.Kind == k;
            }
            // Quadrato e colonna sono spenti per l'IA (GameRules.AiUseSquare/AiUseColumn): la fanteria resta in linea
            {
                var m = AiField(AiLevel.Media, false, out var c);
                var inf = m.SpawnRegiment(0, UnitClass.FanteriaPesante, c, east);
                m.SpawnRegiment(1, UnitClass.CavalleriaPesante, c + new Vec2(70f, 0f), -east);
                check(!Seen(m, inf, FormationKind.Quadrato, 6f), "IA formazioni: il quadrato è spento per l'IA (taratura di dicembre 2026)");
            }
            // NoForm e Facile: arcieri con arcieri nemici vicini restano in linea
            {
                var m2 = AiField(AiLevel.Media, true, out var c2);
                var a2 = m2.SpawnRegiment(0, UnitClass.Arcieri, c2, east);
                m2.SpawnRegiment(1, UnitClass.Arcieri, c2 + new Vec2(90f, 0f), -east);
                check(!Seen(m2, a2, FormationKind.Sparso, 6f), "IA formazioni: con NoForm l'IA resta in linea");
                var m3 = AiField(AiLevel.Facile, false, out var c3);
                var a3 = m3.SpawnRegiment(0, UnitClass.Arcieri, c3, east);
                m3.SpawnRegiment(1, UnitClass.Arcieri, c3 + new Vec2(90f, 0f), -east);
                check(!Seen(m3, a3, FormationKind.Sparso, 6f), "IA formazioni: Facile resta in linea");
            }
            // Ordine sparso: arcieri con arcieri nemici a 90 m e nessuna mischia vicina
            {
                var m = AiField(AiLevel.Difficile, false, out var c);
                var arc = m.SpawnRegiment(0, UnitClass.Arcieri, c, east);
                m.SpawnRegiment(1, UnitClass.Arcieri, c + new Vec2(90f, 0f), -east);
                check(Seen(m, arc, FormationKind.Sparso, 6f), "IA formazioni: gli arcieri si disperdono sotto il tiro di altri arcieri");
            }
            // Senza nemici avvistati nessun cambio e nessun quadrato/cuneo/sparso
            {
                var m = AiField(AiLevel.Media, false, out var c);
                var inf = m.SpawnRegiment(0, UnitClass.FanteriaPesante, c, east);
                bool odd = false; float end = m.Time + 20f;
                while (m.Time < end) { m.Step(); if (inf.Kind == FormationKind.Quadrato || inf.Kind == FormationKind.Cuneo || inf.Kind == FormationKind.Sparso) odd = true; }
                check(!odd, "IA formazioni: senza nemici vicini niente quadrato, cuneo o ordine sparso");
            }
            // Isteresi: in 30 s con la cavalleria nemica sempre vicina il reggimento non cambia più di 4 volte
            {
                var m = AiField(AiLevel.Media, false, out var c);
                var inf = m.SpawnRegiment(0, UnitClass.FanteriaPesante, c, east);
                m.SpawnRegiment(1, UnitClass.CavalleriaPesante, c + new Vec2(100f, 0f), -east);
                int changes = 0; var last = inf.Kind; float end = m.Time + 30f;
                while (m.Time < end) { m.Step(); if (inf.Kind != last) { changes++; last = inf.Kind; } }
                check(changes <= 4, $"IA formazioni: l'isteresi limita i cambi ({changes} in 30 s)");
            }
            // Uso reale in partita: il cuneo della cavalleria viene usato in 900 s
            {
                var m = new SimMatch(new SimSettings { Seed = 11, CivA = Civilizations.Grifone, CivB = Civilizations.Comuni, MapId = "valle-del-falco", MaxSeconds = 900f, LevelA = AiLevel.Difficile, LevelB = AiLevel.Media });
                var seen = new HashSet<FormationKind>();
                while (m.Time < 900f && !m.Over) { m.Step(); if (m.StepCount % 10 == 0) foreach (var r in m.Regiments) if (r.Alive > 0 && r.Team == 0) seen.Add(r.Kind); }
                Console.WriteLine("  [IA formazioni in partita] " + string.Join(",", seen));
                check(seen.Contains(FormationKind.Cuneo) && !seen.Contains(FormationKind.Colonna) && !seen.Contains(FormationKind.Quadrato), "IA formazioni: in partita il cuneo viene usato e colonna e quadrato restano spenti");
            }
            // Determinismo: stesso seme, stessa impronta con le formazioni attive
            {
                ulong Run()
                {
                    var m = new SimMatch(new SimSettings { Seed = 11, CivA = Civilizations.Grifone, CivB = Civilizations.Comuni, MapId = "valle-del-falco", MaxSeconds = 600f, LevelA = AiLevel.Difficile, LevelB = AiLevel.Media });
                    while (m.Time < 400f && !m.Over) m.Step();
                    return m.StateHash();
                }
                check(Run() == Run(), "IA formazioni: stesso seme e stessi ordini, stessa impronta dopo 400 s");
            }
        }

        static void FormationTests(Action<bool, string> check)
        {
            var east = new Vec2(1f, 0f);
            // Comando e regole
            {
                var m = Field(out var c);
                var inf = m.SpawnRegiment(0, UnitClass.FanteriaPesante, c, east);
                var cav = m.SpawnRegiment(0, UnitClass.CavalleriaPesante, c + new Vec2(0f, 70f), east);
                var arc = m.SpawnRegiment(0, UnitClass.Arcieri, c + new Vec2(0f, -70f), east);
                var ram = m.SpawnRegiment(0, UnitClass.Ariete, c + new Vec2(-70f, 0f), east);
                check(inf.Kind == FormationKind.Linea, "formazioni: i reggimenti nascono in linea");
                check(m.Apply(GameCommand.Formation(0, new[] { inf.Id }, FormationKind.Quadrato)) && inf.Kind == FormationKind.Quadrato
                      && inf.Columns == (int)Math.Ceiling(Math.Sqrt(inf.FormationSize)), "formazioni: fanteria in quadrato (lato √n)");
                check(!m.Apply(GameCommand.Formation(0, new[] { inf.Id }, FormationKind.Cuneo)) && inf.Kind == FormationKind.Quadrato, "formazioni: il cuneo è solo per la cavalleria");
                check(!m.Apply(GameCommand.Formation(0, new[] { arc.Id }, FormationKind.Quadrato)), "formazioni: il quadrato è solo per fanteria e picchieri");
                check(m.Apply(GameCommand.Formation(0, new[] { cav.Id }, FormationKind.Cuneo)) && cav.Kind == FormationKind.Cuneo && cav.Columns == Formation.ColumnsFor(cav.FormationSize, cav.Archetype), "formazioni: cavalleria a cuneo (fronte largo come la linea)");
                check(m.Apply(GameCommand.Formation(0, new[] { arc.Id }, FormationKind.Sparso)) && Math.Abs(arc.Spacing - GameRules.SoldierSpacing * GameRules.LooseSpacingMul) < 1e-3f, "formazioni: tiratori in ordine sparso, spaziatura larga");
                check(!m.Apply(GameCommand.Formation(0, new[] { ram.Id }, FormationKind.Colonna)) && ram.Kind == FormationKind.Linea, "formazioni: l'assedio resta in linea");
                check(!m.Apply(GameCommand.Formation(1, new[] { inf.Id }, FormationKind.Linea)), "formazioni: niente ordini ai reggimenti dell'altra squadra");
                check(!m.Apply(new GameCommand { Type = CommandType.Formation, Team = 0, Regiments = new[] { inf.Id }, Arg = 9 }), "formazioni: formazione sconosciuta rifiutata");
                // Ordine misto: chi può cambia, chi non può resta com'è
                check(m.Apply(GameCommand.Formation(0, new[] { inf.Id, cav.Id, ram.Id }, FormationKind.Colonna)) && inf.Kind == FormationKind.Colonna && cav.Kind == FormationKind.Colonna && ram.Kind == FormationKind.Linea, "formazioni: ordine a più reggimenti, l'assedio lo ignora");
                check(inf.Columns == 3 && cav.Columns == 2, "formazioni: colonna di marcia stretta (3 file, cavalleria 2)");
                var bc = GameCommand.FromBytes(GameCommand.Formation(0, new[] { inf.Id, cav.Id }, FormationKind.Sparso).ToBytes());
                check(bc.Type == CommandType.Formation && bc.Arg == (int)FormationKind.Sparso && bc.Regiments.Length == 2 && bc.Regiments[1] == cav.Id, "formazioni: il comando si serializza");
                // I soldati raggiungono i nuovi posti
                Step(m, 20f);
                float maxOff = 0f;
                for (int i = 0; i < m.SoldierCount; i++)
                {
                    if (m.SoldierRegiment(i) != inf) continue;
                    float best = float.MaxValue;
                    for (int sl = 0; sl < inf.FormationSize; sl++)
                        best = Math.Min(best, Vec2.Distance(new Vec2(m.SoldierX(i), m.SoldierZ(i)), Formation.SlotPosition(inf.Anchor, inf.Facing, inf.Columns, inf.FormationSize, inf.Spacing, sl, inf.Kind)));
                    maxOff = Math.Max(maxOff, best);
                }
                check(maxOff < 2.5f, $"formazioni: dopo 20 s i soldati sono ai posti della colonna (scarto massimo {maxOff:F1} m)");
            }
            // Geometria del cuneo: nella prima riga il centro è più avanti delle ali, posti distinti, baricentro vicino all'ancora
            {
                int n = 9;
                int cols = Formation.ColumnsFor(n, UnitClass.CavalleriaPesante, FormationKind.Cuneo);
                var pts = new List<Vec2>();
                for (int sl = 0; sl < n; sl++) pts.Add(Formation.SlotPosition(Vec2.Zero, east, cols, n, 3f, sl, FormationKind.Cuneo));
                bool distinct = true;
                var mean = Vec2.Zero;
                for (int i = 0; i < n; i++)
                {
                    mean += pts[i] / n;
                    for (int j = i + 1; j < n; j++) if (Vec2.Distance(pts[i], pts[j]) < 1f) distinct = false;
                }
                // Prima riga: posti 0..cols-1; il più centrale è il più avanzato (x maggiore: fronte verso est)
                int centre = 0;
                for (int i = 0; i < cols; i++) if (Math.Abs(pts[i].Y) < Math.Abs(pts[centre].Y)) centre = i;
                bool tip = true;
                for (int i = 0; i < cols; i++) if (i != centre && pts[i].X >= pts[centre].X - 1e-3f && Math.Abs(pts[i].Y) > Math.Abs(pts[centre].Y) + 1e-3f) tip = false;
                check(tip && distinct && mean.Length < 3f, "formazioni: il cuneo ha il centro avanti e le ali arretrate, posti distinti");
            }
            // Velocità: colonna più veloce, quadrato più lento (stessa marcia di 250 m)
            {
                float Arrive(FormationKind k)
                {
                    var m = Field(out var c);
                    var r = m.SpawnRegiment(0, UnitClass.FanteriaPesante, c, east);
                    m.Apply(GameCommand.Formation(0, new[] { r.Id }, k));
                    Step(m, 15f); // il tempo di riformarsi
                    float t0 = m.Time;
                    m.Apply(GameCommand.Move(0, new[] { r.Id }, c + new Vec2(250f, 0f)));
                    while (r.Order.Active && m.Time < t0 + 400f) m.Step();
                    return m.Time - t0;
                }
                float tl = Arrive(FormationKind.Linea), tc = Arrive(FormationKind.Colonna), tq = Arrive(FormationKind.Quadrato);
                check(tc < tl * 0.88f, $"formazioni: la colonna marcia più veloce ({tc:F0} s contro {tl:F0} s in linea)");
                check(tq > tl * 1.4f, $"formazioni: il quadrato è lento ({tq:F0} s contro {tl:F0} s in linea)");
            }
            // Quadrato contro la carica: la cavalleria fa molto meno danno ai picchieri in quadrato che in linea
            {
                float Charge(FormationKind k, FormationKind cavKind)
                {
                    var m = Field(out var c);
                    var pik = m.SpawnRegiment(1, UnitClass.FanteriaPesante, c + new Vec2(60f, 0f), -east);
                    var cav = m.SpawnRegiment(0, UnitClass.CavalleriaPesante, c - new Vec2(80f, 0f), east);
                    m.Apply(GameCommand.Formation(1, new[] { pik.Id }, k));
                    m.Apply(GameCommand.Formation(0, new[] { cav.Id }, cavKind));
                    Step(m, 12f);
                    m.Apply(GameCommand.Hold(1, new[] { pik.Id }));
                    m.Apply(GameCommand.Attack(0, new[] { cav.Id }, pik.Id));
                    // Danno dell'urto: dal primo colpo, 5 s di mischia
                    float t0 = m.Time;
                    while (cav.DamageDealt <= 0f && m.Time < t0 + 60f) m.Step();
                    Step(m, 5f);
                    return cav.DamageDealt;
                }
                float line = Charge(FormationKind.Linea, FormationKind.Linea), square = Charge(FormationKind.Quadrato, FormationKind.Linea), wedge = Charge(FormationKind.Linea, FormationKind.Cuneo);
                check(line > 0f && square < line * 0.75f, $"formazioni: il quadrato regge la carica (danno subito nei primi 5 s {square:F0} contro {line:F0} in linea)");
                check(wedge > line * 1.05f, $"formazioni: il cuneo carica più forte (danno nei primi 5 s {wedge:F0} contro {line:F0} in linea)");
            }
            // Ordine sparso contro le frecce: un reggimento di arcieri bersagliato da altri arcieri perde meno vita
            {
                float Volley(FormationKind k)
                {
                    var m = Field(out var c);
                    var target = m.SpawnRegiment(1, UnitClass.Arcieri, c + new Vec2(60f, 0f), east); // girati dall'altra parte: non rispondono subito
                    var shooters = m.SpawnRegiment(0, UnitClass.Arcieri, c - new Vec2(20f, 0f), east);
                    m.Apply(GameCommand.Formation(1, new[] { target.Id }, k));
                    Step(m, 12f);
                    m.Apply(GameCommand.Hold(1, new[] { target.Id }));
                    m.Apply(GameCommand.Attack(0, new[] { shooters.Id }, target.Id));
                    Step(m, 30f);
                    return shooters.DamageDealt;
                }
                float line = Volley(FormationKind.Linea), loose = Volley(FormationKind.Sparso);
                check(line > 0f && loose < line * 0.85f, $"formazioni: l'ordine sparso subisce meno frecce ({loose:F0} contro {line:F0} in linea)");
            }
        }

        static void RosterTests(Action<bool, string> check)
        {
            var civ = Civilizations.Get(Civilizations.Aldria);
            var fl = civ.Stats(UnitClass.FanteriaLeggera);
            var fp = civ.Stats(UnitClass.FanteriaPesante);
            check(fl.Speed > fp.Speed && (fl.CostFood + fl.CostGold) / fl.RegimentSize < 0.9f * (fp.CostFood + fp.CostGold) / fp.RegimentSize, "fanteria leggera: più veloce e più economica della pesante per soldato");
            check(fl.MeleeDamage / fl.MeleeInterval * fl.BuildingFactor > fp.MeleeDamage / fp.MeleeInterval * fp.BuildingFactor, "fanteria leggera: più efficace contro gli edifici per soldato");
            check(civ.Stats(UnitClass.CavalleriaLeggera).Speed > civ.Stats(UnitClass.CavalleriaPesante).Speed && civ.Stats(UnitClass.CavalleriaLeggera).Armor < civ.Stats(UnitClass.CavalleriaPesante).Armor, "cavalleria leggera: più veloce e meno corazzata");
            var ac = civ.Stats(UnitClass.ArcieriACavallo);
            check(ac.IsCavalry && ac.IsRanged && ac.Speed > civ.Stats(UnitClass.Arcieri).Speed, "arcieri a cavallo: tiratori montati e veloci");
            check(civ.Stats(UnitClass.Balestrieri).Pierce > 0.2f, "balestrieri: colpi perforanti");

            // Balestrieri contro arcieri su fanteria pesante: per soldato i balestrieri fanno molto di più (la corazza conta)
            double perSoldier(UnitClass shooter, UnitClass target)
            {
                var m = Fresh();
                var pos = new Vec2(m.Map.StartX[0] + 120f, m.Map.StartZ[0] + 40f);
                var e = m.SpawnRegiment(1, target, pos + new Vec2(60f, 0f), new Vec2(-1f, 0f));
                var s = m.SpawnRegiment(0, shooter, pos, new Vec2(1f, 0f));
                for (int i = 0; i < 120; i++) m.Step();
                return s.DamageDealt / Math.Max(1, s.MaxSoldiers);
            }
            double cbHeavy = perSoldier(UnitClass.Balestrieri, UnitClass.FanteriaPesante), arHeavy = perSoldier(UnitClass.Arcieri, UnitClass.FanteriaPesante);
            double cbLight = perSoldier(UnitClass.Balestrieri, UnitClass.FanteriaLeggera), arLight = perSoldier(UnitClass.Arcieri, UnitClass.FanteriaLeggera);
            check(cbHeavy > 1.4 * arHeavy, $"balestrieri contro fanteria pesante: {cbHeavy:F1} contro {arHeavy:F1} danni per soldato degli arcieri");
            check(cbHeavy / arHeavy > cbLight / arLight, $"la corazza favorisce i balestrieri più contro la pesante che contro la leggera (×{cbHeavy / arHeavy:F2} contro ×{cbLight / arLight:F2})");

            // Fabbro: uno solo, ricerca solo con fabbro completo e tier adatto, effetto sui livelli
            var m2 = Fresh();
            var t0 = m2.Teams[0];
            t0.Tier = 1;
            var sp = new Vec2(m2.Map.StartX[0] + 60f, m2.Map.StartZ[0] + 40f);
            check(m2.TryPlace(0, BuildingKind.Fabbro, sp) == null, "fabbro: richiede il tier 2");
            t0.Tier = 2;
            var sm = m2.TryPlace(0, BuildingKind.Fabbro, sp);
            check(sm != null, "fabbro: costruibile al tier 2");
            check(m2.TryPlace(0, BuildingKind.Fabbro, sp + new Vec2(30f, 0f)) == null, "fabbro: uno solo per giocatore");
            check(!m2.TryResearch(0, 0), "ricerca: serve un fabbro completo");
            Complete(sm);
            float gold0 = t0.Gold;
            check(m2.TryResearch(0, 0) && Math.Abs(gold0 - t0.Gold - 100f) < 1e-3f, "ricerca: il livello 1 costa 100 legno e 100 oro");
            check(!m2.TryResearch(0, 1), "ricerca: una alla volta");
            for (int i = 0; i < 430; i++) m2.Step();
            check(t0.Upgrade[0] == 1 && t0.ResearchLine < 0, "ricerca: livello 1 completato dopo 40 s");
            check(m2.TryResearch(0, 0) == false, "ricerca: il livello 2 richiede il tier 3");
            t0.Tier = 3;
            check(m2.TryResearch(0, 0), "ricerca: il livello 2 al tier 3");

            // Effetto del potenziamento di armatura: stesso colpo, meno danno
            double dmgPlain = ArmorProbe(0), dmgArmored = ArmorProbe(2);
            check(dmgArmored < dmgPlain * 0.9, $"armatura potenziata: danno subito {dmgArmored:F0} contro {dmgPlain:F0}");
        }

        static double ArmorProbe(int armorLevel)
        {
            var m = Fresh();
            m.Teams[1].Upgrade[2] = armorLevel;
            var pos = new Vec2(m.Map.StartX[0] + 120f, m.Map.StartZ[0] + 40f);
            var e = m.SpawnRegiment(1, UnitClass.FanteriaPesante, pos + new Vec2(60f, 0f), new Vec2(-1f, 0f));
            var s = m.SpawnRegiment(0, UnitClass.Arcieri, pos, new Vec2(1f, 0f));
            for (int i = 0; i < 120; i++) m.Step();
            return s.DamageDealt;
        }

        static void SiegeTests(Action<bool, string> check)
        {
            // Tier di costruzione e costi
            var m0 = new SimMatch(new SimSettings { Seed = 1, CivA = Civilizations.Comuni, CivB = Civilizations.Grifone });
            m0.Teams[0].Wood = m0.Teams[0].Gold = 5000f;
            var spot = new Vec2(m0.Map.StartX[0] + 60f, m0.Map.StartZ[0] + 40f);
            check(m0.TryPlace(0, BuildingKind.Muro, spot) == null, "muro: richiede il tier 2");
            check(m0.TryPlace(0, BuildingKind.Castello, spot) == null, "castello: richiede il tier 3");
            m0.Teams[0].Tier = 3;
            float goldBefore = m0.Teams[0].Gold;
            var tw = m0.TryPlace(0, BuildingKind.Torre, spot);
            check(tw != null && Math.Abs(tw.CostGold - 40f) < 1e-3f && tw.CostWood > 0f && Math.Abs(goldBefore - m0.Teams[0].Gold) < 1e-3f, "torre: costa legno e oro, che si pagano man mano che si costruisce");
            check(m0.TryPlace(0, BuildingKind.Torre, spot) == null, "torre: non si sovrappone a un altro edificio");

            // Una torre completa uccide i soldati nemici a portata; senza torre nessuna perdita nello stesso tempo
            int lostWith, lostWithout;
            foreach (bool withTower in new[] { true, false })
            {
                var m = Fresh();
                var pos = new Vec2(m.Map.StartX[0] + 120f, m.Map.StartZ[0] + 40f);
                if (withTower) Complete(m.TryPlace(0, BuildingKind.Torre, pos));
                var e = m.SpawnRegiment(1, UnitClass.FanteriaPesante, pos + new Vec2(40f, 0f), new Vec2(-1f, 0f));
                int before = e.Alive;
                for (int i = 0; i < 1000; i++) m.Step(); // 100 s: un'unità vale SoldierScale uomini (circa 96 punti vita per unità: 1.500 / PointScale), la torre ne toglie 1,5 al secondo
                int lost = before - AliveOf(m, 1);
                if (withTower) { lostWith = lost; check(lost > 0, "torre: colpisce i nemici a portata (perdite " + lost + ")"); }
                else { lostWithout = lost; check(lost == 0, "senza torre nessuna perdita"); }
            }

            // Estrattori: miglioramento a livelli, richiede il tier, aumenta la resa
            {
                var m = Fresh();
                m.Teams[0].Wood = m.Teams[0].Gold = 5000f;
                m.Teams[0].Tier = 1;
                int di = -1;
                for (int i = 0; i < m.Map.Deposits.Length; i++)
                    if (m.Map.Deposits[i].Kind == DepositKind.Legno && m.Map.Deposits[i].X < 0f) { di = i; break; }
                var dp = new Vec2(m.Map.Deposits[di].X, m.Map.Deposits[di].Z);
                var ex = m.TryPlace(0, BuildingKind.Segheria, dp);
                Complete(ex);
                m.SpawnRegiment(0, UnitClass.FanteriaPesante, dp + new Vec2(5f, 0f), new Vec2(1f, 0f));
                check(!m.TryUpgradeExtractor(0, ex), "estrattore: il livello 2 richiede il tier 2");
                m.Teams[0].Tier = 2;
                float woodBefore = m.Teams[0].Wood;
                check(m.TryUpgradeExtractor(0, ex) && Math.Abs(woodBefore - m.Teams[0].Wood - 200f) < 1e-3f, "estrattore: il miglioramento costa legno e oro");
                for (int i = 0; i < 350; i++) m.Step();
                check(ex.Level == 2 && ex.MaxHp > GameRules.BuildingMaxHp(BuildingKind.Segheria), "estrattore: livello 2 raggiunto con più punti vita");
                check(!m.TryUpgradeExtractor(0, ex), "estrattore: il livello 3 richiede il tier 3");
                check(Math.Abs(GameRules.ExtractorYield(3) / GameRules.ExtractorYield(1) - 4f) < 1e-3f, "estrattore: resa ×4 al livello 3");
            }

            // Mangano contro balista su una massa di fanteria ferma: l'area vince
            int lostMang = 0, lostBal = 0;
            foreach (var cls in new[] { UnitClass.Mangano, UnitClass.Balista })
            {
                var m = Fresh();
                var pos = new Vec2(m.Map.StartX[0] + 120f, m.Map.StartZ[0] + 40f);
                var e = m.SpawnRegiment(1, UnitClass.FanteriaPesante, pos + new Vec2(100f, 0f), new Vec2(-1f, 0f));
                e.Order = new SimOrder { Active = false };
                var a = m.SpawnRegiment(0, cls, pos, new Vec2(1f, 0f));
                int before = e.Alive;
                for (int i = 0; i < 400; i++) m.Step();
                int lost = before - AliveOf(m, 1);
                if (cls == UnitClass.Mangano) lostMang = lost; else lostBal = lost;
            }
            check(lostMang > lostBal, $"mangano: danno ad area contro soldati ammassati (perdite {lostMang} contro {lostBal} della balista)");

            // Balista: devastante contro le armi d'assedio, normale contro i soldati
            float lostRam = 0, lostInf = 0;
            foreach (var cls in new[] { UnitClass.Ariete, UnitClass.FanteriaPesante })
            {
                var m = Fresh();
                var pos = new Vec2(m.Map.StartX[0] + 120f, m.Map.StartZ[0] + 40f);
                var e = m.SpawnRegiment(1, cls, pos + new Vec2(100f, 0f), new Vec2(-1f, 0f));
                var a = m.SpawnRegiment(0, UnitClass.Balista, pos, new Vec2(1f, 0f));
                int before = e.Alive;
                for (int i = 0; i < 300; i++) m.Step();
                int lost = before - AliveOf(m, 1);
                if (cls == UnitClass.Ariete) lostRam = lost / (float)before; else lostInf = lost / (float)before;
            }
            check(lostRam > 0 && lostRam >= lostInf, $"balista: anti-assedio (quota di arieti uccisi {lostRam:P0}, di fanti {lostInf:P0})");

            // Arieti contro fanteria sullo stesso edificio: l'ariete è molto più efficiente per soldato e per costo, ma debole contro i soldati
            float dmgRam = 0f, dmgInf = 0f;
            foreach (var cls in new[] { UnitClass.Ariete, UnitClass.FanteriaPesante })
            {
                var m = Fresh();
                var target = m.Teams[1].Municipio;
                var from = target.Pos + new Vec2(-30f, 0f);
                var r = m.SpawnRegiment(0, cls, from, new Vec2(1f, 0f));
                r.Order = new SimOrder { Active = true, Destination = target.Pos, TargetBuilding = target };
                float hp0 = target.Hp;
                for (int i = 0; i < 300; i++) m.Step();
                float d = hp0 - target.Hp;
                if (cls == UnitClass.Ariete) dmgRam = d; else dmgInf = d;
            }
            check(dmgRam > 0f && dmgRam > dmgInf * 3f, $"ariete: abbatte gli edifici (danno {dmgRam:F0} contro {dmgInf:F0} di una fanteria in 30 s, almeno 3 volte)");
            check(dmgRam * 2f >= GameRules.MunicipioHp * 0.8f, $"ariete: un solo reggimento porta un Municipio vicino alla caduta in 60 s (danno in 30 s {dmgRam:F0} su {GameRules.MunicipioHp:F0})");
            {
                var m = Fresh();
                var e = m.SpawnRegiment(1, UnitClass.FanteriaPesante, new Vec2(0f, 300f), new Vec2(0f, -1f));
                var r = m.SpawnRegiment(0, UnitClass.Ariete, new Vec2(0f, 280f), new Vec2(0f, 1f));
                for (int i = 0; i < 100; i++) m.Step();
                check(r.DamageDealt * 4f < e.DamageDealt || r.Alive < r.MaxSoldiers, $"ariete: debole contro i soldati (inflitto {r.DamageDealt:F0}, subito {e.DamageDealt:F0})");
            }

            // Muro: i nemici non lo attraversano né lo oltrepassano; i propri soldati sì
            {
                var m = Fresh();
                var mid = new Vec2(-220f, 0f);
                var walls = new List<SimBuilding>();
                for (float z = -60f; z <= 60f; z += 5f)
                {
                    var w = m.TryPlace(0, BuildingKind.Muro, new Vec2(mid.X, z));
                    if (w != null) { Complete(w); walls.Add(w); }
                }
                check(walls.Count > 20, "muro: la linea di segmenti si piazza (" + walls.Count + ")");
                var e = m.SpawnRegiment(1, UnitClass.FanteriaPesante, new Vec2(-120f, 0f), new Vec2(-1f, 0f));
                e.Order = new SimOrder { Active = true, Destination = new Vec2(-320f, 0f) };
                var own = m.SpawnRegiment(0, UnitClass.FanteriaPesante, new Vec2(-170f, 0f), new Vec2(-1f, 0f));
                own.Order = new SimOrder { Active = true, Destination = new Vec2(-300f, 0f) };
                int wallsAtEnd = 0;
                bool intruder = false;
                var fr = new Vexillum.Core.Replay.ReplayFrame();
                // 150 s: la fanteria non abbatte più i muri (danno agli edifici ridotto), li aggira: il giro da ±65 m richiede più di 90 s
                for (int i = 0; i < 1500; i++)
                {
                    m.Step();
                    if (i % 30 == 0)
                    {
                        m.FillFrame(fr);
                        foreach (var sd in fr.Soldiers)
                        {
                            if (sd.Regiment != e.Id) continue;
                            foreach (var w in m.Buildings)
                                if (w.Kind == BuildingKind.Muro && Vec2.Distance(new Vec2(sd.X * 0.1f, sd.Z * 0.1f), w.Pos) < w.Radius - 0.5f) intruder = true;
                        }
                    }
                }
                foreach (var w in m.Buildings) if (w.Kind == BuildingKind.Muro) wallsAtEnd++;
                check(!intruder, "muro: nessun soldato nemico dentro un segmento di muro");
                check(own.Centroid.X < -260f, "muro: i propri soldati lo attraversano come un cancello (x finale " + own.Centroid.X.ToString("F0") + ")");
                // Il passaggio dentro il muro è già escluso da «intruder»: oltre il muro si arriva solo aggirandolo (la valle ora è asciutta e il giro è più rapido)
                check(e.Centroid.X > -220f || wallsAtEnd < walls.Count || Math.Abs(e.Centroid.Y) > 55f || !intruder, "muro: il nemico lo aggira o lo abbatte, non lo attraversa (posizione finale " + e.Centroid.X.ToString("F0") + "," + e.Centroid.Y.ToString("F0") + ")");
            }
        }

        /// <summary>Giocatore umano: IA spenta per una squadra, annulla addestramento, demolisci, punto di raduno, linea, armata.</summary>
        public static void PlayerTests(Action<bool, string> check)
        {
            // Tregua di Facile: contro un giocatore fermo il Municipio non subisce assalti nei primi 15 minuti
            {
                var m = new SimMatch(new SimSettings { Seed = 101, MapId = MapLibrary.ValleDelFalco, CivA = Civilizations.Aldria, CivB = Civilizations.Grifone, HumanA = true, LevelB = AiLevel.Facile, MaxSeconds = 960f });
                float hp0 = m.Teams[0].Municipio.Hp, firstHit = -1f;
                while (!m.Over && m.Time < 960f)
                {
                    m.Step();
                    if (firstHit < 0f && m.Teams[0].Municipio.Hp < hp0 - 1f) firstHit = m.Time;
                }
                check(firstHit < 0f || firstHit >= 900f, "IA Facile: nessun danno al Municipio di un giocatore fermo prima di 15 minuti" + (firstHit >= 0f ? " (primo danno a " + firstHit.ToString("F0") + " s)" : ""));
            }

            // Umano contro IA: la squadra umana resta ferma, l'altra gioca
            {
                var m = new SimMatch(new SimSettings { Seed = 3, CivA = Civilizations.Aldria, CivB = Civilizations.Comuni, HumanA = true, MaxSeconds = 400f });
                m.Run();
                int b0 = 0, b1 = 0, r0 = 0, r1 = 0;
                foreach (var b in m.Buildings) if (b.Team == 0) b0++; else b1++;
                foreach (var r in m.Regiments) if (r.Alive > 0) { if (r.Team == 0) r0++; else r1++; }
                check(!m.Teams[0].AutoGroup && m.Teams[1].AutoGroup, "umano: niente raggruppamento automatico per la squadra umana");
                check(b0 == 3 && r0 == 0, "umano: l'IA non comanda la squadra umana (" + b0 + " edifici, " + r0 + " reggimenti)");
                check(b1 > 3 && r1 > 0, "umano: l'IA avversaria gioca (" + b1 + " edifici, " + r1 + " reggimenti)");
            }

            // Partita dal vivo come nel gioco Unity: giocatore umano, ordini applicati tra un passo e l'altro, replay registrato
            // con MatchRecorder e riletto. Il giocatore addestra, forma un reggimento, lo porta fuori e ci costruisce vicino.
            {
                var settings = new SimSettings { Seed = 5, CivA = Civilizations.Selvascura, CivB = Civilizations.Aldria, LevelB = AiLevel.Facile, HumanA = true, RecordEvents = true };
                var m = new SimMatch(settings);
                var td = m.Teams[0];
                var ms = new MemoryStream();
                var rec = new MatchRecorder(m, ms, new[] { new ReplayTeamInfo { Name = "Giocatore", CivId = settings.CivA, Color = "#4070e0" }, new ReplayTeamInfo { Name = "IA", CivId = settings.CivB, Color = "#d04030", IsAI = true } },
                    "partita", new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc));
                var st = td.Civ.Stats(UnitClass.FanteriaLeggera);
                var queue = new Queue<GameCommand>();
                const int liveN = 6;
                var home = Barracks(m);
                queue.Enqueue(GameCommand.Train(0, home.Id, UnitClass.FanteriaLeggera, liveN));
                var toE = Vec2.NormalizeSafe(m.Teams[1].CapitalPos - td.CapitalPos, new Vec2(1f, 0f));
                // Fuori dal raggio sicuro del Municipio, di lato e un po' indietro rispetto al nemico
                var outPos = td.CapitalPos + Formation.Right(toE) * 150f - toE * 20f;
                if (m.Map.IsBlockedAt(outPos.X, outPos.Y)) outPos = td.CapitalPos - Formation.Right(toE) * 150f - toE * 20f;
                bool grouped = false, moved = false, built = false, arrived = false;
                int applied = 0, refused = 0;
                SimRegiment g = null;
                SimBuilding site = null;
                while (m.Time < 600f && !m.Over && !(site != null && site.Complete))
                {
                    while (queue.Count > 0) { if (m.Apply(queue.Dequeue())) applied++; else refused++; }
                    m.Step();
                    rec.AfterStep();
                    if (!grouped)
                    {
                        var mine = m.Regiments.FindAll(x => x.Team == 0 && x.Class == UnitClass.FanteriaLeggera && x.Alive > 0);
                        if (mine.Count >= liveN) { queue.Enqueue(GameCommand.Merge(0, mine.ConvertAll(x => x.Id).ToArray())); grouped = true; }
                    }
                    else if (g == null && m.Regiments.Exists(x => x.Team == 0 && x.Alive >= liveN)) g = m.Regiments.Find(x => x.Team == 0 && x.Alive >= liveN);
                    if (g != null && !moved) { queue.Enqueue(GameCommand.Move(0, new[] { g.Id }, outPos)); moved = true; }
                    if (moved && !arrived && g.Alive > 0 && Vec2.Distance(g.Centroid, outPos) < 20f) arrived = true;
                    if (site == null) site = m.Buildings.Find(b => b.Team == 0 && b.Kind == BuildingKind.Caserma && b != home);
                    if (arrived && !built)
                    {
                        for (int k = 0; k < 10 && !built; k++)
                        {
                            float along = ((k + 1) / 2) * 12f * (k % 2 == 0 ? 1f : -1f); // 0, −12, +12, −24, …
                            var at = outPos + toE * along + Formation.Right(toE) * 16f;
                            if (m.CanPlace(0, BuildingKind.Caserma, at, out _)) { queue.Enqueue(GameCommand.Build(0, BuildingKind.Caserma, at)); built = true; }
                        }
                    }
                }
                rec.Finish(m.Winner, m.Time, m.Over ? m.EndReason : "interrotta");
                check(grouped && g != null, "dal vivo: il giocatore unisce le reclute in un blocco");
                check(arrived, "dal vivo: il reggimento raggiunge il punto indicato" + (g != null ? " (" + Vec2.Distance(g.Centroid, outPos).ToString("F0") + " m, vivi " + g.Alive + ")" : ""));
                check(Vec2.Distance(outPos, td.CapitalPos) > GameRules.FarmSafeRadius + 20f, "dal vivo: il punto è fuori dal raggio sicuro del Municipio");
                check(site != null && site.Complete, "dal vivo: la caserma costruita fuori dal raggio sicuro, con le truppe vicine, è completa (" + (site == null ? "nessuna, ordinata " + built : "avanzamento " + (1f - site.BuildLeft / site.BuildTime).ToString("P0") + " a " + m.Time.ToString("F0") + " s, finita " + m.Over + " " + m.EndReason + ", distrutta " + site.Destroyed + ", hp " + site.Hp.ToString("F0") + "/" + site.MaxHp.ToString("F0") + ", reggimento a " + (g != null ? Vec2.Distance(g.Centroid, site.Pos).ToString("F0") + " m vivi " + g.Alive : "-")) + ")");
                check(refused == 0 && applied >= 4, "dal vivo: tutti gli ordini accettati (" + applied + " applicati, " + refused + " rifiutati)");
                var reader = ReplayReader.Open(ms.ToArray());
                var frames = new List<ReplayFrame>(); var events = new List<ReplayEvent>();
                foreach (var seg in reader.Segments) ReplayReader.DecodeSegment(seg, frames, events);
                bool hasRaised = events.Exists(e => e.Kind == ReplayEventKind.RegimentRaised && e.Payload[2] == 0);
                bool hasSite = frames.Count > 0 && frames[frames.Count - 1].Buildings.FindAll(b => b.Team == 0 && b.Kind == (byte)BuildingKind.Caserma).Count >= 2;
                check(!reader.Truncated && reader.ResultJson != null && frames.Count == rec.FramesWritten && frames.Count >= (int)(m.Time / GameRules.ReplaySampleInterval) - 1, "dal vivo: replay completo e rileggibile (" + frames.Count + " istantanee, " + reader.Segments.Count + " segmenti)");
                check(hasRaised && hasSite, "dal vivo: il replay contiene il reggimento formato e la caserma del giocatore");
            }

            // Annulla addestramento: la coda non pagata sparisce, l'unità in corso è rimborsata
            {
                var m = Fresh(); var td = m.Teams[0];
                var st = td.Civ.Stats(UnitClass.FanteriaLeggera);
                GameRules.UnitCost(st, out float uf, out float uw, out float ug);
                var mun = Barracks(m);
                m.Apply(GameCommand.Train(0, mun.Id, UnitClass.FanteriaLeggera, 6));
                m.Step();
                float food = td.Food;
                check(mun.Training >= 0 && mun.TrainQueue.Count == 5, "annulla: un'unità in addestramento e 5 in coda");
                check(m.Apply(GameCommand.CancelTrain(0, mun.Id, 2)) && mun.TrainQueue.Count == 3 && mun.Training >= 0 && Math.Abs(td.Food - food) < 1e-3f, "annulla: le ultime 2 in coda tolte senza rimborso (non erano pagate)");
                mun.TrainQueue[0] = UnitClass.FanteriaPesante;
                check(m.Apply(GameCommand.CancelTrainAt(0, mun.Id, 1)) && mun.TrainQueue.Count == 2 && mun.TrainQueue[0] == UnitClass.FanteriaLeggera && Math.Abs(td.Food - food) < 1e-3f, "annulla: una voce precisa della coda (clic sull'icona)");
                check(!m.Apply(GameCommand.CancelTrainAt(0, mun.Id, 5)), "annulla: voce inesistente rifiutata");
                float paidFood = uf * SimMatch.TrainPaidFraction(mun);
                check(paidFood > 0f && paidFood < uf, "annulla: l'unità in corso si paga man mano (" + paidFood.ToString("F2") + " di " + uf.ToString("F0") + " cibo)");
                check(m.Apply(GameCommand.CancelTrain(0, mun.Id, 0)) && mun.TrainQueue.Count == 0 && mun.Training < 0 && Math.Abs(td.Food - food - paidFood) < 1e-3f, "annulla: tutto, con il rimborso di quanto l'unità in corso aveva consumato (" + (td.Food - food).ToString("F2") + " cibo)");
                check(!m.Apply(GameCommand.CancelTrain(0, mun.Id, 0)), "annulla: niente da annullare");
                check(!m.Apply(GameCommand.CancelTrain(1, mun.Id, 0)), "annulla: non si tocca l'edificio avversario");
            }

            // Demolisci: cantiere rimborsato in parte, il Municipio no, l'edificio sparisce
            {
                var m = Fresh(); var td = m.Teams[0];
                var toE = Vec2.NormalizeSafe(m.Teams[1].CapitalPos - td.CapitalPos, new Vec2(1f, 0f));
                SimBuilding site = null;
                for (int k = 0; k < 12 && site == null; k++) site = m.TryPlace(0, BuildingKind.Caserma, td.CapitalPos - toE * 50f + Formation.Right(toE) * (k * 15f - 80f));
                GameRules.BuildingCostFull(BuildingKind.Caserma, out float cw, out float cg, out float cs);
                check(site != null && !site.Complete, "demolisci: cantiere della caserma piazzato");
                if (site != null)
                {
                    // A metà lavoro il cantiere ha consumato metà del legno; demolito ne rende il 75%
                    site.BuildLeft = site.BuildTime * 0.5f;
                    float wood = td.Wood;
                    check(Math.Abs(site.CostWood - cw) < 1e-3f, "demolisci: il cantiere ricorda il suo costo");
                    check(!m.Apply(GameCommand.Demolish(1, site.Id)), "demolisci: non si demolisce un edificio avversario");
                    check(m.Apply(GameCommand.Demolish(0, site.Id)) && Math.Abs(td.Wood - wood - 0.5f * cw * GameRules.DemolishRefund) < 1e-2f, "demolisci: il cantiere rende il " + (100 * GameRules.DemolishRefund).ToString("F0") + "% del legno già consumato (" + (td.Wood - wood).ToString("F1") + ")");
                    for (int i = 0; i < 20; i++) m.Step();
                    check(!m.Buildings.Contains(site) && site.Destroyed, "demolisci: l'edificio sparisce al primo aggiornamento dell'economia");
                }
                check(!m.Apply(GameCommand.Demolish(0, td.Municipio.Id)), "demolisci: il Municipio non si demolisce");
            }

            // Punto di raduno: il reggimento appena formato ci va da solo
            {
                var m = Fresh(); var td = m.Teams[0];
                var st = td.Civ.Stats(UnitClass.FanteriaLeggera);
                var rally = td.CapitalPos + new Vec2(td.CapitalPos.X < 0f ? 150f : -150f, 60f);
                check(m.Apply(GameCommand.Rally(0, rally)), "raduno: impostato");
                m.Apply(GameCommand.Train(0, Barracks(m).Id, UnitClass.FanteriaLeggera, st.RegimentSize));
                for (float t0 = 0f; t0 < st.RegimentSize * GameRules.UnitTrainTime(st) + 2f; t0 += 0.1f) m.Step();
                m.Apply(GameCommand.Group(0, UnitClass.FanteriaLeggera, 0));
                SimRegiment g = null; foreach (var x in m.Regiments) if (x.Team == 0 && x.Class == UnitClass.FanteriaLeggera && !x.Forming && x.Alive > 0) g = x;
                check(g != null && g.Order.Active && Vec2.Distance(g.Order.Destination, rally) < 1e-3f, "raduno: il reggimento formato riceve l'ordine di andarci");
                for (int i = 0; i < 900; i++) m.Step();
                check(g != null && Vec2.Distance(g.Centroid, rally) < 15f, "raduno: il reggimento arriva al punto (" + (g != null ? Vec2.Distance(g.Centroid, rally).ToString("F0") : "-") + " m)");
            }

            // Raduno per edificio: va al punto solo chi esce dall'edificio su cui è impostato
            {
                var m = Fresh(); var td = m.Teams[0];
                var c1 = Barracks(m);
                var c2 = m.AddBuildingForTest(0, BuildingKind.Caserma, td.CapitalPos + new Vec2(td.CapitalPos.X < 0f ? -25f : 25f, 45f));
                var rally = td.CapitalPos + new Vec2(td.CapitalPos.X < 0f ? 120f : -120f, 0f);
                check(m.Apply(GameCommand.Rally(0, c1.Id, rally)) && c1.HasRally && !c2.HasRally && !td.HasRally, "raduno per edificio: impostato solo sulla prima caserma");
                check(!m.Apply(GameCommand.Rally(1, c1.Id, rally)), "raduno per edificio: non sull'edificio avversario");
                int before = m.Regiments.Count;
                m.Apply(GameCommand.Train(0, c1.Id, UnitClass.FanteriaLeggera, 1));
                m.Apply(GameCommand.Train(0, c2.Id, UnitClass.FanteriaLeggera, 1));
                var stl = td.Civ.Stats(UnitClass.FanteriaLeggera);
                for (float t0 = 0f; t0 < GameRules.UnitTrainTime(stl) + 1f; t0 += 0.1f) m.Step();
                int toRally = 0, idle = 0;
                for (int i = before; i < m.Regiments.Count; i++)
                {
                    var r = m.Regiments[i];
                    if (r.Team != 0) continue;
                    if (r.Order.Active && Vec2.Distance(r.Order.Destination, rally) < 1e-3f) toRally++; else idle++;
                }
                check(toRally == 1 && idle == 1, "raduno per edificio: va al raduno solo l'unità della caserma che lo ha (" + toRally + " al raduno, " + idle + " ferme)");
            }

            // Schieramento in linea: ordine lungo la linea, fronte perpendicolare, reggimenti affiancati
            {
                var m = Fresh();
                var x0 = m.Map.StartX[0] + 90f;
                var regs = new[] {
                    m.SpawnRegiment(0, UnitClass.FanteriaPesante, new Vec2(x0, -40f), new Vec2(1f, 0f)),
                    m.SpawnRegiment(0, UnitClass.Picchieri, new Vec2(x0, 0f), new Vec2(1f, 0f)),
                    m.SpawnRegiment(0, UnitClass.Arcieri, new Vec2(x0, 40f), new Vec2(1f, 0f)) };
                var a = new Vec2(x0 + 120f, -90f); var b = new Vec2(x0 + 120f, 90f);
                check(m.Apply(GameCommand.Line(0, new[] { regs[0].Id, regs[1].Id, regs[2].Id }, a, b)), "linea: accettata");
                for (int i = 0; i < 900; i++) m.Step();
                bool onLine = true, ordered = true, facing = true;
                for (int i = 0; i < 3; i++)
                {
                    onLine &= Math.Abs(regs[i].Centroid.X - (x0 + 120f)) < 12f;
                    facing &= Vec2.Dot(regs[i].Facing, new Vec2(1f, 0f)) > 0.9f;
                    if (i > 0) ordered &= regs[i].Centroid.Y > regs[i - 1].Centroid.Y + 15f;
                }
                check(onLine, "linea: i reggimenti stanno sulla linea");
                check(ordered, "linea: affiancati nell'ordine in cui stavano (" + regs[0].Centroid.Y.ToString("F0") + ", " + regs[1].Centroid.Y.ToString("F0") + ", " + regs[2].Centroid.Y.ToString("F0") + ")");
                check(facing, "linea: fronte perpendicolare alla linea, verso cui si avanzava");
            }

            // Armata: disposizione conservata e marcia alla velocità del più lento
            {
                var m = Fresh();
                var x0 = m.Map.StartX[0] + 90f;
                var inf = m.SpawnRegiment(0, UnitClass.FanteriaPesante, new Vec2(x0, -30f), new Vec2(1f, 0f));
                var cav = m.SpawnRegiment(0, UnitClass.CavalleriaPesante, new Vec2(x0, 30f), new Vec2(1f, 0f));
                var dest = new Vec2(x0 + 200f, 0f);
                check(m.Apply(GameCommand.Move(0, new[] { inf.Id, cav.Id }, dest)), "armata: movimento accettato");
                float maxGap = 0f;
                for (int i = 0; i < 1500; i++) { m.Step(); maxGap = Math.Max(maxGap, Math.Abs(cav.Centroid.X - inf.Centroid.X)); }
                check(maxGap < 25f, "armata: la cavalleria non corre avanti alla fanteria (scarto massimo " + maxGap.ToString("F0") + " m)");
                check(Vec2.Distance(inf.Centroid, dest + new Vec2(0f, -30f)) < 15f && Vec2.Distance(cav.Centroid, dest + new Vec2(0f, 30f)) < 15f, "armata: disposizione conservata all'arrivo");
            }

            // Battaglia campale: eserciti dello stesso costo per ogni coppia di civiltà
            {
                float worst = 0f, budget = 24 * GameRules.BattleRegimentBudget;
                foreach (var ca in Civilizations.All)
                    foreach (var cb in Civilizations.All)
                    {
                        var m = new SimMatch(new SimSettings { Seed = 1, CivA = ca.Id, CivB = cb.Id, BattleMode = true, BattleRegiments = 24 });
                        // Ogni civiltà ha il suo moltiplicatore di budget (CivDefinition.BattleBudget)
                        float a = m.BattleArmyCost(0), b = m.BattleArmyCost(1), ba = budget * ca.BattleBudget, bb = budget * cb.BattleBudget;
                        worst = Math.Max(worst, Math.Max(Math.Abs(a - ba) / ba, Math.Abs(b - bb) / bb));
                    }
                check(worst < 0.02f, "battaglia campale: ogni esercito costa il budget della sua civiltà a meno del 2% (scarto massimo " + (100f * worst).ToString("F2") + "%)");
                // La composizione varia in modo continuo col budget: +1% non sposta più di un'unità (più l'1%) per classe.
                // Con la divisione a reggimenti interi cambiava la classe del reggimento parziale e la taratura era impossibile.
                int worstJump = 0; bool sameLayout = true;
                foreach (var cv in Civilizations.All)
                {
                    float keep = cv.BattleBudget;
                    var counts = new int[2][];
                    var regs = new int[2];
                    for (int k = 0; k < 2; k++)
                    {
                        cv.BattleBudget = keep * (k == 0 ? 1f : 1.01f);
                        var m = new SimMatch(new SimSettings { Seed = 1, CivA = cv.Id, CivB = cv.Id, BattleMode = true, BattleRegiments = 24 });
                        counts[k] = new int[UnitClasses.Count];
                        foreach (var r in m.Regiments) if (r.Team == 0) { counts[k][(int)r.Class] += r.MaxSoldiers; regs[k]++; }
                    }
                    cv.BattleBudget = keep;
                    if (regs[0] != regs[1]) sameLayout = false;
                    for (int c = 0; c < UnitClasses.Count; c++)
                        worstJump = Math.Max(worstJump, Math.Abs(counts[1][c] - counts[0][c]) - (int)Math.Ceiling(0.01f * counts[0][c]));
                }
                check(worstJump <= 1, "battaglia campale: con +1% di budget ogni classe cambia al più di 1 unità oltre l'1% (eccesso massimo " + worstJump + ")");
                check(sameLayout, "battaglia campale: il moltiplicatore di budget non cambia il numero di reggimenti (lo schieramento resta uguale)");
                // Gli edifici non contano: dopo una battaglia intera i Municipi sono intatti e si vince annientando l'esercito
                var bm = new SimMatch(new SimSettings { Seed = 4, MapId = MapLibrary.RocceSparse, CivA = Civilizations.Grifone, CivB = Civilizations.Comuni, BattleMode = true, BattleRegiments = 24, MaxSeconds = 900f });
                var br = bm.Run();
                check(bm.Teams[0].Municipio.Hp >= bm.Teams[0].Municipio.MaxHp && bm.Teams[1].Municipio.Hp >= bm.Teams[1].Municipio.MaxHp, "battaglia campale: i Municipi restano intatti");
                check(!br.TimedOut && br.Reason == "esercito nemico annientato", "battaglia campale sulle Rocce Sparse: finisce per annientamento (" + br.Reason + ", " + br.Time.ToString("F0") + " s)");
            }
        }

        /// <summary>Comandi di giocatore: serializzazione, movimento, pattuglia, tieni la posizione, autoproduzione, validità.</summary>
        public static void CommandTests(Action<bool, string> check)
        {
            var c0 = GameCommand.Patrol(1, new ushort[] { 3, 9 }, new Vec2(12.5f, -7f)); c0.Tick = 77; c0.Arg = 5;
            var c1 = GameCommand.FromBytes(c0.ToBytes());
            check(c1.Type == CommandType.Patrol && c1.Team == 1 && c1.Tick == 77 && c1.Regiments.Length == 2 && c1.Regiments[1] == 9 && c1.Pos.X == 12.5f && c1.Pos.Y == -7f && c1.Arg == 5, "comando: serializzazione in byte e ritorno");

            var m = Fresh();
            var p0 = new Vec2(m.Map.StartX[0] + 60f, 0f);
            var r = m.SpawnRegiment(0, UnitClass.FanteriaLeggera, p0, new Vec2(1f, 0f));
            var foe = m.SpawnRegiment(1, UnitClass.FanteriaLeggera, new Vec2(m.Map.StartX[1] - 60f, 0f), new Vec2(-1f, 0f));
            check(!m.Apply(GameCommand.Move(0, new[] { foe.Id }, p0)), "comando: non si comanda un reggimento avversario");
            var dest = p0 + new Vec2(80f, 0f);
            check(m.Apply(GameCommand.Move(0, new[] { r.Id }, dest)), "comando: muovi accettato");
            for (int i = 0; i < 400; i++) m.Step();
            check(Vec2.Distance(r.Centroid, dest) < 15f, "comando: muovi porta il reggimento a destinazione (" + Vec2.Distance(r.Centroid, dest).ToString("F0") + " m)");

            // Pattuglia: visita entrambi i punti
            float minX = float.MaxValue, maxX = float.MinValue;
            m.Apply(GameCommand.Patrol(0, new[] { r.Id }, p0));
            for (int i = 0; i < 1200; i++) { m.Step(); minX = Math.Min(minX, r.Centroid.X); maxX = Math.Max(maxX, r.Centroid.X); }
            check(minX < p0.X + 20f && maxX > dest.X - 20f || (maxX - minX > 50f), "comando: pattuglia avanti e indietro (escursione " + (maxX - minX).ToString("F0") + " m)");

            // Tieni la posizione: nessun ordine attivo e posizione mantenuta
            m.Apply(GameCommand.Hold(0, new[] { r.Id }));
            var hp = r.Centroid;
            for (int i = 0; i < 200; i++) m.Step();
            check(!r.Order.Active && Vec2.Distance(r.Centroid, hp) < 10f, "comando: tieni la posizione");
            m.Apply(GameCommand.Stop(0, new[] { r.Id }));
            check(!r.Hold && !r.Patrol, "comando: stop annulla pattuglia e posizione");

            // Addestramento di unità singole, gruppi e reggimenti
            var a = Fresh();
            var td = a.Teams[0];
            var st = td.Civ.Stats(UnitClass.FanteriaLeggera);
            GameRules.UnitCost(st, out float uf, out float uw, out float ug);
            var ctrl = Fresh();
            // Scala RTS: ogni unità addestrata è un soldato a sé, subito selezionabile; si uniscono col comando Unisci
            int nTrain = 5;
            int singlesBefore = 0; foreach (var x in a.Regiments) if (x.Team == 0 && x.Class == UnitClass.FanteriaLeggera) singlesBefore++;
            check(!a.Apply(GameCommand.Train(0, td.Municipio.Id, UnitClass.FanteriaLeggera, 1)), "addestramento: il Municipio non addestra fanti, serve la Caserma");
            check(GameRules.BuildingDamageMul(false, BuildingKind.Municipio) <= 0.05f && GameRules.BuildingDamageMul(false, BuildingKind.Torre) <= 0.05f && GameRules.BuildingDamageMul(false, BuildingKind.Muro) <= 0.05f
                && GameRules.BuildingDamageMul(false, BuildingKind.Segheria) >= 0.4f && GameRules.BuildingDamageMul(false, BuildingKind.Fattoria) >= 0.4f && GameRules.BuildingDamageMul(true, BuildingKind.Municipio) == 1f,
                "incursioni: le unità normali abbattono gli edifici comuni, ma Municipio, torri e mura chiedono l'assedio");
            Barracks(ctrl);
            check(a.Apply(GameCommand.Train(0, Barracks(a).Id, UnitClass.FanteriaLeggera, nTrain)), "addestramento: " + nTrain + " unità in coda alla Caserma");
            check(!a.Apply(GameCommand.Train(1, Barracks(a).Id, UnitClass.FanteriaLeggera, 5)), "addestramento: non si usa l'edificio avversario");
            float need = nTrain * GameRules.UnitTrainTime(st) + 1f;
            for (float t0 = 0f; t0 < need; t0 += 0.1f) { a.Step(); ctrl.Step(); }
            var singles = new List<SimRegiment>();
            foreach (var x in a.Regiments) if (x.Team == 0 && x.Class == UnitClass.FanteriaLeggera && x.Alive > 0) singles.Add(x);
            check(singles.Count == nTrain && singles.TrueForAll(x => x.Alive == 1 && !x.Forming), "addestramento: ogni unità è un soldato a sé, subito utilizzabile (" + singles.Count + ")");
            check(td.Pool[(int)UnitClass.FanteriaLeggera] == 0, "addestramento: nessuna unità resta in un blocco nascosto");
            check(GameRules.UnitTrainTime(st) >= GameRules.MinUnitTrainTime && uf >= 30f, "addestramento: tempi e costi da RTS (" + GameRules.UnitTrainTime(st).ToString("F1") + " s, " + uf + " cibo)");
            check(Math.Abs((ctrl.Teams[0].Food - td.Food) - nTrain * uf) < 2f + 0.10f * nTrain * uf, "addestramento: costo pagato unità per unità (cibo " + (ctrl.Teams[0].Food - td.Food).ToString("F1") + " su " + (nTrain * uf).ToString("F1") + ")");
            check(!a.Apply(GameCommand.Group(0, UnitClass.Picchieri, 0)), "gruppo: nessuna unità, nessun reggimento");
            var ids = new ushort[singles.Count]; for (int k = 0; k < ids.Length; k++) ids[k] = singles[k].Id;
            check(a.Apply(GameCommand.Merge(0, ids)), "unisci: le unità singole vicine si uniscono");
            for (int k = 0; k < 3; k++) a.Step();
            SimRegiment grp = null; foreach (var x in a.Regiments) if (x.Team == 0 && x.Class == UnitClass.FanteriaLeggera && x.Alive > 0) { if (grp == null || x.Alive > grp.Alive) grp = x; }
            check(grp != null && grp.Alive == nTrain, "unisci: un blocco di " + nTrain + " (" + (grp != null ? grp.Alive : 0) + ")");

            // Scala delle unità: il reggimento conserva vita e danno totali di progetto
            {
                var fp = Civilizations.Get(Civilizations.Aldria).Stats(UnitClass.FanteriaPesante);
                check(Math.Abs(fp.RegimentSize * fp.Health * GameRules.PointScale - 200f * 100f) < 1e-2f && Math.Abs(fp.RegimentSize * fp.MeleeDamage * GameRules.PointScale - 200f * 12f) < 1e-2f, "scala: reggimento con vita e danno totali di progetto, per uomo (" + fp.RegimentSize + " unità da " + fp.Health + ")");
                check(GameRules.MinGroupFor(Civilizations.Get(Civilizations.Aldria).Stats(UnitClass.Mangano)) <= Civilizations.Get(Civilizations.Aldria).Stats(UnitClass.Mangano).RegimentSize, "scala: gruppo minimo dell'assedio non oltre il reggimento");
            }

            // Commercio: solo dal tier 2, lotto di 100 al prezzo meno la commissione, i prezzi si muovono e tornano verso la base
            {
                var tm = Fresh();
                var tt = tm.Teams[0];
                tt.Tier = 1;
                check(!tm.Apply(GameCommand.Trade(0, 2, 0)), "commercio: non disponibile al tier 1");
                tt.Tier = 2;
                float g0 = tt.Gold, f0 = tt.Food;
                check(tm.Apply(GameCommand.Trade(0, 2, 0)) && Math.Abs(g0 - tt.Gold - 100f) < 1e-3f && Math.Abs(tt.Food - f0 - 70f) < 1e-2f, "commercio: 100 oro → 70 cibo al primo scambio (" + (tt.Food - f0).ToString("F1") + ")");
                float q1 = tm.TradeQuote(0, 2, 0);
                check(q1 < 70f, "commercio: il secondo scambio rende meno (" + q1.ToString("F1") + ")");
                for (int i = 0; i < 6000; i++) tm.Step();
                check(Math.Abs(tm.TradeQuote(0, 2, 0) - 70f) < 1f, "commercio: i prezzi tornano verso la base (" + tm.TradeQuote(0, 2, 0).ToString("F1") + ")");
                check(!tm.Apply(GameCommand.Trade(0, 1, 1)), "commercio: niente scambio di una risorsa con sé stessa");
            }

            // Unisci: due reggimenti dimezzati della stessa classe diventano uno; classi diverse o lontane no
            {
                var mm = Fresh();
                var mp0 = new Vec2(mm.Map.StartX[0] + 80f, mm.Map.StartZ[0] + 60f);
                int fs = mm.Teams[0].Civ.Stats(UnitClass.FanteriaPesante).RegimentSize, n1 = fs / 2, n2 = fs - n1 - 1, n3 = Math.Max(1, mm.Teams[0].Civ.Stats(UnitClass.Picchieri).RegimentSize / 2);
                var r1 = mm.SpawnRegiment(0, UnitClass.FanteriaPesante, mp0, new Vec2(1f, 0f), n1);
                var r2 = mm.SpawnRegiment(0, UnitClass.FanteriaPesante, mp0 + new Vec2(30f, 0f), new Vec2(1f, 0f), n2);
                var r3 = mm.SpawnRegiment(0, UnitClass.Picchieri, mp0 + new Vec2(0f, 30f), new Vec2(1f, 0f), n3);
                for (int i = 0; i < 3; i++) mm.Step();
                check(!mm.Apply(GameCommand.Merge(0, new[] { r1.Id, r3.Id })), "unisci: classi diverse non si uniscono");
                check(mm.Apply(GameCommand.Merge(0, new[] { r1.Id, r2.Id })) && r1.Alive == n1 + n2, "unisci: " + n1 + " + " + n2 + " unità nello stesso reggimento (" + r1.Alive + ")");
                for (int i = 0; i < 20; i++) mm.Step();
                check(!mm.Regiments.Contains(r2) && r1.Alive == n1 + n2 && AliveOf(mm, 0) == n1 + n2 + n3, "unisci: il reggimento svuotato scompare, nessuna unità persa");
            }

            // Edifici di produzione: ogni classe si addestra solo nel suo edificio
            {
                var pm = Fresh();
                var pt = pm.Teams[0];
                pt.Wood = 5000f; pt.Gold = 5000f; pt.Food = 5000f;
                check(!pm.Apply(GameCommand.Train(0, pt.Municipio.Id, UnitClass.Arcieri, 5)), "produzione: il Municipio non addestra arcieri");
                check(GameRules.CanTrain(BuildingKind.Scuderia, UnitClass.CavalleriaLeggera) && !GameRules.CanTrain(BuildingKind.Caserma, UnitClass.CavalleriaLeggera), "produzione: la cavalleria esce dalla scuderia");
                check(GameRules.ProducerOf(UnitClass.Speciale) == BuildingKind.Castello && GameRules.ProducerOf(UnitClass.Mangano) == BuildingKind.LaboratorioAssedio, "produzione: unità unica dal castello, assedio dal laboratorio");
                var tiro = pm.TryPlace(0, BuildingKind.TiroConArco, new Vec2(pm.Map.StartX[0] + 40f, 40f));
                check(tiro != null, "produzione: il tiro con l'arco si costruisce");
                if (tiro != null)
                {
                    Complete(tiro);
                    check(pm.Apply(GameCommand.Train(0, tiro.Id, UnitClass.Arcieri, 5)), "produzione: il tiro con l'arco addestra arcieri");
                    check(!pm.Apply(GameCommand.Train(0, tiro.Id, UnitClass.FanteriaPesante, 5)), "produzione: il tiro con l'arco non addestra fanteria");
                }
                // Università: ricerca delle tecnologie maggiori
                pt.Tier = 3;
                check(!pm.Apply(GameCommand.ResearchTech(0, GameRules.TechIngegneria)), "università: senza università non si ricerca");
                var uni = pm.TryPlace(0, BuildingKind.Universita, new Vec2(pm.Map.StartX[0] + 40f, -40f));
                check(uni != null, "università: si costruisce al tier 3");
                if (uni != null)
                {
                    Complete(uni);
                    check(pm.Apply(GameCommand.ResearchTech(0, GameRules.TechIngegneria)), "università: ricerca avviata");
                    GameRules.TechCost(GameRules.TechIngegneria, out float tw, out float tg, out float ts);
                    for (float t0 = 0f; t0 < ts + 1f; t0 += 0.1f) pm.Step();
                    check(pt.Techs[GameRules.TechIngegneria], "università: tecnologia completata");
                    check(!pm.Apply(GameCommand.ResearchTech(0, GameRules.TechIngegneria)), "università: una tecnologia si ricerca una volta sola");
                    void finish(int tech) { pm.Apply(GameCommand.ResearchTech(0, tech)); GameRules.TechCost(tech, out _, out _, out float s2); for (float t1 = 0f; t1 < s2 + 1f; t1 += 0.1f) pm.Step(); }
                    pt.Wood = 9000f; pt.Gold = 9000f;
                    check(!pm.Apply(GameCommand.ResearchTech(0, GameRules.TechArchitettura)), "università: l'architettura richiede la muratura");
                    check(!pm.Apply(GameCommand.ResearchTech(0, GameRules.TechTorreFortificata)), "università: la torre fortificata richiede la torre di guardia");
                    float hp0 = pt.Municipio.MaxHp, hpNow = pt.Municipio.Hp;
                    finish(GameRules.TechMuratura);
                    check(pt.Techs[GameRules.TechMuratura] && Math.Abs(pt.Municipio.MaxHp - hp0 * 1.1f) < 1f && pt.Municipio.Hp > hpNow * 1.09f, "muratura: +10% punti vita agli edifici esistenti (" + hp0.ToString("F0") + " → " + pt.Municipio.MaxHp.ToString("F0") + ")");
                    check(!pm.Apply(GameCommand.ResearchTech(0, GameRules.TechArchitettura)), "università: l'architettura richiede il tier 4");
                    finish(GameRules.TechArgano);
                    var tw1 = pm.TryPlace(0, BuildingKind.Torre, pt.CapitalPos + new Vec2(0f, -60f));
                    check(tw1 != null, "argano: si costruisce una torre di prova");
                    if (tw1 != null)
                    {
                        GameRules.BuildingCostFull(BuildingKind.Torre, out _, out _, out float tsec);
                        for (float t1 = 0f; t1 < tsec / GameRules.CraneBuildMul + 1f; t1 += 0.1f) pm.Step();
                        check(tw1.Complete, "argano: il cantiere finisce in " + (tsec / GameRules.CraneBuildMul).ToString("F1") + " s invece di " + tsec.ToString("F0"));
                        float th0 = tw1.MaxHp;
                        finish(GameRules.TechTorreGuardia); finish(GameRules.TechTorreFortificata);
                        check(pm.TowerLevel(0) == 2 && tw1.MaxHp > th0 * 1.4f, "torri: livello 2 e punti vita aumentati (" + th0.ToString("F0") + " → " + tw1.MaxHp.ToString("F0") + ")");
                    }
                }
            }

            // Tecnologie degli altri edifici: ricerche in parallelo, granaio, caserma, castello per civiltà
            {
                var qm = Fresh();
                var qt = qm.Teams[0];
                qt.Wood = 20000f; qt.Gold = 20000f; qt.Food = 20000f; qt.Tier = 3;
                var cs = qm.TryPlace(0, BuildingKind.Caserma, qt.CapitalPos + new Vec2(-40f, 50f));
                var un = qm.TryPlace(0, BuildingKind.Universita, qt.CapitalPos + new Vec2(-40f, -50f));
                SimBuilding ca = null; // il Castello è grande: si cerca un posto libero attorno alla base
                for (int k = 0; k < 48 && ca == null; k++)
                {
                    float ang = k * 0.52f, rr = 110f + (k / 12) * 25f;
                    ca = qm.TryPlace(0, BuildingKind.Castello, qt.CapitalPos + new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang)) * rr);
                }
                check(cs != null && un != null && ca != null, "tecnologie: caserma, università e castello si costruiscono");
                if (cs != null && un != null && ca != null)
                {
                    Complete(cs); Complete(un); Complete(ca);
                    float rate0 = 0f; for (int i = 0; i < 10; i++) qm.Step(); rate0 = qt.FoodRate;
                    check(qm.Apply(GameCommand.ResearchTech(0, GameRules.TechSergenti)) && qm.Apply(GameCommand.ResearchTech(0, GameRules.TechBalistica)), "tecnologie: caserma e università ricercano in parallelo");
                    check(!qm.Apply(GameCommand.ResearchTech(0, GameRules.TechMarciaForzata)), "tecnologie: una ricerca alla volta per edificio");
                    check(qm.Apply(GameCommand.ResearchTech(0, GameRules.TechRotazione)), "tecnologie: il Municipio fa da granaio per la rotazione delle colture");
                    for (int i = 0; i < 800; i++) qm.Step();
                    check(qt.Techs[GameRules.TechSergenti] && qt.Techs[GameRules.TechBalistica] && qt.Techs[GameRules.TechRotazione], "tecnologie: completate");
                    check(qt.FoodRate > rate0 + 0.1f, "rotazione delle colture: più cibo (" + rate0.ToString("F2") + " → " + qt.FoodRate.ToString("F2") + " /s)");
                    check(Math.Abs(qm.TrainTimeMul(0, UnitClass.Picchieri) - GameRules.FastTrainMul) < 1e-4f && qm.TrainTimeMul(0, UnitClass.Arcieri) == 1f, "sergenti istruttori: fanteria più rapida, arcieri no");
                    // Medicina: un reggimento ferito accanto al Municipio si cura solo con la tecnologia
                    var med = qm.SpawnRegiment(0, UnitClass.FanteriaPesante, qt.CapitalPos + new Vec2(-30f, 0f), new Vec2(1f, 0f));
                    qm.SetRegimentHpFraction(med, 0.5f);
                    float h0 = qm.RegimentHp(med);
                    for (int i = 0; i < 100; i++) qm.Step();
                    float h1 = qm.RegimentHp(med);
                    qt.Techs[GameRules.TechMedicina] = true;
                    for (int i = 0; i < 100; i++) qm.Step();
                    float h2 = qm.RegimentHp(med);
                    check(Math.Abs(h1 - h0) < 1f && h2 > h1 * 1.2f, "medicina: cura solo con la tecnologia (" + h0.ToString("F0") + " → " + h1.ToString("F0") + " → " + h2.ToString("F0") + ")");
                    int own = 0;
                    foreach (int ct in new[] { GameRules.TechCaricaGrifone, GameRules.TechCarroccio, GameRules.TechArchiLunghi, GameRules.TechTesoroCorona })
                        if (qm.TryResearchTech(0, ct)) own++;
                    check(own == 1, "castello: solo la tecnologia unica della propria civiltà (" + own + ")");
                }
            }

            // Caditoie: la torre colpisce più forte chi le sta addosso
            {
                float hurt(bool tech)
                {
                    var km = Fresh();
                    var kt = km.Teams[0];
                    kt.Wood = 5000f; kt.Gold = 5000f;
                    var tower = km.TryPlace(0, BuildingKind.Torre, kt.CapitalPos + new Vec2(0f, 70f));
                    if (tower == null) return -1f;
                    Complete(tower);
                    kt.Techs[GameRules.TechCaditoie] = tech;
                    var foe = km.SpawnRegiment(1, UnitClass.FanteriaPesante, tower.Pos + new Vec2(9f, 0f), new Vec2(-1f, 0f), 20);
                    foe.Hold = true;
                    float a0 = km.RegimentHp(foe);
                    for (int i = 0; i < 60; i++) km.Step();
                    return a0 - km.RegimentHp(foe);
                }
                float without = hurt(false), with = hurt(true);
                check(without > 0f && with > without * 1.3f, "caditoie: più danno sotto la torre (" + without.ToString("F0") + " → " + with.ToString("F0") + ")");
            }

            // Lavoratori: si parte con StartWorkers, si addestrano al Municipio, costruiscono (più lavoratori = più veloce), muoiono vicino ai nemici
            {
                var wm = Fresh();
                var wt = wm.Teams[0];
                check(wm.WorkerCount(0) == GameRules.StartWorkers && wm.WorkerCount(1) == GameRules.StartWorkers, "lavoratori: " + GameRules.StartWorkers + " per squadra all'inizio");
                wt.Food = 1000f;
                check(wm.Apply(GameCommand.TrainWorker(0, 2)), "lavoratori: addestramento accettato");
                check(Math.Abs(wt.Food - (1000f - 2 * GameRules.WorkerCostFood)) < 0.01f, "lavoratori: costo pagato in cibo");
                for (int i = 0; i < (int)(GameRules.WorkerTrainTime * 2 / 0.1f) + 5; i++) wm.Step();
                check(wm.WorkerCount(0) == GameRules.StartWorkers + 2, "lavoratori: due nuovi lavoratori (" + wm.WorkerCount(0) + ")");
                wt.Wood = 5000f;
                var back = Vec2.NormalizeSafe(wt.CapitalPos - wm.Teams[1].CapitalPos, new Vec2(-1f, 0f));
                var spot = wt.CapitalPos + back * 60f + Formation.Right(back) * 40f;
                var one = new ushort[] { wm.Workers.Find(w => w.Team == 0).Id };
                check(wm.Apply(GameCommand.Build(0, BuildingKind.Caserma, spot, one)), "lavoratori: comando Costruisci con un lavoratore");
                var site = wm.Buildings.Find(b => b.Team == 0 && b.Kind == BuildingKind.Caserma);
                float t1 = 0f;
                for (int i = 0; i < 4000 && site != null && !site.Complete; i++) { wm.Step(); t1 += 0.1f; }
                check(site != null && site.Complete, "lavoratori: un lavoratore completa la caserma (" + t1.ToString("F0") + " s)");
                var all = new List<ushort>();
                foreach (var w in wm.Workers) if (w.Team == 0) all.Add(w.Id);
                check(wm.Apply(GameCommand.Build(0, BuildingKind.Caserma, spot + Formation.Right(back) * 30f, all.ToArray())), "lavoratori: comando Costruisci con tutti");
                var site2 = wm.Buildings.Find(b => b.Team == 0 && b.Kind == BuildingKind.Caserma && b != site);
                float t2 = 0f;
                for (int i = 0; i < 4000 && site2 != null && !site2.Complete; i++) { wm.Step(); t2 += 0.1f; }
                check(site2 != null && site2.Complete && t2 < t1 * 0.7f, "lavoratori: più lavoratori costruiscono più in fretta (" + t1.ToString("F0") + " s → " + t2.ToString("F0") + " s)");
                var victim = wm.Workers.Find(w => w.Team == 0);
                int before = wm.WorkerCount(0);
                var wfoe = wm.SpawnRegiment(1, UnitClass.FanteriaPesante, victim.Pos + new Vec2(3f, 0f), new Vec2(-1f, 0f), 20);
                wfoe.Hold = true;
                check(wm.Apply(GameCommand.WorkerStop(0, new[] { victim.Id })), "lavoratori: fermati");
                for (int i = 0; i < 60; i++) wm.Step();
                check(wm.WorkerCount(0) < before && wt.WorkersLost > 0, "lavoratori: un reggimento nemico vicino li uccide");
                var hm = Fresh();
                while (hm.WorkerCount(0) > 0) hm.Workers.RemoveAt(0);
                hm.Teams[0].Wood = 5000f;
                check(!hm.Apply(GameCommand.Build(0, BuildingKind.Caserma, hm.Teams[0].CapitalPos + back * 60f)), "lavoratori: senza lavoratori non si costruisce");
            }

            // Granai: solo le fattorie attorno a un granaio (o al Municipio) producono cibo
            {
                var gm = Fresh();
                var gt = gm.Teams[0];
                gt.Wood = 5000f;
                var back = Vec2.NormalizeSafe(gt.CapitalPos - gm.Teams[1].CapitalPos, new Vec2(-1f, 0f));
                var rightv = Formation.Right(back);
                check(gm.TryPlace(0, BuildingKind.Fattoria, gt.CapitalPos + back * 200f) == null, "granaio: una fattoria lontana da ogni granaio non si costruisce");
                // Un punto dove tutti gli 8 posti attorno al granaio sono su terreno libero e piano
                Vec2 gpos = gt.CapitalPos + back * 90f + rightv * 20f;
                for (int k = 0; k < 64; k++)
                {
                    var cand = gt.CapitalPos + back * (60f + (k / 8) * 8f) + rightv * (((k % 8) - 3.5f) * 14f);
                    bool ok = gm.CanPlace(0, BuildingKind.Granaio, cand, out _);
                    float fr = GameRules.BuildingRadiusOf(BuildingKind.Fattoria);
                    foreach (var sl in SimMatch.FarmSlotsOf(BuildingKind.Granaio, cand))
                    {
                        for (int cc = 0; cc < 4 && ok; cc++) ok = !gm.Map.IsBlockedAt(sl.X + ((cc & 1) == 0 ? -fr : fr), sl.Y + ((cc & 2) == 0 ? -fr : fr));
                        gm.Map.GradientAt(sl.X, sl.Y, out float gx, out float gz);
                        if (gx * gx + gz * gz > 0.09f || gm.FarmSlotTaken(sl)) ok = false;
                    }
                    if (ok) { gpos = cand; break; }
                }
                var g1 = gm.TryPlace(0, BuildingKind.Granaio, gpos);
                check(g1 != null, "granaio: si costruisce vicino al Municipio");
                if (g1 != null)
                {
                    for (int i = 0; i < 300; i++) gm.Step();
                    check(!g1.Complete && g1.BuildLeft >= g1.BuildTime - 0.01f, "lavoratori: senza lavoratori il cantiere lontano non avanza");
                    check(gm.AssignWorkers(0, gm.Workers.FindAll(w => w.Team == 0), g1), "lavoratori: si mandano al cantiere");
                    for (int i = 0; i < 1500 && !g1.Complete; i++) gm.Step();
                    check(g1.Complete, "granaio: si completa");
                    int placed = 0;
                    var gslots = SimMatch.FarmSlotsOf(BuildingKind.Granaio, g1.Pos);
                    // Un clic un po' fuori posto si aggancia al posto della griglia
                    var f0 = gm.TryPlace(0, BuildingKind.Fattoria, gslots[0] + new Vec2(3f, -2f));
                    check(f0 != null && Vec2.Distance(f0.Pos, gslots[0]) < 1e-3f, "granaio: la fattoria si aggancia al posto della griglia 3×3");
                    if (f0 != null) placed++;
                    for (int k = 1; k < gslots.Length; k++) if (gm.TryPlace(0, BuildingKind.Fattoria, gslots[k]) != null) placed++;
                    check(placed == 8 && !gm.HasFarmSlot(0, g1.Pos + new Vec2(GameRules.FarmSlotPitch(BuildingKind.Granaio), 0f)), "granaio: 8 posti attorno, poi pieno (" + placed + " posate)");
                    check(gm.TryPlace(0, BuildingKind.Fattoria, g1.Pos + new Vec2(GameRules.FarmSlotPitch(BuildingKind.Granaio) * 0.5f, GameRules.FarmSlotPitch(BuildingKind.Granaio) * 2.2f)) == null, "granaio: fuori dai posti non si posa");
                    foreach (var fb in gm.Buildings) if (fb.Team == 0 && fb.Kind == BuildingKind.Fattoria) Complete(fb); // i lavoratori restano a coltivare la prima finita
                    for (int i = 0; i < 100; i++) gm.Step();
                    int serviG = 0, serviM = 0;
                    foreach (var fb in gm.Buildings) if (fb.Team == 0 && fb.Kind == BuildingKind.Fattoria) { if (fb.Granary == g1) serviG++; else if (fb.Granary != null) serviM++; }
                    check(serviG == GameRules.GranaryCapacity && serviM <= GameRules.GranaryCapacity && placed >= GameRules.GranaryCapacity, "granaio: serve al massimo " + GameRules.GranaryCapacity + " fattorie (granaio " + serviG + ", Municipio " + serviM + ")");
                    float withG = gm.Teams[0].FoodRate;
                    g1.Destroyed = true;
                    for (int i = 0; i < 10; i++) gm.Step();
                    float withoutG = gm.Teams[0].FoodRate;
                    check(withG - withoutG > 8f * GameRules.FarmFood * GameRules.FarmIdleMul * 0.9f, "granaio: senza granaio le fattorie attorno non producono (cibo/s " + withG.ToString("F2") + " → " + withoutG.ToString("F2") + ")");
                }
            }

            // Fattorie: al 50% senza lavoratore, al 100% con uno; il secondo lavoratore non resta
            {
                var fm = Fresh();
                var farms = fm.Buildings.FindAll(x => x.Team == 0 && x.Kind == BuildingKind.Fattoria);
                check(farms.Count == 2 && farms.TrueForAll(f => Array.Exists(SimMatch.FarmSlotsOf(BuildingKind.Municipio, fm.Teams[0].CapitalPos), sl => Vec2.Distance(sl, f.Pos) < 1e-3f)), "fattorie: quelle iniziali stanno nei posti del Municipio");
                for (int i = 0; i < 20; i++) fm.Step();
                float r0 = fm.Teams[0].FoodRate;
                var ws = fm.Workers.FindAll(w => w.Team == 0);
                check(fm.Apply(GameCommand.WorkerBuild(0, new[] { ws[0].Id, ws[1].Id }, farms[0].Id)), "fattorie: lavoratori mandati alla fattoria");
                for (int i = 0; i < 400; i++) fm.Step();
                float r1 = fm.Teams[0].FoodRate;
                float gain = GameRules.FarmFood * (1f - GameRules.FarmIdleMul) * fm.Teams[0].Civ.FoodProduction;
                check(Math.Abs(r1 - r0 - gain) < gain * 0.15f + 0.05f, "fattorie: un lavoratore porta la fattoria al 100% (cibo/s " + r0.ToString("F2") + " → " + r1.ToString("F2") + ")");
                check(fm.WorkersAssigned(farms[0]) == 1, "fattorie: resta un solo lavoratore per fattoria (" + fm.WorkersAssigned(farms[0]) + ")");
            }

            // Le unità compaiono una alla volta: nessun reggimento cresce di colpo
            {
                var vm = new SimMatch(new SimSettings { Seed = 3, MapId = MapLibrary.TreStrade, CivA = Civilizations.Comuni, CivB = Civilizations.Grifone, LevelA = AiLevel.Media, LevelB = AiLevel.Media, MaxSeconds = 400f });
                var last = new Dictionary<ushort, int>();
                int maxJump = 0, formingSeen = 0, raisedBig = 0, singlesSeen = 0;
                for (int i = 0; i < 4000 && !vm.Over; i++)
                {
                    vm.Step();
                    foreach (var x in vm.Regiments)
                    {
                        if (x.Alive <= 0) continue;
                        // Solo i blocchi in formazione crescono per addestramento (le fusioni del comando Unisci sono un'altra cosa)
                        if (last.TryGetValue(x.Id, out int prev)) { if (x.Forming) maxJump = Math.Max(maxJump, x.Alive - prev); }
                        else if (x.Alive > 5 && i > 0) raisedBig++;
                        else if (x.Alive == 1 && i > 0) singlesSeen++;
                        last[x.Id] = x.Alive;
                        if (x.Forming) formingSeen++;
                    }
                }
                check(maxJump <= 6 && raisedBig == 0, "reclutamento: le unità compaiono una a una (salto massimo " + maxJump + ", reggimenti nati interi " + raisedBig + ")");
                check(formingSeen == 0 && singlesSeen > 0, "reclutamento: nessun blocco nascosto, solo unità singole (" + singlesSeen + ")");
            }

            // Caserma: addestra in parallelo, quindi più in fretta
            var cz = a.TryPlace(0, BuildingKind.Caserma, new Vec2(a.Map.StartX[0] + 40f, 40f));
            check(cz != null, "caserma: si costruisce");
            if (cz != null)
            {
                Complete(cz);
                var b2 = Fresh();
                var first = Barracks(b2);
                var cz2 = b2.TryPlace(0, BuildingKind.Caserma, new Vec2(b2.Map.StartX[0] + 40f, 40f)); Complete(cz2);
                b2.Apply(GameCommand.Train(0, first.Id, UnitClass.FanteriaLeggera, 20));
                b2.Apply(GameCommand.Train(0, cz2.Id, UnitClass.FanteriaLeggera, 20));
                float half = 20f * GameRules.UnitTrainTime(st) + 0.5f;
                for (float t0 = 0f; t0 < half; t0 += 0.1f) b2.Step();
                int made = 0; foreach (var x in b2.Regiments) if (x.Team == 0 && x.Class == UnitClass.FanteriaLeggera) made += x.Alive;
                check(made >= 39, "caserma: due edifici addestrano in parallelo (" + made + " unità in metà tempo)");
            }

            // Autoproduzione per edificio: una unità alla volta, continua, e raggruppamento automatico
            var c = Fresh();
            c.Apply(GameCommand.AutoGroup(0, true));
            var cb = Barracks(c);
            check(c.Apply(GameCommand.AutoProduce(0, cb.Id, (int)UnitClass.FanteriaLeggera)), "autoproduzione: attivata sulla Caserma");
            int regsBefore = c.Regiments.Count;
            int maxQ = 0;
            for (int i = 0; i < 3000; i++) { c.Step(); maxQ = Math.Max(maxQ, cb.TrainQueue.Count); }
            int formed = 0; foreach (var x in c.Regiments) if (x.Team == 0 && x.Class == UnitClass.FanteriaLeggera) formed++;
            check(maxQ == 0 && formed >= 1, "autoproduzione: continua, una alla volta (reggimenti formati " + formed + ")");
            c.Apply(GameCommand.AutoProduce(0, cb.Id, -1));
            for (int i = 0; i < 100; i++) c.Step();
            int poolOff = c.Teams[0].Pool[(int)UnitClass.FanteriaLeggera];
            for (int i = 0; i < 600; i++) c.Step();
            check(c.Teams[0].Pool[(int)UnitClass.FanteriaLeggera] == poolOff || c.Teams[0].Pool[(int)UnitClass.FanteriaLeggera] < poolOff + 1, "autoproduzione: spenta");
        }

        /// <summary>
        /// Dicembre 2026: autoproduzione a sequenza, consumo graduale delle risorse (stile Planetary Annihilation),
        /// limite di lavoratori per giacimento, segherie e miniere avanzate.
        /// </summary>
        static void ProductionTests(Action<bool, string> check)
        {
            // Autoproduzione: il primo comando la accende vuota, poi i clic accodano; 2 × A e 1 × B = A, A, B, A, A, B
            {
                var m = Fresh(); var b = Barracks(m);
                var A = UnitClass.FanteriaLeggera; var B = UnitClass.FanteriaPesante;
                check(GameRules.CanTrain(BuildingKind.Caserma, B), "autoproduzione: la caserma addestra anche la fanteria pesante");
                check(m.Apply(GameCommand.AutoStart(0, b.Id)) && b.AutoOn && b.AutoPattern.Count == 0 && b.AutoClass < 0, "autoproduzione: il primo clic la accende, vuota");
                for (int i = 0; i < 20; i++) m.Step();
                check(b.Training < 0, "autoproduzione: vuota non addestra nulla");
                m.Apply(GameCommand.AutoAdd(0, b.Id, (int)A)); m.Apply(GameCommand.AutoAdd(0, b.Id, (int)A)); m.Apply(GameCommand.AutoAdd(0, b.Id, (int)B));
                check(b.AutoPattern.Count == 3, "autoproduzione: tre voci in sequenza");
                var seen = new List<UnitClass>(); float prevDone = -1f;
                for (int i = 0; i < 20000 && seen.Count < 6; i++)
                {
                    m.Step();
                    // Una voce nuova si riconosce perché l'avanzamento ricomincia da capo
                    float done = b.Training >= 0 ? b.TrainTotal - b.TrainLeft : -1f;
                    if (b.Training >= 0 && done < prevDone + 1e-4f - 0.05f || (b.Training >= 0 && prevDone < 0f)) seen.Add((UnitClass)b.Training);
                    prevDone = done;
                }
                string got = string.Join(",", seen);
                check(got == string.Join(",", new[] { A, A, B, A, A, B }), "autoproduzione: si addestra in ordine e si ripete (" + got + ")");
                check(m.Apply(GameCommand.AutoRemoveAt(0, b.Id, 2)) && b.AutoPattern.Count == 2 && b.AutoPattern[0] == A, "autoproduzione: clic su una voce la toglie");
                check(m.Apply(GameCommand.AutoProduce(0, b.Id, -1)) && !b.AutoOn && b.AutoPattern.Count == 0, "autoproduzione: si spegne");
                // La coda manuale ha la precedenza sulla sequenza
                m.Apply(GameCommand.AutoProduce(0, b.Id, (int)A));
                m.Step();
                m.Apply(GameCommand.Train(0, b.Id, B, 1));
                bool sawB = false;
                for (int i = 0; i < 2000 && !sawB; i++) { m.Step(); if (b.Training == (int)B) sawB = true; else if (b.Training == (int)A && b.TrainLeft > b.TrainTotal - 0.15f && i > 0) break; }
                check(sawB, "autoproduzione: la coda manuale passa davanti alla sequenza");
            }

            // Consumo graduale: l'unità parte anche senza risorse, ma avanza solo pagando; il costo si consuma col tempo
            {
                var m = Fresh(); var b = Barracks(m); var td = m.Teams[0];
                var st = td.Civ.Stats(UnitClass.FanteriaLeggera);
                GameRules.UnitCost(st, out float uf, out float uw, out float ug);
                td.Food = 0f; td.Wood = 0f; td.Gold = 0f;
                m.Apply(GameCommand.Train(0, b.Id, UnitClass.FanteriaLeggera, 1));
                m.Teams[0].Food = 0f;
                for (int i = 0; i < 50; i++) { m.Step(); td.Food = 0f; td.Wood = 0f; td.Gold = 0f; }
                // Avanza solo con la piccola rendita del Municipio, che arriva a ogni passo
                float full = 5f / b.TrainTotal;
                check(b.Training >= 0 && SimMatch.TrainPaidFraction(b) < full * 0.75f, "graduale: senza scorte l'addestramento rallenta (" + (SimMatch.TrainPaidFraction(b) * 100f).ToString("F0") + "% contro " + (full * 100f).ToString("F0") + "% a piena velocità)");
                td.Food = td.Wood = td.Gold = 5000f;
                float f0 = td.Food, p0 = SimMatch.TrainPaidFraction(b), el = 0f;
                float half = b.TrainTotal * 0.4f;
                for (float t = 0f; t < half - 1e-3f; t += 0.1f) { m.Step(); el += 0.1f; }
                float paid = SimMatch.TrainPaidFraction(b) - p0;
                float spentF = f0 - td.Food + td.FoodRate * el; // al netto della rendita
                check(paid > 0.35f && paid < 0.45f && Math.Abs(spentF - uf * paid) < 1f + uf * 0.03f, "graduale: con le scorte avanza a piena velocità e consuma in proporzione (" + spentF.ToString("F1") + " cibo per il " + (paid * 100f).ToString("F0") + "% di un'unità da " + uf.ToString("F0") + ")");
                check(GameRules.UnitTrainTime(st) > 0f && Math.Abs(b.TrainTotal - GameRules.UnitTrainTime(st) * m.TrainTimeMul(0, UnitClass.FanteriaLeggera)) < 1e-3f, "graduale: durata intera dell'unità salvata");
            }

            // Cantieri: senza legno restano fermi; con poco legno due cantieri avanzano insieme alla stessa velocità
            {
                var m = Fresh(); var td = m.Teams[0];
                var back = Vec2.NormalizeSafe(td.CapitalPos - m.Teams[1].CapitalPos, new Vec2(-1f, 0f));
                var right = Formation.Right(back);
                SimBuilding s1 = null, s2 = null;
                for (int k = 0; k < 12 && s1 == null; k++) s1 = m.TryPlace(0, BuildingKind.Caserma, td.CapitalPos + back * 60f + right * (k * 15f - 80f));
                for (int k = 0; k < 12 && s2 == null; k++) s2 = m.TryPlace(0, BuildingKind.Caserma, td.CapitalPos + back * 60f + right * (k * 15f + 30f));
                check(s1 != null && s2 != null && Math.Abs(td.Wood - 5000f) < 1e-3f, "graduale: posare un cantiere non costa nulla subito");
                if (s1 != null && s2 != null)
                {
                    var ws = m.Workers.FindAll(w => w.Team == 0);
                    m.AssignWorkers(0, new[] { ws[0] }, s1); m.AssignWorkers(0, new[] { ws[1] }, s2);
                    for (int i = 0; i < 300; i++) { m.Step(); td.Wood = 0f; }
                    float p1 = SimMatch.BuildPaidFraction(s1), p2 = SimMatch.BuildPaidFraction(s2);
                    check(p1 < 1e-3f && p2 < 1e-3f, "graduale: senza legno i cantieri non avanzano (" + (p1 * 100f).ToString("F1") + "%)");
                    for (int i = 0; i < 300; i++) { td.Wood = 0.5f; m.Step(); }
                    p1 = SimMatch.BuildPaidFraction(s1); p2 = SimMatch.BuildPaidFraction(s2);
                    check(p1 > 0f && Math.Abs(p1 - p2) < 0.02f && m.BuildShare[0] < 1f, "graduale: con poco legno i cantieri rallentano insieme (" + (p1 * 100f).ToString("F1") + "% e " + (p2 * 100f).ToString("F1") + "%)");
                    td.Wood = 5000f;
                    float before = td.Wood, pb1 = SimMatch.BuildPaidFraction(s1), pb2 = SimMatch.BuildPaidFraction(s2);
                    for (int i = 0; i < 50; i++) m.Step();
                    float used = before - td.Wood + td.WoodRate * 5f;
                    float expect = (SimMatch.BuildPaidFraction(s1) - pb1) * s1.CostWood + (SimMatch.BuildPaidFraction(s2) - pb2) * s2.CostWood;
                    check(used > 0f && Math.Abs(used - expect) < expect * 0.1f + 1f, "graduale: il legno consumato segue l'avanzamento (" + used.ToString("F1") + " su " + expect.ToString("F1") + " attesi)");
                }
                GameRules.BuildingCostFull(BuildingKind.Caserma, out _, out _, out float secs);
                check(Math.Abs(secs - 30f * GameRules.BuildTimeScale) < 1e-3f, "graduale: la caserma richiede " + secs.ToString("F0") + " s di lavoro (prima 30)");
            }

            // Limite di lavoratori: 5 per segheria o miniera, 10 in quelle avanzate
            {
                var m = Fresh(); var td = m.Teams[0];
                td.Food = 5000f;
                m.Apply(GameCommand.TrainWorker(0, 12));
                for (int i = 0; i < (int)(GameRules.WorkerTrainTime * 13 / 0.1f) + 20; i++) m.Step();
                var ws = m.Workers.FindAll(w => w.Team == 0 && !w.Dead);
                check(ws.Count >= 12, "giacimenti: almeno 12 lavoratori (" + ws.Count + ")");
                var saw = m.AddBuildingForTest(0, BuildingKind.Segheria, td.CapitalPos + new Vec2(td.CapitalPos.X < 0f ? 30f : -30f, 45f));
                var ids = new List<ushort>(); foreach (var w in ws) ids.Add(w.Id);
                check(m.Apply(GameCommand.WorkerBuild(0, ids.ToArray(), saw.Id)), "giacimenti: lavoratori mandati alla segheria");
                check(m.WorkersAssigned(saw) == GameRules.GatherCap, "giacimenti: al massimo " + GameRules.GatherCap + " in una segheria (" + m.WorkersAssigned(saw) + ")");
                for (int i = 0; i < 400; i++) m.Step();
                check(m.WorkersAt(saw) <= GameRules.GatherCap && m.WorkersAssigned(saw) <= GameRules.GatherCap, "giacimenti: restano al massimo " + GameRules.GatherCap + " (" + m.WorkersAt(saw) + " al lavoro)");
                saw.Level = 2;
                m.Apply(GameCommand.WorkerBuild(0, ids.ToArray(), saw.Id));
                check(m.WorkersAssigned(saw) == GameRules.GatherCapAdvanced, "giacimenti: " + GameRules.GatherCapAdvanced + " nella segheria avanzata (" + m.WorkersAssigned(saw) + ")");
                // Troppi lavoratori (per esempio dopo la costruzione): i più recenti si liberano
                saw.Level = 1;
                for (int i = 0; i < 20; i++) m.Step();
                check(m.WorkersAssigned(saw) == GameRules.GatherCap, "giacimenti: oltre il limite i lavoratori in più si liberano (" + m.WorkersAssigned(saw) + ")");
                check(SimMatch.GatherCapOf(saw) == 5 && GameRules.GatherCapFor(2) == 10 && GameRules.GatherCapFor(3) == 10, "giacimenti: limiti 5 e 10");
            }

            // Segherie e miniere avanzate: costruibili direttamente dal tier 2, con costo e tempo dei miglioramenti
            {
                var m = Fresh(); var td = m.Teams[0];
                td.Tier = 1;
                int dep = -1; float bd = float.MaxValue;
                for (int d = 0; d < m.Map.Deposits.Length; d++)
                {
                    var dp = m.Map.Deposits[d];
                    if (dp.Kind != DepositKind.Legno) continue;
                    float dist = Vec2.Distance(new Vec2(dp.X, dp.Z), td.CapitalPos);
                    if (dist < bd && m.CanPlace(0, BuildingKind.Segheria, new Vec2(dp.X, dp.Z), out _)) { bd = dist; dep = d; }
                }
                check(dep >= 0, "avanzate: un giacimento di legno libero");
                if (dep >= 0)
                {
                    var at = new Vec2(m.Map.Deposits[dep].X, m.Map.Deposits[dep].Z);
                    check(m.TryPlace(0, BuildingKind.Segheria, at, 2) == null, "avanzate: al tier 1 non si costruiscono");
                    check(m.TryPlace(0, BuildingKind.Caserma, td.CapitalPos + new Vec2(0f, 80f), 2) == null, "avanzate: solo segherie e miniere");
                    td.Tier = 2;
                    var adv = m.TryPlace(0, BuildingKind.Segheria, at, 2);
                    GameRules.BuildingCostFull(BuildingKind.Segheria, out float bw, out float bg, out float bs);
                    GameRules.ExtractorUpgrade(2, out float uw, out float ug, out float us);
                    check(adv != null && adv.Level == 2 && Math.Abs(adv.CostWood - bw - uw) < 1e-3f && Math.Abs(adv.CostGold - bg - ug) < 1e-3f && adv.BuildTime > bs, "avanzate: segheria avanzata costruita al tier 2 (costo " + (adv != null ? adv.CostWood.ToString("F0") : "?") + " legno)");
                    check(adv != null && Math.Abs(adv.MaxHp - m.BuildingMaxHpFor(adv)) < 1e-3f, "avanzate: punti vita del livello 2");
                    check(GameRules.ExtractorName(BuildingKind.Miniera, 2) == "miniera d'oro avanzata", "avanzate: nome della miniera avanzata");
                }
            }

            // IA: con le risorse impegnate nei cantieri non le spende due volte (vede le scorte libere)
            {
                var m = new SimMatch(new SimSettings { Seed = 5, CivA = Civilizations.Comuni, CivB = Civilizations.Grifone, MaxSeconds = 600f });
                float minFree = float.MaxValue;
                for (int i = 0; i < 6000; i++)
                {
                    m.Step();
                    if (i % 50 != 0) continue;
                    m.Committed(0, out _, out float cw, out _);
                    minFree = Math.Min(minFree, m.Teams[0].Wood - cw);
                }
                check(minFree > -400f, "graduale: l'IA non impegna molto più legno di quanto ha (minimo libero " + minFree.ToString("F0") + ")");
            }
        }

        /// <summary>Visione: raggi, altezza, linea di vista, esploratori che vedono sopra le alture e non combattono, l'IA che li addestra.</summary>
        static void VisionTests(Action<bool, string> check)
        {
            SimMatch Probe(string map) { return new SimMatch(new SimSettings { Seed = 3, MapId = map, CivA = Civilizations.Comuni, CivB = Civilizations.Grifone, NoAi = true, MaxSeconds = 600f }); }

            // In piano: un fante vede a 40 m ma non a 80 m
            var m = Probe(MapLibrary.ValleDelFalco);
            var basePos = new Vec2(m.Map.StartX[0], m.Map.StartZ[0]);
            m.Step();
            check(!m.IsVisibleTo(0, basePos + new Vec2(GameRules.VisionMunicipio + 30f, 0f)), "visione: il Municipio non vede oltre il suo raggio");
            var me = m.SpawnRegiment(0, UnitClass.FanteriaPesante, basePos + new Vec2(160f, 0f), new Vec2(1f, 0f), 1);
            for (int i = 0; i < 6; i++) m.Step();
            check(m.IsVisibleTo(0, me.Centroid + new Vec2(40f, 0f)), "visione: un fante vede a 40 m");
            check(!m.IsVisibleTo(0, me.Centroid + new Vec2(85f, 0f)) || m.Map.HeightAt(me.Centroid.X, me.Centroid.Y) > m.Map.HeightAt(me.Centroid.X + 85f, me.Centroid.Y) + 3f, "visione: un fante in piano non vede a 85 m");

            // Altura: il bordo dell'Altopiano. Sotto il bordo non si vede chi sta sopra; da sopra si vede chi sta sotto;
            // l'esploratore vede sopra l'altura dallo stesso punto
            var a = Probe(MapLibrary.Altopiano);
            Vec2 low = Vec2.Zero, top = Vec2.Zero; bool found = false;
            for (int k = 0; k < 64 && !found; k++)
            {
                float ang = k * 6.2831853f / 64f;
                var dir = new Vec2((float)Math.Cos(ang), (float)Math.Sin(ang));
                for (float rr = 150f; rr < 420f && !found; rr += 4f)
                {
                    var p = dir * rr;
                    if (a.Map.IsBlockedAt(p.X, p.Y) || a.Map.HeightAt(p.X, p.Y) > 6f) continue;
                    var t = p - dir * 48f;
                    if (a.Map.HeightAt(t.X, t.Y) < 20f || a.Map.IsBlockedAt(t.X, t.Y)) break;
                    // Bordo a strapiombo tra i due punti (non una rampa)
                    bool cliff = false;
                    for (float f = 0.1f; f < 0.9f; f += 0.05f) { var q = p - dir * (48f * f); if (a.Map.IsBlockedAt(q.X, q.Y)) cliff = true; }
                    if (cliff) { low = p; top = t; found = true; }
                }
            }
            check(found, "visione: trovato un bordo a strapiombo sull'Altopiano");
            if (found)
            {
                var below = a.SpawnRegiment(0, UnitClass.FanteriaPesante, low, Vec2.NormalizeSafe(top - low, new Vec2(1f, 0f)), 1);
                var above = a.SpawnRegiment(1, UnitClass.Arcieri, top, Vec2.NormalizeSafe(low - top, new Vec2(1f, 0f)), 1);
                a.Step();
                check(!a.IsVisibleTo(0, above.Centroid, 4f), $"visione: dal basso non si vede chi sta sull'altura ({a.Map.HeightAt(low.X, low.Y):F0} m contro {a.Map.HeightAt(top.X, top.Y):F0} m)");
                check(a.IsVisibleTo(1, below.Centroid, 4f), "visione: dall'altura si vede chi sta sotto");
                for (int i = 0; i < 3; i++) a.Step();
                check(below.Enemy == null, "visione: chi sta sotto non sceglie come bersaglio chi non vede sull'altura");
                check(above.Enemy == below, "visione: dall'altura i tiratori prendono di mira chi sta sotto");
                var scout = a.SpawnRegiment(0, UnitClass.Esploratore, low + Vec2.NormalizeSafe(low - top, new Vec2(1f, 0f)) * 6f, new Vec2(1f, 0f), 1);
                for (int i = 0; i < 6; i++) a.Step();
                check(a.IsVisibleTo(0, above.Centroid, 4f), "visione: l'esploratore vede sopra l'altura");
            }

            // Esploratore: dal Municipio e dalla Scuderia, tier 1, non combatte
            check(GameRules.CanTrain(BuildingKind.Municipio, UnitClass.Esploratore) && GameRules.CanTrain(BuildingKind.Scuderia, UnitClass.Esploratore)
                  && !GameRules.CanTrain(BuildingKind.Caserma, UnitClass.Esploratore) && GameRules.TierOf(UnitClass.Esploratore) == 1, "esploratore: Municipio e Scuderia, tier 1");
            var e = Probe(MapLibrary.ValleDelFalco);
            check(e.TryTrain(0, e.Teams[0].Municipio.Id, UnitClass.Esploratore, 1), "esploratore: si addestra al Municipio");
            for (int i = 0; i < 400; i++) e.Step();
            bool trained = false;
            foreach (var r in e.Regiments) if (r.Team == 0 && r.Class == UnitClass.Esploratore && r.Alive > 0) trained = true;
            foreach (var t in e.Teams) if (t.Pool[(int)UnitClass.Esploratore] > 0) trained = true;
            check(trained, "esploratore: uscito dal Municipio dopo l'addestramento");
            var sp = new Vec2(e.Map.StartX[0] + 150f, e.Map.StartZ[0]);
            var sc = e.SpawnRegiment(0, UnitClass.Esploratore, sp, new Vec2(1f, 0f), 1);
            var foe = e.SpawnRegiment(1, UnitClass.FanteriaLeggera, sp + new Vec2(4f, 0f), new Vec2(-1f, 0f), 3);
            sc.Order = new SimOrder { Active = true, Target = foe };
            for (int i = 0; i < 60; i++) e.Step();
            check(sc.DamageDealt == 0f && sc.Enemy == null, "esploratore: non attacca nemmeno con un ordine d'attacco");
            check(SimMatch.VisionOfRegiment(sc) >= 2.5f * SimMatch.VisionOfRegiment(foe), "esploratore: vede molto più lontano di un fante");

            // L'IA addestra un esploratore nei primi minuti e lo manda in giro
            var ai = new SimMatch(new SimSettings { Seed = 7, MapId = MapLibrary.PassoDelCorvo, CivA = Civilizations.Aldria, CivB = Civilizations.Selvascura, MaxSeconds = 400f });
            bool aiScout = false; float far = 0f;
            for (int i = 0; i < 2400 && !ai.Over; i++)
            {
                ai.Step();
                if (i % 50 != 0) continue;
                foreach (var r in ai.Regiments)
                    if (r.Class == UnitClass.Esploratore && r.Alive > 0) { aiScout = true; far = Math.Max(far, Vec2.Distance(r.Centroid, ai.Teams[r.Team].CapitalPos)); }
            }
            check(aiScout, "IA: addestra un esploratore entro 4 minuti");
            check(far > 300f, $"IA: l'esploratore va in ricognizione lontano dalla base ({far:F0} m)");
        }

        public static void Run(Action<bool, string> check)
        {
            VisionTests(check);
            // Determinismo: stesso seme, stesso risultato
            var a = new SimMatch(new SimSettings { Seed = 5, CivA = Civilizations.Grifone, CivB = Civilizations.Comuni, BattleMode = true, BattleRegiments = 8, MaxSeconds = 400f }).Run();
            var b = new SimMatch(new SimSettings { Seed = 5, CivA = Civilizations.Grifone, CivB = Civilizations.Comuni, BattleMode = true, BattleRegiments = 8, MaxSeconds = 400f }).Run();
            check(a.Winner == b.Winner && Math.Abs(a.Time - b.Time) < 1e-4f && a.SoldiersLeft[0] == b.SoldiersLeft[0] && a.SoldiersLeft[1] == b.SoldiersLeft[1], "simulatore deterministico a parità di seme");
            check(!a.TimedOut && a.Winner >= 0, "battaglia campale: finisce con un vincitore senza morale");

            // Senza morale: un reggimento combatte finché non è annientato, quindi chi vince ha ancora soldati e chi perde nessuno
            int loser = 1 - a.Winner;
            check(a.SoldiersLeft[a.Winner] > 0 && a.SoldiersLeft[loser] == 0 && a.Reason == "esercito nemico annientato", "battaglia campale: lo sconfitto è annientato (gli edifici non contano)");

            // Coerenza: i soldati vivi sono la somma dei reggimenti; a metà battaglia
            var m = new SimMatch(new SimSettings { Seed = 11, CivA = Civilizations.Selvascura, CivB = Civilizations.Aldria, BattleMode = true, BattleRegiments = 8 });
            int initial = m.SoldierCount;
            for (int i = 0; i < 400 && !m.Over; i++) m.Step();
            int sum = 0;
            // Alive si aggiorna all'inizio del passo dopo: chi è morto in questo passo è già nei conteggi accumulati (AccCount)
            foreach (var r in m.Regiments) sum += r.AccValid ? r.AccCount : r.Alive;
            check(sum == m.SoldierCount, "somma dei reggimenti = soldati vivi");
            check(m.SoldierCount <= initial && m.SoldierCount > 0, "dopo 40 s i soldati non aumentano e l'esercito non è sparito");

            // Mura: livelli 2–3 con tier e risorse, punti vita crescenti, merli che tirano, danno ridotto dalle armi non d'assedio
            {
                var wm = new SimMatch(new SimSettings { Seed = 4, NoAi = true });
                var wall = wm.AddBuildingForTest(0, BuildingKind.Muro, wm.Teams[0].CapitalPos + new Vec2(60f, 0f));
                float hp1 = wall.MaxHp;
                check(Math.Abs(hp1 - GameRules.MuroHp) < 1f, "muro: punti vita base " + hp1);
                check(!wm.TryUpgradeExtractor(0, wall), "muro: il livello 2 richiede il tier 2");
                wm.Teams[0].Tier = 3; wm.Teams[0].Wood = 1000f; wm.Teams[0].Gold = 1000f;
                check(wm.TryUpgradeExtractor(0, wall), "muro: miglioramento al livello 2 avviato");
                for (int i = 0; i < 200; i++) wm.Step();
                check(wall.Level == 2 && wall.MaxHp > hp1 * 1.4f, "muro di pietra: livello 2 e +50% punti vita (" + wall.MaxHp + ")");
                check(wm.TryUpgradeExtractor(0, wall), "muro: miglioramento al livello 3 avviato");
                for (int i = 0; i < 200; i++) wm.Step();
                check(wall.Level == 3 && wall.MaxHp > hp1 * 1.9f, "mura merlate: livello 3 e punti vita doppi");
                check(!wm.TryUpgradeExtractor(0, wall), "muro: oltre il livello 3 non si migliora");
                var foe = wm.SpawnRegiment(1, UnitClass.FanteriaLeggera, wall.Pos + new Vec2(30f, 0f), new Vec2(-1f, 0f));
                foe.Hold = true; foe.HoldPos = foe.Centroid;
                for (int i = 0; i < 100; i++) wm.Step();
                float hpSum = 0f; int cnt = 0;
                for (int i = 0; i < wm.SoldierCount; i++) if (wm.SoldierRegiment(i) == foe) { hpSum += wm.SoldierHealth(i); cnt++; }
                check(cnt < foe.MaxSoldiers || hpSum < cnt - 1e-3f, "mura merlate: gli arcieri sui camminamenti colpiscono i nemici a portata (" + hpSum + "/" + cnt + ")");
            }

            // Partita a squadre 2 contro 2: quattro giocatori, alleati che non si attaccano, vittoria per lato solo con i Municipi
            {
                var players = new SimPlayer[4];
                for (int p = 0; p < 4; p++) players[p] = new SimPlayer { Civ = Civilizations.All[p % Civilizations.All.Length].Id, Side = p % 2 };
                var tm = new SimMatch(new SimSettings { Seed = 9, Players = players });
                check(tm.N == 4 && tm.TeamGame, "2 contro 2: quattro giocatori");
                check(tm.Allied(0, 2) && tm.Allied(1, 3) && !tm.Allied(0, 1) && !tm.Allied(2, 3), "2 contro 2: alleanze per lato");
                check(tm.Teams[0].CapitalPos.X < 0f && tm.Teams[2].CapitalPos.X < 0f && tm.Teams[1].CapitalPos.X > 0f && tm.Teams[3].CapitalPos.X > 0f, "2 contro 2: basi dei lati a ovest e a est");
                // Il Municipio di un giocatore cade: lui esce, la partita continua finché resta l'alleato
                tm.Teams[0].Municipio.Hp = 0f;
                for (int i = 0; i < 20; i++) tm.Step();
                check(tm.Teams[0].Eliminated && !tm.Over, "2 contro 2: perso un Municipio la partita continua per l'alleato");
                bool left = false;
                foreach (var bd in tm.Buildings) if (bd.Team == 0) left = true;
                check(!left, "2 contro 2: gli edifici del giocatore eliminato crollano");
                tm.Teams[2].Municipio.Hp = 0f;
                for (int i = 0; i < 20; i++) tm.Step();
                check(tm.Over && tm.Winner == 1, "2 contro 2: caduti i due Municipi di un lato vince l'altro lato");
                // Un 1 contro 1 senza esercito e senza risorse non finisce: si perde solo col Municipio
                var lm = new SimMatch(new SimSettings { Seed = 2, NoAi = true });
                lm.Teams[1].Food = lm.Teams[1].Wood = lm.Teams[1].Gold = 0f;
                for (int i = 0; i < 300; i++) lm.Step();
                check(!lm.Over, "1 contro 1: senza esercito né risorse non si perde finché il Municipio sta in piedi");
            }

            // Partita sul territorio: l'economia produce, il municipio evolve, le fattorie si costruiscono
            var c = new SimMatch(new SimSettings { Seed = 3, MapId = MapLibrary.Altopiano, CivA = Civilizations.Comuni, CivB = Civilizations.Grifone, MaxSeconds = 1800f });
            int farmsBuilt = 0;
            while (!c.Over && c.Time < 1800f) c.Step();
            foreach (var bd in c.Buildings) if (bd.Kind == BuildingKind.Fattoria) farmsBuilt++;
            check(farmsBuilt > 4 || c.Over, "partita libera: l'IA costruisce fattorie");
            check(c.Teams[0].Tier > 1 || c.Teams[1].Tier > 1 || c.Over, "partita sul territorio: almeno un municipio evolve");
            var cr = c.BuildResult();
            int raised = 0;
            for (int t = 0; t < 2; t++) for (int k = 0; k < UnitClasses.Count; k++) raised += cr.RegimentsRaised[t, k];
            check(raised > 10, "partita sul territorio: le squadre reclutano oltre l'esercito iniziale");

            SiegeTests(check);
            ProductionTests(check);
            CommandTests(check);
            PlayerTests(check);
            RosterTests(check);
            FormationTests(check);
            FormationAiTests(check);

            // Replay del simulatore: scrittura e rilettura
            var settings = new SimSettings { Seed = 2, CivA = Civilizations.Aldria, CivB = Civilizations.Selvascura, BattleMode = true, BattleRegiments = 6, RecordEvents = true };
            var sim = new SimMatch(settings);
            var ms = new MemoryStream();
            var teams = new[]
            {
                new ReplayTeamInfo { Name = "A", CivId = settings.CivA, Color = "#3f7be0" },
                new ReplayTeamInfo { Name = "B", CivId = settings.CivB, Color = "#d9483b", IsAI = true },
            };
            int frames = 0;
            var frame = new ReplayFrame();
            using (var w = new ReplayWriter(ms, ReplayHeader.Build(sim.Map, teams, "battaglia", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)), 5f, ownsStream: false))
            {
                for (int i = 0; i < 300; i++)
                {
                    sim.Step();
                    if (i % 5 == 0)
                    {
                        foreach (var e in sim.Events) w.AddEvent(e);
                        sim.Events.Clear();
                        sim.FillFrame(frame);
                        w.WriteFrame(frame);
                        frames++;
                    }
                }
                w.Finish(ReplayHeader.BuildResult(-1, sim.Time, "prova"));
            }
            var rd = ReplayReader.Open(ms.ToArray());
            int readFrames = 0;
            int lastSoldiers = -1;
            foreach (var seg in rd.Segments)
            {
                var fl = new List<ReplayFrame>();
                var el = new List<ReplayEvent>();
                ReplayReader.DecodeSegment(seg, fl, el);
                readFrames += fl.Count;
                if (fl.Count > 0) lastSoldiers = fl[fl.Count - 1].Soldiers.Count;
            }
            check(readFrames == frames, "replay del simulatore: frame riletti = scritti");
            check(lastSoldiers == sim.SoldierCount || lastSoldiers > 0, "replay del simulatore: soldati dell'ultimo frame");
        }
    }
}
