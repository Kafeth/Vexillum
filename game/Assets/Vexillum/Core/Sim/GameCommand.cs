using System;
using System.Collections.Generic;
using System.IO;

namespace Vexillum.Core.Sim
{
    public enum CommandType : byte
    {
        Move = 1, Attack = 2, AttackBuilding = 3, Patrol = 4, Stop = 5, Hold = 6,
        Recruit = 7, Build = 8, UpgradeTier = 9, UpgradeExtractor = 10, Research = 11, AutoProduce = 12,
        Train = 13, Group = 14, AutoGroup = 15, ResearchTech = 16, Merge = 17, Trade = 18,
        CancelTrain = 19, Demolish = 20, Rally = 21, Line = 22, Formation = 23,
        TrainWorker = 24, WorkerMove = 25, WorkerBuild = 26, WorkerStop = 27,
    }

    /// <summary>
    /// Comando di un giocatore: è l'unico modo in cui un giocatore umano agisce sul simulatore (l'IA usa le stesse funzioni di basso livello).
    /// Serializzabile in byte, pronto per il lockstep: ogni comando porta il passo di esecuzione.
    /// </summary>
    public sealed class GameCommand
    {
        public CommandType Type;
        public int Team;
        public int Tick;
        public ushort[] Regiments = Array.Empty<ushort>();
        public Vec2 Pos, Pos2;
        /// <summary>Id del reggimento o dell'edificio bersaglio; classe da reclutare; tipo di edificio; linea di ricerca; -1 = spenta (autoproduzione).</summary>
        public int Arg;
        /// <summary>Edificio (addestramento, autoproduzione) e numero di unità (addestramento, raggruppamento).</summary>
        public ushort Building;
        public int Count;

        public static GameCommand Move(int team, ushort[] regs, Vec2 to) { return new GameCommand { Type = CommandType.Move, Team = team, Regiments = regs, Pos = to }; }
        public static GameCommand Attack(int team, ushort[] regs, ushort target) { return new GameCommand { Type = CommandType.Attack, Team = team, Regiments = regs, Arg = target }; }
        public static GameCommand AttackBuilding(int team, ushort[] regs, ushort building) { return new GameCommand { Type = CommandType.AttackBuilding, Team = team, Regiments = regs, Arg = building }; }
        public static GameCommand Patrol(int team, ushort[] regs, Vec2 to) { return new GameCommand { Type = CommandType.Patrol, Team = team, Regiments = regs, Pos = to }; }
        public static GameCommand Stop(int team, ushort[] regs) { return new GameCommand { Type = CommandType.Stop, Team = team, Regiments = regs }; }
        public static GameCommand Hold(int team, ushort[] regs) { return new GameCommand { Type = CommandType.Hold, Team = team, Regiments = regs }; }
        public static GameCommand Recruit(int team, UnitClass c) { return new GameCommand { Type = CommandType.Recruit, Team = team, Arg = (int)c }; }
        /// <summary>Piazza un cantiere; <paramref name="workers"/> sono i lavoratori che ci vanno (vuoto = il più vicino libero).</summary>
        public static GameCommand Build(int team, BuildingKind k, Vec2 at, ushort[] workers = null, int level = 1) { return new GameCommand { Type = CommandType.Build, Team = team, Arg = (int)k, Pos = at, Regiments = workers ?? Array.Empty<ushort>(), Count = level > 1 ? level : 0 }; }
        /// <summary>Lavoratori al Municipio: count &gt; 0 li mette in coda, count &lt; 0 li toglie (rimborsati).</summary>
        public static GameCommand TrainWorker(int team, int count) { return new GameCommand { Type = CommandType.TrainWorker, Team = team, Count = count }; }
        /// <summary>Muove i lavoratori (gli id stanno in <see cref="Regiments"/>).</summary>
        public static GameCommand WorkerMove(int team, ushort[] workers, Vec2 to) { return new GameCommand { Type = CommandType.WorkerMove, Team = team, Regiments = workers, Pos = to }; }
        /// <summary>Manda i lavoratori a costruire o riparare un edificio proprio.</summary>
        public static GameCommand WorkerBuild(int team, ushort[] workers, ushort building) { return new GameCommand { Type = CommandType.WorkerBuild, Team = team, Regiments = workers, Building = building }; }
        public static GameCommand WorkerStop(int team, ushort[] workers) { return new GameCommand { Type = CommandType.WorkerStop, Team = team, Regiments = workers }; }
        public static GameCommand UpgradeTier(int team) { return new GameCommand { Type = CommandType.UpgradeTier, Team = team }; }
        public static GameCommand UpgradeExtractor(int team, ushort building) { return new GameCommand { Type = CommandType.UpgradeExtractor, Team = team, Arg = building }; }
        public static GameCommand Research(int team, int line) { return new GameCommand { Type = CommandType.Research, Team = team, Arg = line }; }
        /// <summary>Tecnologia dell'Università (vedi <see cref="GameRules.TechName"/>).</summary>
        public static GameCommand ResearchTech(int team, int tech) { return new GameCommand { Type = CommandType.ResearchTech, Team = team, Arg = tech }; }
        /// <summary>Autoproduzione continua di una classe in un edificio (una unità alla volta); -1 la spegne.</summary>
        public static GameCommand AutoProduce(int team, ushort building, int cls) { return new GameCommand { Type = CommandType.AutoProduce, Team = team, Building = building, Arg = cls }; }
        /// <summary>Accende l'autoproduzione con la sequenza vuota (poi i clic sulle unità la riempiono, vedi <see cref="AutoAdd"/>).</summary>
        public static GameCommand AutoStart(int team, ushort building) { return new GameCommand { Type = CommandType.AutoProduce, Team = team, Building = building, Arg = -1, Count = 1 }; }
        /// <summary>Aggiunge una classe in fondo alla sequenza dell'autoproduzione.</summary>
        public static GameCommand AutoAdd(int team, ushort building, int cls) { return new GameCommand { Type = CommandType.AutoProduce, Team = team, Building = building, Arg = cls, Count = 2 }; }
        /// <summary>Toglie la voce <paramref name="index"/> dalla sequenza dell'autoproduzione.</summary>
        public static GameCommand AutoRemoveAt(int team, ushort building, int index) { return new GameCommand { Type = CommandType.AutoProduce, Team = team, Building = building, Arg = index, Count = 3 }; }
        /// <summary>Mette in coda <paramref name="count"/> unità singole in un edificio che addestra.</summary>
        public static GameCommand Train(int team, ushort building, UnitClass c, int count) { return new GameCommand { Type = CommandType.Train, Team = team, Building = building, Arg = (int)c, Count = count }; }
        /// <summary>Unisci: il primo reggimento dell'elenco assorbe gli altri della stessa classe entro 80 m (fino al reggimento pieno).</summary>
        public static GameCommand Merge(int team, ushort[] regs) { return new GameCommand { Type = CommandType.Merge, Team = team, Regiments = regs }; }
        /// <summary>Commercio: cede un lotto di 100 della risorsa from (0 cibo, 1 legno, 2 oro) per la risorsa to.</summary>
        public static GameCommand Trade(int team, int from, int to) { return new GameCommand { Type = CommandType.Trade, Team = team, Arg = from, Count = to }; }
        /// <summary>Forma un reggimento con le unità addestrate di una classe (count ≤ 0: tutte fino a un reggimento pieno; minimo <see cref="GameRules.MinGroup"/> unità, o il reggimento intero se più piccolo).</summary>
        public static GameCommand Group(int team, UnitClass c, int count) { return new GameCommand { Type = CommandType.Group, Team = team, Arg = (int)c, Count = count }; }
        /// <summary>Raggruppamento automatico quando le unità di una classe bastano a un reggimento pieno.</summary>
        public static GameCommand AutoGroup(int team, bool on) { return new GameCommand { Type = CommandType.AutoGroup, Team = team, Arg = on ? 1 : 0 }; }
        /// <summary>Toglie dalla coda di un edificio le ultime <paramref name="count"/> unità (≤ 0: tutte), poi quella in addestramento, che viene rimborsata.</summary>
        public static GameCommand CancelTrain(int team, ushort building, int count) { return new GameCommand { Type = CommandType.CancelTrain, Team = team, Building = building, Count = count }; }
        /// <summary>Annulla una sola voce della coda di un edificio: 0 = l'unità in addestramento (rimborsata), k ≥ 1 = la k-esima in coda.</summary>
        public static GameCommand CancelTrainAt(int team, ushort building, int slot) { return new GameCommand { Type = CommandType.CancelTrain, Team = team, Building = building, Count = 1, Arg = slot + 1 }; }
        /// <summary>Demolisce un proprio edificio (non il Municipio); un cantiere non finito rende il <see cref="GameRules.DemolishRefund"/> del costo.</summary>
        public static GameCommand Demolish(int team, ushort building) { return new GameCommand { Type = CommandType.Demolish, Team = team, Building = building }; }
        /// <summary>Punto di raduno dei reggimenti appena formati; <paramref name="on"/> falso lo toglie.</summary>
        public static GameCommand Rally(int team, Vec2 at, bool on = true) { return new GameCommand { Type = CommandType.Rally, Team = team, Pos = at, Arg = on ? 1 : 0 }; }
        /// <summary>Punto di raduno di un solo edificio: valgono solo le unità che escono da lì (prima il raduno era unico per tutta la squadra).</summary>
        public static GameCommand Rally(int team, ushort building, Vec2 at, bool on = true) { return new GameCommand { Type = CommandType.Rally, Team = team, Building = building, Pos = at, Arg = on ? 1 : 0 }; }
        /// <summary>Schiera i reggimenti in linea da <paramref name="from"/> a <paramref name="to"/>, fronte perpendicolare alla linea (verso cui si avanzava).</summary>
        public static GameCommand Line(int team, ushort[] regs, Vec2 from, Vec2 to) { return new GameCommand { Type = CommandType.Line, Team = team, Regiments = regs, Pos = from, Pos2 = to }; }
        /// <summary>Cambia la formazione dei reggimenti (quelli che non possono assumerla la ignorano, vedi <see cref="GameRules.FormationAllowed"/>).</summary>
        public static GameCommand Formation(int team, ushort[] regs, FormationKind kind) { return new GameCommand { Type = CommandType.Formation, Team = team, Regiments = regs, Arg = (int)kind }; }

        public byte[] ToBytes()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)Type); w.Write((byte)Team); w.Write(Tick);
                w.Write((ushort)Regiments.Length);
                foreach (var r in Regiments) w.Write(r);
                w.Write(Pos.X); w.Write(Pos.Y); w.Write(Pos2.X); w.Write(Pos2.Y); w.Write(Arg); w.Write(Building); w.Write(Count);
                return ms.ToArray();
            }
        }

        public static GameCommand FromBytes(byte[] data)
        {
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                var c = new GameCommand { Type = (CommandType)r.ReadByte(), Team = r.ReadByte(), Tick = r.ReadInt32() };
                int n = r.ReadUInt16();
                c.Regiments = new ushort[n];
                for (int i = 0; i < n; i++) c.Regiments[i] = r.ReadUInt16();
                c.Pos = new Vec2(r.ReadSingle(), r.ReadSingle()); c.Pos2 = new Vec2(r.ReadSingle(), r.ReadSingle()); c.Arg = r.ReadInt32(); c.Building = r.ReadUInt16(); c.Count = r.ReadInt32();
                return c;
            }
        }
    }

    public sealed partial class SimMatch
    {
        /// <summary>Esegue un comando di giocatore. Falso se non valido (reggimento non della squadra, risorse insufficienti, ecc.).</summary>
        public bool Apply(GameCommand c)
        {
            if (c.Team < 0 || c.Team >= N || Teams[c.Team].Eliminated) return false;
            var td = Teams[c.Team];
            switch (c.Type)
            {
                case CommandType.Recruit: return TryRecruit(c.Team, (UnitClass)c.Arg);
                case CommandType.Build: return ApplyBuild(c);
                case CommandType.TrainWorker: return TryTrainWorkers(c.Team, c.Count);
                case CommandType.WorkerMove: return ApplyWorkerMove(c);
                case CommandType.WorkerBuild: return ApplyWorkerBuild(c);
                case CommandType.WorkerStop: return ApplyWorkerStop(c);
                case CommandType.UpgradeTier: return TryUpgradeTier(c.Team);
                case CommandType.Research: return TryResearch(c.Team, c.Arg);
                case CommandType.ResearchTech: return TryResearchTech(c.Team, c.Arg);
                case CommandType.UpgradeExtractor:
                {
                    var b = Buildings.Find(x => x.Id == c.Arg && x.Team == c.Team);
                    return b != null && TryUpgradeExtractor(c.Team, b);
                }
                case CommandType.AutoProduce:
                {
                    var b = Buildings.Find(x => x.Id == c.Building && x.Team == c.Team);
                    if (b == null || !IsProducer(b)) return false;
                    // Count: 0 = una sola classe di continuo (Arg; -1 spegne), 1 = accende vuota, 2 = aggiunge Arg alla sequenza, 3 = toglie la voce Arg
                    switch (c.Count)
                    {
                        case 1:
                            b.AutoOn = true; b.AutoPattern.Clear(); b.AutoIndex = 0;
                            return true;
                        case 3:
                            if (c.Arg < 0 || c.Arg >= b.AutoPattern.Count) return false;
                            int cur = b.AutoIndex % b.AutoPattern.Count;
                            b.AutoPattern.RemoveAt(c.Arg);
                            if (c.Arg < cur) cur--;
                            b.AutoIndex = b.AutoPattern.Count > 0 ? cur % b.AutoPattern.Count : 0;
                            return true;
                    }
                    if (c.Arg >= 0 && (c.Arg >= UnitClasses.Count || td.Civ.Stats((UnitClass)c.Arg).Tier > td.Tier || !GameRules.CanTrain(b.Kind, (UnitClass)c.Arg))) return false;
                    if (c.Count == 2)
                    {
                        if (c.Arg < 0 || b.AutoPattern.Count >= GameRules.MaxAutoPattern) return false;
                        b.AutoOn = true; b.AutoPattern.Add((UnitClass)c.Arg);
                        return true;
                    }
                    b.AutoPattern.Clear(); b.AutoIndex = 0;
                    b.AutoOn = c.Arg >= 0;
                    if (c.Arg >= 0) b.AutoPattern.Add((UnitClass)c.Arg);
                    return true;
                }
                case CommandType.Train:
                    return c.Arg >= 0 && c.Arg < UnitClasses.Count && TryTrain(c.Team, c.Building, (UnitClass)c.Arg, c.Count);
                case CommandType.Group:
                    return c.Arg >= 0 && c.Arg < UnitClasses.Count && TryGroup(c.Team, (UnitClass)c.Arg, c.Count) != null;
                case CommandType.AutoGroup:
                    td.AutoGroup = c.Arg != 0;
                    return true;
                case CommandType.Trade: return TryTrade(c.Team, c.Arg, c.Count);
                case CommandType.CancelTrain: return c.Arg > 0 ? TryCancelTrainAt(c.Team, c.Building, c.Arg - 1) : TryCancelTrain(c.Team, c.Building, c.Count);
                case CommandType.Demolish: return TryDemolish(c.Team, c.Building);
                case CommandType.Rally:
                    if (c.Building != 0)
                    {
                        var rb = Buildings.Find(x => x.Id == c.Building && x.Team == c.Team && !x.Destroyed);
                        if (rb == null) return false;
                        rb.HasRally = c.Arg != 0; rb.Rally = c.Pos;
                        return true;
                    }
                    td.HasRally = c.Arg != 0; td.Rally = c.Pos;
                    return true;
                case CommandType.Line: return ApplyLine(c);
                case CommandType.Formation:
                {
                    if (c.Arg < 0 || c.Arg > (int)FormationKind.Sparso) return false;
                    bool changed = false;
                    foreach (var r in CommandRegiments(c))
                        if (GameRules.FormationAllowed(r.Class, r.Archetype, (FormationKind)c.Arg)) { SetFormation(r, (FormationKind)c.Arg); changed = true; }
                    return changed;
                }
                case CommandType.Move:
                    if (c.Regiments.Length > 1) return ApplyArmyMove(c);
                    break;
                case CommandType.Merge:
                {
                    if (c.Regiments.Length < 2) return false;
                    var dst = Regiments.Find(x => x.Id == c.Regiments[0] && x.Team == c.Team && x.Alive > 0 && !x.Forming);
                    if (dst == null) return false;
                    int moved = 0;
                    for (int i = 1; i < c.Regiments.Length; i++)
                    {
                        var src = Regiments.Find(x => x.Id == c.Regiments[i] && x.Team == c.Team && x.Alive > 0 && !x.Forming);
                        if (src == null || src == dst || src.Class != dst.Class || Vec2.Distance(src.Centroid, dst.Centroid) > GameRules.MergeReach) continue;
                        moved += MergeRegiments(dst, src);
                    }
                    return moved > 0;
                }
            }
            bool any = false;
            foreach (var id in c.Regiments)
            {
                var r = Regiments.Find(x => x.Id == id && x.Team == c.Team && x.Alive > 0);
                if (r == null) continue;
                any = true;
                r.Hold = false; r.Patrol = false;
                switch (c.Type)
                {
                    case CommandType.Move: r.Order = new SimOrder { Active = true, Destination = c.Pos }; break;
                    case CommandType.Attack:
                    {
                        var t = Regiments.Find(x => x.Id == c.Arg && !Allied(x.Team, c.Team) && x.Alive > 0);
                        if (t == null) { any = false; break; }
                        Attack(r, t); break;
                    }
                    case CommandType.AttackBuilding:
                    {
                        var b = Buildings.Find(x => x.Id == c.Arg && !Allied(x.Team, c.Team) && !x.Destroyed);
                        if (b == null || Settings.BattleMode) { any = false; break; } // in battaglia campale gli edifici non contano
                        r.Order = new SimOrder { Active = true, Destination = b.Pos, TargetBuilding = b }; break;
                    }
                    case CommandType.Patrol:
                        r.Patrol = true; r.PatrolA = r.Centroid; r.PatrolB = c.Pos; r.PatrolToB = true;
                        r.Order = new SimOrder { Active = true, Destination = c.Pos }; break;
                    case CommandType.Stop: r.Order = new SimOrder { Active = false }; break;
                    case CommandType.Hold: r.Hold = true; r.HoldPos = r.Centroid; r.Order = new SimOrder { Active = false }; break;
                }
            }
            return any;
        }

        /// <summary>Reggimenti della squadra validi per un ordine (vivi, non in formazione), senza doppioni.</summary>
        List<SimRegiment> CommandRegiments(GameCommand c)
        {
            var list = new List<SimRegiment>();
            foreach (var id in c.Regiments)
            {
                var r = Regiments.Find(x => x.Id == id && x.Team == c.Team && x.Alive > 0 && !x.Forming);
                if (r != null && !list.Contains(r)) list.Add(r);
            }
            return list;
        }

        static void ClearStanding(SimRegiment r) { r.Hold = false; r.Patrol = false; }

        /// <summary>Nuova formazione: spaziatura e colonne si ricalcolano, i soldati raggiungono i nuovi posti.</summary>
        public static void SetFormation(SimRegiment r, FormationKind kind)
        {
            r.Kind = kind;
            r.Spacing = Formation.SpacingFor(r.Archetype, kind);
            r.Columns = Formation.ColumnsFor(Math.Max(1, r.FormationSize), r.Archetype, kind);
            r.Reform = true;
        }

        /// <summary>
        /// Movimento in armata: i reggimenti conservano la disposizione relativa attorno al punto d'arrivo e marciano alla velocità
        /// del più lento. Disposizioni sparse oltre <see cref="GameRules.ArmyMoveSpread"/> m si stringono in proporzione.
        /// </summary>
        /// <summary>Distanza minima (m) fra gli arrivi di un movimento in armata: sotto, si schiera su una griglia.</summary>
        const float MinArmyGap = 3.5f;

        bool ApplyArmyMove(GameCommand c)
        {
            var regs = CommandRegiments(c);
            if (regs.Count == 0) return false;
            var center = Vec2.Zero; float slow = float.MaxValue, spread = 0f;
            foreach (var r in regs) { center += r.Centroid; slow = Math.Min(slow, r.St.Speed); }
            center /= regs.Count;
            foreach (var r in regs) spread = Math.Max(spread, Vec2.Distance(r.Centroid, center));
            float k = spread > GameRules.ArmyMoveSpread ? GameRules.ArmyMoveSpread / spread : 1f;
            var dir = Vec2.NormalizeSafe(c.Pos - center, new Vec2(1f, 0f));
            var dest = new Vec2[regs.Count];
            for (int i = 0; i < regs.Count; i++) dest[i] = c.Pos + (regs[i].Centroid - center) * k;
            // Soldati singoli ammucchiati (appena usciti da un edificio): conservare la disposizione li farebbe arrivare uno sopra
            // l'altro. Se due arrivi distano meno di MinArmyGap si schierano su una griglia davanti al punto, nell'ordine in cui stanno.
            bool crowded = false;
            for (int i = 0; i < regs.Count && !crowded; i++)
                for (int j = i + 1; j < regs.Count; j++)
                    if (Vec2.DistanceSq(dest[i], dest[j]) < MinArmyGap * MinArmyGap) { crowded = true; break; }
            if (crowded)
            {
                var right = Formation.Right(dir);
                var order = new List<int>();
                for (int i = 0; i < regs.Count; i++) order.Add(i);
                order.Sort((a, b) =>
                {
                    float fa = Vec2.Dot(regs[a].Centroid - center, dir), fb = Vec2.Dot(regs[b].Centroid - center, dir);
                    if (Math.Abs(fa - fb) > 0.5f) return fb.CompareTo(fa); // i più avanti in prima fila
                    float ra = Vec2.Dot(regs[a].Centroid - center, right), rb = Vec2.Dot(regs[b].Centroid - center, right);
                    if (ra != rb) return ra.CompareTo(rb);
                    return regs[a].Id.CompareTo(regs[b].Id);
                });
                int cols = (int)Math.Ceiling(Math.Sqrt(regs.Count * 2f));
                float gap = MinArmyGap;
                foreach (var r in regs) if (r.Alive > 1) gap = Math.Max(gap, 2f * (0.5f * r.Columns * r.Spacing + 2f));
                for (int n = 0; n < order.Count; n++)
                {
                    int row = n / cols, col = n % cols;
                    int inRow = Math.Min(cols, order.Count - row * cols);
                    dest[order[n]] = c.Pos + right * ((col - (inRow - 1) * 0.5f) * gap) - dir * (row * gap);
                }
            }
            for (int i = 0; i < regs.Count; i++)
            {
                var r = regs[i];
                ClearStanding(r);
                r.Order = new SimOrder { Active = true, Destination = dest[i], SpeedLimit = slow, HasFacing = true, FinalFacing = dir };
            }
            return true;
        }

        /// <summary>
        /// Schieramento in linea: i reggimenti si dispongono lungo il segmento nell'ordine in cui stanno (proiezione sul segmento),
        /// ciascuno con lo spazio del proprio fronte; il fronte guarda dalla parte opposta a quella da cui arrivano.
        /// Un segmento più corto della somma dei fronti si allarga attorno al suo centro.
        /// </summary>
        bool ApplyLine(GameCommand c)
        {
            var regs = CommandRegiments(c);
            if (regs.Count == 0) return false;
            var along = Vec2.NormalizeSafe(c.Pos2 - c.Pos, new Vec2(1f, 0f));
            var mid = (c.Pos + c.Pos2) * 0.5f;
            var center = Vec2.Zero; foreach (var r in regs) center += r.Centroid; center /= regs.Count;
            var facing = Formation.Right(along);
            if (Vec2.Dot(facing, mid - center) < 0f) facing = -facing;
            regs.Sort((x, y) => Vec2.Dot(x.Centroid - mid, along).CompareTo(Vec2.Dot(y.Centroid - mid, along)));
            const float gap = 6f;
            float total = 0f;
            var widths = new float[regs.Count];
            for (int i = 0; i < regs.Count; i++) { widths[i] = Math.Max(1, regs[i].Columns) * regs[i].Spacing; total += widths[i] + (i > 0 ? gap : 0f); }
            float len = Math.Max(Vec2.Distance(c.Pos, c.Pos2), total);
            float extra = regs.Count > 1 ? (len - total) / (regs.Count - 1) : 0f;
            float x0 = -len * 0.5f;
            for (int i = 0; i < regs.Count; i++)
            {
                var r = regs[i];
                float x = x0 + widths[i] * 0.5f;
                ClearStanding(r);
                r.Order = new SimOrder { Active = true, Destination = mid + along * x, HasFacing = true, FinalFacing = facing };
                x0 += widths[i] + gap + extra;
            }
            return true;
        }

        /// <summary>Unità in corso annullata: rende tutto ciò che se n'è già consumato (il costo si paga man mano che avanza).</summary>
        void RefundTraining(int team, SimBuilding b)
        {
            var td = Teams[team];
            GameRules.UnitCost(td.Civ.Stats((UnitClass)b.Training), out float f, out float w, out float g);
            float paid = TrainPaidFraction(b);
            td.Food += f * paid; td.Wood += w * paid; td.Gold += g * paid; WoodSpent[team, SpentUnits] -= w * paid;
            b.Training = -1; b.TrainLeft = 0f; b.TrainTotal = 0f;
        }

        /// <summary>Frazione già pagata (e già fatta) dell'unità in addestramento.</summary>
        public static float TrainPaidFraction(SimBuilding b)
        {
            return b.Training < 0 || b.TrainTotal <= 0f ? 0f : Math.Clamp(1f - b.TrainLeft / b.TrainTotal, 0f, 1f);
        }

        /// <summary>Frazione già costruita (e già pagata) di un cantiere.</summary>
        public static float BuildPaidFraction(SimBuilding b)
        {
            return b.Complete || b.BuildTime <= 0f ? 1f : Math.Clamp(1f - b.BuildLeft / b.BuildTime, 0f, 1f);
        }

        /// <summary>Annulla l'addestramento: prima le unità in coda (non ancora pagate), poi quella in corso, che rende quanto già consumato.</summary>
        public bool TryCancelTrain(int team, ushort building, int count)
        {
            var b = Buildings.Find(x => x.Id == building && x.Team == team && !x.Destroyed);
            if (b == null || (b.TrainQueue.Count == 0 && b.Training < 0)) return false;
            int n = count <= 0 ? int.MaxValue : count;
            while (n > 0 && b.TrainQueue.Count > 0) { b.TrainQueue.RemoveAt(b.TrainQueue.Count - 1); n--; }
            if (n > 0 && b.Training >= 0)
            {
                RefundTraining(team, b);
            }
            return true;
        }

        /// <summary>Annulla una voce precisa: 0 = l'unità in addestramento (rimborsata), k ≥ 1 = la k-esima in coda (non ancora pagata).</summary>
        public bool TryCancelTrainAt(int team, ushort building, int slot)
        {
            var b = Buildings.Find(x => x.Id == building && x.Team == team && !x.Destroyed);
            if (b == null) return false;
            if (slot == 0)
            {
                if (b.Training < 0) return false;
                RefundTraining(team, b);
                return true;
            }
            if (slot - 1 >= b.TrainQueue.Count) return false;
            b.TrainQueue.RemoveAt(slot - 1);
            return true;
        }

        /// <summary>Demolisce un proprio edificio (non il Municipio). Un cantiere non finito restituisce parte del costo; un edificio finito nulla.</summary>
        public bool TryDemolish(int team, ushort building)
        {
            var b = Buildings.Find(x => x.Id == building && x.Team == team && !x.Destroyed);
            if (b == null || b.Kind == BuildingKind.Municipio || b.Demolished) return false;
            if (!b.Complete)
            {
                // Si rende parte di ciò che il cantiere ha già consumato
                float paid = BuildPaidFraction(b) * GameRules.DemolishRefund;
                Teams[team].Wood += b.CostWood * paid; Teams[team].Gold += b.CostGold * paid;
                WoodSpent[team, (int)b.Kind] -= b.CostWood * paid;
            }
            b.Demolished = true;
            b.Hp = 0f; // la rimozione avviene al prossimo aggiornamento dell'economia, come per gli edifici abbattuti
            return true;
        }

        /// <summary>
        /// Pattuglia, tieni la posizione e autoproduzione. Chiamato a ogni passo dopo l'economia.
        /// Pattuglia: a destinazione raggiunta e senza ordine attivo si torna all'altro punto. Tieni la posizione: se il reggimento si è
        /// spostato di oltre 40 m (inseguendo) e non è in combattimento, torna al punto.
        /// Addestramento: ogni edificio che addestra (Municipio, Caserma) produce una unità alla volta dalla sua coda o dall'autoproduzione.
        /// </summary>
        void CommandUpdate()
        {
            foreach (var r in Regiments)
            {
                if (r.Alive <= 0) continue;
                if (r.Patrol && !r.Order.Active && r.Mode != RegimentMode.Combattimento)
                {
                    r.PatrolToB = !r.PatrolToB;
                    r.Order = new SimOrder { Active = true, Destination = r.PatrolToB ? r.PatrolB : r.PatrolA };
                }
                else if (r.Hold && !r.Order.Active && r.Mode != RegimentMode.Combattimento && Vec2.Distance(r.Centroid, r.HoldPos) > 40f)
                    r.Order = new SimOrder { Active = true, Destination = r.HoldPos };
            }
            TrainingUpdate(_dt);
        }
    }
}
