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
        ushort _confirmDemolish;
        bool _dry;

        static readonly BuildingKind[] BuildOrder =
        {
            BuildingKind.Fattoria, BuildingKind.Granaio, BuildingKind.Segheria, BuildingKind.Miniera, BuildingKind.Caserma,
            BuildingKind.TiroConArco, BuildingKind.Scuderia, BuildingKind.Fabbro, BuildingKind.Torre, BuildingKind.Muro,
            BuildingKind.LaboratorioAssedio, BuildingKind.Universita, BuildingKind.Castello,
        };

        public static bool CanAffordBuilding(SimMatch match, BuildingKind k)
        {
            var td = match.Teams[Session.PlayerTeam];
            GameRules.BuildingCostFull(k, out float wood, out float gold, out _);
            return td.Wood >= wood && td.Gold >= gold;
        }

        // ───────────── Punto d'ingresso ─────────────

        public HudExit Draw(Session session, WorldView view, Controls controls)
        {
            var match = session.Match;
            if (match == null) return HudExit.None;
            var result = HudExit.None;
            int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
            bool human = match.Settings.HumanA;
            _dry = false;
            session.Blocked = MenuOpen || _confirmDemolish != 0;

            TopBar(session, match);
            LogPanel(session, match);
            if (human && !match.Settings.BattleMode) { BuildMenu(session, view, controls, match); PoolPanel(session, match); }
            SelectionPanel(session, view, controls, match);
            Minimap(session, view, controls, match);
            Notices(session);
            if (controls.ShowHelp) HelpPanel(w, h);
            if (_confirmDemolish != 0) ConfirmDemolish(session, match, w, h);
            if (match.Over) result = EndPanel(session, match, w, h);
            else if (MenuOpen) result = MenuPanel(session, match, w, h);
            if (Ui.Tooltip != null && !MenuOpen && !match.Over) DrawTooltip(Ui.Tooltip);
            return result;
        }

        // ───────────── Barra in alto ─────────────

        void TopBar(Session session, SimMatch match)
        {
            var td = match.Teams[Session.PlayerTeam];
            int w = Raylib.GetScreenWidth();
            Ui.Panel(new Rectangle(0, 0, w, 30));
            float x = 10;
            string tier = GameRules.TierName(td.Tier) + (td.TierTimeLeft > 0f ? " → " + GameRules.TierName(td.Tier + 1) + " " + Pct(1f - td.TierTimeLeft / Math.Max(1f, td.TierTotalTime)) : "");
            void Item(string title, string value, string rate, Color rateColor)
            {
                Ui.Label(title, x, 6, 15, Ui.Dim); x += Ui.Measure(title, 15) + 5;
                Ui.Label(value, x, 6, 15, Ui.Text); x += Ui.Measure(value, 15) + 4;
                if (rate != null) { Ui.Label(rate, x, 7, 13, rateColor); x += Ui.Measure(rate, 13) + 4; }
                x += 18;
            }
            var green = new Color(150, 200, 150, 255);
            Item("Cibo", td.Food.ToString("0"), "(" + Signed(td.FoodRate) + "/s, esercito −" + td.Upkeep.ToString("0.0") + ")", green);
            Item("Legno", td.Wood.ToString("0"), "(" + Signed(td.WoodRate) + "/s)", green);
            Item("Oro", td.Gold.ToString("0"), "(" + Signed(td.GoldRate) + "/s)", green);
            Item("Esercito", td.Soldiers + " unità, " + td.Regiments + " regg.", null, green);
            Item(td.Civ.Name + " ·", tier, null, green);
            float rx = w - 10;
            if (Ui.Button(new Rectangle(rx - 56, 4, 56, 22), "Menu", true, "Menu (Esc)", 13)) MenuOpen = true;
            rx -= 62;
            if (Ui.Button(new Rectangle(rx - 28, 4, 28, 22), session.Paused ? ">" : "||", true, "Pausa (P)", 13)) session.Paused = !session.Paused;
            rx -= 34;
            if (Ui.Button(new Rectangle(rx - 24, 4, 24, 22), "+", true, "Più veloce (+)", 14)) session.Speed = NextSpeed(session.Speed, +1);
            if (Ui.Button(new Rectangle(rx - 52, 4, 24, 22), "−", true, "Più lenta (−)", 14)) session.Speed = NextSpeed(session.Speed, -1);
            string right = Ui.Clock(match.Time) + "  ×" + session.Speed.ToString("0.#") + (session.Paused ? "  PAUSA" : "");
            Ui.LabelRight(right, rx - 58, 6, 15, session.Paused ? Ui.Accent : Ui.Text);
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
            int w = Raylib.GetScreenWidth();
            const int lines = 7;
            float lh = 17f;
            int shown = Math.Min(lines, session.Log.Count);
            if (shown == 0) return;
            float pw = 400, ph = shown * lh + 10;
            var r = new Rectangle(w - pw - 6, 36, pw, ph);
            Ui.Register(r);
            Raylib.DrawRectangleRec(r, new Color(18, 20, 26, 150));
            for (int i = 0; i < shown; i++)
            {
                var e = session.Log[session.Log.Count - shown + i];
                string t = Ui.Clock(e.Time) + "  " + e.Text;
                Ui.Label(Fit(t, pw - 12, 13), r.X + 6, r.Y + 5 + i * lh, 13, e.Color);
            }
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
            int w = Raylib.GetScreenWidth();
            float y = 40;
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
            var td = match.Teams[Session.PlayerTeam];
            const float bw = 118, bh = 36;
            int rows = (BuildOrder.Length + 1) / 2;
            float h = 26 + rows * (bh + 3) + 4;
            var r = Ui.Panel(new Rectangle(6, 36, bw * 2 + 18, h));
            Ui.Label("Costruisci", r.X + 8, r.Y + 5, 15, Ui.Accent);
            float y = r.Y + 26;
            int bi = -1;
            foreach (var k in BuildOrder)
            {
                bi++;
                float bx = r.X + 6 + (bi % 2) * (bw + 6), by = y + (bi / 2) * (bh + 3);
                GameRules.BuildingCostFull(k, out float wood, out float gold, out float secs);
                int tier = GameRules.BuildingTier(k);
                bool locked = tier > td.Tier;
                bool afford = td.Wood >= wood && td.Gold >= gold;
                string sub = locked ? "tier " + tier : Ui.Cost(0, wood, gold);
                bool selected = controls.PlaceKind == (int)k;
                var tint = selected ? new Color(92, 110, 150, 255) : (Color?)null;
                string tip = Ui.Cap(GameRules.BuildingName(k)) + " · " + Ui.Cost(0, wood, gold) + " · " + secs.ToString("0") + " s di lavoro" + (locked ? " · richiede il tier " + tier : "");
                if (Ui.Button(new Rectangle(bx, by, bw, bh), Ui.Cap(GameRules.BuildingName(k)) + "\n" + sub, !locked && afford || selected, tip, 14, tint))
                    controls.PlaceKind = selected ? -1 : (int)k;
            }
        }

        // ───────────── Reclute ─────────────

        void PoolPanel(Session session, SimMatch match)
        {
            var td = match.Teams[Session.PlayerTeam];
            var lines = new List<int>();
            for (int c = 0; c < UnitClasses.Count; c++) if (td.Forming[c] != null && td.Forming[c].Alive > 0) lines.Add(c);
            float h = 56 + lines.Count * 26;
            int sw = Raylib.GetScreenWidth(), sh = Raylib.GetScreenHeight();
            float msize = Math.Clamp(Math.Min(sw, sh) * 0.27f, 150f, 230f);
            var r = Ui.Panel(new Rectangle(sw - 236, sh - msize - 14 - h, 230, h));
            Ui.Label("Reclute", r.X + 8, r.Y + 4, 15, Ui.Accent);
            bool auto = Ui.Toggle(new Rectangle(r.X + 8, r.Y + 26, 210, 20), "Raggruppa da solo", td.AutoGroup);
            if (auto != td.AutoGroup) session.Issue(GameCommand.AutoGroup(Session.PlayerTeam, auto));
            float y = r.Y + 52;
            foreach (int c in lines)
            {
                var st = td.Civ.Stats((UnitClass)c);
                int n = td.Forming[c].Alive;
                Ui.Label(td.Civ.UnitName((UnitClass)c) + " " + n + "/" + st.RegimentSize, r.X + 8, y + 3, 13, Ui.Text);
                if (Ui.Button(new Rectangle(r.X + 160, y, 60, 22), "Forma", n >= GameRules.MinGroupFor(st), "Forma un reggimento con le unità in attesa", 13))
                    session.Issue(GameCommand.Group(Session.PlayerTeam, (UnitClass)c, 0));
                y += 26;
            }
        }

        // ───────────── Selezione ─────────────

        void SelectionPanel(Session session, WorldView view, Controls controls, SimMatch match)
        {
            int w = Raylib.GetScreenWidth(), sh = Raylib.GetScreenHeight();
            bool human = match.Settings.HumanA;
            var own = controls.OwnSelected(match);
            SimBuilding b = controls.SelectedBuilding != 0 ? Controls.FindBuilding(match, controls.SelectedBuilding) : null;
            SimRegiment enemy = controls.Inspected != 0 ? Controls.FindRegiment(match, controls.Inspected) : null;
            if (b == null && own.Length == 0 && enemy == null) return;
            float x0 = 6;
            float pw = Math.Min(640, w - x0 - 250);
            if (pw < 300) return;

            // Due passaggi: il primo misura l'altezza necessaria, il secondo disegna
            float needed = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                _dry = pass == 0;
                float top = sh - (pass == 0 ? 400 : needed) - 6;
                Rectangle r = new Rectangle(x0, top, pw, pass == 0 ? 400 : needed);
                if (pass == 1) Ui.Panel(r);
                float y = r.Y + 6;
                if (b != null) y = BuildingPanel(session, match, b, r, y);
                else if (own.Length > 0) y = RegimentPanel(session, controls, match, own, r, y);
                else y = EnemyPanel(match, enemy, r, y);
                if (pass == 0) needed = y - r.Y + 6;
            }
            _dry = false;
        }

        bool Btn(Rectangle r, string label, bool enabled, string tip, float size = 14f)
        {
            if (_dry) return false;
            return Ui.Button(r, label, enabled, tip, size);
        }

        void Lbl(string s, float x, float y, float size, Color c) { if (!_dry) Ui.Label(s, x, y, size, c); }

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
            string melee = st.MeleeDamage > 0 ? "mischia " + st.MeleeDamage.ToString("0") : "";
            string ranged = st.RangedDamage > 0 ? "distanza " + st.RangedDamage.ToString("0") + " (" + st.RangedRange.ToString("0") + " m)" : "";
            string line = "Vita " + st.Health.ToString("0") + " · corazza " + (st.Armor * 100f).ToString("0") + "% · velocità " + st.Speed.ToString("0.0") + " m/s" + (melee != "" ? " · " + melee : "") + (ranged != "" ? " · " + ranged : "");
            Lbl(Fit(line, box.Width - 20, 13), box.X + 10, y, 13, Ui.Dim);
            y += 20;
        }

        float RegimentPanel(Session session, Controls controls, SimMatch match, ushort[] own, Rectangle box, float y)
        {
            var td = match.Teams[Session.PlayerTeam];
            SimRegiment first = Controls.FindRegiment(match, own[0]);
            if (own.Length == 1 && first != null)
            {
                Lbl(td.Civ.UnitName(first.Class), box.X + 10, y, 17, Ui.Accent);
                float hp = match.RegimentHp(first) / Math.Max(1f, first.MaxSoldiers * first.St.Health);
                Lbl(first.Alive + " / " + first.MaxSoldiers + " unità · " + GameRules.ModeName(first.Mode) + " · " + GameRules.FormationName(first.Kind) + (first.Hold ? " · tiene la posizione" : "") + (first.Patrol ? " · pattuglia" : ""), box.X + 10, y + 22, 14, Ui.Text);
                y += 44;
                DescribeStats(first.St, box, ref y);
            }
            else
            {
                int soldiers = 0;
                foreach (var id in own) { var rr = Controls.FindRegiment(match, id); if (rr != null) soldiers += rr.Alive; }
                Lbl(own.Length + " reggimenti selezionati", box.X + 10, y, 17, Ui.Accent);
                Lbl(soldiers + " unità in totale", box.X + 10, y + 22, 14, Ui.Text);
                y += 46;
            }
            float x = box.X + 10;
            if (Btn(new Rectangle(x, y, 88, 28), "Tieni (H)", true, "Tiene la posizione e vi torna dopo un combattimento")) session.Issue(GameCommand.Hold(Session.PlayerTeam, own)); x += 92;
            if (Btn(new Rectangle(x, y, 88, 28), "Fermati (X)", true, "Annulla l'ordine di movimento")) session.Issue(GameCommand.Stop(Session.PlayerTeam, own)); x += 92;
            if (own.Length > 1 && Btn(new Rectangle(x, y, 88, 28), "Unisci (M)", true, "Unisce reggimenti vicini della stessa classe")) session.Issue(GameCommand.Merge(Session.PlayerTeam, own)); 
            if (own.Length > 1) x += 92;
            y += 34;
            Lbl("Formazione", box.X + 10, y + 5, 13, Ui.Dim);
            x = box.X + 90;
            for (int k = 0; k <= (int)FormationKind.Sparso; k++)
            {
                var kind = (FormationKind)k;
                bool ok = false;
                foreach (var id in own) { var rr = Controls.FindRegiment(match, id); if (rr != null && GameRules.FormationAllowed(rr.Class, rr.Archetype, kind)) ok = true; }
                bool cur = first != null && first.Kind == kind;
                if (!_dry && cur) Raylib.DrawRectangleRec(new Rectangle(x - 2, y - 2, 86, 30), new Color(255, 214, 102, 70));
                if (Btn(new Rectangle(x, y, 82, 26), GameRules.FormationName(kind), ok, FormationTip(kind), 13)) session.Issue(GameCommand.Formation(Session.PlayerTeam, own, kind));
                x += 88;
            }
            y += 32;
            Lbl("Clic destro: muovi o attacca · trascina col destro: linea di battaglia", box.X + 10, y, 12, Ui.Dim);
            y += 18;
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
            bool own = b.Team == Session.PlayerTeam && match.Settings.HumanA;
            string lvl = b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera ? " · livello " + b.Level : "";
            string state = !b.Complete ? " · in costruzione " + Pct(b.BuildTime > 0 ? 1f - b.BuildLeft / b.BuildTime : 1f) : "";
            Lbl(Ui.Cap(GameRules.BuildingName(b.Kind)) + (own ? "" : " (nemico)") + lvl + state, box.X + 10, y, 17, own ? Ui.Accent : Ui.Bad); y += 23;
            Lbl("Punti vita " + b.Hp.ToString("0") + " / " + b.MaxHp.ToString("0"), box.X + 10, y, 13, Ui.Dim);
            if (b.Kind == BuildingKind.Fattoria)
                Lbl(b.Granary != null ? "Servita da un granaio: produce cibo." : "Nessun granaio a portata: non produce.", box.X + 200, y, 13, b.Granary != null ? Ui.Good : Ui.Bad);
            y += 20;
            if (!own) return y;

            if (b.Complete && SimMatch.IsProducer(b)) y = TrainSection(session, match, b, box, y);
            if (b.Kind == BuildingKind.Municipio) y = TownSection(session, match, td, box, y);
            if (b.Kind == BuildingKind.Fabbro && b.Complete) y = SmithSection(session, match, td, box, y);
            y = TechSection(session, match, td, b, box, y);
            if ((b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera) && b.Complete && b.UpgradeTo == 0 && b.Level < GameRules.MaxExtractorLevel)
            {
                GameRules.ExtractorUpgrade(b.Level + 1, out float wood, out float gold, out _);
                bool ok = td.Tier >= b.Level + 1 && td.Wood >= wood && td.Gold >= gold;
                string lab = "Migliora al livello " + (b.Level + 1) + " (resa ×" + GameRules.ExtractorYield(b.Level + 1).ToString("0.#") + ")\n" + Ui.Cost(0, wood, gold) + (td.Tier < b.Level + 1 ? " · serve tier " + (b.Level + 1) : "");
                if (Btn(new Rectangle(box.X + 10, y, 260, 38), lab, ok, "Più legno o oro al secondo")) session.Issue(GameCommand.UpgradeExtractor(Session.PlayerTeam, b.Id));
                y += 42;
            }
            Lbl("Clic destro sul terreno: punto di raduno" + (td.HasRally ? " (attivo)" : ""), box.X + 10, y + 4, 12, Ui.Dim);
            float bx = box.X + box.Width - 10;
            if (b.Kind != BuildingKind.Municipio)
            {
                bx -= 96;
                if (Btn(new Rectangle(bx, y, 96, 24), "Demolisci", true, "Demolisci (Canc): 75% di rimborso se il cantiere non è finito", 13)) _confirmDemolish = b.Id;
                bx -= 4;
            }
            if (td.HasRally) { bx -= 96; if (Btn(new Rectangle(bx, y, 92, 24), "Togli raduno", true, null, 13)) session.Issue(GameCommand.Rally(Session.PlayerTeam, td.Rally, false)); }
            y += 28;
            return y;
        }

        float TrainSection(Session session, SimMatch match, SimBuilding b, Rectangle box, float y)
        {
            var td = match.Teams[b.Team];
            float x = box.X + 10, bw = 100, bh = 40;
            int shown = 0;
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var cls = (UnitClass)c;
                if (!GameRules.CanTrain(b.Kind, cls)) continue;
                var st = td.Civ.Stats(cls);
                GameRules.UnitCost(st, out float f, out float wd, out float g);
                bool locked = st.Tier > td.Tier;
                string sub = locked ? "tier " + st.Tier : Ui.Cost(f, wd, g) + " · " + (GameRules.UnitTrainTime(st) * match.TrainTimeMul(b.Team, cls)).ToString("0") + "s";
                string tip = td.Civ.UnitName(cls) + " (" + GameRules.ClassName(cls) + ") — clic: 1 unità · Maiusc+clic: un reggimento (" + st.RegimentSize + " unità)";
                if (Btn(new Rectangle(x, y, bw, bh), td.Civ.UnitName(cls) + "\n" + sub, !locked, tip, 13))
                {
                    int n = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift) ? st.RegimentSize : 1;
                    session.Issue(GameCommand.Train(Session.PlayerTeam, b.Id, cls, n));
                }
                x += bw + 4;
                if (++shown % 6 == 0) { x = box.X + 10; y += bh + 4; }
            }
            if (shown % 6 != 0) y += bh + 4;
            // Coda
            string cur = b.Training >= 0 ? td.Civ.UnitName((UnitClass)b.Training) + " " + b.TrainLeft.ToString("0") + "s" : "nessuna";
            Lbl("In addestramento: " + cur + " · in coda " + b.TrainQueue.Count, box.X + 10, y + 4, 13, Ui.Text);
            float bx = box.X + box.Width - 10;
            string auto = b.AutoClass >= 0 ? td.Civ.UnitName((UnitClass)b.AutoClass) : "spenta";
            bx -= 150;
            if (Btn(new Rectangle(bx, y, 150, 24), "Auto: " + Fit(auto, 110, 13), true, "Addestra di continuo la classe scelta (clic per cambiare)", 13))
            {
                int next = -1;
                for (int k = 1; k <= UnitClasses.Count; k++)
                {
                    int c = (b.AutoClass + k + UnitClasses.Count + 1) % (UnitClasses.Count + 1) - 1;
                    if (c < 0) { next = -1; break; }
                    if (GameRules.CanTrain(b.Kind, (UnitClass)c) && td.Civ.Stats((UnitClass)c).Tier <= td.Tier) { next = c; break; }
                }
                session.Issue(GameCommand.AutoProduce(Session.PlayerTeam, b.Id, next));
            }
            bool queued = b.TrainQueue.Count > 0 || b.Training >= 0;
            bx -= 64; if (Btn(new Rectangle(bx, y, 60, 24), "Svuota", queued, null, 13)) session.Issue(GameCommand.CancelTrain(Session.PlayerTeam, b.Id, b.TrainQueue.Count + 1));
            bx -= 84; if (Btn(new Rectangle(bx, y, 80, 24), "Annulla 1", queued, null, 13)) session.Issue(GameCommand.CancelTrain(Session.PlayerTeam, b.Id, 1));
            y += 30;
            return y;
        }

        float TownSection(Session session, SimMatch match, SimTeam td, Rectangle box, float y)
        {
            float x = box.X + 10;
            if (td.Tier < GameRules.MaxTier && td.TierTimeLeft <= 0f)
            {
                GameRules.TierUpgrade(td.Tier + 1, out float f, out float wd, out float g, out float s);
                bool ok = td.Food >= f && td.Wood >= wd && td.Gold >= g;
                if (Btn(new Rectangle(x, y, 200, 42), "Evolvi a " + GameRules.TierName(td.Tier + 1) + "\n" + Ui.Cost(f, wd, g) + " · " + s.ToString("0") + "s", ok, "Sblocca nuove unità ed edifici")) session.Issue(GameCommand.UpgradeTier(Session.PlayerTeam));
                x += 208;
            }
            if (td.Tier >= GameRules.TradeTier)
            {
                string[] res = { "cibo", "legno", "oro" };
                Lbl("Commercio (lotto di " + GameRules.TradeLot.ToString("0") + ")", x, y, 12, Ui.Dim);
                float bx = x;
                for (int from = 0; from < 3; from++)
                    for (int to = 0; to < 3; to++)
                    {
                        if (from == to) continue;
                        bool ok = td.GetRes(from) >= GameRules.TradeLot;
                        int idx = from * 3 + to;
                        var rect = new Rectangle(x + (idx % 3) * 110 - (idx % 3 == 0 && false ? 0 : 0), y + 16 + (idx / 3) * 0, 104, 24);
                        // Sei pulsanti su due righe
                        int slot = (from == 0 ? to - 1 : from == 1 ? (to == 0 ? 2 : 3) : to + 4);
                        rect = new Rectangle(x + (slot % 3) * 108, y + 16 + (slot / 3) * 26, 104, 24);
                        if (Btn(rect, res[from] + "→" + res[to] + " " + match.TradeQuote(Session.PlayerTeam, from, to).ToString("0"), ok, "Scambia un lotto di " + res[from] + " in " + res[to], 12)) session.Issue(GameCommand.Trade(Session.PlayerTeam, from, to));
                    }
                y += 70;
            }
            else y += 46;
            return y;
        }

        float SmithSection(Session session, SimMatch match, SimTeam td, Rectangle box, float y)
        {
            if (td.ResearchLine >= 0)
            {
                Lbl("Ricerca: " + Ui.Cap(GameRules.UpgradeName(td.ResearchLine)) + " " + (td.Upgrade[td.ResearchLine] + 1) + " · " + Pct(1f - td.ResearchLeft / Math.Max(1f, td.ResearchTotal)), box.X + 10, y + 4, 13, Ui.Text);
                return y + 26;
            }
            float x = box.X + 10;
            for (int line = 0; line < GameRules.UpgradeLines; line++)
            {
                int to = td.Upgrade[line] + 1;
                if (to > GameRules.MaxUpgradeLevel) { Lbl(Ui.Cap(GameRules.UpgradeName(line)) + " max", x, y + 12, 12, Ui.Dim); x += 120; continue; }
                GameRules.UpgradeCost(to, out float wd, out float g, out float s);
                bool ok = td.Tier >= to + 1 && td.Wood >= wd && td.Gold >= g;
                if (Btn(new Rectangle(x, y, 116, 42), Ui.Cap(GameRules.UpgradeName(line)) + " " + to + "\n" + (td.Tier < to + 1 ? "tier " + (to + 1) : Ui.Cost(0, wd, g)), ok, "Migliora tutto l'esercito di questa linea", 12)) session.Issue(GameCommand.Research(Session.PlayerTeam, line));
                x += 120;
            }
            return y + 48;
        }

        float TechSection(Session session, SimMatch match, SimTeam td, SimBuilding b, Rectangle box, float y)
        {
            if (!b.Complete && b.Kind != BuildingKind.Municipio) return y;
            int shown = 0;
            float x = box.X + 10;
            bool any = false;
            for (int t = 0; t < GameRules.TechCount; t++)
            {
                var where = GameRules.TechBuilding(t);
                bool here = where == b.Kind || (where == BuildingKind.Granaio && b.Kind == BuildingKind.Municipio);
                if (!here || td.Techs[t]) continue;
                string civ = GameRules.TechCiv(t);
                if (civ != null && civ != td.Civ.Id) continue;
                any = true;
                if (td.TechRunning[t])
                {
                    Lbl(Ui.Cap(GameRules.TechName(t)) + " " + td.TechLeft[t].ToString("0") + "s", x, y + 12, 12, Ui.Text);
                }
                else
                {
                    GameRules.TechCost(t, out float wd, out float g, out float s);
                    int req = GameRules.TechRequires(t);
                    bool ok = td.Tier >= GameRules.TechTier(t) && (req < 0 || td.Techs[req]) && !match.IsResearchingAt(Session.PlayerTeam, where) && td.Wood >= wd && td.Gold >= g;
                    string sub = td.Tier < GameRules.TechTier(t) ? "tier " + GameRules.TechTier(t) : req >= 0 && !td.Techs[req] ? "serve " + Ui.Cap(GameRules.TechName(req)) : Ui.Cost(0, wd, g);
                    if (Btn(new Rectangle(x, y, 150, 42), Fit(Ui.Cap(GameRules.TechName(t)), 140, 12) + "\n" + sub, ok, Ui.Cap(GameRules.TechName(t)) + ": " + GameRules.TechEffect(t), 12)) session.Issue(GameCommand.ResearchTech(Session.PlayerTeam, t));
                }
                x += 154;
                if (++shown % 4 == 0) { x = box.X + 10; y += 46; }
            }
            if (any && shown % 4 != 0) y += 46;
            return y;
        }

        // ───────────── Minimappa ─────────────

        void Minimap(Session session, WorldView view, Controls controls, SimMatch match)
        {
            int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
            float size = Math.Clamp(Math.Min(w, h) * 0.27f, 150f, 230f);
            var r = new Rectangle(w - size - 8, h - size - 8, size, size);
            Ui.Panel(new Rectangle(r.X - 3, r.Y - 3, size + 6, size + 6));
            Raylib.DrawTexturePro(view.TerrainTexture, new Rectangle(0, 0, view.TerrainTexture.Width, view.TerrainTexture.Height), r, Vector2.Zero, 0f, Color.White);
            if (view.FogActive) Raylib.DrawTexturePro(view.FogTexture, new Rectangle(0, 0, view.FogTexture.Width, view.FogTexture.Height), r, Vector2.Zero, 0f, Color.White);
            float half = match.Map.Half, s = size / match.Map.Size;
            Vector2 M(Vec2 p) { return new Vector2(r.X + (p.X + half) * s, r.Y + (p.Y + half) * s); }
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !view.IsBuildingVisible(b)) continue;
                var p = M(b.Pos);
                float d = b.Kind == BuildingKind.Municipio ? 5f : b.Kind == BuildingKind.Castello ? 4f : 2.2f;
                Raylib.DrawRectangleRec(new Rectangle(p.X - d, p.Y - d, d * 2, d * 2), Session.TeamColors[Math.Clamp(b.Team, 0, 1)]);
            }
            foreach (var reg in match.Regiments)
            {
                if (reg.Alive <= 0 || !view.IsRegimentVisible(reg)) continue;
                var p = M(reg.Centroid);
                Raylib.DrawCircleV(p, 2.4f, Color.White);
                Raylib.DrawCircleV(p, 1.8f, Session.TeamColors[Math.Clamp(reg.Team, 0, 1)]);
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
                if (Raylib.IsMouseButtonPressed(MouseButton.Right) && match.Settings.HumanA)
                {
                    var own = controls.OwnSelected(match);
                    if (own.Length > 0) session.Issue(GameCommand.Move(Session.PlayerTeam, own, world));
                }
            }
        }

        // ───────────── Menu, fine partita, aiuto ─────────────

        HudExit MenuPanel(Session session, SimMatch match, int w, int h)
        {
            Raylib.DrawRectangle(0, 0, w, h, new Color(0, 0, 0, 140));
            var r = new Rectangle(w * 0.5f - 160, h * 0.5f - 130, 320, 260);
            Ui.Register(new Rectangle(0, 0, w, h)); // blocca il mouse sul mondo
            Raylib.DrawRectangleRec(r, Ui.PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            Ui.LabelCenter("Pausa", r.X + r.Width * 0.5f, r.Y + 14, 22, Ui.Accent);
            var res = HudExit.None;
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 56, 260, 40), "Riprendi", true, null, 17)) MenuOpen = false;
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 104, 260, 40), "Abbandona la partita", true, null, 17)) { MenuOpen = false; res = HudExit.ToMenu; }
            if (Ui.Button(new Rectangle(r.X + 30, r.Y + 152, 260, 40), "Esci dal gioco", true, null, 17)) res = HudExit.Quit;
            if (!string.IsNullOrEmpty(session.ReplayPath)) Ui.LabelCenter("Replay: " + System.IO.Path.GetFileName(session.ReplayPath), r.X + r.Width * 0.5f, r.Y + 206, 11, Ui.Dim);
            if (Raylib.IsKeyPressed(KeyboardKey.Escape)) MenuOpen = false;
            return res;
        }

        HudExit EndPanel(Session session, SimMatch match, int w, int h)
        {
            Raylib.DrawRectangle(0, 0, w, h, new Color(0, 0, 0, 110));
            Ui.Register(new Rectangle(0, 0, w, h));
            var r = new Rectangle(w * 0.5f - 200, h * 0.5f - 120, 400, 240);
            Raylib.DrawRectangleRec(r, Ui.PanelBg);
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            bool human = match.Settings.HumanA;
            string title = match.Winner < 0 ? "Pareggio" : !human ? (match.Winner == 0 ? "Vince la squadra blu" : "Vince la squadra rossa") : match.Winner == Session.PlayerTeam ? "Vittoria!" : "Sconfitta";
            var col = match.Winner < 0 ? Ui.Text : !human || match.Winner == Session.PlayerTeam ? Ui.Accent : Ui.Bad;
            Ui.LabelCenter(title, r.X + r.Width * 0.5f, r.Y + 18, 30, col);
            Ui.LabelCenter(match.EndReason + " · " + Ui.Clock(match.Time), r.X + r.Width * 0.5f, r.Y + 62, 15, Ui.Text);
            var res = HudExit.None;
            if (Ui.Button(new Rectangle(r.X + 40, r.Y + 110, 320, 40), "Torna al menu", true, null, 17)) res = HudExit.ToMenu;
            if (Ui.Button(new Rectangle(r.X + 40, r.Y + 158, 320, 40), "Esci dal gioco", true, null, 17)) res = HudExit.Quit;
            if (!string.IsNullOrEmpty(session.ReplayPath)) Ui.LabelCenter("Replay salvato: " + System.IO.Path.GetFileName(session.ReplayPath), r.X + r.Width * 0.5f, r.Y + 210, 11, Ui.Dim);
            return res;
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

        void HelpPanel(int w, int h)
        {
            string[] lines =
            {
                "COMANDI", "",
                "Clic sinistro: seleziona reggimento o edificio · trascina: riquadro · doppio clic: tutti della stessa classe",
                "Clic destro: muovi, attacca un reggimento o un edificio nemico · Ctrl+clic destro: pattuglia",
                "Trascina col destro: schiera i reggimenti selezionati in linea di battaglia",
                "Edificio selezionato + clic destro sul terreno: punto di raduno",
                "H tieni · X fermati · M unisci · Spazio: centra la selezione · Ctrl+0…9: gruppo · 0…9: richiama",
                "WASD o frecce: sposta la vista · rotellina: zoom · tasto centrale: trascina · minimappa: clic",
                "P pausa · + / −: velocità · F2: nebbia di guerra · F1: questo aiuto · Esc: annulla / menu",
                "Costruzione: scegli l'edificio a sinistra, poi clic sul terreno (Maiusc: continua) · Canc: demolisci",
                "Addestramento: seleziona un edificio; clic = 1 unità, Maiusc+clic = un reggimento intero",
            };
            float pw = 820, ph = lines.Length * 22 + 30;
            var r = new Rectangle(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            Ui.Panel(r);
            for (int i = 0; i < lines.Length; i++) Ui.Label(lines[i], r.X + 16, r.Y + 14 + i * 22, i == 0 ? 17 : 14, i == 0 ? Ui.Accent : Ui.Text);
        }

        static void DrawTooltip(string text)
        {
            int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
            var m = Ui.Mouse;
            float maxW = 420;
            var words = text.Split(' ');
            var lines = new List<string>();
            string cur = "";
            foreach (var word in words)
            {
                string t = cur == "" ? word : cur + " " + word;
                if (Ui.Measure(t, 13) > maxW && cur != "") { lines.Add(cur); cur = word; } else cur = t;
            }
            if (cur != "") lines.Add(cur);
            float tw = 0;
            foreach (var l in lines) tw = Math.Max(tw, Ui.Measure(l, 13));
            var r = new Rectangle(Math.Min(m.X + 14, w - tw - 20), Math.Max(34, m.Y - lines.Count * 17 - 18), tw + 14, lines.Count * 17 + 10);
            if (r.Y + r.Height > h) r.Y = h - r.Height;
            Raylib.DrawRectangleRec(r, new Color(10, 12, 16, 240));
            Raylib.DrawRectangleLinesEx(r, 1f, Ui.PanelEdge);
            for (int i = 0; i < lines.Count; i++) Ui.Label(lines[i], r.X + 7, r.Y + 5 + i * 17, 13, Ui.Text);
        }
    }
}
