using System;
using System.Collections.Generic;

namespace Vexillum.Core
{
    /// <summary>Giacimento infinito di legno o d'oro sulla mappa.</summary>
    public struct MapDeposit
    {
        public DepositKind Kind;
        public float X, Z;
    }

    /// <summary>
    /// Mappa fissa con rilievo: griglia di altezze, giacimenti e punti di partenza. Le mappe 1 contro 1 sono
    /// progettate a mano e simmetriche a specchio rispetto all'asse x = 0 (squadra 0 a ovest, squadra 1 a est).
    /// Coordinate in metri, origine al centro; il campione (ix, iz) sta al centro della cella.
    /// </summary>
    public sealed class TerrainMap
    {
        public string Id = "";
        public string Name = "";
        public string Description = "";
        /// <summary>Lato della mappa quadrata (m).</summary>
        public float Size;
        /// <summary>Campioni per lato (pari, così lo specchio cade tra due colonne).</summary>
        public int Grid;
        public float[] Height = Array.Empty<float>();
        public bool[] Blocked = Array.Empty<bool>();
        public MapDeposit[] Deposits = Array.Empty<MapDeposit>();
        /// <summary>Posizione del Municipio per squadra.</summary>
        public float[] StartX = new float[2], StartZ = new float[2];

        public float Cell { get { return Size / Grid; } }
        public float Half { get { return Size * 0.5f; } }

        public float WorldX(int ix) { return -Half + (ix + 0.5f) * Cell; }
        public float WorldZ(int iz) { return -Half + (iz + 0.5f) * Cell; }

        public int CellIndexX(float x) { return Clamp((int)Math.Floor((x + Half) / Cell), 0, Grid - 1); }
        public int CellIndexZ(float z) { return Clamp((int)Math.Floor((z + Half) / Cell), 0, Grid - 1); }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

        /// <summary>Altezza interpolata (m).</summary>
        public float HeightAt(float x, float z)
        {
            float fx = (x + Half) / Cell - 0.5f, fz = (z + Half) / Cell - 0.5f;
            int x0 = (int)Math.Floor(fx), z0 = (int)Math.Floor(fz);
            float tx = fx - x0, tz = fz - z0;
            int x1 = Clamp(x0 + 1, 0, Grid - 1), z1 = Clamp(z0 + 1, 0, Grid - 1);
            x0 = Clamp(x0, 0, Grid - 1); z0 = Clamp(z0, 0, Grid - 1);
            float a = Height[z0 * Grid + x0], b = Height[z0 * Grid + x1];
            float c = Height[z1 * Grid + x0], d = Height[z1 * Grid + x1];
            return (a + (b - a) * tx) * (1f - tz) + (c + (d - c) * tx) * tz;
        }

        /// <summary>Gradiente del terreno (derivata dell'altezza lungo x e z).</summary>
        public void GradientAt(float x, float z, out float gx, out float gz)
        {
            const float e = 4f;
            gx = (HeightAt(x + e, z) - HeightAt(x - e, z)) / (2f * e);
            gz = (HeightAt(x, z + e) - HeightAt(x, z - e)) / (2f * e);
        }

        public bool IsBlockedAt(float x, float z)
        {
            if (x < -Half + 2f || x > Half - 2f || z < -Half + 2f || z > Half - 2f) return true;
            return Blocked[CellIndexZ(z) * Grid + CellIndexX(x)];
        }

        /// <summary>Calcola i punti impraticabili (montagne e pareti) dall'altezza.</summary>
        public void ComputeBlocked()
        {
            Blocked = new bool[Grid * Grid];
            float cell = Cell;
            for (int iz = 0; iz < Grid; iz++)
                for (int ix = 0; ix < Grid; ix++)
                {
                    float h = Height[iz * Grid + ix];
                    float hx0 = Height[iz * Grid + Math.Max(0, ix - 1)], hx1 = Height[iz * Grid + Math.Min(Grid - 1, ix + 1)];
                    float hz0 = Height[Math.Max(0, iz - 1) * Grid + ix], hz1 = Height[Math.Min(Grid - 1, iz + 1) * Grid + ix];
                    float gx = (hx1 - hx0) / (2f * cell), gz = (hz1 - hz0) / (2f * cell);
                    float grade = (float)Math.Sqrt(gx * gx + gz * gz);
                    Blocked[iz * Grid + ix] = h >= GameRules.MountainHeight || grade >= GameRules.CliffGrade;
                }
        }

        /// <summary>Altezze in decimetri (i16) per l'intestazione del replay.</summary>
        public short[] HeightsDecimeters()
        {
            var r = new short[Height.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (short)Math.Round(Height[i] * 10f);
            return r;
        }
    }

    /// <summary>Costruisce un rilievo da elementi disegnati a mano nella metà ovest, specchiati sulla metà est.</summary>
    public sealed class TerrainBuilder
    {
        enum Shape { Hill, Mesa, Ridge }

        struct Feature
        {
            public Shape Shape;
            public float X1, Z1, X2, Z2, Radius, Amplitude;
            public bool OnAxis;
        }

        readonly List<Feature> _features = new List<Feature>();
        readonly List<MapDeposit> _deposits = new List<MapDeposit>();

        /// <summary>Collina gaussiana (altezza negativa = conca). Se <paramref name="x"/> ≠ 0 viene specchiata.</summary>
        public TerrainBuilder Hill(float x, float z, float radius, float height)
        {
            _features.Add(new Feature { Shape = Shape.Hill, X1 = x, Z1 = z, Radius = radius, Amplitude = height, OnAxis = x == 0f });
            return this;
        }

        /// <summary>Altopiano a cima piatta (raggio pieno 70%) con bordo morbido.</summary>
        public TerrainBuilder Mesa(float x, float z, float radius, float height)
        {
            _features.Add(new Feature { Shape = Shape.Mesa, X1 = x, Z1 = z, Radius = radius, Amplitude = height, OnAxis = x == 0f });
            return this;
        }

        /// <summary>Cresta lungo un segmento, con semi-larghezza <paramref name="width"/>. Un segmento tutto su x = 0 non viene specchiato.</summary>
        public TerrainBuilder Ridge(float x1, float z1, float x2, float z2, float width, float height)
        {
            _features.Add(new Feature { Shape = Shape.Ridge, X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, Radius = width, Amplitude = height, OnAxis = x1 == 0f && x2 == 0f });
            return this;
        }

        /// <summary>Giacimento nella metà ovest (viene specchiato a est); con x = 0 resta uno solo, sull'asse.</summary>
        public TerrainBuilder Deposit(DepositKind kind, float x, float z)
        {
            _deposits.Add(new MapDeposit { Kind = kind, X = x, Z = z });
            return this;
        }

        static float Eval(Feature f, float x, float z)
        {
            switch (f.Shape)
            {
                case Shape.Hill:
                {
                    float dx = x - f.X1, dz = z - f.Z1;
                    return f.Amplitude * (float)Math.Exp(-(dx * dx + dz * dz) / (f.Radius * f.Radius));
                }
                case Shape.Mesa:
                {
                    float dx = x - f.X1, dz = z - f.Z1;
                    float d = (float)Math.Sqrt(dx * dx + dz * dz) / f.Radius;
                    float t = Math.Min(1f, Math.Max(0f, (1f - d) / 0.3f));
                    return f.Amplitude * t * t * (3f - 2f * t);
                }
                default:
                {
                    float sx = f.X2 - f.X1, sz = f.Z2 - f.Z1;
                    float len2 = sx * sx + sz * sz;
                    float t = len2 > 0f ? ((x - f.X1) * sx + (z - f.Z1) * sz) / len2 : 0f;
                    t = Math.Min(1f, Math.Max(0f, t));
                    float px = f.X1 + sx * t - x, pz = f.Z1 + sz * t - z;
                    return f.Amplitude * (float)Math.Exp(-(px * px + pz * pz) / (f.Radius * f.Radius));
                }
            }
        }

        public TerrainMap Build(string id, string name, string description, float size, int grid, float startX, float startZ)
        {
            if (grid % 2 != 0) throw new ArgumentException("La griglia deve avere un numero pari di campioni");
            var map = new TerrainMap { Id = id, Name = name, Description = description, Size = size, Grid = grid, Height = new float[grid * grid] };
            for (int iz = 0; iz < grid; iz++)
                for (int ix = 0; ix < grid; ix++)
                {
                    float x = map.WorldX(ix), z = map.WorldZ(iz);
                    float h = 0f;
                    foreach (var f in _features)
                    {
                        // La somma f(x) + f(−x) è identica per x e −x: la simmetria è esatta, bit per bit.
                        h += f.OnAxis ? Eval(f, x, z) : Eval(f, x, z) + Eval(f, -x, z);
                    }
                    map.Height[iz * grid + ix] = h;
                }
            map.ComputeBlocked();

            var deps = new List<MapDeposit>();
            foreach (var d in _deposits)
            {
                deps.Add(d);
                if (d.X != 0f) deps.Add(new MapDeposit { Kind = d.Kind, X = -d.X, Z = d.Z });
            }
            map.Deposits = deps.ToArray();
            map.StartX[0] = -Math.Abs(startX); map.StartZ[0] = startZ;
            map.StartX[1] = Math.Abs(startX); map.StartZ[1] = startZ;
            return map;
        }
    }
}
