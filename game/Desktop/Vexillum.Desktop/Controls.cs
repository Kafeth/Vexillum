using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    /// <summary>Mouse e tastiera: telecamera, selezione, ordini ai reggimenti, piazzamento degli edifici, gruppi di controllo.</summary>
    public sealed class Controls
    {
        public readonly List<ushort> Selected = new List<ushort>();
        public ushort SelectedBuilding;
        /// <summary>Reggimento nemico sotto ispezione (solo informazioni).</summary>
        public ushort Inspected;
        public int PlaceKind = -1;
        /// <summary>Menu di costruzione aperto col clic destro: punto della finestra (pixel reali) dove compare; null se chiuso.</summary>
        public Vector2? BuildPopup;
        public bool ShowHelp;
        public Action OpenMenu;
        public bool IsDraggingWorld { get { return _dragging; } }

        readonly List<ushort>[] _groups = new List<ushort>[10];
        bool _dragging;
        Vector2 _dragStart;
        bool _rightDown, _rightLine;
        Vector2 _rightStart;
        Vec2 _lineFrom, _lineTo;
        double _lastClickTime;
        ushort _lastClickReg;
        double _lastGroupTime;
        int _lastGroupKey = -1;
        Vector2 _midLast;

        public Controls() { for (int i = 0; i < _groups.Length; i++) _groups[i] = new List<ushort>(); }

        public void Reset()
        {
            Selected.Clear();
            SelectedBuilding = 0;
            Inspected = 0;
            PlaceKind = -1;
            BuildPopup = null;
            _dragging = false;
            _rightDown = false;
            foreach (var g in _groups) g.Clear();
        }

        // ───────────── Aiuti ─────────────

        public static SimBuilding FindBuilding(SimMatch match, ushort id)
        {
            foreach (var b in match.Buildings) if (b.Id == id && !b.Destroyed) return b;
            return null;
        }

        public static SimRegiment FindRegiment(SimMatch match, ushort id)
        {
            foreach (var r in match.Regiments) if (r.Id == id && r.Alive > 0) return r;
            return null;
        }

        public ushort[] OwnSelected(SimMatch match)
        {
            var list = new List<ushort>();
            foreach (var id in Selected)
            {
                var r = FindRegiment(match, id);
                if (r != null && r.Team == Session.PlayerTeam && !r.Forming) list.Add(id);
            }
            return list.ToArray();
        }

        void Prune(SimMatch match)
        {
            Selected.RemoveAll(id => FindRegiment(match, id) == null || FindRegiment(match, id).Team != Session.PlayerTeam);
            if (SelectedBuilding != 0 && FindBuilding(match, SelectedBuilding) == null) SelectedBuilding = 0;
            if (Inspected != 0 && FindRegiment(match, Inspected) == null) Inspected = 0;
        }

        public void SelectRegiment(ushort id, bool add)
        {
            if (!add) Selected.Clear();
            if (Selected.Contains(id)) { if (add) Selected.Remove(id); }
            else Selected.Add(id);
            SelectedBuilding = 0;
            Inspected = 0;
        }

        public void SelectBuilding(ushort id)
        {
            Selected.Clear();
            SelectedBuilding = id;
            Inspected = 0;
        }

        public void CenterOnSelection(SimMatch match, WorldView view)
        {
            var own = OwnSelected(match);
            if (own.Length > 0)
            {
                var sum = Vec2.Zero;
                foreach (var id in own) sum += FindRegiment(match, id).Centroid;
                view.CenterOn(sum / own.Length);
            }
            else if (SelectedBuilding != 0)
            {
                var b = FindBuilding(match, SelectedBuilding);
                if (b != null) view.CenterOn(b.Pos);
            }
            else view.CenterOn(match.Teams[Session.PlayerTeam].CapitalPos);
        }

        // ───────────── Selezione per posizione ─────────────

        public SimRegiment PickRegiment(SimMatch match, WorldView view, Vector2 screen)
        {
            SimRegiment best = null;
            float bestScore = float.MaxValue;
            foreach (var r in match.Regiments)
            {
                if (r.Alive <= 0 || !view.IsRegimentVisible(r)) continue;
                var c = view.ToScreen(r.Centroid);
                float d = Vector2.Distance(c, screen);
                float rad = WorldView.RegimentRadius(r) * view.PixelsPerMeter(r.Centroid.X, r.Centroid.Y);
                float score = float.MaxValue;
                if (d <= rad) score = d;
                if (d < 22f) score = Math.Min(score, d * 0.5f);
                if (score < bestScore) { bestScore = score; best = r; }
            }
            return best;
        }

        public SimBuilding PickBuilding(SimMatch match, WorldView view, Vector2 screen)
        {
            var p = view.ToWorld(screen);
            SimBuilding best = null;
            float bestD = float.MaxValue;
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !view.IsBuildingVisible(b)) continue;
                float d = Vec2.Distance(b.Pos, p);
                if (d <= b.Radius + 4f && d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        // ───────────── Aggiornamento ─────────────

        public void Update(Session session, WorldView view, float frameSeconds)
        {
            var match = session.Match;
            if (match == null) return;
            Prune(match);
            var mouse = Ui.ScreenMouse;
            bool overUi = Ui.OverUi(mouse);
            int team = Session.PlayerTeam;
            bool human = Session.Human(match);

            // Telecamera: tastiera, trascinamento col tasto centrale, rotellina
            float speed = 520f / view.Zoom * frameSeconds;
            float fwd = 0f, rgt = 0f;
            if (Raylib.IsKeyDown(KeyboardKey.A) || Raylib.IsKeyDown(KeyboardKey.Left)) rgt -= speed;
            if (Raylib.IsKeyDown(KeyboardKey.D) || Raylib.IsKeyDown(KeyboardKey.Right)) rgt += speed;
            if (Raylib.IsKeyDown(KeyboardKey.W) || Raylib.IsKeyDown(KeyboardKey.Up)) fwd += speed;
            if (Raylib.IsKeyDown(KeyboardKey.S) || Raylib.IsKeyDown(KeyboardKey.Down)) fwd -= speed;
            if (fwd != 0f || rgt != 0f) view.Move(fwd, rgt);
            if (Raylib.IsKeyDown(KeyboardKey.Q)) view.Rotate(-1.4f * frameSeconds);
            if (Raylib.IsKeyDown(KeyboardKey.E)) view.Rotate(1.4f * frameSeconds);
            if (Raylib.IsMouseButtonPressed(MouseButton.Middle)) _midLast = mouse;
            if (Raylib.IsMouseButtonDown(MouseButton.Middle)) { view.Pan(mouse.X - _midLast.X, mouse.Y - _midLast.Y); _midLast = mouse; }
            float wheel = Raylib.GetMouseWheelMove();
            if (wheel != 0f && !overUi) view.ZoomAt(mouse, MathF.Pow(1.18f, wheel));
            view.ClampCamera();

            // Tasti generali
            if (!session.Online)
            {
                if (Raylib.IsKeyPressed(KeyboardKey.P)) session.Paused = !session.Paused;
                if (Raylib.IsKeyPressed(KeyboardKey.Equal) || Raylib.IsKeyPressed(KeyboardKey.KpAdd)) session.Speed = NextSpeed(session.Speed, +1);
                if (Raylib.IsKeyPressed(KeyboardKey.Minus) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract)) session.Speed = NextSpeed(session.Speed, -1);
            }
            if (Raylib.IsKeyPressed(KeyboardKey.F2)) view.FogOff = !view.FogOff;
            if (Raylib.IsKeyPressed(KeyboardKey.F1)) ShowHelp = !ShowHelp;
            if (Raylib.IsKeyPressed(KeyboardKey.Space)) CenterOnSelection(match, view);
            if (Raylib.IsKeyPressed(KeyboardKey.Escape))
            {
                if (PlaceKind >= 0) PlaceKind = -1;
                else if (BuildPopup != null) BuildPopup = null;
                else if (ShowHelp) ShowHelp = false;
                else if (Selected.Count > 0 || SelectedBuilding != 0) { Selected.Clear(); SelectedBuilding = 0; }
                else OpenMenu?.Invoke();
            }
            if (!human) { view.GhostKind = -1; return; }

            var own = OwnSelected(match);
            if (own.Length > 0)
            {
                if (Raylib.IsKeyPressed(KeyboardKey.H)) session.Issue(GameCommand.Hold(team, own));
                if (Raylib.IsKeyPressed(KeyboardKey.X)) session.Issue(GameCommand.Stop(team, own));
                if (Raylib.IsKeyPressed(KeyboardKey.M) && own.Length > 1) session.Issue(GameCommand.Merge(team, own));
            }
            if (Raylib.IsKeyPressed(KeyboardKey.Delete) && SelectedBuilding != 0)
            {
                var b = FindBuilding(match, SelectedBuilding);
                if (b != null && b.Team == team && b.Kind != BuildingKind.Municipio) session.Issue(GameCommand.Demolish(team, b.Id));
            }
            for (int k = 0; k <= 9; k++)
            {
                if (!Raylib.IsKeyPressed(KeyboardKey.Zero + k)) continue;
                bool ctrl = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
                if (ctrl)
                {
                    _groups[k].Clear();
                    _groups[k].AddRange(own);
                    session.Notify("Gruppo " + k + ": " + _groups[k].Count + " reggimenti.", true);
                }
                else if (_groups[k].Count > 0)
                {
                    Selected.Clear();
                    Selected.AddRange(_groups[k]);
                    SelectedBuilding = 0;
                    if (_lastGroupKey == k && Raylib.GetTime() - _lastGroupTime < 0.4) CenterOnSelection(match, view);
                    _lastGroupKey = k;
                    _lastGroupTime = Raylib.GetTime();
                }
            }

            if (PlaceKind >= 0) BuildPopup = null;
            if (PlaceKind >= 0) { Placement(session, view, match, overUi); return; }
            // Un clic sul mondo fuori dal menu di costruzione lo chiude
            if (BuildPopup != null && !overUi && (Raylib.IsMouseButtonPressed(MouseButton.Left) || Raylib.IsMouseButtonPressed(MouseButton.Middle))) BuildPopup = null;
            view.GhostKind = -1;
            bool shift = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);

            // Tasto sinistro: clic o riquadro di selezione
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) && !overUi && !Ui.ClickUsed) { _dragging = true; _dragStart = mouse; }
            if (_dragging && Raylib.IsMouseButtonReleased(MouseButton.Left))
            {
                _dragging = false;
                if (Vector2.Distance(_dragStart, mouse) < 6f) LeftClick(session, view, match, mouse, shift);
                else BoxSelect(match, view, _dragStart, mouse, shift);
            }

            // Tasto destro: ordine, oppure trascinamento = linea di battaglia
            if (Raylib.IsMouseButtonPressed(MouseButton.Right) && !overUi) { _rightDown = true; _rightLine = false; _rightStart = mouse; }
            if (_rightDown)
            {
                if (Raylib.IsMouseButtonDown(MouseButton.Right) && own.Length > 0 && Vector2.Distance(_rightStart, mouse) > 28f)
                {
                    _rightLine = true;
                    _lineFrom = view.ToWorld(_rightStart);
                    _lineTo = view.ToWorld(mouse);
                }
                if (Raylib.IsMouseButtonReleased(MouseButton.Right))
                {
                    _rightDown = false;
                    if (_rightLine && own.Length > 0) session.Issue(GameCommand.Line(team, own, _lineFrom, _lineTo));
                    else RightClick(session, view, match, mouse);
                    _rightLine = false;
                }
            }
        }

        static float NextSpeed(float current, int dir)
        {
            var s = Session.Speeds;
            int i = 0;
            for (int k = 0; k < s.Length; k++) if (Math.Abs(s[k] - current) < 0.01f) i = k;
            return s[Math.Clamp(i + dir, 0, s.Length - 1)];
        }

        void LeftClick(Session session, WorldView view, SimMatch match, Vector2 mouse, bool shift)
        {
            var r = PickRegiment(match, view, mouse);
            if (r != null)
            {
                if (r.Team == Session.PlayerTeam)
                {
                    // Doppio clic: tutti i reggimenti della stessa classe visibili sullo schermo
                    if (_lastClickReg == r.Id && Raylib.GetTime() - _lastClickTime < 0.35)
                    {
                        if (!shift) Selected.Clear();
                        foreach (var o in match.Regiments)
                        {
                            if (o.Team != Session.PlayerTeam || o.Alive <= 0 || o.Class != r.Class || o.Forming) continue;
                            var sp = view.ToScreen(o.Centroid);
                            if (sp.X < 0 || sp.Y < 0 || sp.X > Raylib.GetScreenWidth() || sp.Y > Raylib.GetScreenHeight()) continue;
                            if (!Selected.Contains(o.Id)) Selected.Add(o.Id);
                        }
                        SelectedBuilding = 0;
                    }
                    else if (!r.Forming) SelectRegiment(r.Id, shift);
                    _lastClickReg = r.Id;
                    _lastClickTime = Raylib.GetTime();
                }
                else
                {
                    Selected.Clear(); SelectedBuilding = 0; Inspected = r.Id;
                }
                return;
            }
            var b = PickBuilding(match, view, mouse);
            if (b != null)
            {
                if (b.Team == Session.PlayerTeam) SelectBuilding(b.Id);
                else { Selected.Clear(); SelectedBuilding = b.Id; Inspected = 0; }
                return;
            }
            if (!shift) { Selected.Clear(); SelectedBuilding = 0; Inspected = 0; }
        }

        void BoxSelect(SimMatch match, WorldView view, Vector2 a, Vector2 b, bool shift)
        {
            var rect = new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            if (!shift) Selected.Clear();
            SelectedBuilding = 0;
            Inspected = 0;
            foreach (var r in match.Regiments)
            {
                if (r.Team != Session.PlayerTeam || r.Alive <= 0 || r.Forming) continue;
                if (Ui.Contains(rect, view.ToScreen(r.Centroid)) && !Selected.Contains(r.Id)) Selected.Add(r.Id);
            }
        }

        void RightClick(Session session, WorldView view, SimMatch match, Vector2 mouse)
        {
            int team = Session.PlayerTeam;
            var own = OwnSelected(match);
            var at = view.ToWorld(mouse);
            if (own.Length == 0)
            {
                // Edificio proprio selezionato: punto di raduno dei nuovi reggimenti
                var sb = SelectedBuilding != 0 ? FindBuilding(match, SelectedBuilding) : null;
                if (sb != null && sb.Team == team)
                {
                    session.Issue(GameCommand.Rally(team, at));
                    session.Notify("Punto di raduno fissato.", true);
                }
                // Niente di proprio selezionato: menu di costruzione accanto al puntatore
                else if (!match.Settings.BattleMode) BuildPopup = mouse;
                return;
            }
            var target = PickRegiment(match, view, mouse);
            if (target != null && target.Team != team) { session.Issue(GameCommand.Attack(team, own, target.Id)); return; }
            var b = PickBuilding(match, view, mouse);
            if (b != null && b.Team != team) { session.Issue(GameCommand.AttackBuilding(team, own, b.Id)); return; }
            if (Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl)) session.Issue(GameCommand.Patrol(team, own, at));
            else session.Issue(GameCommand.Move(team, own, at));
        }

        // ───────────── Costruzione ─────────────

        void Placement(Session session, WorldView view, SimMatch match, bool overUi)
        {
            int team = Session.PlayerTeam;
            var kind = (BuildingKind)PlaceKind;
            if (Raylib.IsMouseButtonPressed(MouseButton.Right)) { PlaceKind = -1; view.GhostKind = -1; return; }
            var pos = view.ToWorld(Ui.ScreenMouse);
            // Estrattori: aggancio al giacimento libero più vicino
            if (kind == BuildingKind.Segheria || kind == BuildingKind.Miniera)
            {
                var want = kind == BuildingKind.Segheria ? DepositKind.Legno : DepositKind.Oro;
                float best = 40f * 40f;
                for (int i = 0; i < match.Map.Deposits.Length; i++)
                {
                    var d = match.Map.Deposits[i];
                    if (d.Kind != want || match.DepositOwner[i] != null) continue;
                    float d2 = Vec2.DistanceSq(new Vec2(d.X, d.Z), pos);
                    if (d2 < best) { best = d2; pos = new Vec2(d.X, d.Z); }
                }
            }
            bool valid = match.CanPlace(team, kind, pos, out _) && Hud.CanAffordBuilding(match, kind);
            view.GhostKind = PlaceKind;
            view.GhostPos = pos;
            view.GhostValid = valid;
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) && !overUi && !Ui.ClickUsed)
            {
                session.Issue(GameCommand.Build(team, kind, pos));
                if (!(Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift))) { PlaceKind = -1; view.GhostKind = -1; }
            }
        }

        // ───────────── Sovrapposizioni ─────────────

        public void DrawOverlay(WorldView view)
        {
            if (_dragging)
            {
                var m = Ui.ScreenMouse;
                if (Vector2.Distance(_dragStart, m) >= 6f)
                {
                    var rect = new Rectangle(Math.Min(_dragStart.X, m.X), Math.Min(_dragStart.Y, m.Y), Math.Abs(_dragStart.X - m.X), Math.Abs(_dragStart.Y - m.Y));
                    Raylib.DrawRectangleRec(rect, new Color(255, 255, 255, 28));
                    Raylib.DrawRectangleLinesEx(rect, 1f, new Color(255, 255, 255, 200));
                }
            }
            if (_rightLine)
            {
                var a = view.ToScreen(_lineFrom); var b = view.ToScreen(_lineTo);
                Raylib.DrawLineEx(a, b, 3f, new Color(255, 230, 120, 200));
                Raylib.DrawCircleV(a, 4f, Ui.Accent); Raylib.DrawCircleV(b, 4f, Ui.Accent);
            }
        }
    }
}
