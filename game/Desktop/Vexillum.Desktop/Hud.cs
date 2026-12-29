using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    public enum HudExit { None, ToMenu, Quit }

    /// <summary>Pannelli di gioco: barra delle risorse, costruzione, selezione, reclute, registro, minimappa, menu di pausa e fine partita.</summary>
    public sealed class Hud
    {
        public bool MenuOpen;
        /// <summary>Il giocatore ha chiesto le opzioni dal menu di pausa.</summary>
        public bool OptionsRequested;
        /// <summary>Il menu è stato aperto in questo fotogramma (con Esc): lo stesso Esc non deve richiuderlo.</summary>
        public bool JustOpened;
        ushort _confirmDemolish;
        bool _dry;

        static readonly BuildingKind[] EcoBuildings =
        {
            BuildingKind.Fattoria, BuildingKind.Granaio, BuildingKind.Segheria, BuildingKind.Miniera, BuildingKind.Universita,
            (BuildingKind)(AdvancedOffset + (int)BuildingKind.Segheria), (BuildingKind)(AdvancedOffset + (int)BuildingKind.Miniera),
        };
        static readonly BuildingKind[] MilBuildings =
        {
            BuildingKind.Caserma, BuildingKind.TiroConArco, BuildingKind.Scuderia, BuildingKind.Fabbro, BuildingKind.LaboratorioAssedio,
            BuildingKind.Torre, BuildingKind.Muro, BuildingKind.Castello,
        };

        static readonly BuildingKind[] BuildOrder =
        {
            BuildingKind.Fattoria, BuildingKind.Granaio, BuildingKind.Segheria, BuildingKind.Miniera, BuildingKind.Caserma,
            BuildingKind.TiroConArco, BuildingKind.Scuderia, BuildingKind.Fabbro, BuildingKind.Torre, BuildingKind.Muro,
            BuildingKind.LaboratorioAssedio, BuildingKind.Universita, BuildingKind.Castello,
            (BuildingKind)(AdvancedOffset + (int)BuildingKind.Segheria), (BuildingKind)(AdvancedOffset + (int)BuildingKind.Miniera),
        };

        /// <summary>Nelle liste dei pulsanti, un valore da qui in su è la versione avanzata (livello 2) dell'edificio: Segheria e Miniera.</summary>
        const int AdvancedOffset = 100;
        const string PayNote = "Il costo si consuma man mano che si costruisce: con poche risorse i cantieri rallentano.";
        const string AdvancedBlurb = "Avanzata: resa più alta e fino a " + "10" + " lavoratori (la normale ne tiene 5).";

        static string BuildTitle(BuildingKind k, int level)
        {
            return GameRules.HasAdvanced(k) ? Ui.Cap(GameRules.ExtractorName(k, level)) : Ui.Cap(GameRules.BuildingName(k));
        }

        public static bool CanAffordBuilding(SimMatch match, BuildingKind k)
        {
            var td = match.Teams[Session.PlayerTeam];
            // Stile Planetary Annihilation: si può sempre posare, il costo si consuma durante la costruzione
            return td != null;
        }

        // ───────────── Punto d'ingresso ─────────────

        public HudExit Draw(Session session, WorldView view, Controls controls)
        {
            var match = session.Match;
            if (match == null) return HudExit.None;
            var result = HudExit.None;
            Icons.SpecialCav = match.Teams[Session.PlayerTeam].Civ.Stats(UnitClass.Speciale).Archetype == UnitClass.CavalleriaPesante;
            int w = Ui.W, h = Ui.H;
            bool human = Session.Human(match);
            _dry = false;
            session.Blocked = MenuOpen || _confirmDemolish != 0 || OptionsMenu.Open;
            controls.RequestDemolish = id => _confirmDemolish = id;
            controls.CardBack = CardBack;
            Settings.CardKeys.Clear();
            bool ctrl = Raylib.IsKeyDown(KeyboardKey.LeftControl) || Raylib.IsKeyDown(KeyboardKey.RightControl);
            _hotOk = human && !session.Blocked && !match.Over && !ctrl;

            TopBar(session, match);
            if (Settings.ShowLog) LogPanel(session, match);
            if (human && !match.Settings.BattleMode)
            {
                BuildMenu(session, view, controls, match);
                if (session.Config != null && session.Config.Tutorial) TutorialPanel(session, view, controls, match); else HintsPanel(session, controls, match);
            }
            if (match.TeamGame) PlayersPanel(session, match);
            SelectionPanel(session, view, controls, match);
            Minimap(session, view, controls, match);
            if (human && !match.Settings.BattleMode && !MenuOpen && !match.Over) BuildPopup(controls, match);
            else controls.BuildPopup = null;
            Notices(session);
            if (controls.ShowHelp) HelpPanel(w, h, match.Teams[Session.PlayerTeam].Civ);
            if (_confirmDemolish != 0) ConfirmDemolish(session, match, w, h);
            if (match.Over) result = EndPanel(session, match, w, h);
            else if (human && match.Teams[Session.PlayerTeam].Eliminated && !MenuOpen) result = EliminatedPanel(session, match, w, h);
            else if (session.Online && session.Lock.Status != Vexillum.Desktop.Net.NetStatus.Running) result = NetPanel(session, w, h);
            else if (MenuOpen) result = MenuPanel(session, match, w, h);
            if (session.Online && session.Waiting && !match.Over && session.Lock.Status == Vexillum.Desktop.Net.NetStatus.Running)
                Ui.LabelCenter("In attesa dell'altro giocatore…", w * 0.5f, 40, 18, Ui.Accent);
            if (Ui.Tooltip != null && !MenuOpen && !match.Over && Settings.Tooltips && !OptionsMenu.Open) DrawTooltip(Ui.Tooltip);
            return result;
        }

        // ───────────── Barra in alto ─────────────

        /// <summary>Altezza della barra in alto (risorse con icona, caratteri grandi).</summary>
        public const float BarH = 42f;

        void TopBar(Session session, SimMatch match)
        {
            var td = match.Teams[Session.PlayerTeam];
            int w = Ui.W;
            Ui.Panel(new Rectangle(0, 0, w, BarH));
            float x = 8;
            string tier = GameRules.TierName(td.Tier) + (td.TierTimeLeft > 0f ? " → " + GameRules.TierName(td.Tier + 1) + " " + Pct(1f - td.TierTimeLeft / Math.Max(1f, td.TierTotalTime)) : "");
            // Ogni voce: icona, valore grande, ritmo piccolo; il nome della risorsa va nel suggerimento al passaggio del mouse
            void Item(string icon, string title, string value, string rate, Color rateColor)
            {
                float x0 = x;
                if (icon != null) { Raylib.DrawRectangleRec(new Rectangle(x, 6, 30, 30), new Color(40, 44, 56, 255)); Icons.Draw(icon, new Rectangle(x + 2, 8, 26, 26), true); x += 36; }
                else { Ui.Label(title, x, 12, 15, Ui.Dim); x += Ui.Measure(title, 15) + 6; }
                Ui.Label(value, x, 9, 21, Ui.Text); x += Ui.Measure(value, 21) + 5;
                if (rate != null) { Ui.Label(rate, x, 14, 14, rateColor); x += Ui.Measure(rate, 14) + 4; }
                x += 16;
                if (Ui.Contains(new Rectangle(x0, 0, x - x0, BarH), Ui.Mouse)) Ui.Tooltip = title;
            }
            var green = new Color(150, 200, 150, 255);
            Item("res:f", "Cibo (esercito −" + td.Upkeep.ToString("0.0") + "/s)", td.Food.ToString("0"), Signed(td.FoodRate) + "/s", td.FoodRate < 0f ? Ui.Bad : green);
            Item("res:l", "Legno", td.Wood.ToString("0"), Signed(td.WoodRate) + "/s", green);
            Item("res:o", "Oro", td.Gold.ToString("0"), Signed(td.GoldRate) + "/s", green);
            // Stile Planetary Annihilation: se cantieri e addestramenti chiedono più di quanto c'è, tutto rallenta insieme
            float eff = Math.Min(match.BuildShare[Session.PlayerTeam], match.TrainShare[Session.PlayerTeam]);
            if (eff < 0.99f) Item(null, "Ritmo", Pct(eff), null, Ui.Bad);
            if (eff < 0.99f && Ui.Contains(new Rectangle(x - 120, 0, 120, BarH), Ui.Mouse))
                Ui.Tooltip = "Ritmo di costruzione e addestramento: " + Pct(eff) + "\nIl costo si paga man mano che il lavoro avanza: le scorte non bastano per tutti i cantieri e le unità in corso, quindi rallentano insieme. Servono più rendite o meno lavori contemporanei.";
            Item("up:0", "Esercito: soldati", td.Soldiers.ToString(), null, green);
            if (!match.Settings.BattleMode)
            {
                int idle = match.IdleWorkerCount(Session.PlayerTeam);
                Item("worker", "Lavoratori", match.WorkerCount(Session.PlayerTeam).ToString(), idle > 0 ? "(" + idle + " liberi)" : null, Ui.Accent);
            }
            Item(null, td.Civ.Name + " ·", tier, null, green);
            // Al passaggio del mouse sul nome della civiltà: i suoi privilegi
            if (Ui.Tooltip == td.Civ.Name + " ·") Ui.Tooltip = td.Civ.Name + " (" + td.Civ.Specialty.ToLowerInvariant() + ")\nPrivilegi e svantaggi\n" + string.Join("\n", Array.ConvertAll(td.Civ.Bonuses, b => "· " + b));
            float rx = w - 8;
            if (Ui.Button(new Rectangle(rx - 64, 7, 64, 28), "Menu", true, "Menu (Esc)", 15)) MenuOpen = true;
            rx -= 70;
            if (session.Online)
            {
                Ui.LabelRight(Ui.Clock(match.Time) + "  ONLINE", rx, 11, 18, Ui.Good);
                return;
            }
            if (Ui.Button(new Rectangle(rx - 32, 7, 32, 28), session.Paused ? ">" : "||", true, "Pausa (P)", 15)) session.Paused = !session.Paused;
            rx -= 38;
            if (Ui.Button(new Rectangle(rx - 28, 7, 28, 28), "+", true, "Più veloce (+)", 16)) session.Speed = NextSpeed(session.Speed, +1);
            if (Ui.Button(new Rectangle(rx - 60, 7, 28, 28), "−", true, "Più lenta (−)", 16)) session.Speed = NextSpeed(session.Speed, -1);
            string right = Ui.Clock(match.Time) + "  ×" + session.Speed.ToString("0.#") + (session.Paused ? "  PAUSA" : "");
            Ui.LabelRight(right, rx - 66, 11, 18, session.Paused ? Ui.Accent : Ui.Text);
        }

        static float NextSpeed(float current, int dir)
        {
            var s = Session.Speeds;
            int i = 0;
            for (int k = 0; k < s.Length; k++) if (Math.Abs(s[k] - current) < 0.01f) i = k;
            return s[Math.Clamp(i + dir, 0, s.Length - 1)];
        }

        static string Pct(float f) { return (Math.Clamp(f, 0f, 1f) * 100f).ToString("0") + "%"; }
        static string Signed(float v) { return (v >= 0 ? "+" : "−") + Math.Abs(v).ToString("0.0"); }

        // ───────────── Registro e avvisi ─────────────

        void LogPanel(Session session, SimMatch match)
        {
            int w = Ui.W;
            const int lines = 7;
            float lh = 17f;
            int shown = Math.Min(lines, session.Log.Count);
            if (shown == 0) return;
            float pw = 400, ph = shown * lh + 10;
            var r = new Rectangle(w - pw - 6, BarH + 6, pw, ph);
            Ui.Register(r);
            Raylib.DrawRectangleRec(r, new Color(18, 20, 26, 150));
            for (int i = 0; i < shown; i++)
            {
                var e = session.Log[session.Log.Count - shown + i];
                string t = Ui.Clock(e.Time) + "  " + e.Text;
                Ui.Label(Fit(t, pw - 12, 13), r.X + 6, r.Y + 5 + i * lh, 13, e.Color);
            }
        }

        /// <summary>Colonna a destra sotto il registro: elenco dei giocatori (partite a squadre), poi consigli o tutorial.</summary>
        static float TopRightY(SimMatch match, bool belowPlayers)
        {
            float y = Settings.ShowLog ? BarH + 6 + 7 * 17 + 18 : BarH + 6;
            if (belowPlayers && match.TeamGame) y += 26 + (match.N + 1) * 17 + 6;
            return y;
        }

        static string Fit(string s, float width, float size)
        {
            if (Ui.Measure(s, size) <= width) return s;
            while (s.Length > 1 && Ui.Measure(s + "…", size) > width) s = s.Substring(0, s.Length - 1);
            return s + "…";
        }

        void Notices(Session session)
        {
            double now = Raylib.GetTime();
            session.Notices.RemoveAll(n => n.Until < now);
            int w = Ui.W;
            float y = BarH + 10;
            foreach (var n in session.Notices)
            {
                float tw = Ui.Measure(n.Text, 15) + 24;
                var r = new Rectangle(w * 0.5f - tw * 0.5f, y, tw, 26);
                Raylib.DrawRectangleRec(r, n.Info ? new Color(28, 40, 56, 225) : new Color(60, 28, 24, 225));
                Raylib.DrawRectangleLinesEx(r, 1f, n.Info ? new Color(80, 120, 170, 255) : new Color(180, 90, 70, 255));
                Ui.LabelCenter(n.Text, w * 0.5f, y + 4, 15, n.Info ? new Color(200, 225, 255, 255) : new Color(255, 215, 200, 255));
                y += 30;
            }
        }

        // ───────────── Costruzione ─────────────

        void BuildMenu(Session session, WorldView view, Controls controls, SimMatch match)
        {
            // Si costruisce dal pannello comandi del lavoratore (in basso a sinistra) o col clic destro senza selezione.
            // Qui restano solo lavoratore libero e addestramento rapido.
            int team = Session.PlayerTeam;
            int idle = match.IdleWorkerCount(team), all = match.WorkerCount(team);
            var td = match.Teams[team];
            var wr = Ui.Panel(new Rectangle(6, BarH + 6, 2 * (IS + IG) + IG + 6, IS + 10));
            string itip = "Lavoratore libero (" + Settings.KeyName(Settings.Key(KeyAction.IdleWorker)) + ")\n" + idle + " liberi su " + all + ". Clic: seleziona il prossimo e centra la vista.";
            if (Ui.Icon(new Rectangle(wr.X + 4, wr.Y + 5, IS, IS), "@idle", idle > 0, itip, idle > 0 ? new Color(96, 84, 40, 255) : (Color?)null, false, idle.ToString()))
                controls.NextIdleWorker(match, view);
            bool can = td.Food >= GameRules.WorkerCostFood && td.WorkerQueue < GameRules.MaxWorkerQueue;
            string ttip = "Addestra un lavoratore (" + Settings.KeyName(Settings.Key(KeyAction.TrainWorker)) + ")\n" + Ui.Cost(GameRules.WorkerCostFood, 0, 0) + " · " + GameRules.WorkerTrainTime.ToString("0") + " s al Municipio\nI lavoratori costruiscono e riparano gli edifici. Maiusc+clic: 5.";
            string badge = td.WorkerQueue > 0 ? "+" + td.WorkerQueue : all + "";
            if (Ui.Icon(new Rectangle(wr.X + 4 + IS + IG, wr.Y + 5, IS, IS), "@worker", can, ttip, null, td.WorkerQueue > 0, badge))
            {
                bool sh = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
                session.Issue(GameCommand.TrainWorker(team, sh ? 5 : 1));
            }
        }

        // ───────────── Consigli per iniziare ─────────────

        void HintsPanel(Session session, Controls controls, SimMatch match)
        {
            if (!Settings.Hints || match.Over) return;
            int team = Session.PlayerTeam;
            var td = match.Teams[team];
            bool Has(BuildingKind k) { foreach (var b in match.Buildings) if (b.Team == team && b.Kind == k && !b.Destroyed) return true; return false; }
            var steps = new (string text, bool done)[]
            {
                ("Seleziona un lavoratore (clic, o tasto " + Settings.KeyName(Settings.Key(KeyAction.IdleWorker)) + ")", controls.SelectedWorkers.Count > 0 || Has(BuildingKind.Segheria)),
                ("Costruisci una Segheria su un giacimento di legno", Has(BuildingKind.Segheria)),
                ("Costruisci una Miniera su un giacimento d'oro", Has(BuildingKind.Miniera)),
                ("Addestra altri lavoratori al Municipio", match.WorkerCount(team) + td.WorkerQueue > GameRules.StartWorkers),
                ("Costruisci una Caserma", Has(BuildingKind.Caserma)),
                ("Addestra soldati (seleziona la Caserma, tasto " + Settings.KeyName(Settings.Key(Settings.Grid(0))) + ")", td.Soldiers > 0),
                ("Evolvi il Municipio al tier 2", td.Tier >= 2 || td.TierTimeLeft > 0f),
            };
            int done = 0;
            foreach (var st in steps) if (st.done) done++;
            if (done == steps.Length) return;
            float pw = 300, lh = 19;
            float x = Ui.W - pw - 6, y = TopRightY(match, true);
            var r = Ui.Panel(new Rectangle(x, y, pw, 30 + steps.Length * lh));
            Ui.Label("Primi passi (" + done + "/" + steps.Length + ")", r.X + 8, r.Y + 6, 14, Ui.Accent);
            if (Ui.Button(new Rectangle(r.X + r.Width - 22, r.Y + 4, 18, 18), "×", true, "Nascondi i consigli (si riattivano dalle Opzioni)", 13)) { Settings.Hints = false; Settings.Save(); }
            float yy = r.Y + 26;
            bool firstOpen = true;
            foreach (var st in steps)
            {
                var col = st.done ? Ui.Good : firstOpen ? Ui.Text : Ui.Dim;
                if (st.done)
                {
                    Raylib.DrawLineEx(new Vector2(r.X + 9, yy + 7), new Vector2(r.X + 12, yy + 11), 2f, Ui.Good);
                    Raylib.DrawLineEx(new Vector2(r.X + 12, yy + 11), new Vector2(r.X + 18, yy + 3), 2f, Ui.Good);
                }
                else Ui.Label(firstOpen ? "→" : "·", r.X + 9, yy, 12, col);
                Ui.Label(st.text, r.X + 22, yy, 12, col);
                if (!st.done) firstOpen = false;
                yy += lh;
            }
        }

        const int BuildCols = 4;
        static int BuildRows { get { return (BuildOrder.Length + BuildCols - 1) / BuildCols; } }
        static float BuildGridW { get { return BuildCols * (IS + IG) + IG + 6; } }
        static float BuildGridH { get { return BuildRows * (IS + IG) + IG + 6; } }

        /// <summary>Riquadri degli edifici costruibili; un clic sceglie l'edificio da posare.</summary>
        void BuildGrid(Controls controls, SimMatch match, float x0, float y0)
        {
            var td = match.Teams[Session.PlayerTeam];
            int i = -1;
            foreach (var k in BuildOrder)
            {
                i++;
                int lv = (int)k >= AdvancedOffset ? 2 : 1;
                var kk = lv > 1 ? (BuildingKind)((int)k - AdvancedOffset) : k;
                GameRules.BuildingCostAt(kk, lv, out float wood, out float gold, out float secs);
                int tier = Math.Max(GameRules.BuildingTier(kk), lv);
                bool locked = tier > td.Tier;
                bool selected = controls.PlaceKind == (int)kk && (controls.PlaceLevel == lv || !GameRules.HasAdvanced(kk));
                string status = locked ? "Richiede il tier " + tier + " (" + GameRules.TierName(tier) + ")" : "Clic: scegli, poi clic sul terreno (Maiusc: continua). Ci vanno i lavoratori selezionati, altrimenti il più vicino libero.";
                string tip = BuildTitle(kk, lv) + "\n" + Ui.Cost(0, wood, gold) + " · " + secs.ToString("0") + " s di lavoro\n" + PayNote + "\n" + BuildingBlurb(kk) + (lv > 1 ? "\n" + AdvancedBlurb : "") + "\n" + status;
                var rect = new Rectangle(x0 + (i % BuildCols) * (IS + IG), y0 + (i / BuildCols) * (IS + IG), IS, IS);
                if (Ui.Icon(rect, "@bld:" + kk, !locked || selected, tip, null, selected, lv > 1 ? "II" : null))
                {
                    controls.PlaceKind = selected ? -1 : (int)kk;
                    controls.PlaceLevel = lv;
                    controls.BuildPopup = null;
                }
            }
        }

        /// <summary>Menu di costruzione aperto col clic destro quando non c'è nulla di proprio selezionato.</summary>
        void BuildPopup(Controls controls, SimMatch match)
        {
            if (controls.BuildPopup == null) return;
            // Si chiude se nel frattempo è stato selezionato qualcosa di proprio
            var sb = controls.SelectedBuilding != 0 ? Controls.FindBuilding(match, controls.SelectedBuilding) : null;
            if (controls.OwnSelected(match).Length > 0 || (sb != null && sb.Team == Session.PlayerTeam)) { controls.BuildPopup = null; return; }
            var at = controls.BuildPopup.Value / Ui.Scale;
            const float head = 24f;
            float pw = BuildGridW, ph = BuildGridH + head;
            float x = Math.Clamp(at.X + 4f, 4f, Math.Max(4f, Ui.W - pw - 4f));
            float y = Math.Clamp(at.Y + 4f, 34f, Math.Max(34f, Ui.H - ph - 4f));
            var r = Ui.Panel(new Rectangle(x, y, pw, ph));
            Ui.Label("Costruisci", r.X + 8, r.Y + 5, 14, Ui.Accent);
            if (Ui.Button(new Rectangle(r.X + r.Width - 22, r.Y + 3, 18, 18), "×", true, "Chiudi (Esc)", 13)) { controls.BuildPopup = null; return; }
            BuildGrid(controls, match, r.X + 4, r.Y + head + 4);
        }

        static string BuildingGlyph(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return "Mu";
                case BuildingKind.Fattoria: return "Fa";
                case BuildingKind.Segheria: return "Se";
                case BuildingKind.Miniera: return "Mi";
                case BuildingKind.Torre: return "To";
                case BuildingKind.Castello: return "Ca";
                case BuildingKind.Muro: return "Mr";
                case BuildingKind.Fabbro: return "Fb";
                case BuildingKind.Caserma: return "Cs";
                case BuildingKind.Granaio: return "Gr";
                case BuildingKind.TiroConArco: return "Ta";
                case BuildingKind.Scuderia: return "Sc";
                case BuildingKind.LaboratorioAssedio: return "As";
                case BuildingKind.Universita: return "Un";
                default: return "?";
            }
        }

        static string BuildingBlurb(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Fattoria: return "Produce cibo. Va in uno degli 8 posti attorno a un granaio o al Municipio. Con un lavoratore rende il 100%, senza il 50%.";
                case BuildingKind.Granaio: return "Ha attorno 8 posti per le fattorie (griglia 3×3), visibili mentre lo piazzi.";
                case BuildingKind.Segheria: return "Estrae legno: va costruita su un giacimento di legno.";
                case BuildingKind.Miniera: return "Estrae oro: va costruita su un giacimento d'oro.";
                case BuildingKind.Caserma: return "Addestra fanteria; ha coda e autoproduzione proprie.";
                case BuildingKind.TiroConArco: return "Addestra arcieri e balestrieri.";
                case BuildingKind.Scuderia: return "Addestra la cavalleria (leggera, pesante, arcieri a cavallo).";
                case BuildingKind.Fabbro: return "Sblocca i potenziamenti di attacco e armatura.";
                case BuildingKind.Torre: return "Torre di guardia: tira frecce sui nemici a portata.";
                case BuildingKind.Muro: return "Segmento di muro: i nemici non lo attraversano, i propri soldati sì (cancello).";
                case BuildingKind.LaboratorioAssedio: return "Addestra arieti, mangani e baliste.";
                case BuildingKind.Universita: return "Ricerca le tecnologie maggiori.";
                case BuildingKind.Castello: return "Fortezza: molti punti vita, tiro forte, rende servito il cantiere nel suo raggio.";
                default: return "";
            }
        }

        // ───────────── Reclute ─────────────

        void PoolPanel(Session session, SimMatch match)
        {
            var td = match.Teams[Session.PlayerTeam];
            var lines = new List<int>();
            for (int c = 0; c < UnitClasses.Count; c++) if (td.Forming[c] != null && td.Forming[c].Alive > 0) lines.Add(c);
            int sw = Ui.W, sh = Ui.H;
            float msize = Math.Clamp(Math.Min(sw, sh) * 0.27f, 150f, 230f);
            int n = 1 + lines.Count;
            float pw = n * (IS + IG) + IG + 6;
            var r = Ui.Panel(new Rectangle(sw - 6 - pw - 0f, sh - msize - 14 - (IS + 10), pw, IS + 10));
            float x = r.X + 4, y = r.Y + 5;
            string atip = "Raggruppa da solo\nLe reclute addestrate si uniscono da sole in un reggimento quando sono abbastanza.\nStato: " + (td.AutoGroup ? "attivo" : "spento") + " (clic per cambiare)";
            if (Ui.Icon(new Rectangle(x, y, IS, IS), "@group", true, atip, null, td.AutoGroup, td.AutoGroup ? "sì" : "no"))
                session.Issue(GameCommand.AutoGroup(Session.PlayerTeam, !td.AutoGroup));
            x += IS + IG;
            foreach (int c in lines)
            {
                var st = td.Civ.Stats((UnitClass)c);
                int cnt = td.Forming[c].Alive;
                string tip = "Reclute: " + td.Civ.UnitName((UnitClass)c) + "\n" + cnt + " in attesa (reggimento intero: " + st.RegimentSize + ")\nClic: forma un reggimento con le unità in attesa";
                if (Ui.Icon(new Rectangle(x, y, IS, IS), "@unit:" + (UnitClass)c, cnt >= GameRules.MinGroupFor(st), tip, null, false, cnt + "/" + st.RegimentSize))
                    session.Issue(GameCommand.Group(Session.PlayerTeam, (UnitClass)c, 0));
                x += IS + IG;
            }
        }

        // ───────────── Selezione ─────────────

        // ───────────── Pannello comandi (griglia 3×5 stile AoE) ─────────────

        const int CardCols = 5, CardRows = 3, CardSlots = CardCols * CardRows;
        const float CS = 46f, CG = 4f, CardHead = 20f;
        static float CardW { get { return CardCols * (CS + CG) + CG + 8; } }
        static float CardH { get { return CardRows * (CS + CG) + CG + 8 + CardHead; } }
        /// <summary>Sottomenu aperto (null = pagina principale): "eco", "mil", "trade".</summary>
        string _page;
        /// <summary>Solo per le istantanee (--page): pagina del pannello comandi da aprire.</summary>
        public string ShotPage;
        /// <summary>Pagina di comandi quando sono più di 15 (si scorre con «Altro»).</summary>
        int _more;
        string _cardFor;
        int _slot, _count;
        bool _hotOk, _overflow;
        Rectangle _card;
        string _cardTitle;

        bool CardBack()
        {
            if (_page != null) { _page = null; _more = 0; return true; }
            if (_more > 0) { _more = 0; return true; }
            return false;
        }

        Rectangle SlotRect(int s) { return new Rectangle(_card.X + 4 + CG + (s % CardCols) * (CS + CG), _card.Y + CardHead + 4 + (s / CardCols) * (CS + CG), CS, CS); }

        /// <summary>
        /// Un comando del pannello: occupa la casella successiva della griglia e risponde al clic o al tasto della casella.
        /// Al primo passaggio (_dry) conta soltanto.
        /// </summary>
        bool Cmd(string glyph, bool enabled, string tip, Color? tint = null, bool active = false, string badge = null)
        {
            int idx = _slot++;
            if (_dry) return false;
            int s;
            if (!_overflow) s = idx < CardSlots ? idx : -1;
            else { int first = _more * (CardSlots - 1); s = idx >= first && idx < first + CardSlots - 1 ? idx - first : -1; }
            return CmdAt(s, glyph, enabled, tip, tint, active, badge);
        }

        bool CmdAt(int s, string glyph, bool enabled, string tip, Color? tint = null, bool active = false, string badge = null)
        {
            if (_dry || s < 0) return false;
            var key = Settings.Key(Settings.Grid(s));
            string kn = key != KeyboardKey.Null ? Settings.KeyName(key) : null;
            var r = SlotRect(s);
            bool hit = Ui.Icon(r, glyph, enabled, tip != null && kn != null ? "[" + kn + "] " + tip : tip, tint, active, badge);
            if (kn != null)
            {
                // tasto su una targhetta scura: si legge anche sopra i ritratti delle unità
                Raylib.DrawRectangleRec(new Rectangle(r.X + 1, r.Y + 1, Ui.Measure(kn, 11) + 5, 13), new Color(16, 18, 24, 190));
                Ui.Label(kn, r.X + 3, r.Y + 2, 11, enabled ? Ui.Accent : Ui.Dim);
            }
            if (key != KeyboardKey.Null)
            {
                Settings.CardKeys.Add(key);
                if (!hit && enabled && _hotOk && Raylib.IsKeyPressed(key)) { hit = true; Audio.Play(Sfx.Click); }
            }
            return hit;
        }

        /// <summary>Ultima casella (B): torna alla pagina principale; anche Esc.</summary>
        void CmdBack()
        {
            if (CmdAt(CardSlots - 1, "←", true, "Indietro (anche Esc)")) { _page = null; _more = 0; }
        }

        void SelectionPanel(Session session, WorldView view, Controls controls, SimMatch match)
        {
            int w = Ui.W, sh = Ui.H;
            var own = controls.OwnSelected(match);
            SimBuilding b = controls.SelectedBuilding != 0 ? Controls.FindBuilding(match, controls.SelectedBuilding) : null;
            SimRegiment enemy = controls.Inspected != 0 ? Controls.FindRegiment(match, controls.Inspected) : null;
            var ws = controls.OwnWorkers(match);
            if (b == null && own.Length == 0 && enemy == null && ws.Length == 0) { _page = null; _more = 0; _cardFor = null; return; }
            // Una selezione diversa riparte dalla pagina principale
            string sig = b != null ? "b" + b.Id : own.Length > 0 ? "r" + own[0] : ws.Length > 0 ? "w" : "e";
            if (sig != _cardFor) { _cardFor = sig; _page = null; _more = 0; }
            if (ShotPage != null) { _page = ShotPage; ShotPage = null; }

            _card = new Rectangle(6, sh - CardH - 6, CardW, CardH);
            float msize = Math.Clamp(Math.Min(w, sh) * 0.27f, 150f, 230f);
            float x0 = _card.X + _card.Width + 4;
            float pw = Math.Clamp(w - x0 - msize - 24, 220f, 440f);

            // Due passaggi: il primo conta i comandi e misura l'altezza del riquadro informazioni, il secondo disegna
            float needed = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                _dry = pass == 0;
                if (pass == 1)
                {
                    _overflow = _count > CardSlots;
                    int pages = _overflow ? (_count + CardSlots - 2) / (CardSlots - 1) : 1;
                    if (_more >= pages) _more = 0;
                    Ui.Panel(_card);
                    Ui.Label(_cardTitle ?? "Comandi", _card.X + 8, _card.Y + 4, 13, Ui.Dim);
                    for (int k = 0; k < CardSlots; k++)
                    {
                        var sr = SlotRect(k);
                        Raylib.DrawRectangleLinesEx(sr, 1f, new Color(60, 64, 76, 160));
                    }
                }
                _slot = 0; _cardTitle = null;
                float top = sh - (pass == 0 ? 400 : needed) - 6;
                Rectangle r = new Rectangle(x0, top, pw, pass == 0 ? 400 : needed);
                if (pass == 1) Ui.Panel(r);
                float y = r.Y + 6;
                if (b != null) { _sameKind = controls.SelectedSameKind(match); y = BuildingPanel(session, match, b, r, y); }
                else if (own.Length > 0) y = RegimentPanel(session, controls, match, own, r, y);
                else if (ws.Length > 0) y = WorkerPanel(session, controls, match, ws, r, y);
                else y = EnemyPanel(match, enemy, r, y);
                if (pass == 0) { needed = Math.Max(y - r.Y + 6, 40f); _count = _slot; }
                else if (_overflow && _page == null)
                {
                    int pages = (_count + CardSlots - 2) / (CardSlots - 1);
                    if (CmdAt(CardSlots - 1, "…", true, "Altri comandi (" + (_more + 1) + "/" + pages + ")", null, false, (_more + 1) + "/" + pages)) _more = (_more + 1) % pages;
                }
            }
            _dry = false;
        }

        bool Btn(Rectangle r, string label, bool enabled, string tip, float size = 14f)
        {
            if (_dry) return false;
            return Ui.Button(r, label, enabled, tip, size);
        }

        const float IS = 40f, IG = 3f;

        /// <summary>Comando del pannello: il rettangolo è ignorato, conta l'ordine (casella successiva della griglia).</summary>
        bool Icn(Rectangle r, string glyph, bool enabled, string tip, Color? tint = null, bool active = false, string badge = null)
        {
            return Cmd(glyph, enabled, tip, tint, active, badge);
        }

        float _fy; int _fn;
        Rectangle Nx(Rectangle box) { return Sq(box, _fn++, 8, _fy); }

        static Rectangle Sq(Rectangle box, int idx, int perRow, float y) { return new Rectangle(box.X + 8 + (idx % perRow) * (IS + IG), y + (idx / perRow) * (IS + IG), IS, IS); }

        void Lbl(string s, float x, float y, float size, Color c) { if (!_dry) Ui.Label(s, x, y, size, c); }

        float WorkerPanel(Session session, Controls controls, SimMatch match, ushort[] ws, Rectangle box, float y)
        {
            int idle = 0, building = 0, moving = 0;
            float hp = 0f;
            foreach (var id in ws)
            {
                var w = match.FindWorker(id);
                if (w == null) continue;
                hp += w.Hp;
                if (w.State == WorkerState.Idle) idle++; else if (w.State == WorkerState.Building) building++; else moving++;
            }
            Lbl(ws.Length == 1 ? "Lavoratore" : ws.Length + " lavoratori", box.X + 10, y, 17, Ui.Accent); y += 22;
            string st = ws.Length == 1 ? (idle > 0 ? "libero" : building > 0 ? "al lavoro" : "in cammino") + " · vita " + hp.ToString("0.##") + " / " + GameRules.WorkerHp.ToString("0.##")
                                       : idle + " liberi · " + building + " al lavoro · " + moving + " in cammino";
            Lbl(Fit(st, box.Width - 20, 13), box.X + 10, y, 13, Ui.Text); y += 18;
            Lbl(Fit("Clic destro su un cantiere, un edificio danneggiato o una segheria/miniera: ci lavorano", box.Width - 20, 11), box.X + 10, y, 11, Ui.Dim); y += 16;
            var td = match.Teams[Session.PlayerTeam];
            if (_page == "eco" || _page == "mil")
            {
                _cardTitle = _page == "eco" ? "Edifici economici" : "Edifici militari";
                foreach (var k in _page == "eco" ? EcoBuildings : MilBuildings)
                {
                    int lv = (int)k >= AdvancedOffset ? 2 : 1;
                    var kk = lv > 1 ? (BuildingKind)((int)k - AdvancedOffset) : k;
                    GameRules.BuildingCostAt(kk, lv, out float wood, out float gold, out float secs);
                    int tier = Math.Max(GameRules.BuildingTier(kk), lv);
                    bool locked = tier > td.Tier;
                    bool selected = controls.PlaceKind == (int)kk && (controls.PlaceLevel == lv || !GameRules.HasAdvanced(kk));
                    string tip = BuildTitle(kk, lv) + "\n" + Ui.Cost(0, wood, gold) + " · " + secs.ToString("0") + " s di lavoro (meno con più lavoratori)\n" + PayNote + "\n" + BuildingBlurb(kk) + (lv > 1 ? "\n" + AdvancedBlurb : "") + "\n" + (locked ? "Richiede il tier " + tier : "Poi clic sul terreno (Maiusc: continua a posare)");
                    if (Icn(default, "@bld:" + kk, !locked || selected, tip, null, selected, lv > 1 ? "II" : null)) { controls.PlaceKind = selected ? -1 : (int)kk; controls.PlaceLevel = lv; controls.BuildPopup = null; }
                }
                CmdBack();
                return y;
            }
            _cardTitle = ws.Length == 1 ? "Lavoratore" : "Lavoratori";
            if (Icn(default, "@build_eco", true, "Costruisci: edifici economici\nFattoria, granaio, segheria, miniera, università.", null, false, "Eco")) _page = "eco";
            if (Icn(default, "@build_mil", true, "Costruisci: edifici militari\nCaserma, tiro con l'arco, scuderia, fabbro, assedio, torre, muro, castello.", null, false, "Mil")) _page = "mil";
            if (Icn(default, "@stop", true, "Fermati\nI lavoratori smettono di lavorare.")) session.Issue(GameCommand.WorkerStop(Session.PlayerTeam, ws));
            return y;
        }

        float EnemyPanel(SimMatch match, SimRegiment r, Rectangle box, float y)
        {
            var civ = match.Teams[r.Team].Civ;
            Lbl(civ.UnitName(r.Class) + " (nemico)", box.X + 10, y, 16, Ui.Bad); y += 22;
            Lbl(r.Alive + " / " + r.MaxSoldiers + " unità · " + GameRules.ModeName(r.Mode) + " · " + GameRules.FormationName(r.Kind), box.X + 10, y, 14, Ui.Text); y += 20;
            DescribeStats(r.St, box, ref y);
            return y;
        }

        void DescribeStats(UnitStats st, Rectangle box, ref float y)
        {
            Lbl(Fit(StatsLine(st), box.Width - 20, 12), box.X + 10, y, 12, Ui.Dim);
            y += 18;
        }

        float RegimentPanel(Session session, Controls controls, SimMatch match, ushort[] own, Rectangle box, float y)
        {
            var td = match.Teams[Session.PlayerTeam];
            SimRegiment first = Controls.FindRegiment(match, own[0]);
            float tw = box.Width - 18;
            if (own.Length == 1 && first != null)
            {
                Lbl(td.Civ.UnitName(first.Class), box.X + 10, y, 17, Ui.Accent);
                string count = first.Alive + " / " + first.MaxSoldiers + " unità";
                if (first.Alive == 1)
                    for (int si = 0; si < match.SoldierCount; si++)
                        if (match.SoldierRegiment(si) == first) { count = "vita " + (match.SoldierHealth(si) * first.St.Health).ToString("0") + " / " + first.St.Health.ToString("0"); break; }
                Lbl(Fit(count + " · " + GameRules.ModeName(first.Mode) + " · " + GameRules.FormationName(first.Kind) + (first.Hold ? " · tiene" : "") + (first.Patrol ? " · pattuglia" : ""), tw, 13), box.X + 10, y + 22, 13, Ui.Text);
                y += 42;
                DescribeStats(first.St, box, ref y);
            }
            else
            {
                int soldiers = 0;
                foreach (var id in own) { var rr = Controls.FindRegiment(match, id); if (rr != null) soldiers += rr.Alive; }
                Lbl(soldiers + " soldati" + (soldiers != own.Length ? " in " + own.Length + " gruppi" : ""), box.X + 10, y, 17, Ui.Accent);
                y += 28;
            }
            y += 2;
            int i = 0;
            _cardTitle = own.Length == 1 ? (first != null && first.Alive > 1 ? "Blocco" : "Soldato") : "Soldati";
            if (Icn(Sq(box, i++, 8, y), "@hold", true, "Tieni la posizione (anche " + Settings.KeyName(Settings.Key(KeyAction.Hold)) + ")\nIl reggimento tiene la posizione e vi torna dopo un combattimento.", null, first != null && first.Hold)) session.Issue(GameCommand.Hold(Session.PlayerTeam, own));
            if (Icn(Sq(box, i++, 8, y), "@stop", true, "Fermati\nAnnulla l'ordine di movimento.")) session.Issue(GameCommand.Stop(Session.PlayerTeam, own));
            if (Icn(Sq(box, i, 8, y), "@merge", own.Length > 1, "Unisci (anche " + Settings.KeyName(Settings.Key(KeyAction.Merge)) + ")\nUnisce reggimenti vicini della stessa classe.")) session.Issue(GameCommand.Merge(Session.PlayerTeam, own));
            i++;
            string[] fg = { "@fmt:linea", "@fmt:colonna", "@fmt:quadrato", "@fmt:cuneo", "@fmt:sparso" };
            for (int k = 0; k <= (int)FormationKind.Sparso; k++)
            {
                var kind = (FormationKind)k;
                bool ok = false;
                foreach (var id in own) { var rr = Controls.FindRegiment(match, id); if (rr != null && GameRules.FormationAllowed(rr.Class, rr.Archetype, kind)) ok = true; }
                bool cur = first != null && first.Kind == kind;
                if (Icn(Sq(box, i++, 8, y), fg[k], ok, "Formazione: " + Ui.Cap(GameRules.FormationName(kind)) + "\n" + FormationTip(kind) + (ok ? "" : "\nNon disponibile per questa unità."), null, cur)) session.Issue(GameCommand.Formation(Session.PlayerTeam, own, kind));
            }
            return y;
        }

        static string FormationTip(FormationKind k)
        {
            switch (k)
            {
                case FormationKind.Linea: return "Linea: schieramento normale.";
                case FormationKind.Colonna: return "Colonna: +25% di velocità, ma si subisce il 30% di danno in più.";
                case FormationKind.Quadrato: return "Quadrato: metà del danno dalle cariche di cavalleria, ma lento e più esposto alle frecce.";
                case FormationKind.Cuneo: return "Cuneo: urto più forte alla carica, fianchi più esposti.";
                default: return "Ordine sparso: meno colpiti dai tiratori, deboli in mischia.";
            }
        }

        // ───────────── Edifici ─────────────

        float BuildingPanel(Session session, SimMatch match, SimBuilding b, Rectangle box, float y)
        {
            var td = match.Teams[Session.PlayerTeam];
            bool own = b.Team == Session.PlayerTeam && Session.Human(match);
            string lvl = b.Kind == BuildingKind.Muro ? " · " + GameRules.WallLevelName(b.Level) : "";
            string state = !b.Complete ? " · cantiere " + Pct(b.BuildTime > 0 ? 1f - b.BuildLeft / b.BuildTime : 1f) + (b.Team == Session.PlayerTeam && match.BuildShare[b.Team] < 0.99f && match.WorkersAt(b) > 0 ? " · rallentato (" + Pct(match.BuildShare[b.Team]) + ", mancano risorse)" : "") : "";
            bool friendly = Session.Friendly(match, b.Team);
            string whose = own ? "" : friendly ? " (alleato)" : " (nemico)";
            string many = _sameKind.Count > 1 ? " ×" + _sameKind.Count + " (l'addestramento si distribuisce)" : "";
            Lbl(Fit(BuildTitle(b.Kind, b.Level) + many + whose + lvl + state, box.Width - 20, 17), box.X + 10, y, 17, own ? Ui.Accent : friendly ? Ui.Good : Ui.Bad); y += 23;
            string hp = "Punti vita " + b.Hp.ToString("0") + " / " + b.MaxHp.ToString("0");
            if (b.Kind == BuildingKind.Fattoria) hp += b.Granary != null ? " · servita" : " · senza granaio";
            bool capped = SimMatch.IsGatherSite(b) && b.Kind != BuildingKind.Fattoria;
            if (b.Team == Session.PlayerTeam && (!b.Complete || match.WorkersAssigned(b) > 0 || capped)) hp += " · lavoratori " + match.WorkersAt(b) + (capped ? " / " + SimMatch.GatherCapOf(b) : "") + (match.WorkersAssigned(b) > match.WorkersAt(b) ? " (+" + (match.WorkersAssigned(b) - match.WorkersAt(b)) + " in arrivo)" : "");
            Lbl(Fit(hp, box.Width - 20, 13), box.X + 10, y, 13, b.Kind == BuildingKind.Fattoria && b.Granary == null ? Ui.Bad : Ui.Dim);
            y += 20;
            if (b.Kind == BuildingKind.Fattoria && b.Complete && b.Team == Session.PlayerTeam)
            {
                bool staffed = match.WorkersAt(b) > 0;
                Lbl(Fit(staffed ? "Resa piena (100%): c'è il contadino" : "Resa al 50%: manca il contadino. Clic destro qui con un lavoratore", box.Width - 20, 12), box.X + 10, y, 12, staffed ? Ui.Text : Ui.Bad);
                y += 18;
            }
            else if (SimMatch.IsGatherSite(b) && b.Team == Session.PlayerTeam)
            {
                int wn = match.WorkersAt(b);
                int cap = SimMatch.GatherCapOf(b);
                string more = wn >= cap ? "pieno: " + cap + " lavoratori al massimo" + (b.Level < 2 ? ", 10 se diventa avanzata (tier 2)" : "") : "il prossimo: ×" + SimMatch.GatherMul(wn + 1).ToString("0.00") + " · clic destro coi lavoratori per assegnarli";
                Lbl(Fit("Resa ×" + SimMatch.GatherMul(Math.Min(wn, cap)).ToString("0.00") + " con " + wn + " lavoratori (" + more + ")", box.Width - 20, 12), box.X + 10, y, 12, wn >= cap ? Ui.Dim : Ui.Text);
                y += 18;
            }
            if (!own) return y;
            if (!b.Complete && match.WorkersAssigned(b) == 0)
            {
                Lbl(Fit("Nessun lavoratore: il cantiere è fermo. Seleziona lavoratori e clic destro qui.", box.Width - 20, 12), box.X + 10, y, 12, Ui.Bad);
                y += 18;
            }
            if (b.Kind == BuildingKind.Municipio && td.WorkerQueue > 0) y = WorkerQueueRow(session, td, box, y);
            if (b.Complete && SimMatch.IsUnitTrainer(b) && (SimMatch.IsProducer(b) || b.TrainQueue.Count > 0 || b.Training >= 0)) y = TrainQueueRow(session, match, td, b, box, y);
            if (b.Kind == BuildingKind.Fabbro && b.Complete && td.ResearchLine >= 0)
            {
                Lbl(Fit("Ricerca: " + Ui.Cap(GameRules.UpgradeName(td.ResearchLine)) + " " + (td.Upgrade[td.ResearchLine] + 1) + " · " + Pct(1f - td.ResearchLeft / Math.Max(1f, td.ResearchTotal)), box.Width - 20, 12), box.X + 10, y, 12, Ui.Text);
                y += 18;
            }
            _fy = y; _fn = 0;
            _cardTitle = Ui.Cap(GameRules.BuildingName(b.Kind));
            if (_page == "trade") { _cardTitle = "Commercio"; TradeCmds(session, match, td); CmdBack(); return y; }
            if (b.Complete && SimMatch.IsProducer(b)) y = TrainSection(session, match, b, box, y);
            if (b.Kind == BuildingKind.Municipio) y = TownSection(session, match, td, box, y);
            if (b.Kind == BuildingKind.Fabbro && b.Complete) y = SmithSection(session, match, td, box, y);
            y = TechSection(session, match, td, b, box, y);
            int i = 0;
            if ((b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera) && b.Complete && b.UpgradeTo == 0 && b.Level < GameRules.MaxExtractorLevel)
            {
                GameRules.ExtractorUpgrade(b.Level + 1, out float wood, out float gold, out _);
                bool ok = td.Tier >= b.Level + 1 && td.Wood >= wood && td.Gold >= gold;
                string tip = (b.Level == 1 ? "Rendi " + GameRules.ExtractorName(b.Kind, 2) : "Migliora al livello " + (b.Level + 1)) + "\n" + Ui.Cost(0, wood, gold) + (td.Tier < b.Level + 1 ? " · serve il tier " + (b.Level + 1) : "") + "\nResa ×" + GameRules.ExtractorYield(b.Level + 1).ToString("0.#") + ": più legno o oro al secondo." + (b.Level == 1 ? "\nFino a " + GameRules.GatherCapAdvanced + " lavoratori (ora " + GameRules.GatherCap + ")." : "");
                if (Icn(Nx(box), "@upg", ok, tip, null, false, "Lv" + (b.Level + 1))) session.Issue(GameCommand.UpgradeExtractor(Session.PlayerTeam, b.Id));
            }
            if ((b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera) && b.Complete && b.UpgradeTo == 0 && b.Level < GameRules.MaxExtractorLevel) i++;
            if (b.Kind == BuildingKind.Muro && b.Complete && b.UpgradeTo > 0)
            {
                Lbl(Fit("Miglioramento a " + GameRules.WallLevelName(b.UpgradeTo) + " · " + Pct(1f - b.UpgradeLeft / Math.Max(1f, b.UpgradeTotal)), box.Width - 20, 12), box.X + 10, y, 12, Ui.Text);
                y += 18;
            }
            if (b.Kind == BuildingKind.Muro && b.Complete && b.UpgradeTo == 0 && b.Level < GameRules.MaxWallLevel)
            {
                int to = b.Level + 1;
                GameRules.WallUpgrade(to, out float wood, out float gold, out _);
                bool ok = td.Tier >= to && td.Wood >= wood && td.Gold >= gold;
                string what = to == 2 ? "Muro di pietra: +50% punti vita." : "Mura merlate: punti vita doppi e arcieri sui camminamenti (" + GameRules.WallArcherRange.ToString("0") + " m).";
                string tip = "Migliora a " + GameRules.WallLevelName(to) + "\n" + Ui.Cost(0, wood, gold) + (td.Tier < to ? " · serve il tier " + to : "") + "\n" + what;
                if (Icn(Nx(box), "@upg", ok, tip, null, false, "Lv" + to)) session.Issue(GameCommand.UpgradeExtractor(Session.PlayerTeam, b.Id));
                i++;
                // Tutte le mura dello stesso livello: un clic per l'intera cinta
                int same = 0; float allW = 0f, allG = 0f;
                foreach (var o in match.Buildings)
                    if (o.Team == Session.PlayerTeam && o.Kind == BuildingKind.Muro && o.Complete && !o.Destroyed && o.UpgradeTo == 0 && o.Level == b.Level) { same++; allW += wood; allG += gold; }
                if (same > 1)
                {
                    string tipAll = "Migliora tutte le mura (" + same + " segmenti) a " + GameRules.WallLevelName(to) + "\nCosto totale " + Ui.Cost(0, allW, allG) + "\nSi migliorano quelli che le risorse permettono.";
                    if (Icn(Nx(box), "@upg", td.Tier >= to && td.Wood >= wood && td.Gold >= gold, tipAll, null, false, "Tutte"))
                        foreach (var o in match.Buildings)
                            if (o.Team == Session.PlayerTeam && o.Kind == BuildingKind.Muro && o.Complete && !o.Destroyed && o.UpgradeTo == 0 && o.Level == b.Level)
                                session.Issue(GameCommand.UpgradeExtractor(Session.PlayerTeam, o.Id));
                    i++;
                }
            }
            bool rallies = SimMatch.IsProducer(b) || b.Kind == BuildingKind.Municipio;
            if (rallies && b.HasRally && Icn(Nx(box), "@rallyoff", true, "Togli il punto di raduno di questo edificio\nLe nuove unità resteranno accanto all'edificio."))
            {
                if (_sameKind.Count > 1) { foreach (var o in _sameKind) session.Issue(GameCommand.Rally(Session.PlayerTeam, o.Id, o.Rally, false)); }
                else session.Issue(GameCommand.Rally(Session.PlayerTeam, b.Id, b.Rally, false));
            }
            if (rallies && b.HasRally) i++;
            if (b.Kind != BuildingKind.Municipio)
            {
                if (Icn(Nx(box), "@demolish", true, "Demolisci (" + Settings.KeyName(Settings.Key(KeyAction.Demolish)) + ")\nRimborso del 75% se il cantiere non è finito."))
                {
                    if (Settings.ConfirmDemolish) _confirmDemolish = b.Id; else session.Issue(GameCommand.Demolish(Session.PlayerTeam, b.Id));
                }
                i++;
            }
            if (rallies) Lbl("Clic destro sul terreno: punto di raduno di questo edificio" + (b.HasRally ? " (attivo)" : ""), box.X + 10, y, 11, Ui.Dim);
            y += 16;
            return y;
        }

        const float QS = 36f;
        List<SimBuilding> _sameKind = new List<SimBuilding>();

        /// <summary>Icona della coda: barra di avanzamento sotto (frac ≥ 0), clic sinistro per annullarla.</summary>
        bool QueueIcon(Rectangle r, string glyph, string tip, float frac, string badge)
        {
            if (_dry) return false;
            bool hit = Ui.Icon(r, glyph, true, tip, null, frac >= 0f, badge);
            if (frac >= 0f)
            {
                Raylib.DrawRectangle((int)r.X + 2, (int)(r.Y + r.Height - 5), (int)(r.Width - 4), 3, new Color(30, 30, 36, 255));
                Raylib.DrawRectangle((int)r.X + 2, (int)(r.Y + r.Height - 5), (int)((r.Width - 4) * Math.Clamp(frac, 0f, 1f)), 3, Ui.Good);
            }
            return hit;
        }

        /// <summary>Coda di produzione dell'edificio: la prima icona è l'unità in addestramento con l'avanzamento, poi quelle in coda. Clic: annulla quella voce.</summary>
        float TrainQueueRow(Session session, SimMatch match, SimTeam td, SimBuilding b, Rectangle box, float y)
        {
            int total = b.TrainQueue.Count + (b.Training >= 0 ? 1 : 0);
            if (b.AutoOn) y = AutoPatternRow(session, td, b, box, y);
            if (total == 0)
            {
                string idle = b.AutoOn ? (b.AutoPattern.Count == 0 ? "Produzione automatica accesa: clicca le unità da produrre, nell'ordine che vuoi" : "Coda vuota: si produce la sequenza automatica") : "Coda vuota: scegli un'unità nel pannello comandi";
                Lbl(Fit(idle, box.Width - 20, 12), box.X + 10, y, 12, b.AutoOn && b.AutoPattern.Count == 0 ? Ui.Accent : Ui.Dim);
                return y + 18;
            }
            string head = "In produzione";
            if (b.Training >= 0) head += ": " + td.Civ.UnitName((UnitClass)b.Training) + " " + b.TrainLeft.ToString("0") + " s";
            if (b.Training >= 0 && match.TrainShare[b.Team] < 0.99f) head += " (rallentata: mancano risorse)";
            if (b.TrainQueue.Count > 0) head += " · in coda " + b.TrainQueue.Count;
            Lbl(Fit(head + " · clic: annulla", box.Width - 20, 12), box.X + 10, y, 12, Ui.Text);
            y += 16;
            int fit = Math.Max(2, (int)((box.Width - 16) / (QS + 3f)));
            int shown = Math.Min(total, fit);
            for (int k = 0; k < shown; k++)
            {
                var r = new Rectangle(box.X + 8 + k * (QS + 3f), y, QS, QS);
                bool training = b.Training >= 0 && k == 0;
                int qi = b.Training >= 0 ? k - 1 : k;
                var cls = training ? (UnitClass)b.Training : b.TrainQueue[qi];
                bool last = k == shown - 1 && total > shown;
                string badge = last ? "+" + (total - shown + 1) : null;
                float frac = -1f;
                if (training) frac = b.TrainTotal > 0f ? 1f - b.TrainLeft / b.TrainTotal : 1f;
                string tip = td.Civ.UnitName(cls) + (training ? " · in addestramento, " + b.TrainLeft.ToString("0") + " s\nSi paga man mano che avanza. Clic: annulla (rende quanto già speso)" : " · in coda (" + (qi + 1) + "ª)\nClic: toglila dalla coda");
                if (QueueIcon(r, "@unit:" + cls, tip, frac, badge))
                    session.Issue(GameCommand.CancelTrainAt(Session.PlayerTeam, b.Id, training ? 0 : qi + 1));
            }
            return y + QS + 6f;
        }

        /// <summary>Sequenza della produzione automatica: si ripete in ordine; la voce evidenziata è la prossima. Clic: toglie la voce.</summary>
        float AutoPatternRow(Session session, SimTeam td, SimBuilding b, Rectangle box, float y)
        {
            int n = b.AutoPattern.Count;
            string head = n == 0 ? "Produzione automatica: sequenza vuota" : "Produzione automatica, si ripete in quest'ordine · clic: togli";
            Lbl(Fit(head, box.Width - 20, 12), box.X + 10, y, 12, Ui.Accent);
            y += 16;
            if (n == 0) return y;
            int fit = Math.Max(2, (int)((box.Width - 16) / (QS + 3f)));
            int shown = Math.Min(n, fit);
            int next = b.AutoIndex % n;
            for (int k = 0; k < shown; k++)
            {
                var r = new Rectangle(box.X + 8 + k * (QS + 3f), y, QS, QS);
                var cls = b.AutoPattern[k];
                string badge = k == shown - 1 && n > shown ? "+" + (n - shown + 1) : (k + 1).ToString();
                string tip = td.Civ.UnitName(cls) + " · " + (k + 1) + "ª della sequenza" + (k == next ? " (la prossima)" : "") + "\nClic: toglila dalla sequenza";
                if (!_dry && Ui.Icon(r, "@unit:" + cls, true, tip, null, k == next, badge))
                {
                    if (_sameKind.Count > 1) { foreach (var o in _sameKind) if (o.Kind == b.Kind && o.AutoOn && k < o.AutoPattern.Count) session.Issue(GameCommand.AutoRemoveAt(Session.PlayerTeam, o.Id, k)); }
                    else session.Issue(GameCommand.AutoRemoveAt(Session.PlayerTeam, b.Id, k));
                }
            }
            return y + QS + 6f;
        }

        /// <summary>Coda dei lavoratori al Municipio: il primo con l'avanzamento; clic su un'icona toglie un lavoratore dalla coda.</summary>
        float WorkerQueueRow(Session session, SimTeam td, Rectangle box, float y)
        {
            Lbl(Fit("Lavoratori in addestramento: " + td.WorkerQueue + " · prossimo tra " + td.WorkerLeft.ToString("0") + " s · clic per annullarne uno", box.Width - 20, 12), box.X + 10, y, 12, Ui.Text);
            y += 16;
            int fit = Math.Max(2, (int)((box.Width - 16) / (QS + 3f)));
            int shown = Math.Min(td.WorkerQueue, fit);
            for (int k = 0; k < shown; k++)
            {
                var r = new Rectangle(box.X + 8 + k * (QS + 3f), y, QS, QS);
                float frac = k == 0 ? 1f - td.WorkerLeft / Math.Max(0.01f, GameRules.WorkerTrainTime) : -1f;
                string badge = k == shown - 1 && td.WorkerQueue > shown ? "+" + (td.WorkerQueue - shown + 1) : null;
                if (QueueIcon(r, "@worker", "Lavoratore" + (k == 0 ? " · " + td.WorkerLeft.ToString("0") + " s" : " in coda") + "\nClic: togline uno dalla coda (rimborso del cibo)", frac, badge))
                    session.Issue(GameCommand.TrainWorker(Session.PlayerTeam, -1));
            }
            return y + QS + 6f;
        }

        float TrainSection(Session session, SimMatch match, SimBuilding b, Rectangle box, float y)
        {
            var td = match.Teams[b.Team];
            int shown = 0;
            // Prima le unità del tier più basso: la prima casella (Q) è sempre quella addestrabile da subito (alla Caserma i fanti)
            var order = new List<int>();
            for (int c = 0; c < UnitClasses.Count; c++) if (GameRules.CanTrain(b.Kind, (UnitClass)c)) order.Add(c);
            order.Sort((x, y) => { int t = td.Civ.Stats((UnitClass)x).Tier.CompareTo(td.Civ.Stats((UnitClass)y).Tier); return t != 0 ? t : x.CompareTo(y); });
            foreach (int c in order)
            {
                var cls = (UnitClass)c;
                var st = td.Civ.Stats(cls);
                GameRules.UnitCost(st, out float f, out float wd, out float g);
                bool locked = st.Tier > td.Tier;
                string time = (GameRules.UnitTrainTime(st) * match.TrainTimeMul(b.Team, cls)).ToString("0") + " s";
                string how = b.AutoOn ? "Produzione automatica: clic aggiunge l'unità alla sequenza (si ripete in ordine)" : "Clic: 1 unità · Maiusc+clic: 5";
                string tip = td.Civ.UnitName(cls) + " (" + GameRules.ClassName(cls) + ")\n" + Ui.Cost(f, wd, g) + " · " + time + (locked ? " · richiede il tier " + st.Tier : "") + "\n" + StatsLine(st) + "\nIl costo si consuma mentre si addestra.\n" + how;
                int inPattern = 0; foreach (var pc in b.AutoPattern) if (pc == cls) inPattern++;
                if (Icn(Nx(box), "@unit:" + cls, !locked, tip, null, b.Training == c, b.AutoOn && inPattern > 0 ? "×" + inPattern : null))
                {
                    int n = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift) ? 5 : 1;
                    if (b.AutoOn)
                    {
                        // Produzione automatica accesa: il clic aggiunge alla sequenza (in tutti gli edifici uguali selezionati)
                        if (_sameKind.Count > 1) { foreach (var o in _sameKind) if (o.Kind == b.Kind && o.Complete && !o.Destroyed) session.Issue(GameCommand.AutoAdd(Session.PlayerTeam, o.Id, c)); }
                        else session.Issue(GameCommand.AutoAdd(Session.PlayerTeam, b.Id, c));
                    }
                    else if (_sameKind.Count > 1)
                    {
                        // Più edifici selezionati: una unità alla volta a quello con la coda più corta (contando quelle appena date)
                        var extra = new Dictionary<SimBuilding, int>();
                        for (int u = 0; u < n; u++)
                        {
                            SimBuilding best = b; int bl = int.MaxValue;
                            foreach (var o in _sameKind)
                            {
                                if (o.Kind != b.Kind || !o.Complete || o.Destroyed) continue;
                                int l = o.TrainQueue.Count + (o.Training >= 0 ? 1 : 0) + (extra.TryGetValue(o, out int e) ? e : 0);
                                if (l < bl) { bl = l; best = o; }
                            }
                            extra[best] = (extra.TryGetValue(best, out int e2) ? e2 : 0) + 1;
                            session.Issue(GameCommand.Train(Session.PlayerTeam, best.Id, cls, 1));
                        }
                    }
                    else session.Issue(GameCommand.Train(Session.PlayerTeam, b.Id, cls, n));
                }
                shown++;
            }
            bool queued = b.TrainQueue.Count > 0 || b.Training >= 0;
            int i = 0;
            if (Icn(Nx(box), "@undo", queued, "Annulla 1\nToglie l'ultima unità dalla coda.")) session.Issue(GameCommand.CancelTrain(Session.PlayerTeam, b.Id, 1));
            if (Icn(Nx(box), "@clear", queued, "Svuota la coda\nAnnulla tutto l'addestramento in corso e in coda.")) session.Issue(GameCommand.CancelTrain(Session.PlayerTeam, b.Id, b.TrainQueue.Count + 1));
            string atip = b.AutoOn
                ? "Produzione automatica: accesa (" + b.AutoPattern.Count + " unità in sequenza)\nOra ogni clic su un'unità la aggiunge alla sequenza, che si ripete in ordine: 2 clic sui fanti e 1 sugli arcieri = fante, fante, arciere, fante, fante…\nClic sulle icone della sequenza per toglierle. Clic qui: spegni."
                : "Produzione automatica: spenta\nClic per accenderla, poi clicca le unità da produrre nell'ordine che vuoi: la sequenza si ripete finché la spegni.";
            if (Icn(Nx(box), "@auto", true, atip, null, b.AutoOn, b.AutoOn ? (b.AutoPattern.Count > 0 ? b.AutoPattern.Count.ToString() : "on") : null))
            {
                foreach (var o in _sameKind.Count > 1 ? _sameKind : new List<SimBuilding> { b })
                {
                    if (o.Kind != b.Kind) continue;
                    session.Issue(b.AutoOn ? GameCommand.AutoProduce(Session.PlayerTeam, o.Id, -1) : GameCommand.AutoStart(Session.PlayerTeam, o.Id));
                }
            }
            return y;
        }

        static string StatsLine(UnitStats st)
        {
            string melee = st.MeleeDamage > 0 ? " · mischia " + st.MeleeDamage.ToString("0") : "";
            string ranged = st.RangedDamage > 0 ? " · distanza " + st.RangedDamage.ToString("0") + " (" + st.RangedRange.ToString("0") + " m)" : "";
            return "Vita " + st.Health.ToString("0") + " · corazza " + (st.Armor * 100f).ToString("0") + "% · velocità " + st.Speed.ToString("0.0") + " m/s" + melee + ranged;
        }

        float TownSection(Session session, SimMatch match, SimTeam td, Rectangle box, float y)
        {
            int i = 0;
            if (!match.Settings.BattleMode)
            {
                int all = match.WorkerCount(Session.PlayerTeam);
                bool can = td.Food >= GameRules.WorkerCostFood && td.WorkerQueue < GameRules.MaxWorkerQueue;
                string tip = "Lavoratore (" + Settings.KeyName(Settings.Key(KeyAction.TrainWorker)) + ")\n" + Ui.Cost(GameRules.WorkerCostFood, 0, 0) + " · " + GameRules.WorkerTrainTime.ToString("0") + " s · ne hai " + all + "\nCostruisce, ripara e lavora a segherie e miniere. Clic: 1 · Maiusc+clic: 5";
                if (Icn(Nx(box), "@worker", can, tip, null, td.WorkerQueue > 0, td.WorkerQueue > 0 ? "+" + td.WorkerQueue : null))
                {
                    bool sh = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
                    session.Issue(GameCommand.TrainWorker(Session.PlayerTeam, sh ? 5 : 1));
                }
                if (td.WorkerQueue > 0 && Icn(Nx(box), "@undo", true, "Annulla un lavoratore\nToglie l'ultimo dalla coda e rimborsa il cibo.")) session.Issue(GameCommand.TrainWorker(Session.PlayerTeam, -1));
                // Esploratore: anche dal Municipio (oltre che dalla Scuderia)
                var town = td.Municipio;
                if (town != null && town.Complete && !town.Destroyed)
                {
                    var sc = UnitClass.Esploratore;
                    var sst = td.Civ.Stats(sc);
                    GameRules.UnitCost(sst, out float sf, out float sw, out float sg);
                    bool sok = sst.Tier <= td.Tier && td.Food >= sf && td.Wood >= sw && td.Gold >= sg;
                    string stip = td.Civ.UnitName(sc) + "\n" + Ui.Cost(sf, sw, sg) + " · " + (GameRules.UnitTrainTime(sst) * match.TrainTimeMul(td.Index, sc)).ToString("0") + " s\nA cavallo, non combatte: vede lontano e sopra le alture. Clic: 1 · Maiusc+clic: 5";
                    if (Icn(Nx(box), "@unit:" + sc, sok, stip, null, town.Training == (int)sc))
                    {
                        bool sh = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
                        session.Issue(GameCommand.Train(Session.PlayerTeam, town.Id, sc, sh ? 5 : 1));
                    }
                }
            }
            if (td.Tier < GameRules.MaxTier && td.TierTimeLeft <= 0f)
            {
                GameRules.TierUpgrade(td.Tier + 1, out float f, out float wd, out float g, out float s);
                bool ok = td.Food >= f && td.Wood >= wd && td.Gold >= g;
                string tip = "Evolvi a " + GameRules.TierName(td.Tier + 1) + "\n" + Ui.Cost(f, wd, g) + " · " + s.ToString("0") + " s\nSblocca nuove unità ed edifici.";
                if (Icn(Nx(box), "@tier", ok, tip, null, false, "T" + (td.Tier + 1))) session.Issue(GameCommand.UpgradeTier(Session.PlayerTeam));
                i++;
            }
            if (td.Tier >= GameRules.TradeTier && Icn(default, "@trade:f:o", true, "Commercio\nScambia cibo, legno e oro al mercato del Municipio.")) _page = "trade";
            return y;
        }

        void TradeCmds(Session session, SimMatch match, SimTeam td)
        {
            string[] res = { "cibo", "legno", "oro" };
            string[] code = { "f", "l", "o" };
            for (int from = 0; from < 3; from++)
                for (int to = 0; to < 3; to++)
                {
                    if (from == to) continue;
                    bool ok = td.GetRes(from) >= GameRules.TradeLot;
                    float q = match.TradeQuote(Session.PlayerTeam, from, to);
                    string tip = "Commercio: " + res[from] + " → " + res[to] + "\nScambia un lotto di " + GameRules.TradeLot.ToString("0") + " " + res[from] + " e ottieni " + q.ToString("0") + " " + res[to] + ".\nIl prezzo si muove con gli scambi e poi si riassesta.";
                    if (Icn(default, "@trade:" + code[from] + ":" + code[to], ok, tip)) session.Issue(GameCommand.Trade(Session.PlayerTeam, from, to));
                }
        }

        float SmithSection(Session session, SimMatch match, SimTeam td, Rectangle box, float y)
        {
            if (td.ResearchLine >= 0)
            {
                return y;
            }
            int i = 0;
            for (int line = 0; line < GameRules.UpgradeLines; line++)
            {
                int to = td.Upgrade[line] + 1;
                string nm = Ui.Cap(GameRules.UpgradeName(line));
                if (to > GameRules.MaxUpgradeLevel) { Icn(Nx(box), "@up:" + line, false, nm + "\nLivello massimo raggiunto.", null, false, "max"); continue; }
                GameRules.UpgradeCost(to, out float wd, out float g, out float s);
                bool ok = td.Tier >= to + 1 && td.Wood >= wd && td.Gold >= g;
                string tip = nm + " " + to + "\n" + Ui.Cost(0, wd, g) + " · " + s.ToString("0") + " s" + (td.Tier < to + 1 ? " · richiede il tier " + (to + 1) : "") + "\nMigliora tutto l'esercito di questa linea.";
                if (Icn(Nx(box), "@up:" + line, ok, tip, null, false, to.ToString())) session.Issue(GameCommand.Research(Session.PlayerTeam, line));
            }
            return y;
        }

        float TechSection(Session session, SimMatch match, SimTeam td, SimBuilding b, Rectangle box, float y)
        {
            if (!b.Complete && b.Kind != BuildingKind.Municipio) return y;
            int shown = 0;
            for (int t = 0; t < GameRules.TechCount; t++)
            {
                var where = GameRules.TechBuilding(t);
                bool here = where == b.Kind || (where == BuildingKind.Granaio && b.Kind == BuildingKind.Municipio);
                if (!here || td.Techs[t]) continue;
                string civ = GameRules.TechCiv(t);
                if (civ != null && civ != td.Civ.Id) continue;
                string nm = Ui.Cap(GameRules.TechName(t));
                var rect = Nx(box);
                if (td.TechRunning[t])
                {
                    Icn(rect, "@tech:" + nm, false, nm + "\nIn ricerca: " + td.TechLeft[t].ToString("0") + " s\n" + GameRules.TechEffect(t), null, true, td.TechLeft[t].ToString("0") + "s");
                }
                else
                {
                    GameRules.TechCost(t, out float wd, out float g, out float s);
                    int req = GameRules.TechRequires(t);
                    bool ok = td.Tier >= GameRules.TechTier(t) && (req < 0 || td.Techs[req]) && !match.IsResearchingAt(Session.PlayerTeam, where) && td.Wood >= wd && td.Gold >= g;
                    string need = td.Tier < GameRules.TechTier(t) ? "\nRichiede il tier " + GameRules.TechTier(t) : req >= 0 && !td.Techs[req] ? "\nRichiede: " + Ui.Cap(GameRules.TechName(req)) : "";
                    string tip = nm + "\n" + Ui.Cost(0, wd, g) + " · " + s.ToString("0") + " s\n" + GameRules.TechEffect(t) + need;
                    if (Icn(rect, "@tech:" + nm, ok, tip)) session.Issue(GameCommand.ResearchTech(Session.PlayerTeam, t));
                }
                shown++;
            }
            return y;
        }

        // ───────────── Minimappa ─────────────

        void Minimap(Session session, WorldView view, Controls controls, SimMatch match)
        {
            int w = Ui.W, h = Ui.H;
            float size = Math.Clamp(Math.Min(w, h) * 0.27f, 150f, 230f);
            var r = new Rectangle(w - size - 8, h - size - 8, size, size);
            Ui.Panel(new Rectangle(r.X - 3, r.Y - 3, size + 6, size + 6));
            Raylib.DrawTexturePro(view.TerrainTexture, new Rectangle(0, 0, view.TerrainTexture.Width, view.TerrainTexture.Height), r, Vector2.Zero, 0f, Color.White);
            if (view.FogActive) Raylib.DrawTexturePro(view.FogTexture, new Rectangle(0, 0, view.FogTexture.Width, view.FogTexture.Height), r, Vector2.Zero, 0f, Color.White);
            float half = match.Map.Half, s = size / match.Map.Size;
            Vector2 M(Vec2 p) { return new Vector2(r.X + (p.X + half) * s, r.Y + (p.Y + half) * s); }
            // Giacimenti: sempre segnati (la loro posizione è nota dall'inizio), legno = triangolo verde, oro = rombo giallo,
            // bordo scuro perché si vedano su ogni terreno; se c'è sopra un estrattore visibile, anello del colore della squadra
            var deps = match.Map.Deposits;
            float ds = Math.Clamp(size / 55f, 3f, 4.5f);
            for (int i = 0; i < deps.Length; i++)
            {
                var d = deps[i];
                var p = M(new Vec2(d.X, d.Z));
                var owner = match.DepositOwner[i];
                if (owner != null && !owner.Destroyed && view.IsBuildingVisible(owner))
                    Raylib.DrawCircleV(p, ds + 2.6f, Session.ColorOf(owner.Team));
                if (d.Kind == DepositKind.Legno)
                {
                    Raylib.DrawTriangle(new Vector2(p.X, p.Y - ds - 1.5f), new Vector2(p.X - ds - 1.5f, p.Y + ds + 1f), new Vector2(p.X + ds + 1.5f, p.Y + ds + 1f), new Color(10, 20, 10, 255));
                    Raylib.DrawTriangle(new Vector2(p.X, p.Y - ds), new Vector2(p.X - ds, p.Y + ds * 0.8f), new Vector2(p.X + ds, p.Y + ds * 0.8f), new Color(70, 200, 80, 255));
                }
                else
                {
                    float o = ds + 1.5f;
                    Raylib.DrawTriangle(new Vector2(p.X, p.Y - o), new Vector2(p.X - o, p.Y), new Vector2(p.X + o, p.Y), new Color(40, 30, 0, 255));
                    Raylib.DrawTriangle(new Vector2(p.X - o, p.Y), new Vector2(p.X, p.Y + o), new Vector2(p.X + o, p.Y), new Color(40, 30, 0, 255));
                    Raylib.DrawTriangle(new Vector2(p.X, p.Y - ds), new Vector2(p.X - ds, p.Y), new Vector2(p.X + ds, p.Y), new Color(255, 210, 40, 255));
                    Raylib.DrawTriangle(new Vector2(p.X - ds, p.Y), new Vector2(p.X, p.Y + ds), new Vector2(p.X + ds, p.Y), new Color(255, 210, 40, 255));
                }
            }
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !view.IsBuildingVisible(b)) continue;
                if (b.Deposit >= 0) continue; // segheria o miniera: è l'anello attorno al giacimento
                var p = M(b.Pos);
                float d = b.Kind == BuildingKind.Municipio ? 5f : b.Kind == BuildingKind.Castello ? 4f : 2.2f;
                Raylib.DrawRectangleRec(new Rectangle(p.X - d, p.Y - d, d * 2, d * 2), Session.ColorOf(b.Team));
            }
            foreach (var reg in match.Regiments)
            {
                if (reg.Alive <= 0 || !view.IsRegimentVisible(reg)) continue;
                var p = M(reg.Centroid);
                Raylib.DrawCircleV(p, 2.4f, Color.White);
                Raylib.DrawCircleV(p, 1.8f, Session.ColorOf(reg.Team));
            }
            foreach (var wk in match.Workers)
            {
                if (wk.Dead || !view.IsWorkerVisible(wk)) continue;
                var p = M(wk.Pos);
                Raylib.DrawRectangleRec(new Rectangle(p.X - 1f, p.Y - 1f, 2f, 2f), wk.Team == Session.PlayerTeam ? new Color(255, 230, 150, 255) : Session.ColorOf(wk.Team));
            }
            // Avvisi di attacco: cerchi rossi che pulsano per 8 secondi
            double nowA = Raylib.GetTime();
            foreach (var a in session.Alerts)
            {
                double age = nowA - a.At;
                if (age > 8.0) continue;
                var p = M(a.Pos);
                float ph = (float)(age % 1.0);
                Raylib.DrawCircleLinesV(p, 4f + ph * 14f, new Color(255, 60, 50, (int)(255 * (1f - ph))));
                Raylib.DrawCircleV(p, 3f, new Color(255, 60, 50, 230));
            }
            // Rettangolo della telecamera
            var gc = new Vec2[4];
            view.GroundCorners(gc);
            for (int i = 0; i < 4; i++)
            {
                var p0 = M(gc[i]); var p1 = M(gc[(i + 1) % 4]);
                p0.X = Math.Clamp(p0.X, r.X, r.X + size); p0.Y = Math.Clamp(p0.Y, r.Y, r.Y + size);
                p1.X = Math.Clamp(p1.X, r.X, r.X + size); p1.Y = Math.Clamp(p1.Y, r.Y, r.Y + size);
                Raylib.DrawLineEx(p0, p1, 1.5f, Color.White);
            }
            var mouse = Ui.Mouse;
            if (Ui.Contains(r, mouse))
            {
                var world = new Vec2((mouse.X - r.X) / s - half, (mouse.Y - r.Y) / s - half);
                if (Ui.LeftDown && !controls.IsDraggingWorld) view.CenterOn(world);
                if (Raylib.IsMouseButtonPressed(MouseButton.Right) && Session.Human(match))
                {
                    var own = controls.OwnSelected(match);
                    if (own.Length > 0) session.Issue(GameCommand.Move(Session.PlayerTeam, own, world));
                    var wsel = controls.OwnWorkers(match);
                    if (wsel.Length > 0) session.Issue(GameCommand.WorkerMove(Session.PlayerTeam, wsel, world));
                    if (own.Length > 0 || wsel.Length > 0) Audio.Play(Sfx.Order, 0.7f);
                }
            }
        }

        // ───────────── Menu, fine partita, aiuto ─────────────

        HudExit MenuPanel(Session session, SimMatch match, int w, int h)
        {
            Raylib.DrawRectangle(0, 0, w, h, new Color(0, 0, 0, 140));
            var r = new Rectangle(w * 0.5f - 160, h * 0.5f - 165, 320, 330);
            Ui.Register(new Rectangle(0, 0, w, h)); // blocca il mouse sul mondo
            Raylib.DrawRectangleRec(r, Ui.PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            Ui.LabelCenter(session.Online ? "Menu (la partita online continua)" : "Pausa", r.X + r.Width * 0.5f, r.Y + 14, session.Online ? 17 : 22, Ui.Accent);
            var res = HudExit.None;
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 56, 260, 40), "Riprendi", true, null, 17)) MenuOpen = false;
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 104, 260, 40), "Opzioni", true, null, 17)) OptionsRequested = true;
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 152, 260, 40), "Abbandona la partita", true, null, 17)) { MenuOpen = false; res = HudExit.ToMenu; }
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 200, 260, 40), "Esci dal gioco", true, null, 17)) res = HudExit.Quit;
            Ui.TextScaleSelector(new Rectangle(r.X + 30, r.Y + 254, 260, 30));
            if (!string.IsNullOrEmpty(session.ReplayPath)) Ui.LabelCenter("Replay: " + System.IO.Path.GetFileName(session.ReplayPath), r.X + r.Width * 0.5f, r.Y + 302, 11, Ui.Dim);
            if (Raylib.IsKeyPressed(KeyboardKey.Escape) && !OptionsMenu.Open && !JustOpened) MenuOpen = false;
            JustOpened = false;
            return res;
        }

        HudExit NetPanel(Session session, int w, int h)
        {
            Raylib.DrawRectangle(0, 0, w, h, new Color(0, 0, 0, 110));
            Ui.Register(new Rectangle(0, 0, w, h));
            var r = new Rectangle(w * 0.5f - 230, h * 0.5f - 110, 460, 220);
            Raylib.DrawRectangleRec(r, Ui.PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            bool desync = session.Lock.Status == Vexillum.Desktop.Net.NetStatus.Desync;
            Ui.LabelCenter(desync ? "Partita desincronizzata" : "Connessione interrotta", r.X + r.Width * 0.5f, r.Y + 16, 24, Ui.Bad);
            float y = r.Y + 60;
            string text = session.Lock.Message;
            var words = text.Split(' ');
            string cur = "";
            foreach (var word in words)
            {
                string t = cur == "" ? word : cur + " " + word;
                if (Ui.Measure(t, 14) > r.Width - 40 && cur != "") { Ui.LabelCenter(cur, r.X + r.Width * 0.5f, y, 14, Ui.Text); y += 19; cur = word; } else cur = t;
            }
            if (cur != "") Ui.LabelCenter(cur, r.X + r.Width * 0.5f, y, 14, Ui.Text);
            var res = HudExit.None;
            if (Ui.Button(new Rectangle(r.X + 70, r.Y + 150, 320, 40), "Torna al menu", true, null, 17)) res = HudExit.ToMenu;
            return res;
        }

        SimResult _endStats;
        SimMatch _endStatsFor;

        /// <summary>Schermata di fine partita: esito, motivo, durata e riepilogo per giocatore (eliminazione, tier, esercito, perdite, edifici).</summary>
        HudExit EndPanel(Session session, SimMatch match, int w, int h)
        {
            Raylib.DrawRectangle(0, 0, w, h, new Color(0, 0, 0, 130));
            Ui.Register(new Rectangle(0, 0, w, h));
            if (_endStatsFor != match) { _endStatsFor = match; _endStats = match.BuildResult(); }
            var st = _endStats;
            int n = match.N;
            float pw = Math.Min(w - 40, 760), ph = 196 + n * 24;
            var r = new Rectangle(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            Raylib.DrawRectangleRec(r, Ui.PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            bool human = Session.Human(match);
            int mySide = Session.PlayerSide(match);
            string sideName = match.Winner == 0 ? (match.TeamGame ? "Vince il lato ovest" : "Vince la squadra blu") : (match.TeamGame ? "Vince il lato est" : "Vince la squadra rossa");
            string title = match.Winner < 0 ? "Pareggio" : !human ? sideName : match.Winner == mySide ? "Vittoria!" : "Sconfitta";
            var col = match.Winner < 0 ? Ui.Text : !human || match.Winner == mySide ? Ui.Accent : Ui.Bad;
            Ui.LabelCenter(title, r.X + r.Width * 0.5f, r.Y + 16, 32, col);
            string sub = match.EndReason + " · durata " + Ui.Clock(match.Time);
            if (human && match.Winner >= 0) sub = (match.Winner == mySide ? "Il Municipio nemico è caduto. " : "Il tuo Municipio è caduto. ") + sub;
            Ui.LabelCenter(sub, r.X + r.Width * 0.5f, r.Y + 58, 15, Ui.Text);

            // Tabella per giocatore
            float x0 = r.X + 20, y = r.Y + 92;
            float[] cx = { 0, 250, 330, 400, 470, 545, 625 };
            string[] heads = { "Giocatore", "Esito", "Tier", "Regg.", "Uccisi", "Persi", "Edifici" };
            for (int k = 0; k < heads.Length; k++) if (x0 + cx[k] < r.X + r.Width - 40) Ui.Label(heads[k], x0 + cx[k], y, 12, Ui.Dim);
            y += 20;
            for (int side = 0; side < 2; side++)
                for (int t = 0; t < n; t++)
                {
                    if (match.SideOf(t) != side) continue;
                    var td = match.Teams[t];
                    Raylib.DrawRectangle((int)x0, (int)y + 3, 12, 12, Session.ColorOf(t));
                    string name = Session.PlayerName(match, t);
                    Ui.Label(Fit(name, cx[1] - 24, 13), x0 + 18, y, 13, t == Session.PlayerTeam ? Ui.Accent : Ui.Text);
                    bool winner = match.Winner == side;
                    string esito = td.Eliminated ? "eliminato " + Ui.Clock(td.EliminatedAt) : winner ? "vince" : "in gioco";
                    Ui.Label(esito, x0 + cx[1], y, 12, td.Eliminated ? Ui.Bad : winner ? Ui.Good : Ui.Text);
                    int raised = 0, kills = 0, lost = 0, blds = 0;
                    for (int c = 0; c < UnitClasses.Count; c++) { raised += st.RegimentsRaised[t, c]; kills += st.Kills[t, c]; lost += st.SoldiersLost[t, c]; }
                    for (int k = 1; k < 14; k++) blds += st.BuildingsBuilt[t, k];
                    string[] vals = { td.Tier.ToString(), raised.ToString(), kills.ToString(), lost.ToString(), blds.ToString() };
                    for (int k = 0; k < vals.Length; k++) if (x0 + cx[k + 2] < r.X + r.Width - 30) Ui.Label(vals[k], x0 + cx[k + 2], y, 13, Ui.Text);
                    y += 24;
                }
            y += 10;
            var res = HudExit.None;
            float bw = Math.Min(260, (r.Width - 60) / 2);
            if (Ui.Button(new Rectangle(r.X + r.Width * 0.5f - bw - 10, y, bw, 40), "Torna al menu", true, null, 17)) res = HudExit.ToMenu;
            if (Ui.Button(new Rectangle(r.X + r.Width * 0.5f + 10, y, bw, 40), "Esci dal gioco", true, null, 17)) res = HudExit.Quit;
            if (!string.IsNullOrEmpty(session.ReplayPath)) Ui.LabelCenter("Replay salvato: " + System.IO.Path.GetFileName(session.ReplayPath), r.X + r.Width * 0.5f, y + 50, 11, Ui.Dim);
            return res;
        }

        // ───────────── Tutorial ─────────────

        int _tutStep;
        SimMatch _tutFor;
        System.Numerics.Vector2 _tutCam;
        float _tutZoom;
        bool _tutAttack;

        /// <summary>
        /// Tutorial breve: un passo alla volta, con la spiegazione e il tasto da usare. Si passa al successivo quando il passo è fatto
        /// (o con «Salta»). Avversario IA facile, che non attacca nei primi 15 minuti.
        /// </summary>
        void TutorialPanel(Session session, WorldView view, Controls controls, SimMatch match)
        {
            if (match.Over) return;
            int team = Session.PlayerTeam;
            var td = match.Teams[team];
            if (_tutFor != match) { _tutFor = match; _tutStep = 0; _tutCam = view.Center; _tutZoom = view.Zoom; _tutAttack = false; }
            bool Has(BuildingKind k, bool complete = false) { foreach (var b in match.Buildings) if (b.Team == team && b.Kind == k && !b.Destroyed && (!complete || b.Complete)) return true; return false; }
            string K(KeyAction a) { return Settings.KeyName(Settings.Key(a)); }
            string G(int slot) { return Settings.KeyName(Settings.Key(Settings.Grid(slot))); }
            foreach (var rg in match.Regiments)
                if (rg.Team == team && rg.Alive > 0 && (rg.Order.TargetBuilding != null || rg.Order.Target != null || rg.Mode == RegimentMode.Combattimento)) _tutAttack = true;
            var steps = new (string title, string text, bool done)[]
            {
                ("Muovi la visuale", "Sposta la telecamera con le frecce, portando il mouse al bordo o trascinando col tasto centrale; la rotella cambia lo zoom.",
                    System.Numerics.Vector2.Distance(view.Center, _tutCam) > 40f || Math.Abs(view.Zoom - _tutZoom) > 0.4f),
                ("Seleziona un lavoratore", "I lavoratori costruiscono e riparano. Clic su uno di loro, oppure tasto " + K(KeyAction.IdleWorker) + " per il primo libero.",
                    controls.SelectedWorkers.Count > 0),
                ("Legno: costruisci una Segheria", "Con il lavoratore selezionato, nel pannello comandi in basso a sinistra premi " + G(0) + " (edifici economici), poi il tasto della Segheria, e posala su un giacimento di legno.",
                    Has(BuildingKind.Segheria)),
                ("Oro: costruisci una Miniera", "Allo stesso modo posa una Miniera su un giacimento d'oro. Clic destro coi lavoratori su segheria o miniera: ci lavorano e la resa sale. Il cibo viene da Municipio e fattorie.",
                    Has(BuildingKind.Miniera)),
                ("Più lavoratori", "Seleziona il Municipio e addestra due lavoratori (" + G(0) + " nel pannello comandi, o " + K(KeyAction.TrainWorker) + " da ovunque). Più lavoratori costruiscono più in fretta.",
                    match.WorkerCount(team) + td.WorkerQueue >= GameRules.StartWorkers + 2),
                ("Costruisci una Caserma", "Lavoratore selezionato: " + G(1) + " (edifici militari), poi " + G(0) + " per la Caserma. Addestra fanteria e picchieri.",
                    Has(BuildingKind.Caserma, true)),
                ("Punto di raduno", "Seleziona la Caserma e fai clic destro sul terreno: le nuove truppe andranno lì da sole.",
                    match.Buildings.Exists(x => x.Team == team && x.HasRally && !x.Destroyed)),
                ("Addestra soldati", "Seleziona la Caserma e premi " + G(0) + ": ogni pressione addestra un soldato (Maiusc: 5), che esce e va al punto di raduno.",
                    ArmyUnits(match, team) > 0),
                ("Gruppo di controllo", "Seleziona i soldati (clic o riquadro) e premi Ctrl+1: poi il tasto 1 li riseleziona, due volte li centra.",
                    controls.AnyGroup),
                ("Evolvi il Municipio", "Dal Municipio avvia l'evoluzione al tier 2: sblocca muri, fabbro e assedio.",
                    td.Tier >= 2 || td.TierTimeLeft > 0f),
                ("Costruisci un muro", "Al tier 2 posa segmenti di muro (trascina per una linea). I tuoi soldati passano, i nemici no. Dal muro selezionato puoi migliorarlo in pietra e poi in mura merlate con arcieri.",
                    Has(BuildingKind.Muro)),
                ("All'attacco", "Seleziona l'esercito (" + K(KeyAction.SelectArmy) + ") e fai clic destro su un nemico o un suo edificio. Per vincere distruggi il Municipio nemico.",
                    _tutAttack),
            };
            while (_tutStep < steps.Length && steps[_tutStep].done) _tutStep++;
            float pw = 360;
            float x = Ui.W - pw - 6, y = TopRightY(match, true);
            if (_tutStep >= steps.Length)
            {
                var rr = Ui.Panel(new Rectangle(x, y, pw, 70));
                Ui.Label("Tutorial completato!", rr.X + 10, rr.Y + 8, 16, Ui.Good);
                Ui.Label(Fit("Ora distruggi il Municipio nemico per vincere.", pw - 20, 13), rr.X + 10, rr.Y + 32, 13, Ui.Text);
                Ui.Label(Fit("F1: tutti i comandi.", pw - 20, 12), rr.X + 10, rr.Y + 50, 12, Ui.Dim);
                return;
            }
            var st = steps[_tutStep];
            var lines = WrapLines(st.text, pw - 20, 13);
            var r = Ui.Panel(new Rectangle(x, y, pw, 64 + lines.Count * 17));
            Ui.Label("Tutorial " + (_tutStep + 1) + "/" + steps.Length + " · " + st.title, r.X + 10, r.Y + 8, 15, Ui.Accent);
            float yy = r.Y + 32;
            foreach (var l in lines) { Ui.Label(l, r.X + 10, yy, 13, Ui.Text); yy += 17; }
            if (Ui.Button(new Rectangle(r.X + r.Width - 70, r.Y + r.Height - 26, 62, 20), "Salta", true, "Passa al passo successivo", 12)) _tutStep++;
            // barra di avanzamento
            Raylib.DrawRectangle((int)r.X + 10, (int)(r.Y + r.Height - 16), (int)((r.Width - 90) * _tutStep / (float)steps.Length), 4, Ui.Good);
        }

        static int ArmyUnits(SimMatch match, int team)
        {
            int n = 0;
            foreach (var r in match.Regiments) if (r.Team == team && r.Alive > 0 && !r.Forming) n += r.Alive;
            return n;
        }

        static List<string> WrapLines(string text, float width, float size)
        {
            var res = new List<string>();
            string cur = "";
            foreach (var word in text.Split(' '))
            {
                string t = cur == "" ? word : cur + " " + word;
                if (Ui.Measure(t, size) > width && cur != "") { res.Add(cur); cur = word; } else cur = t;
            }
            if (cur != "") res.Add(cur);
            return res;
        }

        bool _elimDismissed;
        SimMatch _elimFor;

        /// <summary>Partita a squadre: il giocatore ha perso il Municipio ma gli alleati combattono ancora.</summary>
        HudExit EliminatedPanel(Session session, SimMatch match, int w, int h)
        {
            if (_elimFor != match) { _elimFor = match; _elimDismissed = false; }
            if (_elimDismissed)
            {
                Ui.LabelCenter("Sei stato eliminato: stai guardando i tuoi alleati.", w * 0.5f, 40, 15, Ui.Bad);
                return HudExit.None;
            }
            var r = new Rectangle(w * 0.5f - 230, h * 0.5f - 90, 460, 180);
            Ui.Register(r);
            Raylib.DrawRectangleRec(r, Ui.PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            Ui.LabelCenter("Il tuo Municipio è caduto", r.X + r.Width * 0.5f, r.Y + 16, 24, Ui.Bad);
            Ui.LabelCenter("Sei fuori dalla partita, ma i tuoi alleati combattono ancora.", r.X + r.Width * 0.5f, r.Y + 54, 14, Ui.Text);
            Ui.LabelCenter("Se vincono loro, vince anche il tuo lato.", r.X + r.Width * 0.5f, r.Y + 74, 14, Ui.Dim);
            var res = HudExit.None;
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 112, 190, 40), "Guarda la partita", true, null, 16)) _elimDismissed = true;
            if (Ui.Button(new Rectangle(r.X + 240, r.Y + 112, 190, 40), "Torna al menu", true, null, 16)) res = HudExit.ToMenu;
            return res;
        }

        /// <summary>Partita a squadre: elenco dei giocatori per lato, con stato del Municipio.</summary>
        void PlayersPanel(Session session, SimMatch match)
        {
            float pw = 250, lh = 17;
            int n = match.N;
            float x = Ui.W - pw - 6, y = TopRightY(match, false);
            var r = Ui.Panel(new Rectangle(x, y, pw, 26 + (n + 1) * lh));
            float yy = r.Y + 5;
            for (int side = 0; side < 2; side++)
            {
                bool mine = side == Session.PlayerSide(match);
                Ui.Label(mine ? "Il tuo lato" : "Avversari", r.X + 8, yy, 12, mine ? Ui.Good : Ui.Bad);
                yy += lh;
                for (int t = 0; t < n; t++)
                {
                    if (match.SideOf(t) != side) continue;
                    var td = match.Teams[t];
                    Raylib.DrawRectangle((int)r.X + 10, (int)yy + 3, 10, 10, Session.ColorOf(t));
                    string name = Session.PlayerName(match, t);
                    string state = td.Eliminated ? "eliminato" : td.Municipio != null ? Pct(td.Municipio.Hp / Math.Max(1f, td.Municipio.MaxHp)) : "";
                    var col = td.Eliminated ? Ui.Dim : t == Session.PlayerTeam ? Ui.Accent : Ui.Text;
                    Ui.Label(Fit(name, pw - 90, 12), r.X + 26, yy, 12, col);
                    Ui.LabelRight(state, r.X + pw - 8, yy, 12, td.Eliminated ? Ui.Bad : Ui.Dim);
                    yy += lh;
                }
            }
        }

        void ConfirmDemolish(Session session, SimMatch match, int w, int h)
        {
            Ui.Register(new Rectangle(0, 0, w, h));
            var r = new Rectangle(w * 0.5f - 170, h * 0.5f - 60, 340, 120);
            Raylib.DrawRectangleRec(r, Ui.PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            var b = Controls.FindBuilding(match, _confirmDemolish);
            if (b == null) { _confirmDemolish = 0; return; }
            Ui.LabelCenter("Demolire " + GameRules.BuildingName(b.Kind) + "?", r.X + r.Width * 0.5f, r.Y + 16, 17, Ui.Text);
            if (Ui.Button(new Rectangle(r.X + 20, r.Y + 62, 140, 36), "Demolisci", true, null, 15)) { session.Issue(GameCommand.Demolish(Session.PlayerTeam, b.Id)); _confirmDemolish = 0; }
            if (Ui.Button(new Rectangle(r.X + 180, r.Y + 62, 140, 36), "Annulla", true, null, 15) || Raylib.IsKeyPressed(KeyboardKey.Escape)) _confirmDemolish = 0;
        }

        void HelpPanel(int w, int h, CivDefinition civ)
        {
            string K(KeyAction a) { return Settings.KeyName(Settings.Key(a)); }
            string G(int slot) { return Settings.KeyName(Settings.Key(Settings.Grid(slot))); }
            string[] lines =
            {
                "COMANDI (i tasti si cambiano in Opzioni → Controlli)", "",
                "Clic sinistro: seleziona soldato, lavoratore o edificio · trascina: riquadro · doppio clic: tutti dello stesso tipo",
                "Clic destro: muovi, attacca un soldato o un edificio nemico · Ctrl+clic destro: pattuglia · trascina col destro: linea",
                "PANNELLO COMANDI (in basso a sinistra): griglia 3×5, un tasto per casella: " + G(0) + G(1) + G(2) + G(3) + G(4) + " / " + G(5) + G(6) + G(7) + G(8) + G(9) + " / " + G(10) + G(11) + G(12) + G(13) + G(14),
                "  Lavoratore: " + G(0) + " edifici economici, " + G(1) + " edifici militari, poi il tasto dell'edificio · Esc o " + G(14) + ": indietro",
                "LAVORATORI: si addestrano al Municipio (" + K(KeyAction.TrainWorker) + " da ovunque); costruiscono, riparano e lavorano a segherie e miniere",
                "  Clic destro su un cantiere o su una segheria/miniera: ci lavorano (ognuno aggiunge resa, sempre un po' meno) · " + K(KeyAction.IdleWorker) + ": lavoratore libero",
                "Clic destro senza nulla selezionato: menu di costruzione accanto al puntatore · edificio + clic destro sul terreno: punto di raduno",
                K(KeyAction.Hold) + " tieni · " + K(KeyAction.Merge) + " unisci in un blocco · " + K(KeyAction.SelectArmy) + " tutto l'esercito · Ctrl+0…9: gruppo · 0…9: richiama",
                K(KeyAction.JumpToAlert) + ": vai all'ultimo attacco · " + K(KeyAction.CenterSelection) + ": centra la selezione",
                "Frecce o bordi dello schermo: sposta la vista · " + K(KeyAction.RotateLeft) + "/" + K(KeyAction.RotateRight) + ": ruota · rotellina: zoom · tasto centrale: trascina",
                K(KeyAction.Pause) + " pausa · " + K(KeyAction.SpeedUp) + " / " + K(KeyAction.SpeedDown) + ": velocità · " + K(KeyAction.Fog) + ": nebbia · " + K(KeyAction.Help) + ": aiuto · Esc: annulla / menu",
                "Addestramento: ogni clic o tasto = 1 soldato (Maiusc: 5) · " + K(KeyAction.Demolish) + ": demolisci",
            };
            // Privilegi della propria civiltà (anche al passaggio del mouse sul suo nome, nella barra in alto)
            var civLines = new List<string>(lines) { "", civ.Name.ToUpperInvariant() + " (" + civ.Specialty.ToLowerInvariant() + "): PRIVILEGI E SVANTAGGI" };
            // Le righe lunghe vanno a capo (rientrate) invece di essere tagliate
            void AddWrapped(string text)
            {
                string cur = "";
                foreach (var word in text.Split(' '))
                {
                    string t = cur == "" ? word : cur + " " + word;
                    if (Ui.Measure(t, 14) > 868 && cur != "") { civLines.Add(cur); cur = "      " + word; } else cur = t;
                }
                if (cur != "") civLines.Add(cur);
            }
            foreach (var bl in civ.Bonuses) AddWrapped("  · " + bl);
            AddWrapped("  · Unità speciale: " + civ.UnitName(UnitClass.Speciale) + ". " + civ.SpecialDescription);
            int civStart = lines.Length + 1;
            lines = civLines.ToArray();
            float pw = 900, ph = lines.Length * 22 + 30;
            var r = new Rectangle(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            Ui.Panel(r);
            for (int i = 0; i < lines.Length; i++) Ui.Label(Fit(lines[i], pw - 32, i == 0 || i == civStart ? 17 : 14), r.X + 16, r.Y + 14 + i * 22, i == 0 || i == civStart ? 17 : 14, i == 0 || i == civStart ? Ui.Accent : Ui.Text);
        }

        public static void DrawTooltip(string text, float maxW = 360)
        {
            int w = Ui.W, h = Ui.H;
            var m = Ui.Mouse;
            var paras = text.Split('\n');
            var lines = new List<(string t, int kind)>();
            for (int p = 0; p < paras.Length; p++)
            {
                int kind = paras.Length > 1 ? (p == 0 ? 0 : p == 1 ? 1 : 2) : 2;
                float fs = kind == 0 ? 16f : 13f;
                var words = paras[p].Split(' ');
                string cur = "";
                foreach (var word in words)
                {
                    string t = cur == "" ? word : cur + " " + word;
                    if (Ui.Measure(t, fs) > maxW && cur != "") { lines.Add((cur, kind)); cur = word; } else cur = t;
                }
                if (cur != "") lines.Add((cur, kind));
            }
            float tw = 0, th = 12;
            foreach (var l in lines) { float fs = l.kind == 0 ? 16f : 13f; tw = Math.Max(tw, Ui.Measure(l.t, fs)); th += fs + 4f; }
            var r = new Rectangle(Math.Clamp(m.X + 14, 6, w - tw - 26), m.Y - th - 14, tw + 20, th);
            if (r.Y < 34) r.Y = Math.Min(m.Y + 22, h - th - 6);
            Raylib.DrawRectangleRec(r, new Color(10, 12, 16, 245));
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            float y = r.Y + 6;
            foreach (var l in lines)
            {
                float fs = l.kind == 0 ? 16f : 13f;
                var col = l.kind == 0 ? Ui.Accent : l.kind == 1 ? Ui.Good : Ui.Text;
                Ui.Label(l.t, r.X + 10, y, fs, col);
                y += fs + 4f;
            }
        }
    }
}
