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
        /// <summary>Lavoratori propri selezionati.</summary>
        public readonly List<ushort> SelectedWorkers = new List<ushort>();
        /// <summary>Ultimo ordine dato (per il segno a terra che conferma il clic).</summary>
        public Vec2 OrderMark;
        public double OrderMarkTime = -10;
        public bool OrderMarkAttack;
        int _idleCursor;
        public ushort SelectedBuilding;
        /// <summary>Altri edifici propri dello stesso tipo presi col riquadro insieme a <see cref="SelectedBuilding"/> (lui compreso): l'addestramento si distribuisce fra tutti.</summary>
        public readonly List<ushort> SameBuildings = new List<ushort>();
        /// <summary>Reggimento nemico sotto ispezione (solo informazioni).</summary>
        public ushort Inspected;
        public int PlaceKind = -1;
        /// <summary>Livello dell'edificio da posare: 2 = Segheria o Miniera avanzata.</summary>
        public int PlaceLevel = 1;
        /// <summary>Perché l'edificio non si può posare sotto il puntatore (null se si può).</summary>
        public string PlaceProblemText;
        /// <summary>Menu di costruzione aperto col clic destro: punto della finestra (pixel reali) dove compare; null se chiuso.</summary>
        public Vector2? BuildPopup;
        public bool ShowHelp;
        public Action OpenMenu;
        /// <summary>Chiede conferma della demolizione (pannello del Hud).</summary>
        public Action<ushort> RequestDemolish;
        public bool IsDraggingWorld { get { return _dragging; } }

        readonly List<ushort>[] _groups = new List<ushort>[10];
        readonly List<ushort>[] _workerGroups = new List<ushort>[10];
        bool _dragging;
        Vector2 _dragStart;
        bool _rightDown, _rightLine;
        Vector2 _rightStart;
        Vec2 _lineFrom, _lineTo;
        double _lastClickTime;
        ushort _lastClickReg, _lastClickWorker;
        double _lastGroupTime;
        int _lastGroupKey = -1;
        Vector2 _midLast;

        /// <summary>Esiste almeno un gruppo di controllo assegnato (per il tutorial).</summary>
        public bool AnyGroup { get { foreach (var g in _groups) if (g.Count > 0) return true; return false; } }

        public Controls() { for (int i = 0; i < _groups.Length; i++) { _groups[i] = new List<ushort>(); _workerGroups[i] = new List<ushort>(); } }

        public void Reset()
        {
            Selected.Clear();
            SelectedWorkers.Clear();
            SelectedBuilding = 0;
            Inspected = 0;
            PlaceKind = -1;
            BuildPopup = null;
            _dragging = false;
            _rightDown = false;
            foreach (var g in _groups) g.Clear();
            foreach (var g in _workerGroups) g.Clear();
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

        public ushort[] OwnWorkers(SimMatch match)
        {
            var list = new List<ushort>();
            foreach (var id in SelectedWorkers)
            {
                var w = match.FindWorker(id);
                if (w != null && w.Team == Session.PlayerTeam) list.Add(id);
            }
            return list.ToArray();
        }

        public void ClearSelection() { Selected.Clear(); SelectedWorkers.Clear(); SelectedBuilding = 0; SameBuildings.Clear(); Inspected = 0; }

        void Mark(Vec2 p, bool attack) { OrderMark = p; OrderMarkTime = Raylib.GetTime(); OrderMarkAttack = attack; Audio.Play(Sfx.Order, 0.7f, 0.95f + (float)(Raylib.GetTime() % 0.1)); }

        void Prune(SimMatch match)
        {
            SelectedWorkers.RemoveAll(id => match.FindWorker(id) == null || match.FindWorker(id).Team != Session.PlayerTeam);
            Selected.RemoveAll(id => FindRegiment(match, id) == null || FindRegiment(match, id).Team != Session.PlayerTeam);
            if (SelectedBuilding != 0 && FindBuilding(match, SelectedBuilding) == null) SelectedBuilding = 0;
            SameBuildings.RemoveAll(id => FindBuilding(match, id) == null);
            if (SelectedBuilding == 0) { if (SameBuildings.Count > 0) SelectedBuilding = SameBuildings[0]; }
            if (Inspected != 0 && FindRegiment(match, Inspected) == null) Inspected = 0;
        }

        public void SelectRegiment(ushort id, bool add)
        {
            if (!add) { Selected.Clear(); SelectedWorkers.Clear(); }
            if (Selected.Contains(id)) { if (add) Selected.Remove(id); }
            else Selected.Add(id);
            SelectedBuilding = 0; SameBuildings.Clear();
            Inspected = 0;
        }

        public void SelectBuilding(ushort id)
        {
            Selected.Clear();
            SelectedWorkers.Clear();
            SelectedBuilding = id;
            SameBuildings.Clear();
            Inspected = 0;
        }

        /// <summary>Seleziona il prossimo lavoratore libero e ci porta la vista.</summary>
        public bool NextIdleWorker(SimMatch match, WorldView view)
        {
            var idle = new List<SimWorker>();
            foreach (var w in match.Workers) if (w.Team == Session.PlayerTeam && !w.Dead && w.State == WorkerState.Idle) idle.Add(w);
            if (idle.Count == 0) return false;
            var pick = idle[_idleCursor++ % idle.Count];
            ClearSelection();
            SelectedWorkers.Add(pick.Id);
            view.CenterOn(pick.Pos);
            Audio.Play(Sfx.Worker, 0.6f);
            return true;
        }

        public void CenterOnSelection(SimMatch match, WorldView view)
        {
            var own = OwnSelected(match);
            var ws = OwnWorkers(match);
            if (own.Length == 0 && ws.Length > 0)
            {
                var sum = Vec2.Zero;
                foreach (var id in ws) sum += match.FindWorker(id).Pos;
                view.CenterOn(sum / ws.Length);
            }
            else if (own.Length > 0)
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

        public SimWorker PickWorker(SimMatch match, WorldView view, Vector2 screen, bool ownOnly)
        {
            SimWorker best = null;
            float bd = 16f;
            foreach (var w in match.Workers)
            {
                if (w.Dead || (ownOnly && w.Team != Session.PlayerTeam) || !view.IsWorkerVisible(w)) continue;
                float d = Vector2.Distance(view.ToScreenUp(w.Pos.X, w.Pos.Y, 1.2f), screen);
                float rad = Math.Max(10f, 1.6f * view.PixelsPerMeter(w.Pos.X, w.Pos.Y));
                if (d < rad && d < bd) { bd = d; best = w; }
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
                if (d <= b.Radius * WorldView.VisualMul(b.Kind) + 4f && d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        // ───────────── Aggiornamento ─────────────

        /// <summary>Esc nel pannello comandi: torna dal sottomenu alla pagina principale (vero se c'era un sottomenu).</summary>
        public Func<bool> CardBack;

        public void Update(Session session, WorldView view, float frameSeconds)
        {
            var match = session.Match;
            if (match == null) return;
            Prune(match);
            var mouse = Ui.ScreenMouse;
            bool overUi = Ui.OverUi(mouse);
            int team = Session.PlayerTeam;
            bool human = Session.Human(match);

            // Telecamera: tastiera, bordi dello schermo, trascinamento col tasto centrale, rotellina
            float speed = 520f / view.Zoom * frameSeconds;
            float fwd = 0f, rgt = 0f;
            float ks = speed * Settings.CameraSpeed / 100f;
            {
                if (Settings.Down(KeyAction.CamLeft) || Raylib.IsKeyDown(KeyboardKey.Left)) rgt -= ks;
                if (Settings.Down(KeyAction.CamRight) || Raylib.IsKeyDown(KeyboardKey.Right)) rgt += ks;
                if (Settings.Down(KeyAction.CamForward) || Raylib.IsKeyDown(KeyboardKey.Up)) fwd += ks;
                if (Settings.Down(KeyAction.CamBack) || Raylib.IsKeyDown(KeyboardKey.Down)) fwd -= ks;
            }
            if (Settings.EdgeScroll && Raylib.IsWindowFocused() && !_dragging && !Raylib.IsMouseButtonDown(MouseButton.Middle))
            {
                float es = speed * Settings.EdgeScrollSpeed / 100f;
                int sw = Raylib.GetScreenWidth(), sh = Raylib.GetScreenHeight();
                const float edge = 4f;
                var m = Raylib.GetMousePosition();
                if (m.X >= 0 && m.Y >= 0 && m.X < sw && m.Y < sh)
                {
                    if (m.X <= edge) rgt -= es; else if (m.X >= sw - 1 - edge) rgt += es;
                    if (m.Y <= edge) fwd += es; else if (m.Y >= sh - 1 - edge) fwd -= es;
                }
            }
            if (fwd != 0f || rgt != 0f) view.Move(fwd, rgt);
            float rs = 1.4f * frameSeconds * Settings.RotateSpeed / 100f;
            if (Settings.Down(KeyAction.RotateLeft)) view.Rotate(-rs);
            if (Settings.Down(KeyAction.RotateRight)) view.Rotate(rs);
            if (Raylib.IsMouseButtonPressed(MouseButton.Middle)) _midLast = mouse;
            if (Raylib.IsMouseButtonDown(MouseButton.Middle))
            {
                float k = Settings.InvertDrag ? -1f : 1f;
                view.Pan((mouse.X - _midLast.X) * k, (mouse.Y - _midLast.Y) * k);
                _midLast = mouse;
            }
            float wheel = Raylib.GetMouseWheelMove();
            if (wheel != 0f && !overUi) view.ZoomAt(mouse, MathF.Pow(1.18f, wheel * Settings.ZoomSpeed / 100f));
            view.ClampCamera();

            // Tasti generali
            if (!session.Online)
            {
                if (Settings.Pressed(KeyAction.Pause)) session.Paused = !session.Paused;
                if (Settings.Pressed(KeyAction.SpeedUp) || Raylib.IsKeyPressed(KeyboardKey.KpAdd)) session.Speed = NextSpeed(session.Speed, +1);
                if (Settings.Pressed(KeyAction.SpeedDown) || Raylib.IsKeyPressed(KeyboardKey.KpSubtract)) session.Speed = NextSpeed(session.Speed, -1);
            }
            if (Settings.Pressed(KeyAction.Fog)) view.FogOff = !view.FogOff;
            if (Settings.Pressed(KeyAction.Help)) ShowHelp = !ShowHelp;
            if (Settings.Pressed(KeyAction.CenterSelection)) CenterOnSelection(match, view);
            if (Settings.Pressed(KeyAction.JumpToAlert))
            {
                // Vai all'ultimo attacco; se non ce ne sono di recenti, centra sulla selezione
                var a = session.LastAlert;
                if (a != null) view.CenterOn(a.Value.Pos); else CenterOnSelection(match, view);
            }
            if (Raylib.IsKeyPressed(KeyboardKey.Escape))
            {
                if (PlaceKind >= 0) PlaceKind = -1;
                else if (CardBack != null && CardBack()) { }
                else if (BuildPopup != null) BuildPopup = null;
                else if (ShowHelp) ShowHelp = false;
                else if (Selected.Count > 0 || SelectedBuilding != 0 || SelectedWorkers.Count > 0) ClearSelection();
                else OpenMenu?.Invoke();
            }
            if (!human) { view.GhostKind = -1; return; }

            var own = OwnSelected(match);
            var ws = OwnWorkers(match);
            if (own.Length > 0)
            {
                if (Settings.Pressed(KeyAction.Hold)) { session.Issue(GameCommand.Hold(team, own)); Audio.Play(Sfx.Order, 0.6f); }
                if (Settings.Pressed(KeyAction.Stop)) { session.Issue(GameCommand.Stop(team, own)); Audio.Play(Sfx.Order, 0.6f); }
                if (Settings.Pressed(KeyAction.Merge) && own.Length > 1) session.Issue(GameCommand.Merge(team, own));
            }
            if (ws.Length > 0 && Settings.Pressed(KeyAction.Stop)) session.Issue(GameCommand.WorkerStop(team, ws));
            if (Settings.Pressed(KeyAction.Demolish) && SelectedBuilding != 0)
            {
                var b = FindBuilding(match, SelectedBuilding);
                if (b != null && b.Team == team && b.Kind != BuildingKind.Municipio)
                {
                    if (Settings.ConfirmDemolish) RequestDemolish?.Invoke(b.Id);
                    else session.Issue(GameCommand.Demolish(team, b.Id));
                }
            }
            bool shiftKey = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
            if (Settings.Pressed(KeyAction.IdleWorker) && !NextIdleWorker(match, view)) session.Notify("Nessun lavoratore libero.", true);
            if (Settings.Pressed(KeyAction.TrainWorker) && !match.Settings.BattleMode)
            {
                session.Issue(GameCommand.TrainWorker(team, shiftKey ? 5 : 1));
                Audio.Play(Sfx.Trained, 0.5f);
            }
            if (Settings.Pressed(KeyAction.SelectArmy))
            {
                ClearSelection();
                foreach (var r in match.Regiments) if (r.Team == team && r.Alive > 0 && !r.Forming) Selected.Add(r.Id);
                if (Selected.Count > 0) Audio.Play(Sfx.Select, 0.7f);
            }
            if (Settings.Pressed(KeyAction.BuildMenu) && !match.Settings.BattleMode && PlaceKind < 0) BuildPopup = Raylib.GetMousePosition();
            for (int k = 0; k <= 9; k++)
            {
                if (!Raylib.IsKeyPressed(KeyboardKey.Zero + k)) continue;
                bool ctrl = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
                if (ctrl)
                {
                    _groups[k].Clear();
                    _groups[k].AddRange(own);
                    _workerGroups[k].Clear();
                    _workerGroups[k].AddRange(ws);
                    session.Notify("Gruppo " + k + ": " + _groups[k].Count + " reggimenti" + (ws.Length > 0 ? ", " + ws.Length + " lavoratori" : "") + ".", true);
                }
                else if (_groups[k].Count > 0 || _workerGroups[k].Count > 0)
                {
                    ClearSelection();
                    Selected.AddRange(_groups[k]);
                    SelectedWorkers.AddRange(_workerGroups[k]);
                    Audio.Play(Sfx.Select, 0.6f);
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
                    if (_rightLine && own.Length > 0) { session.Issue(GameCommand.Line(team, own, _lineFrom, _lineTo)); Mark((_lineFrom + _lineTo) * 0.5f, false); }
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
            var wk = PickWorker(match, view, mouse, true);
            if (wk != null)
            {
                if (_lastClickWorker == wk.Id && Raylib.GetTime() - _lastClickTime < 0.35)
                {
                    // Doppio clic su un lavoratore inattivo: tutti gli inattivi sullo schermo. Su uno che lavora (o va a lavorare):
                    // quelli sullo schermo impegnati nello stesso edificio (cantiere, riparazione, segheria o miniera).
                    bool idle = wk.State == WorkerState.Idle || wk.Site == 0;
                    if (!shift) ClearSelection();
                    foreach (var o in match.Workers)
                    {
                        if (o.Team != Session.PlayerTeam || o.Dead) continue;
                        bool oIdle = o.State == WorkerState.Idle || o.Site == 0;
                        if (idle ? !oIdle : (oIdle || o.Site != wk.Site)) continue;
                        var sp = view.ToScreen(o.Pos);
                        if (sp.X < 0 || sp.Y < 0 || sp.X > Raylib.GetScreenWidth() || sp.Y > Raylib.GetScreenHeight()) continue;
                        if (!SelectedWorkers.Contains(o.Id)) SelectedWorkers.Add(o.Id);
                    }
                }
                else
                {
                    if (!shift) ClearSelection();
                    SelectedBuilding = 0; Inspected = 0;
                    if (SelectedWorkers.Contains(wk.Id)) { if (shift) SelectedWorkers.Remove(wk.Id); }
                    else SelectedWorkers.Add(wk.Id);
                }
                Audio.Play(Sfx.Worker, 0.6f);
                _lastClickWorker = wk.Id;
                _lastClickReg = 0;
                _lastClickTime = Raylib.GetTime();
                return;
            }
            var r = PickRegiment(match, view, mouse);
            if (r != null)
            {
                if (r.Team == Session.PlayerTeam)
                {
                    // Doppio clic: tutti i reggimenti della stessa classe visibili sullo schermo
                    if (_lastClickReg == r.Id && Raylib.GetTime() - _lastClickTime < 0.35)
                    {
                        if (!shift) { Selected.Clear(); SelectedWorkers.Clear(); }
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
                    Audio.Play(Sfx.Select, 0.7f);
                    _lastClickReg = r.Id;
                    _lastClickWorker = 0;
                    _lastClickTime = Raylib.GetTime();
                }
                else
                {
                    ClearSelection(); Inspected = r.Id;
                }
                return;
            }
            var b = PickBuilding(match, view, mouse);
            if (b != null)
            {
                if (b.Team == Session.PlayerTeam) { SelectBuilding(b.Id); Audio.Play(Sfx.Select, 0.6f, 0.8f); }
                else { ClearSelection(); SelectedBuilding = b.Id; }
                return;
            }
            if (!shift) ClearSelection();
        }

        void BoxSelect(SimMatch match, WorldView view, Vector2 a, Vector2 b, bool shift)
        {
            var rect = new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            if (!shift) { Selected.Clear(); SelectedWorkers.Clear(); }
            SelectedBuilding = 0; SameBuildings.Clear();
            Inspected = 0;
            // Alt: solo i lavoratori. Senza Alt, i lavoratori entrano nel riquadro solo se l'opzione lo permette (altrimenti mai, come in AoE2)
            bool alt = Raylib.IsKeyDown(KeyboardKey.LeftAlt) || Raylib.IsKeyDown(KeyboardKey.RightAlt);
            if (!alt)
                foreach (var r in match.Regiments)
                {
                    if (r.Team != Session.PlayerTeam || r.Alive <= 0 || r.Forming) continue;
                    if (Ui.Contains(rect, view.ToScreen(r.Centroid)) && !Selected.Contains(r.Id)) Selected.Add(r.Id);
                }
            if (alt || Settings.WorkersInBox)
            foreach (var w in match.Workers)
            {
                if (w.Team != Session.PlayerTeam || w.Dead) continue;
                if (Ui.Contains(rect, view.ToScreen(w.Pos)) && !SelectedWorkers.Contains(w.Id)) SelectedWorkers.Add(w.Id);
            }
            if (Selected.Count > 0) Audio.Play(Sfx.Select, 0.7f);
            else if (SelectedWorkers.Count > 0) Audio.Play(Sfx.Worker, 0.6f);
            else BoxSelectBuildings(match, view, rect);
        }

        /// <summary>
        /// Riquadro senza unità né lavoratori: si selezionano gli edifici propri che tocca. Vince il tipo che addestra (Caserma, Scuderia…),
        /// altrimenti il più numeroso; l'edificio principale è quello più vicino al centro del riquadro. Prima il riquadro li ignorava.
        /// </summary>
        void BoxSelectBuildings(SimMatch match, WorldView view, Rectangle rect)
        {
            SameBuildings.Clear();
            var hits = new List<SimBuilding>();
            foreach (var bd in match.Buildings)
            {
                if (bd.Team != Session.PlayerTeam || bd.Destroyed) continue;
                bool inside = Ui.Contains(rect, view.ToScreen(bd.Pos));
                float rr = bd.Radius * WorldView.VisualMul(bd.Kind) * 0.7f;
                for (int k = 0; k < 4 && !inside; k++)
                {
                    var off = k == 0 ? new Vec2(rr, 0f) : k == 1 ? new Vec2(-rr, 0f) : k == 2 ? new Vec2(0f, rr) : new Vec2(0f, -rr);
                    inside = Ui.Contains(rect, view.ToScreen(bd.Pos + off));
                }
                if (inside) hits.Add(bd);
            }
            if (hits.Count == 0) return;
            BuildingKind best = hits[0].Kind; int bestScore = -1;
            foreach (var h in hits)
            {
                int n = 0; foreach (var o in hits) if (o.Kind == h.Kind) n++;
                int score = (SimMatch.IsProducer(h) ? 1000 : 0) + (h.Kind == BuildingKind.Municipio ? 500 : 0) + (h.Kind == BuildingKind.Muro ? -100 : 0) + n;
                if (score > bestScore) { bestScore = score; best = h.Kind; }
            }
            var c = new Vector2(rect.X + rect.Width * 0.5f, rect.Y + rect.Height * 0.5f);
            SimBuilding primary = null; float pd = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.Kind != best) continue;
                SameBuildings.Add(h.Id);
                float d = Vector2.Distance(view.ToScreen(h.Pos), c);
                if (d < pd) { pd = d; primary = h; }
            }
            SelectedBuilding = primary.Id;
            if (SameBuildings.Count < 2) SameBuildings.Clear();
            Audio.Play(Sfx.Click, 0.6f);
        }

        /// <summary>Gli edifici selezionati dello stesso tipo (almeno quello principale).</summary>
        public List<SimBuilding> SelectedSameKind(SimMatch match)
        {
            var list = new List<SimBuilding>();
            var main = SelectedBuilding != 0 ? FindBuilding(match, SelectedBuilding) : null;
            if (main == null) return list;
            list.Add(main);
            foreach (var id in SameBuildings)
            {
                var o = FindBuilding(match, id);
                if (o != null && o != main && o.Kind == main.Kind && o.Team == main.Team) list.Add(o);
            }
            return list;
        }

        void RightClick(Session session, WorldView view, SimMatch match, Vector2 mouse)
        {
            int team = Session.PlayerTeam;
            var own = OwnSelected(match);
            var ws = OwnWorkers(match);
            var at = view.ToWorld(mouse);
            if (ws.Length > 0)
            {
                // Lavoratori: clic destro su un proprio edificio da finire o da riparare, o su una segheria o miniera (raccolta) = ci lavorano; altrove = vanno lì
                var tb = PickBuilding(match, view, mouse);
                if (tb != null && tb.Team == team && (!tb.Complete || tb.Hp < tb.MaxHp - 0.5f / GameRules.PointScale || SimMatch.IsGatherSite(tb)))
                {
                    session.Issue(GameCommand.WorkerBuild(team, ws, tb.Id));
                    Mark(tb.Pos, false);
                }
                else if (own.Length == 0)
                {
                    session.Issue(GameCommand.WorkerMove(team, ws, at));
                    Mark(at, false);
                }
                else session.Issue(GameCommand.WorkerMove(team, ws, at));
            }
            if (own.Length == 0)
            {
                if (ws.Length > 0) return;
                // Edificio proprio selezionato: punto di raduno dei nuovi reggimenti
                var sb = SelectedBuilding != 0 ? FindBuilding(match, SelectedBuilding) : null;
                if (sb != null && sb.Team == team)
                {
                    // Solo per questo edificio (e per gli altri dello stesso tipo presi col riquadro)
                    var all = SelectedSameKind(match);
                    foreach (var o in all) session.Issue(GameCommand.Rally(team, o.Id, at));
                    session.Notify(all.Count > 1 ? "Punto di raduno fissato per " + all.Count + " edifici." : "Punto di raduno fissato per questo edificio.", true);
                    Mark(at, false);
                }
                // Niente di proprio selezionato: menu di costruzione accanto al puntatore
                else if (!match.Settings.BattleMode) BuildPopup = mouse;
                return;
            }
            var target = PickRegiment(match, view, mouse);
            if (target != null && !match.Allied(target.Team, team)) { session.Issue(GameCommand.Attack(team, own, target.Id)); Mark(target.Centroid, true); return; }
            var b = PickBuilding(match, view, mouse);
            if (b != null && !match.Allied(b.Team, team)) { session.Issue(GameCommand.AttackBuilding(team, own, b.Id)); Mark(b.Pos, true); return; }
            if (Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl)) session.Issue(GameCommand.Patrol(team, own, at));
            else session.Issue(GameCommand.Move(team, own, at));
            Mark(at, false);
        }

        // ───────────── Costruzione ─────────────

        void Placement(Session session, WorldView view, SimMatch match, bool overUi)
        {
            int team = Session.PlayerTeam;
            var kind = (BuildingKind)PlaceKind;
            if (Raylib.IsMouseButtonPressed(MouseButton.Right)) { PlaceKind = -1; view.GhostKind = -1; PlaceProblemText = null; return; }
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
            // Fattoria: si aggancia al posto libero più vicino della griglia attorno a un granaio o al Municipio
            if (kind == BuildingKind.Fattoria && match.FindFarmSlot(team, pos, out var fslot, out _)) pos = fslot;
            string problem = match.PlaceProblem(team, kind, pos);
            bool valid = problem == null;
            view.GhostKind = PlaceKind;
            view.GhostPos = pos;
            view.GhostValid = valid;
            PlaceProblemText = problem;
            if (Raylib.IsMouseButtonPressed(MouseButton.Left) && !overUi && !Ui.ClickUsed)
            {
                if (!valid) { session.Notify(problem); return; }
                session.Issue(GameCommand.Build(team, kind, pos, OwnWorkers(match), GameRules.HasAdvanced(kind) ? PlaceLevel : 1));
                Audio.Play(Sfx.Place, 0.8f);
                if (!(Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift))) { PlaceKind = -1; view.GhostKind = -1; }
            }
        }

        // ───────────── Sovrapposizioni ─────────────

        public void DrawOverlay(WorldView view)
        {
            if (PlaceKind >= 0 && PlaceProblemText != null)
            {
                var m = Ui.ScreenMouse;
                float ts = 14f * Ui.Scale;
                float tw = Ui.Measure(PlaceProblemText, ts) + 12f;
                Raylib.DrawRectangleRec(new Rectangle(m.X + 18, m.Y + 18, tw, ts + 8), new Color(60, 24, 20, 225));
                Ui.Label(PlaceProblemText, m.X + 24, m.Y + 22, ts, new Color(255, 200, 185, 255));
            }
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
