using System.Collections.Generic;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Selezione e ordini del giocatore, tradotti in <see cref="GameCommand"/> del nucleo e accodati a <see cref="GameSession"/>.
    /// Sinistro: seleziona (trascinato: riquadro; Maiusc aggiunge; doppio clic: tutti i reggimenti della stessa classe in vista).
    /// Destro: muove l'armata mantenendo la disposizione, attacca se sopra un nemico; trascinato: schieramento in linea;
    /// con Ctrl: pattuglia. Con un edificio selezionato il destro fissa il punto di raduno.
    /// Tasti: H tieni la posizione, X fermati, M unisci, Canc demolisci, Ctrl+1..9 salva un gruppo, 1..9 lo richiama
    /// (due volte: centra), Spazio centra sulla selezione, Esc annulla, +/− velocità, P pausa, F2 nebbia.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class PlayerInput : MonoBehaviour
    {
        public static PlayerInput Instance { get; private set; }

        public readonly List<ushort> Selected = new List<ushort>();
        public ushort SelectedBuilding;
        /// <summary>Edificio da piazzare (-1 = nessuno), scelto dall'interfaccia.</summary>
        public int PlaceKind = -1;
        public bool Dragging { get; private set; }
        public Vector2 DragStart { get; private set; }
        public Vector2 DragEnd { get; private set; }
        /// <summary>Schieramento in linea in corso (destro trascinato): estremi sul terreno.</summary>
        public bool LineDragging { get; private set; }
        public Vector3 LineFrom { get; private set; }
        public Vector3 LineTo { get; private set; }

        readonly List<ushort>[] _groups = NewGroups();
        bool _leftDown, _rightDown;
        Vector2 _leftDownPos, _rightDownPos;
        Vector3 _rightGround;
        float _lastClickTime;
        ushort _lastClickedReg;
        int _lastGroupKey = -1;
        float _lastGroupTime;
        SimMatch _match;

        const float DragThreshold = 8f;

        static List<ushort>[] NewGroups()
        {
            var g = new List<ushort>[10];
            for (int i = 0; i < g.Length; i++) g[i] = new List<ushort>();
            return g;
        }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public void ClearAll()
        {
            Selected.Clear();
            SelectedBuilding = 0;
            PlaceKind = -1;
            foreach (var g in _groups) g.Clear();
            Dragging = false;
            LineDragging = false;
        }

        void Update()
        {
            var match = GameSession.Match;
            if (match != _match) { _match = match; ClearAll(); }
            WorldView.GhostKind = -1;
            if (match == null) return;
            Prune(match);
            bool typing = GUIUtility.keyboardControl != 0;
            if (!typing) Keys(match);
            if (PlaceKind >= 0) { Placement(match); return; }
            Mouse(match);
        }

        /// <summary>Toglie dalla selezione i reggimenti morti e gli edifici distrutti.</summary>
        void Prune(SimMatch match)
        {
            Selected.RemoveAll(id => FindRegiment(match, id) == null);
            if (SelectedBuilding != 0 && FindBuilding(match, SelectedBuilding) == null) SelectedBuilding = 0;
            foreach (var g in _groups) g.RemoveAll(id => FindRegiment(match, id) == null);
        }

        public static SimRegiment FindRegiment(SimMatch match, ushort id)
        {
            foreach (var r in match.Regiments) if (r.Id == id && r.Alive > 0 && !r.Destroyed) return r;
            return null;
        }

        public static SimBuilding FindBuilding(SimMatch match, ushort id)
        {
            foreach (var b in match.Buildings) if (b.Id == id && !b.Destroyed) return b;
            return null;
        }

        /// <summary>Reggimenti propri selezionati e comandabili (non in formazione).</summary>
        public ushort[] OwnSelected(SimMatch match)
        {
            var list = new List<ushort>();
            foreach (var id in Selected)
            {
                var r = FindRegiment(match, id);
                if (r != null && r.Team == GameSession.PlayerTeam && !r.Forming) list.Add(id);
            }
            return list.ToArray();
        }

        // ───────────── Tastiera ─────────────

        void Keys(SimMatch match)
        {
            var session = GameSession.Instance;
            int team = GameSession.PlayerTeam;
            if (InputShim.Pressed(GameKey.Escape))
            {
                if (PlaceKind >= 0) PlaceKind = -1;
                else if (Selected.Count > 0 || SelectedBuilding != 0) { Selected.Clear(); SelectedBuilding = 0; }
                else Hud.ToggleMenu();
            }
            if (InputShim.Pressed(GameKey.P)) session.Paused = !session.Paused;
            if (InputShim.Pressed(GameKey.Plus)) session.Speed = NextSpeed(session.Speed, +1);
            if (InputShim.Pressed(GameKey.Minus)) session.Speed = NextSpeed(session.Speed, -1);
            if (InputShim.Pressed(GameKey.F2)) TerrainView.FogOff = !TerrainView.FogOff;
            if (InputShim.Pressed(GameKey.F1)) Hud.ShowHelp = !Hud.ShowHelp;
            if (InputShim.Pressed(GameKey.Space)) CenterOnSelection(match);
            if (!match.Settings.HumanA) return;

            var own = OwnSelected(match);
            if (own.Length > 0)
            {
                if (InputShim.Pressed(GameKey.H)) GameSession.Issue(GameCommand.Hold(team, own));
                if (InputShim.Pressed(GameKey.X)) GameSession.Issue(GameCommand.Stop(team, own));
                if (InputShim.Pressed(GameKey.M) && own.Length > 1) GameSession.Issue(GameCommand.Merge(team, own));
            }
            if (InputShim.Pressed(GameKey.Delete) && SelectedBuilding != 0)
            {
                var b = FindBuilding(match, SelectedBuilding);
                if (b != null && b.Team == team && b.Kind != BuildingKind.Municipio) Hud.AskDemolish(b.Id);
            }

            for (int k = 0; k <= 9; k++)
            {
                if (!InputShim.Pressed(GameKey.Alpha0 + k)) continue;
                if (InputShim.Held(GameKey.Ctrl))
                {
                    _groups[k].Clear();
                    _groups[k].AddRange(OwnSelected(match));
                    Hud.Notify("Gruppo " + k + ": " + _groups[k].Count + " reggimenti.");
                }
                else if (_groups[k].Count > 0)
                {
                    Selected.Clear();
                    Selected.AddRange(_groups[k]);
                    SelectedBuilding = 0;
                    if (_lastGroupKey == k && Time.unscaledTime - _lastGroupTime < 0.4f) CenterOnSelection(match);
                    _lastGroupKey = k;
                    _lastGroupTime = Time.unscaledTime;
                }
            }
        }

        static float NextSpeed(float current, int dir)
        {
            var s = GameSession.Speeds;
            int i = 0;
            for (int k = 0; k < s.Length; k++) if (Mathf.Abs(s[k] - current) < 0.01f) i = k;
            return s[Mathf.Clamp(i + dir, 0, s.Length - 1)];
        }

        void CenterOnSelection(SimMatch match)
        {
            Vector2 sum = Vector2.zero;
            int n = 0;
            foreach (var id in Selected)
            {
                var r = FindRegiment(match, id);
                if (r == null) continue;
                sum += new Vector2(r.Centroid.X, r.Centroid.Y);
                n++;
            }
            if (n == 0 && SelectedBuilding != 0)
            {
                var b = FindBuilding(match, SelectedBuilding);
                if (b != null) { sum = new Vector2(b.Pos.X, b.Pos.Y); n = 1; }
            }
            if (n > 0) CameraRig.FocusOn(sum / n);
        }

        // ───────────── Mouse ─────────────

        void Mouse(SimMatch match)
        {
            var mp = InputShim.MousePosition;
            bool overUi = Hud.PointerOverUI;

            // Sinistro: selezione
            if (InputShim.MouseDown(0) && !overUi) { _leftDown = true; _leftDownPos = mp; }
            if (_leftDown)
            {
                Dragging = (mp - _leftDownPos).magnitude > DragThreshold;
                DragStart = _leftDownPos;
                DragEnd = mp;
                if (InputShim.MouseUp(0) || !InputShim.MouseHeld(0))
                {
                    if (Dragging) BoxSelect(match, _leftDownPos, mp, InputShim.Held(GameKey.Shift));
                    else ClickSelect(match, mp, InputShim.Held(GameKey.Shift));
                    _leftDown = false;
                    Dragging = false;
                }
            }

            if (!match.Settings.HumanA) return;

            // Destro: ordini
            if (InputShim.MouseDown(1) && !overUi)
            {
                _rightDown = true;
                _rightDownPos = mp;
                CameraRig.GroundPoint(mp, out _rightGround);
            }
            if (_rightDown)
            {
                bool drag = (mp - _rightDownPos).magnitude > DragThreshold * 2f && OwnSelected(match).Length > 0;
                if (drag && CameraRig.GroundPoint(mp, out var now))
                {
                    LineDragging = true;
                    LineFrom = _rightGround;
                    LineTo = now;
                }
                if (InputShim.MouseUp(1) || !InputShim.MouseHeld(1))
                {
                    if (LineDragging) IssueLine(match);
                    else RightClick(match, mp);
                    _rightDown = false;
                    LineDragging = false;
                }
            }
        }

        void ClickSelect(SimMatch match, Vector2 screen, bool add)
        {
            var reg = PickRegiment(match, screen);
            if (!add) { Selected.Clear(); SelectedBuilding = 0; }
            if (reg != null)
            {
                bool dbl = reg.Id == _lastClickedReg && Time.unscaledTime - _lastClickTime < 0.35f;
                _lastClickTime = Time.unscaledTime;
                _lastClickedReg = reg.Id;
                if (dbl && reg.Team == GameSession.PlayerTeam) SelectSameClassOnScreen(match, reg.Class);
                else if (add && Selected.Contains(reg.Id)) Selected.Remove(reg.Id);
                else if (!Selected.Contains(reg.Id)) Selected.Add(reg.Id);
                SelectedBuilding = 0;
                return;
            }
            var b = PickBuilding(match, screen);
            if (b != null) { Selected.Clear(); SelectedBuilding = b.Id; }
        }

        void SelectSameClassOnScreen(SimMatch match, UnitClass cls)
        {
            Selected.Clear();
            var cam = CameraRig.Cam;
            foreach (var r in match.Regiments)
            {
                if (r.Team != GameSession.PlayerTeam || r.Alive <= 0 || r.Class != cls || r.Forming) continue;
                var sp = cam.WorldToScreenPoint(World(match, r.Centroid));
                if (sp.z > 0f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height) Selected.Add(r.Id);
            }
        }

        void BoxSelect(SimMatch match, Vector2 a, Vector2 b, bool add)
        {
            if (!add) Selected.Clear();
            SelectedBuilding = 0;
            var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            var cam = CameraRig.Cam;
            foreach (var r in match.Regiments)
            {
                if (r.Team != GameSession.PlayerTeam || r.Alive <= 0) continue;
                var sp = cam.WorldToScreenPoint(World(match, r.Centroid));
                if (sp.z > 0f && rect.Contains(new Vector2(sp.x, sp.y)) && !Selected.Contains(r.Id)) Selected.Add(r.Id);
            }
        }

        static Vector3 World(SimMatch match, Vec2 p) { return new Vector3(p.X, match.Map.HeightAt(p.X, p.Y) + 1.5f, p.Y); }

        /// <summary>Reggimento visibile più vicino al cursore (sul terreno, entro il suo raggio, o sullo schermo entro 30 px).</summary>
        public static SimRegiment PickRegiment(SimMatch match, Vector2 screen)
        {
            var view = WorldView.Instance;
            var cam = CameraRig.Cam;
            bool ground = CameraRig.GroundPoint(screen, out var gp);
            SimRegiment best = null;
            float bestScore = float.MaxValue;
            foreach (var r in match.Regiments)
            {
                if (r.Alive <= 0 || (view != null && !view.IsRegimentVisible(r))) continue;
                float score = float.MaxValue;
                if (ground)
                {
                    float d = Vector2.Distance(new Vector2(gp.x, gp.z), new Vector2(r.Centroid.X, r.Centroid.Y));
                    if (d <= WorldView.RegimentRadius(r)) score = d;
                }
                var sp = cam.WorldToScreenPoint(World(match, r.Centroid));
                if (sp.z > 0f)
                {
                    float px = Vector2.Distance(screen, new Vector2(sp.x, sp.y));
                    if (px < 30f) score = Mathf.Min(score, px * 0.5f);
                }
                if (score < bestScore) { bestScore = score; best = r; }
            }
            return best;
        }

        public static SimBuilding PickBuilding(SimMatch match, Vector2 screen)
        {
            if (!CameraRig.GroundPoint(screen, out var gp)) return null;
            var p = new Vec2(gp.x, gp.z);
            SimBuilding best = null;
            float bestD = float.MaxValue;
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !WorldView.IsBuildingVisible(match, b)) continue;
                float d = Vec2.Distance(b.Pos, p);
                if (d <= b.Radius + 4f && d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        void RightClick(SimMatch match, Vector2 screen)
        {
            int team = GameSession.PlayerTeam;
            var own = OwnSelected(match);
            if (!CameraRig.GroundPoint(screen, out var gp)) return;
            var at = new Vec2(gp.x, gp.z);
            if (own.Length == 0)
            {
                // Edificio proprio selezionato: punto di raduno dei nuovi reggimenti
                var sb = SelectedBuilding != 0 ? FindBuilding(match, SelectedBuilding) : null;
                if (sb != null && sb.Team == team)
                {
                    GameSession.Issue(GameCommand.Rally(team, at));
                    Hud.Notify("Punto di raduno fissato.");
                }
                return;
            }
            var target = PickRegiment(match, screen);
            if (target != null && target.Team != team)
            {
                GameSession.Issue(GameCommand.Attack(team, own, target.Id));
                return;
            }
            var b = PickBuilding(match, screen);
            if (b != null && b.Team != team)
            {
                GameSession.Issue(GameCommand.AttackBuilding(team, own, b.Id));
                return;
            }
            if (InputShim.Held(GameKey.Ctrl)) GameSession.Issue(GameCommand.Patrol(team, own, at));
            else GameSession.Issue(GameCommand.Move(team, own, at));
        }

        void IssueLine(SimMatch match)
        {
            var own = OwnSelected(match);
            if (own.Length == 0) return;
            GameSession.Issue(GameCommand.Line(GameSession.PlayerTeam, own, new Vec2(LineFrom.x, LineFrom.z), new Vec2(LineTo.x, LineTo.z)));
        }

        // ───────────── Costruzione ─────────────

        void Placement(SimMatch match)
        {
            int team = GameSession.PlayerTeam;
            var kind = (BuildingKind)PlaceKind;
            if (InputShim.MouseDown(1)) { PlaceKind = -1; return; }
            if (!CameraRig.GroundPoint(InputShim.MousePosition, out var gp)) return;
            var pos = new Vec2(gp.x, gp.z);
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
            WorldView.GhostKind = PlaceKind;
            WorldView.GhostPos = new Vector3(pos.X, match.Map.HeightAt(pos.X, pos.Y), pos.Y);
            WorldView.GhostValid = valid;
            if (InputShim.MouseDown(0) && !Hud.PointerOverUI)
            {
                GameSession.Issue(GameCommand.Build(team, kind, pos));
                if (!InputShim.Held(GameKey.Shift)) PlaceKind = -1;
            }
        }
    }
}
