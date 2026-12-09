using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    /// <summary>
    /// Vista 3D della partita: telecamera prospettica orbitante, rilievo come mesh, nebbia di guerra sui vertici,
    /// soldati interpolati tra un passo e l'altro, edifici e macchine d'assedio modellati, proiettili, selezione e anteprima.
    /// Le unità nemiche si vedono solo dove la squadra del giocatore vede; gli edifici nemici una volta scoperti.
    /// </summary>
    public sealed unsafe class WorldView
    {
        // Telecamera: punto guardato a terra (x, z), Zoom = pixel per metro al punto guardato, rotazione e inclinazione
        public Vector2 Center;
        public float Zoom = 3f;
        public float Yaw;
        public float Pitch = 0.92f;      // rad sull'orizzonte (~53°)
        public bool FogOff;
        /// <summary>Diagnostica (--gallery): mostra tutti i modelli in fila al centro della mappa.</summary>
        public bool Gallery;

        /// <summary>Anteprima di costruzione impostata dai comandi (-1 = nessuna).</summary>
        public int GhostKind = -1;
        public Vec2 GhostPos;
        public bool GhostValid;

        const float FovDeg = 45f;
        static readonly float TanHalfFov = MathF.Tan(FovDeg * 0.5f * MathF.PI / 180f);
        const float MaxZoom = 9f;

        SimMatch _match;
        Texture2D _terrainTex, _fog;
        Mesh _terrainMesh, _waterMesh;
        bool _hasMesh;
        int _fogN;
        Color[] _fogPixels;
        Color[] _vertBase;          // colore del terreno per vertice, senza nebbia
        byte[] _vertColors;         // buffer colori inviato alla GPU
        double _fogTime = -1;
        readonly HashSet<ushort> _visibleEnemies = new HashSet<ushort>();
        readonly HashSet<ushort> _visibleWorkers = new HashSet<ushort>();
        double _nextClash;

        // Posizioni dei soldati al passo precedente e corrente, ordinate per id (come nel simulatore) per interpolare
        uint[] _prevId = new uint[0], _curId = new uint[0];
        float[] _prevX = new float[0], _prevZ = new float[0], _curX = new float[0], _curZ = new float[0];
        int _prevN, _curN;
        long _lastStep = -1;

        // Telecamera calcolata
        Camera3D _cam;
        float _camCenterX = float.NaN, _camCenterZ, _camZoom, _camYaw, _camPitch;
        int _camW, _camH;

        public Texture2D TerrainTexture { get { return _terrainTex; } }
        public Texture2D FogTexture { get { return _fog; } }
        public SimMatch Match { get { return _match; } }

        // ───────────── Telecamera ─────────────

        void EnsureCamera()
        {
            int w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
            if (_camCenterX == Center.X && _camCenterZ == Center.Y && _camZoom == Zoom && _camYaw == Yaw && _camPitch == Pitch && _camW == w && _camH == h) return;
            _camCenterX = Center.X; _camCenterZ = Center.Y; _camZoom = Zoom; _camYaw = Yaw; _camPitch = Pitch; _camW = w; _camH = h;
            float ty = _match != null ? _match.Map.HeightAt(Center.X, Center.Y) : 0f;
            float dist = h / (2f * Math.Max(0.05f, Zoom) * TanHalfFov);
            float cp = MathF.Cos(Pitch), sp = MathF.Sin(Pitch);
            var target = new Vector3(Center.X, ty, Center.Y);
            var pos = target + new Vector3(MathF.Sin(Yaw) * cp, sp, MathF.Cos(Yaw) * cp) * dist;
            _cam = new Camera3D(pos, target, new Vector3(0f, 1f, 0f), FovDeg, CameraProjection.Perspective);
        }

        public Camera3D Camera { get { EnsureCamera(); return _cam; } }

        /// <summary>Direzione "avanti" sul piano per lo scorrimento (x, z) e direzione "destra".</summary>
        public Vector2 Forward { get { return new Vector2(-MathF.Sin(Yaw), -MathF.Cos(Yaw)); } }
        public Vector2 Right { get { return new Vector2(MathF.Cos(Yaw), -MathF.Sin(Yaw)); } }

        /// <summary>Punto a terra (con altezza del rilievo) proiettato sullo schermo.</summary>
        public Vector2 ToScreen(float x, float z)
        {
            EnsureCamera();
            float y = _match != null ? _match.Map.HeightAt(x, z) : 0f;
            return Raylib.GetWorldToScreen(new Vector3(x, y, z), _cam);
        }

        public Vector2 ToScreen(Vec2 p) { return ToScreen(p.X, p.Y); }

        /// <summary>Punto sollevato di <paramref name="up"/> metri sopra il terreno.</summary>
        public Vector2 ToScreenUp(float x, float z, float up)
        {
            EnsureCamera();
            float y = (_match != null ? _match.Map.HeightAt(x, z) : 0f) + up;
            return Raylib.GetWorldToScreen(new Vector3(x, y, z), _cam);
        }

        /// <summary>Quanti pixel vale un metro a terra nel punto dato (la prospettiva rimpicciolisce il lontano).</summary>
        public float PixelsPerMeter(float x, float z)
        {
            EnsureCamera();
            float y = _match != null ? _match.Map.HeightAt(x, z) : 0f;
            float d = Vector3.Distance(_cam.Position, new Vector3(x, y, z));
            return Raylib.GetScreenHeight() / (2f * Math.Max(1f, d) * TanHalfFov);
        }

        /// <summary>Punto del terreno sotto un pixel dello schermo (raggio dalla telecamera contro il rilievo).</summary>
        public Vec2 ToWorld(Vector2 s)
        {
            EnsureCamera();
            var ray = Raylib.GetScreenToWorldRay(s, _cam);
            var map = _match.Map;
            float half = map.Half;
            float prevT = 0f;
            float t = 0f;
            const float step = 3f, maxT = 4500f;
            bool hit = false;
            while (t < maxT)
            {
                t += step;
                var p = ray.Position + ray.Direction * t;
                if (p.Y <= map.HeightAt(Math.Clamp(p.X, -half, half), Math.Clamp(p.Z, -half, half))) { hit = true; break; }
                prevT = t;
            }
            if (!hit)
            {
                var far = ray.Position + ray.Direction * maxT;
                return new Vec2(Math.Clamp(far.X, -half, half), Math.Clamp(far.Z, -half, half));
            }
            float lo = prevT, hi = t;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                var p = ray.Position + ray.Direction * mid;
                if (p.Y <= map.HeightAt(Math.Clamp(p.X, -half, half), Math.Clamp(p.Z, -half, half))) hi = mid; else lo = mid;
            }
            var q = ray.Position + ray.Direction * hi;
            return new Vec2(q.X, q.Z);
        }

        /// <summary>I quattro angoli dello schermo riportati sul terreno (per il rettangolo della minimappa).</summary>
        public void GroundCorners(Vec2[] outPts)
        {
            float w = Raylib.GetScreenWidth(), h = Raylib.GetScreenHeight();
            outPts[0] = ToWorld(new Vector2(0, 0)); outPts[1] = ToWorld(new Vector2(w, 0));
            outPts[2] = ToWorld(new Vector2(w, h)); outPts[3] = ToWorld(new Vector2(0, h));
        }

        public float MinZoom
        {
            get
            {
                if (_match == null) return 0.3f;
                return Math.Max(0.25f, Raylib.GetScreenHeight() / (_match.Map.Size * 1.15f));
            }
        }

        public void ClampCamera()
        {
            if (_match == null) return;
            Zoom = Math.Clamp(Zoom, MinZoom, MaxZoom);
            float half = _match.Map.Half + 20f;
            Center.X = Math.Clamp(Center.X, -half, half);
            Center.Y = Math.Clamp(Center.Y, -half, half);
        }

        /// <summary>Trascinamento con il tasto centrale: la scena segue il cursore.</summary>
        public void Pan(float dxPixels, float dyPixels)
        {
            float k = 1f / Zoom;
            var r = Right; var f = Forward;
            Center.X += -r.X * dxPixels * k + f.X * dyPixels * k / MathF.Sin(Pitch);
            Center.Y += -r.Y * dxPixels * k + f.Y * dyPixels * k / MathF.Sin(Pitch);
            ClampCamera();
        }

        /// <summary>Sposta il punto guardato di una distanza in metri lungo (avanti, destra) rispetto alla telecamera.</summary>
        public void Move(float forward, float right)
        {
            var f = Forward; var r = Right;
            Center.X += f.X * forward + r.X * right;
            Center.Y += f.Y * forward + r.Y * right;
        }

        public void Rotate(float dYaw) { Yaw += dYaw; }

        public void ZoomAt(Vector2 screen, float factor)
        {
            var before = ToWorld(screen);
            Zoom = Math.Clamp(Zoom * factor, MinZoom, MaxZoom);
            var after = ToWorld(screen);
            Center.X += before.X - after.X;
            Center.Y += before.Y - after.Y;
            ClampCamera();
        }

        public void CenterOn(Vec2 p) { Center = new Vector2(p.X, p.Y); ClampCamera(); }

        // ───────────── Avvio e rilievo ─────────────

        public void Attach(SimMatch match)
        {
            if (_terrainTex.Id != 0) { Raylib.UnloadTexture(_terrainTex); _terrainTex = default; }
            if (_fog.Id != 0) { Raylib.UnloadTexture(_fog); _fog = default; }
            if (_hasMesh) { Raylib.UnloadMesh(_terrainMesh); Raylib.UnloadMesh(_waterMesh); _hasMesh = false; }
            if (_decor != null) { foreach (var dm in _decor) if (dm.VertexCount > 0) Raylib.UnloadMesh(dm); _decor = null; }
            _match = match;
            _lastStep = -1;
            _prevN = _curN = 0;
            _visibleEnemies.Clear();
            _fogTime = -1;
            _camCenterX = float.NaN;
            if (match == null) return;
            BuildMinimapTexture(match.Map);
            _fogN = Math.Max(32, (int)(match.Map.Size / 5f));
            _fogPixels = new Color[_fogN * _fogN];
            var img = Raylib.GenImageColor(_fogN, _fogN, Color.Black);
            _fog = Raylib.LoadTextureFromImage(img);
            Raylib.UnloadImage(img);
            Raylib.SetTextureFilter(_fog, TextureFilter.Bilinear);
            Raylib.SetTextureWrap(_fog, TextureWrap.Clamp);
            BuildTerrainMesh(match.Map);
            BuildDecor(match);
            var cap = match.Teams[Math.Clamp(Session.PlayerTeam, 0, match.N - 1)].CapitalPos;
            Center = new Vector2(cap.X, cap.Y);
            Yaw = 0f;
            Zoom = 3.2f;
            // La base sta nella parte alta dello schermo: sotto restano libere le truppe, il pannello e il punto di raduno
            Center.Y += Raylib.GetScreenHeight() * 0.12f / Zoom;
            ClampCamera();
        }

        // ───────────── Decorazioni del terreno ─────────────

        Mesh[] _decor;
        Vector2[] _decorCenter;
        const float DecorCell = 50f;

        /// <summary>
        /// Ciuffi d'erba, fiori, sassi e cespugli (modelli Blender decor_*) sparsi sul prato una volta sola, in blocchi di 50 m:
        /// un blocco è una mesh, disegnata solo se in vista e scurita con la nebbia del suo centro. Niente decorazioni
        /// nell'acqua, sui giacimenti e attorno ai municipi. Posizioni fisse per mappa (seme dalle coordinate).
        /// </summary>
        void BuildDecor(SimMatch match)
        {
            _decor = null;
            if (!Models.HasDecor) return;
            var map = match.Map;
            int n = Math.Max(1, (int)MathF.Ceiling(map.Size / DecorCell));
            var meshes = new List<Mesh>();
            var centers = new List<Vector2>();
            var caps = new List<Vector2>();
            for (int t = 0; t < match.N; t++) caps.Add(new Vector2(match.Teams[t].CapitalPos.X, match.Teams[t].CapitalPos.Y));
            for (int cz = 0; cz < n; cz++)
                for (int cx = 0; cx < n; cx++)
                {
                    float x0 = -map.Half + cx * DecorCell, z0 = -map.Half + cz * DecorCell;
                    var rnd = new Random(cx * 7919 + cz * 104729 + 17);
                    var b = new MeshBuilder();
                    int tries = 40;
                    for (int i = 0; i < tries; i++)
                    {
                        float x = x0 + (float)rnd.NextDouble() * DecorCell, z = z0 + (float)rnd.NextDouble() * DecorCell;
                        float r = (float)rnd.NextDouble();
                        float h = map.HeightAt(x, z);
                        if (h < 0.4f) continue;
                        map.GradientAt(x, z, out float gx, out float gz);
                        float grade = MathF.Sqrt(gx * gx + gz * gz);
                        bool near = false;
                        foreach (var c in caps) if (Vector2.DistanceSquared(c, new Vector2(x, z)) < 34f * 34f) { near = true; break; }
                        if (!near) foreach (var d in map.Deposits) if ((d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z) < 14f * 14f) { near = true; break; }
                        if (near) continue;
                        int kind, variant = rnd.Next(4);
                        if (grade > GameRules.CliffGrade * 0.5f || h >= GameRules.MountainHeight) kind = r < 0.7f ? Models.DecorRock : Models.DecorGrass;
                        else if (r < 0.70f) kind = Models.DecorGrass;
                        else if (r < 0.76f) kind = Models.DecorFlowers;
                        else if (r < 0.84f) kind = Models.DecorRock;
                        else kind = Models.DecorBush;
                        float s = kind == Models.DecorBush ? 1.4f + 0.8f * (float)rnd.NextDouble() : 1.2f + 0.9f * (float)rnd.NextDouble();
                        b.Push(); b.Translate(x, h - 0.05f, z); b.RotateY((float)rnd.NextDouble() * MathF.PI * 2f); b.Scale(s);
                        Models.AppendDecor(b, kind, variant);
                        b.Pop();
                    }
                    if (b.VertexCount == 0) continue;
                    meshes.Add(b.Build());
                    centers.Add(new Vector2(x0 + DecorCell * 0.5f, z0 + DecorCell * 0.5f));
                }
            _decor = meshes.ToArray();
            _decorCenter = centers.ToArray();
        }

        void DrawDecor()
        {
            if (_decor == null) return;
            for (int i = 0; i < _decor.Length; i++)
            {
                var c = _decorCenter[i];
                if (!InView(c.X, c.Y, DecorCell)) continue;
                Models.Draw(_decor[i], Matrix4x4.Identity, Dim(FogAmount(c.X, c.Y)));
            }
        }

        static Color Mix(Color a, Color b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return new Color((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t), 255);
        }

        /// <summary>Colore del terreno: prato, collina, altura, roccia sui pendii. Con <paramref name="shade"/> include la luce radente (per la minimappa).</summary>
        Color TerrainColor(TerrainMap map, float x, float z, bool shade)
        {
            float h = map.HeightAt(x, z);
            map.GradientAt(x, z, out float gx, out float gz);
            float grade = MathF.Sqrt(gx * gx + gz * gz);
            // toni naturali: prato verde oliva in basso, erba più secca in alto, roccia grigio-bruna
            var low = new Color(78, 112, 56, 255);
            var mid = new Color(104, 116, 62, 255);
            var high = new Color(138, 126, 88, 255);
            var rock = new Color(118, 114, 106, 255);
            Color c;
            if (h < 0f) c = Mix(new Color(60, 100, 136, 255), low, (h + 8f) / 8f);
            else if (h < 22f) c = Mix(low, mid, h / 22f);
            else if (h < 44f) c = Mix(mid, high, (h - 22f) / 22f);
            else c = Mix(high, rock, (h - 44f) / 14f);
            float cliff = Math.Clamp((grade - GameRules.CliffGrade * 0.55f) / (GameRules.CliffGrade * 0.45f), 0f, 1f);
            c = Mix(c, rock, Math.Max(cliff, h >= GameRules.MountainHeight ? 1f : 0f));
            if (!shade) return c;
            float light = 1f + (gx + gz) * 0.62f;
            float contour = MathF.Abs(h / 16f - MathF.Round(h / 16f));
            if (contour * 16f < Math.Max(0.35f, grade * 0.9f) * 0.5f && h > 1f) light *= 0.93f;
            light = Math.Clamp(light, 0.55f, 1.35f);
            return new Color((int)Math.Clamp(c.R * light, 0f, 255f), (int)Math.Clamp(c.G * light, 0f, 255f), (int)Math.Clamp(c.B * light, 0f, 255f), 255);
        }

        void BuildMinimapTexture(TerrainMap map)
        {
            int n = 320;
            var px = new Color[n * n];
            float step = map.Size / n;
            for (int iy = 0; iy < n; iy++)
                for (int ix = 0; ix < n; ix++)
                    px[iy * n + ix] = TerrainColor(map, -map.Half + (ix + 0.5f) * step, -map.Half + (iy + 0.5f) * step, true);
            var img = Raylib.GenImageColor(n, n, Color.Black);
            _terrainTex = Raylib.LoadTextureFromImage(img);
            Raylib.UnloadImage(img);
            Raylib.UpdateTexture(_terrainTex, px);
            Raylib.SetTextureFilter(_terrainTex, TextureFilter.Bilinear);
            Raylib.SetTextureWrap(_terrainTex, TextureWrap.Clamp);
        }

        /// <summary>Griglia del rilievo: una cella per ogni cella di nebbia (5 m), colore per vertice aggiornato con la nebbia.</summary>
        void BuildTerrainMesh(TerrainMap map)
        {
            int n = _fogN;                      // celle per lato
            int vs = n + 1;                     // vertici per lato
            int vc = vs * vs;
            float cell = map.Size / n;
            var mesh = new Mesh();
            mesh.VertexCount = vc;
            mesh.TriangleCount = n * n * 2;
            mesh.Vertices = (float*)Raylib.MemAlloc((uint)(vc * 3 * sizeof(float)));
            mesh.Normals = (float*)Raylib.MemAlloc((uint)(vc * 3 * sizeof(float)));
            mesh.Colors = (byte*)Raylib.MemAlloc((uint)(vc * 4));
            mesh.Indices = (ushort*)Raylib.MemAlloc((uint)(n * n * 6 * sizeof(ushort)));
            _vertBase = new Color[vc];
            _vertColors = new byte[vc * 4];
            for (int iz = 0; iz < vs; iz++)
                for (int ix = 0; ix < vs; ix++)
                {
                    int k = iz * vs + ix;
                    float x = -map.Half + ix * cell, z = -map.Half + iz * cell;
                    float h = map.HeightAt(x, z);
                    map.GradientAt(x, z, out float gx, out float gz);
                    var nrm = Vector3.Normalize(new Vector3(-gx, 1f, -gz));
                    mesh.Vertices[k * 3] = x; mesh.Vertices[k * 3 + 1] = h; mesh.Vertices[k * 3 + 2] = z;
                    mesh.Normals[k * 3] = nrm.X; mesh.Normals[k * 3 + 1] = nrm.Y; mesh.Normals[k * 3 + 2] = nrm.Z;
                    _vertBase[k] = TerrainColor(map, x, z, false);
                    mesh.Colors[k * 4] = _vertBase[k].R; mesh.Colors[k * 4 + 1] = _vertBase[k].G; mesh.Colors[k * 4 + 2] = _vertBase[k].B; mesh.Colors[k * 4 + 3] = 255;
                }
            int ii = 0;
            for (int iz = 0; iz < n; iz++)
                for (int ix = 0; ix < n; ix++)
                {
                    int a = iz * vs + ix, b = a + 1, c = a + vs, d = c + 1;
                    mesh.Indices[ii++] = (ushort)a; mesh.Indices[ii++] = (ushort)c; mesh.Indices[ii++] = (ushort)b;
                    mesh.Indices[ii++] = (ushort)b; mesh.Indices[ii++] = (ushort)c; mesh.Indices[ii++] = (ushort)d;
                }
            Raylib.UploadMesh(ref mesh, true);
            _terrainMesh = mesh;

            // Specchio d'acqua a quota 0, appena trasparente
            var wb = new MeshBuilder();
            float e = map.Half + 2f;
            wb.Quad(new Vector3(-e, -0.3f, -e), new Vector3(-e, -0.3f, e), new Vector3(e, -0.3f, e), new Vector3(e, -0.3f, -e), Vector3.UnitY, new Color(70, 120, 170, 120));
            _waterMesh = wb.Build();
            _hasMesh = true;
        }

        // ───────────── Visibilità ─────────────

        /// <summary>Nebbia di guerra attiva: solo se il giocatore comanda una squadra e non l'ha spenta (F2).</summary>
        public bool FogActive { get { return !FogOff && _match != null && Session.Human(_match); } }

        public bool IsRegimentVisible(SimRegiment r)
        {
            return Session.Friendly(_match, r.Team) || !FogActive || _visibleEnemies.Contains(r.Id);
        }

        public bool IsWorkerVisible(SimWorker w)
        {
            return Session.Friendly(_match, w.Team) || !FogActive || _visibleWorkers.Contains(w.Id);
        }

        /// <summary>Il punto è nell'area visibile della finestra.</summary>
        public bool OnScreen(Vec2 p)
        {
            if (_match == null) return false;
            var s = ToScreen(p.X, p.Y);
            return s.X >= 0 && s.Y >= 0 && s.X < Raylib.GetScreenWidth() && s.Y < Raylib.GetScreenHeight();
        }

        public bool IsBuildingVisible(SimBuilding b)
        {
            return Session.Friendly(_match, b.Team) || !FogActive || _match.IsBuildingKnown(Session.PlayerTeam, b);
        }

        /// <summary>Raggio approssimato dell'area occupata dal reggimento (m).</summary>
        public static float RegimentRadius(SimRegiment r)
        {
            int cols = Math.Max(1, r.Columns);
            int rows = Math.Max(1, (int)Math.Ceiling(r.Alive / (float)cols));
            return 0.5f * MathF.Sqrt(cols * cols + rows * rows) * r.Spacing + 4f;
        }

        /// <summary>Quanto è oscurato (0–1) il punto dalla nebbia di guerra, per ombreggiare ciò che si ricorda senza vedere.</summary>
        float FogAmount(float x, float z)
        {
            if (!FogActive || _fogPixels == null) return 0f;
            int ix = Math.Clamp((int)((x + _match.Map.Half) / _match.Map.Size * _fogN), 0, _fogN - 1);
            int iz = Math.Clamp((int)((z + _match.Map.Half) / _match.Map.Size * _fogN), 0, _fogN - 1);
            return _fogPixels[iz * _fogN + ix].A / 150f;
        }

        void UpdateFog()
        {
            var match = _match;
            double now = Raylib.GetTime();
            if (now - _fogTime < 0.2) return;
            _fogTime = now;
            var visible = new bool[_fogN * _fogN];
            float cell = match.Map.Size / _fogN;
            if (!FogActive) { Array.Fill(visible, true); }
            else
            {
                void Reveal(Vec2 c, float rad)
                {
                    int x0 = Math.Max(0, (int)((c.X - rad + match.Map.Half) / cell)), x1 = Math.Min(_fogN - 1, (int)((c.X + rad + match.Map.Half) / cell));
                    int y0 = Math.Max(0, (int)((c.Y - rad + match.Map.Half) / cell)), y1 = Math.Min(_fogN - 1, (int)((c.Y + rad + match.Map.Half) / cell));
                    for (int iy = y0; iy <= y1; iy++)
                        for (int ix = x0; ix <= x1; ix++)
                        {
                            float wx = -match.Map.Half + (ix + 0.5f) * cell - c.X, wz = -match.Map.Half + (iy + 0.5f) * cell - c.Y;
                            if (wx * wx + wz * wz <= rad * rad) visible[iy * _fogN + ix] = true;
                        }
                }
                foreach (var r in match.Regiments) if (Session.Friendly(match, r.Team) && r.Alive > 0) Reveal(r.Centroid, SimMatch.VisionOfRegiment(r));
                foreach (var b in match.Buildings) if (Session.Friendly(match, b.Team) && !b.Destroyed && b.Complete) Reveal(b.Pos, SimMatch.VisionOfBuilding(b.Kind));
                foreach (var w in match.Workers) if (Session.Friendly(match, w.Team) && !w.Dead) Reveal(w.Pos, GameRules.WorkerVision);
            }
            // Bordo sfumato: media 3×3 della visibilità
            for (int iy = 0; iy < _fogN; iy++)
                for (int ix = 0; ix < _fogN; ix++)
                {
                    int sum = 0, cnt = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int x2 = ix + dx, y2 = iy + dy;
                            if (x2 < 0 || y2 < 0 || x2 >= _fogN || y2 >= _fogN) continue;
                            cnt++; if (visible[y2 * _fogN + x2]) sum++;
                        }
                    float v = (float)sum / cnt;
                    _fogPixels[iy * _fogN + ix] = new Color(6, 8, 20, (int)(150f * (1f - v)));
                }
            Raylib.UpdateTexture(_fog, _fogPixels);
            ApplyFogToMesh();

            _visibleEnemies.Clear();
            foreach (var r in match.Regiments)
            {
                if (Session.Friendly(match, r.Team) || r.Alive <= 0) continue;
                if (!FogActive || match.IsVisibleTo(Session.PlayerTeam, r.Centroid, RegimentRadius(r))) _visibleEnemies.Add(r.Id);
            }
            _visibleWorkers.Clear();
            foreach (var w in match.Workers)
                if (!Session.Friendly(match, w.Team) && !w.Dead && (!FogActive || match.IsVisibleTo(Session.PlayerTeam, w.Pos, 2f))) _visibleWorkers.Add(w.Id);
        }

        /// <summary>Scurisce i vertici del rilievo dove la nebbia copre, e li ricarica sulla GPU.</summary>
        void ApplyFogToMesh()
        {
            if (!_hasMesh) return;
            int vs = _fogN + 1;
            for (int iz = 0; iz < vs; iz++)
                for (int ix = 0; ix < vs; ix++)
                {
                    int k = iz * vs + ix;
                    // Il vertice sta tra quattro celle di nebbia: media delle adiacenti
                    float a = 0f; int cnt = 0;
                    for (int dz = -1; dz <= 0; dz++)
                        for (int dx = -1; dx <= 0; dx++)
                        {
                            int cx = ix + dx, cz = iz + dz;
                            if (cx < 0 || cz < 0 || cx >= _fogN || cz >= _fogN) continue;
                            a += _fogPixels[cz * _fogN + cx].A; cnt++;
                        }
                    float f = cnt > 0 ? a / cnt / 255f : 0f;
                    var b = _vertBase[k];
                    _vertColors[k * 4] = (byte)(b.R * (1f - f) + 6f * f);
                    _vertColors[k * 4 + 1] = (byte)(b.G * (1f - f) + 8f * f);
                    _vertColors[k * 4 + 2] = (byte)(b.B * (1f - f) + 20f * f);
                    _vertColors[k * 4 + 3] = 255;
                }
            fixed (byte* p = _vertColors) Raylib.UpdateMeshBuffer(_terrainMesh, 3, p, _vertColors.Length, 0);
        }

        // ───────────── Interpolazione ─────────────

        void Capture(SimMatch match)
        {
            bool first = _lastStep < 0;
            var ti = _prevId; _prevId = _curId; _curId = ti;
            var tx = _prevX; _prevX = _curX; _curX = tx;
            var tz = _prevZ; _prevZ = _curZ; _curZ = tz;
            _prevN = _curN;
            int n = match.SoldierCount;
            if (_curId.Length < n)
            {
                int cap = 1;
                while (cap < n) cap <<= 1;
                _curId = new uint[cap]; _curX = new float[cap]; _curZ = new float[cap];
            }
            for (int i = 0; i < n; i++)
            {
                _curId[i] = match.SoldierId(i);
                _curX[i] = match.SoldierX(i);
                _curZ[i] = match.SoldierZ(i);
            }
            _curN = n;
            if (first) { _prevId = (uint[])_curId.Clone(); _prevX = (float[])_curX.Clone(); _prevZ = (float[])_curZ.Clone(); _prevN = n; }
            _lastStep = match.StepCount;
        }

        // ───────────── Disegno ─────────────

        // Matrici nello stesso layout di System.Numerics (vettori riga): scala, rotazione attorno a Y, traslazione
        static Matrix4x4 Place(float x, float y, float z, float yaw, float sx, float sy, float sz)
        {
            return Matrix4x4.CreateScale(sx, sy, sz) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(x, y, z);
        }

        static Matrix4x4 Place(float x, float y, float z, float yaw, float s) { return Place(x, y, z, yaw, s, s, s); }

        public void Draw(Session session, Controls controls)
        {
            var match = _match;
            if (match == null) return;
            if (match.StepCount != _lastStep) Capture(match);
            UpdateFog();
            EnsureCamera();
            CollectLights(match);
            // ombre: mappa di profondità dal sole attorno al centro della vista, larga quanto basta a coprirla
            float camDist = Vector3.Distance(_cam.Position, _cam.Target);
            Models.Shadows = Settings.Shadows;
            Models.RenderShadows(_cam.Target, Math.Clamp(camDist * 1.15f, 60f, 900f), _cam.Position);
            Raylib.ClearBackground(new Color(92, 106, 122, 255));

            Rlgl.SetClipPlanes(6.0, 4000.0);
            Raylib.BeginMode3D(_cam);
            Rlgl.DisableBackfaceCulling();
            Models.CastShadows = true;
            Models.SetTerrainDetail(true);
            Models.Draw(_terrainMesh, Matrix4x4.Identity, Color.White);
            Models.SetTerrainDetail(false);
            DrawDecor();
            Models.CastShadows = false;
            Models.Draw(_waterMesh, Matrix4x4.Identity, Color.White);
            Models.CastShadows = true;
            DrawDeposits(match);
            DrawBuildings(match, controls);
            DrawSoldiers(match, session.Alpha, controls);
            DrawWorkers(match, session.Alpha, controls);
            Models.CastShadows = false;
            DrawProjectiles(match);
            DrawBuildingGlow(match);
            DrawGroundMarks(match, controls);
            DrawGhost(match);
            if (Gallery) DrawGallery();
            Raylib.EndMode3D();

            DrawBuildingBars(match, controls);
            DrawRegimentTags(match, controls);
            DrawWorkerBars(match, controls);
            controls.DrawOverlay(this);
            BattleSounds(match, session);
        }

        // ───── Lavoratori ─────

        void DrawWorkers(SimMatch match, float alpha, Controls controls)
        {
            float time = (float)Raylib.GetTime();
            foreach (var w in match.Workers)
            {
                if (w.Dead || !IsWorkerVisible(w)) continue;
                float x = w.PrevPos.X + (w.Pos.X - w.PrevPos.X) * alpha, z = w.PrevPos.Y + (w.Pos.Y - w.PrevPos.Y) * alpha;
                if (!InView(x, z, 4f)) continue;
                float y = GroundY(x, z);
                var m = Matrix4x4.CreateScale(1.7f);
                // Arnese e posa: martello al cantiere, ascia alla segheria, piccone alla miniera; gambe e braccio ruotano nello shader
                int tool = 0;
                float legs = 0f, arm = 0f, ph = w.Id * 0.37f;
                if (w.State == WorkerState.Moving)
                {
                    float st = MathF.Sin(time * 9f + ph * 6f);
                    legs = 0.55f * st;
                    arm = 0.35f * st;   // il braccio con l'arnese oscilla col passo
                    y += MathF.Abs(MathF.Cos(time * 9f + ph * 6f)) * 0.12f;
                }
                else if (w.State == WorkerState.Building)
                {
                    var site = w.Site != 0 ? Controls.FindBuilding(match, w.Site) : null;
                    bool gather = site != null && site.Complete && SimMatch.IsGatherSite(site);
                    if (gather) tool = site.Kind == BuildingKind.Miniera ? 2 : 1;
                    // Colpo: alza lentamente (70% del ciclo), poi cala di scatto; chi raccoglie ha un ritmo più lento e un colpo più ampio
                    float rate = gather ? 0.9f : 1.6f;
                    float c = (time * rate + ph) % 1f;
                    float lift = c < 0.7f ? c / 0.7f : 1f - (c - 0.7f) / 0.3f;
                    lift = lift * lift * (3f - 2f * lift);
                    // angolo negativo = testa dell'arnese dietro la spalla (carica), positivo = avanti e in basso (colpo)
                    arm = gather ? 0.75f - 2.2f * lift : 0.6f - 1.8f * lift;
                    legs = gather ? 0.12f : 0f;   // gambe un po' divaricate
                    // il busto accompagna il colpo
                    m *= Matrix4x4.CreateRotationX((gather ? 0.28f : 0.18f) * (1f - lift));
                }
                else
                {
                    // A riposo: respiro e un piccolo movimento del braccio
                    arm = 0.08f * MathF.Sin(time * 1.3f + ph * 5f);
                }
                m *= Matrix4x4.CreateRotationY(w.Heading) * Matrix4x4.CreateTranslation(x, y, z);
                Models.SetAnim(legs, arm);
                Models.Draw(Models.Worker(w.Team, tool), m, Color.White);
                if (controls.SelectedWorkers.Contains(w.Id)) GroundRing(x, z, 1.8f, 2.6f, Ui.Accent, 20);
            }
            Models.SetAnim(0f, 0f);
            // Linee verso il cantiere dei lavoratori selezionati
            foreach (var id in controls.SelectedWorkers)
            {
                var w = match.FindWorker(id);
                if (w == null || w.State != WorkerState.Moving) continue;
                GroundLine(w.Pos, w.Dest, 0.5f, new Color(255, 230, 120, 120));
            }
        }

        void DrawWorkerBars(SimMatch match, Controls controls)
        {
            foreach (var w in match.Workers)
            {
                if (w.Dead || !IsWorkerVisible(w)) continue;
                bool sel = controls.SelectedWorkers.Contains(w.Id);
                if (!sel && w.Hp >= GameRules.WorkerHp - 0.1f) continue;
                var p = ToScreenUp(w.Pos.X, w.Pos.Y, 4.2f);
                if (p.X < -40 || p.Y < -40 || p.X > Raylib.GetScreenWidth() + 40 || p.Y > Raylib.GetScreenHeight() + 40) continue;
                float f = w.Hp / GameRules.WorkerHp;
                Ui.Bar(new Rectangle(p.X - 10, p.Y, 20, 3), f, f > 0.5f ? new Color(110, 210, 110, 255) : new Color(230, 90, 70, 255));
            }
        }

        /// <summary>Rumori di battaglia per gli scontri visibili: spade e frecce, più forti da vicino.</summary>
        void BattleSounds(SimMatch match, Session session)
        {
            if (!Audio.Ready || session.Paused || match.Over) return;
            double now = Raylib.GetTime();
            if (now < _nextClash) return;
            int fights = 0; Vec2 where = Vec2.Zero;
            foreach (var r in match.Regiments)
            {
                if (r.Alive <= 0 || r.Mode != RegimentMode.Combattimento || !IsRegimentVisible(r)) continue;
                if (!OnScreen(r.Centroid)) continue;
                fights++; where = r.Centroid;
            }
            if (fights == 0) { _nextClash = now + 0.25; return; }
            float near = Math.Clamp(PixelsPerMeter(where.X, where.Y) / 3f, 0.25f, 1f);
            float pan = Math.Clamp(ToScreen(where).X / Math.Max(1, Raylib.GetScreenWidth()), 0f, 1f);
            var rng = new Random((int)(now * 1000) & 0x7FFFFFFF);
            Audio.Play(Sfx.Clash, near * (0.35f + 0.08f * Math.Min(6, fights)), 0.8f + (float)rng.NextDouble() * 0.5f, 1f - pan, 0.0);
            if (match.ProjectileCount > 0 && rng.Next(3) == 0) Audio.Play(Sfx.Arrow, near * 0.5f, 0.8f + (float)rng.NextDouble() * 0.4f, 1f - pan, 0.0);
            _nextClash = now + Math.Max(0.08, 0.45 / Math.Min(6, fights)) + rng.NextDouble() * 0.2;
        }

        // ───── Disegno a terra (anelli, rettangoli aderenti al rilievo) ─────

        float GroundY(float x, float z) { return _match.Map.HeightAt(x, z); }

        Vector3 Ground(float x, float z, float lift) { return new Vector3(x, GroundY(x, z) + lift, z); }

        void TwoSided(Vector3 a, Vector3 b, Vector3 c, Color col)
        {
            Raylib.DrawTriangle3D(a, b, c, col);
            Raylib.DrawTriangle3D(a, c, b, col);
        }

        void GroundRing(float cx, float cz, float r0, float r1, Color col, int seg = 56, float lift = 0.7f)
        {
            for (int i = 0; i < seg; i++)
            {
                float a = i * MathF.PI * 2f / seg, b = (i + 1) * MathF.PI * 2f / seg;
                var v00 = Ground(cx + MathF.Sin(a) * r0, cz + MathF.Cos(a) * r0, lift);
                var v01 = Ground(cx + MathF.Sin(a) * r1, cz + MathF.Cos(a) * r1, lift);
                var v10 = Ground(cx + MathF.Sin(b) * r0, cz + MathF.Cos(b) * r0, lift);
                var v11 = Ground(cx + MathF.Sin(b) * r1, cz + MathF.Cos(b) * r1, lift);
                TwoSided(v00, v01, v10, col); TwoSided(v10, v01, v11, col);
            }
        }

        void GroundRect(float x0, float z0, float x1, float z1, Color col, int sub = 4, float lift = 0.3f)
        {
            for (int i = 0; i < sub; i++)
                for (int j = 0; j < sub; j++)
                {
                    float xa = x0 + (x1 - x0) * i / sub, xb = x0 + (x1 - x0) * (i + 1) / sub;
                    float za = z0 + (z1 - z0) * j / sub, zb = z0 + (z1 - z0) * (j + 1) / sub;
                    var a = Ground(xa, za, lift); var b = Ground(xb, za, lift); var c = Ground(xa, zb, lift); var d = Ground(xb, zb, lift);
                    TwoSided(a, c, b, col); TwoSided(b, c, d, col);
                }
        }

        void GroundLine(Vec2 a, Vec2 b, float width, Color col)
        {
            var d = b - a; float len = d.Length;
            if (len < 0.1f) return;
            var n = new Vec2(-d.Y / len, d.X / len) * (width * 0.5f);
            int sub = Math.Max(1, (int)(len / 8f));
            for (int i = 0; i < sub; i++)
            {
                var p0 = a + d * (i / (float)sub); var p1 = a + d * ((i + 1) / (float)sub);
                var v00 = Ground(p0.X - n.X, p0.Y - n.Y, 0.8f); var v01 = Ground(p0.X + n.X, p0.Y + n.Y, 0.8f);
                var v10 = Ground(p1.X - n.X, p1.Y - n.Y, 0.8f); var v11 = Ground(p1.X + n.X, p1.Y + n.Y, 0.8f);
                TwoSided(v00, v01, v10, col); TwoSided(v10, v01, v11, col);
            }
        }

        // ───── Giacimenti ─────

        static Color Dim(float fog) { int v = (int)(255 * (1f - 0.55f * Math.Clamp(fog, 0f, 1f))); return new Color(v, v, v, 255); }

        void DrawDeposits(SimMatch match)
        {
            var deps = match.Map.Deposits;
            for (int i = 0; i < deps.Length; i++)
            {
                var d = deps[i];
                if (!InView(d.X, d.Z, 12f)) continue;
                float y = GroundY(d.X, d.Z);
                var mesh = d.Kind == DepositKind.Legno ? Models.Forest(i) : Models.Ore(i);
                Models.Draw(mesh, Place(d.X, y, d.Z, i * 1.7f, 1f), Dim(FogAmount(d.X, d.Z)));
            }
        }

        bool InView(float x, float z, float radius)
        {
            var p = ToScreen(x, z);
            float m = radius * PixelsPerMeter(x, z) + 80f;
            return p.X > -m && p.Y > -m && p.X < Raylib.GetScreenWidth() + m && p.Y < Raylib.GetScreenHeight() + m;
        }

        // ───── Edifici ─────

        /// <summary>Ingrandimento dei modelli rispetto all'ingombro di gioco: gli edifici piccoli erano minuscoli accanto ai soldati.</summary>
        public static float VisualMul(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Muro: return 1f;
                case BuildingKind.Municipio: case BuildingKind.Castello: return 1.2f;
                case BuildingKind.Torre: return 1.25f;
                default: return 1.25f;
            }
        }

        static float NominalRadius(BuildingKind k) { return BaseNominalRadius(k) / VisualMul(k); }

        static float BaseNominalRadius(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return 14.3f;
                case BuildingKind.Castello: return 13.5f;
                case BuildingKind.Torre: return 4.4f;
                case BuildingKind.Muro: return 3.2f;
                case BuildingKind.Fattoria: return 3.6f;
                case BuildingKind.Segheria: return 4.0f;
                case BuildingKind.Miniera: return 4.6f;
                case BuildingKind.Fabbro: return 5.2f;
                case BuildingKind.Caserma: return 6.5f;
                case BuildingKind.Granaio: return 6.0f;
                case BuildingKind.TiroConArco: return 6.0f;
                case BuildingKind.Scuderia: return 7.0f;
                case BuildingKind.LaboratorioAssedio: return 6.8f;
                case BuildingKind.Universita: return 8.0f;
                default: return 5f;
            }
        }

        /// <summary>Altezza approssimativa del modello (m), per ancorare barre ed etichette.</summary>
        static float ModelHeight(BuildingKind k) { return BaseModelHeight(k) * VisualMul(k) * GameRules.BuildingSizeMul(k); }

        static float BaseModelHeight(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return 26f;
                case BuildingKind.Castello: return 24f;
                case BuildingKind.Torre: return 20f;
                case BuildingKind.Muro: return 6f;
                case BuildingKind.Universita: return 14f;
                case BuildingKind.Caserma: case BuildingKind.Granaio: return 9f;
                default: return 8f;
            }
        }

        /// <summary>Rotazione di un edificio: la facciata guarda verso il nemico (+Z del modello → est per la squadra ovest).</summary>
        static float BuildingYaw(SimBuilding b) { return b.Team % 2 == 0 ? MathF.PI * 0.5f : -MathF.PI * 0.5f; }

        void DrawBuildings(SimMatch match, Controls controls)
        {
            float time = (float)Raylib.GetTime();
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !IsBuildingVisible(b)) continue;
                if (!InView(b.Pos.X, b.Pos.Y, b.Radius + 25f)) continue;
                float y = GroundY(b.Pos.X, b.Pos.Y);
                float fog = Session.Friendly(match, b.Team) ? 0f : FogAmount(b.Pos.X, b.Pos.Y);
                var tint = Dim(fog);
                float s = b.Radius / NominalRadius(b.Kind);
                float progress = b.Complete || b.BuildTime <= 0f ? 1f : Math.Clamp(1f - b.BuildLeft / b.BuildTime, 0f, 1f);
                float hpMul = b.MaxHp > 0f ? Math.Clamp(b.Hp / b.MaxHp, 0f, 1f) : 1f;
                if (hpMul < 0.5f) { int v = Math.Clamp((int)(tint.R * (0.55f + hpMul)), 0, 255); tint = new Color(Math.Min(255, v + 25), v, v, 255); }
                float yaw = BuildingYaw(b);

                if (b.Kind == BuildingKind.Fattoria)
                {
                    float fr = b.Radius * 3.0f;
                    float r2 = fr * 0.5f;
                    for (int i = 0; i < 6; i++)
                    {
                        float z0 = b.Pos.Y - r2 + i * fr / 6f, z1 = z0 + fr / 6f - 0.6f;
                        var c = i % 2 == 0 ? new Color(150, 134, 72, 255) : new Color(112, 92, 60, 255); // grano e terra arata (disegnati senza luce: toni già spenti)
                        GroundRect(b.Pos.X - r2, z0, b.Pos.X + r2, z1, new Color((int)(c.R * tint.R / 255f), (int)(c.G * tint.R / 255f), (int)(c.B * tint.R / 255f), 255), 3, 0.35f);
                    }
                }
                if (b.Kind == BuildingKind.Muro)
                {
                    foreach (var o in match.Buildings)
                    {
                        if (o == b || o.Kind != BuildingKind.Muro || o.Team != b.Team || o.Destroyed || o.Id < b.Id) continue;
                        float dx = o.Pos.X - b.Pos.X, dz = o.Pos.Y - b.Pos.Y;
                        float len = MathF.Sqrt(dx * dx + dz * dz);
                        if (len > GameRules.WallSpacing * 1.8f) continue;
                        float mx = (b.Pos.X + o.Pos.X) * 0.5f, mz = (b.Pos.Y + o.Pos.Y) * 0.5f;
                        float phi = MathF.Atan2(-dz, dx);
                        float wy = WallHeightMul(Math.Min(b.Level, o.Level));
                        Models.Draw(Models.Building(BuildingKind.Muro, b.Team), Place(mx, GroundY(mx, mz), mz, phi, len / 5.6f, wy, 1.1f * (0.9f + 0.1f * wy)), WallTint(tint, Math.Min(b.Level, o.Level)));
                    }
                }
                var mesh = Models.Building(b.Kind, b.Team);
                if (b.Kind == BuildingKind.Muro && b.Complete)
                {
                    // Livelli del muro: la pietra è più alta e grigia, le mura merlate hanno uno stendardo ogni tre segmenti
                    float wy = WallHeightMul(b.Level);
                    Models.Draw(mesh, Place(b.Pos.X, y, b.Pos.Y, yaw, s, s * wy, s), WallTint(tint, b.Level));
                    if (b.Level >= 3 && b.Id % 3 == 0) Models.Draw(Models.Banner(b.Team), Place(b.Pos.X, y + ModelHeight(b.Kind) * s * wy, b.Pos.Y, yaw, 0.7f), tint);
                }
                else if (b.Complete || b.BuildTime <= 0f)
                {
                    var place = Place(b.Pos.X, y, b.Pos.Y, yaw, s);
                    Models.Draw(mesh, place, tint);
                    if (Settings.BuildingEffects) BuildingFx.DrawSolid(b.Kind, b.Team, place, s, b.Id, time, tint);
                }
                else
                {
                    // Cantiere: la struttura cresce con l'avanzamento, circondata da un'impalcatura
                    float g = 0.2f + 0.8f * progress;
                    Models.Draw(mesh, Place(b.Pos.X, y, b.Pos.Y, yaw, s, s * g, s), new Color((int)(tint.R * 0.8f), (int)(tint.G * 0.8f), (int)(tint.B * 0.8f), 255));
                    float sc = b.Radius * 0.9f;
                    Models.Draw(Models.Scaffold, Place(b.Pos.X, y, b.Pos.Y, 0f, sc, Math.Max(2f, ModelHeight(b.Kind) * g) * 1.2f, sc), tint);
                }
                if (b.Id == controls.SelectedBuilding || controls.SameBuildings.Contains(b.Id)) { float vr = b.Radius * VisualMul(b.Kind); GroundRing(b.Pos.X, b.Pos.Y, vr + 1.5f, vr + 3.5f, Ui.Accent); }
            }
        }

        // ───── Luci dinamiche ─────

        readonly List<(float d2, Vector4 pos, Vector4 col)> _lightCand = new List<(float, Vector4, Vector4)>();
        readonly Vector4[] _lightPosBuf = new Vector4[Models.MaxLights], _lightColBuf = new Vector4[Models.MaxLights];

        /// <summary>
        /// Raccoglie le luci del fotogramma (torce, fucine, edifici in fiamme) e le passa allo shader dei modelli:
        /// illuminano terreno, edifici e soldati vicini con un tremolio caldo. Si tengono le più vicine al centro della vista.
        /// </summary>
        void CollectLights(SimMatch match)
        {
            _lightCand.Clear();
            if (Settings.BuildingEffects)
            {
                float time = (float)Raylib.GetTime();
                foreach (var b in match.Buildings)
                {
                    if (b.Destroyed || !IsBuildingVisible(b)) continue;
                    if (!InView(b.Pos.X, b.Pos.Y, b.Radius + 30f)) continue;
                    float fog = Session.Friendly(match, b.Team) ? 0f : FogAmount(b.Pos.X, b.Pos.Y);
                    if (fog > 0.5f) continue;
                    bool done = b.Complete || b.BuildTime <= 0f;
                    float s = b.Radius / NominalRadius(b.Kind);
                    var place = Place(b.Pos.X, GroundY(b.Pos.X, b.Pos.Y), b.Pos.Y, BuildingYaw(b), s);
                    if (done)
                    {
                        var anchors = Models.Anchors(b.Kind);
                        for (int i = 0; i < anchors.Length; i++)
                        {
                            var a = anchors[i];
                            if (a.Kind != FxKind.Torch && a.Kind != FxKind.Forge) continue;
                            var wp = Vector3.Transform(a.Pos, place);
                            float t = time * 1.3f + b.Id * 0.37f + i * 1.7f;
                            float flick = 0.82f + 0.1f * MathF.Sin(t * 13f) + 0.08f * MathF.Sin(t * 29f + 1.3f);
                            if (a.Kind == FxKind.Torch)
                                AddLight(wp + new Vector3(0, a.Size * s * 0.4f, 0), Math.Clamp(a.Size * s * 5f, 4f, 12f), new Vector3(1.0f, 0.56f, 0.22f) * (0.85f * flick));
                            else
                            {
                                float pulse = 0.75f + 0.25f * MathF.Sin(time * 3.1f + b.Id) * MathF.Sin(time * 1.7f + i);
                                AddLight(wp + new Vector3(0, a.Size * s * 0.5f, 0), Math.Clamp(a.Size * s * 7f, 6f, 16f), new Vector3(1.2f, 0.52f, 0.16f) * (pulse * flick));
                            }
                        }
                    }
                    float hpMul = b.MaxHp > 0f ? Math.Clamp(b.Hp / b.MaxHp, 0f, 1f) : 1f;
                    if (hpMul < 0.5f)
                    {
                        // incendio: una luce forte e tremolante sopra l'edificio
                        float k = Math.Clamp((0.5f - hpMul) * 2f, 0f, 1f);
                        float t = time * 1.6f + b.Id;
                        float flick = 0.8f + 0.12f * MathF.Sin(t * 11f) + 0.08f * MathF.Sin(t * 23f + 0.7f);
                        var top = Vector3.Transform(new Vector3(0, Models.BuildingTop(b.Kind) * 0.55f, 0), place);
                        AddLight(top, b.Radius * (1.4f + 0.8f * k), new Vector3(1.3f, 0.5f, 0.15f) * ((0.6f + 0.6f * k) * flick));
                    }
                }
                _lightCand.Sort((x, y) => x.d2.CompareTo(y.d2));
            }
            int n = Math.Min(_lightCand.Count, Models.MaxLights);
            for (int i = 0; i < n; i++) { _lightPosBuf[i] = _lightCand[i].pos; _lightColBuf[i] = _lightCand[i].col; }
            Models.SetLights(_lightPosBuf, _lightColBuf, n);
        }

        void AddLight(Vector3 p, float radius, Vector3 col)
        {
            float dx = p.X - Center.X, dz = p.Z - Center.Y;
            _lightCand.Add((dx * dx + dz * dz, new Vector4(p, radius), new Vector4(col, 1f)));
        }

        static float WallHeightMul(int level) { return level >= 3 ? 1.45f : level == 2 ? 1.22f : 1f; }

        /// <summary>Tinta del muro per livello: la palizzata è bruna (legno), pietra e mura merlate hanno il colore del modello.</summary>
        static Color WallTint(Color tint, int level)
        {
            if (level >= 2) return tint; // pietra: il colore del modello
            return new Color((int)(tint.R * 0.95f), (int)(tint.G * 0.80f), (int)(tint.B * 0.62f), 255); // palizzata: legno
        }

        /// <summary>Fiamme, bagliori e fumo degli edifici: dopo tutto l'opaco, senza scrivere la profondità (le parti trasparenti non si tagliano a vicenda).</summary>
        void DrawBuildingGlow(SimMatch match)
        {
            if (!Settings.BuildingEffects) return;
            float time = (float)Raylib.GetTime();
            Rlgl.DrawRenderBatchActive();
            Rlgl.DisableDepthMask();
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !IsBuildingVisible(b)) continue;
                if (!InView(b.Pos.X, b.Pos.Y, b.Radius + 25f)) continue;
                bool done = b.Complete || b.BuildTime <= 0f;
                float hpMul = b.MaxHp > 0f ? Math.Clamp(b.Hp / b.MaxHp, 0f, 1f) : 1f;
                if (!done && hpMul >= 0.5f) continue;
                float fog = Session.Friendly(match, b.Team) ? 0f : FogAmount(b.Pos.X, b.Pos.Y);
                float s = b.Radius / NominalRadius(b.Kind);
                var place = Place(b.Pos.X, GroundY(b.Pos.X, b.Pos.Y), b.Pos.Y, BuildingYaw(b), s);
                // nella nebbia di guerra si vede l'edificio ricordato, non quello che succede adesso: niente fumo né fiamme
                if (fog > 0.5f) continue;
                BuildingFx.DrawGlow(b.Kind, place, s, b.Radius, b.Id, time, Dim(fog), 1f - hpMul, done);
            }
            Rlgl.DrawRenderBatchActive();
            Rlgl.EnableDepthMask();
        }

        void DrawBuildingBars(SimMatch match, Controls controls)
        {
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !IsBuildingVisible(b)) continue;
                var p = ToScreenUp(b.Pos.X, b.Pos.Y, ModelHeight(b.Kind) * 1.05f);
                if (p.X < -80 || p.Y < -80 || p.X > Raylib.GetScreenWidth() + 80 || p.Y > Raylib.GetScreenHeight() + 80) continue;
                float ppm = PixelsPerMeter(b.Pos.X, b.Pos.Y);
                float bw = Math.Clamp(b.Radius * 2.2f * ppm, 26f, 120f);
                if (!b.Complete)
                {
                    float progress = b.BuildTime <= 0f ? 1f : Math.Clamp(1f - b.BuildLeft / b.BuildTime, 0f, 1f);
                    Ui.Bar(new Rectangle(p.X - bw * 0.5f, p.Y, bw, 5f), progress, new Color(240, 200, 80, 255));
                }
                else if (b.Hp < b.MaxHp - 0.5f || controls.SelectedBuilding == b.Id)
                {
                    float f = b.MaxHp > 0f ? b.Hp / b.MaxHp : 0f;
                    Ui.Bar(new Rectangle(p.X - bw * 0.5f, p.Y, bw, 5f), f, f > 0.5f ? new Color(110, 210, 110, 255) : f > 0.25f ? new Color(236, 200, 70, 255) : new Color(230, 90, 70, 255));
                }
                if ((b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera) && b.Complete)
                    for (int l = 0; l < b.Level; l++) Raylib.DrawCircleV(new Vector2(p.X - (b.Level - 1) * 4f + l * 8f, p.Y + 11f), 2.6f, Ui.Accent);
            }
        }

        // ───── Soldati ─────

        static float ModelScale(UnitClass c, UnitClass archetype)
        {
            if (GameRules.IsSiegeClass(c)) return 1.15f;
            if (c == UnitClass.CavalleriaPesante || c == UnitClass.CavalleriaLeggera || c == UnitClass.ArcieriACavallo || archetype == UnitClass.CavalleriaPesante) return 1.3f;
            return 1.7f;
        }

        // Stato visivo per soldato (posizione e direzione levigate, "in marcia" con isteresi): toglie scatti e rotazioni nervose in mischia
        struct SoldierLook { public float X, Z, Yaw, Move; public int Frame; }
        readonly Dictionary<uint, SoldierLook> _look = new Dictionary<uint, SoldierLook>();
        int _lookFrame;

        static float WrapAngle(float a) { while (a > MathF.PI) a -= MathF.PI * 2f; while (a < -MathF.PI) a += MathF.PI * 2f; return a; }

        void DrawSoldiers(SimMatch match, float alpha, Controls controls)
        {
            _lookFrame++;
            float fdt = Math.Clamp(Raylib.GetFrameTime(), 0f, 0.1f);
            float kPos = 1f - MathF.Exp(-fdt * 14f), kMove = 1f - MathF.Exp(-fdt * 5f);
            int n = Math.Min(_curN, match.SoldierCount);
            int prevCursor = 0;
            float time = (float)Raylib.GetTime();
            var map = match.Map;
            for (int i = 0; i < n; i++)
            {
                var r = match.SoldierRegiment(i);
                uint id = _curId[i];
                while (prevCursor < _prevN && _prevId[prevCursor] < id) prevCursor++;
                float x = _curX[i], z = _curZ[i];
                float mvx = 0f, mvz = 0f;
                if (prevCursor < _prevN && _prevId[prevCursor] == id)
                {
                    mvx = x - _prevX[prevCursor]; mvz = z - _prevZ[prevCursor];
                    x = _prevX[prevCursor] + mvx * alpha;
                    z = _prevZ[prevCursor] + mvz * alpha;
                }
                if (r == null || r.Alive <= 0 || !IsRegimentVisible(r)) continue;
                if (!InView(x, z, 6f)) continue;
                // Dettaglio ridotto: da lontano si disegna solo una parte delle figure
                if (Settings.UnitDetail < 2)
                {
                    float ppmD = PixelsPerMeter(x, z);
                    if (Settings.UnitDetail == 1 && ppmD < 0.9f && (id & 1) == 1) continue;
                    if (Settings.UnitDetail == 0 && ppmD < 1.6f && id % 3 != 0) continue;
                }
                float sp2 = mvx * mvx + mvz * mvz;
                bool has = _look.TryGetValue(id, out var lk);
                if (!has || MathF.Abs(lk.X - x) + MathF.Abs(lk.Z - z) > 6f) lk = new SoldierLook { X = x, Z = z, Yaw = MathF.Atan2(r.Facing.X, r.Facing.Y), Move = sp2 > 0.0025f ? 1f : 0f };
                // Posizione levigata: le piccole spinte fra vicini non si vedono più come scatti
                lk.X += (x - lk.X) * kPos; lk.Z += (z - lk.Z) * kPos;
                x = lk.X; z = lk.Z;
                // In marcia solo se si muove davvero per un po' (isteresi): niente gambe che partono e si fermano in mischia
                lk.Move += ((sp2 > 0.004f ? 1f : 0f) - lk.Move) * kMove;
                bool moving = lk.Move > 0.5f;
                // Direzione: verso il nemico vicino in combattimento, altrimenti verso dove si cammina o il fronte del reggimento;
                // gira a velocità limitata invece di saltare da un vicino all'altro
                float want;
                var foe = r.Enemy != null && r.Enemy.Alive > 0 ? r.Enemy : null;
                var eb = r.EnemyBuilding != null && !r.EnemyBuilding.Destroyed ? r.EnemyBuilding : null;
                if (foe != null && Vec2.DistanceSq(foe.Centroid, new Vec2(x, z)) < 18f * 18f) want = MathF.Atan2(foe.Centroid.X - x, foe.Centroid.Y - z);
                else if (eb != null && Vec2.Distance(eb.Pos, new Vec2(x, z)) < eb.Radius + 6f) want = MathF.Atan2(eb.Pos.X - x, eb.Pos.Y - z);
                else if (moving && sp2 > 1e-6f) want = MathF.Atan2(mvx, mvz);
                else want = MathF.Atan2(r.Facing.X, r.Facing.Y);
                float turn = WrapAngle(want - lk.Yaw);
                float maxTurn = 4.5f * fdt;
                lk.Yaw = WrapAngle(lk.Yaw + Math.Clamp(turn, -maxTurn, maxTurn));
                lk.Frame = _lookFrame;
                _look[id] = lk;
                float yaw = lk.Yaw;
                float y = map.HeightAt(x, z);
                int kind = BodyKind(r);
                // sobbalzo: passo dei fanti, galoppo dei cavalli; le macchine rotolano sulle ruote
                if (moving) y += kind == 1 ? MathF.Abs(MathF.Sin((time * 7f + id * 0.7f) * 0.5f)) * 0.3f : kind == 0 ? MathF.Abs(MathF.Sin(time * 9f + id * 0.7f)) * 0.12f : 0f;
                float s = ModelScale(r.Class, r.Archetype);
                float lunge;
                Models.HumanPose pose;
                if (kind == 1) MountedPose(r, id, moving, time, out pose, out lunge);
                else if (kind == 2) SiegePose(r, id, moving, time, out pose, out lunge);
                else HumanPose(r, id, moving, time, out pose, out lunge);
                Models.SetPose(pose);
                if (lunge != 0f) { x += MathF.Sin(yaw) * lunge; z += MathF.Cos(yaw) * lunge; }
                Models.Draw(Models.Unit(r.Class, r.Archetype, r.Team), Place(x, y, z, yaw, s), Color.White);
            }
            Models.SetAnim(0f, 0f);
            Models.SetPose(default);
            // Pulizia dei soldati non più disegnati (morti o fuori vista da un po')
            if ((_lookFrame & 255) == 0)
            {
                var gone = new List<uint>();
                foreach (var kv in _look) if (_lookFrame - kv.Value.Frame > 120) gone.Add(kv.Key);
                foreach (var g in gone) _look.Remove(g);
            }
        }

        /// <summary>Tipo di figura: 0 fante (tools/icons/humans.py), 1 cavaliere a cavallo, 2 macchina d'assedio con i serventi.</summary>
        static int BodyKind(SimRegiment r)
        {
            switch (r.Class)
            {
                case UnitClass.CavalleriaPesante: case UnitClass.CavalleriaLeggera: case UnitClass.ArcieriACavallo: return 1;
                case UnitClass.Ariete: case UnitClass.Mangano: case UnitClass.Balista: return 2;
                case UnitClass.Speciale: return r.Archetype == UnitClass.CavalleriaPesante ? 1 : 0;
                default: return 0;
            }
        }

        /// <summary>
        /// Posa di cavallo e cavaliere. In marcia il cavallo galoppa: le zampe avanzano a turno piegando il ginocchio (le posteriori
        /// il garretto) e il collo segue il passo. Il cavaliere tiene le redini con la sinistra e la lancia alta con la destra;
        /// in battaglia abbassa la lancia in resta e affonda con il busto, mentre il cavallo scalpita; l'arciere a cavallo tende l'arco.
        /// </summary>
        static void MountedPose(SimRegiment r, uint id, bool moving, float time, out Models.HumanPose p, out float lunge)
        {
            p = default;
            lunge = 0f;
            float ph = id * 0.7f;
            bool archer = r.Class == UnitClass.ArcieriACavallo;
            bool fight = r.Mode == RegimentMode.Combattimento;
            p.ShL = -0.15f; p.ElL = -0.35f;            // redini
            p.ShR = -0.1f; p.ElR = -1.2f;              // lancia alta
            if (archer) { p.ShR = -0.1f; p.ElR = -0.4f; }
            if (moving)
            {
                float w = time * 7f + ph;
                p.HorseUp = new Vector4(-0.6f * MathF.Sin(w), -0.6f * MathF.Sin(w - 0.6f), 0.5f * MathF.Sin(w - 2.4f), 0.5f * MathF.Sin(w - 3.0f));
                p.HorseLow = new Vector4(1.0f * Math.Max(0f, MathF.Cos(w)), 1.0f * Math.Max(0f, MathF.Cos(w - 0.6f)),
                    -0.7f * Math.Max(0f, MathF.Cos(w - 2.4f)), -0.7f * Math.Max(0f, MathF.Cos(w - 3.0f)));
                p.Neck = 0.12f * MathF.Sin(w + 1f);
                p.Lean = 0.1f + 0.05f * MathF.Sin(w);
            }
            else
            {
                float b = MathF.Sin(time * 0.8f + id * 1.3f);
                p.Neck = 0.06f + 0.06f * b;
                p.Lean = 0.02f * b;
            }
            if (!fight) return;
            if (archer)
            {
                float q = Frac(time * 0.55f + id * 0.37f);
                p.ShL = -1.5f; p.ElL = 0f;
                if (q < 0.15f) { float k = Smooth(q / 0.15f); p.ShR = Lerp(-0.6f, -1.45f, k); p.ElR = Lerp(-0.8f, -0.3f, k); }
                else if (q < 0.7f) { float k = Smooth((q - 0.15f) / 0.55f); p.ShR = Lerp(-1.45f, -1.15f, k); p.ElR = Lerp(-0.3f, -1.95f, k); }
                else if (q < 0.78f) { p.ShR = -1.15f; p.ElR = -1.95f; }
                else { float k = Smooth((q - 0.78f) / 0.22f); p.ShR = Lerp(-0.7f, -0.6f, k); p.ElR = Lerp(-1.2f, -0.8f, k); }
                p.Lean -= 0.08f;
                return;
            }
            // lancia in resta: carica all'indietro, affondo con il busto, ritorno
            float t = Frac(time * 0.9f + id * 0.37f);
            float a;
            if (t < 0.5f) a = -Smooth(t / 0.5f);
            else if (t < 0.62f) a = -1f + 2f * Smooth((t - 0.5f) / 0.12f);
            else a = 1f - Smooth((t - 0.62f) / 0.38f);
            // la lancia resta quasi orizzontale (spalla + gomito costante) mentre la mano va avanti nell'affondo
            p.ShR = 0.25f - 0.35f * a; p.ElR = -0.15f - p.ShR;
            p.Lean = 0.15f + 0.2f * a;
            p.ShL = -0.3f; p.ElL = -0.4f;
            if (!moving)
            {
                // il cavallo scalpita con un anteriore e alza la testa nel colpo
                float k = MathF.Sin(time * 5f + ph);
                p.HorseUp = new Vector4(-0.5f * Math.Max(0f, k), 0f, 0.05f, 0.05f);
                p.HorseLow = new Vector4(0.9f * Math.Max(0f, k), 0f, 0f, 0f);
                p.Neck = -0.15f * Math.Max(0f, a) + 0.05f;
            }
            lunge = (a > 0f ? a * 1.6f : a * 0.4f) * 1.4f;
        }

        /// <summary>
        /// Posa di una macchina d'assedio: le ruote girano in marcia e i serventi spingono. In battaglia l'ariete tira indietro la trave
        /// e la scaglia in avanti, il mangano abbassa il braccio caricando il contrappeso (i serventi tirano le funi) e lo libera di scatto,
        /// la balista punta in alto e rincula al tiro.
        /// </summary>
        static void SiegePose(SimRegiment r, uint id, bool moving, float time, out Models.HumanPose p, out float lunge)
        {
            p = default;
            lunge = 0f;
            float ph = id * 0.7f;
            bool fight = r.Mode == RegimentMode.Combattimento;
            // serventi: in marcia spingono, fermi stanno pronti
            if (moving)
            {
                float w = time * 9f + ph, sw = MathF.Sin(w), cw = MathF.Cos(w);
                p.HipL = -0.5f * sw; p.HipR = 0.5f * sw;
                p.KneeL = 0.1f + 0.8f * MathF.Pow(Math.Max(0f, cw), 1.5f);
                p.KneeR = 0.1f + 0.8f * MathF.Pow(Math.Max(0f, -cw), 1.5f);
                p.ShL = p.ShR = -1.3f; p.ElL = p.ElR = -0.3f; p.Lean = 0.35f;
                p.Wheel = time * 4f;
            }
            else
            {
                float b = MathF.Sin(time * 1.3f + id * 1.7f);
                p.ShL = -0.2f + 0.03f * b; p.ShR = -0.2f - 0.03f * b; p.ElL = p.ElR = -0.3f; p.Lean = 0.02f * b;
            }
            if (!fight) return;
            switch (r.Class)
            {
                case UnitClass.Ariete:
                {
                    float q = Frac(time * 0.6f + id * 0.37f);
                    float a = q < 0.6f ? Smooth(q / 0.6f) : q < 0.7f ? 1f - 1.7f * Smooth((q - 0.6f) / 0.1f) : -0.7f + 0.7f * Smooth((q - 0.7f) / 0.3f);
                    p.Arm = 0.09f * a;                 // positivo = trave indietro
                    p.ShL = p.ShR = -1.2f - 0.3f * Math.Max(0f, -a); p.ElL = p.ElR = -0.4f; p.Lean = 0.3f - 0.15f * a;
                    if (!moving) { p.HipL = -0.4f; p.HipR = 0.35f; p.KneeL = 0.35f; p.KneeR = 0.3f; }
                    break;
                }
                case UnitClass.Mangano:
                {
                    float q = Frac(time * 0.22f + id * 0.37f);
                    float load = q < 0.75f ? Smooth(q / 0.75f) : q < 0.8f ? 1f - 1.1f * Smooth((q - 0.75f) / 0.05f) : -0.1f + 0.1f * Smooth((q - 0.8f) / 0.2f);
                    p.Arm = -2.5f * load;
                    float haul = q < 0.75f ? MathF.Sin(q * 40f) : 0f; // tirano le funi a strappi
                    p.ShL = p.ShR = -1.8f + 0.5f * haul; p.ElL = p.ElR = -0.3f; p.Lean = 0.1f - 0.15f * haul;
                    if (!moving) { p.HipL = -0.3f; p.HipR = 0.3f; p.KneeL = 0.3f; p.KneeR = 0.3f; }
                    break;
                }
                case UnitClass.Balista:
                {
                    float q = Frac(time * 0.4f + id * 0.37f);
                    float kick = q > 0.85f ? MathF.Sin((q - 0.85f) / 0.15f * MathF.PI) : 0f;
                    p.Arm = -0.1f + 0.18f * kick;      // negativo = punta in alto
                    p.ShL = p.ShR = -1.1f - 0.2f * kick; p.ElL = p.ElR = -0.5f; p.Lean = 0.2f - 0.1f * kick;
                    if (!moving) { p.HipL = -0.3f; p.HipR = 0.3f; p.KneeL = 0.3f; p.KneeR = 0.3f; }
                    break;
                }
            }
        }

        /// <summary>
        /// Posa di un fante articolato. Camminata: passi alterni con il ginocchio che si piega mentre la gamba avanza, braccia
        /// che oscillano in controfase, busto appena in avanti. Mischia con la spada: scudo alzato davanti, spada caricata sopra
        /// la testa e calata in un fendente con il busto e un passo avanti. Picca: affondi. Arco: alza l'arco, incocca, tende fino
        /// al viso, rilascia. Balestra: mira a braccio teso, rinculo. Ogni soldato è sfasato dagli altri.
        /// </summary>
        static void HumanPose(SimRegiment r, uint id, bool moving, float time, out Models.HumanPose p, out float lunge)
        {
            p = default;
            lunge = 0f;
            float ph = id * 0.7f;
            bool shield = r.Class == UnitClass.FanteriaPesante || r.Class == UnitClass.FanteriaLeggera;
            bool fight = r.Mode == RegimentMode.Combattimento;
            if (moving)
            {
                float w = time * 9f + ph, sw = MathF.Sin(w), cw = MathF.Cos(w);
                p.HipL = -0.55f * sw; p.HipR = 0.55f * sw;
                p.KneeL = 0.1f + 0.9f * MathF.Pow(Math.Max(0f, cw), 1.5f);
                p.KneeR = 0.1f + 0.9f * MathF.Pow(Math.Max(0f, -cw), 1.5f);
                p.ShL = 0.4f * sw; p.ShR = -0.4f * sw;
                p.ElL = -0.3f - 0.15f * Math.Max(0f, -sw); p.ElR = -0.3f - 0.15f * Math.Max(0f, sw);
                p.Lean = 0.1f;
                // in marcia lo scudo resta davanti al corpo e la picca dritta
                if (shield) { p.ShL = -0.3f + 0.08f * sw; p.ElL = -0.7f; }
                if (r.Class == UnitClass.Picchieri) { p.ShR = -0.05f * sw; p.ElR = -0.58f; }
                if (r.Class == UnitClass.Balestrieri) { p.ShR = -0.15f; p.ElR = -1.0f; p.ShL = -0.2f; p.ElL = -0.6f; }
            }
            else
            {
                // a riposo: respiro, peso un po' spostato
                float b = MathF.Sin(time * 1.3f + id * 1.7f);
                p.Lean = 0.02f * b; p.HipL = -0.05f; p.HipR = 0.05f; p.KneeL = 0.08f; p.KneeR = 0.05f;
                p.ShL = 0.03f * b; p.ShR = -0.03f * b; p.ElL = -0.2f; p.ElR = -0.2f;
                // scudo verticale davanti al fianco (spalla + gomito = -1, vedi SHIELD_TILT in humans.py); picca in verticale
                if (shield) { p.ShL = -0.3f; p.ElL = -0.7f; }
                if (r.Class == UnitClass.Picchieri) { p.ShR = 0f; p.ElR = -0.58f; }
                // balestra imbracciata bassa davanti al corpo, non trascinata per terra
                if (r.Class == UnitClass.Balestrieri) { p.ShR = -0.15f; p.ElR = -1.0f; p.ShL = -0.2f; p.ElL = -0.6f; }
            }
            if (!fight) return;
            if (!moving) { p.HipL = -0.35f; p.HipR = 0.3f; p.KneeL = 0.3f; p.KneeR = 0.35f; p.Lean = 0.12f; }
            switch (r.Class)
            {
                case UnitClass.Arcieri:
                {
                    float q = Frac(time * 0.55f + id * 0.37f);
                    p.ShL = -1.5f; p.ElL = 0f;
                    if (q < 0.15f) { float k = Smooth(q / 0.15f); p.ShR = Lerp(-0.6f, -1.45f, k); p.ElR = Lerp(-0.8f, -0.3f, k); } // incocca
                    else if (q < 0.7f) { float k = Smooth((q - 0.15f) / 0.55f); p.ShR = Lerp(-1.45f, -1.15f, k); p.ElR = Lerp(-0.3f, -1.95f, k); } // tende
                    else if (q < 0.78f) { p.ShR = -1.15f; p.ElR = -1.95f; } // mira
                    else { float k = Smooth((q - 0.78f) / 0.22f); p.ShR = Lerp(-0.7f, -0.6f, k); p.ElR = Lerp(-1.2f, -0.8f, k); p.Lean -= 0.05f * (1f - k); } // rilascio
                    p.Lean -= 0.1f;
                    break;
                }
                case UnitClass.Balestrieri:
                {
                    float q = Frac(time * 0.4f + id * 0.37f);
                    float kick = q > 0.85f ? MathF.Sin((q - 0.85f) / 0.15f * MathF.PI) : 0f;
                    p.ShR = -1.5f - 0.35f * kick; p.ElR = 0f;
                    p.ShL = -1.35f - 0.3f * kick; p.ElL = -0.35f;
                    p.Lean = 0.05f - 0.12f * kick;
                    break;
                }
                case UnitClass.Picchieri:
                {
                    float q = Frac(time * 1.0f + id * 0.37f);
                    float a = q < 0.5f ? -Smooth(q / 0.5f) : q < 0.62f ? -1f + 2f * Smooth((q - 0.5f) / 0.12f) : 1f - Smooth((q - 0.62f) / 0.38f);
                    // picca abbassata in orizzontale sotto il braccio, la sinistra davanti la guida; l'affondo è il passo del corpo
                    p.ShR = 0.9f - 0.15f * a; p.ElR = 0f;
                    p.ShL = -0.6f - 0.2f * a; p.ElL = -0.6f;
                    p.Lean = 0.15f + 0.15f * a;
                    lunge = a > 0f ? a * 1.0f : a * 0.3f;
                    break;
                }
                default:
                {
                    // spada: carica sopra la testa, fendente in avanti con busto e passo, ritorno in guardia
                    float q = Frac(time * 1.1f + id * 0.37f);
                    float sh, el, lean, a;
                    if (q < 0.45f) { float k = Smooth(q / 0.45f); sh = Lerp(-0.7f, -2.6f, k); el = Lerp(-0.4f, -0.6f, k); lean = Lerp(0.12f, -0.05f, k); a = -k; }
                    else if (q < 0.58f) { float k = Smooth((q - 0.45f) / 0.13f); sh = Lerp(-2.6f, -0.5f, k); el = Lerp(-0.6f, -0.1f, k); lean = Lerp(-0.05f, 0.4f, k); a = -1f + 2f * k; }
                    else { float k = Smooth((q - 0.58f) / 0.42f); sh = Lerp(-0.5f, -0.7f, k); el = Lerp(-0.1f, -0.4f, k); lean = Lerp(0.4f, 0.12f, k); a = 1f - k; }
                    p.ShR = sh; p.ElR = el; p.Lean = lean;
                    if (shield) { p.ShL = -0.45f; p.ElL = -0.6f; }
                    else { p.ShL = -0.1f; p.ElL = -0.2f; }
                    if (!moving) { p.HipL = -0.35f - 0.25f * Math.Max(0f, a); p.KneeL = 0.3f + 0.2f * Math.Max(0f, a); }
                    lunge = a > 0f ? a * 1.2f : a * 0.3f;
                    break;
                }
            }
        }

        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        static float Frac(float v) { return v - MathF.Floor(v); }
        static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }

        // ───── Proiettili ─────

        void DrawProjectiles(SimMatch match)
        {
            int n = match.ProjectileCount;
            for (int i = 0; i < n; i++)
            {
                if (!match.GetProjectile(i, out float x, out float h, out float z, out float vx, out float vy, out float vz, out bool heavy)) continue;
                if (FogActive && !match.IsVisibleTo(Session.PlayerTeam, new Vec2(x, z), 20f)) continue;
                float y = GroundY(x, z) + h;
                if (heavy) { Models.Draw(Models.StoneMesh, Matrix4x4.CreateTranslation(x, y, z), Color.White); continue; }
                float horiz = MathF.Sqrt(vx * vx + vz * vz);
                float yaw = horiz > 0.001f ? MathF.Atan2(vx, vz) : 0f;
                float pitch = MathF.Atan2(vy, Math.Max(0.001f, horiz));
                var m = Matrix4x4.CreateScale(1.6f) * Matrix4x4.CreateRotationX(-pitch) * Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(x, y, z);
                Models.Draw(Models.ArrowMesh, m, Color.White);
            }
        }

        // ───── Selezione, ordini, punto di raduno ─────

        void DrawGroundMarks(SimMatch match, Controls controls)
        {
            foreach (var r in match.Regiments)
            {
                if (r.Alive <= 0 || !IsRegimentVisible(r)) continue;
                bool selected = controls.Selected.Contains(r.Id);
                if (!selected) continue;
                bool single = r.Alive <= 1;
                float rad = single ? 2.2f : RegimentRadius(r);
                GroundRing(r.Centroid.X, r.Centroid.Y, rad, rad + (single ? 0.6f : 1.4f), Ui.Accent, single ? 24 : 64);
                if (r.Team == Session.PlayerTeam && r.Order.Active)
                {
                    var d = r.Order.Destination;
                    GroundLine(r.Centroid, d, 0.9f, new Color(255, 230, 120, 150));
                    GroundRing(d.X, d.Y, 3.0f, 4.2f, Ui.Accent, 20);
                }
            }
            double age = Raylib.GetTime() - controls.OrderMarkTime;
            if (age < 0.7)
            {
                float k = (float)(age / 0.7);
                var col = controls.OrderMarkAttack ? new Color(255, 90, 70, (int)(230 * (1f - k))) : new Color(120, 255, 140, (int)(230 * (1f - k)));
                float rr = 2f + 6f * k;
                GroundRing(controls.OrderMark.X, controls.OrderMark.Y, rr, rr + 1.2f, col, 28, 0.9f);
            }
            // Raduno: si vede solo quello degli edifici selezionati, con una linea tratteggiata dall'edificio alla bandiera
            if (Session.Human(match))
                foreach (var rb in controls.SelectedSameKind(match))
                {
                    if (!rb.HasRally || rb.Team != Session.PlayerTeam) continue;
                    var rp = rb.Rally;
                    Models.Draw(Models.Banner(Session.PlayerTeam), Place(rp.X, GroundY(rp.X, rp.Y), rp.Y, 0f, 1.2f), Color.White);
                    float len = Vec2.Distance(rb.Pos, rp);
                    int seg = Math.Max(1, (int)(len / 3f));
                    for (int s = 0; s < seg; s += 2)
                    {
                        var a = rb.Pos + (rp - rb.Pos) * (s / (float)seg); var e = rb.Pos + (rp - rb.Pos) * Math.Min(1f, (s + 1) / (float)seg);
                        Raylib.DrawLine3D(new Vector3(a.X, GroundY(a.X, a.Y) + 0.3f, a.Y), new Vector3(e.X, GroundY(e.X, e.Y) + 0.3f, e.Y), new Color(120, 255, 140, 200));
                    }
                }
        }

        public static string ClassTag(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaPesante: return "FP";
                case UnitClass.FanteriaLeggera: return "FL";
                case UnitClass.Picchieri: return "PI";
                case UnitClass.Arcieri: return "AR";
                case UnitClass.Balestrieri: return "BA";
                case UnitClass.CavalleriaPesante: return "CP";
                case UnitClass.CavalleriaLeggera: return "CL";
                case UnitClass.ArcieriACavallo: return "AC";
                case UnitClass.Speciale: return "SP";
                case UnitClass.Ariete: return "AT";
                case UnitClass.Mangano: return "MG";
                case UnitClass.Balista: return "BL";
                default: return "??";
            }
        }

        void DrawRegimentTags(SimMatch match, Controls controls)
        {
            foreach (var r in match.Regiments)
            {
                if (r.Alive <= 0 || !IsRegimentVisible(r)) continue;
                // Soldati singoli: niente etichetta (decine di cartellini coprirebbero la vista); l'anello di selezione basta
                if (r.Alive <= 1 && r.MaxSoldiers <= 1) continue;
                var c = ToScreenUp(r.Centroid.X, r.Centroid.Y, 7f);
                if (c.X < -80 || c.Y < -80 || c.X > Raylib.GetScreenWidth() + 80 || c.Y > Raylib.GetScreenHeight() + 80) continue;
                var team = Session.ColorOf(r.Team);
                bool selected = controls.Selected.Contains(r.Id);
                string tag = ClassTag(r.Class);
                string num = r.Alive.ToString();
                bool compact = PixelsPerMeter(r.Centroid.X, r.Centroid.Y) < (Settings.RegimentTags == 1 ? 1.6f : 0.7f) && !selected;
                if (compact)
                {
                    Raylib.DrawPoly(c, 4, 6f, 45f, new Color((byte)0, (byte)0, (byte)0, (byte)200));
                    Raylib.DrawPoly(c, 4, 4.8f, 45f, team);
                    continue;
                }
                // Etichetta del reggimento: segue la dimensione dei caratteri scelta
                float ts = 12f * Ui.Scale, lh = 4f + ts;
                float w = Ui.Measure(tag + " " + num, ts) + 10f;
                float top = c.Y - lh - 2f;
                var rect = new Rectangle(c.X - w * 0.5f, top, w, lh);
                Raylib.DrawRectangleRec(rect, new Color(team.R, team.G, team.B, (byte)230));
                Raylib.DrawRectangleLinesEx(rect, 1f, selected ? Ui.Accent : new Color((byte)0, (byte)0, (byte)0, (byte)200));
                Ui.LabelCenter(tag + " " + num, c.X, top + 1f, ts, Color.White);
                float f = r.MaxSoldiers > 0 ? (float)r.Alive / r.MaxSoldiers : 0f;
                Ui.Bar(new Rectangle(rect.X, rect.Y + lh + 1f, rect.Width, 3f), f, f > 0.5f ? new Color(110, 210, 110, 255) : f > 0.25f ? new Color(236, 200, 70, 255) : new Color(230, 90, 70, 255));
                if (r.Mode == RegimentMode.Combattimento)
                {
                    var cc = new Color(255, 240, 200, 235);
                    float cx = rect.X + rect.Width + 8f, cy = top + 8f;
                    Raylib.DrawLineEx(new Vector2(cx - 5, cy - 5), new Vector2(cx + 5, cy + 5), 2.2f, cc);
                    Raylib.DrawLineEx(new Vector2(cx - 5, cy + 5), new Vector2(cx + 5, cy - 5), 2.2f, cc);
                }
            }
        }

        void DrawGallery()
        {
            for (int c = 0; c < UnitClasses.Count; c++)
                for (int t = 0; t < 2; t++)
                {
                    float x = -66f + c * 12f, z = t * 16f;
                    var cls = (UnitClass)c;
                    var arch = cls == UnitClass.Speciale ? UnitClass.CavalleriaPesante : cls;
                    Models.SetPose(GalleryPose(cls, arch));
                    Models.Draw(Models.Unit(cls, arch, t), Place(x, GroundY(x, z), z, 0.4f, ModelScale(cls, arch)), Color.White);
                }
            Models.SetPose(default);
            int k = 0;
            foreach (BuildingKind bk in Enum.GetValues(typeof(BuildingKind)))
            {
                float x = -110f + k * 30f, z = -50f;
                Models.Draw(Models.Building(bk, 0), Place(x, GroundY(x, z), z, 0.5f, 1f), Color.White);
                k++;
            }
        }

        /// <summary>Posa a riposo per la galleria dei modelli (la stessa di un reparto fermo fuori combattimento).</summary>
        static Models.HumanPose GalleryPose(UnitClass cls, UnitClass arch)
        {
            var p = new Models.HumanPose();
            bool mounted = cls == UnitClass.CavalleriaPesante || cls == UnitClass.CavalleriaLeggera || cls == UnitClass.ArcieriACavallo
                || (cls == UnitClass.Speciale && arch == UnitClass.CavalleriaPesante);
            if (mounted)
            {
                p.ShL = -0.15f; p.ElL = -0.35f; p.ShR = -0.1f; p.ElR = cls == UnitClass.ArcieriACavallo ? -0.4f : -1.2f; p.Neck = 0.06f;
                return p;
            }
            p.HipL = -0.05f; p.HipR = 0.05f; p.KneeL = 0.08f; p.KneeR = 0.05f; p.ElL = -0.2f; p.ElR = -0.2f;
            if (cls == UnitClass.FanteriaPesante || cls == UnitClass.FanteriaLeggera) { p.ShL = -0.3f; p.ElL = -0.7f; }
            if (cls == UnitClass.Picchieri) { p.ShR = 0f; p.ElR = -0.58f; }
            if (cls == UnitClass.Balestrieri) { p.ShR = -0.15f; p.ElR = -1.0f; p.ShL = -0.2f; p.ElL = -0.6f; }
            return p;
        }

        // ───── Anteprima di costruzione ─────

        void DrawGhost(SimMatch match)
        {
            if (GhostKind < 0) return;
            var kind = (BuildingKind)GhostKind;
            float r = GameRules.BuildingRadiusOf(kind);
            var col = GhostValid ? new Color(120, 255, 130, 255) : new Color(255, 100, 90, 255);
            float y = GroundY(GhostPos.X, GhostPos.Y);
            GroundRing(GhostPos.X, GhostPos.Y, r - 1.0f, r, col, 48);
            GroundRect(GhostPos.X - r, GhostPos.Y - r, GhostPos.X + r, GhostPos.Y + r, new Color((int)col.R, (int)col.G, (int)col.B, 60), 3, 0.5f);
            var tint = GhostValid ? new Color(190, 255, 190, 170) : new Color(255, 170, 160, 170);
            float yaw = Session.PlayerTeam % 2 == 0 ? MathF.PI * 0.5f : -MathF.PI * 0.5f;
            Models.Draw(Models.Building(kind, Session.PlayerTeam), Place(GhostPos.X, y, GhostPos.Y, yaw, r / NominalRadius(kind)), tint);
            // Granaio: gli 8 posti delle fattorie che avrà attorno (giallo = utilizzabile, rosso = terreno o edificio che lo impedisce)
            if (kind == BuildingKind.Granaio)
                foreach (var s in SimMatch.FarmSlotsOf(kind, GhostPos)) FarmSlotMark(match, s, FarmSlotUsable(match, s) ? new Color(255, 225, 120, 200) : new Color(255, 110, 90, 150));
            // Fattoria: tutti i posti liberi attorno ai propri granai e al Municipio
            if (kind == BuildingKind.Fattoria)
                foreach (var b in match.Buildings)
                    if (b.Team == Session.PlayerTeam && !b.Destroyed && (b.Kind == BuildingKind.Granaio || b.Kind == BuildingKind.Municipio))
                        foreach (var s in SimMatch.FarmSlotsOf(b.Kind, b.Pos))
                            if (FarmSlotUsable(match, s) && Vec2.DistanceSq(s, GhostPos) > 1f) FarmSlotMark(match, s, new Color(255, 225, 120, 150));
        }

        /// <summary>Posto fattoria su terreno libero e piano, senza edifici sopra.</summary>
        static bool FarmSlotUsable(SimMatch match, Vec2 s)
        {
            float fr = GameRules.BuildingRadiusOf(BuildingKind.Fattoria);
            if (match.Map.IsBlockedAt(s.X, s.Y)) return false;
            for (int k = 0; k < 4; k++) if (match.Map.IsBlockedAt(s.X + ((k & 1) == 0 ? -fr : fr), s.Y + ((k & 2) == 0 ? -fr : fr))) return false;
            match.Map.GradientAt(s.X, s.Y, out float gx, out float gz);
            if (gx * gx + gz * gz > 0.30f * 0.30f) return false;
            return !match.FarmSlotTaken(s);
        }

        /// <summary>Contorno di un posto fattoria a terra, con un velo leggero dentro.</summary>
        void FarmSlotMark(SimMatch match, Vec2 s, Color col)
        {
            float fr = GameRules.BuildingRadiusOf(BuildingKind.Fattoria) * 0.92f;
            GroundRect(s.X - fr, s.Y - fr, s.X + fr, s.Y + fr, new Color((int)col.R, (int)col.G, (int)col.B, 45), 3, 0.4f);
            float t = 0.7f;
            GroundRect(s.X - fr, s.Y - fr, s.X + fr, s.Y - fr + t, col, 3, 0.45f);
            GroundRect(s.X - fr, s.Y + fr - t, s.X + fr, s.Y + fr, col, 3, 0.45f);
            GroundRect(s.X - fr, s.Y - fr, s.X - fr + t, s.Y + fr, col, 3, 0.45f);
            GroundRect(s.X + fr - t, s.Y - fr, s.X + fr, s.Y + fr, col, 3, 0.45f);
        }
    }
}
