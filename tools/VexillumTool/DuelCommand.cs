using System;
using System.Collections.Generic;
using System.Globalization;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace VexillumTool
{
    /// <summary>Scontri campali isolati fra classi (civiltà neutra): durata e superstiti, per tarare scala e danni.</summary>
    static class DuelCommand
    {
        public static int Run(string[] args)
        {
            int k = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 3;
            var pairs = new[]
            {
                (UnitClass.FanteriaPesante, UnitClass.FanteriaPesante), (UnitClass.FanteriaPesante, UnitClass.FanteriaLeggera),
                (UnitClass.FanteriaPesante, UnitClass.CavalleriaPesante), (UnitClass.Picchieri, UnitClass.CavalleriaPesante),
                (UnitClass.Arcieri, UnitClass.FanteriaPesante), (UnitClass.Balestrieri, UnitClass.FanteriaPesante),
                (UnitClass.ArcieriACavallo, UnitClass.FanteriaPesante), (UnitClass.CavalleriaLeggera, UnitClass.Arcieri),
                (UnitClass.Mangano, UnitClass.FanteriaPesante), (UnitClass.Balista, UnitClass.Ariete),
            };
            Console.WriteLine($"{"A",-18} {"B",-18} {"durata",7} {"vince",6} {"resta A",8} {"resta B",8}");
            foreach (var (ca, cb) in pairs)
            {
                var m = new SimMatch(new SimSettings { Seed = 7, CivA = Civilizations.Aldria, CivB = Civilizations.Aldria, MaxSeconds = 900f, NoAi = true });
                var c = new Vec2(m.Map.StartX[0] + 220f, m.Map.StartZ[0] + 40f);
                var ra = new List<SimRegiment>(); var rb = new List<SimRegiment>();
                for (int i = 0; i < k; i++)
                {
                    float y = (i - (k - 1) * 0.5f) * 45f;
                    ra.Add(m.SpawnRegiment(0, ca, c + new Vec2(-70f, y), new Vec2(1f, 0f)));
                    rb.Add(m.SpawnRegiment(1, cb, c + new Vec2(70f, y), new Vec2(-1f, 0f)));
                }
                float a0 = 0f, b0 = 0f;
                foreach (var r in ra) a0 += r.Alive * r.St.Health;
                foreach (var r in rb) b0 += r.Alive * r.St.Health;
                for (int i = 0; i < k; i++)
                {
                    m.Apply(GameCommand.Attack(0, new[] { (ushort)ra[i].Id }, (ushort)rb[i].Id));
                    m.Apply(GameCommand.Attack(1, new[] { (ushort)rb[i].Id }, (ushort)ra[i].Id));
                }
                float t = 0f, fa = 1f, fb = 1f;
                for (; t < 300f; t += 0.1f)
                {
                    m.Step();
                    if (((int)(t * 10f)) % 20 == 0)
                    {
                        // ordini rinnovati: ciascuno attacca il reggimento nemico vivo più vicino
                        foreach (var (own, foe, team) in new[] { (ra, rb, 0), (rb, ra, 1) })
                            foreach (var r in own)
                            {
                                if (r.Alive <= 0) continue;
                                SimRegiment best = null; float bd = float.MaxValue;
                                foreach (var e in foe) if (e.Alive > 0) { float d = Vec2.Distance(e.Centroid, r.Centroid); if (d < bd) { bd = d; best = e; } }
                                if (best != null && (r.Order.Active == false || r.Order.Target != best)) m.Apply(GameCommand.Attack(team, new[] { (ushort)r.Id }, (ushort)best.Id));
                            }
                    }
                    float ha = 0f, hb = 0f;
                    foreach (var r in m.Regiments) { float h = r.Alive * r.St.Health; if (r.Team == 0) ha += h; else hb += h; }
                    fa = Math.Max(0f, ha / a0); fb = Math.Max(0f, hb / b0);
                    if (fa < 0.1f || fb < 0.1f) break;
                }
                string win = fa > fb ? "A" : "B";
                Console.WriteLine($"{ca,-18} {cb,-18} {t,6:F0}s {win,6} {fa,8:P0} {fb,8:P0}");
            }
            return 0;
        }
        /// <summary>
        /// Traccia di una battaglia campale: ogni 10 s, per squadra, soldati vivi per archetipo e distanza media dal centro.
        /// Uso: battletrace civA civB [seed] [--same-mix] [--map id]
        /// </summary>
        public static int Trace(string[] args)
        {
            string a = args.Length > 1 ? args[1] : Civilizations.Grifone, b = args.Length > 2 ? args[2] : Civilizations.Comuni;
            int seed = args.Length > 3 && !args[3].StartsWith("--") ? int.Parse(args[3], CultureInfo.InvariantCulture) : 1;
            bool same = Array.IndexOf(args, "--same-mix") >= 0;
            int mi = Array.IndexOf(args, "--map");
            string map = mi >= 0 && mi + 1 < args.Length ? args[mi + 1] : MapLibrary.ValleDelFalco;
            int ri = Array.IndexOf(args, "--regs");
            int regs = ri >= 0 && ri + 1 < args.Length ? int.Parse(args[ri + 1], CultureInfo.InvariantCulture) : 24;
            var m = new SimMatch(new SimSettings { Seed = seed, MapId = map, CivA = a, CivB = b, BattleMode = true, BattleRegiments = regs, BattleSameMix = same, MaxSeconds = 900f });
            var arch = new[] { UnitClass.FanteriaPesante, UnitClass.Picchieri, UnitClass.Arcieri, UnitClass.CavalleriaPesante };
            Console.WriteLine($"costo: {m.BattleArmyCost(0):F0} contro {m.BattleArmyCost(1):F0}");
            Console.WriteLine("  t    | " + a + " (fant pic arc cav | vita)  ||  " + b);
            for (int step = 0; !m.Over && m.Time < 900f; step++)
            {
                if (step % 100 == 0)
                {
                    var line = new System.Text.StringBuilder();
                    line.Append($"{m.Time,5:F0}s |");
                    for (int t = 0; t < 2; t++)
                    {
                        float hp = 0f;
                        foreach (var ac in arch)
                        {
                            int n = 0;
                            foreach (var r in m.Regiments) if (r.Team == t && r.Alive > 0 && (r.Archetype == ac)) n += r.Alive;
                            line.Append($" {n,4}");
                        }
                        foreach (var r in m.Regiments) if (r.Team == t && r.Alive > 0) hp += r.Alive * r.St.Health;
                        line.Append($" | {hp,7:F0}  ||");
                    }
                    Console.WriteLine(line.ToString());
                }
                m.Step();
            }
            if (Array.IndexOf(args, "--dump") >= 0)
                foreach (var r in m.Regiments)
                    if (r.Alive > 0)
                        Console.WriteLine($"  sq{r.Team} {r.Class,-18} vivi {r.Alive,3} pos ({r.Centroid.X,6:F0},{r.Centroid.Y,6:F0}) modo {r.Mode,-14} ordine {(r.Order.Active ? "sì" : "no")} dest ({r.Order.Destination.X,5:F0},{r.Order.Destination.Y,5:F0}) bersaglio {(r.Order.Target != null ? r.Order.Target.Id + "/" + r.Order.Target.Alive : "-")} nemico {(r.Enemy != null ? r.Enemy.Id.ToString() : "-")} d {r.EnemyDistance,6:F0} id {r.Id} anc ({r.Anchor.X:F0},{r.Anchor.Y:F0}) path {(r.Path == null ? "-" : r.PathIndex + "/" + r.Path.Count + (r.PathIndex < r.Path.Count ? $" wp ({r.Path[r.PathIndex].X:F0},{r.Path[r.PathIndex].Y:F0})" : ""))} bloccata {m.Map.IsBlockedAt(r.Order.Destination.X, r.Order.Destination.Y)} ancora-bloccata {m.Map.IsBlockedAt(r.Anchor.X, r.Anchor.Y)} lag {Vec2.Distance(r.Anchor, r.Centroid):F0}");
            if (Array.IndexOf(args, "--soldiers") >= 0)
                for (int i = 0; i < m.SoldierCount; i++)
                    Console.WriteLine($"    sold sq{m.SoldierRegiment(i).Team} reg {m.SoldierRegiment(i).Id} ({m.SoldierX(i):F1},{m.SoldierZ(i):F1}) h {m.Map.HeightAt(m.SoldierX(i), m.SoldierZ(i)):F1} blocc {m.Map.IsBlockedAt(m.SoldierX(i), m.SoldierZ(i))}");
            Console.WriteLine($"fine a {m.Time:F0}s: vince {(m.Winner < 0 ? "nessuno" : m.Teams[m.Winner].Civ.Id)} ({m.EndReason})");
            return 0;
        }
        /// <summary>
        /// Giocatore umano fermo (squadra 0 senza ordini) contro l'IA di ogni livello: quando arriva il primo danno a un suo edificio
        /// e quando cade il Municipio. Uso: idlecheck [semi]
        /// </summary>
        public static int IdleCheck(string[] args)
        {
            int seeds = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 2;
            Console.WriteLine($"{"livello",-10} {"primo danno (mediana, min)",28} {"Municipio caduto (mediana, min)",33}");
            foreach (var lvl in new[] { AiLevel.Facile, AiLevel.Media, AiLevel.Difficile })
            {
                var hits = new List<float>(); var falls = new List<float>();
                foreach (var map in MapLibrary.All)
                    foreach (var civ in Civilizations.All)
                        for (int sd = 0; sd < seeds; sd++)
                        {
                            var m = new SimMatch(new SimSettings { Seed = 100 + sd, MapId = map.Id, CivA = Civilizations.Aldria, CivB = civ.Id, HumanA = true, LevelB = lvl, MaxSeconds = 2400f });
                            float hit = -1f;
                            var hp = new Dictionary<SimBuilding, float>();
                            foreach (var b in m.Buildings) if (b.Team == 0) hp[b] = b.Hp;
                            while (!m.Over && m.Time < 2400f)
                            {
                                m.Step();
                                if (hit < 0f && (m.StepCount % 10) == 0)
                                    foreach (var b in m.Buildings)
                                        if (b.Team == 0 && hp.TryGetValue(b, out float h0) && (b.Hp < h0 - 1f || b.Destroyed)) { hit = m.Time; break; }
                            }
                            hits.Add(hit < 0f ? 9999f : hit);
                            falls.Add(m.Over && m.Winner == 1 ? m.Time : 9999f);
                        }
                hits.Sort(); falls.Sort();
                string F(List<float> v) => v[v.Count / 2] >= 9999f ? "oltre 40" : $"{v[v.Count / 2] / 60f:F1} (min {v[0] / 60f:F1})";
                Console.WriteLine($"{lvl,-10} {F(hits),28} {F(falls),33}");
            }
            return 0;
        }
    }
}
