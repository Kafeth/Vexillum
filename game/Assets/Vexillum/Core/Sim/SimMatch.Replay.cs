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
            foreach (var r in Regions)
            {
                f.Regions.Add(new RegionSample
                {
                    Owner = r.Owner < 0 ? ReplayFormat.NoTeam : (byte)r.Owner,
                    CapturingTeam = r.CapturingTeam < 0 ? ReplayFormat.NoTeam : (byte)r.CapturingTeam,
                    Progress = ReplayFormat.ToUnit(r.Progress, 1f),
                    Flags = RegionSample.MakeFlags(r.Farms, r.FarmBuildLeft > 0f),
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
