using System.Collections.Generic;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Interfaccia in IMGUI (nessun asset): menu iniziale, barra delle risorse, costruzione, pannello della selezione
    /// (addestramento, coda, ricerca, commercio, demolizione), unità in attesa di raggruppamento, registro, minimappa,
    /// barre della vita, riquadro di selezione e schermata di fine partita. Tutte le azioni passano da <see cref="GameSession.Issue"/>.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Hud : MonoBehaviour
    {
        public static bool PointerOverUI;
        public static bool ShowHelp;

        static Hud _instance;
        static string _notice = "";
        static float _noticeUntil;
        static bool _menuOpen = true;
        static ushort _confirmDemolish;
        static bool _endHidden;

        readonly MatchConfig _config = new MatchConfig();
        readonly List<Rect> _uiRects = new List<Rect>();
        readonly List<Rect> _prevRects = new List<Rect>();
        string _seedText = "1";
        Vector2 _logScroll;
        Texture2D _white;
        GUIStyle _box, _label, _small, _title, _button, _center;
        bool _styles;

        void Awake() { _instance = this; }
        void OnDestroy() { if (_instance == this) _instance = null; }

        public static void Notify(string text)
        {
            _notice = text;
            _noticeUntil = Time.unscaledTime + 4f;
        }

        public static void ToggleMenu() { _menuOpen = !_menuOpen; }
        /// <summary>Menu aperto: la partita resta in pausa.</summary>
        public static bool MenuOpen { get { return _menuOpen; } }
        public static void AskDemolish(ushort building) { _confirmDemolish = building; }

        void Update()
        {
            // Rettangoli dell'interfaccia del fotogramma precedente: l'input del mondo li ignora
            var mp = InputShim.MousePosition;
            var gui = new Vector2(mp.x, Screen.height - mp.y);
            bool over = false;
            foreach (var r in _prevRects) if (r.Contains(gui)) { over = true; break; }
            PointerOverUI = over || _menuOpen || !GameSession.Running;
        }

        void Styles()
        {
            if (_styles) return;
            _styles = true;
            _white = Texture2D.whiteTexture;
            _box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 6, 6) };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true, wordWrap = false };
            _small = new GUIStyle(_label) { fontSize = 11, wordWrap = true };
            _title = new GUIStyle(_label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _center = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 12, richText = true, wordWrap = true, alignment = TextAnchor.MiddleCenter };
        }

        Rect Panel(Rect r)
        {
            _uiRects.Add(r);
            GUI.Box(r, GUIContent.none, _box);
            GUI.Box(r, GUIContent.none, _box);
            return r;
        }

        void OnGUI()
        {
            Styles();
            if (Event.current.type == EventType.Layout) { _prevRects.Clear(); _prevRects.AddRange(_uiRects); _uiRects.Clear(); }
            var session = GameSession.Instance;
            var match = GameSession.Match;
            if (match == null || _menuOpen) { Menu(session, match); return; }

            WorldOverlays(match);
            TopBar(session, match);
            BuildMenu(match);
            SelectionPanel(match);
            PoolPanel(match);
            LogPanel(session);
            Minimap(match);
            Notice();
            if (_confirmDemolish != 0) DemolishDialog(match);
            if (ShowHelp) Help();
            if (match.Over && !_endHidden) EndScreen(session, match);
        }

        // ───────────── Menu ─────────────

        void Menu(GameSession session, SimMatch match)
        {
            float w = 560f, h = 520f;
            var r = Panel(new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h));
            GUILayout.BeginArea(new Rect(r.x + 16, r.y + 12, r.width - 32, r.height - 24));
            GUILayout.Label("VEXILLUM", _title);
            GUILayout.Label("Strategia medievale in tempo reale. La simulazione è quella del nucleo C# (stessa dello strumento di bilanciamento).", _small);
            GUILayout.Space(8);

            GUILayout.Label("Mappa", _label);
            var maps = MapLibrary.All;
            int mapIdx = 0;
            for (int i = 0; i < maps.Length; i++) if (maps[i].Id == _config.MapId) mapIdx = i;
            var names = new string[maps.Length];
            for (int i = 0; i < maps.Length; i++) names[i] = maps[i].Name;
            mapIdx = GUILayout.SelectionGrid(mapIdx, names, 3, _button);
            _config.MapId = maps[mapIdx].Id;
            GUILayout.Label(maps[mapIdx].Description, _small);

            var civs = Civilizations.All;
            var civNames = new string[civs.Length];
            for (int i = 0; i < civs.Length; i++) civNames[i] = civs[i].Name;
            GUILayout.Space(6);
            GUILayout.Label(_config.HumanPlays ? "La tua civiltà" : "Civiltà blu (IA)", _label);
            int pc = GUILayout.SelectionGrid(Mathf.Max(0, Civilizations.IndexOf(_config.PlayerCiv)), civNames, 4, _button);
            _config.PlayerCiv = civs[pc].Id;
            GUILayout.Label(civs[pc].Specialty + ". " + civs[pc].Description, _small);
            GUILayout.Label("Avversario (IA)", _label);
            int ec = GUILayout.SelectionGrid(Mathf.Max(0, Civilizations.IndexOf(_config.EnemyCiv)), civNames, 4, _button);
            _config.EnemyCiv = civs[ec].Id;
            _config.EnemyLevel = (AiLevel)GUILayout.SelectionGrid((int)_config.EnemyLevel, new[] { "Facile", "Media", "Difficile" }, 3, _button);

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            _config.BattleMode = GUILayout.Toggle(_config.BattleMode, " Battaglia campale (eserciti schierati, niente economia)");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            _config.HumanPlays = !GUILayout.Toggle(!_config.HumanPlays, " Guarda due IA (nessun comando, niente nebbia)");
            _config.RecordReplay = GUILayout.Toggle(_config.RecordReplay, " Registra replay");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Seme", GUILayout.Width(40));
            _seedText = GUILayout.TextField(_seedText, 9, GUILayout.Width(90));
            if (int.TryParse(_seedText, out int seed)) _config.Seed = seed;
            if (GUILayout.Button("Casuale", GUILayout.Width(80))) { _config.Seed = Random.Range(1, 999999); _seedText = _config.Seed.ToString(); }
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Inizia la partita", _button, GUILayout.Height(34)))
            {
                session.StartMatch(new MatchConfig
                {
                    MapId = _config.MapId, PlayerCiv = _config.PlayerCiv, EnemyCiv = _config.EnemyCiv, EnemyLevel = _config.EnemyLevel,
                    BattleMode = _config.BattleMode, Seed = _config.Seed, HumanPlays = _config.HumanPlays, RecordReplay = _config.RecordReplay,
                });
                var m = GameSession.Match;
                var start = m.Teams[GameSession.PlayerTeam].CapitalPos;
                CameraRig.FocusOn(new Vector2(start.X, start.Y), m.Settings.BattleMode ? 420f : 320f);
                _menuOpen = false;
                _endHidden = false;
            }
            if (match != null && GUILayout.Button("Riprendi", _button, GUILayout.Height(34))) _menuOpen = false;
            if (match != null && GUILayout.Button("Abbandona", _button, GUILayout.Height(34))) session.EndMatch();
            if (GUILayout.Button("Esci", _button, GUILayout.Height(34), GUILayout.Width(70))) Application.Quit();
            GUILayout.EndHorizontal();
            if (session != null && !string.IsNullOrEmpty(session.ReplayError)) GUILayout.Label("Replay: " + session.ReplayError, _small);
            else if (session != null && !string.IsNullOrEmpty(session.ReplayPath)) GUILayout.Label("Ultimo replay: " + session.ReplayPath, _small);
            GUILayout.EndArea();
        }

        // ───────────── Barra superiore ─────────────

        void TopBar(GameSession session, SimMatch match)
        {
            var td = match.Teams[GameSession.PlayerTeam];
            var r = Panel(new Rect(0, 0, Screen.width, 30));
            float x = 10;
            string tier = GameRules.TierName(td.Tier) + (td.TierTimeLeft > 0f ? " → " + GameRules.TierName(td.Tier + 1) + " " + Pct(1f - td.TierTimeLeft / Mathf.Max(1f, td.TierTotalTime)) : "");
            string[] parts =
            {
                "<b>Cibo</b> " + td.Food.ToString("0") + " <color=#9c9>(" + Signed(td.FoodRate) + "/s, esercito −" + td.Upkeep.ToString("0.0") + ")</color>",
                "<b>Legno</b> " + td.Wood.ToString("0") + " <color=#9c9>(" + Signed(td.WoodRate) + "/s)</color>",
                "<b>Oro</b> " + td.Gold.ToString("0") + " <color=#9c9>(" + Signed(td.GoldRate) + "/s)</color>",
                "<b>Esercito</b> " + td.Soldiers + " unità, " + td.Regiments + " regg.",
                "<b>" + td.Civ.Name + "</b> · " + tier,
            };
            foreach (var p in parts)
            {
                var size = _label.CalcSize(new GUIContent(StripTags(p)));
                GUI.Label(new Rect(x, 6, size.x + 30, 22), p, _label);
                x += size.x + 34;
            }
            string right = Clock(match.Time) + "   ×" + session.Speed.ToString("0.#") + (session.Paused ? "  <b>PAUSA</b>" : "");
            GUI.Label(new Rect(Screen.width - 330, 6, 200, 22), right, _label);
            if (GUI.Button(new Rect(Screen.width - 120, 4, 52, 22), session.Paused ? "▶" : "❚❚")) session.Paused = !session.Paused;
            if (GUI.Button(new Rect(Screen.width - 64, 4, 58, 22), "Menu")) _menuOpen = true;
        }

        // ───────────── Costruzione ─────────────

        static readonly BuildingKind[] BuildOrder =
        {
            BuildingKind.Fattoria, BuildingKind.Granaio, BuildingKind.Segheria, BuildingKind.Miniera, BuildingKind.Caserma,
            BuildingKind.TiroConArco, BuildingKind.Scuderia, BuildingKind.Fabbro, BuildingKind.Torre, BuildingKind.Muro,
            BuildingKind.LaboratorioAssedio, BuildingKind.Universita, BuildingKind.Castello,
        };

        public static bool CanAffordBuilding(SimMatch match, BuildingKind k)
        {
            var td = match.Teams[GameSession.PlayerTeam];
            GameRules.BuildingCostFull(k, out float wood, out float gold, out _);
            return td.Wood >= wood && td.Gold >= gold;
        }

        void BuildMenu(SimMatch match)
        {
            if (!match.Settings.HumanA || match.Settings.BattleMode) return;
            var td = match.Teams[GameSession.PlayerTeam];
            var input = PlayerInput.Instance;
            float bw = 92, bh = 40;
            int cols = 2;
            int rows = (BuildOrder.Length + cols - 1) / cols;
            var r = Panel(new Rect(6, Screen.height - 24 - rows * (bh + 4) - 190, cols * (bw + 4) + 12, rows * (bh + 4) + 30));
            GUI.Label(new Rect(r.x + 8, r.y + 4, 200, 20), "<b>Costruisci</b>", _label);
            for (int i = 0; i < BuildOrder.Length; i++)
            {
                var k = BuildOrder[i];
                GameRules.BuildingCostFull(k, out float wood, out float gold, out float secs);
                int tier = GameRules.BuildingTier(k);
                bool locked = td.Tier < tier;
                string cost = locked ? "tier " + tier : wood.ToString("0") + "L" + (gold > 0 ? " " + gold.ToString("0") + "O" : "");
                var br = new Rect(r.x + 6 + (i % cols) * (bw + 4), r.y + 24 + (i / cols) * (bh + 4), bw, bh);
                GUI.enabled = !locked;
                bool active = input != null && input.PlaceKind == (int)k;
                if (GUI.Toggle(br, active, GameRules.BuildingName(k) + "\n<size=10>" + cost + "</size>", _button) != active && input != null)
                    input.PlaceKind = active ? -1 : (int)k;
                GUI.enabled = true;
            }
        }

        // ───────────── Selezione ─────────────

        void SelectionPanel(SimMatch match)
        {
            var input = PlayerInput.Instance;
            if (input == null) return;
            if (input.SelectedBuilding != 0)
            {
                var b = PlayerInput.FindBuilding(match, input.SelectedBuilding);
                if (b != null) { BuildingPanel(match, b); return; }
            }
            if (input.Selected.Count > 0) RegimentPanel(match, input);
        }

        Rect BottomPanel(float height)
        {
            float w = Mathf.Min(620f, Screen.width - 520f);
            return Panel(new Rect((Screen.width - w) * 0.5f, Screen.height - height - 6, w, height));
        }

        void RegimentPanel(SimMatch match, PlayerInput input)
        {
            var regs = new List<SimRegiment>();
            foreach (var id in input.Selected) { var x = PlayerInput.FindRegiment(match, id); if (x != null) regs.Add(x); }
            if (regs.Count == 0) return;
            bool ownSel = regs[0].Team == GameSession.PlayerTeam && match.Settings.HumanA;
            var r = BottomPanel(ownSel ? 184 : 150);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12));
            if (regs.Count == 1)
            {
                var g = regs[0];
                var civ = match.Teams[g.Team].Civ;
                var st = g.St;
                GUILayout.Label("<b>" + civ.UnitName(g.Class) + "</b> (" + GameRules.ClassName(g.Class) + ") · " + (g.Team == GameSession.PlayerTeam ? "tuo" : "nemico") + (g.Forming ? " · in formazione" : ""), _label);
                GUILayout.Label("Unità " + g.Alive + "/" + g.MaxSoldiers + " (×" + GameRules.SoldierScale + " uomini) · " + GameRules.FormationName(g.Kind) + " · " + GameRules.ModeName(g.Mode) + (g.Hold ? " · tiene la posizione" : "") + (g.Patrol ? " · pattuglia" : ""), _label);
                string atk = st.RangedDamage > 0f ? "tiro " + st.RangedDamage.ToString("0") + " a " + st.RangedRange.ToString("0") + " m" : "mischia " + st.MeleeDamage.ToString("0");
                GUILayout.Label("Vita " + st.Health.ToString("0") + " · " + atk + " · armatura " + Pct(st.Armor) + " · velocità " + st.Speed.ToString("0.0") + " m/s · uccisioni " + g.Kills, _small);
            }
            else
            {
                int alive = 0;
                foreach (var g in regs) alive += g.Alive;
                GUILayout.Label("<b>" + regs.Count + " reggimenti</b> · " + alive + " unità", _label);
                var sb = new System.Text.StringBuilder();
                var counts = new Dictionary<UnitClass, int>();
                foreach (var g in regs) { counts.TryGetValue(g.Class, out int c); counts[g.Class] = c + 1; }
                foreach (var kv in counts) sb.Append(kv.Value).Append("× ").Append(match.Teams[regs[0].Team].Civ.UnitName(kv.Key)).Append("   ");
                GUILayout.Label(sb.ToString(), _small);
            }
            if (ownSel)
            {
                var own = input.OwnSelected(match);
                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Tieni (H)", _button, GUILayout.Height(28))) GameSession.Issue(GameCommand.Hold(GameSession.PlayerTeam, own));
                if (GUILayout.Button("Fermati (X)", _button, GUILayout.Height(28))) GameSession.Issue(GameCommand.Stop(GameSession.PlayerTeam, own));
                GUI.enabled = own.Length > 1;
                if (GUILayout.Button("Unisci (M)", _button, GUILayout.Height(28))) GameSession.Issue(GameCommand.Merge(GameSession.PlayerTeam, own));
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                FormationButtons(regs);
                // Il suggerimento del pulsante sotto il mouse prende il posto della riga di aiuto
                GUILayout.Label(string.IsNullOrEmpty(GUI.tooltip) ? "Destro: muovi/attacca · destro trascinato: linea · Ctrl+destro: pattuglia" : GUI.tooltip, _small);
            }
            GUILayout.EndArea();
        }

        static readonly FormationKind[] Formations = { FormationKind.Linea, FormationKind.Colonna, FormationKind.Quadrato, FormationKind.Cuneo, FormationKind.Sparso };
        static readonly string[] FormationTips =
        {
            "Linea: la formazione di base.",
            "Colonna di marcia: +25% di velocità fuori dal combattimento, +30% di danno subito.",
            "Quadrato (fanteria, picchieri): metà del danno dalla cavalleria in mischia, +25% dai tiri, velocità −40%.",
            "Cuneo (cavalleria): carica più forte (bonus ×1,4), +15% di danno subito in mischia.",
            "Ordine sparso (tiratori): spaziatura larga, meno colpiti dalle frecce, +30% di danno subito in mischia.",
        };

        /// <summary>Un pulsante per formazione: attivo se almeno un reggimento selezionato può assumerla; evidenziato se tutti ce l'hanno.</summary>
        void FormationButtons(List<SimRegiment> regs)
        {
            var own = new List<ushort>();
            foreach (var g in regs) if (g.Team == GameSession.PlayerTeam && !g.Forming) own.Add(g.Id);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Formations.Length; i++)
            {
                var k = Formations[i];
                bool allowed = false, all = true;
                foreach (var g in regs)
                {
                    if (g.Team != GameSession.PlayerTeam || g.Forming) continue;
                    if (GameRules.FormationAllowed(g.Class, g.Archetype, k)) allowed = true;
                    if (g.Kind != k) all = false;
                }
                GUI.enabled = allowed;
                string label = (all ? "● " : "") + GameRules.FormationName(k);
                if (GUILayout.Button(new GUIContent(label, FormationTips[i]), _button, GUILayout.Height(24)))
                    GameSession.Issue(GameCommand.Formation(GameSession.PlayerTeam, own.ToArray(), k));
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        void BuildingPanel(SimMatch match, SimBuilding b)
        {
            var td = match.Teams[b.Team];
            bool own = b.Team == GameSession.PlayerTeam && match.Settings.HumanA;
            float h = own && (SimMatch.IsProducer(b) || b.Kind == BuildingKind.Municipio || b.Kind == BuildingKind.Fabbro || b.Kind == BuildingKind.Universita) ? 250f : 130f;
            var r = BottomPanel(h);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12));
            string state = !b.Complete ? " · in costruzione " + Pct(1f - b.BuildLeft / Mathf.Max(1f, b.BuildTime)) : "";
            if (b.UpgradeTo > 0) state += " · livello " + b.UpgradeTo + " in corso " + Pct(1f - b.UpgradeLeft / Mathf.Max(1f, b.UpgradeTotal));
            string lvl = b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera ? " · livello " + b.Level : "";
            GUILayout.Label("<b>" + GameRules.BuildingName(b.Kind) + "</b> " + (b.Team == GameSession.PlayerTeam ? "" : "(nemico) ") + lvl + state, _label);
            GUILayout.Label("Punti vita " + b.Hp.ToString("0") + "/" + b.MaxHp.ToString("0"), _small);
            if (b.Kind == BuildingKind.Fattoria) GUILayout.Label(b.Granary != null ? "Servita da un granaio: produce cibo." : "<color=#f99>Nessun granaio a portata: non produce.</color>", _small);
            if (!own) { GUILayout.EndArea(); return; }

            if (b.Complete && SimMatch.IsProducer(b)) TrainSection(match, b);
            if (b.Kind == BuildingKind.Municipio) TownSection(match, td);
            if (b.Kind == BuildingKind.Fabbro && b.Complete) SmithSection(match, td);
            TechSection(match, td, b);
            if ((b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera) && b.Complete && b.UpgradeTo == 0 && b.Level < GameRules.MaxExtractorLevel)
            {
                GameRules.ExtractorUpgrade(b.Level + 1, out float w, out float g, out float s);
                GUI.enabled = td.Tier >= b.Level + 1 && td.Wood >= w && td.Gold >= g;
                if (GUILayout.Button("Migliora al livello " + (b.Level + 1) + " (resa ×" + GameRules.ExtractorYield(b.Level + 1).ToString("0.#") + ") — " + w.ToString("0") + "L " + g.ToString("0") + "O" + (td.Tier < b.Level + 1 ? " · serve tier " + (b.Level + 1) : ""), _button, GUILayout.Height(26)))
                    GameSession.Issue(GameCommand.UpgradeExtractor(GameSession.PlayerTeam, b.Id));
                GUI.enabled = true;
            }
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Destro sul terreno: punto di raduno" + (td.HasRally ? " (attivo)" : ""), _small);
            if (td.HasRally && GUILayout.Button("Togli raduno", GUILayout.Width(100))) GameSession.Issue(GameCommand.Rally(GameSession.PlayerTeam, td.Rally, false));
            if (b.Kind != BuildingKind.Municipio && GUILayout.Button("Demolisci (Canc)", GUILayout.Width(130))) _confirmDemolish = b.Id;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void TrainSection(SimMatch match, SimBuilding b)
        {
            var td = match.Teams[b.Team];
            GUILayout.BeginHorizontal();
            int shown = 0;
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var cls = (UnitClass)c;
                if (!GameRules.CanTrain(b.Kind, cls)) continue;
                var st = td.Civ.Stats(cls);
                GameRules.UnitCost(st, out float f, out float w, out float g);
                bool locked = st.Tier > td.Tier;
                GUI.enabled = !locked;
                string label = td.Civ.UnitName(cls) + "\n<size=10>" + (locked ? "tier " + st.Tier : Cost(f, w, g) + " ·" + (GameRules.UnitTrainTime(st) * match.TrainTimeMul(b.Team, cls)).ToString("0") + "s") + "</size>";
                if (GUILayout.Button(new GUIContent(label, "Clic: 1 unità · Maiusc+clic: un reggimento (" + st.RegimentSize + ")"), _button, GUILayout.Width(98), GUILayout.Height(42)))
                {
                    int n = Event.current.shift ? st.RegimentSize : 1;
                    GameSession.Issue(GameCommand.Train(GameSession.PlayerTeam, b.Id, cls, n));
                }
                GUI.enabled = true;
                if (++shown % 5 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
            }
            GUILayout.EndHorizontal();
            // Coda
            GUILayout.BeginHorizontal();
            string cur = b.Training >= 0 ? td.Civ.UnitName((UnitClass)b.Training) + " " + b.TrainLeft.ToString("0") + "s" : "nessuna";
            GUILayout.Label("In addestramento: " + cur + " · in coda " + b.TrainQueue.Count, _small);
            GUI.enabled = b.TrainQueue.Count > 0 || b.Training >= 0;
            if (GUILayout.Button("Annulla 1", GUILayout.Width(80))) GameSession.Issue(GameCommand.CancelTrain(GameSession.PlayerTeam, b.Id, 1));
            if (GUILayout.Button("Svuota", GUILayout.Width(60))) GameSession.Issue(GameCommand.CancelTrain(GameSession.PlayerTeam, b.Id, b.TrainQueue.Count + 1));
            GUI.enabled = true;
            string auto = b.AutoClass >= 0 ? td.Civ.UnitName((UnitClass)b.AutoClass) : "spenta";
            if (GUILayout.Button("Auto: " + auto, GUILayout.Width(150)))
            {
                // Cicla tra spenta e le classi sbloccate che l'edificio addestra
                int next = -1;
                for (int k = 1; k <= UnitClasses.Count; k++)
                {
                    int c = (b.AutoClass + k + UnitClasses.Count + 1) % (UnitClasses.Count + 1) - 1;
                    if (c < 0) { next = -1; break; }
                    if (GameRules.CanTrain(b.Kind, (UnitClass)c) && td.Civ.Stats((UnitClass)c).Tier <= td.Tier) { next = c; break; }
                }
                GameSession.Issue(GameCommand.AutoProduce(GameSession.PlayerTeam, b.Id, next));
            }
            GUILayout.EndHorizontal();
        }

        void TownSection(SimMatch match, SimTeam td)
        {
            GUILayout.BeginHorizontal();
            if (td.Tier < GameRules.MaxTier && td.TierTimeLeft <= 0f)
            {
                GameRules.TierUpgrade(td.Tier + 1, out float f, out float w, out float g, out float s);
                GUI.enabled = td.Food >= f && td.Wood >= w && td.Gold >= g;
                if (GUILayout.Button("Evolvi a " + GameRules.TierName(td.Tier + 1) + "\n<size=10>" + Cost(f, w, g) + " · " + s.ToString("0") + "s</size>", _button, GUILayout.Width(170), GUILayout.Height(40)))
                    GameSession.Issue(GameCommand.UpgradeTier(GameSession.PlayerTeam));
                GUI.enabled = true;
            }
            if (td.Tier >= GameRules.TradeTier)
            {
                string[] res = { "cibo", "legno", "oro" };
                GUILayout.BeginVertical();
                GUILayout.Label("Commercio (lotto di " + GameRules.TradeLot.ToString("0") + ")", _small);
                GUILayout.BeginHorizontal();
                for (int from = 0; from < 3; from++)
                    for (int to = 0; to < 3; to++)
                    {
                        if (from == to) continue;
                        GUI.enabled = td.GetRes(from) >= GameRules.TradeLot;
                        if (GUILayout.Button(res[from] + "→" + res[to] + " " + match.TradeQuote(GameSession.PlayerTeam, from, to).ToString("0"), GUILayout.Height(22)))
                            GameSession.Issue(GameCommand.Trade(GameSession.PlayerTeam, from, to));
                        GUI.enabled = true;
                    }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
        }

        void SmithSection(SimMatch match, SimTeam td)
        {
            if (td.ResearchLine >= 0)
            {
                GUILayout.Label("Ricerca: " + GameRules.UpgradeName(td.ResearchLine) + " " + (td.Upgrade[td.ResearchLine] + 1) + " · " + Pct(1f - td.ResearchLeft / Mathf.Max(1f, td.ResearchTotal)), _small);
                return;
            }
            GUILayout.BeginHorizontal();
            for (int line = 0; line < GameRules.UpgradeLines; line++)
            {
                int to = td.Upgrade[line] + 1;
                if (to > GameRules.MaxUpgradeLevel) { GUILayout.Label(GameRules.UpgradeName(line) + " max", _small, GUILayout.Width(110)); continue; }
                GameRules.UpgradeCost(to, out float w, out float g, out float s);
                GUI.enabled = td.Tier >= to + 1 && td.Wood >= w && td.Gold >= g;
                if (GUILayout.Button(GameRules.UpgradeName(line) + " " + to + "\n<size=10>" + (td.Tier < to + 1 ? "tier " + (to + 1) : Cost(0, w, g)) + "</size>", _button, GUILayout.Width(112), GUILayout.Height(42)))
                    GameSession.Issue(GameCommand.Research(GameSession.PlayerTeam, line));
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
        }

        void TechSection(SimMatch match, SimTeam td, SimBuilding b)
        {
            if (!b.Complete && b.Kind != BuildingKind.Municipio) return;
            int shown = 0;
            bool open = false;
            for (int t = 0; t < GameRules.TechCount; t++)
            {
                var where = GameRules.TechBuilding(t);
                bool here = where == b.Kind || (where == BuildingKind.Granaio && b.Kind == BuildingKind.Municipio);
                if (!here || td.Techs[t]) continue;
                string civ = GameRules.TechCiv(t);
                if (civ != null && civ != td.Civ.Id) continue;
                if (!open) { GUILayout.BeginHorizontal(); open = true; }
                if (td.TechRunning[t])
                {
                    GUILayout.Label(GameRules.TechName(t) + " " + td.TechLeft[t].ToString("0") + "s", _small, GUILayout.Width(120));
                }
                else
                {
                    GameRules.TechCost(t, out float w, out float g, out float s);
                    int req = GameRules.TechRequires(t);
                    bool ok = td.Tier >= GameRules.TechTier(t) && (req < 0 || td.Techs[req]) && !match.IsResearchingAt(GameSession.PlayerTeam, where) && td.Wood >= w && td.Gold >= g;
                    GUI.enabled = ok;
                    string sub = td.Tier < GameRules.TechTier(t) ? "tier " + GameRules.TechTier(t) : req >= 0 && !td.Techs[req] ? "serve " + GameRules.TechName(req) : Cost(0, w, g);
                    if (GUILayout.Button(new GUIContent(GameRules.TechName(t) + "\n<size=10>" + sub + "</size>", GameRules.TechEffect(t)), _button, GUILayout.Width(120), GUILayout.Height(42)))
                        GameSession.Issue(GameCommand.ResearchTech(GameSession.PlayerTeam, t));
                    GUI.enabled = true;
                }
                if (++shown % 4 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
            }
            if (open) GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(GUI.tooltip)) GUILayout.Label(GUI.tooltip, _small);
        }

        // ───────────── Unità in attesa di raggruppamento ─────────────

        void PoolPanel(SimMatch match)
        {
            if (!match.Settings.HumanA || match.Settings.BattleMode) return;
            var td = match.Teams[GameSession.PlayerTeam];
            var lines = new List<int>();
            for (int c = 0; c < UnitClasses.Count; c++) if (td.Forming[c] != null && td.Forming[c].Alive > 0) lines.Add(c);
            float h = 54 + lines.Count * 26;
            var r = Panel(new Rect(6, Screen.height - h - 6, 200, h));
            GUI.Label(new Rect(r.x + 8, r.y + 4, 190, 20), "<b>Reclute</b>", _label);
            bool auto = GUI.Toggle(new Rect(r.x + 8, r.y + 24, 190, 20), td.AutoGroup, " Raggruppa da solo");
            if (auto != td.AutoGroup) GameSession.Issue(GameCommand.AutoGroup(GameSession.PlayerTeam, auto));
            float y = r.y + 48;
            foreach (int c in lines)
            {
                var st = td.Civ.Stats((UnitClass)c);
                int n = td.Forming[c].Alive;
                GUI.Label(new Rect(r.x + 8, y + 2, 120, 22), td.Civ.UnitName((UnitClass)c) + " " + n + "/" + st.RegimentSize, _small);
                GUI.enabled = n >= GameRules.MinGroupFor(st);
                if (GUI.Button(new Rect(r.x + 128, y, 64, 22), "Forma")) GameSession.Issue(GameCommand.Group(GameSession.PlayerTeam, (UnitClass)c, 0));
                GUI.enabled = true;
                y += 26;
            }
        }

        // ───────────── Registro, avvisi, minimappa ─────────────

        void LogPanel(GameSession session)
        {
            var r = Panel(new Rect(Screen.width - 306, 36, 300, 150));
            GUILayout.BeginArea(new Rect(r.x + 6, r.y + 4, r.width - 12, r.height - 8));
            _logScroll = GUILayout.BeginScrollView(new Vector2(0, float.MaxValue));
            int start = Mathf.Max(0, session.Log.Count - 40);
            for (int i = start; i < session.Log.Count; i++)
            {
                var e = session.Log[i];
                GUI.color = e.Color;
                GUILayout.Label(Clock(e.Time) + "  " + e.Text, _small);
            }
            GUI.color = Color.white;
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void Notice()
        {
            if (Time.unscaledTime > _noticeUntil || string.IsNullOrEmpty(_notice)) return;
            var size = _label.CalcSize(new GUIContent(_notice));
            var r = new Rect((Screen.width - size.x) * 0.5f - 10, 40, size.x + 20, 26);
            GUI.Box(r, GUIContent.none, _box);
            GUI.Label(new Rect(r.x + 10, r.y + 4, size.x + 4, 20), _notice, _label);
        }

        void Minimap(SimMatch match)
        {
            float s = 190f;
            var r = Panel(new Rect(Screen.width - s - 10, Screen.height - s - 10, s, s));
            var map = match.Map;
            var inner = new Rect(r.x + 4, r.y + 4, s - 8, s - 8);
            var tex = TerrainView.Instance != null ? TerrainView.Instance.Texture : null;
            // La texture ha l'origine in basso a sinistra (z cresce verso l'alto), come la minimappa
            if (tex != null) GUI.DrawTexture(inner, tex, ScaleMode.StretchToFill, false);
            System.Func<float, float, Vector2> toMini = (x, z) => new Vector2(inner.x + (x + map.Half) / map.Size * inner.width, inner.y + (1f - (z + map.Half) / map.Size) * inner.height);
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !WorldView.IsBuildingVisible(match, b)) continue;
                var p = toMini(b.Pos.X, b.Pos.Y);
                float d = b.Kind == BuildingKind.Municipio ? 7f : 4f;
                Fill(new Rect(p.x - d * 0.5f, p.y - d * 0.5f, d, d), Color.Lerp(GameSession.TeamColors[b.Team], Color.white, 0.25f));
            }
            var view = WorldView.Instance;
            foreach (var g in match.Regiments)
            {
                if (g.Alive <= 0 || (view != null && !view.IsRegimentVisible(g))) continue;
                var p = toMini(g.Centroid.X, g.Centroid.Y);
                Fill(new Rect(p.x - 2, p.y - 2, 4, 4), GameSession.TeamColors[g.Team]);
            }
            // Telecamera
            var cam = CameraRig.Cam;
            if (cam != null)
            {
                var c = toMini(cam.transform.position.x, cam.transform.position.z);
                if (CameraRig.GroundPoint(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out var gp)) c = toMini(gp.x, gp.z);
                Fill(new Rect(c.x - 3, c.y - 3, 6, 6), Color.white);
            }
            var ev = Event.current;
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && ev.button == 0 && inner.Contains(ev.mousePosition))
            {
                float x = (ev.mousePosition.x - inner.x) / inner.width * map.Size - map.Half;
                float z = (1f - (ev.mousePosition.y - inner.y) / inner.height) * map.Size - map.Half;
                CameraRig.FocusOn(new Vector2(x, z));
                ev.Use();
            }
        }

        // ───────────── Sovrapposizioni nel mondo ─────────────

        void WorldOverlays(SimMatch match)
        {
            var cam = CameraRig.Cam;
            var input = PlayerInput.Instance;
            if (cam == null) return;
            // Barre della vita: reggimenti selezionati, edifici danneggiati in vista
            if (input != null)
                foreach (var id in input.Selected)
                {
                    var g = PlayerInput.FindRegiment(match, id);
                    if (g == null) continue;
                    var sp = cam.WorldToScreenPoint(new Vector3(g.Centroid.X, match.Map.HeightAt(g.Centroid.X, g.Centroid.Y) + 16f, g.Centroid.Y));
                    if (sp.z > 0f) Bar(new Vector2(sp.x, Screen.height - sp.y), 44f, g.Alive / (float)Mathf.Max(1, g.MaxSoldiers), GameSession.TeamColors[g.Team]);
                }
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || (b.Hp >= b.MaxHp * 0.999f && b.Complete) || !WorldView.IsBuildingVisible(match, b)) continue;
                var sp = cam.WorldToScreenPoint(new Vector3(b.Pos.X, match.Map.HeightAt(b.Pos.X, b.Pos.Y) + b.Radius * 1.6f + 6f, b.Pos.Y));
                if (sp.z <= 0f || sp.z > 900f) continue;
                Bar(new Vector2(sp.x, Screen.height - sp.y), Mathf.Clamp(b.Radius * 5f, 30f, 90f), b.Hp / Mathf.Max(1f, b.MaxHp), b.Complete ? new Color(0.4f, 0.85f, 0.4f) : new Color(0.9f, 0.8f, 0.3f));
            }
            if (input != null && input.Dragging)
            {
                var a = input.DragStart; var c = input.DragEnd;
                var rect = Rect.MinMaxRect(Mathf.Min(a.x, c.x), Screen.height - Mathf.Max(a.y, c.y), Mathf.Max(a.x, c.x), Screen.height - Mathf.Min(a.y, c.y));
                Fill(rect, new Color(1f, 0.9f, 0.3f, 0.12f));
                Outline(rect, new Color(1f, 0.9f, 0.3f, 0.9f));
            }
            if (input != null && input.LineDragging)
            {
                var a = cam.WorldToScreenPoint(input.LineFrom);
                var c = cam.WorldToScreenPoint(input.LineTo);
                if (a.z > 0f && c.z > 0f)
                {
                    var pa = new Vector2(a.x, Screen.height - a.y); var pc = new Vector2(c.x, Screen.height - c.y);
                    int steps = Mathf.Max(2, (int)(Vector2.Distance(pa, pc) / 6f));
                    for (int i = 0; i <= steps; i++)
                    {
                        var p = Vector2.Lerp(pa, pc, i / (float)steps);
                        Fill(new Rect(p.x - 2, p.y - 2, 4, 4), new Color(1f, 0.9f, 0.3f));
                    }
                }
            }
        }

        void Bar(Vector2 center, float width, float frac, Color color)
        {
            var r = new Rect(center.x - width * 0.5f, center.y, width, 5f);
            Fill(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0f, 0f, 0f, 0.7f));
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(frac), r.height), color);
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        void Outline(Rect r, Color c)
        {
            Fill(new Rect(r.x, r.y, r.width, 1), c);
            Fill(new Rect(r.x, r.yMax - 1, r.width, 1), c);
            Fill(new Rect(r.x, r.y, 1, r.height), c);
            Fill(new Rect(r.xMax - 1, r.y, 1, r.height), c);
        }

        // ───────────── Finestre ─────────────

        void DemolishDialog(SimMatch match)
        {
            var b = PlayerInput.FindBuilding(match, _confirmDemolish);
            if (b == null) { _confirmDemolish = 0; return; }
            var r = Panel(new Rect((Screen.width - 340) * 0.5f, Screen.height * 0.35f, 340, 96));
            string refund = b.Complete ? "nessun rimborso" : "rimborso del " + Pct(GameRules.DemolishRefund) + " del costo";
            GUI.Label(new Rect(r.x + 12, r.y + 10, 320, 40), "Demolire " + GameRules.BuildingName(b.Kind) + "? (" + refund + ")", _label);
            if (GUI.Button(new Rect(r.x + 12, r.y + 54, 150, 30), "Demolisci"))
            {
                GameSession.Issue(GameCommand.Demolish(GameSession.PlayerTeam, b.Id));
                _confirmDemolish = 0;
            }
            if (GUI.Button(new Rect(r.x + 178, r.y + 54, 150, 30), "Annulla")) _confirmDemolish = 0;
        }

        void Help()
        {
            var r = Panel(new Rect((Screen.width - 520) * 0.5f, 60, 520, 360));
            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 10, r.width - 28, r.height - 20));
            GUILayout.Label("<b>Comandi</b> (F1 per chiudere)", _label);
            GUILayout.Label(
                "Telecamera: WASD o frecce, rotella per lo zoom, Q/E per ruotare, tasto centrale per trascinare, clic sulla minimappa.\n" +
                "Selezione: clic sinistro, riquadro trascinando, Maiusc per aggiungere, doppio clic per tutti i reggimenti della stessa classe in vista.\n" +
                "Ordini: destro sul terreno muove l'armata mantenendo la disposizione; sopra un nemico attacca; destro trascinato schiera in linea; Ctrl+destro pattuglia.\n" +
                "H tieni la posizione, X fermati, M unisci reggimenti della stessa classe, Spazio centra la selezione.\n" +
                "Formazioni dal pannello del reggimento: linea, colonna (veloce, vulnerabile), quadrato (contro la cavalleria), cuneo (carica), ordine sparso (contro le frecce).\n" +
                "Gruppi: Ctrl+1..9 salva, 1..9 richiama (due volte: centra).\n" +
                "Costruzione: scegli l'edificio a sinistra, clic sinistro per piazzare (Maiusc: più edifici), destro o Esc per annullare. Segherie e miniere si agganciano al giacimento. Lontano dal Municipio serve un reggimento vicino al cantiere.\n" +
                "Edifici: clic per selezionare; addestra (Maiusc+clic: un reggimento intero), annulla la coda, ricerca, commercio, destro sul terreno per il punto di raduno, Canc per demolire.\n" +
                "Le unità addestrate si radunano nel pannello Reclute: «Forma» crea il reggimento, oppure attiva «Raggruppa da solo».\n" +
                "P pausa, +/− velocità, F2 nebbia di guerra, Esc menu.", _small);
            GUILayout.EndArea();
        }

        void EndScreen(GameSession session, SimMatch match)
        {
            var r = Panel(new Rect((Screen.width - 420) * 0.5f, Screen.height * 0.3f, 420, 150));
            string title = match.Winner < 0 ? "Pareggio" : !match.Settings.HumanA ? match.Teams[match.Winner].Civ.Name + " vince" : match.Winner == GameSession.PlayerTeam ? "Vittoria" : "Sconfitta";
            GUI.Label(new Rect(r.x, r.y + 14, r.width, 30), title, _center);
            GUI.Label(new Rect(r.x + 16, r.y + 52, r.width - 32, 40), match.EndReason + " · " + Clock(match.Time), _small);
            if (!string.IsNullOrEmpty(session.ReplayPath)) GUI.Label(new Rect(r.x + 16, r.y + 74, r.width - 32, 30), "Replay: " + session.ReplayPath, _small);
            if (GUI.Button(new Rect(r.x + 16, r.y + 108, 180, 30), "Menu")) { session.EndMatch(); _menuOpen = true; }
            if (GUI.Button(new Rect(r.x + 224, r.y + 108, 180, 30), "Continua a guardare")) _endHidden = true;
        }

        // ───────────── Testi ─────────────

        static string Clock(float t)
        {
            int s = Mathf.FloorToInt(t);
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        static string Pct(float f) { return Mathf.RoundToInt(f * 100f) + "%"; }
        static string Signed(float v) { return (v >= 0f ? "+" : "") + v.ToString("0.0"); }

        static string Cost(float f, float w, float g)
        {
            var sb = new System.Text.StringBuilder();
            if (f > 0.5f) sb.Append(f.ToString("0")).Append("C ");
            if (w > 0.5f) sb.Append(w.ToString("0")).Append("L ");
            if (g > 0.5f) sb.Append(g.ToString("0")).Append("O");
            return sb.ToString().Trim();
        }

        static string StripTags(string s) { return System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", ""); }
    }
}
