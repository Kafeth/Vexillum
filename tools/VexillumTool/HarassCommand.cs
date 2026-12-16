using System;
using System.Collections.Generic;
using System.Globalization;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace VexillumTool
{
    /// <summary>
    /// Incursioni isolate (civiltà neutra, IA spenta): quanto danno fa una sola unità di una classe
    /// passando fra i lavoratori nemici, e quanto ci mette ad abbattere un edificio comune e a scalfire il Municipio.
    /// Uso: harass [civ]
    /// </summary>
    static class HarassCommand
    {
        public static int Run(string[] args)
        {
            if (Array.IndexOf(args, "--match") >= 0) return Matches();
            string civ = args.Length > 1 ? args[1] : Civilizations.Aldria;
            var classes = new[] { UnitClass.Esploratore, UnitClass.CavalleriaLeggera, UnitClass.CavalleriaPesante, UnitClass.ArcieriACavallo, UnitClass.FanteriaLeggera, UnitClass.FanteriaPesante };
            Console.WriteLine($"{"classe",-18} {"uccisi/60 s",13} {"primo",8} {"caserma: s per abbatterla (1 unità)",36} {"Municipio % in 60 s",20} {"costo",8}");
            foreach (var cls in classes)
            {
                // 1) Passaggio fra i lavoratori: l'unità va avanti e indietro attraverso il gruppo di lavoratori nemici
                var m = new SimMatch(new SimSettings { Seed = 3, CivA = civ, CivB = civ, MaxSeconds = 900f, NoAi = true });
                var home = new Vec2(m.Map.StartX[1], m.Map.StartZ[1]);
                Vec2 wc = Vec2.Zero; int wn = 0;
                foreach (var w in m.Workers) if (w.Team == 1) { wc += w.Pos; wn++; }
                wc = wc * (1f / Math.Max(1, wn));
                var dir = Vec2.NormalizeSafe(wc - home, new Vec2(1f, 0f));
                var a = wc + new Vec2(-dir.Y, dir.X) * 40f; var b = wc - new Vec2(-dir.Y, dir.X) * 40f;
                var r = m.SpawnRegiment(0, cls, a, dir, 1);
                int w0 = 0; foreach (var w in m.Workers) if (w.Team == 1) w0++;
                bool toB = true; float first = -1f;
                m.Apply(GameCommand.Move(0, new[] { (ushort)r.Id }, b));
                for (float t = 0f; t < 60f; t += 0.1f)
                {
                    m.Step();
                    var tgt = toB ? b : a;
                    if (first < 0f) { int wn2 = 0; foreach (var w in m.Workers) if (w.Team == 1) wn2++; if (wn2 < w0) first = t; }
                    if (Vec2.Distance(r.Centroid, tgt) < 6f) { toB = !toB; m.Apply(GameCommand.Move(0, new[] { (ushort)r.Id }, toB ? b : a)); }
                }
                int w1 = 0; foreach (var w in m.Workers) if (w.Team == 1) w1++;

                // 2) Edificio comune (caserma) e Municipio: attacco diretto di una sola unità
                float killT = Building(civ, cls, BuildingKind.Caserma, 600f, out _);
                Building(civ, cls, BuildingKind.Municipio, 60f, out float munFrac);
                GameRules.UnitCost(Civilizations.Get(civ).Stats(cls), out float f, out float wd, out float g);
                Console.WriteLine($"{cls,-18} {w0 - w1,13} {(first < 0 ? "-" : first.ToString("0") + " s"),8} {(killT < 0 ? ">600" : killT.ToString("0")),36} {munFrac * 100f,19:F1}% {f + wd + g,8:F0}");
            }
            return 0;
        }

        /// <summary>Partite IA contro IA (Difficile): danno totale fatto da ogni classe, per controllare che gli esploratori non ne facciano.</summary>
        static int Matches()
        {
            var tot = new float[UnitClasses.Count];
            for (int g = 0; g < 3; g++)
            {
                var civs = Civilizations.All;
                var m = new SimMatch(new SimSettings { Seed = 40 + g, CivA = civs[g % 4].Id, CivB = civs[(g + 1) % 4].Id, MaxSeconds = 1500f, LevelA = AiLevel.Difficile, LevelB = AiLevel.Difficile });
                var res = m.Run();
                Console.WriteLine($"partita {g}: lavoratori persi {m.Teams[0].WorkersLost} + {m.Teams[1].WorkersLost}, durata {m.Time:F0} s");
                for (int t = 0; t < 2; t++) for (int c = 0; c < UnitClasses.Count; c++) tot[c] += res.Damage[t, c];
            }
            for (int c = 0; c < UnitClasses.Count; c++) Console.WriteLine($"{(UnitClass)c,-18} {tot[c],12:F0}");
            return 0;
        }

        static float Building(string civ, UnitClass cls, BuildingKind kind, float maxT, out float lostFrac)
        {
            var m = new SimMatch(new SimSettings { Seed = 3, CivA = civ, CivB = civ, MaxSeconds = 900f, NoAi = true });
            var home = new Vec2(m.Map.StartX[1], m.Map.StartZ[1]);
            SimBuilding target = null;
            if (kind == BuildingKind.Municipio) { foreach (var bb in m.Buildings) if (bb.Team == 1 && bb.Kind == kind) target = bb; }
            else target = m.AddBuildingForTest(1, kind, home + new Vec2(0f, -90f));
            // via i lavoratori: contano solo i colpi all'edificio
            foreach (var w in m.Workers) if (w.Team == 1) w.Dead = true;
            m.Workers.RemoveAll(x => x.Dead);
            var r = m.SpawnRegiment(0, cls, target.Pos + new Vec2(target.Radius + 20f, 0f), new Vec2(-1f, 0f), 1);
            float hp0 = target.Hp;
            m.Apply(GameCommand.AttackBuilding(0, new[] { (ushort)r.Id }, target.Id));
            float t = 0f;
            for (; t < maxT; t += 0.1f)
            {
                m.Step();
                if (target.Destroyed || target.Hp <= 0f) { lostFrac = 1f; return t; }
            }
            lostFrac = (hp0 - target.Hp) / target.MaxHp;
            return -1f;
        }
    }
}
