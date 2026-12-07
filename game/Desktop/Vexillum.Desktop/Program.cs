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
            if (Flag(args, "--nettest")) return Net.NetTest.Run(int.Parse(Arg(args, "--steps", "1200"), CultureInfo.InvariantCulture), Flag(args, "--desync"));
            int width = 1280, height = 720;
            string size = Arg(args, "--size", null);
            if (size != null) { var p = size.Split('x'); width = int.Parse(p[0]); height = int.Parse(p[1]); }
            string shot = Arg(args, "--shot", null);

            Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
            Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.Msaa4xHint | ConfigFlags.VSyncHint);
            Raylib.InitWindow(width, height, "Vexillum");
            Raylib.SetWindowMinSize(960, 600);
            Raylib.SetTargetFPS(120);
            Raylib.SetExitKey(KeyboardKey.Null);
            Settings.Load();
            Ui.LoadFont();
            Models.Init();
            Icons.Init();

            var session = new Session();
            var view = new WorldView();
            var controls = new Controls();
            var hud = new Hud();
            var menu = new Menu();
            var online = new OnlineMenu();
            var state = State.Menu;
            bool quit = false;
            controls.OpenMenu = () => hud.MenuOpen = true;

            void StartMatch(MatchConfig cfg)
            {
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
            bool direct = Flag(args, "--spectate") || Flag(args, "--play") || shot != null || Flag(args, "--host") || Arg(args, "--join", null) != null;
            var cfgArgs = menu.Config;
            var civs = Arg(args, "--civ", null); if (civs != null) cfgArgs.PlayerCiv = civs;
            var enemy = Arg(args, "--enemy", null); if (enemy != null) cfgArgs.EnemyCiv = enemy;
            var map = Arg(args, "--map", null); if (map != null) cfgArgs.MapId = map;
            var ai = Arg(args, "--ai", null); if (ai != null) cfgArgs.EnemyLevel = (AiLevel)Enum.Parse(typeof(AiLevel), ai, true);
            cfgArgs.Seed = int.Parse(Arg(args, "--seed", "1"), CultureInfo.InvariantCulture);
            cfgArgs.BattleMode = Flag(args, "--battle");
            if (Flag(args, "--no-replay") || shot != null) cfgArgs.RecordReplay = false;
            cfgArgs.HumanPlays = !Flag(args, "--spectate");
            string joinLink = Arg(args, "--join", null);
            bool hostDirect = Flag(args, "--host");
            if (hostDirect) { online.AutoHost(cfgArgs.MapId, cfgArgs.PlayerCiv, cfgArgs.BattleMode, cfgArgs.Seed, !Flag(args, "--no-tunnel")); state = State.Online; }
            if (joinLink != null) { online.AutoJoin(joinLink, cfgArgs.PlayerCiv); state = State.Online; }
            string netShot = Arg(args, "--net-shot", null);
            double netShotTime = double.Parse(Arg(args, "--net-shot-time", "20"), CultureInfo.InvariantCulture);
            int netShotFrames = 0;
            if (direct) menu.SetFrom(cfgArgs);
            if (direct && !hostDirect && joinLink == null) { StartMatch(cfgArgs); }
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
                if (centerArg == "battle")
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
                view.ClampCamera();
            }

            bool showFps = false;
            while (!Raylib.WindowShouldClose() && !quit)
            {
                if (Raylib.IsKeyPressed(KeyboardKey.F3)) showFps = !showFps;
                float dt = Raylib.GetFrameTime();
                Ui.BeginFrame();
                Raylib.BeginDrawing();
                if (state == State.Menu)
                {
                    Ui.BeginScaled();
                    var r = menu.Draw();
                    Ui.EndScaled();
                    if (r == MenuResult.Play || r == MenuResult.Spectate) StartMatch(menu.Config);
                    else if (r == MenuResult.Online) { online.Reset(); state = State.Online; }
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
                    if (!session.Blocked) controls.Update(session, view, dt);
                    else view.ClampCamera();
                    demo?.Tick();
                    session.Update(dt);
                    view.Draw(session, controls);
                    Ui.BeginScaled();
                    var exit = hud.Draw(session, view, controls);
                    if (iconSheet) Icons.Sheet(200, 60);
                    Ui.EndScaled();
                    if (exit == HudExit.ToMenu) EndMatch();
                    else if (exit == HudExit.Quit) quit = true;
                }
                if (showFps) Ui.Label(Raylib.GetFPS() + " fps", Raylib.GetScreenWidth() - 70, Raylib.GetScreenHeight() - 24, 13, Ui.Dim);
                Raylib.EndDrawing();
                if (Raylib.IsKeyPressed(KeyboardKey.F12))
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
                if (shot != null && state == State.Match && ++shotFrames == 3)
                {
                    { var img = Raylib.LoadImageFromScreen(); Raylib.ExportImage(img, shot); Raylib.UnloadImage(img); }
                    quit = true;
                }
            }
            session.CloseReplay();
            Raylib.CloseWindow();
            return 0;
        }
    }
}
