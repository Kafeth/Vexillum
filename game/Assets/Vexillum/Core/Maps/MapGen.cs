using System;
using System.Collections.Generic;

namespace Vexillum.Core
{
    /// <summary>
    /// Rumore deterministico (value noise a hash intero, fBm e rumore a creste) per il generatore di mappe.
    /// Solo aritmetica intera e float semplice: lo stesso seme dà lo stesso rilievo su ogni macchina.
    /// </summary>
    public static class MapNoise
    {
        static float Lattice(int x, int z, uint seed)
        {
            uint h = (uint)x * 374761393u + (uint)z * 668265263u + seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 8388608f - 1f; // −1…1
        }

        /// <summary>Value noise liscio (−1…1) con passo 1.</summary>
        public static float Value(float x, float z, uint seed)
        {
            float fx = (float)Math.Floor(x), fz = (float)Math.Floor(z);
            int x0 = (int)fx, z0 = (int)fz;
            float tx = x - fx, tz = z - fz;
            tx = tx * tx * tx * (tx * (tx * 6f - 15f) + 10f);
            tz = tz * tz * tz * (tz * (tz * 6f - 15f) + 10f);
            float a = Lattice(x0, z0, seed), b = Lattice(x0 + 1, z0, seed);
            float c = Lattice(x0, z0 + 1, seed), d = Lattice(x0 + 1, z0 + 1, seed);
            return (a + (b - a) * tx) * (1f - tz) + (c + (d - c) * tx) * tz;
        }

        /// <summary>Somma di ottave (−1…1 circa); <paramref name="scale"/> = lunghezza d'onda della prima ottava (m).</summary>
        public static float Fbm(float x, float z, float scale, uint seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f, f = 1f / scale;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Value(x * f + o * 17.31f, z * f - o * 9.73f, seed + (uint)o * 1013u);
                norm += amp; amp *= 0.5f; f *= 2.03f;
            }
            return sum / norm;
        }

        /// <summary>Rumore a creste (0…1): picchi e spigoli per le montagne.</summary>
        public static float Ridged(float x, float z, float scale, uint seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f, f = 1f / scale;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1f - Math.Abs(Value(x * f + o * 7.77f, z * f + o * 3.31f, seed + (uint)o * 7919u));
                sum += amp * n * n;
                norm += amp; amp *= 0.5f; f *= 2.1f;
            }
            return sum / norm;
        }

        public static float Smooth01(float t)
        {
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Gradino morbido da <paramref name="e0"/> a <paramref name="e1"/> (anche con e0 &gt; e1).</summary>
        public static float Step(float e0, float e1, float x) { return Smooth01((x - e0) / (e1 - e0)); }
    }

    /// <summary>
    /// Generatore di mappe "scolpite": il rilievo nasce da rumore (colline ondulate, picchi a creste, contorni deformati)
    /// guidato da elementi disegnati: catene montuose con passi stretti, alture a cima piatta con pareti a strapiombo e poche
    /// rampe, colline, campi di rocce, mare, laghi, fiumi con guadi e lingue di sabbia. Si descrive solo la metà ovest (x &lt; 0);
    /// la metà est è lo specchio esatto (ogni punto si valuta nel suo corrispondente a ovest), con una piega morbida sull'asse
    /// perché la cucitura non si veda. Le basi si spianano da sole; i giacimenti si piazzano solo dove si costruisce e si arriva.
    /// </summary>
    public sealed class MapSculpt
    {
        struct Pass { public float At, Width, Floor; }
        struct Ramp { public float Angle, Width; }
        struct Ford { public float At, Length; }

        abstract class Feature { }
        sealed class RangeF : Feature { public float[] Pts; public float Width, Height; public Pass[] Passes; public float[] Cum; public float Len; }
        sealed class PlateauF : Feature { public float X, Z, Radius, Height; public Ramp[] Ramps; public float Cliff = 5f; }
        sealed class HillF : Feature { public float X, Z, Radius, Height; }
        sealed class RocksF : Feature { public float X, Z, Rx, Rz, Density, Height; }
        sealed class WaterF : Feature { public float X1, Z1, X2, Z2, Radius; }
        sealed class RiverF : Feature { public float[] Pts; public float Width; public Ford[] Fords; public float[] Cum; public float Len; }
        sealed class BarF : Feature { public float X1, Z1, X2, Z2, Width; }

        readonly uint _seed;
        float _baseAmp = 3f, _baseScale = 240f, _warpAmp = 34f, _warpScale = 210f;
        readonly List<RangeF> _ranges = new List<RangeF>();
        readonly List<PlateauF> _plateaus = new List<PlateauF>();
        readonly List<HillF> _hills = new List<HillF>();
        readonly List<RocksF> _rocks = new List<RocksF>();
        readonly List<WaterF> _water = new List<WaterF>();
        readonly List<RiverF> _rivers = new List<RiverF>();
        readonly List<BarF> _bars = new List<BarF>();
        readonly List<MapDeposit> _deposits = new List<MapDeposit>();
        readonly List<Vec2> _clear = new List<Vec2>();
        int _extra = 18;
        float _baseLift = 3f;

        public MapSculpt(uint seed) { _seed = seed; }

        /// <summary>Ondulazione di fondo: ampiezza (m) e lunghezza d'onda (m).</summary>
        public MapSculpt Base(float amp, float scale) { _baseAmp = amp; _baseScale = scale; return this; }

        /// <summary>Deformazione dei contorni: quanto (m) e su che scala (m) si storcono le forme disegnate.</summary>
        public MapSculpt Warp(float amp, float scale) { _warpAmp = amp; _warpScale = scale; return this; }

        /// <summary>Catena montuosa impraticabile lungo una spezzata (coppie x, z), interrotta dai passi.</summary>
        public MapSculpt Range(float width, float height, float[] pts, params float[] passes)
        {
            var r = new RangeF { Pts = pts, Width = width, Height = height };
            var ps = new List<Pass>();
            for (int i = 0; i + 2 < passes.Length; i += 3) ps.Add(new Pass { At = passes[i], Width = passes[i + 1], Floor = passes[i + 2] });
            r.Passes = ps.ToArray();
            r.Cum = new float[pts.Length / 2];
            for (int i = 1; i < r.Cum.Length; i++)
            {
                float dx = pts[i * 2] - pts[i * 2 - 2], dz = pts[i * 2 + 1] - pts[i * 2 - 1];
                r.Cum[i] = r.Cum[i - 1] + (float)Math.Sqrt(dx * dx + dz * dz);
            }
            r.Len = r.Cum[r.Cum.Length - 1];
            _ranges.Add(r);
            return this;
        }

        /// <summary>
        /// Altura a cima piatta con pareti a strapiombo; si sale solo dalle rampe (angolo in gradi: 0 = est, 90 = sud; larghezza in m).
        /// </summary>
        public MapSculpt Plateau(float x, float z, float radius, float height, params float[] ramps)
        {
            var p = new PlateauF { X = x, Z = z, Radius = radius, Height = height };
            var rs = new List<Ramp>();
            for (int i = 0; i + 1 < ramps.Length; i += 2) rs.Add(new Ramp { Angle = ramps[i] * (float)Math.PI / 180f, Width = ramps[i + 1] });
            p.Ramps = rs.ToArray();
            _plateaus.Add(p);
            return this;
        }

        /// <summary>Collina dai contorni irregolari (altezza negativa = conca).</summary>
        public MapSculpt Hill(float x, float z, float radius, float height)
        {
            _hills.Add(new HillF { X = x, Z = z, Radius = radius, Height = height });
            return this;
        }

        /// <summary>Campo di rocce: pinnacoli e speroni impraticabili sparsi in un'ellisse (densità 0…1).</summary>
        public MapSculpt Rocks(float x, float z, float rx, float rz, float density, float height = 55f)
        {
            _rocks.Add(new RocksF { X = x, Z = z, Rx = rx, Rz = rz, Density = density, Height = height });
            return this;
        }

        /// <summary>Acqua profonda (mare o lago) in una capsula dal contorno frastagliato; con x2, z2 = x1, z1 è un cerchio.</summary>
        public MapSculpt Water(float x1, float z1, float x2, float z2, float radius)
        {
            _water.Add(new WaterF { X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, Radius = radius });
            return this;
        }

        public MapSculpt Lake(float x, float z, float radius) { return Water(x, z, x, z, radius); }

        /// <summary>Fiume profondo lungo una spezzata, guadabile solo nei guadi (posizione 0…1 lungo il corso, lunghezza in m).</summary>
        public MapSculpt River(float width, float[] pts, params float[] fords)
        {
            var r = new RiverF { Pts = pts, Width = width };
            var fs = new List<Ford>();
            for (int i = 0; i + 1 < fords.Length; i += 2) fs.Add(new Ford { At = fords[i], Length = fords[i + 1] });
            r.Fords = fs.ToArray();
            r.Cum = new float[pts.Length / 2];
            for (int i = 1; i < r.Cum.Length; i++)
            {
                float dx = pts[i * 2] - pts[i * 2 - 2], dz = pts[i * 2 + 1] - pts[i * 2 - 1];
                r.Cum[i] = r.Cum[i - 1] + (float)Math.Sqrt(dx * dx + dz * dz);
            }
            r.Len = r.Cum[r.Cum.Length - 1];
            _rivers.Add(r);
            return this;
        }

        /// <summary>Lingua di sabbia: acqua bassa e guadabile attraverso il mare o un lago (larghezza = semi-larghezza in m).</summary>
        public MapSculpt Sandbar(float x1, float z1, float x2, float z2, float width)
        {
            _bars.Add(new BarF { X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, Width = width });
            return this;
        }

        /// <summary>Giacimento disegnato (nella metà ovest; viene specchiato).</summary>
        public MapSculpt Deposit(DepositKind kind, float x, float z)
        {
            _deposits.Add(new MapDeposit { Kind = kind, X = x, Z = z });
            return this;
        }

        /// <summary>Giacimenti generati in più per metà mappa, oltre ai due accanto a ogni base.</summary>
        public MapSculpt Extra(int perHalf) { _extra = perHalf; return this; }

        /// <summary>Spiazzo piano (per esempio un posto di battaglia o un guado largo).</summary>
        public MapSculpt Clearing(float x, float z) { _clear.Add(new Vec2(x, z)); return this; }

        /// <summary>Quanto si alza (m) lo spiazzo delle basi sul terreno circostante.</summary>
        public MapSculpt BaseLift(float h) { _baseLift = h; return this; }

        // ───────────────────────── Valutazione ─────────────────────────

        /// <summary>Piega morbida dell'asse: x canonico (≤ 0). Per |x| ≥ 40 m è −|x|; vicino all'asse la derivata va a zero.</summary>
        static float Canon(float x)
        {
            const float k = 40f;
            float a = Math.Abs(x);
            return a >= k ? -a : -(a * a / (2f * k) + k * 0.5f);
        }

        static void Closest(float[] pts, float[] cum, float x, float z, out float dist, out float along)
        {
            dist = float.MaxValue; along = 0f;
            for (int i = 0; i + 3 < pts.Length; i += 2)
            {
                float ax = pts[i], az = pts[i + 1], sx = pts[i + 2] - ax, sz = pts[i + 3] - az;
                float l2 = sx * sx + sz * sz;
                float t = l2 > 0f ? ((x - ax) * sx + (z - az) * sz) / l2 : 0f;
                t = t < 0f ? 0f : (t > 1f ? 1f : t);
                float px = ax + sx * t - x, pz = az + sz * t - z;
                float d = (float)Math.Sqrt(px * px + pz * pz);
                if (d < dist) { dist = d; along = cum[i / 2] + t * (float)Math.Sqrt(l2); }
            }
        }

        static float SegDist(float x1, float z1, float x2, float z2, float x, float z)
        {
            float sx = x2 - x1, sz = z2 - z1, l2 = sx * sx + sz * sz;
            float t = l2 > 0f ? ((x - x1) * sx + (z - z1) * sz) / l2 : 0f;
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            float px = x1 + sx * t - x, pz = z1 + sz * t - z;
            return (float)Math.Sqrt(px * px + pz * pz);
        }

        static float AngleDiff(float a, float b)
        {
            float d = a - b;
            while (d > Math.PI) d -= 2f * (float)Math.PI;
            while (d < -Math.PI) d += 2f * (float)Math.PI;
            return Math.Abs(d);
        }

        /// <summary>Altezza del terreno senza basi e acqua, nel punto canonico (x ≤ 0).</summary>
        float Land(float x, float z, float wx, float wz)
        {
            uint s = _seed;
            // Pianura sopra il livello dell'acqua (−0,3 m): l'acqua c'è solo dove è disegnata
            float h = 2.2f + _baseAmp * (1f + MapNoise.Fbm(x, z, _baseScale, s + 11u, 4)) + _baseAmp * 0.35f * MapNoise.Fbm(x, z, _baseScale * 0.3f, s + 29u, 3);
            // Colline sparse nate dal rumore: la pianura non è mai piatta
            float bump = MapNoise.Fbm(x, z, 190f, s + 19u, 3) - 0.12f;
            if (bump > 0f) h += bump * bump * _baseAmp * 9f;
            if (h < 0.6f) h = 0.6f;
            LongWarp(x, z, out float lx, out float lz);

            foreach (var r in _ranges)
            {
                Closest(r.Pts, r.Cum, lx, lz, out float d, out float along);
                float w = r.Width * (1f + 0.4f * MapNoise.Value(along / 140f, 3.1f, s + 41u) + 0.25f * MapNoise.Value(along / 45f, 8.3f, s + 42u));
                if (d > w * 2.4f) continue;
                float prof = (float)Math.Exp(-(d / w) * (d / w) * 1.6f);
                // Speroni e cime irregolari: il rumore a creste spinge fuori la sagoma e spezza il crinale
                float crag = 0.45f + 0.85f * MapNoise.Ridged(x, z, 110f, s + 43u, 4);
                prof = Math.Min(1f, prof * (0.8f + 0.5f * MapNoise.Fbm(x, z, 70f, s + 44u, 2) + 0.2f));
                // Contrafforti: colline basse ai piedi della catena
                float foot = 0.22f * (float)Math.Exp(-(d / (2.2f * w)) * (d / (2.2f * w))) * (0.5f + 0.5f * MapNoise.Fbm(x, z, 90f, s + 45u, 2));
                prof = Math.Max(prof, foot);
                // Altezza che cambia lungo la catena: massicci e selle, non un muro uniforme
                float m = r.Height * prof * crag * (1f + 0.3f * MapNoise.Value(along / 170f, 5.7f, s + 46u));
                foreach (var p in r.Passes)
                {
                    float u = (along - p.At * r.Len) / p.Width;
                    float g = (float)Math.Exp(-u * u * u * u);
                    if (g < 1e-3f) continue;
                    // Nel passo la catena scende fino al fondo, con pareti ripide ai lati
                    float floor = p.Floor * prof + 1.5f * MapNoise.Value(x / 30f, z / 30f, s + 47u);
                    m = m * (1f - g) + Math.Min(m, floor) * g;
                }
                h += m;
            }

            foreach (var hl in _hills)
            {
                float dx = wx - hl.X, dz = wz - hl.Z;
                float rr = hl.Radius * (1f + 0.25f * MapNoise.Value(dx / 60f + hl.X * 0.01f, dz / 60f, s + 53u));
                float q = (dx * dx + dz * dz) / (rr * rr);
                if (q > 9f) continue;
                h += hl.Height * (float)Math.Exp(-q) * (0.85f + 0.3f * MapNoise.Fbm(x, z, 50f, s + 59u, 2));
            }

            foreach (var p in _plateaus)
            {
                float dx = wx - p.X, dz = wz - p.Z;
                float dd = (float)Math.Sqrt(dx * dx + dz * dz);
                if (dd > p.Radius * 1.6f + p.Height / 0.3f) continue;
                float ang = (float)Math.Atan2(dz, dx);
                float ca = (float)Math.Cos(ang) * p.Radius, sa = (float)Math.Sin(ang) * p.Radius;
                float rr = p.Radius * (1f + 0.2f * MapNoise.Value(ca / 70f + p.X * 0.01f, sa / 70f, s + 61u) + 0.08f * Math.Min(1f, 110f / p.Radius) * MapNoise.Value(ca / 22f, sa / 22f + p.Z * 0.01f, s + 63u));
                float rampMask = 0f;
                foreach (var rp in p.Ramps)
                {
                    float arc = AngleDiff(ang, rp.Angle) * rr / (rp.Width * 0.5f);
                    rampMask = Math.Max(rampMask, (float)Math.Exp(-arc * arc * arc * arc));
                }
                float cliff = MapNoise.Smooth01((rr - dd) / p.Cliff + 0.5f);
                float rampLen = p.Height / 0.3f;
                float rampT = (rr + rampLen * 0.5f - dd) / rampLen;
                rampT = rampT < 0f ? 0f : (rampT > 1f ? 1f : rampT);
                float top = p.Height + 0.8f * MapNoise.Value(x / 40f, z / 40f, s + 67u);
                h += top * (cliff * (1f - rampMask) + rampT * rampMask);
            }

            foreach (var rk in _rocks)
            {
                float dx = (wx - rk.X) / rk.Rx, dz = (wz - rk.Z) / rk.Rz;
                float q = dx * dx + dz * dz;
                if (q > 1.2f) continue;
                float fade = MapNoise.Step(1.2f, 0.7f, q);
                float n = MapNoise.Fbm(x, z, 75f, s + 71u, 4) * 0.5f + 0.5f;
                float th = 0.78f - rk.Density * 0.3f;
                float k = MapNoise.Step(th, th + 0.05f, n) * fade;
                h += rk.Height * k * (0.7f + 0.5f * MapNoise.Ridged(x, z, 30f, s + 73u, 2));
            }
            return h;
        }

        /// <summary>
        /// Deformazione larga per le forme lunghe (catene, fiumi, coste): niente linee dritte. Vicino all'asse lo spostamento in x
        /// si annulla, altrimenti ciò che corre sull'asse (un fiume, uno stretto) verrebbe spinto fuori e sparirebbe nello specchio.
        /// </summary>
        void LongWarp(float x, float z, out float lx, out float lz)
        {
            float k = MapNoise.Step(30f, 170f, -x);
            lx = x + k * 2.8f * _warpAmp * MapNoise.Fbm(x, z, _warpScale * 1.5f, _seed + 131u, 3);
            lz = z + 2.8f * _warpAmp * MapNoise.Fbm(x, z, _warpScale * 1.5f, _seed + 137u, 3);
        }

        float _lift;
        List<Vec2> _basePts;
        float[] _baseH;

        /// <summary>Altezza finale nel punto reale (x, z).</summary>
        public float Eval(float rx, float rz)
        {
            uint s = _seed;
            float x = Canon(rx), z = rz;
            float wx = x + _warpAmp * MapNoise.Fbm(x, z, _warpScale, s + 101u, 2);
            float wz = z + _warpAmp * MapNoise.Fbm(x, z, _warpScale, s + 103u, 2);
            float h = Land(x, z, wx, wz);
            LongWarp(x, z, out float lx, out float lz);

            // Basi e spiazzi: piano a quota fissa entro 70 m, raccordato fino a 150 m
            if (_basePts != null)
                for (int i = 0; i < _basePts.Count; i++)
                {
                    float dx = x - _basePts[i].X, dz = z - _basePts[i].Y;
                    float d = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (d > 150f) continue;
                    float k = MapNoise.Step(150f, 70f, d);
                    h = h * (1f - k) + (_baseH[i] + 0.4f * MapNoise.Value(x / 25f, z / 25f, s + 107u)) * k;
                }

            // Acqua: mare e laghi (contorno frastagliato), costa che scende a spiaggia
            float wd = float.MaxValue;
            foreach (var w in _water)
            {
                float d = SegDist(w.X1, w.Z1, w.X2, w.Z2, lx, lz) - w.Radius * (1f + 0.3f * MapNoise.Value(lx / 80f, lz / 80f, s + 109u) + 0.12f * MapNoise.Value(lx / 28f, lz / 28f, s + 110u));
                if (d < wd) wd = d;
            }
            if (wd < 45f)
            {
                float a = MapNoise.Step(45f, 0f, wd);
                h = h * (1f - a) + Math.Min(h, 0.5f + 0.6f * MapNoise.Value(x / 20f, z / 20f, s + 113u)) * a;
                float b = MapNoise.Step(0f, -55f, wd);
                h = h * (1f - b) + (-7.5f) * b;
            }
            foreach (var r in _rivers)
            {
                Closest(r.Pts, r.Cum, lx, lz, out float d, out float along);
                float w = r.Width * (1f + 0.3f * MapNoise.Value(along / 90f, 1.7f, s + 117u) + 0.15f * MapNoise.Value(along / 30f, 4.1f, s + 118u));
                if (d > w + 40f) continue;
                float g = 0f;
                foreach (var f in r.Fords)
                {
                    float u = (along - f.At * r.Len) / (f.Length * 0.5f);
                    g = Math.Max(g, (float)Math.Exp(-u * u * u * u));
                }
                float bed = -4f * (1f - g) + (-0.65f) * g;
                float bank = MapNoise.Step(w + 40f, w * 0.55f, d);
                float bankLow = Math.Min(h, 0.6f) * (1f - g) + Math.Min(h, 0.2f + 0.02f * d) * g;
                h = h * (1f - bank) + bankLow * bank;
                float inner = MapNoise.Step(w, w * 0.45f, d);
                h = h * (1f - inner) + bed * inner;
            }
            foreach (var bar in _bars)
            {
                float d = SegDist(bar.X1, bar.Z1, bar.X2, bar.Z2, wx, wz);
                float k = MapNoise.Step(bar.Width * 1.6f, bar.Width, d);
                if (k > 0f) h = h * (1f - k) + Math.Max(h, -0.7f) * k;
            }
            return h;
        }

        // ───────────────────────── Costruzione ─────────────────────────

        /// <summary>
        /// Costruisce la mappa con <paramref name="starts"/> basi per lato (posizioni nella metà ovest, specchiate a est; indice 2k ovest, 2k+1 est).
        /// </summary>
        public TerrainMap Build(string id, string name, string description, float size, int grid, Vec2[] starts, Vec2 battle)
        {
            if (grid % 2 != 0) throw new ArgumentException("La griglia deve avere un numero pari di campioni");
            var map = new TerrainMap { Id = id, Name = name, Description = description, Size = size, Grid = grid, Height = new float[grid * grid] };
            map.BattleX = -Math.Abs(battle.X); map.BattleZ = battle.Y;

            // Quota degli spiazzi: terreno naturale al centro (senza acqua), sopra il livello del mare, alzato di poco
            _basePts = new List<Vec2>(); var hs = new List<float>();
            foreach (var st in starts) { _basePts.Add(new Vec2(-Math.Abs(st.X), st.Y)); }
            foreach (var c in _clear) _basePts.Add(new Vec2(-Math.Abs(c.X), c.Y));
            _baseH = null;
            var tmp = _basePts; _basePts = null;
            foreach (var p in tmp)
            {
                float avg = 0f;
                for (int k = 0; k < 9; k++)
                {
                    float ox = (k % 3 - 1) * 35f, oz = (k / 3 - 1) * 35f;
                    avg += Math.Max(0.8f, Eval(p.X + ox, p.Y + oz));
                }
                hs.Add(Math.Min(avg / 9f, 30f) + (hs.Count < starts.Length ? _baseLift : 0f));
            }
            _basePts = tmp; _baseH = hs.ToArray();

            for (int iz = 0; iz < grid; iz++)
                for (int ix = 0; ix < grid / 2; ix++)
                {
                    float h = Eval(map.WorldX(ix), map.WorldZ(iz));
                    map.Height[iz * grid + ix] = h;
                    map.Height[iz * grid + (grid - 1 - ix)] = h; // specchio esatto, bit per bit
                }
            map.ComputeBlocked();

            // Raggiungibilità dalla prima base (celle di navigazione): i giacimenti vanno solo dove si arriva
            var nav = new Sim.NavGrid(map);
            var reach = nav.Reachable(new Vec2(-Math.Abs(starts[0].X), starts[0].Y));
            // Anche la copia speculare deve essere raggiungibile dalla stessa base (le celle di navigazione non sono simmetriche al bit)
            Func<float, float, bool> ok = (x, z) => TerrainMap.Buildable(map, x, z) && nav.ReachableAt(reach, x, z)
                                                    && nav.ReachableAt(reach, x + 8f, z) && nav.ReachableAt(reach, x - 8f, z)
                                                    && nav.ReachableAt(reach, -x, z) && nav.ReachableAt(reach, -x + 8f, z) && nav.ReachableAt(reach, -x - 8f, z);

            var half = new List<MapDeposit>();
            var west = new List<Vec2>();
            foreach (var st in starts) west.Add(new Vec2(-Math.Abs(st.X), st.Y));
            Func<float, float, float, bool> free = (x, z, spacing) =>
            {
                foreach (var e in half)
                {
                    float dx = e.X - x, dz = e.Z - z, mx = -e.X - x;
                    if (dx * dx + dz * dz < spacing * spacing || mx * mx + dz * dz < spacing * spacing) return false;
                }
                foreach (var b in west)
                {
                    float bx = x - b.X, bz = z - b.Y;
                    if (bx * bx + bz * bz < 58f * 58f) return false;
                }
                return true;
            };

            // 1) Giacimenti disegnati, spostati nel punto valido più vicino se serve
            foreach (var d0 in _deposits)
            {
                var d = d0; d.X = -Math.Abs(d.X);
                bool placed = ok(d.X, d.Z) && free(d.X, d.Z, 30f);
                for (float r = 6f; r <= 70f && !placed; r += 6f)
                    for (int k = 0; k < 20 && !placed; k++)
                    {
                        float a = k * (float)Math.PI / 10f;
                        float nx = d.X + (float)Math.Cos(a) * r, nz = d.Z + (float)Math.Sin(a) * r;
                        if (nx > -25f) continue;
                        if (ok(nx, nz) && free(nx, nz, 30f)) { d.X = nx; d.Z = nz; placed = true; }
                    }
                if (placed) half.Add(d);
            }

            uint rng = _seed * 2654435761u + 12345u;
            Func<float> next = () => { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; };

            // 2) Accanto a ogni base: un legno e un oro (e un secondo legno) a 65–110 m
            foreach (var b in west)
            {
                var kinds = new[] { DepositKind.Legno, DepositKind.Oro, DepositKind.Legno };
                foreach (var kind in kinds)
                {
                    int have = 0;
                    foreach (var e in half)
                        if (e.Kind == kind && (e.X - b.X) * (e.X - b.X) + (e.Z - b.Y) * (e.Z - b.Y) < 115f * 115f) have++;
                    if (have >= (kind == DepositKind.Legno ? 2 : 1)) continue;
                    bool placed = false;
                    for (int tries = 0; tries < 600 && !placed; tries++)
                    {
                        float ang = next() * 6.2831853f, rad = 66f + next() * 44f;
                        float x = b.X + (float)Math.Cos(ang) * rad, z = b.Y + (float)Math.Sin(ang) * rad;
                        if (x > -40f || !ok(x, z) || !free(x, z, 34f)) continue;
                        half.Add(new MapDeposit { Kind = kind, X = x, Z = z }); placed = true;
                    }
                }
            }

            // 3) Sparsi per la metà ovest, alternando oro e legno
            int added = 0, tries2 = 0;
            while (added < _extra && tries2++ < 30000)
            {
                float x = -(30f + next() * (map.Half - 70f)), z = (next() * 2f - 1f) * (map.Half - 50f);
                if (!ok(x, z) || !free(x, z, 62f)) continue;
                half.Add(new MapDeposit { Kind = added % 2 == 0 ? DepositKind.Oro : DepositKind.Legno, X = x, Z = z });
                added++;
            }

            var deps = new List<MapDeposit>();
            foreach (var d in half)
            {
                deps.Add(d);
                deps.Add(new MapDeposit { Kind = d.Kind, X = -d.X, Z = d.Z });
            }
            map.Deposits = deps.ToArray();
            map.StartX = new float[starts.Length * 2]; map.StartZ = new float[starts.Length * 2];
            for (int k = 0; k < starts.Length; k++)
            {
                map.StartX[k * 2] = -Math.Abs(starts[k].X); map.StartZ[k * 2] = starts[k].Y;
                map.StartX[k * 2 + 1] = Math.Abs(starts[k].X); map.StartZ[k * 2 + 1] = starts[k].Y;
            }
            return map;
        }
    }
}
