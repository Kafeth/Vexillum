using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Interfaccia del prototipo in IMGUI: menu iniziale, barra risorse, pannello di selezione,
    /// reclutamento, registro eventi, minimappa, aiuto e schermata di fine partita.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Hud : MonoBehaviour
    {
        /// <summary>true se il mouse è sopra un pannello: la telecamera e gli ordini lo ignorano.</summary>
        public static bool PointerOverUI;

        static readonly string[] ModeLabels = { "Partita (territorio)", "Battaglia campale" };
        static readonly int[] ArmySizes = { 12, 24, 40, 60, 80 };

        bool _menu = true;
        bool _help;
        int _playerCiv, _aiCiv = 1, _mode, _armySize = 2;
        string _seedText = "1";
        readonly List<Rect> _panels = new List<Rect>();
        GUIStyle _box, _label, _small, _title, _button, _log;
        Texture2D _white;
        bool _stylesReady;
        float _scale = 1f;
        EntityQuery _regimentQuery, _regionQuery;
        bool _queriesReady;

        void Start()
        {
            _seedText = UnityEngine.Random.Range(1, 99999).ToString();
            _aiCiv = UnityEngine.Random.Range(0, Civilizations.All.Length);
        }

        void Update()
        {
            // PointerOverUI deve essere valido prima degli Update di camera e comandi
            var mp = InputShim.MousePosition;
            var gui = new Vector2(mp.x, Screen.height - mp.y) / _scale;
            bool over = _menu;
            foreach (var r in _panels) if (r.Contains(gui)) { over = true; break; }
            PointerOverUI = over;
            if (InputShim.Pressed(GameKey.F1) && GUIUtility.keyboardControl == 0) _help = !_help;
        }

        void OnDestroy()
        {
            if (_queriesReady && MatchContext.HasWorld)
            {
                _regimentQuery.Dispose();
                _regionQuery.Dispose();
            }
        }

        void Styles()
        {
            if (_stylesReady) return;
            _stylesReady = true;
            _white = Texture2D.whiteTexture;
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.07f, 0.06f, 0.86f));
            bg.Apply();
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8) };
            _box.normal.background = bg;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = true };
            _label.normal.textColor = new Color(0.93f, 0.9f, 0.82f);
            _small = new GUIStyle(_label) { fontSize = 12 };
            _log = new GUIStyle(_small) { wordWrap = false };
            _title = new GUIStyle(_label) { fontSize = 22, fontStyle = FontStyle.Bold };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 14, richText = true };
        }

        void OnGUI()
        {
            Styles();
            _scale = Mathf.Clamp(Screen.height / 900f, 0.8f, 2f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            float w = Screen.width / _scale, h = Screen.height / _scale;
            if (Event.current.type == EventType.Layout) _panels.Clear();

            if (_menu || !MatchContext.Running)
            {
                DrawMenu(w, h);
                return;
            }
            if (!MatchContext.HasWorld) return;
            EnsureQueries();
            var em = MatchContext.EntityManager;

            DrawSelectionBox();
            DrawTopBar(em, w);
            DrawRecruit(em, w, h);
            DrawSelection(em, w, h);
            DrawLog(w, h);
            DrawMinimap(em, w, h);
            if (_help) DrawHelp(w, h);
            if (Time.unscaledTime < PlayerCommands.NoticeUntil)
                GUI.Label(new Rect(w * 0.5f - 250, 44, 500, 24), "<b>" + PlayerCommands.Notice + "</b>", _label);
            if (PlayerCommands.BuildFarmMode)
                GUI.Label(new Rect(w * 0.5f - 250, 68, 500, 24), "Clic su una tua regione per costruire una fattoria (Shift: più di una, Esc/destro: annulla)", _small);
            if (MatchContext.Over) DrawEnd(w, h);
        }

        void EnsureQueries()
        {
            if (_queriesReady) return;
            var em = MatchContext.EntityManager;
            _regimentQuery = em.CreateEntityQuery(ComponentType.ReadOnly<Regiment>());
            _regionQuery = em.CreateEntityQuery(ComponentType.ReadOnly<RegionData>());
            _queriesReady = true;
        }

        Rect Panel(Rect r)
        {
            _panels.Add(r);
            GUI.Box(r, GUIContent.none, _box);
            return r;
        }

        static string Hex(Color c) { return MatchContext.ColorHex(c); }

        // ───────────── Menu iniziale ─────────────

        void DrawMenu(float w, float h)
        {
            var civs = Civilizations.All;
            var r = Panel(new Rect(w * 0.5f - 330f, h * 0.5f - 300f, 660f, 600f));
            GUILayout.BeginArea(new Rect(r.x + 18, r.y + 14, r.width - 36, r.height - 28));
            GUILayout.Label("VEXILLUM", _title);
            GUILayout.Label("Prototipo: RTS medievale su larga scala", _small);
            GUILayout.Space(10);

            GUILayout.Label("<b>La tua civiltà</b>", _label);
            _playerCiv = CivPicker(civs, _playerCiv);
            GUILayout.Label(civs[_playerCiv].Description, _small);
            GUILayout.Space(8);
            GUILayout.Label("<b>Civiltà dell'avversario (IA)</b>", _label);
            _aiCiv = CivPicker(civs, _aiCiv);
            GUILayout.Space(8);

            GUILayout.Label("<b>Modalità</b>", _label);
            _mode = GUILayout.Toolbar(_mode, ModeLabels, _button);
            if (_mode == 1)
            {
                GUILayout.Label("Reggimenti per schieramento: " + ArmySizes[_armySize] + " (circa " + (ArmySizes[_armySize] * 100).ToString("N0") + " soldati)", _small);
                _armySize = Mathf.RoundToInt(GUILayout.HorizontalSlider(_armySize, 0, ArmySizes.Length - 1));
            }
            else
            {
                GUILayout.Label("Conquista le regioni, produci risorse, recluta e prendi la capitale nemica.", _small);
            }
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Seme della mappa", _label, GUILayout.Width(150));
            _seedText = GUILayout.TextField(_seedText, 9, GUILayout.Width(110));
            if (GUILayout.Button("Casuale", _button, GUILayout.Width(90))) { _seedText = UnityEngine.Random.Range(1, 99999).ToString(); GUI.FocusControl(null); }
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (MatchContext.Running && GUILayout.Button("Riprendi", _button, GUILayout.Height(36))) _menu = false;
            if (GUILayout.Button("<b>Inizia</b>", _button, GUILayout.Height(36))) Begin();
            GUILayout.EndHorizontal();
            GUILayout.Label("Replay salvati in: " + ReplayRecorderSystem.ReplayDirectory, _small);
            GUILayout.EndArea();
        }

        int CivPicker(CivDefinition[] civs, int current)
        {
            var labels = new string[civs.Length];
            for (int i = 0; i < civs.Length; i++) labels[i] = civs[i].Name + "\n<size=11>" + civs[i].Specialty + "</size>";
            return GUILayout.Toolbar(current, labels, _button, GUILayout.Height(44));
        }

        void Begin()
        {
            int seed;
            if (!int.TryParse(_seedText, out seed)) seed = _seedText.GetHashCode() & 0x7FFFFFFF;
            GUI.FocusControl(null);
            var civs = Civilizations.All;
            MatchSetup.StartMatch(new MatchSettings
            {
                PlayerCiv = civs[_playerCiv].Id,
                AiCiv = civs[_aiCiv].Id,
                BattleMode = _mode == 1,
                BattleRegiments = ArmySizes[_armySize],
                Seed = seed,
            });
            PlayerCommands.Paused = false;
            PlayerCommands.GameSpeed = 1f;
            PlayerCommands.ApplyTimeScale();
            _menu = false;
        }

        // ───────────── Barra superiore ─────────────

        void DrawTopBar(EntityManager em, float w)
        {
            var r = Panel(new Rect(0, 0, w, 34));
            int pt = MatchContext.PlayerTeam;
            if (pt >= MatchContext.TeamEntities.Length || !em.Exists(MatchContext.TeamEntities[pt])) return;
            var td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[pt]);
            float time = em.Exists(MatchContext.StateEntity) ? em.GetComponentData<GameState>(MatchContext.StateEntity).Time : 0f;
            string clock = ((int)time / 60).ToString("00") + ":" + ((int)time % 60).ToString("00");
            string speed = PlayerCommands.Paused ? "<color=#f5c542>PAUSA</color>" : "×" + PlayerCommands.GameSpeed.ToString("0.#");
            string res = MatchContext.BattleMode ? "" :
                Res("Cibo", td.Food, td.FoodRate) + "   " + Res("Legno", td.Wood, td.WoodRate) + "   " + Res("Oro", td.Gold, td.GoldRate) + "   ";
            string enemy = "";
            for (int t = 0; t < MatchContext.TeamEntities.Length; t++)
            {
                if (t == pt || !em.Exists(MatchContext.TeamEntities[t])) continue;
                var et = em.GetComponentData<TeamData>(MatchContext.TeamEntities[t]);
                enemy += "   <color=" + Hex(MatchContext.TeamColor(t)) + ">" + MatchContext.Civs[t].Name + "</color>: " + et.Soldiers.ToString("N0") + " soldati";
            }
            GUI.Label(new Rect(10, 7, w - 360, 24), "<color=" + Hex(MatchContext.TeamColor(pt)) + "><b>" + MatchContext.Civs[pt].Name + "</b></color>   " + res +
                "Soldati " + td.Soldiers.ToString("N0") + " (" + td.Regiments + " reggimenti)" + enemy, _label);
            GUI.Label(new Rect(w - 345, 7, 120, 24), clock + "  " + speed, _label);
            if (GUI.Button(new Rect(w - 220, 5, 60, 24), "Aiuto", _button)) _help = !_help;
            if (GUI.Button(new Rect(w - 155, 5, 70, 24), RenderSystem.ShowSoldiers ? "Icone" : "Soldati", _button)) RenderSystem.ShowSoldiers = !RenderSystem.ShowSoldiers;
            if (GUI.Button(new Rect(w - 80, 5, 72, 24), "Menu", _button)) { _menu = true; PlayerCommands.Paused = true; PlayerCommands.ApplyTimeScale(); }
        }

        static string Res(string name, float value, float rate)
        {
            string c = rate >= 0f ? "#9fd49f" : "#e88080";
            return name + " <b>" + Mathf.FloorToInt(value) + "</b> <color=" + c + ">(" + (rate >= 0 ? "+" : "") + rate.ToString("0.0") + "/s)</color>";
        }

        // ───────────── Municipio, fattorie e reclutamento ─────────────

        void DrawRecruit(EntityManager em, float w, float h)
        {
            if (MatchContext.BattleMode) return;
            int pt = MatchContext.PlayerTeam;
            var teamEntity = MatchContext.TeamEntities[pt];
            if (!em.Exists(teamEntity)) return;
            var civ = MatchContext.Civs[pt];
            var td = em.GetComponentData<TeamData>(teamEntity);
            var queue = em.GetBuffer<RecruitOrder>(teamEntity);

            var r = Panel(new Rect(10, h - 262, 540, 252));
            float x0 = r.x + 10, y = r.y + 6;

            // Municipio
            string tierText = "<b>Municipio</b>: tier " + td.Tier + " (" + GameRules.TierName(td.Tier) + ")";
            GUI.Label(new Rect(x0, y, 300, 22), tierText, _label);
            if (td.TierTimeLeft > 0f)
            {
                DrawBar(new Rect(x0 + 300, y + 7, 140, 8), 1f - td.TierTimeLeft / math.max(0.01f, td.TierTotalTime), new Color(0.9f, 0.75f, 0.25f));
                GUI.Label(new Rect(x0 + 300, y + 12, 140, 18), "→ tier " + (td.Tier + 1) + ": " + Mathf.CeilToInt(td.TierTimeLeft) + " s", _small);
                if (GUI.Button(new Rect(x0 + 446, y, 74, 22), "Annulla", _button)) MatchSetup.CancelTierUpgrade(em, pt);
            }
            else if (td.Tier < GameRules.MaxTier && GameRules.TierUpgrade(td.Tier + 1, out float uf, out float uw, out float ug, out float us))
            {
                GUI.enabled = td.Food >= uf && td.Wood >= uw && td.Gold >= ug;
                if (GUI.Button(new Rect(x0 + 300, y, 220, 22), "Evolvi a tier " + (td.Tier + 1) + " (T)  <size=11>" + Cost(uf, uw, ug) + ", " + us + " s</size>", _button))
                    MatchSetup.TryUpgradeTier(em, pt);
                GUI.enabled = true;
            }
            y += 28;

            // Fattorie
            int farms = 0, slots = 0, building = 0;
            var regions = _regionQuery.ToComponentDataArray<RegionData>(Allocator.Temp);
            foreach (var rd in regions)
            {
                if (rd.Owner != pt) continue;
                farms += rd.Farms;
                slots += rd.FarmSlots;
                if (rd.FarmBuildLeft > 0f) building++;
            }
            GUI.Label(new Rect(x0, y, 300, 22), "<b>Fattorie</b>: " + farms + " / " + slots + (building > 0 ? " (" + building + " in costruzione)" : "") +
                "  +" + (GameRules.FarmFood).ToString("0.0") + " cibo/s l'una", _small);
            GUI.enabled = td.Wood >= GameRules.FarmCostWood;
            string farmLabel = PlayerCommands.BuildFarmMode ? "<color=#f5c542>Scegli una regione…</color>" : "Costruisci fattoria (F)  <size=11>" + GameRules.FarmCostWood + " L</size>";
            if (GUI.Button(new Rect(x0 + 300, y, 220, 22), farmLabel, _button)) PlayerCommands.BuildFarmMode = !PlayerCommands.BuildFarmMode;
            GUI.enabled = true;
            y += 28;

            // Reclutamento: cinque classi, sbloccate dal tier del municipio
            GUI.Label(new Rect(x0, y, 400, 20), "<b>Reclutamento</b> (nella capitale)", _label);
            y += 22;
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var cls = (UnitClass)c;
                var st = civ.Stats(cls);
                bool unlocked = st.Tier <= td.Tier;
                bool afford = unlocked && td.Food >= st.CostFood && td.Wood >= st.CostWood && td.Gold >= st.CostGold && queue.Length < 8;
                var br = new Rect(x0 + c * 104, y, 100, 74);
                GUI.enabled = afford;
                string label = "<b>" + civ.UnitName(cls) + "</b>\n<size=11>" +
                               (unlocked ? st.RegimentSize + " uomini\n" + Cost(st.CostFood, st.CostWood, st.CostGold) : "richiede tier " + st.Tier) + "</size>";
                if (cls == UnitClass.Speciale) label = "<color=#f0c860>" + label + "</color>";
                if (GUI.Button(br, new GUIContent(label, cls == UnitClass.Speciale ? civ.SpecialDescription : GameRules.ClassName(cls)), _button))
                    MatchSetup.TryRecruit(em, pt, cls);
                GUI.enabled = true;
            }
            y += 80;
            queue = em.GetBuffer<RecruitOrder>(teamEntity);
            string q = queue.Length == 0 ? "Coda vuota" : "Coda: ";
            for (int i = 0; i < queue.Length; i++)
            {
                var o = queue[i];
                q += civ.UnitName(o.Class);
                if (i == 0) q += " (" + Mathf.CeilToInt(o.TimeLeft) + " s)";
                if (i < queue.Length - 1) q += ", ";
            }
            GUI.Label(new Rect(x0, y, 520, 36), q, _small);
            y += 36;
            if (queue.Length > 0 && GUI.Button(new Rect(x0, y, 150, 22), "Annulla l'ultimo", _button))
                MatchSetup.CancelLastRecruit(em, pt);
            GUI.Label(new Rect(x0 + 160, y + 2, 360, 22), "Mantenimento dell'esercito: " + td.Upkeep.ToString("0.0") + " cibo/s", _small);
            if (!string.IsNullOrEmpty(GUI.tooltip))
                GUI.Label(new Rect(r.x, r.y - 26, r.width, 24), GUI.tooltip, _label);
        }

        static string Cost(float food, float wood, float gold)
        {
            string s = "";
            if (food > 0) s += food + " C ";
            if (wood > 0) s += wood + " L ";
            if (gold > 0) s += gold + " O";
            return s.Trim();
        }

        // ───────────── Selezione ─────────────

        void DrawSelection(EntityManager em, float w, float h)
        {
            var sel = MatchContext.Selection;
            if (sel.Count == 0) return;
            float x = MatchContext.BattleMode ? 10 : 560;
            var r = Panel(new Rect(x, h - 214, 400, 204));
            if (sel.Count == 1 && em.Exists(sel[0]) && em.HasComponent<Regiment>(sel[0]))
            {
                var reg = em.GetComponentData<Regiment>(sel[0]);
                var st = em.GetComponentData<RegimentStats>(sel[0]).Value;
                string cls = reg.Class == UnitClass.Speciale ? "unità speciale, " + GameRules.ClassName(reg.Archetype) : GameRules.ClassName(reg.Class);
                string txt = "<b>" + MatchContext.RegimentName(reg.Id) + "</b>  (" + cls + ", tier " + st.Tier + ")\n" +
                             "Soldati: " + reg.Alive + " / " + reg.MaxSoldiers + "\n" +
                             "Morale: " + Mathf.RoundToInt(reg.Morale) + " / " + Mathf.RoundToInt(st.MoraleMax) + "   Stato: " + GameRules.ModeName(reg.Mode) + "\n" +
                             "Velocità " + st.Speed.ToString("0.0") + " m/s   Mischia " + st.MeleeDamage.ToString("0") + "/" + st.MeleeInterval.ToString("0.0") + " s" +
                             (st.IsRanged ? "\nTiro " + st.RangedDamage.ToString("0") + " a " + st.RangedRange.ToString("0") + " m" : "") +
                             (st.ChargeBonus > 0 ? "   Carica +" + st.ChargeBonus.ToString("0") : "") +
                             (st.BonusVsCavalry > 0 ? "   Anti-cavalleria +" + st.BonusVsCavalry.ToString("0") : "");
                GUI.Label(new Rect(r.x + 10, r.y + 6, 380, 150), txt, _label);
                DrawBar(new Rect(r.x + 10, r.y + 160, 380, 8), reg.Alive / (float)math.max(1, reg.MaxSoldiers), new Color(0.75f, 0.2f, 0.2f));
                DrawBar(new Rect(r.x + 10, r.y + 172, 380, 8), reg.Morale / math.max(1f, st.MoraleMax), new Color(0.9f, 0.75f, 0.25f));
            }
            else
            {
                int alive = 0, total = 0;
                var counts = new int[UnitClasses.Count];
                foreach (var e in sel)
                {
                    if (!em.Exists(e) || !em.HasComponent<Regiment>(e)) continue;
                    var reg = em.GetComponentData<Regiment>(e);
                    alive += reg.Alive;
                    total += reg.MaxSoldiers;
                    counts[(int)reg.Class]++;
                }
                var civ = MatchContext.Civs[MatchContext.PlayerTeam];
                string txt = "<b>" + sel.Count + " reggimenti</b>  —  " + alive.ToString("N0") + " / " + total.ToString("N0") + " soldati\n";
                for (int c = 0; c < UnitClasses.Count; c++) if (counts[c] > 0) txt += civ.UnitName((UnitClass)c) + ": " + counts[c] + "   ";
                txt += "\n\nClic destro: movimento in blocco (alla velocità del più lento).\nDestro trascinato: schieramento in linea.";
                GUI.Label(new Rect(r.x + 10, r.y + 6, 380, 150), txt, _label);
            }
            if (GUI.Button(new Rect(r.x + 10, r.y + 182, 90, 18), "Fermi", _button)) PlayerCommands.Halt();
        }

        void DrawBar(Rect r, float t, Color c)
        {
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(r, _white);
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(t), r.height), _white);
            GUI.color = Color.white;
        }

        void DrawSelectionBox()
        {
            if (!PlayerCommands.Dragging) return;
            var a = PlayerCommands.DragStart / _scale;
            var b = PlayerCommands.DragEnd / _scale;
            float hh = Screen.height / _scale;
            var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), hh - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x), hh - Mathf.Min(a.y, b.y));
            GUI.color = new Color(1f, 0.86f, 0.3f, 0.15f);
            GUI.DrawTexture(r, _white);
            GUI.color = new Color(1f, 0.86f, 0.3f, 0.8f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1), _white);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 1, r.width, 1), _white);
            GUI.DrawTexture(new Rect(r.x, r.y, 1, r.height), _white);
            GUI.DrawTexture(new Rect(r.xMax - 1, r.y, 1, r.height), _white);
            GUI.color = Color.white;
        }

        // ───────────── Registro eventi ─────────────

        void DrawLog(float w, float h)
        {
            var log = MatchContext.Log;
            int n = Mathf.Min(8, log.Count);
            if (n == 0) return;
            var r = new Rect(w - 420, 44, 410, 20 * n + 10);
            GUI.color = new Color(1, 1, 1, 0.85f);
            GUI.Box(r, GUIContent.none, _box);
            GUI.color = Color.white;
            for (int i = 0; i < n; i++)
            {
                var e = log[log.Count - n + i];
                string t = ((int)e.Time / 60).ToString("00") + ":" + ((int)e.Time % 60).ToString("00");
                GUI.Label(new Rect(r.x + 8, r.y + 5 + i * 20, r.width - 16, 20), t + "  <color=" + Hex(e.Color) + ">" + e.Text + "</color>", _log);
            }
        }

        // ───────────── Minimappa ─────────────

        void DrawMinimap(EntityManager em, float w, float h)
        {
            var map = MatchContext.Map;
            var tex = WorldView.TerritoryTexture;
            if (map == null || tex == null) return;
            float size = 210f;
            var r = Panel(new Rect(w - size - 20, h - size - 20, size + 10, size + 10));
            var inner = new Rect(r.x + 5, r.y + 5, size, size);
            GUI.DrawTexture(inner, tex, ScaleMode.StretchToFill, false);

            // Reggimenti
            var regs = _regimentQuery.ToComponentDataArray<Regiment>(Allocator.Temp);
            foreach (var reg in regs)
            {
                if (reg.Alive <= 0) continue;
                var p = MapToMini(reg.Centroid, map, inner);
                float s = 2f + math.sqrt(reg.Alive) * 0.35f;
                GUI.color = reg.Mode == RegimentMode.Rotta ? new Color(1, 1, 1, 0.8f) : Color.Lerp(MatchContext.TeamColor(reg.Team), Color.white, 0.25f);
                GUI.DrawTexture(new Rect(p.x - s * 0.5f, p.y - s * 0.5f, s, s), _white);
            }
            GUI.color = Color.white;

            // Area inquadrata
            if (CameraRig.Cam != null)
            {
                var corners = new Vector2[4];
                var screen = new[] { new Vector2(0, 0), new Vector2(Screen.width, 0), new Vector2(Screen.width, Screen.height), new Vector2(0, Screen.height) };
                bool ok = true;
                for (int i = 0; i < 4; i++)
                {
                    if (!CameraRig.GroundPoint(screen[i], out var g)) { ok = false; break; }
                    corners[i] = MapToMini(new float2(g.x, g.z), map, inner);
                }
                if (ok)
                {
                    GUI.color = new Color(1, 1, 1, 0.7f);
                    for (int i = 0; i < 4; i++) DrawLine(corners[i], corners[(i + 1) % 4], inner);
                    GUI.color = Color.white;
                }
            }

            // Clic sulla minimappa: sposta la telecamera; destro: ordine di movimento
            var ev = Event.current;
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && inner.Contains(ev.mousePosition))
            {
                float2 world = MiniToMap(ev.mousePosition, map, inner);
                if (ev.button == 0) CameraRig.FocusOn(world);
                else if (ev.button == 1 && ev.type == EventType.MouseDown)
                {
                    var pc = PlayerCommands.Instance;
                    if (pc != null) pc.OrderMove(em, world);
                }
                ev.Use();
            }
        }

        static Vector2 MapToMini(float2 p, MapDefinition map, Rect inner)
        {
            float u = p.x / map.Width + 0.5f;
            float v = p.y / map.Height + 0.5f;
            return new Vector2(inner.x + u * inner.width, inner.y + (1f - v) * inner.height);
        }

        static float2 MiniToMap(Vector2 m, MapDefinition map, Rect inner)
        {
            float u = (m.x - inner.x) / inner.width;
            float v = 1f - (m.y - inner.y) / inner.height;
            return new float2((u - 0.5f) * map.Width, (v - 0.5f) * map.Height);
        }

        void DrawLine(Vector2 a, Vector2 b, Rect clip)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) / 2f);
            for (int i = 0; i <= steps; i++)
            {
                var p = Vector2.Lerp(a, b, steps == 0 ? 0 : i / (float)steps);
                if (clip.Contains(p)) GUI.DrawTexture(new Rect(p.x, p.y, 1.5f, 1.5f), _white);
            }
        }

        // ───────────── Aiuto e fine partita ─────────────

        void DrawHelp(float w, float h)
        {
            var r = Panel(new Rect(w * 0.5f - 300, 60, 600, 500));
            string t =
                "<b>Comandi</b>\n\n" +
                "WASD / frecce: muovi la telecamera   Q/E: ruota\n" +
                "Rotella: zoom (fino alla vista strategica)   Tasto centrale: trascina la mappa\n" +
                "Sinistro: seleziona   Trascinamento: selezione ad area   Shift: aggiungi\n" +
                "Doppio clic: tutti i reggimenti della stessa classe a schermo\n" +
                "Destro: muovi (l'armata mantiene la disposizione) / attacca un nemico\n" +
                "Destro trascinato: schiera i selezionati in linea lungo il tratto\n" +
                "Ctrl+1..9: salva gruppo   1..9: richiama (due volte: centra)\n" +
                "Spazio: pausa   + / -: velocità   H: capitale   Esc: deseleziona   F1: aiuto\n" +
                "F: costruisci fattoria   T: evolvi il municipio\n\n" +
                "<b>Regole</b>\n\n" +
                "Le regioni si conquistano restando vicino al vessillo con almeno " + GameRules.CaptureMinSoldiers + " soldati e senza nemici.\n" +
                "Producono solo se collegate alla capitale attraverso regioni proprie.\n" +
                "Risorse: cibo dalle fattorie (costruibili in ogni regione propria, distrutte se la regione cade),\n" +
                "legno dalle segherie e oro dalle miniere (giacimenti infiniti da conquistare e tenere).\n" +
                "Il municipio sblocca le unità: tier 1 fanteria e arcieri, 2 picchieri, 3 cavalleria, 4 unità speciale.\n" +
                "Fuori dai rifornimenti il morale cala; senza cibo cala più in fretta.\n" +
                "Sotto " + GameRules.RoutThreshold + " di morale un reggimento va in rotta.\n" +
                "Vince chi prende la capitale nemica (in battaglia campale: chi annienta o mette in rotta l'esercito avversario).";
            GUI.Label(new Rect(r.x + 14, r.y + 10, r.width - 28, r.height - 20), t, _small);
        }

        void DrawEnd(float w, float h)
        {
            var r = Panel(new Rect(w * 0.5f - 230, h * 0.5f - 110, 460, 220));
            bool won = MatchContext.Winner == MatchContext.PlayerTeam;
            string title = MatchContext.Winner < 0 ? "Pareggio" : (won ? "<color=#9fd49f>Vittoria</color>" : "<color=#e88080>Sconfitta</color>");
            GUI.Label(new Rect(r.x + 16, r.y + 12, r.width - 32, 30), title, _title);
            string replay = !string.IsNullOrEmpty(MatchContext.ReplayError)
                ? "Errore nel salvataggio del replay: " + MatchContext.ReplayError
                : (string.IsNullOrEmpty(MatchContext.ReplayPath) ? "Salvataggio del replay in corso…" : "Replay: " + MatchContext.ReplayPath);
            GUI.Label(new Rect(r.x + 16, r.y + 50, r.width - 32, 110), "Motivo: " + MatchContext.EndReason + "\n\n" + replay, _small);
            if (GUI.Button(new Rect(r.x + 16, r.y + 172, 200, 32), "Nuova partita", _button)) _menu = true;
            if (GUI.Button(new Rect(r.x + 236, r.y + 172, 200, 32), "Apri cartella replay", _button))
                Application.OpenURL("file://" + ReplayRecorderSystem.ReplayDirectory);
        }
    }
}
