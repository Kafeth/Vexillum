using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    /// <summary>
    /// Vexillum per desktop: stesso simulatore del gioco Unity (cartella Core), grafica con Raylib.
    /// Opzioni per prove senza finestra visibile: --map --civ --enemy --ai --seed --battle --spectate --no-replay
    /// --shot FILE (istantanea) --shot-time S (secondi di partita) --speed N --size LxA --demo (azioni di prova).
    /// </summary>
    public static class Program
    {
        enum State { Menu, Online, Match }

        /// <summary>Nel browser il ciclo lo guida la pagina (requestAnimationFrame): un fotogramma per chiamata, false = fine.</summary>
        public static Func<bool> WebFrame;
        public static bool IsWeb { get { return OperatingSystem.IsBrowser(); } }

        static string Arg(string[] a, string name, string def)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }
        static bool Flag(string[] a, string name) { return Array.IndexOf(a, name) >= 0; }

        public static int Main(string[] args)
        {
            try { return Run(args); }
            catch (Exception e)
            {
                // Applicazione senza console (Windows): gli errori finiscono in un file
                try
                {
                    string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vexillum");
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "errore.txt"), DateTime.Now + "\n" + e);
                }
                catch (Exception) { }
                Console.Error.WriteLine(e);
                return 1;
            }
        }

        static int Run(string[] args)
        {
            if (Flag(args, "--upnptest")) return Net.Upnp.SelfTest();
            if (Flag(args, "--nettest")) return Net.NetTest.Run(int.Parse(Arg(args, "--steps", "1200"), CultureInfo.InvariantCulture), Flag(args, "--desync"), false, int.Parse(Arg(args, "--per", "1"), CultureInfo.InvariantCulture), Flag(args, "--ally"));
            string animDir = Arg(args, "--anim-preview", null);
            if (animDir != null) return AnimPreview.Run(animDir, Arg(args, "--scene", "fanti"), 960, 540);
            string shot = Arg(args, "--shot", null);
            bool test = shot != null || Flag(args, "--no-settings");
            if (!test) Settings.Load();
            int width = Settings.WindowW, height = Settings.WindowH;
            string size = Arg(args, "--size", null);
            if (size != null) { var p = size.Split('x'); width = int.Parse(p[0]); height = int.Parse(p[1]); }
            Session.TeamColors = new Color[Vexillum.Core.Sim.SimSettings.MaxPlayers];
            for (int t = 0; t < Session.TeamColors.Length; t++) Session.TeamColors[t] = Settings.TeamColor(t);

            Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
            var flags = ConfigFlags.ResizableWindow;
            if (Settings.Msaa) flags |= ConfigFlags.Msaa4xHint;
            if (Settings.VSync) flags |= ConfigFlags.VSyncHint;
            Raylib.SetConfigFlags(flags);
            Raylib.InitWindow(width, height, "Vexillum");
            Raylib.SetWindowMinSize(960, 600);
            Raylib.SetTargetFPS(IsWeb ? 0 : Settings.FpsLimit);
            Raylib.SetExitKey(KeyboardKey.Null);
            if (!test && size == null && Settings.WindowMode != 0 && !IsWeb) Settings.ApplyWindow();
            if (!test && !Flag(args, "--mute")) Audio.Init();
            Ui.LoadFont();
            Models.Init();
            Icons.Init();

            var session = new Session();
            var view = new WorldView();
            var controls = new Controls();
            var hud = new Hud();
            var menu = new Menu();
            var online = new OnlineMenu();
            var options = new OptionsMenu();
            var state = State.Menu;
            bool quit = false;
            controls.OpenMenu = () => { hud.MenuOpen = true; hud.JustOpened = true; };
            session.IsOnScreen = p => view.OnScreen(p);

            void StartMatch(MatchConfig cfg)
            {
                if (IsWeb) cfg.RecordReplay = false;
                session.Start(cfg);
                view.Attach(session.Match);
                controls.Reset();
                hud.MenuOpen = false;
                var td = session.Match.Teams[Session.PlayerTeam];
                if (cfg.HumanPlays && td.Municipio != null) controls.SelectBuilding(td.Municipio.Id);
                else view.CenterOn(session.Match.Teams[0].CapitalPos * 0.0f);
                state = State.Match;
            }
            void EndMatch()
            {
                session.End();
                view.Attach(null);
                controls.Reset();
                state = State.Menu;
            }

            // Avvio diretto da riga di comando (prove e spettatore)
            // --menu: l'istantanea (--shot) è del menu iniziale, non di una partita
            bool menuShot = Flag(args, "--menu");
            bool direct = !menuShot && (Flag(args, "--spectate") || Flag(args, "--play") || shot != null || Flag(args, "--host") || Arg(args, "--join", null) != null);
            var cfgArgs = menu.Config;
            var civs = Arg(args, "--civ", null); if (civs != null) cfgArgs.PlayerCiv = civs;
            var enemy = Arg(args, "--enemy", null); if (enemy != null) cfgArgs.EnemyCiv = enemy;
            var map = Arg(args, "--map", null); if (map != null) cfgArgs.MapId = map;
            var ai = Arg(args, "--ai", null); if (ai != null) cfgArgs.EnemyLevel = (AiLevel)Enum.Parse(typeof(AiLevel), ai, true);
            cfgArgs.Seed = int.Parse(Arg(args, "--seed", "1"), CultureInfo.InvariantCulture);
            cfgArgs.BattleMode = Flag(args, "--battle");
            if (Flag(args, "--no-replay") || shot != null) cfgArgs.RecordReplay = false;
            cfgArgs.HumanPlays = !Flag(args, "--spectate");
            if (Arg(args, "--per", null) != null)
            {
                cfgArgs.PerSide = Math.Clamp(int.Parse(Arg(args, "--per", "1"), CultureInfo.InvariantCulture), 1, 4);
                for (int p = 0; p < cfgArgs.Levels.Length; p++) cfgArgs.Levels[p] = cfgArgs.EnemyLevel;
            }
            if (Flag(args, "--tutorial")) { cfgArgs.Tutorial = true; cfgArgs.PerSide = 1; cfgArgs.EnemyLevel = AiLevel.Facile; }
            string joinLink = Arg(args, "--join", null);
            bool hostDirect = Flag(args, "--host");
            if (hostDirect) { online.AutoHost(cfgArgs.MapId, cfgArgs.PlayerCiv, cfgArgs.BattleMode, cfgArgs.Seed, !Flag(args, "--no-tunnel")); state = State.Online; }
            if (joinLink != null) { online.AutoJoin(joinLink, cfgArgs.PlayerCiv); state = State.Online; }
            string netShot = Arg(args, "--net-shot", null);
            double netShotTime = double.Parse(Arg(args, "--net-shot-time", "20"), CultureInfo.InvariantCulture);
            int netShotFrames = 0;
            if (direct) menu.SetFrom(cfgArgs);
            if (direct && !hostDirect && joinLink == null) { StartMatch(cfgArgs); }
            if (Flag(args, "--walls-demo") && session.Match != null)
            {
                // Prova grafica: tre file di muro (palizzata, pietra, mura merlate) davanti al Municipio
                var m = session.Match; var cap = m.Teams[Session.PlayerTeam].CapitalPos;
                for (int lv = 1; lv <= 3; lv++)
                    for (int k = 0; k < 8; k++)
                    {
                        var wb = m.AddBuildingForTest(Session.PlayerTeam, BuildingKind.Muro, new Vec2(cap.X + 45f + lv * 14f, cap.Y - 20f + k * 5f));
                        wb.Level = lv; wb.MaxHp = m.BuildingMaxHpFor(wb); wb.Hp = wb.MaxHp;
                    }
                view.CenterOn(new Vec2(cap.X + 70f, cap.Y));
            }
            if (Arg(args, "--speed", null) != null) session.Speed = float.Parse(Arg(args, "--speed", "1"), CultureInfo.InvariantCulture);

            int shotFrames = 0;
            bool iconSheet = false;
            double shotTime = double.Parse(Arg(args, "--shot-time", "0"), CultureInfo.InvariantCulture);
            var demo = Flag(args, "--demo") ? new Demo(session, controls, view, hud) : null;
            if (shot != null && session.Match != null)
            {
                // Simula senza disegnare fino al momento richiesto
                float savedSpeed = session.Speed; session.Speed = 8f;
                while (session.Match.Time < shotTime && !session.Match.Over) { demo?.Tick(); session.Update(0.25f); }
                session.Speed = savedSpeed;
                if (demo != null) demo.Present();
                string zoomArg = Arg(args, "--zoom", null);
                if (zoomArg != null) view.Zoom = float.Parse(zoomArg, CultureInfo.InvariantCulture);
                string centerArg = Arg(args, "--center", null);
                if (centerArg == "arrows")
                {
                    // Prima freccia in volo (prove della grafica dei proiettili)
                    for (int pi = 0; pi < session.Match.ProjectileCount; pi++)
                        if (session.Match.GetProjectile(pi, out float ax, out _, out float az, out _, out _, out _, out bool hv) && !hv) { view.CenterOn(new Vec2(ax, az)); break; }
                }
                else if (centerArg == "battle")
                {
                    // Primo reggimento in combattimento
                    foreach (var r in session.Match.Regiments) if (r.Alive > 0 && r.Mode == RegimentMode.Combattimento) { view.CenterOn(r.Centroid); break; }
                }
                else if (centerArg != null) { var cc = centerArg.Split(','); view.CenterOn(new Vec2(float.Parse(cc[0], CultureInfo.InvariantCulture), float.Parse(cc[1], CultureInfo.InvariantCulture))); }
                string yawArg = Arg(args, "--yaw", null);
                if (yawArg != null) view.Yaw = float.Parse(yawArg, CultureInfo.InvariantCulture);
                string pitchArg = Arg(args, "--pitch", null);
                if (pitchArg != null) view.Pitch = float.Parse(pitchArg, CultureInfo.InvariantCulture);
                view.Gallery = Flag(args, "--gallery");
                iconSheet = Flag(args, "--icons");
                string pageArg = Arg(args, "--page", null);
                if (pageArg != null)
                {
                    // Istantanea del pannello comandi: un lavoratore selezionato, risorse e tier al massimo
                    var td = session.Match.Teams[Session.PlayerTeam];
                    td.Wood = td.Gold = td.Food = 99999f; td.Tier = 3;
                    controls.ClearSelection();
                    var m = session.Match;
                    if (pageArg == "army")
                    {
                        // Due reggimenti di fanteria accanto al Municipio, selezionati (comandi del reggimento)
                        var at = td.CapitalPos + new Vec2(60f, 0f);
                        var r1 = m.SpawnRegiment(Session.PlayerTeam, UnitClass.FanteriaPesante, at, new Vec2(1f, 0f));
                        var r2 = m.SpawnRegiment(Session.PlayerTeam, UnitClass.FanteriaPesante, at + new Vec2(0f, 30f), new Vec2(1f, 0f));
                        controls.Selected.Add(r1.Id); controls.Selected.Add(r2.Id);
                        view.CenterOn(at);
                    }
                    else if (pageArg.StartsWith("bld:"))
                    {
                        // Un edificio di produzione finito, con qualche unità in coda (pannello addestramento)
                        var kind = (BuildingKind)Enum.Parse(typeof(BuildingKind), pageArg.Substring(4));
                        var bb = kind == BuildingKind.Municipio ? null : m.AddBuildingForTest(Session.PlayerTeam, kind, td.CapitalPos + new Vec2(55f, 0f));
                        if (bb == null) foreach (var o in m.Buildings) if (o.Team == Session.PlayerTeam && o.Kind == kind) { bb = o; break; }
                        controls.SelectedBuilding = bb.Id;
                        if (kind == BuildingKind.Caserma)
                            foreach (var uc in new[] { UnitClass.FanteriaPesante, UnitClass.FanteriaPesante, UnitClass.Picchieri, UnitClass.FanteriaLeggera })
                                session.Issue(GameCommand.Train(Session.PlayerTeam, bb.Id, uc, 1));
                        view.CenterOn(bb.Pos);
                    }
                    else if (pageArg == "auto")
                    {
                        // Caserma con la produzione automatica a sequenza (2 fanti leggeri, 1 pesante) e un cantiere che aspetta il legno
                        var cp = td.CapitalPos;
                        var cz = session.Match.AddBuildingForTest(Session.PlayerTeam, BuildingKind.Caserma, cp + new Vec2(cp.X < 0f ? 30f : -30f, -50f));
                        session.Match.Apply(GameCommand.AutoStart(Session.PlayerTeam, cz.Id));
                        session.Match.Apply(GameCommand.AutoAdd(Session.PlayerTeam, cz.Id, (int)UnitClass.FanteriaLeggera));
                        session.Match.Apply(GameCommand.AutoAdd(Session.PlayerTeam, cz.Id, (int)UnitClass.FanteriaLeggera));
                        session.Match.Apply(GameCommand.AutoAdd(Session.PlayerTeam, cz.Id, (int)UnitClass.FanteriaPesante));
                        for (int k = 0; k < 30; k++) session.Match.Step();
                        controls.SelectedBuilding = cz.Id;
                        view.CenterOn(cz.Pos);
                    }
                    else
                    {
                        foreach (var wk in m.Workers) if (wk.Team == Session.PlayerTeam && !wk.Dead) { controls.SelectedWorkers.Add(wk.Id); break; }
                        if (pageArg != "worker") hud.ShotPage = pageArg;
                    }
                }
                view.ClampCamera();
            }

            // Prove: --mouse X,Y tiene il puntatore lì (suggerimenti nelle istantanee), --help apre l'aiuto F1
            string mouseArg = Arg(args, "--mouse", null);
            if (Flag(args, "--help")) controls.ShowHelp = true;
            if (menuShot) { if (Arg(args, "--per", null) != null) menu.Config.PerSide = cfgArgs.PerSide; menu.SetFrom(cfgArgs); }

            bool Frame()
            {
                if (mouseArg != null) { var mm = mouseArg.Split(','); Raylib.SetMousePosition(int.Parse(mm[0]), int.Parse(mm[1])); }
                if (Settings.Pressed(KeyAction.ShowFps) && !OptionsMenu.Open) { Settings.ShowFps = !Settings.ShowFps; Settings.Save(); }
                float dt = Raylib.GetFrameTime();
                Ui.BeginFrame();
                // Con le opzioni aperte, quello che sta sotto non riceve il mouse
                var realMouse = Ui.Mouse;
                bool realPressed = Ui.LeftPressed;
                if (OptionsMenu.Open) { Ui.Mouse = new System.Numerics.Vector2(-9999, -9999); Ui.LeftPressed = false; }
                bool inBattle = false;
                if (state == State.Match && session.Match != null)
                    foreach (var rg in session.Match.Regiments) if (rg.Alive > 0 && rg.Mode == RegimentMode.Combattimento) { inBattle = true; break; }
                Audio.Update(inBattle);
                Raylib.BeginDrawing();
                if (state == State.Menu)
                {
                    Ui.BeginScaled();
                    var r = menu.Draw();
                    Ui.EndScaled();
                    if (r == MenuResult.Play || r == MenuResult.Spectate || r == MenuResult.Tutorial) StartMatch(menu.Config);
                    else if (r == MenuResult.Online) { online.Reset(); state = State.Online; }
                    else if (r == MenuResult.Options) OptionsMenu.Open = true;
                    else if (r == MenuResult.Quit) quit = true;
                }
                else if (state == State.Online)
                {
                    Ui.BeginScaled();
                    var r = online.Draw();
                    Ui.EndScaled();
                    if (r == OnlineResult.Back) state = State.Menu;
                    else if (r == OnlineResult.Start)
                    {
                        var cfg = new MatchConfig { Net = online.Result, HumanPlays = true, RecordReplay = true };
                        online.Result = null;
                        StartMatch(cfg);
                    }
                }
                else
                {
                    if (!session.Blocked && !OptionsMenu.Open) controls.Update(session, view, dt);
                    else view.ClampCamera();
                    demo?.Tick();
                    session.Update(dt);
                    view.Draw(session, controls);
                    Ui.BeginScaled();
                    var exit = hud.Draw(session, view, controls);
                    if (iconSheet) Icons.Sheet(200, 60);
                    Ui.EndScaled();
                    if (hud.OptionsRequested) { hud.OptionsRequested = false; OptionsMenu.Open = true; }
                    if (exit == HudExit.ToMenu) EndMatch();
                    else if (exit == HudExit.Quit) { if (IsWeb) EndMatch(); else quit = true; }
                }
                if (OptionsMenu.Open)
                {
                    Ui.Mouse = realMouse; Ui.LeftPressed = realPressed;
                    Ui.BeginScaled();
                    if (options.Draw()) OptionsMenu.Open = false;
                    if (Ui.Tooltip != null && Settings.Tooltips) Ui.Label(Ui.Tooltip.Split('\n')[0], Ui.Mouse.X + 14, Ui.Mouse.Y + 16, 13, Ui.Dim);
                    Ui.EndScaled();
                }
                if (Settings.ShowFps) Ui.Label(Raylib.GetFPS() + " fps", Raylib.GetScreenWidth() - 70, Raylib.GetScreenHeight() - 24, 13, Ui.Dim);
                Raylib.EndDrawing();
                if (Settings.Pressed(KeyAction.Screenshot))
                {
                    string dir = Environment.GetEnvironmentVariable("VEXILLUM_SHOTS");
                    if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Vexillum");
                    try
                    {
                        Directory.CreateDirectory(dir);
                        string file = Path.Combine(dir, "vexillum-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png");
                        var img = Raylib.LoadImageFromScreen(); Raylib.ExportImage(img, file); Raylib.UnloadImage(img);
                        if (session.Match != null) session.Notify("Istantanea salvata: " + file, true);
                    }
                    catch (Exception) { }
                }

                if (netShot != null && state == State.Match && session.Match != null && session.Match.Time >= netShotTime && ++netShotFrames == 3)
                {
                    var img = Raylib.LoadImageFromScreen(); Raylib.ExportImage(img, netShot); Raylib.UnloadImage(img);
                    Console.Error.WriteLine("NETSHOT team " + Session.PlayerTeam + " passo " + session.Match.StepCount + " hash " + session.Match.StateHash().ToString("x16") + " stato " + session.Lock?.Status);
                    quit = true;
                }
                if (shot != null && (state == State.Match || menuShot && state == State.Menu) && ++shotFrames == 3)
                {
                    { var img = Raylib.LoadImageFromScreen(); Raylib.ExportImage(img, shot); Raylib.UnloadImage(img); }
                    quit = true;
                }
                return !quit;
            }

            if (IsWeb) { WebFrame = Frame; return 0; }
            while (!Raylib.WindowShouldClose() && !quit) Frame();
            session.CloseReplay();
            if (!test) Settings.Save();
            Audio.Close();
            Raylib.CloseWindow();
            return 0;
        }
    }
}
