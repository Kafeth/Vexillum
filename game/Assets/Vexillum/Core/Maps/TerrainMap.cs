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
        /// <summary>Centro dello schieramento ovest nella battaglia campale (quello est è lo specchio).</summary>
        public float BattleX = -110f, BattleZ = 0f;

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

        /// <summary>Calcola i punti impraticabili (montagne, pareti e acqua profonda) dall'altezza.</summary>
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
                    // Pendenza sul lato più ripido (non la media dei due lati): un gradino di una cella resta una parete
                    float gx = Math.Max(Math.Abs(hx1 - h), Math.Abs(h - hx0)) / cell, gz = Math.Max(Math.Abs(hz1 - h), Math.Abs(h - hz0)) / cell;
                    float grade = (float)Math.Sqrt(gx * gx + gz * gz);
                    // Acqua profonda (sotto lo specchio di più di un metro): non si attraversa; l'acqua bassa ai bordi è un guado
                    Blocked[iz * Grid + ix] = h >= GameRules.MountainHeight || grade >= GameRules.CliffGrade || h < GameRules.DeepWater;
                }
        }

        /// <summary>Un estrattore ci sta: punto e angoli non bloccati, gradiente ≤ 0,28 (la soglia di costruzione è 0,30).</summary>
        public static bool Buildable(TerrainMap map, float x, float z)
        {
            if (map.IsBlockedAt(x, z)) return false;
            for (int k = 0; k < 4; k++)
                if (map.IsBlockedAt(x + ((k & 1) == 0 ? -6f : 6f), z + ((k & 2) == 0 ? -6f : 6f))) return false;
            map.GradientAt(x, z, out float gx, out float gz);
            return gx * gx + gz * gz <= 0.28f * 0.28f;
        }

        /// <summary>Altezze in decimetri (i16) per l'intestazione del replay.</summary>
        public short[] HeightsDecimeters()
        {
            var r = new short[Height.Length];
            for (int i = 0; i < r.Length; i++) r[i] = (short)Math.Round(Height[i] * 10f);
            return r;
        }
    }
}
