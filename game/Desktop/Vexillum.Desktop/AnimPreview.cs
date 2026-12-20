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
    /// Diagnostica (--anim-preview CARTELLA): riprende da vicino le animazioni delle unità su un prato piano con una griglia
    /// di 2 m (si vede se i piedi scivolano) e salva un PNG per fotogramma a 30 fotogrammi al secondo di tempo finto.
    /// Scene: fanti, cavalli, assedio, lavoratori. Ogni scena: fermo, partenza, marcia (e andature diverse), arresto, combattimento.
    /// </summary>
    public static class AnimPreview
    {
        struct Actor { public UnitClass Cls, Arch; public float Lane, Depth; public uint Id; public bool Worker; }

        // profilo di velocità: (secondo, velocità in m/s, combattimento) a tratti lineari
        static float SpeedAt(float[] prof, float t, out bool fight, out bool dying)
        {
            fight = false; dying = false;
            for (int i = 0; i + 3 < prof.Length; i += 3)
            {
                float t0 = prof[i], t1 = prof[i + 3];
                if (t >= t0 && t < t1)
                {
                    fight = prof[i + 2] > 0.5f;
                    dying = prof[i + 2] > 1.5f;
                    float k = (t - t0) / Math.Max(1e-4f, t1 - t0);
                    return prof[i + 1] + (prof[i + 4] - prof[i + 1]) * k;
                }
            }
            fight = prof[prof.Length - 1] > 0.5f;
            dying = prof[prof.Length - 1] > 1.5f;
            return prof[prof.Length - 2];
        }

        public static int Run(string outDir, string scene, int w, int h)
        {
            Directory.CreateDirectory(outDir);
            var flags = ConfigFlags.Msaa4xHint;
            Raylib.SetConfigFlags(flags);
            Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
            Raylib.InitWindow(w, h, "Vexillum anim");
            Session.TeamColors = new Color[SimSettings.MaxPlayers];
            for (int t = 0; t < Session.TeamColors.Length; t++) Session.TeamColors[t] = Settings.TeamColor(t);
            Models.Init();
            if (scene == "frecce") return Arrows(outDir, w, h);

            var actors = new List<Actor>();
            float[] prof;
            float camDist = 26f, camH = 9f;
            switch (scene)
            {
                case "cavalli":
                    actors.Add(new Actor { Cls = UnitClass.CavalleriaPesante, Arch = UnitClass.CavalleriaPesante, Lane = -5.5f, Id = 3 });
                    actors.Add(new Actor { Cls = UnitClass.ArcieriACavallo, Arch = UnitClass.ArcieriACavallo, Lane = 5.5f, Id = 8 });
                    // fermo, passo, trotto, galoppo, frenata, fermo, carica sul posto
                    prof = new float[] { 0f, 0f, 0, 2.5f, 0f, 0, 3.1f, 2.2f, 0, 4.7f, 2.2f, 0, 5.3f, 4.8f, 0, 7.1f, 4.8f, 0, 7.9f, 9.5f, 0, 10.5f, 9.5f, 0, 11.5f, 0f, 0, 12.5f, 0f, 0, 12.51f, 0f, 1, 15.0f, 0f, 1, 15.01f, 0f, 2, 18.5f, 0f, 2 };
                    camDist = 28f; camH = 7f;
                    break;
                case "assedio":
                    actors.Add(new Actor { Cls = UnitClass.Ariete, Arch = UnitClass.Ariete, Lane = -7f, Id = 5 });
                    actors.Add(new Actor { Cls = UnitClass.Mangano, Arch = UnitClass.Mangano, Lane = 7f, Id = 9 });
                    prof = new float[] { 0f, 0f, 0, 2.5f, 0f, 0, 3.5f, 2.3f, 0, 6.5f, 2.3f, 0, 7.3f, 0f, 0, 8f, 0f, 0, 8.01f, 0f, 1, 12.5f, 0f, 1, 12.51f, 0f, 2, 15.5f, 0f, 2 };
                    camDist = 32f; camH = 9f;
                    break;
                case "lavoratori":
                    actors.Add(new Actor { Worker = true, Lane = -3.5f, Id = 1 });
                    actors.Add(new Actor { Worker = true, Lane = 3.5f, Id = 4 });
                    prof = new float[] { 0f, 0f, 0, 3f, 0f, 0, 3.6f, 5f, 0, 6.5f, 5f, 0, 7.1f, 0f, 0, 8f, 0f, 0, 8.01f, 0f, 1, 11f, 0f, 1, 11.01f, 0f, 2, 14f, 0f, 2 };
                    camDist = 20f; camH = 5f;
                    break;
                case "reparto":
                {
                    // un reparto come nel gioco, visto dall'alto: chi sta fermo, chi marcia, chi combatte, chi cade
                    var mix = new[] { UnitClass.FanteriaLeggera, UnitClass.FanteriaPesante, UnitClass.Picchieri, UnitClass.Arcieri };
                    uint idn = 40;
                    for (int rr = 0; rr < 3; rr++)
                        for (int cc = 0; cc < 5; cc++)
                        {
                            var cl = mix[(rr * 5 + cc) % 4];
                            actors.Add(new Actor { Cls = cl, Arch = cl, Lane = (2 - cc) * 6.5f + (rr % 2) * 1.6f, Depth = (rr - 1) * 7f, Id = idn });
                            idn += 3;
                        }
                    prof = new float[] { 0f, 0f, 0, 4f, 0f, 0, 4.8f, 3.0f, 0, 8.5f, 3.0f, 0, 9.2f, 0f, 0, 9.8f, 0f, 0, 9.81f, 0f, 1, 13f, 0f, 1, 13.01f, 0f, 2, 16f, 0f, 2 };
                    camDist = 38f; camH = 40f;
                    break;
                }
                default:
                    actors.Add(new Actor { Cls = UnitClass.FanteriaPesante, Arch = UnitClass.FanteriaPesante, Lane = -7f, Id = 2 });
                    actors.Add(new Actor { Cls = UnitClass.Picchieri, Arch = UnitClass.Picchieri, Lane = 0f, Id = 7 });
                    actors.Add(new Actor { Cls = UnitClass.Arcieri, Arch = UnitClass.Arcieri, Lane = 7f, Id = 11 });
                    // fermo, passo, corsa (carica), passo, arresto, fermo, combattimento
                    prof = new float[] { 0f, 0f, 0, 3f, 0f, 0, 3.6f, 3.0f, 0, 6.0f, 3.0f, 0, 6.6f, 5.2f, 0, 8.4f, 5.2f, 0, 9.0f, 3.0f, 0, 10.0f, 3.0f, 0, 10.7f, 0f, 0, 11.5f, 0f, 0, 11.51f, 0f, 1, 14.5f, 0f, 1, 14.51f, 0f, 2, 18f, 0f, 2 };
                    camDist = 30f; camH = 7f;
                    break;
            }
            float total = prof[prof.Length - 3];
            const float fps = 30f, dt = 1f / fps;
            var regs = new List<SimRegiment>();
            foreach (var a in actors) regs.Add(new SimRegiment { Class = a.Cls, Archetype = a.Arch, Team = 0 });

            // prato con griglia di 2 m: si vede se i piedi scivolano
            var gb = new MeshBuilder();
            for (int i = -20; i < 80; i++)
                for (int j = -9; j < 9; j++)
                {
                    bool dark = ((i + j) & 1) == 0;
                    gb.Box(i * 2f + 1f, -0.05f, j * 2f + 1f, 2f, 0.05f, 2f, dark ? new Color(96, 128, 70, 255) : new Color(108, 140, 78, 255));
                }
            var ground = gb.Build();

            float x = 0f, cam = 0f, deathStart = -1f;
            int frame = 0;
            float camX = 0f;
            for (float t = 0f; t < total; t += dt)
            {
                float v = SpeedAt(prof, t, out bool fight, out bool dying);
                if (dying && deathStart < 0f) deathStart = t;
                x += v * dt;
                foreach (var r in regs) r.Mode = fight ? RegimentMode.Combattimento : RegimentMode.Marcia;
                // la telecamera segue con un po' di ritardo
                cam += (x - cam) * (1f - MathF.Exp(-dt * 2.5f));
                camX = cam + 2f;
                var camera = new Camera3D(new Vector3(camX, camH, -camDist), new Vector3(camX, scene == "reparto" ? 0f : camH * 0.3f, 0f), Vector3.UnitY, 40f, CameraProjection.Perspective);
                for (int pass = 0; pass < 2; pass++)
                {
                    Raylib.BeginDrawing();
                    Raylib.ClearBackground(new Color(150, 180, 210, 255));
                    Models.CastShadows = true;
                    Models.RenderShadows(new Vector3(camX, 0f, 0f), 40f, camera.Position);
                    Raylib.BeginMode3D(camera);
                    Models.Draw(ground, Matrix4x4.Identity, Color.White);
                    for (int k = 0; k < actors.Count; k++)
                    {
                        var a = actors[k];
                        // yaw = π/2: il modello guarda +X
                        // alla fine cadono uno alla volta (prima, semplicemente sparivano)
                        float dieAt = deathStart < 0f ? 1e9f : deathStart + 0.5f + (scene == "reparto" ? (k * 7 % 15) * 0.18f : k * 0.7f);
                        if (t >= dieAt) { WorldView.PreviewDeath(regs[k], a.Id, a.Worker, x + a.Lane, a.Depth, MathF.PI * 0.5f, t - dieAt, t); continue; }
                        if (a.Worker) WorldView.PreviewWorker(a.Id, x + a.Lane, a.Depth, MathF.PI * 0.5f, v, fight, t, pass == 1 ? dt : 0f);
                        else WorldView.PreviewSoldier(regs[k], a.Id, x + a.Lane, a.Depth, MathF.PI * 0.5f, v, t, pass == 1 ? dt : 0f);
                    }
                    Raylib.EndMode3D();
                    Raylib.DrawText(string.Format(CultureInfo.InvariantCulture, "{0:0.0} s   {1:0.0} m/s{2}", t, v, dying ? "   caduti" : fight ? "   combattimento" : ""), 12, 10, 20, Color.Black);
                    Raylib.EndDrawing();
                }
                var img = Raylib.LoadImageFromScreen();
                Raylib.ExportImage(img, Path.Combine(outDir, string.Format("f{0:0000}.png", frame++)));
                Raylib.UnloadImage(img);
            }
            Raylib.CloseWindow();
            return 0;
        }

        /// <summary>
        /// Frecce in volo su un arco (gittata 60 m, culmine 11 m): in alto la vecchia asticella, in basso la freccia nuova,
        /// alla scala e con l'orientamento usati in partita. Due inquadrature: di lato e dall'alto come la telecamera di gioco.
        /// </summary>
        static int Arrows(string outDir, int w, int h)
        {
            var ob = new MeshBuilder(); ob.Box(0, 0, 0, 0.18f, 0.18f, 5.5f, new Color(236, 230, 205, 255)); var old = ob.Build();
            var gb = new MeshBuilder();
            for (int i = -10; i < 50; i++)
                for (int j = -10; j < 10; j++)
                    gb.Box(i * 2f + 1f, -0.05f, j * 2f + 1f, 2f, 0.05f, 2f, ((i + j) & 1) == 0 ? new Color(96, 128, 70, 255) : new Color(108, 140, 78, 255));
            var ground = gb.Build();
            var cams = new[]
            {
                new Camera3D(new Vector3(30f, 9f, -34f), new Vector3(30f, 6f, 0f), Vector3.UnitY, 40f, CameraProjection.Perspective),
                new Camera3D(new Vector3(30f, 55f, -38f), new Vector3(30f, 0f, 0f), Vector3.UnitY, 40f, CameraProjection.Perspective),
            };
            for (int c = 0; c < cams.Length; c++)
            {
                Raylib.BeginDrawing();
                Raylib.ClearBackground(new Color(150, 180, 210, 255));
                Models.CastShadows = true;
                Models.RenderShadows(new Vector3(30f, 0f, 0f), 50f, cams[c].Position);
                Raylib.BeginMode3D(cams[c]);
                Models.Draw(ground, Matrix4x4.Identity, Color.White);
                for (int row = 0; row < 2; row++)
                    for (int k = 0; k < 5; k++)
                    {
                        float x = 6f + k * 12f, T = 60f, apex = 11f;
                        float y = 1.5f + 4f * apex * (x / T) * (1f - x / T);
                        float dy = 4f * apex / T * (1f - 2f * x / T);
                        float pitch = MathF.Atan(dy), yaw = MathF.PI * 0.5f;
                        float z = row == 0 ? 5f : -5f;
                        var m = Matrix4x4.CreateScale(row == 0 ? 1.6f : 1.7f) * Matrix4x4.CreateRotationX(-pitch) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(x, y, z);
                        Models.Draw(row == 0 ? old : Models.ArrowMesh, m, Color.White);
                    }
                Raylib.EndMode3D();
                Raylib.DrawText("in alto: prima  -  in basso: dopo", 12, 10, 20, Color.Black);
                Raylib.EndDrawing();
                var img = Raylib.LoadImageFromScreen();
                Raylib.ExportImage(img, Path.Combine(outDir, c == 0 ? "frecce_lato.png" : "frecce_alto.png"));
                Raylib.UnloadImage(img);
            }
            Raylib.CloseWindow();
            return 0;
        }
    }
}
