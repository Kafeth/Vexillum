using System;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>Riempie un'istantanea del replay con lo stato corrente (stesso contenuto del registratore Unity).</summary>
        public void FillFrame(ReplayFrame f)
        {
            f.Clear();
            f.Time = Time;
            foreach (var b in Buildings)
            {
                f.Buildings.Add(new BuildingSample
                {
                    Id = b.Id, Team = (byte)b.Team, Kind = (byte)b.Kind,
                    X = ReplayFormat.ToCoord(b.Pos.X), Z = ReplayFormat.ToCoord(b.Pos.Y),
                    Hp = ReplayFormat.ToUnit(Math.Max(0f, b.Hp), b.MaxHp),
                    Flags = (byte)((b.Complete ? 0 : 1) | ((b.Level - 1) << 1) | ((b.UpgradeTo > 0 || (b.Kind == BuildingKind.Fabbro && Teams[b.Team].ResearchLine >= 0)) ? 8 : 0)),
                });
            }
            foreach (var t in Teams)
                f.Teams.Add(new TeamSample { Food = t.Food, Wood = t.Wood, Gold = t.Gold, Flags = TeamSample.MakeFlags(t.Eliminated, t.Tier, t.TierTimeLeft > 0f) });
            foreach (var r in Regiments)
            {
                if (r.Alive <= 0) continue;
                f.Regiments.Add(new RegimentSample
                {
                    Id = r.Id, Team = (byte)r.Team, UnitClass = (byte)r.Class, Mode = (byte)r.Mode,
                    Soldiers = (ushort)Math.Min(r.Alive, 65535), MaxSoldiers = (ushort)Math.Min(r.MaxSoldiers, 65535),
                    X = ReplayFormat.ToCoord(r.Centroid.X), Z = ReplayFormat.ToCoord(r.Centroid.Y),
                    Facing = ReplayFormat.ToAngle(Formation.HeadingOf(r.Facing)),
                    TargetX = ReplayFormat.ToCoord(r.Anchor.X), TargetZ = ReplayFormat.ToCoord(r.Anchor.Y),
                });
            }
            for (int i = 0; i < _n; i++)
            {
                f.Soldiers.Add(new SoldierSample
                {
                    Id = _id[i], X = ReplayFormat.ToCoord(_px[i]), Z = ReplayFormat.ToCoord(_py[i]),
                    Regiment = _reg[i].Id, Health = ReplayFormat.ToUnit(_hp[i], _reg[i].St.Health),
                });
            }
        }
    }
}
