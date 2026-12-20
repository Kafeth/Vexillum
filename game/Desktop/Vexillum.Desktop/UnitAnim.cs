using System;
using System.Numerics;
using Vexillum.Core;

namespace Vexillum.Desktop
{
    /// <summary>
    /// Andature delle unità: uomini a piedi (passo e corsa), cavalli (passo, trotto, galoppo corto, galoppo), serventi delle macchine.
    ///
    /// Il ciclo non va a tempo ma a spazio: la fase avanza di (metri percorsi / lunghezza della falcata), così il piede in appoggio
    /// resta fermo sul terreno mentre il corpo gli passa sopra. La falcata cresce con la velocità secondo il numero di Froude
    /// (v² / g·gamba), come negli animali veri; da una certa velocità l'uomo passa alla corsa e il cavallo al trotto e al galoppo.
    ///
    /// Le gambe si muovono per cinematica inversa: si decide dove sta il piede (in appoggio scorre all'indietro alla velocità
    /// del corpo, in volo si stacca, avanza e si ritrae un poco prima di posarsi) e si ricavano anca e ginocchio con la legge
    /// dei coseni. Il punto più basso della suola (tallone, pianta o punta) si posa sul terreno: il piede rulla dal tallone alla
    /// punta. L'altezza del bacino segue la gamba in appoggio (pendolo rovesciato nel passo, molla e volo nella corsa).
    ///
    /// Geometria in unità Blender dei modelli (tools/icons/humans.py), assi del gioco: y in alto, z in avanti. Un vettore (y, z)
    /// è un Vector2 con X = y e Y = z. Angoli come nello shader: positivo ruota l'arto all'indietro.
    /// </summary>
    public static class UnitAnim
    {
        // ───── Geometria ─────

        // Uomo: anca, ginocchio, punto della suola sotto la caviglia, tallone e punta (humans.py: HIP_Z, KNEE_Z, piede)
        static readonly Vector2 HHip = new Vector2(1.0f, 0f), HKnee = new Vector2(0.55f, 0.02f), HFoot = new Vector2(0.0f, 0.02f);
        static readonly Vector2 HHeel = new Vector2(0.0f, -0.09f), HToe = new Vector2(0.0f, 0.31f);
        // Cavallo: spalla e anca (perni alti), ginocchio e garretto, suola dello zoccolo; davanti e dietro
        static readonly Vector2 FTop = new Vector2(1.2f, 0.66f), FKnee = new Vector2(0.6f, 0.70f), FFoot = new Vector2(0.0f, 0.76f);
        static readonly Vector2 BTop = new Vector2(1.2f, -0.74f), BKnee = new Vector2(0.6f, -0.86f), BFoot = new Vector2(0.0f, -0.76f);
        const float HoofHalf = 0.08f;
        const float Tau = MathF.PI * 2f;

        /// <summary>Angolo di un vettore (y, z) misurato dalla verticale in giù; negativo = in avanti.</summary>
        static float Ang(Vector2 v) { return MathF.Atan2(-v.Y, -v.X); }

        static Vector2 Rot(Vector2 v, float a)
        {
            float c = MathF.Cos(a), s = MathF.Sin(a);
            return new Vector2(c * v.X - s * v.Y, s * v.X + c * v.Y);
        }

        /// <summary>
        /// Cinematica inversa a due segmenti nel piano di marcia. bend = +1: il ginocchio sporge in avanti (uomo, zampa anteriore);
        /// -1: sporge all'indietro (garretto). Restituisce gli angoli dello shader: upper attorno al perno alto, lower attorno al ginocchio.
        /// </summary>
        static void Ik(Vector2 top, Vector2 knee, Vector2 foot, Vector2 target, float bend, out float upper, out float lower)
        {
            var t0 = knee - top; var s0 = foot - knee;
            float la = t0.Length(), lb = s0.Length();
            float d = target.Length();
            d = Math.Clamp(d, MathF.Abs(la - lb) + 1e-3f, la + lb - 1e-4f);
            float phiD = Ang(target);
            float alpha = MathF.Acos(Math.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f));
            float beta = MathF.Acos(Math.Clamp((lb * lb + d * d - la * la) / (2f * lb * d), -1f, 1f));
            float phiT = phiD - bend * alpha, phiS = phiD + bend * beta;
            upper = phiT - Ang(t0);
            lower = phiS - Ang(s0) - upper;
        }

        /// <summary>Posizione (rispetto al perno alto) di un punto del segmento basso dopo la posa.</summary>
        static Vector2 Point(Vector2 top, Vector2 knee, Vector2 p, float upper, float lower)
        {
            return Rot(knee - top, upper) + Rot(p - knee, upper + lower);
        }

        /// <summary>
        /// Gamba con il piede su un bersaglio; il punto più basso della suola (fra tallone e punta) va all'altezza voluta:
        /// prima si mira con la caviglia, poi si alza il bersaglio di quanto tallone o punta scendono sotto.
        /// </summary>
        static void Leg(Vector2 top, Vector2 knee, Vector2 foot, Vector2 heel, Vector2 toe, Vector2 target, float bend, out float upper, out float lower)
        {
            Ik(top, knee, foot, target, bend, out upper, out lower);
            for (int it = 0; it < 2; it++)
            {
                var f = Point(top, knee, foot, upper, lower);
                float low = Math.Min(Point(top, knee, heel, upper, lower).X, Point(top, knee, toe, upper, lower).X);
                float under = f.X - low;   // quanto la suola scende sotto la caviglia in questa posa
                if (under <= 1e-4f) break;
                Ik(top, knee, foot, new Vector2(target.X + under, target.Y), bend, out upper, out lower);
            }
        }

        // ───── Traiettoria del piede ─────

        static float Frac(float v) { return v - MathF.Floor(v); }
        static float Smooth(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (3f - 2f * t); }
        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }

        /// <summary>
        /// Piede nella fase u (0 = posa): in appoggio (u &lt; duty) scorre da +A a −A (A = metà del tratto percorso dal corpo
        /// durante l'appoggio), in volo torna avanti con una curva di Hermite che parte e arriva alla stessa velocità del terreno
        /// (niente scatti) e si ritrae appena prima di posarsi. z avanti, y sollevamento; peak sposta il culmine verso l'inizio.
        /// </summary>
        static void Foot(float u, float stride, float duty, float lift, float peak, out float z, out float y, out bool stance, out float sp)
        {
            u = Frac(u);
            float a = stride * duty * 0.5f;
            if (u < duty)
            {
                stance = true;
                sp = u / duty;
                z = a - stride * u;
                y = 0f;
                return;
            }
            stance = false;
            float s = (u - duty) / (1f - duty);
            sp = s;
            // Hermite: p0 = −A, p1 = +A, tangenti = velocità del terreno in unità di s
            float m = -stride * (1f - duty);
            float s2 = s * s, s3 = s2 * s;
            z = (2f * s3 - 3f * s2 + 1f) * -a + (s3 - 2f * s2 + s) * m + (-2f * s3 + 3f * s2) * a + (s3 - s2) * m;
            float q = MathF.Pow(s, peak);
            y = lift * MathF.Pow(MathF.Sin(MathF.PI * q), 1.3f);
        }

        // ───── Stato per figura ─────

        public struct State
        {
            public float Phase;        // fase della falcata (0..1, continua)
            public float Speed;        // velocità levigata (m/s, con segno: negativa = all'indietro)
            public float Accel;        // accelerazione levigata (m/s²)
            public float Move;         // 0 fermo … 1 in marcia (levigato)
            public int Gait, PrevGait;  // andatura attuale e precedente
            public float GaitBlend;    // 0 → 1 dal cambio di andatura
            public float Fight;        // 0 … 1 posa di combattimento (levigata)
            public float Turn;         // velocità di rotazione levigata (rad/s)
            public float HipY;         // altezza del bacino levigata (unità del modello)
            public float BodyY, Pitch; // cavallo: altezza e beccheggio levigati
            public float Wheel;        // ruote delle macchine (rad)
            public bool Init;
            public float Seed, Seed2;  // carattere della figura (0..1): fase, falcata, ritmo dei colpi, gesti a riposo
            public float FightAge;     // secondi da quando il reparto combatte (ognuno reagisce col suo ritardo)
            // molle della parte alta (spalle, gomiti, busto, torsione): inerzia, ritardo e un piccolo rimbalzo a fine colpo
            public Vector3 SpA, SpB, VaA, VaB;
            public Vector2 Head, HeadV;   // testa: girata e china, con la sua inerzia
            public Vector2 Tail, TailV;   // coda del cavallo
            public bool SpInit;
        }

        /// <summary>Numero pseudocasuale stabile (0..1) da un identificativo e un indice.</summary>
        public static float Hash(uint id, uint k)
        {
            uint h = id * 0x9E3779B1u ^ (k + 0x7F4A7C15u) * 0x85EBCA77u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }

        /// <summary>Molla smorzata (sottopassi di 8 ms): z &lt; 1 lascia un piccolo rimbalzo, come un braccio vero che si ferma.</summary>
        static float Spring(ref float x, ref float v, float target, float w, float z, float dt)
        {
            if (dt <= 0f) return x;
            int n = Math.Max(1, (int)MathF.Ceiling(dt / 0.008f));
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                float a = w * w * (target - x) - 2f * z * w * v;
                v += a * h; x += v * h;
            }
            return x;
        }

        /// <summary>
        /// Inerzia della parte alta: braccia e busto inseguono la posa con molle (le braccia seguono il corpo con un attimo
        /// di ritardo, a fine colpo rimbalzano), la testa più lenta e morbida.
        /// </summary>
        static void Settle(ref State st, ref Models.HumanPose p, float dt)
        {
            if (!st.SpInit)
            {
                st.SpInit = true;
                st.SpA = new Vector3(p.ShL, p.ShR, p.ElL); st.SpB = new Vector3(p.ElR, p.Lean, p.TorsoTwist);
                st.Head = new Vector2(p.HeadYaw, p.HeadPitch); st.VaA = st.VaB = Vector3.Zero; st.HeadV = Vector2.Zero;
            }
            const float W = 24f, Z = 0.55f;
            p.ShL = Spring(ref st.SpA.X, ref st.VaA.X, p.ShL, W, Z, dt);
            p.ShR = Spring(ref st.SpA.Y, ref st.VaA.Y, p.ShR, W, Z, dt);
            p.ElL = Spring(ref st.SpA.Z, ref st.VaA.Z, p.ElL, W * 1.2f, Z, dt);
            p.ElR = Spring(ref st.SpB.X, ref st.VaB.X, p.ElR, W * 1.2f, Z, dt);
            p.Lean = Spring(ref st.SpB.Y, ref st.VaB.Y, p.Lean, 16f, 0.7f, dt);
            p.TorsoTwist = Spring(ref st.SpB.Z, ref st.VaB.Z, p.TorsoTwist, 18f, 0.6f, dt);
            p.HeadYaw = Spring(ref st.Head.X, ref st.HeadV.X, p.HeadYaw, 9f, 0.8f, dt);
            p.HeadPitch = Spring(ref st.Head.Y, ref st.HeadV.Y, p.HeadPitch, 11f, 0.8f, dt);
        }

        /// <summary>
        /// Gesto a riposo: ogni figura, ogni tanto e a modo suo, si guarda attorno, sposta il peso, si stiracchia,
        /// controlla l'arma o guarda in terra. kind = gesto, u = avanzamento (0..1), restituisce l'intensità (0..1).
        /// </summary>
        static float Fidget(uint id, float seed, float time, out int kind, out float u)
        {
            float period = 5.5f + 4f * seed;
            float tt = time + seed * 37f;
            uint w = (uint)MathF.Floor(tt / period);
            float local = tt - w * period;
            float start = period * (0.15f + 0.4f * Hash(id, w * 3u + 1u));
            float dur = 1.8f + 1.2f * Hash(id, w * 3u + 2u);
            kind = (int)(Hash(id, w * 3u) * 5f);
            u = Math.Clamp((local - start) / dur, 0f, 1f);
            if (local < start || local > start + dur) return 0f;
            return Smooth(Math.Min(1f, Math.Min(u, 1f - u) * 4f));
        }

        /// <summary>Uscita: posa e spostamenti del modello (in metri, assi del modello: x di lato, y in alto) e inclinazioni.</summary>
        public struct Result
        {
            public Models.HumanPose Pose;
            public float RootY, RootX, Pitch, Roll, Lunge;
        }

        /// <summary>
        /// Aggiorna velocità, fase e pesi. dist = metri percorsi nel fotogramma lungo la direzione del corpo (negativi all'indietro),
        /// legWorld = lunghezza della gamba in metri, gaitOf = scelta dell'andatura dal numero di Froude (con isteresi).
        /// </summary>
        public static void Advance(ref State st, uint id, float dist, float dt, float turn, bool fight, float legWorld, Func<float, int, int> gaitOf, Func<float, int, float> strideOf)
        {
            if (!st.Init)
            {
                // ognuno parte col suo piede e ha la sua falcata: un reparto non marcia come un solo automa
                st.Init = true; st.HipY = float.NaN; st.BodyY = float.NaN;
                st.Seed = Hash(id, 11u); st.Seed2 = Hash(id, 23u); st.Phase = st.Seed;
            }
            if (dt <= 0f) return;
            float v = dist / dt;
            float kv = 1f - MathF.Exp(-dt / 0.12f);
            float prevV = st.Speed;
            st.Speed += (v - st.Speed) * kv;
            st.Accel += ((st.Speed - prevV) / dt - st.Accel) * (1f - MathF.Exp(-dt / 0.25f));
            st.Turn += (turn - st.Turn) * (1f - MathF.Exp(-dt / 0.15f));
            float aspd = MathF.Abs(st.Speed);
            float fr = aspd * aspd / (9.81f * legWorld);
            int g = gaitOf(fr, st.Gait);
            if (g != st.Gait) { st.PrevGait = st.Gait; st.Gait = g; st.GaitBlend = 0f; }
            st.GaitBlend = Math.Min(1f, st.GaitBlend + dt / 0.35f);
            // si cammina sul posto anche girandosi da fermi (piccoli passi)
            float stepping = MathF.Abs(st.Turn) * legWorld * 0.18f;
            float travel = MathF.Abs(dist) + stepping * dt;
            float stride = strideOf(fr, st.Gait) * legWorld * (0.93f + 0.14f * st.Seed2);
            st.Phase += (st.Speed < -0.05f ? -1f : 1f) * travel / Math.Max(0.05f, stride);
            st.Phase -= MathF.Floor(st.Phase);
            float moveTarget = Smooth((aspd + stepping - 0.08f * legWorld) / (0.25f * legWorld));
            st.Move += (moveTarget - st.Move) * (1f - MathF.Exp(-dt / 0.18f));
            // chi combatte reagisce col suo ritardo (fino a 0,45 s) e si mette in guardia in un attimo
            st.FightAge = fight ? st.FightAge + dt : 0f;
            bool engaged = fight && st.FightAge > 0.45f * st.Seed2;
            st.Fight += ((engaged ? 1f : 0f) - st.Fight) * (1f - MathF.Exp(-dt / 0.16f));
        }

        // ───── Uomo ─────

        public const int Walk = 0, Run = 1;

        public static int HumanGait(float fr, int cur)
        {
            if (cur == Run) return fr < 0.42f ? Walk : Run;
            return fr > 0.55f ? Run : Walk;
        }

        /// <summary>Lavoratori: camminano svelti invece di correre (passo più fitto, falcata limitata).</summary>
        public static int WorkerGait(float fr, int cur) { return Walk; }

        /// <summary>Falcata (due passi) in lunghezze di gamba.</summary>
        public static float HumanStride(float fr, int gait)
        {
            float r = MathF.Sqrt(fr);
            return gait == Run ? 1.0f + 1.5f * r : Math.Min(1.42f, 0.62f + 1.0f * r);
        }

        /// <summary>Gambe, bacino e braccia che oscillano per un'andatura umana (senza il combattimento).</summary>
        static void HumanGaitPose(int gait, float phase, float fr, float legWorld, float speed, ref Models.HumanPose p, out float hipY, out float sway)
        {
            float stride = HumanStride(fr, gait);
            bool run = gait == Run;
            float duty = run ? 0.36f : 0.6f;
            float lift = run ? 0.2f + 0.22f * Math.Min(1f, fr) : 0.07f + 0.08f * Math.Min(1f, fr * 2f);
            float peak = run ? 0.55f : 0.8f;
            Foot(phase, stride, duty, lift, peak, out float zl, out float yl, out bool stl, out float spl);
            Foot(phase + 0.5f, stride, duty, lift, peak, out float zr, out float yr, out bool str, out float spr);
            // bacino
            if (!run)
            {
                // pendolo rovesciato sulla gamba in appoggio, ammorbidito (caviglia e ginocchio dell'uomo vero lo appiattiscono)
                const float Leff = 0.985f;
                float hl = stl ? MathF.Sqrt(Math.Max(0.5f, Leff * Leff - zl * zl)) : 9f;
                float hr = str ? MathF.Sqrt(Math.Max(0.5f, Leff * Leff - zr * zr)) : 9f;
                float h = Math.Min(hl, hr);
                if (h > 2f) h = Leff;
                hipY = Lerp(Leff - 0.012f, h, 0.55f);
            }
            else
            {
                // corsa: la gamba in appoggio si comprime a metà appoggio, poi volo balistico
                float baseY = 0.95f - 0.03f * Math.Min(1f, fr);
                if (stl || str)
                {
                    float sp = stl ? spl : spr;
                    hipY = baseY - 0.05f * MathF.Sin(MathF.PI * sp);
                }
                else
                {
                    // volo: tempo di volo da metà ciclo meno l'appoggio; altezza = g·t²/8 in unità del modello
                    float cycle = stride * legWorld / Math.Max(0.5f, MathF.Abs(speed));
                    float tf = (0.5f - duty) * cycle;
                    float hf = 9.81f * tf * tf / 8f / legWorld;
                    float u = Frac(phase);
                    float s0 = u < 0.5f ? (u - duty) / (0.5f - duty) : (u - 0.5f - duty) / (0.5f - duty);
                    s0 = Math.Clamp(s0, 0f, 1f);
                    hipY = baseY + hf * 4f * s0 * (1f - s0);
                }
            }
            Leg(HHip, HKnee, HFoot, HHeel, HToe, new Vector2(-hipY + yl, zl + HFoot.Y), 1f, out p.HipL, out p.KneeL);
            Leg(HHip, HKnee, HFoot, HHeel, HToe, new Vector2(-hipY + yr, zr + HFoot.Y), 1f, out p.HipR, out p.KneeR);
            // il ginocchio della gamba in volo nella corsa si piega di più (il tallone sale verso la natica)
            // braccia in controfase con le gambe, un poco in ritardo
            float c = MathF.Cos(Tau * (phase - 0.04f));
            float arm = run ? 0.55f + 0.15f * Math.Min(1f, fr) : 0.12f + 0.35f * Math.Min(1f, MathF.Sqrt(fr) * 1.6f);
            p.ShL = arm * c; p.ShR = -arm * c;
            if (run) { p.ElL = -1.35f - 0.25f * Math.Max(0f, -p.ShL); p.ElR = -1.35f - 0.25f * Math.Max(0f, -p.ShR); }
            else { p.ElL = -0.18f - 0.45f * Math.Max(0f, -p.ShL); p.ElR = -0.18f - 0.45f * Math.Max(0f, -p.ShR); }
            // bacino che ruota con la gamba avanti, spalle in controrotazione; busto avanti nella corsa
            float twist = (run ? 0.16f : 0.11f) * Math.Min(1f, 0.4f + fr) * MathF.Cos(Tau * phase);
            p.Twist = twist; p.TorsoTwist = -twist * 0.75f;
            p.Lean = run ? 0.2f + 0.08f * Math.Min(1f, fr - 0.5f) : 0.04f + 0.04f * Math.Min(1f, fr * 2f);
            // peso sulla gamba in appoggio: il bacino va di lato e il busto compensa
            sway = (run ? 0.012f : 0.03f) * MathF.Sin(Tau * phase);
            p.TorsoRoll = -sway * 1.2f;
        }

        static void Mix(ref Models.HumanPose a, in Models.HumanPose b, float t)
        {
            a.HipL = Lerp(a.HipL, b.HipL, t); a.HipR = Lerp(a.HipR, b.HipR, t); a.KneeL = Lerp(a.KneeL, b.KneeL, t); a.KneeR = Lerp(a.KneeR, b.KneeR, t);
            a.ShL = Lerp(a.ShL, b.ShL, t); a.ShR = Lerp(a.ShR, b.ShR, t); a.ElL = Lerp(a.ElL, b.ElL, t); a.ElR = Lerp(a.ElR, b.ElR, t);
            a.Lean = Lerp(a.Lean, b.Lean, t); a.Neck = Lerp(a.Neck, b.Neck, t);
            a.Twist = Lerp(a.Twist, b.Twist, t); a.TorsoTwist = Lerp(a.TorsoTwist, b.TorsoTwist, t); a.TorsoRoll = Lerp(a.TorsoRoll, b.TorsoRoll, t);
            a.HorseUp = Vector4.Lerp(a.HorseUp, b.HorseUp, t); a.HorseLow = Vector4.Lerp(a.HorseLow, b.HorseLow, t);
        }

        static void MixArms(ref Models.HumanPose a, in Models.HumanPose b, float t)
        {
            a.ShL = Lerp(a.ShL, b.ShL, t); a.ShR = Lerp(a.ShR, b.ShR, t); a.ElL = Lerp(a.ElL, b.ElL, t); a.ElR = Lerp(a.ElR, b.ElR, t);
            a.Lean = Lerp(a.Lean, b.Lean, t); a.TorsoTwist = Lerp(a.TorsoTwist, b.TorsoTwist, t); a.TorsoRoll = Lerp(a.TorsoRoll, b.TorsoRoll, t);
        }

        /// <summary>Gambe ferme in piedi: angoli che posano entrambi i piedi a terra con il bacino all'altezza voluta.</summary>
        static void Stand(ref Models.HumanPose p, float hipY, float zl, float zr)
        {
            Leg(HHip, HKnee, HFoot, HHeel, HToe, new Vector2(-hipY, zl + HFoot.Y), 1f, out p.HipL, out p.KneeL);
            Leg(HHip, HKnee, HFoot, HHeel, HToe, new Vector2(-hipY, zr + HFoot.Y), 1f, out p.HipR, out p.KneeR);
        }

        /// <summary>Che cosa tiene in mano il fante: decide le braccia in marcia e la mossa in combattimento.</summary>
        public enum Kit { Sword, SwordShield, Pike, Bow, Crossbow, Worker, Crew }

        public static Kit KitOf(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaPesante: case UnitClass.FanteriaLeggera: return Kit.SwordShield;
                case UnitClass.Picchieri: return Kit.Pike;
                case UnitClass.Arcieri: return Kit.Bow;
                case UnitClass.Balestrieri: return Kit.Crossbow;
                default: return Kit.Sword;
            }
        }

        /// <summary>
        /// Posa completa di un uomo a piedi: andatura (passo o corsa, con dissolvenza nei cambi), riposo da fermo, guardia e colpi
        /// sovrapposti alla parte alta, inclinazione in accelerazione e in curva.
        /// </summary>
        public static Result Human(ref State st, Kit kit, uint id, float time, float legWorld, float dt, float workClock = -1f, int workKind = 0)
        {
            var r = new Result();
            float aspd = MathF.Abs(st.Speed);
            float fr = aspd * aspd / (9.81f * legWorld);
            // riposo: respiro, peso un po' su una gamba
            var idle = new Models.HumanPose();
            // respiro (ognuno col suo ritmo), peso che passa da una gamba all'altra, gesti ogni tanto
            float breath = MathF.Sin(time * (1.15f + 0.35f * st.Seed) + st.Seed * 9f);
            float shift = 0.045f * MathF.Sin(time * (0.22f + 0.12f * st.Seed2) + st.Seed2 * 7f);
            int fk = 0; float fu = 0f;
            float fid = workClock >= 0f ? 0f : Fidget(id, st.Seed, time, out fk, out fu);
            if (fid > 0f && fk == 1) shift += 0.05f * fid * (st.Seed2 < 0.5f ? 1f : -1f);
            float idleY = 0.985f - 0.005f * breath - 0.012f * MathF.Abs(shift) / 0.05f;
            Stand(ref idle, idleY, 0.07f + shift - 0.04f * st.Seed2, -0.06f + shift + 0.04f * st.Seed);
            idle.Lean = 0.02f * breath; idle.ShL = 0.035f * breath; idle.ShR = -0.035f * breath; idle.ElL = -0.2f - 0.05f * st.Seed; idle.ElR = -0.2f - 0.05f * st.Seed2;
            idle.TorsoRoll = -shift * 0.6f;
            idle.HeadPitch = -0.02f * breath + 0.06f * (st.Seed - 0.5f);
            idle.HeadYaw = 0.12f * MathF.Sin(time * 0.17f + st.Seed * 20f);
            float idleSway = shift * 0.4f;

            // andatura (con dissolvenza dalla precedente)
            var loco = new Models.HumanPose();
            HumanGaitPose(st.Gait, st.Phase, fr, legWorld, st.Speed, ref loco, out float hy, out float sway);
            if (st.GaitBlend < 1f)
            {
                var old = new Models.HumanPose();
                HumanGaitPose(st.PrevGait, st.Phase, fr, legWorld, st.Speed, ref old, out float hy0, out float sw0);
                float k = Smooth(st.GaitBlend);
                Mix(ref old, loco, k);
                loco = old; hy = Lerp(hy0, hy, k); sway = Lerp(sw0, sway, k);
            }
            // accelerazione: il busto si piega avanti partendo, indietro frenando
            float accLean = Math.Clamp(st.Accel / 9.81f * 0.9f, -0.18f, 0.22f);
            loco.Lean += accLean;

            // armi in marcia: scudo davanti, picca dritta, balestra imbracciata (il braccio libero oscilla)
            ArmsCarry(kit, ref loco, ref idle, st.Gait == Run, st.Phase);
            if (fid > 0f) IdleGesture(kit, fk, fu, fid, ref idle);
            // camminando la testa resta dritta: compensa la torsione delle spalle e il busto chino, e ondeggia appena col passo
            loco.HeadYaw = -loco.TorsoTwist * 0.85f;
            loco.HeadPitch = -loco.Lean * 0.55f + 0.03f * MathF.Sin(Tau * 2f * st.Phase);

            var p = idle;
            float m = Smooth(st.Move);
            Mix(ref p, loco, m);
            float hipY = Lerp(idleY, hy, m);
            r.RootX = Lerp(idleSway, sway, m);

            // combattimento: guardia sulle gambe se fermi, colpi sulla parte alta
            if (st.Fight > 0.01f || workClock >= 0f)
            {
                var atk = p;
                float lunge = 0f;
                float stanceDip = 0f;
                if (workClock >= 0f) WorkStroke(kit, workKind, workClock, ref atk, out stanceDip);
                else Attack(kit, id, time * (0.88f + 0.24f * st.Seed2) + st.Seed * 3.1f, ref atk, out lunge, out stanceDip);
                // in mischia la testa guarda il nemico (il busto chino non abbassa lo sguardo)
                atk.HeadYaw = -atk.TorsoTwist * 0.7f; atk.HeadPitch = -atk.Lean * 0.6f;
                if (workClock >= 0f) atk.HeadPitch = 0.25f + 0.2f * atk.Lean;
                float f = workClock >= 0f ? 1f : Smooth(st.Fight);
                // gambe in guardia (sinistra avanti) solo quando non si cammina
                var guard = new Models.HumanPose();
                float gy = 0.93f - stanceDip;
                Stand(ref guard, gy, 0.3f + 0.15f * Math.Max(0f, lunge), -0.22f);
                float still = f * (1f - m);
                p.HipL = Lerp(p.HipL, guard.HipL, still); p.HipR = Lerp(p.HipR, guard.HipR, still);
                p.KneeL = Lerp(p.KneeL, guard.KneeL, still); p.KneeR = Lerp(p.KneeR, guard.KneeR, still);
                hipY = Lerp(hipY, gy, still);
                MixArms(ref p, atk, f);
                p.HeadYaw = Lerp(p.HeadYaw, atk.HeadYaw, f); p.HeadPitch = Lerp(p.HeadPitch, atk.HeadPitch, f);
                p.Twist = Lerp(p.Twist, atk.Twist, still);
                r.Lunge = lunge * f;
            }
            Settle(ref st, ref p, dt);
            // in curva il corpo si inclina verso l'interno (più correndo)
            r.Roll = Math.Clamp(-st.Turn * aspd * 0.02f, -0.18f, 0.18f);
            r.RootY = hipY - 1.0f;
            r.Pose = p;
            return r;
        }

        static void ArmsCarry(Kit kit, ref Models.HumanPose loco, ref Models.HumanPose idle, bool run, float phase)
        {
            float c = MathF.Cos(Tau * phase);
            switch (kit)
            {
                case Kit.SwordShield:
                    // scudo verticale davanti al fianco (spalla + gomito = −1, SHIELD_TILT in humans.py), sobbalza col passo
                    loco.ShL = -0.3f + 0.05f * c; loco.ElL = -0.7f - 0.05f * c;
                    idle.ShL = -0.3f; idle.ElL = -0.7f;
                    if (run) { loco.ShR *= 0.7f; }
                    break;
                case Kit.Pike:
                    // picca dritta, la mano destra la porta; la sinistra oscilla
                    loco.ShR = -0.04f * c; loco.ElR = -0.58f;
                    idle.ShR = 0f; idle.ElR = -0.58f;
                    break;
                case Kit.Crossbow:
                    loco.ShR = -0.15f + 0.04f * c; loco.ElR = -1.0f; loco.ShL = -0.2f - 0.04f * c; loco.ElL = -0.6f;
                    idle.ShR = -0.15f; idle.ElR = -1.0f; idle.ShL = -0.2f; idle.ElL = -0.6f;
                    break;
                case Kit.Crew:
                    // serventi: spingono la macchina con le braccia tese
                    loco.ShL = loco.ShR = -1.3f + 0.08f * c; loco.ElL = loco.ElR = -0.3f; loco.Lean += 0.3f;
                    loco.TorsoTwist *= 0.3f;
                    break;
            }
        }

        /// <summary>Gesti a riposo sovrapposti alla posa da fermo.</summary>
        static void IdleGesture(Kit kit, int kind, float u, float e, ref Models.HumanPose p)
        {
            switch (kind)
            {
                case 0: // si guarda attorno: prima da un lato poi dall'altro
                    p.HeadYaw += 0.75f * e * MathF.Sin(Tau * u);
                    p.TorsoTwist += 0.12f * e * MathF.Sin(Tau * u);
                    break;
                case 1: // sposta il peso (le gambe lo fanno già), la testa segue
                    p.HeadPitch += 0.05f * e;
                    break;
                case 2: // si stiracchia: spalle su, busto indietro, sguardo in alto
                    if (kit != Kit.SwordShield) p.ShL -= 0.3f * e * MathF.Sin(MathF.PI * u);
                    if (kit != Kit.Pike && kit != Kit.Crossbow) p.ShR -= 0.3f * e * MathF.Sin(MathF.PI * u);
                    p.Lean -= 0.07f * e; p.HeadPitch -= 0.22f * e;
                    break;
                case 3: // controlla l'arma o l'arnese e lo guarda
                    if (kit == Kit.Pike || kit == Kit.Crossbow) { p.HeadPitch -= 0.3f * e; p.HeadYaw += 0.3f * e; }
                    else { p.ShR = Lerp(p.ShR, -0.75f, e); p.ElR = Lerp(p.ElR, -1.35f, e); p.HeadYaw += 0.35f * e; p.HeadPitch += 0.3f * e; p.TorsoTwist += 0.1f * e; }
                    break;
                default: // guarda in terra, si china un poco
                    p.HeadPitch += 0.38f * e; p.Lean += 0.08f * e;
                    break;
            }
        }

        /// <summary>Mosse di combattimento (parte alta e busto): ogni soldato è sfasato dagli altri.</summary>
        static void Attack(Kit kit, uint id, float time, ref Models.HumanPose p, out float lunge, out float dip)
        {
            lunge = 0f; dip = 0f;
            switch (kit)
            {
                case Kit.Bow:
                {
                    float q = Frac(time * 0.55f + id * 0.37f);
                    p.ShL = -1.5f; p.ElL = 0f;
                    if (q < 0.15f) { float k = Smooth(q / 0.15f); p.ShR = Lerp(-0.6f, -1.45f, k); p.ElR = Lerp(-0.8f, -0.3f, k); }        // incocca
                    else if (q < 0.7f) { float k = Smooth((q - 0.15f) / 0.55f); p.ShR = Lerp(-1.45f, -1.15f, k); p.ElR = Lerp(-0.3f, -1.95f, k); p.TorsoTwist = -0.25f * k; } // tende, il busto si gira di fianco
                    else if (q < 0.78f) { p.ShR = -1.15f; p.ElR = -1.95f; p.TorsoTwist = -0.25f; }                                         // mira
                    else { float k = Smooth((q - 0.78f) / 0.22f); p.ShR = Lerp(-0.7f, -0.6f, k); p.ElR = Lerp(-1.2f, -0.8f, k); p.TorsoTwist = Lerp(-0.25f, 0f, k); } // rilascio
                    p.Lean = -0.08f; p.Twist = -0.15f;
                    break;
                }
                case Kit.Crossbow:
                {
                    float q = Frac(time * 0.4f + id * 0.37f);
                    float kick = q > 0.85f ? MathF.Sin((q - 0.85f) / 0.15f * MathF.PI) : 0f;
                    // ricarica china in avanti, poi mira a braccio teso e rinculo
                    float load = q < 0.45f ? MathF.Sin(q / 0.45f * MathF.PI) : 0f;
                    p.ShR = Lerp(-1.5f - 0.35f * kick, -0.7f, load); p.ElR = Lerp(0f, -0.9f, load);
                    p.ShL = Lerp(-1.35f - 0.3f * kick, -0.5f, load); p.ElL = Lerp(-0.35f, -1.0f, load);
                    p.Lean = 0.05f - 0.12f * kick + 0.35f * load;
                    dip = 0.06f * load;
                    break;
                }
                case Kit.Pike:
                {
                    float q = Frac(time * 1.0f + id * 0.37f);
                    float a = q < 0.5f ? -Smooth(q / 0.5f) : q < 0.62f ? -1f + 2f * Smooth((q - 0.5f) / 0.12f) : 1f - Smooth((q - 0.62f) / 0.38f);
                    // picca in orizzontale sotto il braccio, la sinistra davanti la guida; l'affondo è il passo del corpo
                    p.ShR = 0.9f - 0.15f * a; p.ElR = 0f;
                    p.ShL = -0.6f - 0.2f * a; p.ElL = -0.6f;
                    p.Lean = 0.15f + 0.15f * a; p.TorsoTwist = 0.1f - 0.12f * a;
                    lunge = a > 0f ? a * 1.0f : a * 0.3f;
                    dip = 0.04f * Math.Max(0f, a);
                    break;
                }
                default:
                {
                    // spada: tre colpi che si alternano: fendente dall'alto, sciabolata di traverso, colpo di scudo (o affondo).
                    // Ogni colpo ha l'anticipo (si carica, il busto ruota indietro), lo scatto rapido e il ritorno in guardia;
                    // le molle della parte alta aggiungono l'inerzia a fine colpo.
                    float cyc = time * 1.1f + id * 0.37f;
                    float q = Frac(cyc);
                    int move = (int)(Hash(id, (uint)MathF.Floor(cyc)) * 3f);
                    float sh, el, lean, a, tw;
                    if (move == 1)
                    {
                        // sciabolata: braccio teso all'altezza della spalla, la forza viene dalla rotazione del busto
                        if (q < 0.42f) { float k = Smooth(q / 0.42f); sh = Lerp(-0.8f, -1.45f, k); el = Lerp(-0.4f, -0.9f, k); lean = Lerp(0.12f, 0.02f, k); a = -k; tw = Lerp(0f, 0.7f, k); }
                        else if (q < 0.55f) { float k = EaseIn((q - 0.42f) / 0.13f); sh = Lerp(-1.45f, -1.25f, k); el = Lerp(-0.9f, -0.1f, k); lean = Lerp(0.02f, 0.3f, k); a = -1f + 2f * k; tw = Lerp(0.7f, -0.65f, k); }
                        else { float k = Smooth((q - 0.55f) / 0.45f); sh = Lerp(-1.25f, -0.75f, k); el = Lerp(-0.1f, -0.4f, k); lean = Lerp(0.3f, 0.12f, k); a = 1f - k; tw = Lerp(-0.65f, 0f, k); }
                    }
                    else if (move == 2 && kit == Kit.SwordShield)
                    {
                        // colpo di scudo: si raccoglie dietro lo scudo e spinge avanti col corpo, la spada resta pronta
                        float k1 = q < 0.4f ? Smooth(q / 0.4f) : q < 0.52f ? 1f - EaseIn((q - 0.4f) / 0.12f) * 2f : -1f + Smooth((q - 0.52f) / 0.48f);
                        sh = -1.0f - 0.2f * Math.Max(0f, k1); el = -0.9f; lean = 0.15f - 0.12f * k1; a = -k1; tw = 0.25f * k1;
                        p.ShL = -0.45f - 0.45f * Math.Max(0f, -k1); p.ElL = -0.6f + 0.25f * Math.Max(0f, -k1);
                        p.ShR = sh; p.ElR = el; p.Lean = lean; p.TorsoTwist = tw;
                        lunge = a > 0f ? a * 1.4f : a * 0.4f;
                        dip = 0.06f * Math.Max(0f, a);
                        break;
                    }
                    else
                    {
                        // fendente: carica sopra la testa ruotando le spalle, cala di scatto con busto e passo
                        if (q < 0.45f) { float k = Smooth(q / 0.45f); sh = Lerp(-0.7f, -2.7f, k); el = Lerp(-0.4f, -0.7f, k); lean = Lerp(0.12f, -0.08f, k); a = -k; tw = Lerp(0f, 0.38f, k); }
                        else if (q < 0.57f) { float k = EaseIn((q - 0.45f) / 0.12f); sh = Lerp(-2.7f, -0.45f, k); el = Lerp(-0.7f, -0.05f, k); lean = Lerp(-0.08f, 0.42f, k); a = -1f + 2f * k; tw = Lerp(0.38f, -0.3f, k); }
                        else { float k = Smooth((q - 0.57f) / 0.43f); sh = Lerp(-0.45f, -0.7f, k); el = Lerp(-0.05f, -0.4f, k); lean = Lerp(0.42f, 0.12f, k); a = 1f - k; tw = Lerp(-0.3f, 0f, k); }
                    }
                    p.ShR = sh; p.ElR = el; p.Lean = lean; p.TorsoTwist = tw;
                    if (kit == Kit.SwordShield) { p.ShL = -0.45f - 0.1f * Math.Max(0f, -a); p.ElL = -0.6f; }
                    else { p.ShL = -0.1f - 0.3f * Math.Max(0f, -a); p.ElL = -0.2f - 0.3f * Math.Max(0f, -a); }
                    lunge = a > 0f ? a * 1.2f : a * 0.35f;
                    dip = 0.05f * Math.Max(0f, a);
                    break;
                }
            }
            // ogni tanto incassa un colpo: si ritrae col busto e la testa
            float fl = Frac(time * 0.37f + id * 0.61f);
            if (Hash(id, (uint)MathF.Floor(time * 0.37f + id * 0.61f) + 900u) < 0.35f && fl < 0.12f)
            {
                float e = MathF.Sin(fl / 0.12f * MathF.PI);
                p.Lean -= 0.22f * e; p.HeadPitch -= 0.3f * e; p.TorsoTwist += 0.15f * e; lunge -= 0.5f * e;
            }
        }

        static float EaseIn(float t) { t = Math.Clamp(t, 0f, 1f); return t * t * (2f - t) * 0.5f + t * t * 0.5f; }

        /// <summary>
        /// Lavoro: 0 martello (colpi corti e svelti a una mano), 1 ascia (colpo ampio a due mani dalla spalla), 2 piccone (da sopra
        /// la testa, il busto si piega e le ginocchia cedono). Il ciclo sale lento (70%) e cala di scatto.
        /// </summary>
        static void WorkStroke(Kit kit, int kind, float clock, ref Models.HumanPose p, out float dip)
        {
            float c = Frac(clock);
            float lift = c < 0.7f ? c / 0.7f : 1f - (c - 0.7f) / 0.3f;
            lift = Smooth(lift);
            float hit = c >= 0.7f ? MathF.Sin((c - 0.7f) / 0.3f * MathF.PI) : 0f;
            switch (kind)
            {
                case 1:
                    p.ShR = Lerp(-0.5f, -2.5f, lift); p.ElR = Lerp(-0.15f, -0.9f, lift);
                    p.ShL = Lerp(-0.55f, -2.3f, lift); p.ElL = Lerp(-0.3f, -1.1f, lift);
                    p.Lean = Lerp(0.42f, -0.05f, lift); p.TorsoTwist = Lerp(-0.1f, 0.35f, lift);
                    dip = 0.06f * hit + 0.03f;
                    break;
                case 2:
                    p.ShR = Lerp(-0.4f, -2.9f, lift); p.ElR = Lerp(-0.1f, -0.5f, lift);
                    p.ShL = Lerp(-0.45f, -2.7f, lift); p.ElL = Lerp(-0.2f, -0.7f, lift);
                    p.Lean = Lerp(0.55f, -0.12f, lift); p.TorsoTwist = 0.05f;
                    dip = 0.1f * hit + 0.04f;
                    break;
                default:
                    p.ShR = Lerp(-0.7f, -1.9f, lift); p.ElR = Lerp(-0.3f, -1.4f, lift);
                    p.ShL = -0.5f; p.ElL = -0.9f;
                    p.Lean = Lerp(0.38f, 0.22f, lift);
                    dip = 0.08f;
                    break;
            }
        }

        // ───── Cavallo ─────

        public const int HWalk = 0, HTrot = 1, HCanter = 2, HGallop = 3;

        public static int HorseGait(float fr, int cur)
        {
            // soglie col numero di Froude come nei cavalli veri (passo→trotto ~0,4, trotto→galoppo ~1,3–2,5), con isteresi
            ReadOnlySpan<float> up = stackalloc float[] { 0.38f, 1.2f, 2.1f };
            ReadOnlySpan<float> down = stackalloc float[] { 0.28f, 0.95f, 1.7f };
            int g = Math.Clamp(cur, 0, 3);
            while (g < 3 && fr > up[g]) g++;
            while (g > 0 && fr < down[g - 1]) g--;
            return g;
        }

        public static float HorseStride(float fr, int gait)
        {
            float r = MathF.Sqrt(fr);
            switch (gait)
            {
                case HWalk: return 0.75f + 1.0f * r;
                case HTrot: return 0.85f + 0.95f * r;
                case HCanter: return 0.9f + 1.05f * r;
                default: return 0.95f + 1.15f * r;
            }
        }

        // fasi di posa delle zampe (ant. sx, ant. dx, post. sx, post. dx), appoggio, sollevamento ant./post.
        static readonly float[][] HOff =
        {
            new[] { 0.25f, 0.75f, 0.0f, 0.5f },   // passo: sequenza laterale a quattro tempi
            new[] { 0.5f, 0.0f, 0.0f, 0.5f },     // trotto: bipedi diagonali
            new[] { 0.55f, 0.3f, 0.3f, 0.0f },    // galoppo corto (piede sinistro): post. dx, poi diagonale, poi ant. sx
            new[] { 0.52f, 0.4f, 0.1f, 0.0f },    // galoppo: quattro tempi trasversali
        };
        static readonly float[] HDuty = { 0.64f, 0.42f, 0.4f, 0.3f };
        static readonly float[] HLiftF = { 0.16f, 0.3f, 0.34f, 0.4f };
        static readonly float[] HLiftB = { 0.12f, 0.24f, 0.28f, 0.32f };

        static void HorseGaitPose(int gait, float phase, float fr, float legWorld, float speed, ref Models.HumanPose p, out float bodyY, out float pitch)
        {
            float stride = HorseStride(fr, gait);
            float duty = HDuty[gait];
            var off = HOff[gait];
            Span<float> z = stackalloc float[4], y = stackalloc float[4], sp = stackalloc float[4];
            Span<bool> st = stackalloc bool[4];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                Foot(phase + 1f - off[i], stride, duty, front ? HLiftF[gait] : HLiftB[gait], front ? 0.7f : 0.85f, out z[i], out y[i], out st[i], out sp[i]);
            }
            // altezza di spalle e anche: non oltre quanto arriva la zampa in appoggio più distesa
            const float Hd = 1.17f;
            float yF = Hd, yB = Hd;
            for (int i = 0; i < 4; i++)
            {
                if (!st[i]) continue;
                float reach = (i < 2 ? 1.2f : 1.21f) + HoofHalf * 0.5f;
                float h = MathF.Sqrt(Math.Max(0.6f, reach * reach - z[i] * z[i]));
                if (i < 2) yF = Math.Min(yF, h); else yB = Math.Min(yB, h);
            }
            bool anyF = st[0] || st[1], anyB = st[2] || st[3];
            // sospensione: il corpo vola (trotto e galoppo) seguendo una piccola parabola
            float rise = gait == HWalk ? 0f : gait == HTrot ? 0.05f : 0.07f;
            if (!anyF) yF = Hd + rise * (gait >= HCanter ? 0.6f : 1f);
            if (!anyB) yB = Hd + rise * (gait >= HCanter ? 0.4f : 1f);
            float span = FTop.Y - BTop.Y;
            bodyY = (yF + yB) * 0.5f;
            pitch = MathF.Atan2(yB - yF, span);   // positivo = muso in giù
            // gambe: bersagli nel riferimento del terreno, riportati nel riferimento del corpo inclinato
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                var top = front ? FTop : BTop;
                var knee = front ? FKnee : BKnee;
                var foot = front ? FFoot : BFoot;
                var heel = new Vector2(foot.X, foot.Y - HoofHalf);
                var toe = new Vector2(foot.X, foot.Y + HoofHalf);
                // perno alto nel mondo: corpo centrato in (Hd, 0), ruotato di pitch
                var rel = Rot(new Vector2(top.X - 1.2f, top.Y), pitch);
                var pivot = new Vector2(bodyY + rel.X, rel.Y);
                var tg = new Vector2(y[i], foot.Y + z[i]) - pivot;
                tg = Rot(tg, -pitch);
                Leg(top, knee, foot, heel, toe, tg, front ? 1f : -1f, out float up, out float lo);
                switch (i)
                {
                    case 0: p.HorseUp.X = up; p.HorseLow.X = lo; break;
                    case 1: p.HorseUp.Y = up; p.HorseLow.Y = lo; break;
                    case 2: p.HorseUp.Z = up; p.HorseLow.Z = lo; break;
                    default: p.HorseUp.W = up; p.HorseLow.W = lo; break;
                }
            }
            // collo: nel passo annuisce due volte per falcata, nel trotto è fermo, nei galoppi si abbassa quando posano le anteriori
            switch (gait)
            {
                case HWalk: p.Neck = 0.07f * MathF.Sin(Tau * 2f * (phase - 0.1f)); break;
                case HTrot: p.Neck = 0.03f * MathF.Sin(Tau * 2f * phase); break;
                default: p.Neck = -0.06f + 0.16f * MathF.Sin(Tau * (phase - off[0] + 0.05f)) - pitch * 0.6f; break;
            }
        }

        /// <summary>
        /// Cavallo e cavaliere. Il cavaliere assorbe i movimenti: il busto resta più dritto del cavallo, nel galoppo si piega avanti;
        /// le redini seguono la testa. In combattimento: lancia in resta e affondo, o arco teso; da fermo il cavallo scalpita.
        /// </summary>
        public static Result Mounted(ref State st, bool archer, uint id, float time, float legWorld, float dt)
        {
            var r = new Result();
            float aspd = MathF.Abs(st.Speed);
            float fr = aspd * aspd / (9.81f * legWorld);
            var idle = new Models.HumanPose();
            // cavallo fermo: respira, scuote la testa, sposta il peso su un posteriore, ogni tanto scalpita o bruca
            float b = MathF.Sin(time * (0.7f + 0.3f * st.Seed) + st.Seed * 8f);
            float fid = Fidget(id, st.Seed2, time * 1.15f, out int fk, out float fu);
            HorseStand(ref idle, 0.05f * MathF.Max(0f, MathF.Sin(time * 0.19f + st.Seed * 11f)));
            idle.Neck = 0.08f + 0.06f * b;
            if (fid > 0f)
            {
                switch (fk)
                {
                    case 0: idle.Neck -= 0.25f * fid * MathF.Abs(MathF.Sin(Tau * 1.5f * fu)); break;                 // scuote la testa in su
                    case 1: idle.Neck += 0.55f * fid; break;                                                         // china il collo a brucare
                    case 2:                                                                                          // scalpita con un anteriore
                    {
                        float k = fid * MathF.Max(0f, MathF.Sin(Tau * 2f * fu));
                        idle.HorseUp.X = Lerp(idle.HorseUp.X, -0.45f, k); idle.HorseLow.X = Lerp(idle.HorseLow.X, 1.0f, k);
                        break;
                    }
                    default: idle.Neck += 0.1f * fid * MathF.Sin(Tau * fu); break;
                }
            }
            // coda: oscilla piano e ogni tanto frusta di lato (le mosche)
            float swat = MathF.Pow(MathF.Max(0f, MathF.Sin(time * 0.9f + st.Seed * 13f)), 6f);
            idle.TailSwish = 0.12f * MathF.Sin(time * 0.6f + st.Seed * 5f) + 0.45f * swat * MathF.Sin(time * 9f);
            idle.TailLift = 0.05f * swat;
            float idleY = 1.19f;

            var loco = new Models.HumanPose();
            HorseGaitPose(st.Gait, st.Phase, fr, legWorld, st.Speed, ref loco, out float by, out float pitch);
            if (st.GaitBlend < 1f)
            {
                var old = new Models.HumanPose();
                HorseGaitPose(st.PrevGait, st.Phase, fr, legWorld, st.Speed, ref old, out float by0, out float pt0);
                float k = Smooth(st.GaitBlend);
                Mix(ref old, loco, k);
                loco = old; by = Lerp(by0, by, k); pitch = Lerp(pt0, pitch, k);
            }
            // in corsa la coda si alza e sventola dietro, più al galoppo
            float run = st.Gait >= HCanter ? 1f : st.Gait == HTrot ? 0.5f : 0.15f;
            loco.TailLift = 0.25f + 0.45f * run + 0.08f * MathF.Sin(Tau * st.Phase);
            loco.TailSwish = 0.1f * MathF.Sin(Tau * st.Phase + 1f);
            float m = Smooth(st.Move);
            var p = idle;
            Mix(ref p, loco, m);
            p.TailSwish = Lerp(idle.TailSwish, loco.TailSwish, m); p.TailLift = Lerp(idle.TailLift, loco.TailLift, m);
            float bodyY = Lerp(idleY, by, m);
            pitch = Lerp(0f, pitch, m);
            // levigatura leggera di altezza e beccheggio (il corpo ha massa)
            if (float.IsNaN(st.BodyY)) { st.BodyY = bodyY; st.Pitch = pitch; }
            float kk = dt > 0f ? 1f - MathF.Exp(-dt / 0.04f) : 0f;
            st.BodyY += (bodyY - st.BodyY) * kk; st.Pitch += (pitch - st.Pitch) * kk;

            // cavaliere: redini e lancia alta; busto che compensa il beccheggio e si piega col galoppo
            float gallop = st.Gait >= HCanter ? m : 0f;
            p.ShL = -0.15f - 0.4f * p.Neck; p.ElL = -0.35f - 0.2f * gallop;
            p.ShR = -0.1f; p.ElR = archer ? -0.4f : -1.2f;
            p.Lean = 0.05f + 0.18f * gallop - st.Pitch * 0.75f + Math.Clamp(st.Accel / 9.81f * 0.6f, -0.15f, 0.2f);
            p.TorsoTwist = 0f;
            // il cavaliere si guarda attorno da fermo, in corsa guarda avanti tenendo la testa dritta
            float rf = Fidget(id, st.Seed, time, out int rk, out float ru);
            p.HeadYaw = (1f - m) * (0.1f * MathF.Sin(time * 0.2f + st.Seed * 9f) + (rk == 0 || rk == 3 ? 0.6f * rf * MathF.Sin(Tau * ru) : 0f));
            p.HeadPitch = -p.Lean * 0.6f + (rk == 4 ? 0.3f * rf * (1f - m) : 0f);
            if (st.Fight > 0.01f)
            {
                var atk = p;
                float f = Smooth(st.Fight);
                float lunge = 0f;
                if (archer)
                {
                    float q = Frac(time * 0.55f + id * 0.37f);
                    atk.ShL = -1.5f; atk.ElL = 0f;
                    if (q < 0.15f) { float k = Smooth(q / 0.15f); atk.ShR = Lerp(-0.6f, -1.45f, k); atk.ElR = Lerp(-0.8f, -0.3f, k); }
                    else if (q < 0.7f) { float k = Smooth((q - 0.15f) / 0.55f); atk.ShR = Lerp(-1.45f, -1.15f, k); atk.ElR = Lerp(-0.3f, -1.95f, k); atk.TorsoTwist = -0.3f * k; }
                    else if (q < 0.78f) { atk.ShR = -1.15f; atk.ElR = -1.95f; atk.TorsoTwist = -0.3f; }
                    else { float k = Smooth((q - 0.78f) / 0.22f); atk.ShR = Lerp(-0.7f, -0.6f, k); atk.ElR = Lerp(-1.2f, -0.8f, k); atk.TorsoTwist = Lerp(-0.3f, 0f, k); }
                    atk.Lean -= 0.08f;
                }
                else
                {
                    // lancia in resta: carica all'indietro, affondo con il busto, ritorno
                    float t = Frac(time * 0.9f + id * 0.37f);
                    float a;
                    if (t < 0.5f) a = -Smooth(t / 0.5f);
                    else if (t < 0.62f) a = -1f + 2f * Smooth((t - 0.5f) / 0.12f);
                    else a = 1f - Smooth((t - 0.62f) / 0.38f);
                    atk.ShR = 0.25f - 0.35f * a; atk.ElR = -0.15f - atk.ShR;
                    atk.Lean = 0.15f + 0.2f * a - st.Pitch * 0.75f;
                    atk.TorsoTwist = 0.15f * a;
                    atk.ShL = -0.3f; atk.ElL = -0.4f;
                    lunge = (a > 0f ? a * 1.6f : a * 0.4f) * 1.4f * (1f - m * 0.7f);
                    if (m < 0.5f)
                    {
                        // fermo: il cavallo scalpita con un anteriore e alza la testa nel colpo
                        float k = Math.Max(0f, MathF.Sin(time * 5f + id * 0.7f)) * (1f - 2f * m);
                        atk.HorseUp.X = Lerp(atk.HorseUp.X, -0.55f, k); atk.HorseLow.X = Lerp(atk.HorseLow.X, 1.1f, k);
                        atk.Neck = Lerp(atk.Neck, -0.15f * Math.Max(0f, a) + 0.05f, 1f - 2f * m);
                    }
                }
                MixArms(ref p, atk, f);
                p.HorseUp = Vector4.Lerp(p.HorseUp, atk.HorseUp, f); p.HorseLow = Vector4.Lerp(p.HorseLow, atk.HorseLow, f);
                p.Neck = Lerp(p.Neck, atk.Neck, f);
                r.Lunge = lunge * f;
            }
            Settle(ref st, ref p, dt);
            if (dt > 0f)
            {
                // la coda segue con ritardo (è un peso appeso)
                p.TailSwish = Spring(ref st.Tail.X, ref st.TailV.X, p.TailSwish, 7f, 0.45f, dt);
                p.TailLift = Spring(ref st.Tail.Y, ref st.TailV.Y, p.TailLift, 8f, 0.5f, dt);
            }
            else { p.TailSwish = st.Tail.X; p.TailLift = st.Tail.Y; }
            r.RootY = st.BodyY - 1.2f;
            r.Pitch = st.Pitch;
            // in curva il cavallo si inclina verso l'interno
            r.Roll = Math.Clamp(-st.Turn * aspd * 0.025f, -0.3f, 0.3f);
            r.Pose = p;
            return r;
        }

        /// <summary>Cavallo fermo con gli zoccoli a terra; paw alza un poco un anteriore.</summary>
        static void HorseStand(ref Models.HumanPose p, float rest)
        {
            const float y = 1.19f;
            Leg(FTop, FKnee, FFoot, new Vector2(FFoot.X, FFoot.Y - HoofHalf), new Vector2(FFoot.X, FFoot.Y + HoofHalf), new Vector2(-y, FFoot.Y - FTop.Y + 0.02f), 1f, out p.HorseUp.X, out p.HorseLow.X);
            Leg(FTop, FKnee, FFoot, new Vector2(FFoot.X, FFoot.Y - HoofHalf), new Vector2(FFoot.X, FFoot.Y + HoofHalf), new Vector2(-y, FFoot.Y - FTop.Y - 0.02f), 1f, out p.HorseUp.Y, out p.HorseLow.Y);
            Leg(BTop, BKnee, BFoot, new Vector2(BFoot.X, BFoot.Y - HoofHalf), new Vector2(BFoot.X, BFoot.Y + HoofHalf), new Vector2(-y + rest, BFoot.Y - BTop.Y + 0.03f), -1f, out p.HorseUp.Z, out p.HorseLow.Z);
            Leg(BTop, BKnee, BFoot, new Vector2(BFoot.X, BFoot.Y - HoofHalf), new Vector2(BFoot.X, BFoot.Y + HoofHalf), new Vector2(-y, BFoot.Y - BTop.Y - 0.02f), -1f, out p.HorseUp.W, out p.HorseLow.W);
        }

        // ───── Macchine d'assedio ─────

        /// <summary>
        /// Macchina d'assedio: le ruote girano di quanto la macchina avanza (radianti = metri / raggio), i serventi spingono
        /// camminando al passo con piedi fermi a terra. In battaglia l'ariete tira indietro la trave e la scaglia, il mangano
        /// abbassa il braccio caricando il contrappeso (i serventi tirano le funi a strappi) e lo libera di scatto, la balista
        /// punta in alto e rincula al tiro.
        /// </summary>
        public static Result Siege(ref State st, UnitClass cls, uint id, float time, float legWorld, float wheelWorld, float dist, float dt)
        {
            var r = new Result();
            st.Wheel += dist / Math.Max(0.1f, wheelWorld);
            float aspd = MathF.Abs(st.Speed);
            float fr = aspd * aspd / (9.81f * legWorld);
            var idle = new Models.HumanPose();
            float b = MathF.Sin(time * 1.3f + id * 1.7f);
            Stand(ref idle, 0.98f, 0.06f, -0.05f);
            idle.ShL = -0.2f + 0.03f * b; idle.ShR = -0.2f - 0.03f * b; idle.ElL = idle.ElR = -0.3f; idle.Lean = 0.02f * b;
            var loco = new Models.HumanPose();
            HumanGaitPose(Walk, st.Phase, fr, legWorld, st.Speed, ref loco, out _, out _);
            ArmsCarry(Kit.Crew, ref loco, ref idle, false, st.Phase);
            loco.Twist = 0f; loco.TorsoTwist = 0f; loco.TorsoRoll = 0f;   // i serventi sono fuori asse: niente rotazioni attorno al centro
            var p = idle;
            float m = Smooth(st.Move);
            Mix(ref p, loco, m);
            p.Wheel = st.Wheel;
            if (st.Fight > 0.01f)
            {
                var atk = p;
                var guard = new Models.HumanPose();
                Stand(ref guard, 0.94f, 0.28f, -0.25f);
                switch (cls)
                {
                    case UnitClass.Ariete:
                    {
                        float q = Frac(time * 0.6f + id * 0.37f);
                        float a = q < 0.6f ? Smooth(q / 0.6f) : q < 0.7f ? 1f - 1.7f * Smooth((q - 0.6f) / 0.1f) : -0.7f + 0.7f * Smooth((q - 0.7f) / 0.3f);
                        atk.Arm = 0.09f * a;                 // positivo = trave indietro
                        atk.ShL = atk.ShR = -1.2f - 0.3f * Math.Max(0f, -a); atk.ElL = atk.ElR = -0.4f; atk.Lean = 0.3f - 0.15f * a;
                        break;
                    }
                    case UnitClass.Mangano:
                    {
                        float q = Frac(time * 0.22f + id * 0.37f);
                        float load = q < 0.75f ? Smooth(q / 0.75f) : q < 0.8f ? 1f - 1.1f * Smooth((q - 0.75f) / 0.05f) : -0.1f + 0.1f * Smooth((q - 0.8f) / 0.2f);
                        atk.Arm = -2.5f * load;
                        float haul = q < 0.75f ? MathF.Sin(q * 40f) : 0f;
                        atk.ShL = atk.ShR = -1.8f + 0.5f * haul; atk.ElL = atk.ElR = -0.3f; atk.Lean = 0.1f - 0.15f * haul;
                        break;
                    }
                    default:
                    {
                        float q = Frac(time * 0.4f + id * 0.37f);
                        float kick = q > 0.85f ? MathF.Sin((q - 0.85f) / 0.15f * MathF.PI) : 0f;
                        atk.Arm = -0.1f + 0.18f * kick;      // negativo = punta in alto
                        atk.ShL = atk.ShR = -1.1f - 0.2f * kick; atk.ElL = atk.ElR = -0.5f; atk.Lean = 0.2f - 0.1f * kick;
                        break;
                    }
                }
                float f = Smooth(st.Fight);
                MixArms(ref p, atk, f);
                p.Arm = Lerp(p.Arm, atk.Arm, f);
                float still = f * (1f - m);
                p.HipL = Lerp(p.HipL, guard.HipL, still); p.HipR = Lerp(p.HipR, guard.HipR, still);
                p.KneeL = Lerp(p.KneeL, guard.KneeL, still); p.KneeR = Lerp(p.KneeR, guard.KneeR, still);
            }
            Settle(ref st, ref p, dt);
            p.HeadYaw = 0f;
            r.Pose = p;
            return r;
        }

        // ───── Cadute ─────

        /// <summary>Quanto dura una caduta prima che il corpo resti a terra, e quanto resta prima di sparire nel terreno.</summary>
        public const float CorpseLie = 12f, CorpseSink = 3f;

        /// <summary>
        /// Caduta di chi muore (kind come BodyKind: 0 a piedi, 1 a cavallo, 2 macchina). L'uomo cede sulle ginocchia, poi crolla
        /// come un peso (accelerando) avanti, indietro o di lato, rimbalza appena a terra e resta disteso con le braccia larghe;
        /// il cavallo si abbatte sul fianco scalciando; la macchina si inclina e si affloscia. Dopo un po' il corpo affonda e sparisce.
        /// Restituisce false quando il corpo è sparito. Pitch e Roll ruotano attorno ai piedi (a terra).
        /// </summary>
        public static bool Death(int kind, uint id, float since, in Models.HumanPose last, out Result r)
        {
            r = new Result();
            if (since > CorpseLie + CorpseSink) return false;
            var p = last;
            p.NoBlob = true;
            float dir = Hash(id, 77u);
            float sink = since > CorpseLie ? Smooth((since - CorpseLie) / CorpseSink) : 0f;
            if (kind == 1)
            {
                // cavallo: crolla sul fianco
                float t = Math.Clamp(since / 1.1f, 0f, 1f);
                float fall = t * t;
                float bounce = since > 1.1f ? 0.1f * MathF.Exp(-(since - 1.1f) * 6f) * MathF.Abs(MathF.Sin((since - 1.1f) * 14f)) : 0f;
                float side = dir < 0.5f ? 1f : -1f;
                r.Roll = side * (MathF.PI * 0.47f * fall - bounce);
                r.RootY = 0.52f * fall - 0.04f;
                float kick = MathF.Exp(-since * 1.2f);
                p.HorseUp = new Vector4(-0.4f, -0.2f, 0.3f, 0.1f) * fall + new Vector4(0.4f * MathF.Sin(since * 9f), 0.3f * MathF.Sin(since * 8f + 1f), 0.35f * MathF.Sin(since * 7f + 2f), 0f) * kick;
                p.HorseLow = new Vector4(0.6f, 0.3f, -0.4f, -0.2f) * fall;
                p.Neck = Lerp(p.Neck, 0.5f, fall) - 0.3f * kick * MathF.Max(0f, MathF.Sin(since * 4f));
                p.TailLift = 0f; p.TailSwish = 0.3f * side;
                // il cavaliere cade all'indietro con lui
                p.Lean = Lerp(p.Lean, -0.6f, t); p.ShL = Lerp(p.ShL, -2.2f, t); p.ShR = Lerp(p.ShR, -1.8f, t); p.ElL = p.ElR = -0.2f;
                p.HeadPitch = -0.3f * t;
                r.RootY -= 0.9f * sink;
                r.Pose = p;
                return true;
            }
            if (kind == 2)
            {
                float t = Smooth(since / 1.4f);
                r.Roll = (dir < 0.5f ? 0.22f : -0.22f) * t;
                r.Pitch = 0.08f * t;
                r.RootY = -0.25f * t - 1.2f * sink;
                p.Wheel = last.Wheel;
                r.Pose = p;
                return true;
            }
            // uomo: le ginocchia cedono (0–0,3 s), poi crolla
            int way = (int)(dir * 4f);   // 0 indietro, 1 avanti, 2 e 3 di lato
            float buckle = Smooth(since / 0.3f);
            float tf = Math.Clamp((since - 0.12f) / 0.62f, 0f, 1f);
            float ang = MathF.PI * 0.5f * tf * tf;
            if (since > 0.74f) ang -= 0.14f * MathF.Exp(-(since - 0.74f) * 7f) * MathF.Abs(MathF.Sin((since - 0.74f) * 16f));
            p.HipL = Lerp(p.HipL, -0.5f, buckle); p.HipR = Lerp(p.HipR, -0.15f, buckle);
            p.KneeL = Lerp(p.KneeL, 0.9f, buckle) * (1f - 0.6f * tf); p.KneeR = Lerp(p.KneeR, 0.5f, buckle) * (1f - 0.4f * tf);
            // braccia che si aprono nella caduta, poi distese
            float fly = MathF.Sin(MathF.Min(1f, since / 0.6f) * MathF.PI * 0.5f);
            p.ShL = Lerp(p.ShL, way == 1 ? -2.4f : -1.9f, fly); p.ShR = Lerp(p.ShR, way == 1 ? -2.2f : -1.4f, fly);
            p.ElL = Lerp(p.ElL, -0.25f, fly); p.ElR = Lerp(p.ElR, -0.5f, fly);
            p.Lean = Lerp(p.Lean, way == 0 ? -0.15f : 0.25f, buckle);
            p.TorsoTwist = 0.3f * (dir - 0.5f) * buckle;
            p.HeadYaw = 0.6f * (Hash(id, 78u) - 0.5f) * tf; p.HeadPitch = (way == 0 ? -0.3f : 0.3f) * tf;
            p.Twist = 0f; p.TorsoRoll = 0f;
            switch (way)
            {
                case 0: r.Pitch = -ang; break;
                case 1: r.Pitch = ang; break;
                case 2: r.Roll = ang; break;
                default: r.Roll = -ang; break;
            }
            // il corpo cala di quanto si piegano le ginocchia, poi da disteso sta sullo spessore del busto
            r.RootY = -0.18f * buckle * (1f - tf) + 0.2f * tf - 0.6f * sink;
            r.Pose = p;
            return true;
        }
    }
}
