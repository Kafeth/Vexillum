using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Lavoratori: si addestrano al Municipio, camminano fino al cantiere e lo costruiscono. Senza lavoratori un cantiere non avanza.
    /// Un lavoratore libero cerca da solo il cantiere proprio più vicino (entro <see cref="GameRules.WorkerAutoSeek"/>; l'IA ovunque)
    /// e ripara gli edifici danneggiati a cui viene mandato. I reggimenti nemici vicini lo feriscono.
    /// </summary>
    public sealed partial class SimMatch
    {
        public readonly List<SimWorker> Workers = new List<SimWorker>();
        /// <summary>Diagnostica (strumenti): se non null, una riga per ogni lavoratore ucciso.</summary>
        public List<string> DebugWorkerDeaths;
        ushort _nextWorkerId = 1;

        SimWorker AddWorker(int team, Vec2 pos)
        {
            var w = new SimWorker { Id = _nextWorkerId++, Team = team, Pos = pos, PrevPos = pos, Hp = GameRules.WorkerHp, Dest = pos, State = WorkerState.Idle };
            Workers.Add(w);
            return w;
        }

        public SimWorker FindWorker(ushort id)
        {
            foreach (var w in Workers) if (w.Id == id && !w.Dead) return w;
            return null;
        }

        public int WorkerCount(int team)
        {
            int n = 0;
            foreach (var w in Workers) if (w.Team == team && !w.Dead) n++;
            return n;
        }

        public int IdleWorkerCount(int team)
        {
            int n = 0;
            foreach (var w in Workers) if (w.Team == team && !w.Dead && w.State == WorkerState.Idle) n++;
            return n;
        }

        /// <summary>Lavoratori che in questo momento lavorano all'edificio.</summary>
        public int WorkersAt(SimBuilding b)
        {
            int n = 0;
            foreach (var w in Workers) if (!w.Dead && w.Site == b.Id && w.State == WorkerState.Building) n++;
            return n;
        }

        /// <summary>Lavoratori assegnati all'edificio (anche in cammino).</summary>
        public int WorkersAssigned(SimBuilding b)
        {
            int n = 0;
            foreach (var w in Workers) if (!w.Dead && w.Site == b.Id) n++;
            return n;
        }

        /// <summary>Posizioni iniziali dei lavoratori: davanti al Municipio, verso il nemico.</summary>
        void PlaceStartWorkers(int t, Vec2 toEnemy)
        {
            var right = SideOf(t, toEnemy);
            var basePos = Teams[t].CapitalPos + toEnemy * (GameRules.BuildingRadiusOf(BuildingKind.Municipio) + 8f);
            for (int k = 0; k < GameRules.StartWorkers; k++)
                AddWorker(t, basePos + right * ((k - (GameRules.StartWorkers - 1) * 0.5f) * 4f));
        }

        /// <summary>Mette in coda (count &gt; 0) o toglie dalla coda (count &lt; 0, con rimborso) lavoratori al Municipio.</summary>
        public bool TryTrainWorkers(int team, int count)
        {
            var td = Teams[team];
            if (td.Municipio == null || td.Municipio.Destroyed || count == 0) return false;
            if (count < 0)
            {
                int n = Math.Min(-count, td.WorkerQueue);
                if (n <= 0) return false;
                td.WorkerQueue -= n;
                td.Food += n * GameRules.WorkerCostFood;
                if (td.WorkerQueue == 0) td.WorkerLeft = 0f;
                return true;
            }
            // Nessun limite al numero di lavoratori (il limite vale per giacimento, vedi GatherCapOf): solo la coda al Municipio è limitata
            int room = GameRules.MaxWorkerQueue - td.WorkerQueue;
            int add = Math.Min(count, Math.Min(room, (int)Math.Floor(td.Food / GameRules.WorkerCostFood + 1e-4f)));
            if (add <= 0) return false;
            td.Food -= add * GameRules.WorkerCostFood;
            if (td.WorkerQueue == 0) td.WorkerLeft = GameRules.WorkerTrainTime;
            td.WorkerQueue += add;
            return true;
        }

        IEnumerable<SimWorker> CommandWorkers(GameCommand c)
        {
            foreach (var id in c.Regiments)
            {
                var w = FindWorker(id);
                if (w != null && w.Team == c.Team) yield return w;
            }
        }

        void SendWorker(SimWorker w, Vec2 to, ushort site)
        {
            w.Site = site;
            w.Dest = to;
            w.Path.Clear();
            w.Path.AddRange(NavFor[w.Team].FindPath(w.Pos, to));
            w.PathIndex = 0;
            w.State = WorkerState.Moving;
        }

        /// <summary>Punto di lavoro: sul bordo dell'edificio dalla parte del lavoratore.</summary>
        static Vec2 WorkSpot(SimWorker w, SimBuilding b)
        {
            var dir = Vec2.NormalizeSafe(w.Pos - b.Pos, new Vec2(1f, 0f));
            return b.Pos + dir * (b.Radius + 1.5f);
        }

        bool NeedsWork(SimBuilding b)
        {
            return !b.Destroyed && !b.Demolished && (!b.Complete || b.Hp < b.MaxHp - 0.5f / GameRules.PointScale || IsGatherSite(b));
        }

        /// <summary>Segheria o miniera finita: i lavoratori assegnati ne aumentano la resa (<see cref="GatherMul"/>).</summary>
        public static bool IsGatherSite(SimBuilding b)
        {
            return b.Complete && !b.Destroyed && !b.Demolished && (b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera || b.Kind == BuildingKind.Fattoria);
        }

        /// <summary>Resa di una fattoria: piena con almeno un lavoratore al lavoro, altrimenti <see cref="GameRules.FarmIdleMul"/>.</summary>
        public float FarmMul(SimBuilding farm) { return WorkersAt(farm) > 0 ? 1f : GameRules.FarmIdleMul; }

        /// <summary>
        /// Moltiplicatore della resa di un giacimento con n lavoratori: il primo aggiunge <see cref="GameRules.GatherFirst"/> della resa
        /// di base, ogni altro <see cref="GameRules.GatherDecay"/> volte il precedente (rendimenti decrescenti; il numero è limitato da GatherCapOf).
        /// </summary>
        public static float GatherMul(int n)
        {
            if (n <= 0) return 1f;
            return 1f + GameRules.GatherFirst * (1f - (float)Math.Pow(GameRules.GatherDecay, n)) / (1f - GameRules.GatherDecay);
        }

        /// <summary>
        /// Limite di lavoratori di un giacimento finito: 5 in segheria e miniera, 10 in quelle avanzate (livello 2 e 3), 1 in fattoria.
        /// Un cantiere non ha limite (il limite vale per chi raccoglie, non per chi costruisce).
        /// </summary>
        public static int GatherCapOf(SimBuilding b)
        {
            if (!IsGatherSite(b)) return int.MaxValue;
            return b.Kind == BuildingKind.Fattoria ? 1 : GameRules.GatherCapFor(b.Level);
        }

        /// <summary>true se il giacimento ha già tutti i lavoratori che può tenere (contando quelli in cammino).</summary>
        public bool GatherFull(SimBuilding b) { return IsGatherSite(b) && WorkersAssigned(b) >= GatherCapOf(b); }

        /// <summary>Manda i lavoratori a un edificio proprio da costruire o riparare; a un giacimento finito solo fino al suo limite.</summary>
        public bool AssignWorkers(int team, IEnumerable<SimWorker> workers, SimBuilding b)
        {
            if (b == null || b.Team != team || !NeedsWork(b)) return false;
            bool gather = IsGatherSite(b) && b.Kind != BuildingKind.Fattoria && b.Hp >= b.MaxHp - 0.5f / GameRules.PointScale;
            int room = gather ? GatherCapOf(b) - WorkersAssigned(b) : int.MaxValue;
            bool any = false;
            foreach (var w in workers)
            {
                if (w.Site == b.Id) { any = true; continue; } // già assegnato: non conta due volte
                if (room <= 0) break;
                SendWorker(w, WorkSpot(w, b), b.Id); any = true; room--;
            }
            return any;
        }

        /// <summary>Il lavoratore libero più vicino; se non ce ne sono, il più vicino che non stia già lavorando a <paramref name="exclude"/>.</summary>
        SimWorker NearestWorker(int team, Vec2 p, bool idleOnly)
        {
            SimWorker best = null; float bd = float.MaxValue;
            foreach (var w in Workers)
            {
                if (w.Dead || w.Team != team || (idleOnly && w.State != WorkerState.Idle)) continue;
                float d = Vec2.DistanceSq(w.Pos, p);
                if (d < bd) { bd = d; best = w; }
            }
            return best;
        }

        /// <summary>Comando Costruisci: piazza il cantiere e ci manda i lavoratori indicati, oppure il più vicino libero (o, se nessuno è libero, il più vicino).</summary>
        bool ApplyBuild(GameCommand c)
        {
            if (WorkerCount(c.Team) == 0) return false;
            var b = TryPlace(c.Team, (BuildingKind)c.Arg, c.Pos, Math.Max(1, c.Count));
            if (b == null) return false;
            var list = new List<SimWorker>(CommandWorkers(c));
            if (list.Count == 0)
            {
                var w = NearestWorker(c.Team, b.Pos, true) ?? NearestWorker(c.Team, b.Pos, false);
                if (w != null) list.Add(w);
            }
            AssignWorkers(c.Team, list, b);
            return true;
        }

        bool ApplyWorkerMove(GameCommand c)
        {
            bool any = false;
            int i = 0;
            var list = new List<SimWorker>(CommandWorkers(c));
            foreach (var w in list)
            {
                // Piccola griglia attorno al punto, per non ammucchiarli
                int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(list.Count)));
                var off = new Vec2((i % cols - (cols - 1) * 0.5f) * 3f, (i / cols - (cols - 1) * 0.5f) * 3f);
                SendWorker(w, c.Pos + off, 0);
                i++; any = true;
            }
            return any;
        }

        bool ApplyWorkerBuild(GameCommand c)
        {
            var b = Buildings.Find(x => x.Id == c.Building && x.Team == c.Team);
            return AssignWorkers(c.Team, CommandWorkers(c), b);
        }

        bool ApplyWorkerStop(GameCommand c)
        {
            bool any = false;
            foreach (var w in CommandWorkers(c)) { w.State = WorkerState.Idle; w.Site = 0; w.Path.Clear(); any = true; }
            return any;
        }

        // ───────────────────────── Aggiornamento (ogni passo) ─────────────────────────

        void WorkerUpdate(float dt)
        {
            // Addestramento al Municipio
            for (int t = 0; t < N; t++)
            {
                var td = Teams[t];
                if (td.WorkerQueue <= 0) continue;
                var m = td.Municipio;
                if (m == null || m.Destroyed) { td.WorkerQueue = 0; continue; }
                td.WorkerLeft -= dt;
                if (td.WorkerLeft > 0f) continue;
                td.WorkerQueue--;
                td.WorkerLeft = td.WorkerQueue > 0 ? GameRules.WorkerTrainTime : 0f;
                var toEnemy = ToEnemy(t);
                int k = _nextWorkerId % 7;
                var right = SideOf(t, toEnemy);
                var w = AddWorker(t, m.Pos + toEnemy * (m.Radius + 5f) + right * ((k - 3) * 3f));
                if (m.HasRally) SendWorker(w, m.Rally, 0);
                else if (td.HasRally) SendWorker(w, td.Rally, 0);
            }

            float speed = GameRules.WorkerSpeed * dt;
            foreach (var w in Workers)
            {
                if (w.Dead) continue;
                w.PrevPos = w.Pos;
                SimBuilding site = w.Site != 0 ? FindBuildingById(w.Site) : null;
                if (w.Site != 0 && (site == null || !NeedsWork(site)))
                {
                    // Lavoro finito o edificio perso: si cerca il prossimo cantiere vicino
                    w.Site = 0;
                    w.State = WorkerState.Idle;
                    w.Path.Clear();
                    site = null;
                }
                // Fattoria: basta un lavoratore. Finita la costruzione resta il primo arrivato (id più basso), gli altri si liberano
                if (site != null && site.Kind == BuildingKind.Fattoria && IsGatherSite(site) && (StepCount + w.Id) % 5 == 0)
                {
                    bool first = true;
                    foreach (var o in Workers) if (!o.Dead && o != w && o.Site == site.Id && o.Id < w.Id) { first = false; break; }
                    if (!first) { w.Site = 0; w.State = WorkerState.Idle; w.Path.Clear(); site = null; }
                }
                // Segheria o miniera piena (per esempio finita la costruzione con molti lavoratori): restano i primi arrivati, gli altri si liberano
                if (site != null && site.Kind != BuildingKind.Fattoria && IsGatherSite(site) && (StepCount + w.Id) % 5 == 0 && site.Hp >= site.MaxHp - 0.5f / GameRules.PointScale)
                {
                    int before = 0, cap = GatherCapOf(site);
                    foreach (var o in Workers) if (!o.Dead && o != w && o.Site == site.Id && o.Id < w.Id) before++;
                    if (before >= cap) { w.Site = 0; w.State = WorkerState.Idle; w.Path.Clear(); site = null; }
                }
                // IA: chi lavora a un giacimento lascia il posto per un cantiere che nessuno sta costruendo
                if (w.State == WorkerState.Building && site != null && IsGatherSite(site) && (StepCount + w.Id) % 20 == 0 && Settings.AiControls(w.Team) && !Settings.NoAi)
                {
                    var cs = NearestSite(w);
                    if (cs != null && WorkersAssigned(cs) == 0) { SendWorker(w, WorkSpot(w, cs), cs.Id); site = cs; }
                }
                if (w.State == WorkerState.Idle && (StepCount + w.Id) % 10 == 0)
                {
                    var next = NearestSite(w) ?? AIGatherSite(w);
                    if (next != null) { SendWorker(w, WorkSpot(w, next), next.Id); site = next; }
                }
                if (w.State == WorkerState.Moving)
                {
                    if (site != null && Vec2.Distance(w.Pos, site.Pos) <= site.Radius + GameRules.WorkerReach) { w.State = WorkerState.Building; w.Path.Clear(); }
                    else if (w.PathIndex >= w.Path.Count)
                    {
                        w.State = site != null ? WorkerState.Building : WorkerState.Idle;
                        if (site != null && Vec2.Distance(w.Pos, site.Pos) > site.Radius + GameRules.WorkerReach + 6f) { w.State = WorkerState.Idle; w.Site = 0; }
                    }
                    else
                    {
                        var target = w.Path[w.PathIndex];
                        var d = target - w.Pos;
                        float len = d.Length;
                        float slow = 1f - Math.Min(0.4f, Math.Abs(GradeAlong(w.Pos, d, len)) * 0.8f);
                        float step = speed * slow;
                        if (len <= step) { w.Pos = target; w.PathIndex++; }
                        else w.Pos = w.Pos + d * (step / len);
                        if (len > 1e-3f) w.Heading = (float)Math.Atan2(d.X, d.Y);
                    }
                }
                else if (w.State == WorkerState.Building && site != null)
                {
                    var d = site.Pos - w.Pos;
                    if (d.LengthSq > 1e-4f) w.Heading = (float)Math.Atan2(d.X, d.Y);
                }
            }

            // Pericolo: i reggimenti nemici vicini feriscono i lavoratori (ogni 0,5 s)
            if (StepCount % 5 == 0)
            {
                foreach (var w in Workers)
                {
                    if (w.Dead) continue;
                    float near = 0f;
                    foreach (var r in Regiments)
                    {
                        // Gli esploratori non combattono: fino a dicembre 2026 uccidevano i lavoratori passando (7 per parte nei primi 200 s)
                        if (Allied(r.Team, w.Team) || r.Alive <= 0 || r.Forming || GameRules.IsNonCombat(r.Class)) continue;
                        float rr = GameRules.WorkerDangerRadius + Math.Min(20f, (float)Math.Sqrt(r.Alive) * 1.5f);
                        if (r.Mode == RegimentMode.Marcia && GameRules.WorkerDangerMovingMul <= 0f) continue; // in marcia non si fa danno
                        if (Vec2.DistanceSq(r.Centroid, w.Pos) <= rr * rr) near += r.Mode == RegimentMode.Marcia ? GameRules.WorkerDangerMovingMul : 1f;
                    }
                    foreach (var b in Buildings)
                    {
                        if (Allied(b.Team, w.Team) || b.Destroyed || !b.Complete) continue;
                        if (b.Kind != BuildingKind.Torre && b.Kind != BuildingKind.Castello) continue;
                        float range = b.Kind == BuildingKind.Castello ? 70f : 55f;
                        if (Vec2.DistanceSq(b.Pos, w.Pos) <= range * range) near++;
                    }
                    if (near <= 0f) continue;
                    w.Hp -= GameRules.WorkerDamagePerSecond * 0.5f * near;
                    if (w.Hp <= 0f) { w.Dead = true; Teams[w.Team].WorkersLost++; if (DebugWorkerDeaths != null) { var sb = w.Site != 0 ? FindBuildingById(w.Site) : null; DebugWorkerDeaths.Add($"t={Time:F0} sq{w.Team} dist casa {Vec2.Distance(w.Pos, Teams[w.Team].CapitalPos):F0} stato {w.State} sito {(sb != null ? sb.Kind.ToString() : "-")} pericoli {near}"); } }
                }
                Workers.RemoveAll(x => x.Dead);
            }
        }

        float GradeAlong(Vec2 p, Vec2 d, float len)
        {
            if (len < 0.5f) return 0f;
            var q = p + d * (Math.Min(2f, len) / len);
            return (Map.HeightAt(q.X, q.Y) - Map.HeightAt(p.X, p.Y)) / Math.Min(2f, len);
        }

        SimBuilding FindBuildingById(ushort id)
        {
            foreach (var b in Buildings) if (b.Id == id) return b;
            return null;
        }

        /// <summary>Cantiere proprio non finito più vicino al lavoratore (entro il raggio di ricerca; l'IA cerca ovunque).</summary>
        SimBuilding NearestSite(SimWorker w)
        {
            bool ai = Settings.AiControls(w.Team) && !Settings.NoAi;
            float max = ai ? float.MaxValue : GameRules.WorkerAutoSeek * GameRules.WorkerAutoSeek;
            SimBuilding best = null; float bd = max;
            foreach (var b in Buildings)
            {
                if (b.Team != w.Team || b.Destroyed || b.Demolished || b.Complete) continue;
                if (ai && AiSiteDangerous(b)) continue;
                float d = Vec2.DistanceSq(b.Pos, w.Pos);
                // L'IA distribuisce i lavoratori: penalità per i cantieri già serviti
                if (ai) d *= 1f + WorkersAssigned(b) * 1.5f;
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        /// <summary>L'IA manda i lavoratori liberi al giacimento proprio meno servito (i giocatori li assegnano col clic destro).</summary>
        SimBuilding AIGatherSite(SimWorker w)
        {
            if (!Settings.AiControls(w.Team) || Settings.NoAi) return null;
            SimBuilding best = null; float bd = float.MaxValue;
            foreach (var b in Buildings)
            {
                if (b.Team != w.Team || !IsGatherSite(b) || AiSiteDangerous(b)) continue;
                int had = WorkersAssigned(b);
                if (had >= GatherCapOf(b)) continue; // pieno (una fattoria vuole un solo lavoratore)
                // Prima le fattorie scoperte: un lavoratore ne raddoppia la resa
                float d = Vec2.DistanceSq(b.Pos, w.Pos) * (b.Kind == BuildingKind.Fattoria ? 0.3f : 1f + had * 3f) * NeedWeight(w.Team, b.Kind);
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        /// <summary>Velocità di costruzione (moltiplicatore del tempo) con n lavoratori al cantiere.</summary>
        public static float BuildRate(int n) { return n <= 0 ? 0f : 1f + GameRules.WorkerExtraRate * (n - 1); }

        // ───────────────────────── IA ─────────────────────────

        /// <summary>L'IA tiene un numero di lavoratori che cresce col tier.</summary>
        void AIWorkers(int t, SimTeam td)
        {
            int farms = 0;
            foreach (var b in Buildings) if (b.Team == t && b.Kind == BuildingKind.Fattoria && !b.Destroyed) farms++;
            int want = Math.Min(24, 4 + 4 * td.Tier) + farms; // più lavoratori: aumentano la resa dei giacimenti, e ogni fattoria ne vuole uno
            if (!Settings.Classic(t)) want = AIWorkersWanted(t, td);
            int have = WorkerCount(t) + td.WorkerQueue;
            if (have < want && td.Food >= GameRules.WorkerCostFood + td.ReserveFood) TryTrainWorkers(t, 1);
            // Correzione: due in coda, così il Municipio non resta fermo tra una decisione e l'altra
            if (!Settings.Classic(t) && have + 1 < want && td.WorkerQueue < 2 && td.Food >= 2 * GameRules.WorkerCostFood + td.ReserveFood + 60f) TryTrainWorkers(t, 1);
            AIRebalanceWorkers(t);
        }
    }
}
