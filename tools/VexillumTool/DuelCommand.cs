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
    }
}
