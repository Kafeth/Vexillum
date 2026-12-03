using System;
using System.Collections.Generic;
using System.IO;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace VexillumTool
{
    /// <summary>
    /// Battaglia simulata in modo semplificato, solo per produrre replay di esempio con il writer vero
    /// (lo stesso codice usato da Unity). Non è la simulazione del gioco.
    /// </summary>
    static class SampleBattle
    {
        sealed class Reg
        {
            public ushort Id;
            public int Team;
            public UnitClass Cls;
            public UnitStats St;
            public float Ax, Az;          // ancora della formazione
            public float Fx, Fz = 1f;     // fronte (versore)
            public float Tx, Tz;          // destinazione
            public float Cx, Cz;          // baricentro reale
            public float Morale;
            public RegimentMode Mode;
            public readonly List<Sol> Members = new List<Sol>();
            public int Max;
            public int Alive;
            public int LastAlive;
            public float VolleyTimer;
            public Reg Enemy;
            public int Columns;
            public float Spacing;
            public int Objective = -1;    // regione da catturare (-1 = cerca il nemico)
        }

        sealed class Sol
        {
            public uint Id;
            public Reg R;
            public int Slot;
            public float X, Z, Hp, Cd;
            public bool Alive = true;
            public float Run;              // metri percorsi di corsa (per la carica)
        }

        const float Dt = 0.1f;
        const float Cell = 8f;

        static readonly string[] Colors = { "#3f7be0", "#d9483b", "#3faa5a", "#d6a020" };

        public static int Run(string[] args)
        {
            string output = args.Length > 1 ? args[1] : "esempio.vxr";
            int perTeam = 24;
            float duration = 240f;
            int seed = 7;
            string civA = Civilizations.Grifone, civB = Civilizations.Selvascura;
            for (int i = 2; i < args.Length - 1; i++)
            {
                if (args[i] == "--regiments") perTeam = int.Parse(args[i + 1]);
                if (args[i] == "--duration") duration = float.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                if (args[i] == "--seed") seed = int.Parse(args[i + 1]);
                if (args[i] == "--civs") { var p = args[i + 1].Split(','); civA = p[0]; civB = p[1]; }
            }

            var rng = new Rng((ulong)seed * 7919UL + 17UL);
            var map = MapGenerator.Generate(seed);
            var civs = new[] { Civilizations.Get(civA), Civilizations.Get(civB) };
            var teams = new[]
            {
                new ReplayTeamInfo { Name = "Giocatore", CivId = civA, Color = Colors[0], IsAI = false },
                new ReplayTeamInfo { Name = "IA", CivId = civB, Color = Colors[1], IsAI = true },
            };

            var regs = new List<Reg>();
            var soldiers = new List<Sol>();
            ushort nextReg = 1;
            uint nextSoldier = 1;
            var events = new List<ReplayEvent>();

            // Schieramenti iniziali: due eserciti a 230 m dal centro lungo la diagonale.
            for (int t = 0; t < 2; t++)
            {
                var civ = civs[t];
                var cap = map.Regions[map.Capitals[t]];
                float dirX = -cap.X, dirZ = -cap.Z;
                float len = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
                dirX /= len; dirZ /= len;
                float baseX = dirX * -230f, baseZ = dirZ * -230f;
                float rightX = dirZ, rightZ = -dirX;

                var classes = new List<UnitClass>();
                for (int c = 0; c < UnitClasses.Count; c++)
                {
                    int count = (int)Math.Round(civ.AiComposition[c] * perTeam);
                    for (int k = 0; k < count; k++) classes.Add((UnitClass)c);
                }
                // Disposizione per archetipo: l'unità speciale si schiera come la sua classe base
                var front = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.Fanteria || civ.Stats(c).Archetype == UnitClass.Picchieri);
                var back = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.Arcieri);
                var flank = classes.FindAll(c => civ.Stats(c).Archetype == UnitClass.Cavalleria);

                void Place(List<UnitClass> list, float depth, float lateralStart, float lateralStep)
                {
                    for (int k = 0; k < list.Count; k++)
                    {
                        float lat = lateralStart + k * lateralStep;
                        float x = baseX + rightX * lat - dirX * depth;
                        float z = baseZ + rightZ * lat - dirZ * depth;
                        var r = NewRegiment(nextReg++, t, list[k], civ, x, z, dirX, dirZ, ref nextSoldier, soldiers);
                        regs.Add(r);
                        events.Add(ReplayEvent.RegimentRaised(0f, r.Id, (byte)t, (byte)r.Cls, (ushort)r.Max));
                    }
                }

                float frontStep = 42f;
                Place(front, 0f, -(front.Count - 1) * frontStep * 0.5f, frontStep);
                Place(back, 45f, -(back.Count - 1) * 36f * 0.5f, 36f);
                var left = flank.GetRange(0, flank.Count / 2);
                var right = flank.GetRange(flank.Count / 2, flank.Count - flank.Count / 2);
                float edge = front.Count * frontStep * 0.5f + 40f;
                Place(left, 10f, -edge - (left.Count - 1) * 40f, 40f);
                Place(right, 10f, edge, 40f);
            }

            // Alcuni reggimenti vanno a prendere regioni neutrali sui fianchi.
            var regionOwner = new int[map.Regions.Length];
            var regionCapturing = new int[map.Regions.Length];
            var regionProgress = new float[map.Regions.Length];
            for (int i = 0; i < regionOwner.Length; i++) { regionOwner[i] = -1; regionCapturing[i] = -1; }
            for (int t = 0; t < 2; t++) regionOwner[map.Capitals[t]] = t;
            for (int t = 0; t < 2; t++)
            {
                var cap = map.Regions[map.Capitals[t]];
                var targets = new List<int>(cap.Neighbors);
                int assigned = 0;
                foreach (var r in regs)
                {
                    if (r.Team != t || !r.St.IsCavalry || assigned >= targets.Count || assigned >= 3) continue;
                    if (regionOwner[targets[assigned]] >= 0) { assigned++; continue; }
                    r.Objective = targets[assigned++];
                }
            }

            var food = new float[2]; var wood = new float[2]; var iron = new float[2];
            for (int t = 0; t < 2; t++) { food[t] = GameRules.StartFood; wood[t] = GameRules.StartWood; iron[t] = GameRules.StartGold; }

            string header = ReplayHeader.Build(map, teams, "battaglia", new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc));
            var frame = new ReplayFrame();
            var grid = new Dictionary<long, List<Sol>>();
            int winner = -1;
            float time = 0f;
            float nextSample = 0f;
            string reason = "tempo";

            using (var fs = File.Create(output))
            using (var writer = new ReplayWriter(fs, header, GameRules.ReplaySegmentSeconds, ownsStream: false))
            {
                foreach (var e in events) writer.AddEvent(e);
                events.Clear();

                while (time <= duration)
                {
                    BuildGrid(grid, soldiers);
                    UpdateRegiments(regs, map, regionOwner, time, events, ref rng);
                    UpdateSoldiers(soldiers, grid);
                    Volleys(regs, grid, time, events, ref rng);
                    UpdateCaptures(map, regs, regionOwner, regionCapturing, regionProgress, time, events);
                    Economy(map, regionOwner, civs, regs, food, wood, iron);

                    // Morti e reggimenti distrutti
                    soldiers.RemoveAll(s => !s.Alive);
                    for (int i = regs.Count - 1; i >= 0; i--)
                    {
                        var r = regs[i];
                        r.Members.RemoveAll(s => !s.Alive);
                        if (r.Members.Count == 0)
                        {
                            events.Add(ReplayEvent.RegimentDestroyed(time, r.Id, (byte)r.Team));
                            regs.RemoveAt(i);
                        }
                    }

                    if (time >= nextSample)
                    {
                        foreach (var e in events) writer.AddEvent(e);
                        events.Clear();
                        FillFrame(frame, time, map, regionOwner, regionCapturing, regionProgress, food, wood, iron, regs, soldiers);
                        writer.WriteFrame(frame);
                        nextSample += GameRules.ReplaySampleInterval;
                    }

                    int alive0 = 0, alive1 = 0;
                    foreach (var r in regs)
                        if (r.Mode != RegimentMode.Rotta) { if (r.Team == 0) alive0++; else alive1++; }
                    if (alive0 == 0 || alive1 == 0)
                    {
                        winner = alive0 > 0 ? 0 : (alive1 > 0 ? 1 : -1);
                        reason = "esercito nemico distrutto o in rotta";
                        break;
                    }
                    time += Dt;
                }

                if (winner < 0)
                {
                    int s0 = 0, s1 = 0;
                    foreach (var s in soldiers) if (s.R.Team == 0) s0++; else s1++;
                    winner = s0 == s1 ? -1 : (s0 > s1 ? 0 : 1);
                }
                writer.AddEvent(ReplayEvent.MatchEnded(time, winner < 0 ? ReplayFormat.NoTeam : (byte)winner));
                FillFrame(frame, time, map, regionOwner, regionCapturing, regionProgress, food, wood, iron, regs, soldiers);
                writer.WriteFrame(frame);
                writer.Finish(ReplayHeader.BuildResult(winner, time, reason));
                Console.WriteLine($"Replay scritto: {output}  frame={writer.FramesWritten} segmenti={writer.SegmentsWritten} byte={writer.BytesWritten:N0} durata={time:F1}s vincitore={winner}");
            }
            return 0;
        }

        static Reg NewRegiment(ushort id, int team, UnitClass cls, CivDefinition civ, float x, float z, float fx, float fz, ref uint nextSoldier, List<Sol> all)
        {
            var st = civ.Stats(cls);
            var r = new Reg
            {
                Id = id, Team = team, Cls = cls, St = st, Ax = x, Az = z, Fx = fx, Fz = fz, Tx = x, Tz = z, Cx = x, Cz = z,
                Morale = st.MoraleMax, Max = st.RegimentSize,
                Spacing = st.IsCavalry ? GameRules.CavalrySpacing : GameRules.SoldierSpacing,
            };
            r.Columns = Math.Max(4, (int)Math.Round(Math.Sqrt(r.Max * (st.IsCavalry ? 2.0 : 4.0))));
            for (int i = 0; i < r.Max; i++)
            {
                SlotPosition(r, i, out float sx, out float sz);
                var s = new Sol { Id = nextSoldier++, R = r, Slot = i, X = sx, Z = sz, Hp = st.Health };
                r.Members.Add(s);
                all.Add(s);
            }
            r.Alive = r.LastAlive = r.Max;
            return r;
        }

        static void SlotPosition(Reg r, int slot, out float x, out float z)
        {
            int col = slot % r.Columns, row = slot / r.Columns;
            float lx = (col - (r.Columns - 1) * 0.5f) * r.Spacing;
            float lz = -row * r.Spacing;
            // fronte (Fx,Fz); destra = (Fz,-Fx)
            x = r.Ax + r.Fz * lx + r.Fx * lz;
            z = r.Az - r.Fx * lx + r.Fz * lz;
        }

        static long Key(int cx, int cz) { return ((long)cx << 32) ^ (uint)cz; }

        static void BuildGrid(Dictionary<long, List<Sol>> grid, List<Sol> soldiers)
        {
            foreach (var l in grid.Values) l.Clear();
            foreach (var s in soldiers)
            {
                long k = Key((int)Math.Floor(s.X / Cell), (int)Math.Floor(s.Z / Cell));
                if (!grid.TryGetValue(k, out var list)) grid[k] = list = new List<Sol>();
                list.Add(s);
            }
        }

        static Sol NearestEnemy(Dictionary<long, List<Sol>> grid, float x, float z, int team, float maxDist)
        {
            int cx = (int)Math.Floor(x / Cell), cz = (int)Math.Floor(z / Cell);
            Sol best = null;
            float bestD = maxDist * maxDist;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (!grid.TryGetValue(Key(cx + dx, cz + dz), out var list)) continue;
                    foreach (var o in list)
                    {
                        if (!o.Alive || o.R.Team == team) continue;
                        float ddx = o.X - x, ddz = o.Z - z;
                        float d = ddx * ddx + ddz * ddz;
                        if (d < bestD) { bestD = d; best = o; }
                    }
                }
            return best;
        }

        static void UpdateRegiments(List<Reg> regs, MapDefinition map, int[] owners, float time, List<ReplayEvent> events, ref Rng rng)
        {
            foreach (var r in regs)
            {
                int alive = 0; float sx = 0, sz = 0;
                foreach (var s in r.Members) if (s.Alive) { alive++; sx += s.X; sz += s.Z; }
                r.Alive = alive;
                if (alive > 0) { r.Cx = sx / alive; r.Cz = sz / alive; }
                int lost = r.LastAlive - alive;
                r.LastAlive = alive;
                if (lost > 0) r.Morale -= (float)lost / r.Max * GameRules.MoraleLossPerCasualtyFraction;
            }

            foreach (var r in regs)
            {
                if (r.Alive == 0) continue;
                // Nemico più vicino
                Reg nearest = null; float nd = float.MaxValue;
                foreach (var o in regs)
                {
                    if (o.Team == r.Team || o.Alive == 0) continue;
                    float dx = o.Cx - r.Cx, dz = o.Cz - r.Cz;
                    float d = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (d < nd) { nd = d; nearest = o; }
                }

                if (r.Mode == RegimentMode.Rotta)
                {
                    var cap = map.Regions[map.Capitals[r.Team]];
                    r.Tx = cap.X; r.Tz = cap.Z;
                    r.Morale += GameRules.MoraleRecoveryPerSecond * 2f * Dt;
                    if (r.Morale >= GameRules.RallyThreshold && (nearest == null || nd > 120f))
                    {
                        r.Mode = RegimentMode.Fermo;
                        events.Add(ReplayEvent.RegimentRallied(time, r.Id));
                    }
                }
                else if (r.Morale < GameRules.RoutThreshold)
                {
                    r.Mode = RegimentMode.Rotta;
                    events.Add(ReplayEvent.RegimentRouted(time, r.Id));
                }
                else
                {
                    bool ranged = r.St.IsRanged;
                    float engage = ranged ? r.St.RangedRange * 0.95f : GameRules.EngageDistance;
                    if (nearest != null && nd < engage)
                    {
                        r.Enemy = nearest;
                        r.Mode = RegimentMode.Combattimento;
                        if (ranged && nd > 20f) { r.Tx = r.Ax; r.Tz = r.Az; }
                        else { r.Tx = nearest.Cx; r.Tz = nearest.Cz; }
                    }
                    else
                    {
                        r.Enemy = null;
                        if (r.Morale < r.St.MoraleMax) r.Morale = Math.Min(r.St.MoraleMax, r.Morale + GameRules.MoraleRecoveryPerSecond * Dt);
                        if (r.Objective >= 0 && owners[r.Objective] != r.Team)
                        {
                            r.Tx = map.Regions[r.Objective].X; r.Tz = map.Regions[r.Objective].Z;
                        }
                        else if (nearest != null)
                        {
                            r.Objective = -1;
                            // avanza verso il nemico mantenendo un po' di dispersione laterale
                            r.Tx = nearest.Cx + (r.Id % 5 - 2) * 6f;
                            r.Tz = nearest.Cz + (r.Id % 3 - 1) * 6f;
                        }
                        float ddx = r.Tx - r.Ax, ddz = r.Tz - r.Az;
                        r.Mode = ddx * ddx + ddz * ddz > 4f ? RegimentMode.Marcia : RegimentMode.Fermo;
                    }
                }

                // Muove l'ancora
                float speed = r.St.Speed * (r.Mode == RegimentMode.Rotta ? 1.15f : 1f);
                float mx = r.Tx - r.Ax, mz = r.Tz - r.Az;
                float dist = (float)Math.Sqrt(mx * mx + mz * mz);
                if (dist > 0.5f)
                {
                    float step = Math.Min(dist, speed * Dt);
                    // l'ancora non si allontana troppo dai soldati (la formazione non si sfilaccia)
                    float lagX = r.Ax - r.Cx, lagZ = r.Az - r.Cz;
                    if (lagX * lagX + lagZ * lagZ < 36f || r.Mode == RegimentMode.Rotta)
                    {
                        r.Ax += mx / dist * step;
                        r.Az += mz / dist * step;
                    }
                    float tfx = mx / dist, tfz = mz / dist;
                    float k = Math.Min(1f, 1.5f * Dt);
                    r.Fx += (tfx - r.Fx) * k; r.Fz += (tfz - r.Fz) * k;
                    float fl = (float)Math.Sqrt(r.Fx * r.Fx + r.Fz * r.Fz);
                    if (fl > 1e-4f) { r.Fx /= fl; r.Fz /= fl; }
                }
                // ricompatta gli slot
                int slot = 0;
                foreach (var s in r.Members) if (s.Alive) s.Slot = slot++;
            }
        }

        static void UpdateSoldiers(List<Sol> soldiers, Dictionary<long, List<Sol>> grid)
        {
            foreach (var s in soldiers)
            {
                if (!s.Alive) continue;
                var r = s.R;
                var st = r.St;
                s.Cd -= Dt;
                float speed = st.Speed * (r.Mode == RegimentMode.Rotta ? 1.15f : 1f);
                float tx, tz;
                bool fighting = false;
                if (r.Mode == RegimentMode.Combattimento)
                {
                    var e = NearestEnemy(grid, s.X, s.Z, r.Team, 9f);
                    if (e != null)
                    {
                        float dx = e.X - s.X, dz = e.Z - s.Z;
                        float d = (float)Math.Sqrt(dx * dx + dz * dz);
                        if (d <= st.MeleeRange)
                        {
                            fighting = true;
                            if (s.Cd <= 0f)
                            {
                                float dmg = st.MeleeDamage;
                                if (e.R.St.IsCavalry) dmg *= st.BonusVsCavalry;
                                if (st.ChargeBonus > 0f && s.Run > 25f) dmg *= 1f + st.ChargeBonus;
                                e.Hp -= dmg;
                                if (e.Hp <= 0f) e.Alive = false;
                                s.Cd = st.MeleeInterval;
                                s.Run = 0f;
                            }
                        }
                        tx = e.X - dx / Math.Max(d, 0.01f) * st.MeleeRange * 0.8f;
                        tz = e.Z - dz / Math.Max(d, 0.01f) * st.MeleeRange * 0.8f;
                    }
                    else SlotPosition(r, s.Slot, out tx, out tz);
                }
                else SlotPosition(r, s.Slot, out tx, out tz);

                if (fighting) continue;
                float mx = tx - s.X, mz = tz - s.Z;
                float dist = (float)Math.Sqrt(mx * mx + mz * mz);
                if (dist < 0.05f) { s.Run = 0f; continue; }
                float v = Math.Min(dist, speed * 1.15f * Dt);
                s.X += mx / dist * v;
                s.Z += mz / dist * v;
                if (v > speed * 0.8f * Dt) s.Run += v; else s.Run = 0f;
            }
        }

        static void Volleys(List<Reg> regs, Dictionary<long, List<Sol>> grid, float time, List<ReplayEvent> events, ref Rng rng)
        {
            foreach (var r in regs)
            {
                if (!r.St.IsRanged || r.Mode != RegimentMode.Combattimento || r.Enemy == null || r.Enemy.Alive == 0) continue;
                r.VolleyTimer -= Dt;
                if (r.VolleyTimer > 0f) continue;
                r.VolleyTimer = r.St.RangedInterval;
                float dx = r.Enemy.Cx - r.Cx, dz = r.Enemy.Cz - r.Cz;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                if (dist > r.St.RangedRange || dist < 12f) continue;
                int arrows = 0;
                float radius = 6f + r.St.Spread * dist;
                foreach (var s in r.Members)
                {
                    if (!s.Alive) continue;
                    arrows++;
                    float ang = rng.Range(0f, 6.2831853f);
                    float rad = radius * (float)Math.Sqrt(rng.NextFloat());
                    float px = r.Enemy.Cx + (float)Math.Cos(ang) * rad;
                    float pz = r.Enemy.Cz + (float)Math.Sin(ang) * rad;
                    var hit = NearestEnemy(grid, px, pz, r.Team, 0.9f);
                    if (hit != null && hit.Alive)
                    {
                        hit.Hp -= r.St.RangedDamage;
                        if (hit.Hp <= 0f) hit.Alive = false;
                    }
                }
                events.Add(ReplayEvent.Volley(time, r.Id, ReplayFormat.ToCoord(r.Enemy.Cx), ReplayFormat.ToCoord(r.Enemy.Cz), (ushort)arrows));
            }
        }

        static void UpdateCaptures(MapDefinition map, List<Reg> regs, int[] owner, int[] capturing, float[] progress, float time, List<ReplayEvent> events)
        {
            for (int i = 0; i < map.Regions.Length; i++)
            {
                var reg = map.Regions[i];
                int c0 = 0, c1 = 0;
                foreach (var r in regs)
                {
                    if (r.Mode == RegimentMode.Rotta) continue;
                    float dx = r.Cx - reg.X, dz = r.Cz - reg.Z;
                    if (dx * dx + dz * dz > GameRules.CaptureRadius * GameRules.CaptureRadius) continue;
                    if (r.Team == 0) c0 += r.Alive; else c1 += r.Alive;
                }
                int team = -1;
                if (c0 >= GameRules.CaptureMinSoldiers && c1 == 0) team = 0;
                if (c1 >= GameRules.CaptureMinSoldiers && c0 == 0) team = 1;
                if (team < 0 || team == owner[i]) { if (team == owner[i]) { progress[i] = 0f; capturing[i] = -1; } continue; }
                if (capturing[i] != team) { capturing[i] = team; progress[i] = 0f; }
                float needed = owner[i] < 0 ? GameRules.CaptureTimeNeutral : GameRules.CaptureTimeEnemy;
                progress[i] += Dt / needed;
                if (progress[i] >= 1f)
                {
                    events.Add(ReplayEvent.RegionCaptured(time, i, (byte)team, owner[i] < 0 ? ReplayFormat.NoTeam : (byte)owner[i]));
                    owner[i] = team;
                    capturing[i] = -1;
                    progress[i] = 0f;
                }
            }
        }

        static void Economy(MapDefinition map, int[] owner, CivDefinition[] civs, List<Reg> regs, float[] food, float[] wood, float[] iron)
        {
            var connected = new bool[map.Regions.Length];
            for (int t = 0; t < 2; t++)
            {
                MapGenerator.ComputeConnected(map, owner, t, connected);
                for (int i = 0; i < map.Regions.Length; i++)
                {
                    if (!connected[i]) continue;
                    GameRules.Production(map.Regions[i].Kind, map.Regions[i].CapitalOf == t, out float f, out float w, out float ir);
                    food[t] += f * civs[t].FoodProduction * Dt;
                    wood[t] += w * civs[t].WoodProduction * Dt;
                    iron[t] += ir * civs[t].GoldProduction * Dt;
                }
            }
            foreach (var r in regs)
                food[r.Team] = Math.Max(0f, food[r.Team] - r.Alive * r.St.UpkeepFood * civs[r.Team].UpkeepMultiplier * Dt);
        }

        static void FillFrame(ReplayFrame f, float time, MapDefinition map, int[] owner, int[] capturing, float[] progress,
            float[] food, float[] wood, float[] iron, List<Reg> regs, List<Sol> soldiers)
        {
            f.Clear();
            f.Time = time;
            var connected = new bool[2][];
            for (int t = 0; t < 2; t++)
            {
                connected[t] = new bool[map.Regions.Length];
                MapGenerator.ComputeConnected(map, owner, t, connected[t]);
            }
            for (int i = 0; i < map.Regions.Length; i++)
            {
                bool conn = owner[i] >= 0 && connected[owner[i]][i];
                f.Regions.Add(new RegionSample
                {
                    Owner = owner[i] < 0 ? ReplayFormat.NoTeam : (byte)owner[i],
                    CapturingTeam = capturing[i] < 0 ? ReplayFormat.NoTeam : (byte)capturing[i],
                    Progress = ReplayFormat.ToUnit(progress[i], 1f),
                    Flags = RegionSample.MakeFlags(conn, map.Regions[i].CapitalOf >= 0 && owner[i] == map.Regions[i].CapitalOf ? GameRules.StartFarms : 0, false),
                });
            }
            for (int t = 0; t < 2; t++) f.Teams.Add(new TeamSample { Food = food[t], Wood = wood[t], Gold = iron[t], Flags = TeamSample.MakeFlags(false, GameRules.MaxTier, false) });
            foreach (var r in regs)
            {
                f.Regiments.Add(new RegimentSample
                {
                    Id = r.Id, Team = (byte)r.Team, UnitClass = (byte)r.Cls, Mode = (byte)r.Mode,
                    Morale = ReplayFormat.ToUnit(r.Morale, 100f), Soldiers = (ushort)r.Alive, MaxSoldiers = (ushort)r.Max,
                    X = ReplayFormat.ToCoord(r.Cx), Z = ReplayFormat.ToCoord(r.Cz), Facing = ReplayFormat.ToAngle((float)Math.Atan2(r.Fx, r.Fz)),
                    TargetX = ReplayFormat.ToCoord(r.Tx), TargetZ = ReplayFormat.ToCoord(r.Tz),
                });
            }
            foreach (var s in soldiers)
            {
                f.Soldiers.Add(new SoldierSample
                {
                    Id = s.Id, X = ReplayFormat.ToCoord(s.X), Z = ReplayFormat.ToCoord(s.Z), Regiment = s.R.Id,
                    Health = ReplayFormat.ToUnit(s.Hp, s.R.St.Health),
                });
            }
        }
    }
}
