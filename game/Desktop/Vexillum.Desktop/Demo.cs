using System;
using System.Collections.Generic;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    /// <summary>Azioni di prova (--demo): un giocatore automatico che usa gli stessi comandi dell'interfaccia, per verificare il gioco senza mouse.</summary>
    public sealed class Demo
    {
        readonly Session _s; readonly Controls _c; readonly WorldView _v; readonly Hud _h;
        int _stage;
        double _nextAt;

        public Demo(Session s, Controls c, WorldView v, Hud h) { _s = s; _c = c; _v = v; _h = h; }

        public void Present() { }

        public void Tick()
        {
            var m = _s.Match;
            if (m == null || m.Over) return;
            int t = Session.PlayerTeam;
            var td = m.Teams[t];
            if (m.Time < _nextAt) return;
            _nextAt = m.Time + 5;
            // Fasi semplici: fattorie, fanteria, raggruppa, segheria, marcia
            if (_stage == 0)
            {
                var c = td.CapitalPos;
                int dir = m.Map.StartX[t] < 0 ? 1 : -1;
                for (int i = 0; i < 3; i++)
                    _s.Issue(GameCommand.Build(t, BuildingKind.Fattoria, new Vec2(c.X + dir * (22 + i * 14), c.Y + 26)));
                _s.Issue(GameCommand.AutoGroup(t, true));
                _stage = 1;
            }
            else if (_stage == 1)
            {
                var b = td.Municipio;
                if (b != null)
                {
                    _s.Issue(GameCommand.Train(t, b.Id, UnitClass.FanteriaLeggera, 12));
                    _s.Issue(GameCommand.Train(t, b.Id, UnitClass.Arcieri, 8));
                }
                _stage = 2;
            }
            else if (_stage == 2 && m.Time > 90)
            {
                var regs = new List<ushort>();
                foreach (var r in m.Regiments) if (r.Team == t && r.Alive > 0 && !r.Forming) regs.Add(r.Id);
                if (regs.Count > 0)
                {
                    _c.Selected.Clear(); _c.Selected.AddRange(regs); _c.SelectedBuilding = 0;
                    var e = m.Teams[m.PrimaryFoe(t)].CapitalPos;
                    var c = td.CapitalPos;
                    _s.Issue(GameCommand.Move(t, regs.ToArray(), new Vec2((c.X + e.X) * 0.5f, (c.Y + e.Y) * 0.5f)));
                    _stage = 3;
                }
            }
        }
    }
}
