using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using Vexillum.Core;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Selezione e ordini del giocatore.
    /// Clic sinistro / trascinamento: selezione. Clic destro: movimento dell'armata (disposizione mantenuta)
    /// o attacco se sopra un reggimento nemico. Destro trascinato: schieramento in linea.
    /// Ctrl+1..9 salva un gruppo, 1..9 lo richiama (due volte: centra la telecamera).
    /// </summary>
    public sealed class PlayerCommands : MonoBehaviour
    {
        public static PlayerCommands Instance;
        /// <summary>Modalità di costruzione delle fattorie: clic sinistro su una regione propria.</summary>
        public static bool BuildFarmMode;
        public static string Notice = "";
        public static float NoticeUntil;
        public static bool Dragging;
        public static Vector2 DragStart, DragEnd;
        public static float GameSpeed = 1f;
        public static bool Paused;
        public static readonly float[] Speeds = { 0.5f, 1f, 2f, 3f, 4f };

        bool _leftPressed, _rightPressed, _rightDragging;
        Vector2 _leftDown, _rightDown;
        Vector3 _rightGround;
        float _lastClick;
        Entity _lastClicked;
        int _lastGroupKey = -1;
        float _lastGroupTime;
        EntityQuery _query;
        bool _queryReady;

        struct View
        {
            public Entity Entity;
            public Regiment Reg;
            public RegimentStats Stats;
        }

        readonly List<View> _views = new List<View>();

        void Awake() { Instance = this; }

        public static void Notify(string text)
        {
            Notice = text;
            NoticeUntil = Time.unscaledTime + 3f;
        }

        public static void ApplyTimeScale()
        {
            Time.timeScale = Paused ? 0f : GameSpeed;
        }

        void Update()
        {
            if (!MatchContext.Running || !MatchContext.HasWorld) { Dragging = false; return; }
            var em = MatchContext.EntityManager;
            if (!_queryReady)
            {
                _query = em.CreateEntityQuery(ComponentType.ReadOnly<Regiment>(), ComponentType.ReadOnly<RegimentStats>());
                _queryReady = true;
            }
            Collect();
            MatchContext.Selection.RemoveAll(e => !em.Exists(e) || !em.HasComponent<Regiment>(e));
            foreach (var g in MatchContext.Groups) g.RemoveAll(e => !em.Exists(e));

            Keys(em);
            if (BuildFarmMode) { FarmPlacement(em); return; }
            LeftButton();
            RightButton(em);
        }

        /// <summary>Regione che contiene un punto (diagramma di Voronoi: centro più vicino).</summary>
        public static int RegionAt(float2 p)
        {
            var map = MatchContext.Map;
            if (map == null) return -1;
            int best = -1;
            float bestD = float.MaxValue;
            foreach (var r in map.Regions)
            {
                float d = math.distancesq(p, new float2(r.X, r.Z));
                if (d < bestD) { bestD = d; best = r.Id; }
            }
            return best;
        }

        void FarmPlacement(EntityManager em)
        {
            MatchContext.Preview.Clear();
            if (InputShim.Pressed(GameKey.Escape) || InputShim.MouseDown(1)) { BuildFarmMode = false; return; }
            if (!InputShim.MouseDown(0) || Hud.PointerOverUI) return;
            if (!CameraRig.GroundPoint(InputShim.MousePosition, out var g)) return;
            int region = RegionAt(new float2(g.x, g.z));
            if (region < 0) return;
            var re = MatchSetup.RegionEntity(em, region);
            if (re == Entity.Null) return;
            var rd = em.GetComponentData<RegionData>(re);
            var td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[MatchContext.PlayerTeam]);
            string name = MatchContext.Map.Regions[region].Name;
            if (rd.Owner != MatchContext.PlayerTeam) Notify(name + ": la regione non è tua");
            else if (rd.Farms >= rd.FarmSlots) Notify(name + ": nessun posto libero per fattorie");
            else if (rd.FarmBuildLeft > 0f) Notify(name + ": una fattoria è già in costruzione");
            else if (td.Wood < GameRules.FarmCostWood) Notify("Legno insufficiente (servono " + GameRules.FarmCostWood + ")");
            else if (MatchSetup.TryBuildFarm(em, MatchContext.PlayerTeam, region))
            {
                Notify("Fattoria in costruzione a " + name);
                if (!InputShim.Held(GameKey.Shift)) BuildFarmMode = false;
            }
        }

        void OnDestroy()
        {
            if (_queryReady && MatchContext.HasWorld) _query.Dispose();
        }

        void Collect()
        {
            _views.Clear();
            var entities = _query.ToEntityArray(Allocator.Temp);
            var regs = _query.ToComponentDataArray<Regiment>(Allocator.Temp);
            var stats = _query.ToComponentDataArray<RegimentStats>(Allocator.Temp);
            for (int i = 0; i < regs.Length; i++)
                if (regs[i].Alive > 0) _views.Add(new View { Entity = entities[i], Reg = regs[i], Stats = stats[i] });
        }

        bool TryGetView(Entity e, out View v)
        {
            foreach (var x in _views)
                if (x.Entity == e) { v = x; return true; }
            v = default;
            return false;
        }

        // ───────────── Tastiera ─────────────

        void Keys(EntityManager em)
        {
            if (GUIUtility.keyboardControl != 0) return;
            if (InputShim.Pressed(GameKey.Escape) && !BuildFarmMode) MatchContext.Selection.Clear();
            if (InputShim.Pressed(GameKey.F) && !MatchContext.BattleMode) BuildFarmMode = !BuildFarmMode;
            if (InputShim.Pressed(GameKey.T) && !MatchContext.BattleMode && MatchSetup.TryUpgradeTier(em, MatchContext.PlayerTeam))
                Notify("Evoluzione del municipio avviata");
            if (InputShim.Pressed(GameKey.Space)) { Paused = !Paused; ApplyTimeScale(); }
            if (InputShim.Pressed(GameKey.Plus)) ChangeSpeed(+1);
            if (InputShim.Pressed(GameKey.Minus)) ChangeSpeed(-1);
            if (InputShim.Pressed(GameKey.H) && MatchContext.TeamEntities.Length > 0)
            {
                var td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[MatchContext.PlayerTeam]);
                CameraRig.FocusOn(td.CapitalPos);
            }
            for (int k = 1; k <= 9; k++)
            {
                if (!InputShim.Pressed(GameKey.Alpha0 + k)) continue;
                var group = MatchContext.Groups[k];
                if (InputShim.Held(GameKey.Ctrl))
                {
                    group.Clear();
                    group.AddRange(MatchContext.Selection);
                }
                else if (group.Count > 0)
                {
                    MatchContext.Selection.Clear();
                    MatchContext.Selection.AddRange(group);
                    if (_lastGroupKey == k && Time.unscaledTime - _lastGroupTime < 0.4f) FocusSelection();
                    _lastGroupKey = k;
                    _lastGroupTime = Time.unscaledTime;
                }
            }
        }

        public static void ChangeSpeed(int dir)
        {
            int idx = System.Array.IndexOf(Speeds, GameSpeed);
            if (idx < 0) idx = 1;
            idx = Mathf.Clamp(idx + dir, 0, Speeds.Length - 1);
            GameSpeed = Speeds[idx];
            ApplyTimeScale();
        }

        void FocusSelection()
        {
            float2 c = float2.zero;
            int n = 0;
            foreach (var e in MatchContext.Selection)
                if (TryGetView(e, out var v)) { c += v.Reg.Centroid; n++; }
            if (n > 0) CameraRig.FocusOn(c / n);
        }

        // ───────────── Selezione ─────────────

        void LeftButton()
        {
            var mouse = InputShim.MousePosition;
            if (InputShim.MouseDown(0) && !Hud.PointerOverUI)
            {
                _leftPressed = true;
                _leftDown = mouse;
            }
            if (_leftPressed && InputShim.MouseHeld(0))
            {
                if (!Dragging && Vector2.Distance(mouse, _leftDown) > 6f) Dragging = true;
                DragStart = _leftDown;
                DragEnd = mouse;
            }
            if (_leftPressed && InputShim.MouseUp(0))
            {
                _leftPressed = false;
                bool add = InputShim.Held(GameKey.Shift);
                if (Dragging)
                {
                    Dragging = false;
                    var rect = Rect.MinMaxRect(Mathf.Min(_leftDown.x, mouse.x), Mathf.Min(_leftDown.y, mouse.y), Mathf.Max(_leftDown.x, mouse.x), Mathf.Max(_leftDown.y, mouse.y));
                    if (!add) MatchContext.Selection.Clear();
                    var cam = CameraRig.Cam;
                    foreach (var v in _views)
                    {
                        if (v.Reg.Team != MatchContext.PlayerTeam) continue;
                        var sp = cam.WorldToScreenPoint(new Vector3(v.Reg.Centroid.x, 1f, v.Reg.Centroid.y));
                        if (sp.z > 0f && rect.Contains(new Vector2(sp.x, sp.y)) && !MatchContext.Selection.Contains(v.Entity))
                            MatchContext.Selection.Add(v.Entity);
                    }
                }
                else
                {
                    var picked = Pick(mouse, true);
                    bool doubleClick = picked != Entity.Null && picked == _lastClicked && Time.unscaledTime - _lastClick < 0.35f;
                    _lastClick = Time.unscaledTime;
                    _lastClicked = picked;
                    if (doubleClick && TryGetView(picked, out var pv))
                    {
                        // Doppio clic: tutti i reggimenti della stessa classe visibili
                        if (!add) MatchContext.Selection.Clear();
                        var cam = CameraRig.Cam;
                        foreach (var v in _views)
                        {
                            if (v.Reg.Team != MatchContext.PlayerTeam || v.Reg.Class != pv.Reg.Class) continue;
                            var sp = cam.WorldToScreenPoint(new Vector3(v.Reg.Centroid.x, 1f, v.Reg.Centroid.y));
                            if (sp.z > 0f && sp.x >= 0 && sp.y >= 0 && sp.x <= Screen.width && sp.y <= Screen.height && !MatchContext.Selection.Contains(v.Entity))
                                MatchContext.Selection.Add(v.Entity);
                        }
                    }
                    else if (picked != Entity.Null)
                    {
                        if (add)
                        {
                            if (MatchContext.Selection.Contains(picked)) MatchContext.Selection.Remove(picked);
                            else MatchContext.Selection.Add(picked);
                        }
                        else
                        {
                            MatchContext.Selection.Clear();
                            MatchContext.Selection.Add(picked);
                        }
                    }
                    else if (!add) MatchContext.Selection.Clear();
                }
            }
            if (!InputShim.MouseHeld(0) && !InputShim.MouseUp(0)) { _leftPressed = false; Dragging = false; }
        }

        /// <summary>Reggimento sotto il mouse: dentro l'ingombro della formazione o vicino allo stendardo.</summary>
        public Entity Pick(Vector2 screen, bool ownOnly)
        {
            var cam = CameraRig.Cam;
            if (cam == null) return Entity.Null;
            bool hasGround = CameraRig.GroundPoint(screen, out var g);
            float bannerScale = Mathf.Clamp(cam.transform.position.y / 110f, 1f, 16f);
            Entity best = Entity.Null;
            float bestScore = float.MaxValue;
            foreach (var v in _views)
            {
                var r = v.Reg;
                bool own = r.Team == MatchContext.PlayerTeam;
                if (ownOnly && !own) continue;
                if (!ownOnly && own) continue;
                if (hasGround)
                {
                    float2 local = new float2(g.x, g.z) - r.Centroid;
                    float2 he = Formation.HalfExtents(r.Columns, math.max(1, r.FormationSize), r.Spacing);
                    float lx = math.dot(local, Formation.Right(r.Facing));
                    float lz = math.dot(local, r.Facing);
                    if (math.abs(lx) <= he.x + 2f && math.abs(lz) <= he.y + 2f)
                    {
                        float score = math.length(local) / 50f;
                        if (score < bestScore) { bestScore = score; best = v.Entity; }
                    }
                }
                var sp = cam.WorldToScreenPoint(new Vector3(r.Centroid.x, 7f * bannerScale, r.Centroid.y));
                if (sp.z > 0f)
                {
                    float d = Vector2.Distance(new Vector2(sp.x, sp.y), screen);
                    if (d < 28f)
                    {
                        float score = d / 10f;
                        if (score < bestScore) { bestScore = score; best = v.Entity; }
                    }
                }
            }
            return best;
        }

        // ───────────── Ordini ─────────────

        void RightButton(EntityManager em)
        {
            var mouse = InputShim.MousePosition;
            MatchContext.Preview.Clear();
            if (InputShim.MouseDown(1) && !Hud.PointerOverUI && MatchContext.Selection.Count > 0)
            {
                if (CameraRig.GroundPoint(mouse, out _rightGround))
                {
                    _rightPressed = true;
                    _rightDown = mouse;
                    _rightDragging = false;
                }
            }
            if (!_rightPressed) return;

            CameraRig.GroundPoint(mouse, out var now);
            if (InputShim.MouseHeld(1))
            {
                if (!_rightDragging && Vector2.Distance(mouse, _rightDown) > 10f) _rightDragging = true;
                if (_rightDragging) PlanLine(em, _rightGround, now, false);
                return;
            }

            _rightPressed = false;
            if (_rightDragging)
            {
                PlanLine(em, _rightGround, now, true);
                _rightDragging = false;
                return;
            }

            var enemy = Pick(mouse, false);
            if (enemy != Entity.Null) OrderAttack(em, enemy);
            else OrderMove(em, new float2(_rightGround.x, _rightGround.z));
        }

        /// <summary>Movimento di gruppo: i reggimenti mantengono la disposizione relativa e marciano insieme.</summary>
        public void OrderMove(EntityManager em, float2 point)
        {
            var sel = new List<View>();
            foreach (var e in MatchContext.Selection)
                if (TryGetView(e, out var v) && v.Reg.Team == MatchContext.PlayerTeam) sel.Add(v);
            if (sel.Count == 0) return;

            float2 center = float2.zero, facing = float2.zero;
            float minSpeed = float.MaxValue;
            foreach (var v in sel)
            {
                center += v.Reg.Centroid;
                facing += v.Reg.Facing;
                minSpeed = math.min(minSpeed, v.Stats.Value.Speed);
            }
            center /= sel.Count;
            float2 dir = point - center;
            float dist = math.length(dir);
            float2 newFacing = dist > 10f ? dir / dist : math.normalizesafe(facing, new float2(0f, 1f));
            float2 oldFacing = math.normalizesafe(facing, newFacing);
            float angle = math.atan2(newFacing.x, newFacing.y) - math.atan2(oldFacing.x, oldFacing.y);
            float s = math.sin(-angle), c = math.cos(-angle);

            foreach (var v in sel)
            {
                float2 off = v.Reg.Centroid - center;
                // Rotazione oraria dell'offset (gli angoli crescono in senso orario visti dall'alto)
                float2 rotated = sel.Count > 1 ? new float2(off.x * c - off.y * s, off.x * s + off.y * c) : float2.zero;
                em.SetComponentData(v.Entity, new RegimentOrder
                {
                    Active = true,
                    Destination = point + rotated,
                    HasFacing = true,
                    FinalFacing = newFacing,
                    SpeedLimit = sel.Count > 1 ? minSpeed : 0f,
                    Target = Entity.Null,
                });
            }
        }

        void OrderAttack(EntityManager em, Entity target)
        {
            if (!TryGetView(target, out var tv)) return;
            foreach (var e in MatchContext.Selection)
            {
                if (!TryGetView(e, out var v) || v.Reg.Team != MatchContext.PlayerTeam) continue;
                em.SetComponentData(e, new RegimentOrder { Active = true, Destination = tv.Reg.Centroid, Target = target });
            }
        }

        /// <summary>Schieramento in linea lungo il tratto A→B, rivolto in avanti rispetto alla telecamera.</summary>
        void PlanLine(EntityManager em, Vector3 a3, Vector3 b3, bool commit)
        {
            var sel = new List<View>();
            foreach (var e in MatchContext.Selection)
                if (TryGetView(e, out var v) && v.Reg.Team == MatchContext.PlayerTeam) sel.Add(v);
            if (sel.Count == 0) return;

            float2 a = new float2(a3.x, a3.z), b = new float2(b3.x, b3.z);
            float len = math.distance(a, b);
            if (len < 1f) return;
            float2 u = (b - a) / len;
            float2 n = new float2(u.y, -u.x);
            var camFwd = CameraRig.Cam.transform.forward;
            if (math.dot(n, new float2(camFwd.x, camFwd.z)) < 0f) n = -n;

            sel.Sort((x, y) => math.dot(x.Reg.Centroid - a, u).CompareTo(math.dot(y.Reg.Centroid - a, u)));
            float total = 0f;
            var widths = new float[sel.Count];
            for (int i = 0; i < sel.Count; i++)
            {
                var he = Formation.HalfExtents(sel[i].Reg.Columns, math.max(1, sel[i].Reg.FormationSize), sel[i].Reg.Spacing);
                widths[i] = he.x * 2f;
                total += widths[i];
            }
            float gap = sel.Count > 1 ? math.max(4f, (len - total) / (sel.Count - 1)) : 0f;
            float used = total + gap * (sel.Count - 1);
            float2 start = (a + b) * 0.5f - u * used * 0.5f;
            float cursor = 0f;
            float minSpeed = float.MaxValue;
            foreach (var v in sel) minSpeed = math.min(minSpeed, v.Stats.Value.Speed);

            for (int i = 0; i < sel.Count; i++)
            {
                float2 pos = start + u * (cursor + widths[i] * 0.5f);
                cursor += widths[i] + gap;
                if (commit)
                {
                    em.SetComponentData(sel[i].Entity, new RegimentOrder
                    {
                        Active = true, Destination = pos, HasFacing = true, FinalFacing = n,
                        SpeedLimit = sel.Count > 1 ? minSpeed : 0f, Target = Entity.Null,
                    });
                }
                else
                {
                    MatchContext.Preview.Add(new PlacementPreview { Position = pos, Facing = n, Radius = math.max(4f, widths[i] * 0.5f) });
                }
            }
        }

        /// <summary>Annulla gli ordini dei reggimenti selezionati.</summary>
        public static void Halt()
        {
            if (!MatchContext.HasWorld) return;
            var em = MatchContext.EntityManager;
            foreach (var e in MatchContext.Selection)
            {
                if (!em.Exists(e) || !em.HasComponent<Regiment>(e)) continue;
                var r = em.GetComponentData<Regiment>(e);
                em.SetComponentData(e, new RegimentOrder { Active = false, Target = Entity.Null });
                r.Anchor = r.Centroid;
                em.SetComponentData(e, r);
            }
        }
    }
}
