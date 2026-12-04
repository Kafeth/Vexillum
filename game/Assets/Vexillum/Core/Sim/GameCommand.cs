using System;
using System.Collections.Generic;
using System.IO;

namespace Vexillum.Core.Sim
{
    public enum CommandType : byte
    {
        Move = 1, Attack = 2, AttackBuilding = 3, Patrol = 4, Stop = 5, Hold = 6,
        Recruit = 7, Build = 8, UpgradeTier = 9, UpgradeExtractor = 10, Research = 11, AutoProduce = 12,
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

        public static GameCommand Move(int team, ushort[] regs, Vec2 to) { return new GameCommand { Type = CommandType.Move, Team = team, Regiments = regs, Pos = to }; }
        public static GameCommand Attack(int team, ushort[] regs, ushort target) { return new GameCommand { Type = CommandType.Attack, Team = team, Regiments = regs, Arg = target }; }
        public static GameCommand AttackBuilding(int team, ushort[] regs, ushort building) { return new GameCommand { Type = CommandType.AttackBuilding, Team = team, Regiments = regs, Arg = building }; }
        public static GameCommand Patrol(int team, ushort[] regs, Vec2 to) { return new GameCommand { Type = CommandType.Patrol, Team = team, Regiments = regs, Pos = to }; }
        public static GameCommand Stop(int team, ushort[] regs) { return new GameCommand { Type = CommandType.Stop, Team = team, Regiments = regs }; }
        public static GameCommand Hold(int team, ushort[] regs) { return new GameCommand { Type = CommandType.Hold, Team = team, Regiments = regs }; }
        public static GameCommand Recruit(int team, UnitClass c) { return new GameCommand { Type = CommandType.Recruit, Team = team, Arg = (int)c }; }
        public static GameCommand Build(int team, BuildingKind k, Vec2 at) { return new GameCommand { Type = CommandType.Build, Team = team, Arg = (int)k, Pos = at }; }
        public static GameCommand UpgradeTier(int team) { return new GameCommand { Type = CommandType.UpgradeTier, Team = team }; }
        public static GameCommand UpgradeExtractor(int team, ushort building) { return new GameCommand { Type = CommandType.UpgradeExtractor, Team = team, Arg = building }; }
        public static GameCommand Research(int team, int line) { return new GameCommand { Type = CommandType.Research, Team = team, Arg = line }; }
        /// <summary>Autoproduzione di una classe (una unità alla volta); -1 la spegne.</summary>
        public static GameCommand AutoProduce(int team, int cls) { return new GameCommand { Type = CommandType.AutoProduce, Team = team, Arg = cls }; }

        public byte[] ToBytes()
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)Type); w.Write((byte)Team); w.Write(Tick);
                w.Write((ushort)Regiments.Length);
                foreach (var r in Regiments) w.Write(r);
                w.Write(Pos.X); w.Write(Pos.Y); w.Write(Pos2.X); w.Write(Pos2.Y); w.Write(Arg);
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
                c.Pos = new Vec2(r.ReadSingle(), r.ReadSingle()); c.Pos2 = new Vec2(r.ReadSingle(), r.ReadSingle()); c.Arg = r.ReadInt32();
                return c;
            }
        }
    }

    public sealed partial class SimMatch
    {
        /// <summary>Esegue un comando di giocatore. Falso se non valido (reggimento non della squadra, risorse insufficienti, ecc.).</summary>
        public bool Apply(GameCommand c)
        {
            if (c.Team < 0 || c.Team > 1 || Teams[c.Team].Eliminated) return false;
            var td = Teams[c.Team];
            switch (c.Type)
            {
                case CommandType.Recruit: return TryRecruit(c.Team, (UnitClass)c.Arg);
                case CommandType.Build: return TryPlace(c.Team, (BuildingKind)c.Arg, c.Pos) != null;
                case CommandType.UpgradeTier: return TryUpgradeTier(c.Team);
                case CommandType.Research: return TryResearch(c.Team, c.Arg);
                case CommandType.UpgradeExtractor:
                {
                    var b = Buildings.Find(x => x.Id == c.Arg && x.Team == c.Team);
                    return b != null && TryUpgradeExtractor(c.Team, b);
                }
                case CommandType.AutoProduce:
                    if (c.Arg >= 0 && (c.Arg >= UnitClasses.Count || td.Civ.Stats((UnitClass)c.Arg).Tier > td.Tier)) return false;
                    td.AutoClass = c.Arg;
                    return true;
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
                        var t = Regiments.Find(x => x.Id == c.Arg && x.Team != c.Team && x.Alive > 0);
                        if (t == null) { any = false; break; }
                        Attack(r, t); break;
                    }
                    case CommandType.AttackBuilding:
                    {
                        var b = Buildings.Find(x => x.Id == c.Arg && x.Team != c.Team && !x.Destroyed);
                        if (b == null) { any = false; break; }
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

        /// <summary>
        /// Pattuglia, tieni la posizione e autoproduzione. Chiamato a ogni passo dopo l'economia.
        /// Pattuglia: a destinazione raggiunta e senza ordine attivo si torna all'altro punto. Tieni la posizione: se il reggimento si è
        /// spostato di oltre 40 m (inseguendo) e non è in combattimento, torna al punto.
        /// Autoproduzione: quando la coda è vuota addestra un'altra unità della classe scelta, se può permettersela: mai più di una alla volta.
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
            for (int t = 0; t < 2; t++)
            {
                var td = Teams[t];
                if (td.AutoClass >= 0 && td.Queue.Count == 0 && !td.Eliminated && !td.Municipio.Destroyed)
                    TryRecruit(t, (UnitClass)td.AutoClass);
            }
        }
    }
}
