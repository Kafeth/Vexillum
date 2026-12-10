using System;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    public enum FxKind : byte { Smoke = 0, SmokeDark = 1, Flag = 2, Torch = 3, Saw = 4, Sails = 5, Forge = 6, Armillary = 7, WaterWheel = 8 }

    /// <summary>Punto di aggancio di un'animazione, letto in coda al modello .vxm (tools/icons/game_buildings.py).</summary>
    public struct FxAnchor
    {
        public FxKind Kind;
        /// <summary>Posizione in coordinate del modello (prima della scala e della rotazione dell'edificio).</summary>
        public Vector3 Pos;
        /// <summary>Dimensione di riferimento, in unità del modello.</summary>
        public float Size;
    }

    /// <summary>
    /// Parti animate degli edifici: fumo dai comignoli, bandiere al vento, torce che tremolano, bagliore della fucina,
    /// pale del mulino, lama della segheria, sfera armillare dell'università; fiamme e fumo nero sugli edifici danneggiati.
    /// Tutto con poche mesh condivise: nessuna mesh si ricostruisce durante il gioco.
    /// </summary>
    public static class BuildingFx
    {
        const int FlagFrames = 10;
        const int Puffs = 7;
        static readonly Mesh[,] _flag = new Mesh[FlagFrames, SimSettings.MaxPlayers];
        static Mesh _puff, _flameOuter, _flameInner, _glow, _sails, _saw, _armillary;
        static Material _unlit;
        static bool _ready;

        // Vento: direzione fissa nel mondo (le bandiere e il fumo vanno da questa parte)
        static readonly Vector2 Wind = Vector2.Normalize(new Vector2(0.85f, -0.35f));
        static readonly float WindYaw = MathF.Atan2(-Wind.Y, Wind.X);

        public static void Init()
        {
            try
            {
                _unlit = Raylib.LoadMaterialDefault();
                for (int t = 0; t < 2; t++) BuildFlags(t);
                var b = new MeshBuilder(); b.Sphere(0, 0, 0, 1f, Color.White, 3, 7); _puff = b.Build();
                b = new MeshBuilder(); b.Cylinder(0, 0, 0, 1f, 0f, 1f, 6, new Color(255, 120, 30, 255), false); b.Cylinder(0, 0, 0, 1f, 1f, 0.01f, 6, new Color(255, 120, 30, 255)); _flameOuter = b.Build();
                b = new MeshBuilder(); b.Cylinder(0, 0, 0, 1f, 0f, 1f, 5, new Color(255, 230, 120, 255), false); _flameInner = b.Build();
                b = new MeshBuilder(); b.Sphere(0, 0, 0, 1f, new Color(255, 150, 50, 255), 3, 8); _glow = b.Build();
                _sails = BuildSails();
                _saw = BuildSaw();
                _armillary = BuildArmillary();
                _ready = true;
            }
            catch (Exception) { _ready = false; }
        }

        // ───── Mesh ─────

        /// <summary>Drappo lungo 1 (asse +X) e alto 0,62 (verso -Y dall'aggancio), increspato da un'onda di fase data.</summary>
        static readonly bool[] _flagBuilt = new bool[SimSettings.MaxPlayers];
        static void BuildFlags(int t)
        {
            _flagBuilt[t] = true;
            for (int f = 0; f < FlagFrames; f++) _flag[f, t] = BuildFlag(Session.ColorOf(t), f * MathF.PI * 2f / FlagFrames);
        }

        static Mesh BuildFlag(Color team, float phase)
        {
            var b = new MeshBuilder();
            const int nx = 8, ny = 3;
            const float len = 1f, h = 0.62f;
            var dark = MeshBuilder.Mix(team, Color.Black, 0.25f);
            var gold = new Color(244, 200, 64, 255);
            Vector3 P(int i, int j)
            {
                float u = i / (float)nx, v = j / (float)ny;
                float amp = 0.10f * u + 0.015f;
                float z = MathF.Sin(u * 7.5f - phase) * amp;
                float sag = u * u * 0.06f;
                return new Vector3(u * len * (1f - 0.04f * MathF.Cos(u * 7.5f - phase)), -v * h - sag, z);
            }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < ny; j++)
                {
                    var a = P(i, j); var c = P(i + 1, j); var d = P(i + 1, j + 1); var e = P(i, j + 1);
                    var n = Vector3.Normalize(Vector3.Cross(c - a, e - a));
                    // fascia centrale più scura e bordo dorato all'estremità: la bandiera si legge anche piccola
                    var col = j == 1 && i > 0 && i < nx - 1 ? dark : team;
                    if (i == nx - 1) col = gold;
                    b.Quad(a, c, d, e, n, col);
                }
            return b.Build();
        }

        static Mesh BuildSails()
        {
            // Quattro pale a traliccio con tela, nel piano YZ (asse di rotazione X del modello). Raggio 1.
            var b = new MeshBuilder();
            var wood = new Color(110, 78, 48, 255);
            var cloth = new Color(236, 226, 200, 255);
            b.Push(); b.RotateZ(MathF.PI * 0.5f); b.Cylinder(0, -0.08f, 0, 0.09f, 0.09f, 0.16f, 6, wood); b.Pop();
            for (int k = 0; k < 4; k++)
            {
                b.Push(); b.RotateX(k * MathF.PI * 0.5f);
                b.Box(0, 0.05f, 0, 0.05f, 1.0f, 0.06f, wood);
                b.Box(0.01f, 0.22f, 0.09f, 0.02f, 0.76f, 0.18f, cloth);
                for (int r = 0; r < 4; r++) b.Box(0.02f, 0.3f + r * 0.2f, 0.09f, 0.03f, 0.025f, 0.2f, wood);
                b.Pop();
            }
            return b.Build();
        }

        static Mesh BuildSaw()
        {
            // Lama circolare con denti, nel piano XY (asse Z). Raggio 1.
            var b = new MeshBuilder();
            var steel = new Color(196, 202, 212, 255);
            b.Push(); b.RotateX(MathF.PI * 0.5f);
            b.Cylinder(0, -0.02f, 0, 0.92f, 0.92f, 0.04f, 16, steel);
            b.Cylinder(0, -0.05f, 0, 0.2f, 0.2f, 0.1f, 8, new Color(80, 84, 92, 255));
            b.Pop();
            for (int k = 0; k < 16; k++)
            {
                b.Push(); b.RotateZ(k * MathF.PI * 2f / 16f);
                b.Box(0.96f, -0.07f, 0f, 0.14f, 0.14f, 0.04f, steel);
                b.Pop();
            }
            return b.Build();
        }

        static Mesh BuildArmillary()
        {
            // Tre anelli dorati incrociati attorno a un globo blu. Raggio 1.
            var b = new MeshBuilder();
            var gold = new Color(240, 196, 70, 255);
            const int seg = 16;
            for (int ring = 0; ring < 3; ring++)
            {
                b.Push();
                if (ring == 1) b.RotateX(MathF.PI * 0.5f);
                if (ring == 2) { b.RotateZ(0.41f); b.RotateX(MathF.PI * 0.5f); b.RotateY(MathF.PI * 0.5f); }
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * MathF.PI * 2f / seg, a1 = (i + 1) * MathF.PI * 2f / seg;
                    b.Beam(new Vector3(MathF.Cos(a0), 0, MathF.Sin(a0)), new Vector3(MathF.Cos(a1), 0, MathF.Sin(a1)), 0.09f, gold);
                }
                b.Pop();
            }
            b.Sphere(0, 0, 0, 0.42f, new Color(70, 110, 200, 255), 3, 8);
            b.Beam(new Vector3(0, -1.15f, 0), new Vector3(0, 1.15f, 0), 0.06f, gold);
            return b.Build();
        }

        // ───── Disegno ─────

        static float Frac(float x) { return x - MathF.Floor(x); }

        static unsafe void DrawUnlit(Mesh mesh, Matrix4x4 m, Color tint)
        {
            _unlit.Maps[(int)MaterialMapIndex.Albedo].Color = tint;
            Raylib.DrawMesh(mesh, _unlit, Matrix4x4.Transpose(m));
        }

        /// <summary>
        /// Parti opache animate (bandiere, pale, lama, sfera armillare). place: matrice dell'edificio (scala, rotazione, posizione);
        /// s: scala dell'edificio; seed: per sfasare edifici uguali.
        /// </summary>
        public static void DrawSolid(BuildingKind kind, int team, Matrix4x4 place, float s, int seed, float time, Color tint)
        {
            if (!_ready) return;
            var anchors = Models.Anchors(kind);
            for (int i = 0; i < anchors.Length; i++)
            {
                var a = anchors[i];
                var at = Matrix4x4.CreateTranslation(a.Pos) * place;
                switch (a.Kind)
                {
                    case FxKind.Flag:
                    {
                        // la bandiera segue il vento del mondo, non la rotazione dell'edificio
                        var wp = Vector3.Transform(a.Pos, place);
                        int f = (int)(time * 9f + seed * 3 + i) % FlagFrames;
                        float sway = MathF.Sin(time * 0.7f + seed) * 0.18f;
                        float size = a.Size * s * 1.35f;
                        var m = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(WindYaw + sway) * Matrix4x4.CreateTranslation(wp);
                        int ft = Math.Clamp(team, 0, SimSettings.MaxPlayers - 1);
                        if (!_flagBuilt[ft]) BuildFlags(ft);
                        Models.Draw(_flag[f, ft], m, tint);
                        break;
                    }
                    case FxKind.Sails:
                    {
                        var m = Matrix4x4.CreateScale(a.Size * 2.0f) * Matrix4x4.CreateRotationX(time * 0.9f + seed) * at;
                        Models.Draw(_sails, m, tint);
                        break;
                    }
                    case FxKind.Saw:
                    {
                        var m = Matrix4x4.CreateScale(a.Size) * Matrix4x4.CreateRotationZ(-time * 9f) * at;
                        Models.Draw(_saw, m, tint);
                        break;
                    }
                    case FxKind.Armillary:
                    {
                        var m = Matrix4x4.CreateScale(a.Size * 0.42f) * Matrix4x4.CreateRotationY(time * 0.6f + seed) * at;
                        Models.Draw(_armillary, m, tint);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Parti luminose e trasparenti (fiamme, bagliori, fumo): vanno disegnate dopo tutto il resto, con la scrittura della profondità spenta.
        /// damage: 0 = intatto, 1 = distrutto (fiamme e fumo nero oltre metà danno).
        /// </summary>
        public static void DrawGlow(BuildingKind kind, Matrix4x4 place, float s, float radius, int seed, float time, Color tint, float damage, bool smoke)
        {
            if (!_ready) return;
            var anchors = Models.Anchors(kind);
            float fogK = tint.R / 255f;
            for (int i = 0; i < anchors.Length; i++)
            {
                var a = anchors[i];
                var wp = Vector3.Transform(a.Pos, place);
                switch (a.Kind)
                {
                    case FxKind.Torch:
                        Flame(wp, a.Size * s * 0.32f, time * 1.3f + seed * 0.37f + i * 1.7f, fogK);
                        break;
                    case FxKind.Forge:
                    {
                        float pulse = 0.75f + 0.25f * MathF.Sin(time * 3.1f + seed) * MathF.Sin(time * 1.7f + i);
                        float r = a.Size * s * 0.55f;
                        var m = Matrix4x4.CreateScale(r, r * 0.35f, r) * Matrix4x4.CreateTranslation(wp);
                        DrawUnlit(_glow, m, new Color((int)(255 * fogK), (int)(140 * pulse * fogK), (int)(40 * pulse * fogK), (int)(150 * pulse)));
                        Flame(wp, a.Size * s * 0.45f, time * 1.1f + seed, fogK);
                        break;
                    }
                    case FxKind.Smoke:
                    case FxKind.SmokeDark:
                        if (smoke) Smoke(wp, a.Size * s * 0.5f, a.Kind == FxKind.SmokeDark, time, seed + i * 13, fogK, 1f);
                        break;
                }
            }
            if (damage > 0.5f)
            {
                // edificio in fiamme: focolai sul tetto e colonna di fumo nero, più forti quanto più è danneggiato
                float top = Models.BuildingTop(kind);
                float k = Math.Clamp((damage - 0.5f) * 2f, 0f, 1f);
                int fires = 1 + (int)(k * 3f);
                for (int f = 0; f < fires; f++)
                {
                    float ang = seed * 1.3f + f * 2.1f;
                    var lp = new Vector3(MathF.Cos(ang) * 0.22f * top, top * (0.45f + 0.1f * (f % 2)), MathF.Sin(ang) * 0.22f * top);
                    var wp = Vector3.Transform(lp, place);
                    Flame(wp, radius * (0.22f + 0.12f * k), time * 1.6f + f * 2.3f + seed, fogK);
                    if (smoke && f < 2) Smoke(wp, radius * (0.16f + 0.1f * k), true, time * 1.4f, seed + f * 31, fogK, 1.6f);
                }
            }
        }

        static void Flame(Vector3 p, float size, float t, float fogK)
        {
            float fl = 0.8f + 0.2f * MathF.Sin(t * 13f) + 0.12f * MathF.Sin(t * 29f + 1.3f);
            float lean = 0.12f * MathF.Sin(t * 7f);
            var outer = Matrix4x4.CreateScale(size * 0.42f, size * 1.25f * fl, size * 0.42f) * Matrix4x4.CreateRotationZ(lean) * Matrix4x4.CreateTranslation(p);
            var inner = Matrix4x4.CreateScale(size * 0.24f, size * 0.8f * fl, size * 0.24f) * Matrix4x4.CreateRotationZ(lean) * Matrix4x4.CreateTranslation(p);
            DrawUnlit(_flameOuter, outer, new Color((int)(255 * fogK), (int)(255 * fogK), (int)(255 * fogK), 210));
            DrawUnlit(_flameInner, inner, new Color((int)(255 * fogK), (int)(255 * fogK), (int)(255 * fogK), 235));
            var halo = Matrix4x4.CreateScale(size * 0.75f * fl) * Matrix4x4.CreateTranslation(p + new Vector3(0, size * 0.3f, 0));
            DrawUnlit(_glow, halo, new Color((int)(255 * fogK), (int)(170 * fogK), (int)(60 * fogK), 45));
        }

        static void Smoke(Vector3 p, float w, bool dark, float time, int seed, float fogK, float rate)
        {
            var baseCol = dark ? new Color(58, 54, 52, 255) : new Color(214, 214, 220, 255);
            for (int i = 0; i < Puffs; i++)
            {
                float t = Frac(time * 0.2f * rate + i / (float)Puffs + seed * 0.137f);
                float rise = w * (1.5f + 14f * t);
                float drift = w * (2.5f * t + 5f * t * t);
                float wob = MathF.Sin(t * 9f + seed + i) * w * 0.5f;
                var c = p + new Vector3(Wind.X * drift + wob * -Wind.Y, rise, Wind.Y * drift + wob * Wind.X);
                float r = w * (0.45f + 1.6f * t);
                float alpha = (dark ? 0.75f : 0.55f) * (1f - t) * Math.Min(1f, t * 8f);
                var m = Matrix4x4.CreateScale(r) * Matrix4x4.CreateTranslation(c);
                int g = (int)(255 * fogK);
                Models.Draw(_puff, m, new Color(baseCol.R * g / 255, baseCol.G * g / 255, baseCol.B * g / 255, (int)(alpha * 255)));
            }
        }
    }
}
