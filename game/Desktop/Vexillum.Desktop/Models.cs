using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop
{
    /// <summary>
    /// Modelli 3D del gioco, costruiti da primitive: un soldato per ogni unità simulata,
    /// cavalieri, macchine d'assedio, edifici, stendardi, alberi e giacimenti. Più materiale con illuminazione direzionale.
    /// </summary>
    public static class Models
    {
        static readonly Color Skin = new Color(226, 184, 150, 255);
        static readonly Color Steel = new Color(176, 182, 192, 255);
        static readonly Color DarkSteel = new Color(110, 116, 128, 255);
        static readonly Color Wood = new Color(128, 90, 54, 255);
        static readonly Color DarkWood = new Color(86, 60, 38, 255);
        static readonly Color Leather = new Color(96, 68, 44, 255);
        static readonly Color Stone = new Color(176, 170, 160, 255);
        static readonly Color DarkStone = new Color(128, 124, 118, 255);
        static readonly Color Plaster = new Color(214, 200, 168, 255);
        static readonly Color Thatch = new Color(196, 168, 92, 255);
        static readonly Color Gold = new Color(244, 200, 64, 255);

        public static Material Material;
        public static bool Lit;
        static int _sunLoc = -1;
        static Vector3 _sun = Vector3.Normalize(new Vector3(-0.45f, -0.80f, -0.40f));

        // ───────────── Ombre del sole ─────────────
        // Ogni fotogramma registra i modelli disegnati (terreno, decorazioni, giacimenti, edifici, soldati, lavoratori); al
        // fotogramma dopo li ridisegna dal sole in una mappa di profondità, che lo shader usa per capire cosa è in ombra.

        /// <summary>Ombre accese (Impostazioni).</summary>
        public static bool Shadows = true;
        static readonly int ShadowSize = Program.IsWeb ? 2048 : 4096;
        static RenderTexture2D _shadowRt;
        static bool _shadowReady;
        static int _lightVPLoc = -1, _shadowMapLoc = -1, _shadowOnLoc = -1, _shadowTexelLoc = -1, _shadowBiasLoc = -1, _camPosLoc = -1;
        struct DrawRec { public Mesh M; public Matrix4x4 T; public Vector4 A, B, C, D, E, F, G; public Vector2 Anim; }
        static List<DrawRec> _rec = new List<DrawRec>(), _recNext = new List<DrawRec>();
        /// <summary>Vero mentre si disegnano i modelli che fanno ombra.</summary>
        public static bool CastShadows;

        static void SetShadowOn(float v)
        {
            if (_shadowOnLoc >= 0) Raylib.SetShaderValue(Material.Shader, _shadowOnLoc, v, ShaderUniformDataType.Float);
        }

        /// <summary>
        /// Disegna la mappa d'ombra dal sole attorno a <paramref name="center"/> (lato 2 × <paramref name="half"/> metri) con i modelli
        /// registrati nel fotogramma precedente, e la prepara per la passata normale. Va chiamata prima di BeginMode3D.
        /// </summary>
        public static unsafe void RenderShadows(Vector3 center, float half, Vector3 camPos)
        {
            if (!Lit) return;
            Raylib.SetShaderValue(Material.Shader, _camPosLoc, camPos, ShaderUniformDataType.Vec3);
            var tmp = _rec; _rec = _recNext; _recNext = tmp; _recNext.Clear();
            if (!Shadows || _rec.Count == 0)
            {
                SetShadowOn(0f);
                return;
            }
            if (!_shadowReady)
            {
                _shadowRt = Raylib.LoadRenderTexture(ShadowSize, ShadowSize);
                _shadowReady = true;
            }
            // centro agganciato alla griglia dei texel nello spazio della luce: le ombre non tremolano quando la vista scorre
            var f = _sun;
            var r = Vector3.Normalize(Vector3.Cross(f, Vector3.UnitY));
            var u = Vector3.Cross(r, f);
            float texel = 2f * half / ShadowSize;
            float a = MathF.Round(Vector3.Dot(center, r) / texel) * texel, b = MathF.Round(Vector3.Dot(center, u) / texel) * texel;
            center = r * a + u * b + f * Vector3.Dot(center, f);
            const float back = 900f, near = 1f, far = 1800f;
            var cam = new Camera3D(center - f * back, center, Vector3.UnitY, 2f * half, CameraProjection.Orthographic);

            Rlgl.SetClipPlanes(near, far);
            // la mappa del fotogramma prima non deve restare legata mentre la si ridisegna (WebGL lo rifiuta)
            Rlgl.ActiveTextureSlot(10);
            Rlgl.DisableTexture();
            Rlgl.ActiveTextureSlot(0);
            Raylib.BeginTextureMode(_shadowRt);
            Raylib.ClearBackground(Color.White);
            Raylib.BeginMode3D(cam);
            var lightVP = Raymath.MatrixMultiply(Rlgl.GetMatrixModelview(), Rlgl.GetMatrixProjection());
            Rlgl.DisableBackfaceCulling();
            Rlgl.DisableColorBlend();
            SetShadowOn(2f);
            foreach (var d in _rec)
            {
                ApplyPose(d.A, d.B, d.C, d.D, d.E, d.F, d.G, d.Anim);
                Material.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White;
                Raylib.DrawMesh(d.M, Material, d.T);
            }
            Raylib.EndMode3D();
            Rlgl.EnableColorBlend();
            Raylib.EndTextureMode();

            Raylib.SetShaderValueMatrix(Material.Shader, _lightVPLoc, lightVP);
            Raylib.SetShaderValue(Material.Shader, _shadowTexelLoc, 1f / ShadowSize, ShaderUniformDataType.Float);
            Raylib.SetShaderValue(Material.Shader, _shadowBiasLoc, 0.35f / (far - near), ShaderUniformDataType.Float);
            // la mappa resta legata all'unità di texture 10 per tutta la passata normale
            Rlgl.ActiveTextureSlot(10);
            Rlgl.EnableTexture(_shadowRt.Texture.Id);
            Rlgl.ActiveTextureSlot(0);
            Raylib.SetShaderValue(Material.Shader, _shadowMapLoc, 10, ShaderUniformDataType.Int);
            SetShadowOn(1f);
            ApplyPose(Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector4.Zero, Vector2.Zero);
        }

        /// <summary>Luce senza ombre né foschia (icone e anteprime fuori dal mondo), vista da <paramref name="camPos"/>.</summary>
        public static void PlainLighting(Vector3 camPos)
        {
            if (!Lit) return;
            SetShadowOn(0f);
            Raylib.SetShaderValue(Material.Shader, _camPosLoc, camPos, ShaderUniformDataType.Vec3);
        }

        static void ApplyPose(Vector4 a, Vector4 b, Vector4 c, Vector4 d, Vector4 e, Vector4 f, Vector4 g, Vector2 anim)
        {
            SetAnim(anim.X, anim.Y);
            SetPose(new HumanPose
            {
                HipL = a.X, HipR = a.Y, KneeL = a.Z, KneeR = a.W, ShL = b.X, ShR = b.Y, ElL = b.Z, ElR = b.W,
                Lean = c.X, Wheel = c.Y, Arm = c.Z, Neck = c.W, HorseUp = d, HorseLow = e,
                Twist = f.X, TorsoTwist = f.Y, TorsoRoll = f.Z, NoBlob = f.W > 0.5f, HeadYaw = g.X, HeadPitch = g.Y, TailSwish = g.Z, TailLift = g.W,
            });
        }

        /// <summary>Colori dei giocatori: un gruppo di modelli per colore, costruito al primo uso (i primi due all'avvio).</summary>
        public const int ColorSlots = SimSettings.MaxPlayers;
        readonly static Mesh[,] _units = new Mesh[UnitClasses.Count + 1, ColorSlots];
        readonly static Mesh[,] _buildings = new Mesh[14, ColorSlots];
        readonly static Mesh[] _banner = new Mesh[ColorSlots];
        readonly static Mesh[,] _worker = new Mesh[3, ColorSlots];
        readonly static bool[] _built = new bool[ColorSlots];
        static int Slot(int team) { int t = Math.Clamp(team, 0, ColorSlots - 1); if (!_built[t]) BuildColor(t); return t; }
        readonly static FxAnchor[][] _anchors = new FxAnchor[14][];
        readonly static float[] _buildingTop = new float[14];
        readonly static Mesh[] _forest = new Mesh[4];
        readonly static Mesh[] _ore = new Mesh[4];
        static Mesh _farmField, _scaffold, _arrow, _stone;

        public static Mesh Unit(UnitClass c, UnitClass archetype, int team)
        {
            int slot = (int)c;
            if (c == UnitClass.Speciale && archetype == UnitClass.CavalleriaPesante) slot = UnitClasses.Count;
            return _units[slot, Slot(team)];
        }
        public static Mesh Building(BuildingKind k, int team) { return _buildings[(int)k, Slot(team)]; }
        public static Mesh Banner(int team) { return _banner[Slot(team)]; }
        /// <summary>Lavoratore con l'arnese: 0 martello (cantiere, riparazione, a riposo), 1 ascia (segheria), 2 piccone (miniera).</summary>
        public static Mesh Worker(int team, int tool = 0) { int s = Slot(team); return _worker[Math.Clamp(tool, 0, 2), s]; }

        /// <summary>Prepara i modelli dei primi <paramref name="n"/> colori (all'inizio di una partita a squadre, per non costruirli durante il gioco).</summary>
        public static void EnsureColors(int n) { for (int t = 0; t < Math.Min(n, ColorSlots); t++) Slot(t); }

        static void BuildColor(int t)
        {
            _built[t] = true;
            var team = Session.ColorOf(t);
            for (int c = 0; c < UnitClasses.Count; c++) _units[c, t] = BuildUnitBlender((UnitClass)c, team, false) ?? BuildUnit((UnitClass)c, team, false);
            _units[UnitClasses.Count, t] = BuildUnitBlender(UnitClass.Speciale, team, true) ?? BuildUnit(UnitClass.Speciale, team, true);
            for (int k = 0; k < 14; k++) _buildings[k, t] = BuildBuildingBlender((BuildingKind)k, team) ?? BuildBuilding((BuildingKind)k, team);
            for (int k = 0; k < 3; k++) _worker[k, t] = BuildWorkerBlender(team, k) ?? BuildWorker(team, k);
            var bm = LoadVxm("banner");
            if (bm != null) { var bb = new MeshBuilder(); Add(bb, bm, team); _banner[t] = bb.Build(); } else _banner[t] = BuildBanner(team);
        }
        /// <summary>Punti di aggancio delle animazioni di un edificio, in coordinate del modello (vuoto per i modelli procedurali).</summary>
        public static FxAnchor[] Anchors(BuildingKind k) { return _anchors[(int)k] ?? new FxAnchor[0]; }
        /// <summary>Altezza del modello di un edificio, in coordinate del modello.</summary>
        public static float BuildingTop(BuildingKind k) { return _buildingTop[(int)k]; }
        public static Mesh Forest(int i) { return _forest[i & 3]; }
        public static Mesh Ore(int i) { return _ore[i & 3]; }
        public static Mesh FarmField { get { return _farmField; } }
        public static Mesh Scaffold { get { return _scaffold; } }
        public static Mesh ArrowMesh { get { return _arrow; } }
        public static Mesh StoneMesh { get { return _stone; } }

        const string Vs = @"#version 330
in vec3 vertexPosition;
in vec3 vertexNormal;
in vec4 vertexColor;
in vec2 vertexTexCoord2;
in vec4 vertexTangent;
uniform mat4 mvp;
uniform mat4 matModel;
uniform mat4 matNormal;
// animazione delle unità: x = angolo delle gambe (e zampe), y = angolo dell'arma; ruotano attorno all'asse X del modello
uniform vec2 anim;
// figure umane articolate (parti 6-14): animA = anca sx, anca dx, ginocchio sx, ginocchio dx;
// animB = spalla sx, spalla dx, gomito sx, gomito dx; animC = busto piegato in avanti, ruote (15), braccio
// o trave delle macchine (16), collo del cavallo (25); animD = zampe del cavallo in alto (17-20: ant. sx, ant. dx,
// post. sx, post. dx), animE = le stesse sotto il ginocchio (21-24).
// vertexTangent.xy = secondo perno (ginocchio, gomito), .zw = vita (perno del busto)
uniform vec4 animA;
uniform vec4 animB;
uniform vec4 animC;
uniform vec4 animD;
uniform vec4 animE;
// animF: x = bacino attorno alla verticale (gambe 6-9), y = busto attorno alla verticale (10-14), z = busto piegato di lato
uniform vec4 animF;
// animG: x = testa girata, y = testa china (parte 26, perno al collo); z, w = coda del cavallo di lato e in alto (27)
uniform vec4 animG;
out vec3 fragNormal;
out vec4 fragColor;
out vec3 fragPos;
// posizione nello spazio della luce del sole, per le ombre
uniform mat4 lightVP;
out vec4 fragLight;
void rotX(inout vec3 p, inout vec3 nn, vec2 pv, float ang)
{
    float c = cos(ang), s = sin(ang);
    vec2 d = p.yz - pv;
    p.yz = pv + vec2(c*d.x - s*d.y, s*d.x + c*d.y);
    nn.yz = vec2(c*nn.y - s*nn.z, s*nn.y + c*nn.z);
}
// rotazione attorno alla verticale passante per (0, z0): positivo porta avanti il fianco +x (sinistro della figura)
void rotY(inout vec3 p, inout vec3 nn, float z0, float ang)
{
    float c = cos(ang), s = sin(ang);
    vec2 d = vec2(p.x, p.z - z0);
    p.x = c*d.x - s*d.y;
    p.z = z0 + s*d.x + c*d.y;
    nn.xz = vec2(c*nn.x - s*nn.z, s*nn.x + c*nn.z);
}
// piega di lato attorno all'asse in avanti passante per (0, y0): positivo inclina verso +x
void rotZ(inout vec3 p, inout vec3 nn, float y0, float ang)
{
    float c = cos(ang), s = sin(ang);
    vec2 d = vec2(p.x, p.y - y0);
    p.x = c*d.x + s*d.y;
    p.y = y0 - s*d.x + c*d.y;
    nn.xy = vec2(c*nn.x + s*nn.y, -s*nn.x + c*nn.y);
}
void main()
{
    vec3 p = vertexPosition;
    vec3 nn = vertexNormal;
    float part = floor(vertexTexCoord2.x/100.0 + 0.001);
    if (part > 5.5)
    {
        vec2 pv = vec2(vertexTexCoord2.x - 100.0*part, vertexTexCoord2.y);
        vec2 pv2 = vertexTangent.xy;
        int k = int(part + 0.5);
        if (k == 6) rotX(p, nn, pv, animA.x);
        else if (k == 7) rotX(p, nn, pv, animA.y);
        else if (k == 8) { rotX(p, nn, pv2, animA.z); rotX(p, nn, pv, animA.x); }
        else if (k == 9) { rotX(p, nn, pv2, animA.w); rotX(p, nn, pv, animA.y); }
        else if (k == 10) rotX(p, nn, pv, animB.x);
        else if (k == 11) rotX(p, nn, pv, animB.y);
        else if (k == 12) { rotX(p, nn, pv2, animB.z); rotX(p, nn, pv, animB.x); }
        else if (k == 13) { rotX(p, nn, pv2, animB.w); rotX(p, nn, pv, animB.y); }
        else if (k == 15) rotX(p, nn, pv, animC.y);
        else if (k == 16) rotX(p, nn, pv, animC.z);
        else if (k == 17) rotX(p, nn, pv, animD.x);
        else if (k == 18) rotX(p, nn, pv, animD.y);
        else if (k == 19) rotX(p, nn, pv, animD.z);
        else if (k == 20) rotX(p, nn, pv, animD.w);
        else if (k == 21) { rotX(p, nn, pv2, animE.x); rotX(p, nn, pv, animD.x); }
        else if (k == 22) { rotX(p, nn, pv2, animE.y); rotX(p, nn, pv, animD.y); }
        else if (k == 23) { rotX(p, nn, pv2, animE.z); rotX(p, nn, pv, animD.z); }
        else if (k == 24) { rotX(p, nn, pv2, animE.w); rotX(p, nn, pv, animD.w); }
        else if (k == 25) rotX(p, nn, pv, animC.w);
        if (k == 28 && animF.w > 0.5) p = vec3(0.0);
        if (k == 26) { rotX(p, nn, pv, animG.y); rotY(p, nn, pv.y, animG.x); }
        else if (k == 27) { rotX(p, nn, pv, animG.w); rotY(p, nn, pv.y, animG.z); }
        if ((k >= 10 && k <= 14) || k == 26)
        {
            rotX(p, nn, vertexTangent.zw, animC.x);
            rotZ(p, nn, vertexTangent.z, animF.z);
            rotY(p, nn, vertexTangent.w, animF.y);
        }
        if (k >= 6 && k <= 9) rotY(p, nn, pv.y, animF.x);
    }
    else if (part > 0.5)
    {
        vec2 pv = vec2(vertexTexCoord2.x - 100.0*part, vertexTexCoord2.y);
        float ang = 0.0;
        if (part < 1.5 || (part > 3.5 && part < 4.5)) ang = anim.x;
        else if (part < 2.5 || part > 4.5) ang = -anim.x;
        else ang = anim.y;
        float c = cos(ang), s = sin(ang);
        vec2 d = p.yz - pv;
        p.yz = pv + vec2(c*d.x - s*d.y, s*d.x + c*d.y);
        nn.yz = vec2(c*nn.y - s*nn.z, s*nn.y + c*nn.z);
    }
    fragPos = vec3(matModel*vec4(p, 1.0));
    fragLight = lightVP*vec4(fragPos, 1.0);
    fragNormal = normalize(vec3(matNormal*vec4(nn, 0.0)));
    fragColor = vertexColor;
    gl_Position = mvp*vec4(p, 1.0);
}";

        static int _animLoc = -1, _terrainLoc = -1, _animALoc = -1, _animBLoc = -1, _animCLoc = -1, _animDLoc = -1, _animELoc = -1, _animFLoc = -1, _animGLoc = -1;

        /// <summary>Accende i dettagli procedurali del terreno nello shader (solo per la mesh del rilievo).</summary>
        public static void SetTerrainDetail(bool on)
        {
            if (!Lit || _terrainLoc < 0) return;
            Raylib.SetShaderValue(Material.Shader, _terrainLoc, on ? 1f : 0f, ShaderUniformDataType.Float);
        }
        static Vector2 _animNow = new Vector2(float.NaN, 0f);
        static Vector4 _poseA = new Vector4(float.NaN), _poseB, _poseC, _poseD, _poseE, _poseF, _poseG;

        /// <summary>
        /// Posa di una figura umana articolata (radianti, attorno all'asse laterale; negativo = l'arto va in avanti):
        /// anche, ginocchia (positivo = stinco indietro), spalle, gomiti (negativo = avambraccio in avanti), busto (positivo = in avanti).
        /// </summary>
        public struct HumanPose
        {
            public float HipL, HipR, KneeL, KneeR, ShL, ShR, ElL, ElR, Lean;
            /// <summary>Macchine d'assedio: rotazione delle ruote, del braccio (mangano), della trave (ariete) o del telaio (balista).</summary>
            public float Wheel, Arm;
            /// <summary>Cavallo: collo (positivo = testa giù), zampe in alto e sotto il ginocchio (ant. sx, ant. dx, post. sx, post. dx).</summary>
            public float Neck;
            public Vector4 HorseUp, HorseLow;
            /// <summary>
            /// Rotazioni attorno alla verticale (positivo = il fianco sinistro va avanti): bacino con le gambe (Twist), busto con
            /// braccia e testa (TorsoTwist); TorsoRoll piega il busto di lato (positivo = verso sinistra).
            /// </summary>
            public float Twist, TorsoTwist, TorsoRoll;
            /// <summary>Testa (parte 26): girata (positivo = verso sinistra) e china (positivo = in giù). Coda del cavallo (27): frustata di lato e alzata.</summary>
            public float HeadYaw, HeadPitch, TailSwish, TailLift;
            /// <summary>Nasconde l'ombra a disco sotto la figura (parte 28): per i caduti distesi.</summary>
            public bool NoBlob;
        }

        public static void SetPose(in HumanPose p)
        {
            if (!Lit || _animALoc < 0) return;
            var a = new Vector4(p.HipL, p.HipR, p.KneeL, p.KneeR);
            var b = new Vector4(p.ShL, p.ShR, p.ElL, p.ElR);
            var c = new Vector4(p.Lean, p.Wheel, p.Arm, p.Neck);
            if (a != _poseA) { _poseA = a; Raylib.SetShaderValue(Material.Shader, _animALoc, a, ShaderUniformDataType.Vec4); }
            if (b != _poseB) { _poseB = b; Raylib.SetShaderValue(Material.Shader, _animBLoc, b, ShaderUniformDataType.Vec4); }
            if (c != _poseC) { _poseC = c; Raylib.SetShaderValue(Material.Shader, _animCLoc, c, ShaderUniformDataType.Vec4); }
            if (p.HorseUp != _poseD) { _poseD = p.HorseUp; Raylib.SetShaderValue(Material.Shader, _animDLoc, _poseD, ShaderUniformDataType.Vec4); }
            if (p.HorseLow != _poseE) { _poseE = p.HorseLow; Raylib.SetShaderValue(Material.Shader, _animELoc, _poseE, ShaderUniformDataType.Vec4); }
            var f = new Vector4(p.Twist, p.TorsoTwist, p.TorsoRoll, p.NoBlob ? 1f : 0f);
            if (f != _poseF && _animFLoc >= 0) { _poseF = f; Raylib.SetShaderValue(Material.Shader, _animFLoc, f, ShaderUniformDataType.Vec4); }
            var g = new Vector4(p.HeadYaw, p.HeadPitch, p.TailSwish, p.TailLift);
            if (g != _poseG && _animGLoc >= 0) { _poseG = g; Raylib.SetShaderValue(Material.Shader, _animGLoc, g, ShaderUniformDataType.Vec4); }
        }

        /// <summary>Posa delle parti animate per le prossime unità disegnate (radianti): gambe e zampe, arma. 0,0 = a riposo.</summary>
        public static void SetAnim(float legs, float weapon)
        {
            if (!Lit || _animLoc < 0) return;
            var a = new Vector2(legs, weapon);
            if (a == _animNow) return;
            _animNow = a;
            Raylib.SetShaderValue(Material.Shader, _animLoc, a, ShaderUniformDataType.Vec2);
        }
        const string Fs = @"#version 330
in vec3 fragNormal;
in vec4 fragColor;
in vec3 fragPos;
in vec4 fragLight;
uniform vec4 colDiffuse;
uniform vec3 sunDir;
// ombre: shadowOn 0 spente, 1 accese, 2 = passata della mappa d'ombra (scrive la profondità impacchettata in RGBA)
uniform sampler2D shadowMap;
uniform float shadowOn;
uniform float shadowTexel;
uniform float shadowBias;
// foschia: posizione della telecamera
uniform vec3 camPos;
uniform vec4 lightPos[24];
uniform vec4 lightCol[24];
uniform int lightCount;
// 1 solo mentre si disegna il rilievo: macchie d'erba, zone secche, terra battuta, fili d'erba e rocce stratificate
uniform float terrainDetail;
out vec4 finalColor;
float hash(vec2 p) { p = fract(p*vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x*p.y); }
float vnoise(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    vec2 u = f*f*(3.0 - 2.0*f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p) { return 0.5*vnoise(p) + 0.3*vnoise(p*2.03 + 17.1) + 0.2*vnoise(p*4.11 + 31.7); }
vec3 terrainSurface(vec3 col, vec3 n, vec3 wp)
{
    vec2 q = wp.xz;
    float grass = clamp((col.g - max(col.r, col.b))*5.0, 0.0, 1.0);
    float big = fbm(q*0.018);
    float mid = fbm(q*0.09 + 7.0);
    float fine = vnoise(q*1.7);
    float blade = hash(floor(q*3.0));
    // tonalità del prato a grandi macchie
    col *= 0.84 + 0.32*big;
    col = mix(col, col*vec3(1.22, 1.08, 0.70), smoothstep(0.56, 0.74, big)*grass*0.8);    // erba secca
    col = mix(col, col*vec3(0.72, 0.90, 0.74), smoothstep(0.44, 0.24, big)*grass*0.7);    // erba fitta e scura
    col = mix(col, col*vec3(0.86, 0.94, 0.82), smoothstep(0.45, 0.7, fbm(q*0.35 + 3.0))*grass*0.5); // ciuffi
    // terra battuta a chiazze
    float dirt = smoothstep(0.70, 0.80, mid)*grass;
    float L = dot(col, vec3(0.3333));
    col = mix(col, vec3(1.3, 1.02, 0.68)*L*(0.85 + 0.3*fine), dirt*0.7);
    // fili d'erba e granulosità
    col *= mix(1.0, 0.9 + 0.2*blade, grass*(1.0 - dirt)) * (0.94 + 0.12*fine);
    // pendii: rocce a strati
    float steep = smoothstep(0.92, 0.75, n.y);
    float strata = 0.92 + 0.06*sin(wp.y*1.3 + mid*9.0) + 0.1*(fbm(q*0.4 + wp.y*0.2) - 0.5) + 0.06*(fine - 0.5);
    col = mix(col, vec3(1.04, 1.0, 0.94)*L*strata*(0.9 + 0.2*big), steep*0.85);
    return col;
}
vec4 packDepth(float d)
{
    vec4 e = fract(vec4(1.0, 255.0, 65025.0, 16581375.0)*d);
    return e - e.yzww*vec4(1.0/255.0, 1.0/255.0, 1.0/255.0, 0.0);
}
float unpackDepth(vec4 c) { return dot(c, vec4(1.0, 1.0/255.0, 1.0/65025.0, 1.0/16581375.0)); }
// 1 = al sole, 0 = in ombra; 3×3 campioni per un bordo morbido
float sunVisible(vec3 n)
{
    if (shadowOn < 0.5) return 1.0;
    vec3 q = fragLight.xyz/fragLight.w*0.5 + 0.5;
    if (q.x <= 0.0 || q.x >= 1.0 || q.y <= 0.0 || q.y >= 1.0 || q.z >= 1.0) return 1.0;
    float ndl = clamp(dot(n, -sunDir), 0.0, 1.0);
    float bias = shadowBias*(1.0 + 4.0*(1.0 - ndl));
    float lit = 0.0;
    for (int x = -1; x <= 1; x++)
        for (int y = -1; y <= 1; y++)
            lit += (q.z - bias > unpackDepth(texture(shadowMap, q.xy + vec2(x, y)*shadowTexel))) ? 0.0 : 1.0;
    lit /= 9.0;
    // sfuma verso il bordo della mappa
    vec2 e = min(q.xy, 1.0 - q.xy);
    return mix(1.0, lit, smoothstep(0.0, 0.04, min(e.x, e.y)));
}
void main()
{
    if (shadowOn > 1.5) { finalColor = packDepth(gl_FragCoord.z); return; }
    vec3 n = normalize(fragNormal);
    float d = max(dot(n, -sunDir), 0.0);
    // luce naturale: sole caldo, cielo azzurro dall'alto, riflesso caldo del suolo dal basso
    float vis = sunVisible(n);
    vec3 sunCol = vec3(1.02, 0.94, 0.80);
    vec3 amb = mix(vec3(0.36, 0.33, 0.28), vec3(0.42, 0.48, 0.58), 0.5 + 0.5*n.y);
    vec3 light = amb + sunCol*(0.92*d*vis);
    vec3 base = fragColor.rgb*colDiffuse.rgb;
    if (terrainDetail > 0.5)
    {
        // variazioni moltiplicative (o a luminosità costante): la nebbia, che scurisce i vertici, resta
        base = terrainSurface(base, n, fragPos);
        if (fragPos.y < -0.2) base = mix(base, base*vec3(0.85, 0.92, 1.0), 0.5);
    }
    vec3 c = base*light;
    // luci dinamiche: torce, fucine e incendi (WorldView.CollectLights)
    vec3 add = vec3(0.0);
    for (int i = 0; i < 24; i++)
    {
        if (i >= lightCount) break;
        vec3 l = lightPos[i].xyz - fragPos;
        float dist = length(l);
        float att = clamp(1.0 - dist/lightPos[i].w, 0.0, 1.0);
        att *= att;
        float lam = 0.35 + 0.65*max(dot(n, l/max(dist, 0.001)), 0.0);
        add += lightCol[i].rgb*att*lam;
    }
    c += base*add + add*0.08;
    // colori un po' meno saturi e alte luci compresse (curva filmica), come una fotografia
    float lum = dot(c, vec3(0.299, 0.587, 0.114));
    c = mix(vec3(lum), c, 0.93);
    vec3 x = c*0.95;
    c = clamp((x*(2.51*x + 0.03))/(x*(2.43*x + 0.59) + 0.14), 0.0, 1.0);
    // foschia in lontananza
    float dist = length(fragPos - camPos);
    float haze = (1.0 - exp(-max(dist - 260.0, 0.0)*0.0006))*0.4;
    c = mix(c, vec3(0.66, 0.73, 0.80), haze);
    finalColor = vec4(c, fragColor.a*colDiffuse.a);
}";

        public const int MaxLights = 24;
        static int _lightPosLoc = -1, _lightColLoc = -1, _lightCountLoc = -1;
        static readonly Vector4[] _lightPos = new Vector4[MaxLights], _lightCol = new Vector4[MaxLights];

        /// <summary>Carica le luci dinamiche del fotogramma nello shader (al massimo MaxLights): posizione e raggio, colore per intensità.</summary>
        public static void SetLights(Vector4[] pos, Vector4[] col, int count)
        {
            if (!Lit || _lightCountLoc < 0) return;
            count = Math.Clamp(count, 0, MaxLights);
            Array.Copy(pos, _lightPos, count);
            Array.Copy(col, _lightCol, count);
            if (count > 0)
            {
                Raylib.SetShaderValueV(Material.Shader, _lightPosLoc, _lightPos, ShaderUniformDataType.Vec4, count);
                Raylib.SetShaderValueV(Material.Shader, _lightColLoc, _lightCol, ShaderUniformDataType.Vec4, count);
            }
            Raylib.SetShaderValue(Material.Shader, _lightCountLoc, count, ShaderUniformDataType.Int);
        }

        // ───────────── Modelli disegnati con Blender (tools/icons/export_models.py) ─────────────

        sealed class Vxm { public Vector3[] P, N; public Color[] C; public FxAnchor[] Anchors = new FxAnchor[0]; public byte[] Parts; public Vector3[] Pivots, Pivots2; public Vector3 Waist; }
        static readonly Dictionary<string, Vxm> _vxm = new Dictionary<string, Vxm>();
        static bool _useBlender = Environment.GetEnvironmentVariable("VEXILLUM_PROCEDURAL") != "1";

        static Vxm LoadVxm(string name)
        {
            if (!_useBlender) return null;
            if (_vxm.TryGetValue(name, out var v)) return v;
            v = null;
            try
            {
                using (var st = typeof(Models).Assembly.GetManifestResourceStream("models/" + name + ".vxm"))
                {
                    if (st != null)
                    {
                        using (var r = new System.IO.BinaryReader(st))
                        {
                            if (r.ReadByte() == (byte)'V' && r.ReadByte() == (byte)'X' && r.ReadByte() == (byte)'M' && r.ReadByte() == (byte)'1')
                            {
                                int n = r.ReadInt32();
                                v = new Vxm { P = new Vector3[n], N = new Vector3[n], C = new Color[n] };
                                for (int i = 0; i < n; i++)
                                {
                                    v.P[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                                    v.N[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                                    v.C[i] = new Color((int)r.ReadByte(), (int)r.ReadByte(), (int)r.ReadByte(), (int)r.ReadByte());
                                }
                                // Code facoltative: "ANC1" punti di aggancio delle animazioni degli edifici (fumo, bandiere, torce...),
                                // "PRT1" parti animate delle unità (gambe, arma, zampe) con il loro perno, una per vertice.
                                while (st.Length - st.Position >= 8)
                                {
                                    string tag = new string(new[] { (char)r.ReadByte(), (char)r.ReadByte(), (char)r.ReadByte(), (char)r.ReadByte() });
                                    int cnt = r.ReadInt32();
                                    if (tag == "ANC1")
                                    {
                                        var list = new List<FxAnchor>();
                                        for (int i = 0; i < cnt && st.Length - st.Position >= 17; i++)
                                        {
                                            var kind = (FxKind)r.ReadByte();
                                            var pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                                            list.Add(new FxAnchor { Kind = kind, Pos = pos, Size = r.ReadSingle() });
                                        }
                                        v.Anchors = list.ToArray();
                                    }
                                    else if (tag == "PRT1" && cnt == n && st.Length - st.Position >= (long)cnt * 13)
                                    {
                                        v.Parts = new byte[cnt]; v.Pivots = new Vector3[cnt];
                                        for (int i = 0; i < cnt; i++)
                                        {
                                            v.Parts[i] = r.ReadByte();
                                            v.Pivots[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                                        }
                                    }
                                    else if (tag == "PRT2" && cnt == n && st.Length - st.Position >= (long)cnt * 25)
                                    {
                                        // come PRT1 più un secondo perno (ginocchio o gomito); la parte 14 (busto) dà la vita
                                        v.Parts = new byte[cnt]; v.Pivots = new Vector3[cnt]; v.Pivots2 = new Vector3[cnt];
                                        for (int i = 0; i < cnt; i++)
                                        {
                                            v.Parts[i] = r.ReadByte();
                                            v.Pivots[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                                            v.Pivots2[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                                            if (v.Parts[i] == 14) v.Waist = v.Pivots[i];
                                        }
                                    }
                                    else break;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception) { v = null; }
            _vxm[name] = v;
            return v;
        }

        // ───── Decorazioni del terreno (tools/icons/export_models.py, decor_*) ─────
        public const int DecorGrass = 0, DecorFlowers = 1, DecorRock = 2, DecorBush = 3;
        static readonly string[] DecorNames = { "decor_grass_", "decor_flowers_", "decor_rock_", "decor_bush_" };
        static readonly int[] DecorVariants = { 3, 4, 3, 2 };
        public static bool HasDecor { get { return LoadVxm("decor_grass_0") != null; } }

        /// <summary>Aggiunge una decorazione (tipo DecorGrass…, variante qualsiasi) con la trasformazione corrente del builder.</summary>
        public static void AppendDecor(MeshBuilder b, int kind, int variant)
        {
            var m = LoadVxm(DecorNames[kind] + (variant % DecorVariants[kind]));
            if (m != null) Add(b, m, Color.White);
        }

        static void Add(MeshBuilder b, Vxm m, Color team) { b.AppendModel(m.P, m.N, m.C, team, m.Parts, m.Pivots, m.Pivots2, m.Waist); }

        /// <summary>Unità disegnata con Blender; null se il modello manca (si usa quello procedurale).</summary>
        static Mesh? BuildUnitBlender(UnitClass cls, Color team, bool specialCav)
        {
            string name = specialCav ? "unit_SpecialeCav" : "unit_" + cls;
            var m = LoadVxm(name);
            if (m == null && cls == UnitClass.Esploratore) m = LoadVxm("unit_CavalleriaLeggera");
            if (m == null) return null;
            var b = new MeshBuilder();
            float[] scales; float spread = 1.5f; float[] yaws = { 0f, -0.12f, 0.12f };
            switch (cls)
            {
                case UnitClass.FanteriaPesante: scales = new[] { 1.1f, 1.1f, 1.1f }; break;
                case UnitClass.Picchieri: scales = new[] { 1.05f, 1.05f, 1.05f }; break;
                case UnitClass.Speciale: scales = new[] { 1.25f, 1.2f, 1.2f }; spread = 1.7f; break;
                case UnitClass.FanteriaLeggera: case UnitClass.Arcieri: case UnitClass.Balestrieri: scales = new[] { 1f, 1f, 1f }; break;
                default: scales = null; break;
            }
            if (scales != null && !specialCav)
            {
                // Un soldato per unità (dicembre 2026): prima tre figure per unità sembravano gruppi di tre. Un po' più grande, per leggerlo da lontano.
                b.BlobShadow(0, 0, 1.6f, 1.6f);
                b.Push(); b.Scale(scales[0] * 1.3f);
                Add(b, m, team);
                b.Pop();
                return b.Build();
            }
            switch (cls)
            {
                case UnitClass.Ariete: b.BlobShadow(0, 0, 3.8f, 6.5f, 100); break;
                case UnitClass.Mangano: b.BlobShadow(0, 0, 4.2f, 5.0f, 100); break;
                case UnitClass.Balista: b.BlobShadow(0, 0, 3.4f, 4.0f, 100); break;
                case UnitClass.CavalleriaLeggera: case UnitClass.ArcieriACavallo: case UnitClass.Esploratore: b.BlobShadow(0, 0, 2.6f, 3.8f); break;
                default: b.BlobShadow(0, 0, 3.0f, 4.2f); break;
            }
            Add(b, m, team);
            return b.Build();
        }

        /// <summary>Vero se i lavoratori sono le figure articolate di Blender (worker_0..2.vxm), non quelle procedurali.</summary>
        public static bool WorkerArticulated { get; private set; }

        /// <summary>Lavoratore disegnato con Blender (figura articolata come i fanti); null se manca il modello.</summary>
        static Mesh? BuildWorkerBlender(Color team, int tool)
        {
            var m = LoadVxm("worker_" + tool);
            if (m == null) return null;
            var b = new MeshBuilder();
            b.BlobShadow(0, 0, 1.0f, 1.0f);
            Add(b, m, team);
            WorkerArticulated = true;
            return b.Build();
        }

        static Mesh? BuildBuildingBlender(BuildingKind k, Color team)
        {
            var m = LoadVxm("bld_" + k);
            if (m == null) return null;
            var b = new MeshBuilder();
            Add(b, m, team);
            return b.Build();
        }

        /// <summary>Converte gli shader GLSL 330 in GLSL ES 100 (WebGL del browser).</summary>
        static string ToGles(string src, bool frag)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("#version 100\nprecision highp float;\n");
            if (frag) sb.Append("#define finalColor gl_FragColor\n#define texture texture2D\n");
            foreach (var raw in src.Replace("\r", "").Split('\n'))
            {
                string line = raw;
                if (line.StartsWith("#version")) continue;
                if (frag && line.StartsWith("out vec4 finalColor")) continue;
                if (line.StartsWith("in ")) line = (frag ? "varying " : "attribute ") + line.Substring(3);
                else if (line.StartsWith("out ")) line = "varying " + line.Substring(4);
                sb.Append(line).Append('\n');
            }
            return sb.ToString();
        }

        public static unsafe void Init()
        {
            Material = Raylib.LoadMaterialDefault();
            try
            {
                var shader = Program.IsWeb ? Raylib.LoadShaderFromMemory(ToGles(Vs, false), ToGles(Fs, true)) : Raylib.LoadShaderFromMemory(Vs, Fs);
                if (Raylib.IsShaderValid(shader))
                {
                    Material.Shader = shader;
                    _sunLoc = Raylib.GetShaderLocation(shader, "sunDir");
                    Raylib.SetShaderValue(shader, _sunLoc, _sun, ShaderUniformDataType.Vec3);
                    _lightVPLoc = Raylib.GetShaderLocation(shader, "lightVP");
                    _shadowMapLoc = Raylib.GetShaderLocation(shader, "shadowMap");
                    _shadowOnLoc = Raylib.GetShaderLocation(shader, "shadowOn");
                    _shadowTexelLoc = Raylib.GetShaderLocation(shader, "shadowTexel");
                    _shadowBiasLoc = Raylib.GetShaderLocation(shader, "shadowBias");
                    _camPosLoc = Raylib.GetShaderLocation(shader, "camPos");
                    Raylib.SetShaderValue(shader, _shadowOnLoc, 0f, ShaderUniformDataType.Float);
                    _lightPosLoc = Raylib.GetShaderLocation(shader, "lightPos");
                    _lightColLoc = Raylib.GetShaderLocation(shader, "lightCol");
                    _lightCountLoc = Raylib.GetShaderLocation(shader, "lightCount");
                    Raylib.SetShaderValue(shader, _lightCountLoc, 0, ShaderUniformDataType.Int);
                    _animLoc = Raylib.GetShaderLocation(shader, "anim");
                    _animALoc = Raylib.GetShaderLocation(shader, "animA");
                    _animBLoc = Raylib.GetShaderLocation(shader, "animB");
                    _animCLoc = Raylib.GetShaderLocation(shader, "animC");
                    _animDLoc = Raylib.GetShaderLocation(shader, "animD");
                    _animELoc = Raylib.GetShaderLocation(shader, "animE");
                    _animFLoc = Raylib.GetShaderLocation(shader, "animF");
                    _animGLoc = Raylib.GetShaderLocation(shader, "animG");
                    _terrainLoc = Raylib.GetShaderLocation(shader, "terrainDetail");
                    Lit = true;
                    SetAnim(0f, 0f);
                    SetPose(default);
                }
            }
            catch (Exception) { Lit = false; }

            for (int t = 0; t < 2; t++) BuildColor(t);
            for (int i = 0; i < 4; i++)
            {
                var fm = LoadVxm("forest_" + i); var om = LoadVxm("ore_" + i);
                if (fm != null) { var fb = new MeshBuilder(); Add(fb, fm, Color.White); _forest[i] = fb.Build(); } else _forest[i] = BuildForest(i);
                if (om != null) { var ob = new MeshBuilder(); Add(ob, om, Color.White); _ore[i] = ob.Build(); } else _ore[i] = BuildOre(i);
            }
            for (int k = 0; k < 14; k++)
            {
                var m = LoadVxm("bld_" + (BuildingKind)k);
                _anchors[k] = m != null ? m.Anchors : new FxAnchor[0];
                float top = 6f;
                if (m != null) { top = 0f; foreach (var p in m.P) top = Math.Max(top, p.Y); }
                _buildingTop[k] = top;
            }
            BuildingFx.Init();
            _farmField = BuildFarmField();
            _scaffold = PropBlender("prop_scaffold") ?? BuildScaffold();
            _arrow = PropBlender("fx_arrow") ?? BuildArrow();
            _stone = PropBlender("fx_stone") ?? BuildStone();
        }

        /// <summary>
        /// Freccia lungo +Z, centrata nell'origine: asta di legno, punta d'acciaio a foglia, legatura, tre penne (una rossa) e cocca.
        /// Proporzioni ingrandite come le figure, perché si legga dall'alto (prima era un'asticella chiara di sezione quadrata).
        /// </summary>
        /// <summary>Oggetto di scena da Blender (impalcatura, proiettili), senza colore di squadra; null se manca il .vxm.</summary>
        static Mesh? PropBlender(string name)
        {
            var m = LoadVxm(name);
            if (m == null) return null;
            var b = new MeshBuilder(); Add(b, m, Color.White); return b.Build();
        }

        static Mesh BuildStone() { var sb = new MeshBuilder(); sb.Sphere(0, 0, 0, 1.3f, new Color(96, 92, 86, 255), 3, 6); return sb.Build(); }

        static Mesh BuildArrow()
        {
            var b = new MeshBuilder();
            var wood = new Color(212, 180, 132, 255);
            var steel = new Color(196, 202, 210, 255);
            var steelDark = new Color(120, 126, 134, 255);
            var binding = new Color(60, 42, 30, 255);
            var white = new Color(238, 234, 224, 255);
            var red = new Color(178, 44, 36, 255);
            const float half = 1.9f;
            // Asta: cilindro a 6 lati lungo Z
            b.Push(); b.Translate(0, 0, -half); b.RotateX(MathF.PI * 0.5f); b.Cylinder(0, 0, 0, 0.1f, 0.1f, half * 2f, 6, wood); b.Pop();
            // Punta: gorbia (codolo) e lama a foglia, più larga dell'asta
            b.Push(); b.Translate(0, 0, half - 0.05f); b.RotateX(MathF.PI * 0.5f); b.Cylinder(0, 0, 0, 0.12f, 0.14f, 0.22f, 6, steelDark); b.Pop();
            b.Push(); b.Translate(0, 0, half + 0.17f); b.RotateX(MathF.PI * 0.5f); b.Cylinder(0, 0, 0, 0.14f, 0.34f, 0.18f, 4, steel); b.Pop();
            b.Push(); b.Translate(0, 0, half + 0.35f); b.RotateX(MathF.PI * 0.5f); b.Cone(0, 0, 0, 0.34f, 0.75f, 4, steel); b.Pop();
            // Legature davanti e dietro le penne
            foreach (float z in new[] { -half + 0.22f, -half + 1.18f })
            { b.Push(); b.Translate(0, 0, z); b.RotateX(MathF.PI * 0.5f); b.Cylinder(0, 0, 0, 0.12f, 0.12f, 0.08f, 6, binding); b.Pop(); }
            // Penne: tre alette a 120°, a trapezio (più alte dietro), visibili da entrambi i lati
            for (int k = 0; k < 3; k++)
            {
                float ang = k * MathF.PI * 2f / 3f + MathF.PI * 0.5f;
                var d = new Vector3(MathF.Cos(ang), MathF.Sin(ang), 0f);
                var n = new Vector3(-d.Y, d.X, 0f);
                float z0 = -half + 0.3f, z1 = -half + 1.2f, r0 = 0.09f;
                var a = d * r0 + new Vector3(0, 0, z0);
                var bb = d * r0 + new Vector3(0, 0, z1);
                var c = d * 0.3f + new Vector3(0, 0, z1 - 0.34f);
                var e = d * 0.48f + new Vector3(0, 0, z0 + 0.04f);
                var col = k == 0 ? red : white;
                b.Quad(a, bb, c, e, n, col);
                b.Quad(e, c, bb, a, -n, col);
            }
            // Cocca
            b.Push(); b.Translate(0, 0, -half - 0.12f); b.RotateX(MathF.PI * 0.5f); b.Cylinder(0, 0, 0, 0.11f, 0.12f, 0.14f, 6, binding); b.Pop();
            return b.Build();
        }

        public static unsafe void Draw(Mesh mesh, Matrix4x4 transform, Color tint)
        {
            Material.Maps[(int)MaterialMapIndex.Albedo].Color = tint;
            var t = Matrix4x4.Transpose(transform);
            if (CastShadows && Lit && tint.A == 255)
                _recNext.Add(new DrawRec { M = mesh, T = t, A = _poseA, B = _poseB, C = _poseC, D = _poseD, E = _poseE, F = _poseF, G = _poseG, Anim = _animNow });
            Raylib.DrawMesh(mesh, Material, t);
        }

        // ───────────── Persone ─────────────

        static Color Darker(Color c, float k) { return MeshBuilder.Mix(c, Color.Black, k); }
        static Color Lighter(Color c, float k) { return MeshBuilder.Mix(c, Color.White, k); }

        enum Weapon { Sword, Spear, Pike, Bow, Crossbow, Lance, None }

        /// <summary>Un uomo a piedi, alto circa 2,4 m (figura ingrandita per vedersi dall'alto). Origine ai piedi, fronte +Z.</summary>
        static void Man(MeshBuilder b, float x, float z, Color tunic, bool helmet, bool shield, Weapon weapon, float scale = 1f, float yRaise = 0f, Color? helmetColor = null, bool plume = false)
        {
            b.Push();
            b.Translate(x, yRaise, z);
            b.Scale(scale);
            // Gambe
            b.Box(-0.22f, 0f, 0f, 0.36f, 1.0f, 0.4f, Leather);
            b.Box(0.22f, 0f, 0f, 0.36f, 1.0f, 0.4f, Leather);
            // Torso (tunica del colore della squadra)
            b.Frustum(0f, 1.0f, 0f, 1.0f, 0.62f, 0.86f, 0.5f, 1.0f, tunic);
            b.Box(0f, 1.0f, 0f, 1.04f, 0.16f, 0.66f, Darker(Leather, 0.1f));   // cintura
            // Braccia
            b.Box(-0.62f, 1.18f, 0.05f, 0.28f, 0.8f, 0.3f, Darker(tunic, 0.15f));
            b.Box(0.62f, 1.18f, 0.05f, 0.28f, 0.8f, 0.3f, Darker(tunic, 0.15f));
            // Testa ed elmo
            b.Sphere(0f, 2.28f, 0f, 0.34f, Skin, 3, 8);
            if (helmet)
            {
                var hc = helmetColor ?? Steel;
                b.Cylinder(0f, 2.34f, 0f, 0.38f, 0.34f, 0.3f, 8, hc);
                b.Sphere(0f, 2.62f, 0f, 0.34f, hc, 2, 8);
                if (plume) b.Box(0f, 2.9f, -0.05f, 0.16f, 0.5f, 0.5f, Gold);
            }
            else b.Cylinder(0f, 2.5f, 0f, 0.36f, 0.3f, 0.2f, 8, Darker(Leather, 0.2f));
            if (shield)
            {
                // Scudo sul braccio sinistro, davanti al corpo, con bordo e umbone
                b.Box(-0.86f, 0.8f, 0.34f, 0.18f, 1.3f, 0.95f, Mix(tunic, Color.White, 0.1f));
                b.Box(-0.97f, 0.8f, 0.34f, 0.06f, 1.3f, 0.12f, Steel);
                b.Sphere(-0.98f, 1.42f, 0.34f, 0.2f, Steel, 2, 6);
            }
            switch (weapon)
            {
                case Weapon.Sword:
                    b.Box(0.7f, 1.35f, 0.65f, 0.1f, 0.12f, 1.1f, Steel);
                    b.Box(0.7f, 1.35f, 0.08f, 0.34f, 0.1f, 0.1f, DarkSteel);
                    break;
                case Weapon.Spear:
                    b.Beam(new Vector3(0.75f, 0.2f, 0.25f), new Vector3(0.75f, 4.2f, 0.9f), 0.1f, Wood);
                    b.Cone(0.75f, 4.2f, 0.9f, 0.14f, 0.5f, 4, Steel);
                    break;
                case Weapon.Pike:
                    b.Beam(new Vector3(0.75f, 0.3f, -0.3f), new Vector3(0.75f, 3.6f, 3.9f), 0.1f, Wood);
                    b.Cone(0.75f, 3.6f, 3.9f, 0.15f, 0.55f, 4, Steel);
                    break;
                case Weapon.Bow:
                    b.Beam(new Vector3(-0.7f, 0.8f, 0.5f), new Vector3(-0.7f, 1.7f, 0.9f), 0.08f, Wood);
                    b.Beam(new Vector3(-0.7f, 1.7f, 0.9f), new Vector3(-0.7f, 2.6f, 0.5f), 0.08f, Wood);
                    b.Beam(new Vector3(-0.7f, 0.8f, 0.5f), new Vector3(-0.7f, 2.6f, 0.5f), 0.03f, new Color(230, 226, 210, 255));
                    b.Box(0.2f, 1.1f, -0.5f, 0.3f, 0.9f, 0.3f, Leather); // faretra
                    break;
                case Weapon.Crossbow:
                    b.Box(0.5f, 1.3f, 0.6f, 0.14f, 0.14f, 1.2f, Wood);
                    b.Box(0.5f, 1.3f, 1.05f, 1.1f, 0.1f, 0.1f, DarkWood);
                    b.Box(0.2f, 1.1f, -0.5f, 0.3f, 0.9f, 0.3f, Leather);
                    break;
                case Weapon.Lance:
                    b.Beam(new Vector3(0.75f, 1.2f, -1.0f), new Vector3(0.75f, 1.7f, 3.4f), 0.11f, Wood);
                    b.Cone(0.75f, 1.7f, 3.4f, 0.14f, 0.55f, 4, Steel);
                    break;
            }
            b.Pop();
        }

        static Color Mix(Color a, Color b, float t) { return MeshBuilder.Mix(a, b, t); }

        /// <summary>Lavoratore: tunica di lana col cappuccio del colore della squadra, martello in mano e gerla sulle spalle.</summary>
        /// <summary>
        /// Lavoratore con parti animate (come le unità Blender): gambe 1 e 2 dall'anca, braccio destro con l'arnese (3) dalla spalla.
        /// Lo shader le ruota: cammina, martella al cantiere, spacca legna o picchia la roccia.
        /// </summary>
        static Mesh BuildWorker(Color team, int tool)
        {
            var b = new MeshBuilder();
            b.BlobShadow(0f, 0f, 0.9f, 0.9f);
            var tunic = Mix(new Color(150, 120, 80, 255), team, 0.35f);
            // Gambe, ciascuna col suo perno all'anca
            b.BeginPart(1, new Vector3(-0.22f, 1.0f, 0f)); b.Box(-0.22f, 0f, 0f, 0.36f, 1.0f, 0.4f, Leather); b.Box(-0.22f, 0f, 0.08f, 0.38f, 0.22f, 0.55f, Darker(Leather, 0.3f));
            b.BeginPart(2, new Vector3(0.22f, 1.0f, 0f)); b.Box(0.22f, 0f, 0f, 0.36f, 1.0f, 0.4f, Leather); b.Box(0.22f, 0f, 0.08f, 0.38f, 0.22f, 0.55f, Darker(Leather, 0.3f));
            b.EndPart();
            // Busto, cintura, braccio sinistro, testa
            b.Frustum(0f, 1.0f, 0f, 1.0f, 0.62f, 0.86f, 0.5f, 1.0f, tunic);
            b.Box(0f, 1.0f, 0f, 1.04f, 0.16f, 0.66f, Darker(Leather, 0.1f));
            b.Box(-0.62f, 1.18f, 0.05f, 0.28f, 0.8f, 0.3f, Darker(tunic, 0.15f));
            b.Sphere(0f, 2.28f, 0f, 0.34f, Skin, 3, 8);
            // Cappuccio e mantellina del colore della squadra (si riconosce da lontano)
            b.Cylinder(0f, 2.36f, 0f, 0.42f, 0.2f, 0.55f, 8, team);
            b.Frustum(0f, 1.72f, 0f, 1.2f, 0.8f, 0.7f, 0.5f, 0.28f, team);
            // Gerla con assi
            b.Box(0f, 1.2f, -0.55f, 0.75f, 0.9f, 0.4f, Thatch);
            b.Box(0.05f, 2.0f, -0.6f, 0.12f, 0.9f, 0.12f, Wood);
            b.Box(-0.15f, 2.0f, -0.62f, 0.12f, 0.8f, 0.12f, Wood);
            // Braccio destro con l'arnese: ruota attorno alla spalla
            b.BeginPart(3, new Vector3(0.62f, 1.9f, 0.05f));
            b.Box(0.62f, 1.18f, 0.05f, 0.28f, 0.8f, 0.3f, Darker(tunic, 0.15f));
            b.Sphere(0.66f, 1.12f, 0.12f, 0.15f, Skin, 2, 6);
            b.Beam(new Vector3(0.7f, 0.9f, 0.2f), new Vector3(0.7f, 1.9f, 0.75f), 0.09f, Wood);
            if (tool == 1)
            {
                // Ascia: lama larga di lato
                b.Box(0.7f, 1.6f, 0.95f, 0.08f, 0.45f, 0.42f, Steel);
            }
            else if (tool == 2)
            {
                // Piccone: punte in avanti e indietro
                b.Beam(new Vector3(0.7f, 1.95f, 0.35f), new Vector3(0.7f, 1.7f, 1.25f), 0.08f, DarkSteel);
                b.Beam(new Vector3(0.7f, 1.95f, 0.35f), new Vector3(0.7f, 1.55f, 0.05f), 0.08f, DarkSteel);
            }
            else b.Box(0.7f, 1.85f, 0.78f, 0.22f, 0.25f, 0.42f, DarkSteel);   // martello
            b.EndPart();
            return b.Build();
        }

        static void Horse(MeshBuilder b, Color coat, Color cloth, bool armored, float scale = 1f)
        {
            b.Push();
            b.Scale(scale);
            // Corpo e testa
            b.Box(0f, 1.35f, 0f, 1.15f, 1.15f, 3.0f, coat);
            b.Frustum(0f, 2.3f, 1.35f, 0.5f, 0.7f, 0.42f, 0.6f, 0.2f, coat);
            b.Push(); b.Translate(0, 2.0f, 1.5f); b.RotateX(-0.6f); b.Box(0f, 0f, 0f, 0.5f, 1.1f, 0.6f, coat); b.Pop();                 // collo
            b.Push(); b.Translate(0, 2.7f, 2.0f); b.RotateX(0.55f); b.Box(0f, 0f, 0f, 0.38f, 0.9f, 0.5f, Darker(coat, 0.1f)); b.Pop();    // muso
            b.Box(0f, 3.05f, 1.45f, 0.5f, 0.2f, 0.5f, Darker(coat, 0.2f));                                                              // criniera
            // Zampe e coda
            foreach (var lx in new[] { -0.35f, 0.35f })
                foreach (var lz in new[] { -1.15f, 1.15f })
                    b.Box(lx, 0f, lz, 0.28f, 1.45f, 0.3f, Darker(coat, 0.15f));
            b.Beam(new Vector3(0, 2.2f, -1.5f), new Vector3(0, 1.0f, -2.1f), 0.25f, Darker(coat, 0.35f));
            // Gualdrappa
            if (cloth.A > 0)
            {
                b.Box(0f, 1.2f, 0.1f, 1.32f, 1.1f, 2.0f, cloth);
                if (armored) { b.Box(0f, 1.6f, 1.45f, 0.62f, 0.9f, 0.4f, cloth); b.Box(0f, 3.0f, 2.2f, 0.3f, 0.5f, 0.2f, Steel); }
            }
            b.Box(0f, 2.55f, 0.1f, 0.9f, 0.18f, 0.9f, Leather);   // sella
            b.Pop();
        }

        static Mesh BuildUnit(UnitClass cls, Color team, bool specialCav)
        {
            var b = new MeshBuilder();
            if (specialCav)
            {
                b.BlobShadow(0, 0, 3.2f, 4.4f);
                Horse(b, new Color(236, 232, 224, 255), Mix(team, Gold, 0.4f), true, 1.2f);
                Man(b, 0f, 0f, Mix(team, Gold, 0.35f), true, true, Weapon.Lance, 1.15f, 2.8f, Gold, true);
                return b.Build();
            }
            var cloth = new Color((int)team.R, (int)team.G, (int)team.B, 255);
            var tunicLight = Mix(team, Color.White, 0.12f);
            switch (cls)
            {
                case UnitClass.FanteriaPesante:
                    b.BlobShadow(0, 0, 3.0f, 2.6f);
                    Man(b, 0f, 0.9f, tunicLight, true, true, Weapon.Sword, 1.1f);
                    Man(b, -1.5f, -0.8f, tunicLight, true, true, Weapon.Sword, 1.1f);
                    Man(b, 1.5f, -0.8f, tunicLight, true, true, Weapon.Sword, 1.1f);
                    break;
                case UnitClass.FanteriaLeggera:
                    b.BlobShadow(0, 0, 3.0f, 2.6f);
                    Man(b, 0f, 0.9f, cloth, false, true, Weapon.Sword, 1.0f);
                    Man(b, -1.5f, -0.8f, cloth, false, true, Weapon.Spear, 1.0f);
                    Man(b, 1.5f, -0.8f, cloth, false, false, Weapon.Sword, 1.0f);
                    break;
                case UnitClass.Picchieri:
                    b.BlobShadow(0, 0, 3.0f, 2.6f);
                    Man(b, 0f, 0.9f, cloth, true, false, Weapon.Pike, 1.05f);
                    Man(b, -1.5f, -0.8f, cloth, true, false, Weapon.Pike, 1.05f);
                    Man(b, 1.5f, -0.8f, cloth, true, false, Weapon.Pike, 1.05f);
                    break;
                case UnitClass.Arcieri:
                    b.BlobShadow(0, 0, 3.0f, 2.6f);
                    Man(b, 0f, 0.9f, cloth, false, false, Weapon.Bow, 1.0f);
                    Man(b, -1.5f, -0.8f, cloth, false, false, Weapon.Bow, 1.0f);
                    Man(b, 1.5f, -0.8f, cloth, false, false, Weapon.Bow, 1.0f);
                    break;
                case UnitClass.Balestrieri:
                    b.BlobShadow(0, 0, 3.0f, 2.6f);
                    Man(b, 0f, 0.9f, cloth, true, false, Weapon.Crossbow, 1.0f, 0f, DarkSteel);
                    Man(b, -1.5f, -0.8f, cloth, true, false, Weapon.Crossbow, 1.0f, 0f, DarkSteel);
                    Man(b, 1.5f, -0.8f, cloth, true, false, Weapon.Crossbow, 1.0f, 0f, DarkSteel);
                    break;
                case UnitClass.Speciale:
                    b.BlobShadow(0, 0, 3.2f, 2.8f);
                    Man(b, 0f, 0.9f, Mix(team, Gold, 0.35f), true, true, Weapon.Sword, 1.25f, 0f, Gold, true);
                    Man(b, -1.7f, -0.8f, Mix(team, Gold, 0.35f), true, true, Weapon.Sword, 1.2f, 0f, Gold, true);
                    Man(b, 1.7f, -0.8f, Mix(team, Gold, 0.35f), true, true, Weapon.Sword, 1.2f, 0f, Gold, true);
                    break;
                case UnitClass.CavalleriaPesante:
                    b.BlobShadow(0, 0, 3.0f, 4.2f);
                    Horse(b, new Color(96, 66, 44, 255), cloth, true, 1.15f);
                    Man(b, 0f, 0f, tunicLight, true, true, Weapon.Lance, 1.1f, 2.7f);
                    break;
                case UnitClass.CavalleriaLeggera:
                    b.BlobShadow(0, 0, 2.6f, 3.8f);
                    Horse(b, new Color(140, 100, 62, 255), new Color(0, 0, 0, 0), false, 1.0f);
                    Man(b, 0f, 0f, cloth, false, false, Weapon.Spear, 1.0f, 2.45f);
                    break;
                case UnitClass.ArcieriACavallo:
                    b.BlobShadow(0, 0, 2.6f, 3.8f);
                    Horse(b, new Color(168, 128, 84, 255), new Color(0, 0, 0, 0), false, 1.0f);
                    Man(b, 0f, 0f, cloth, false, false, Weapon.Bow, 1.0f, 2.45f);
                    break;
                case UnitClass.Esploratore:
                    b.BlobShadow(0, 0, 2.6f, 3.8f);
                    Horse(b, new Color(196, 190, 178, 255), new Color(0, 0, 0, 0), false, 1.0f);
                    Man(b, 0f, 0f, cloth, false, false, Weapon.None, 1.0f, 2.45f);
                    break;
                case UnitClass.Ariete:
                    b.BlobShadow(0, 0, 3.8f, 6.5f, 100);
                    BuildRam(b, cloth);
                    break;
                case UnitClass.Mangano:
                    b.BlobShadow(0, 0, 4.2f, 5.0f, 100);
                    BuildMangonel(b, cloth);
                    break;
                case UnitClass.Balista:
                    b.BlobShadow(0, 0, 3.4f, 4.0f, 100);
                    BuildBallista(b, cloth);
                    break;
            }
            return b.Build();
        }

        static void Wheel(MeshBuilder b, float x, float y, float z, float r)
        {
            b.Push(); b.Translate(x, y, z); b.RotateZ(MathF.PI * 0.5f);
            b.Cylinder(0f, -0.25f, 0f, r, r, 0.5f, 10, DarkWood);
            b.Pop();
        }

        static void BuildRam(MeshBuilder b, Color team)
        {
            b.Box(0f, 0.7f, 0f, 3.4f, 0.35f, 7.5f, Wood);                        // telaio
            Wheel(b, -1.7f, 0.7f, -2.4f, 0.7f); Wheel(b, 1.7f, 0.7f, -2.4f, 0.7f);
            Wheel(b, -1.7f, 0.7f, 2.4f, 0.7f); Wheel(b, 1.7f, 0.7f, 2.4f, 0.7f);
            foreach (var px in new[] { -1.4f, 1.4f })
                foreach (var pz in new[] { -2.8f, 2.8f }) b.Box(px, 1.0f, pz, 0.3f, 3.3f, 0.3f, DarkWood);
            b.GableRoof(0f, 4.2f, 0f, 3.2f, 6.2f, 1.7f, Mix(team, Wood, 0.35f), 0.3f);   // tetto di protezione
            b.Push(); b.Translate(0f, 2.3f, 0f); b.RotateX(MathF.PI * 0.5f);
            b.Cylinder(0f, -4.2f, 0f, 0.55f, 0.55f, 8.4f, 8, Wood);                     // tronco
            b.Cone(0f, -4.5f, 0f, 0.7f, 0.9f, 8, DarkSteel);                           // testa di ferro (ruotata: punta verso +Z)
            b.Pop();
        }

        static void BuildMangonel(MeshBuilder b, Color team)
        {
            b.Box(0f, 0.6f, 0f, 3.6f, 0.4f, 6.4f, Wood);
            Wheel(b, -1.8f, 0.8f, -2.0f, 0.7f); Wheel(b, 1.8f, 0.8f, -2.0f, 0.7f); Wheel(b, -1.8f, 0.8f, 2.0f, 0.7f); Wheel(b, 1.8f, 0.8f, 2.0f, 0.7f);
            foreach (var px in new[] { -1.2f, 1.2f })
            {
                b.Beam(new Vector3(px, 0.8f, -1.6f), new Vector3(px, 3.9f, -0.3f), 0.32f, DarkWood);
                b.Beam(new Vector3(px, 0.8f, 1.4f), new Vector3(px, 3.9f, -0.3f), 0.32f, DarkWood);
            }
            b.Beam(new Vector3(-1.3f, 3.9f, -0.3f), new Vector3(1.3f, 3.9f, -0.3f), 0.3f, DarkWood);
            b.Beam(new Vector3(0f, 3.9f, -0.3f), new Vector3(0f, 6.2f, -3.0f), 0.28f, Wood);          // braccio
            b.Box(0f, 5.0f, -3.4f, 1.0f, 1.0f, 1.0f, DarkStone);                                      // contrappeso
            b.Sphere(0f, 6.2f, -3.0f, 0.45f, Mix(team, Color.White, 0.1f), 2, 6);
            b.Box(0f, 1.1f, 2.2f, 1.2f, 0.6f, 1.2f, team);
        }

        static void BuildBallista(MeshBuilder b, Color team)
        {
            b.Box(0f, 0.55f, 0f, 2.4f, 0.4f, 3.6f, Wood);
            Wheel(b, -1.2f, 0.65f, -1.0f, 0.55f); Wheel(b, 1.2f, 0.65f, -1.0f, 0.55f); Wheel(b, -1.2f, 0.65f, 1.2f, 0.55f); Wheel(b, 1.2f, 0.65f, 1.2f, 0.55f);
            b.Box(0f, 1.0f, 0f, 0.5f, 1.4f, 0.5f, DarkWood);
            b.Box(0f, 2.3f, 0.4f, 0.35f, 0.35f, 4.2f, Wood);                                          // guida
            b.Beam(new Vector3(-2.8f, 2.4f, 0.4f), new Vector3(0f, 2.5f, 0.2f), 0.2f, DarkWood);       // bracci
            b.Beam(new Vector3(2.8f, 2.4f, 0.4f), new Vector3(0f, 2.5f, 0.2f), 0.2f, DarkWood);
            b.Beam(new Vector3(-2.8f, 2.4f, 0.4f), new Vector3(2.8f, 2.4f, 0.4f), 0.05f, new Color(230, 226, 210, 255));
            b.Cone(0f, 2.55f, 2.6f, 0.22f, 0.9f, 4, DarkSteel);
            b.Box(0f, 1.3f, -1.3f, 1.0f, 0.5f, 0.6f, team);
        }

        // ───────────── Stendardo, alberi, giacimenti, campi ─────────────

        static Mesh BuildBanner(Color team)
        {
            var b = new MeshBuilder();
            b.Cylinder(0f, 0f, 0f, 0.14f, 0.1f, 9f, 6, DarkWood);
            b.Quad(new Vector3(0, 8.6f, 0), new Vector3(0, 8.6f, 3.4f), new Vector3(0, 6.0f, 3.4f), new Vector3(0, 6.0f, 0), Vector3.UnitX, team);
            b.Quad(new Vector3(0, 8.6f, 3.4f), new Vector3(0, 8.6f, 0), new Vector3(0, 6.0f, 0), new Vector3(0, 6.0f, 3.4f), -Vector3.UnitX, team);
            b.Sphere(0f, 9.2f, 0f, 0.3f, Gold, 2, 6);
            return b.Build();
        }

        static void Tree(MeshBuilder b, float x, float z, float s, int variant)
        {
            b.Push(); b.Translate(x, 0, z); b.Scale(s);
            b.Cylinder(0f, 0f, 0f, 0.35f, 0.25f, 2.2f, 5, DarkWood);
            var g1 = variant % 2 == 0 ? new Color(46, 112, 58, 255) : new Color(60, 126, 56, 255);
            b.Cone(0f, 1.4f, 0f, 2.1f, 3.0f, 7, g1);
            b.Cone(0f, 3.0f, 0f, 1.6f, 2.8f, 7, Mix(g1, Color.White, 0.08f));
            b.Cone(0f, 4.4f, 0f, 1.0f, 2.4f, 7, Mix(g1, Color.White, 0.16f));
            b.Pop();
        }

        static Mesh BuildForest(int seed)
        {
            var b = new MeshBuilder();
            var rng = new Random(seed * 131 + 7);
            for (int i = 0; i < 9; i++)
            {
                float a = (float)(rng.NextDouble() * Math.PI * 2), r = (float)(Math.Sqrt(rng.NextDouble()) * 9.5);
                Tree(b, MathF.Cos(a) * r, MathF.Sin(a) * r, 0.9f + (float)rng.NextDouble() * 0.7f, i);
            }
            return b.Build();
        }

        static Mesh BuildOre(int seed)
        {
            var b = new MeshBuilder();
            var rng = new Random(seed * 977 + 13);
            for (int i = 0; i < 7; i++)
            {
                float a = (float)(rng.NextDouble() * Math.PI * 2), r = (float)(Math.Sqrt(rng.NextDouble()) * 7.0);
                float s = 0.9f + (float)rng.NextDouble() * 1.2f;
                bool gold = i % 3 != 0;
                b.Push(); b.Translate(MathF.Cos(a) * r, 0, MathF.Sin(a) * r); b.RotateY((float)rng.NextDouble() * 6f);
                b.Frustum(0f, 0f, 0f, 2.6f * s, 2.2f * s, 1.0f * s, 0.8f * s, 1.8f * s, gold ? Gold : DarkStone);
                b.Cone(0f, 1.8f * s, 0f, 0.55f * s, 1.0f * s, 5, gold ? Lighter(Gold, 0.25f) : Stone);
                b.Pop();
            }
            return b.Build();
        }

        static Mesh BuildFarmField()
        {
            var b = new MeshBuilder();
            const float s = 8.5f;
            for (int i = 0; i < 6; i++)
            {
                float z0 = -s + i * (2 * s / 6f), z1 = z0 + 2 * s / 6f - 0.5f;
                var c = i % 2 == 0 ? new Color(176, 160, 86, 255) : new Color(146, 128, 66, 255);
                b.Quad(new Vector3(-s, 0.2f, z0), new Vector3(s, 0.2f, z0), new Vector3(s, 0.2f, z1), new Vector3(-s, 0.2f, z1), Vector3.UnitY, c);
            }
            return b.Build();
        }

        static Mesh BuildScaffold()
        {
            var b = new MeshBuilder();
            foreach (var x in new[] { -1f, 1f })
                foreach (var z in new[] { -1f, 1f }) b.Box(x, 0, z, 0.12f, 1f, 0.12f, DarkWood);
            for (int i = 1; i <= 3; i++)
            {
                float y = i * 0.3f;
                b.Box(0, y, -1, 2f, 0.06f, 0.1f, Wood); b.Box(0, y, 1, 2f, 0.06f, 0.1f, Wood);
                b.Box(-1, y, 0, 0.1f, 0.06f, 2f, Wood); b.Box(1, y, 0, 0.1f, 0.06f, 2f, Wood);
            }
            return b.Build();
        }

        // ───────────── Edifici ─────────────

        static void Flag(MeshBuilder b, float x, float y, float z, float height, Color team)
        {
            b.Cylinder(x, y, z, 0.12f, 0.1f, height, 6, DarkWood);
            b.Quad(new Vector3(x, y + height, z), new Vector3(x + 2.6f, y + height - 0.4f, z), new Vector3(x + 2.6f, y + height - 1.8f, z), new Vector3(x, y + height - 1.6f, z), Vector3.UnitZ, team);
            b.Quad(new Vector3(x + 2.6f, y + height - 0.4f, z), new Vector3(x, y + height, z), new Vector3(x, y + height - 1.6f, z), new Vector3(x + 2.6f, y + height - 1.8f, z), -Vector3.UnitZ, team);
        }

        static void Crenellations(MeshBuilder b, float cx, float cy, float cz, float w, float d, float h, Color c)
        {
            int nx = Math.Max(2, (int)(w / 2.2f)), nz = Math.Max(2, (int)(d / 2.2f));
            for (int i = 0; i < nx; i += 2)
            {
                float x = cx - w * 0.5f + (i + 0.5f) * w / nx;
                b.Box(x, cy, cz - d * 0.5f + 0.3f, w / nx * 0.8f, h, 0.6f, c);
                b.Box(x, cy, cz + d * 0.5f - 0.3f, w / nx * 0.8f, h, 0.6f, c);
            }
            for (int i = 0; i < nz; i += 2)
            {
                float z = cz - d * 0.5f + (i + 0.5f) * d / nz;
                b.Box(cx - w * 0.5f + 0.3f, cy, z, 0.6f, h, d / nz * 0.8f, c);
                b.Box(cx + w * 0.5f - 0.3f, cy, z, 0.6f, h, d / nz * 0.8f, c);
            }
        }

        static void RoundTower(MeshBuilder b, float x, float z, float r, float h, Color team, bool cone = true)
        {
            b.Cylinder(x, 0f, z, r * 1.08f, r, h, 10, Stone);
            b.Cylinder(x, h, z, r * 1.25f, r * 1.25f, 0.9f, 10, DarkStone);
            if (cone) b.Cone(x, h + 0.9f, z, r * 1.35f, r * 1.9f, 10, team);
        }

        static Mesh BuildBuilding(BuildingKind kind, Color team)
        {
            var b = new MeshBuilder();
            var roof = Darker(team, 0.15f);
            switch (kind)
            {
                case BuildingKind.Municipio:
                {
                    b.Box(0f, 0f, 0f, 25f, 3.0f, 25f, DarkStone);
                    b.Box(0f, 3.0f, 0f, 20f, 6.5f, 20f, Stone);
                    Crenellations(b, 0f, 9.5f, 0f, 20f, 20f, 1.4f, Stone);
                    b.Box(0f, 9.5f, 0f, 12f, 8.5f, 12f, Plaster);
                    b.Frustum(0f, 18f, 0f, 14f, 14f, 1.2f, 1.2f, 7f, roof);
                    Flag(b, 0f, 25f, 0f, 7f, team);
                    foreach (var sx in new[] { -1f, 1f })
                        foreach (var sz in new[] { -1f, 1f }) RoundTower(b, sx * 10.8f, sz * 10.8f, 2.8f, 13f, team);
                    b.Box(0f, 0f, 12.5f, 5f, 5f, 0.6f, new Color(60, 44, 32, 255));                // portone
                    b.Box(-4f, 3f, 10.2f, 2f, 3f, 0.4f, team); b.Box(4f, 3f, 10.2f, 2f, 3f, 0.4f, team);
                    break;
                }
                case BuildingKind.Castello:
                {
                    b.Box(0f, 0f, 0f, 22f, 1.5f, 22f, DarkStone);
                    foreach (var s in new[] { -1f, 1f })
                    {
                        b.Box(s * 10f, 0f, 0f, 2.2f, 8f, 22f, Stone);
                        b.Box(0f, 0f, s * 10f, 22f, 8f, 2.2f, Stone);
                    }
                    Crenellations(b, 0f, 8f, 0f, 22f, 22f, 1.2f, Stone);
                    foreach (var sx in new[] { -1f, 1f })
                        foreach (var sz in new[] { -1f, 1f }) RoundTower(b, sx * 10.5f, sz * 10.5f, 3.4f, 14f, team);
                    b.Box(0f, 1.5f, 0f, 9f, 13f, 9f, Plaster);
                    Crenellations(b, 0f, 14.5f, 0f, 9f, 9f, 1.2f, Stone);
                    b.Frustum(0f, 15.5f, 0f, 9f, 9f, 0.8f, 0.8f, 4f, roof);
                    Flag(b, 0f, 19f, 0f, 7f, team);
                    b.Box(0f, 0f, 11f, 5f, 5f, 0.6f, new Color(60, 44, 32, 255));
                    break;
                }
                case BuildingKind.Torre:
                    b.Cylinder(0f, 0f, 0f, 4.4f, 3.4f, 14f, 10, Stone);
                    b.Cylinder(0f, 14f, 0f, 4.6f, 4.6f, 1.2f, 10, DarkStone);
                    b.Cone(0f, 15.2f, 0f, 4.8f, 6.0f, 10, team);
                    b.Box(0f, 7f, 3.2f, 1.0f, 2.0f, 0.5f, new Color(30, 26, 22, 255));
                    Flag(b, 0f, 21f, 0f, 3.5f, team);
                    break;
                case BuildingKind.Muro:
                    b.Box(0f, 0f, 0f, 5.6f, 5.2f, 4.2f, Stone);
                    Crenellations(b, 0f, 5.2f, 0f, 5.6f, 4.2f, 1.1f, DarkStone);
                    break;
                case BuildingKind.Fattoria:
                    b.Box(0f, 0f, 0f, 5.6f, 2.8f, 4.6f, Plaster);
                    b.GableRoof(0f, 2.8f, 0f, 5.6f, 4.6f, 2.2f, Thatch, 0.5f);
                    Flag(b, 3.4f, 0f, 2.2f, 4.0f, team);
                    break;
                case BuildingKind.Granaio:
                    b.Box(0f, 0f, 0f, 11f, 4.6f, 8f, Wood);
                    b.GableRoof(0f, 4.6f, 0f, 11f, 8f, 3.4f, roof, 0.6f);
                    b.Box(0f, 0f, 4.05f, 3.6f, 3.4f, 0.4f, DarkWood);
                    for (int i = 0; i < 3; i++) b.Cylinder(-3.5f + i * 1.7f, 0f, 6.0f, 0.8f, 0.8f, 1.2f, 8, Thatch);
                    Flag(b, 5.5f, 4.6f, 0f, 5f, team);
                    break;
                case BuildingKind.Segheria:
                    b.Box(0f, 0f, 0f, 6.5f, 0.4f, 5.5f, DarkWood);
                    foreach (var px in new[] { -2.8f, 2.8f }) foreach (var pz in new[] { -2.2f, 2.2f }) b.Box(px, 0.4f, pz, 0.4f, 3.4f, 0.4f, Wood);
                    b.GableRoof(0f, 3.8f, 0f, 6f, 5.4f, 1.4f, roof, 0.4f);
                    for (int i = 0; i < 4; i++) { b.Push(); b.Translate(-1.5f + i * 1.0f, 0.5f, 3.7f); b.RotateZ(MathF.PI * 0.5f); b.Cylinder(0f, -0.5f, 0f, 0.4f, 0.4f, 1.0f, 8, Wood); b.Pop(); }
                    b.Cylinder(0f, 0.4f, 0f, 1.4f, 1.4f, 0.2f, 12, DarkSteel);
                    Flag(b, -3.4f, 0.4f, 2.6f, 5f, team);
                    break;
                case BuildingKind.Miniera:
                    b.Frustum(0f, 0f, 0f, 9f, 8f, 3f, 3f, 4.5f, DarkStone);
                    b.Box(0f, 0f, 3.6f, 3.2f, 3.0f, 1.0f, new Color(24, 20, 18, 255));
                    b.Box(-1.8f, 0f, 4.1f, 0.4f, 3.4f, 0.4f, Wood); b.Box(1.8f, 0f, 4.1f, 0.4f, 3.4f, 0.4f, Wood);
                    b.Box(0f, 3.2f, 4.1f, 4.2f, 0.4f, 0.5f, Wood);
                    b.Box(2.8f, 0f, 5.2f, 1.6f, 0.9f, 1.2f, DarkSteel);
                    b.Sphere(2.8f, 0.9f, 5.2f, 0.7f, Gold, 2, 6);
                    Flag(b, -3.5f, 0f, 3.5f, 5f, team);
                    break;
                case BuildingKind.Fabbro:
                    b.Box(0f, 0f, 0f, 9f, 3.8f, 8f, Stone);
                    b.GableRoof(0f, 3.8f, 0f, 9f, 8f, 3f, Darker(roof, 0.2f), 0.5f);
                    b.Box(3f, 3.8f, -2f, 1.4f, 4.6f, 1.4f, DarkStone);                              // camino
                    b.Box(-2.5f, 0f, 5.2f, 1.6f, 1.1f, 1.0f, DarkSteel);                           // incudine
                    b.Box(0f, 0f, 4.05f, 2.6f, 3f, 0.3f, new Color(40, 30, 24, 255));
                    Flag(b, -4f, 3.8f, 0f, 4.5f, team);
                    break;
                case BuildingKind.Caserma:
                    b.Box(0f, 0f, 0f, 13f, 4.4f, 9f, Plaster);
                    b.GableRoof(0f, 4.4f, 0f, 13f, 9f, 3.6f, roof, 0.6f);
                    b.Box(0f, 0f, 4.55f, 3.2f, 3.4f, 0.3f, DarkWood);
                    foreach (var sx in new[] { -6.3f, 6.3f }) b.Cylinder(sx, 0f, 5f, 0.5f, 0.5f, 3f, 6, DarkWood);
                    Flag(b, 0f, 8f, 0f, 5f, team);
                    break;
                case BuildingKind.TiroConArco:
                    b.Box(0f, 0f, -2f, 11f, 3.6f, 5f, Wood);
                    b.GableRoof(0f, 3.6f, -2f, 11f, 5f, 2.6f, roof, 0.5f);
                    foreach (var sx in new[] { -3.5f, 0f, 3.5f })
                    {
                        b.Cylinder(sx, 0f, 5.2f, 0.12f, 0.12f, 2f, 5, DarkWood);
                        b.Push(); b.Translate(sx, 2.2f, 5.2f); b.RotateX(MathF.PI * 0.5f);
                        b.Cylinder(0f, -0.15f, 0f, 1.2f, 1.2f, 0.3f, 12, Plaster); b.Cylinder(0f, -0.2f, 0f, 0.7f, 0.7f, 0.4f, 12, team); b.Cylinder(0f, -0.25f, 0f, 0.25f, 0.25f, 0.5f, 10, Gold);
                        b.Pop();
                    }
                    Flag(b, 5.2f, 3.6f, -3f, 4f, team);
                    break;
                case BuildingKind.Scuderia:
                    b.Box(0f, 0f, 0f, 13f, 3.6f, 8f, Wood);
                    b.GableRoof(0f, 3.6f, 0f, 13f, 8f, 3.2f, roof, 0.6f);
                    b.Box(-3.6f, 0f, 4.05f, 3.4f, 2.8f, 0.3f, new Color(40, 30, 24, 255)); b.Box(3.6f, 0f, 4.05f, 3.4f, 2.8f, 0.3f, new Color(40, 30, 24, 255));
                    b.Box(0f, 0f, 6.2f, 4f, 1.2f, 1.6f, Thatch);
                    Flag(b, 6f, 3.6f, 0f, 4.5f, team);
                    break;
                case BuildingKind.LaboratorioAssedio:
                    b.Box(0f, 0f, 0f, 12f, 4.0f, 9f, Wood);
                    b.GableRoof(0f, 4f, 0f, 12f, 9f, 2.6f, Darker(roof, 0.15f), 0.5f);
                    b.Beam(new Vector3(-5f, 0f, 6f), new Vector3(-5f, 7f, 6f), 0.4f, DarkWood);
                    b.Beam(new Vector3(-5f, 7f, 6f), new Vector3(1f, 7f, 6f), 0.4f, DarkWood);
                    b.Beam(new Vector3(-5f, 0f, 6f), new Vector3(0f, 7f, 6f), 0.25f, Wood);
                    b.Push(); b.Translate(3f, 1.4f, 6f); b.RotateZ(MathF.PI * 0.5f); b.Cylinder(0f, -0.3f, 0f, 1.4f, 1.4f, 0.6f, 10, DarkWood); b.Pop();
                    Flag(b, 5.5f, 4f, -3f, 4.5f, team);
                    break;
                case BuildingKind.Universita:
                    b.Box(0f, 0f, 0f, 15f, 6.5f, 11f, Plaster);
                    foreach (var sx in new[] { -5.5f, -2.8f, 0f, 2.8f, 5.5f }) b.Cylinder(sx, 0f, 5.9f, 0.55f, 0.5f, 6f, 8, Stone);
                    b.Box(0f, 6f, 5.9f, 14f, 0.8f, 1.6f, Stone);
                    b.GableRoof(0f, 6.5f, 0f, 14f, 11f, 3.2f, roof, 0.5f);
                    b.Cylinder(0f, 9.5f, 0f, 3.2f, 3.0f, 2.0f, 12, Stone);
                    b.Sphere(0f, 11.2f, 0f, 3.0f, Lighter(roof, 0.1f), 4, 12);
                    Flag(b, 0f, 14f, 0f, 4f, team);
                    break;
                default:
                    b.Box(0f, 0f, 0f, 6f, 4f, 6f, Plaster);
                    break;
            }
            return b.Build();
        }
    }
}
