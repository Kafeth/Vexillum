using System;

namespace Vexillum.Core.Sim
{
    /// <summary>Geometria delle formazioni (stesse formule di Runtime/ECS/Formation.cs).</summary>
    public static class Formation
    {
        /// <summary>Colonne della formazione in linea: fanteria e picchieri 4:1, arcieri 3:1, cavalleria 2:1.</summary>
        public static int ColumnsFor(int soldiers, UnitClass archetype)
        {
            float aspect = archetype == UnitClass.CavalleriaPesante ? 2f : (archetype == UnitClass.Arcieri ? 3f : 4f);
            return Math.Max(4, (int)Math.Round(Math.Sqrt(Math.Max(1, soldiers) * aspect)));
        }

        /// <summary>Colonne per formazione: colonna di marcia 3 (cavalleria 2), quadrato lato √n; il cuneo ha le colonne della linea.</summary>
        public static int ColumnsFor(int soldiers, UnitClass archetype, FormationKind kind)
        {
            int n = Math.Max(1, soldiers);
            switch (kind)
            {
                case FormationKind.Colonna: return Math.Min(n, archetype == UnitClass.CavalleriaPesante ? 2 : 3);
                case FormationKind.Quadrato: return Math.Max(2, (int)Math.Ceiling(Math.Sqrt(n)));
                default: return ColumnsFor(soldiers, archetype);
            }
        }

        public static float SpacingFor(UnitClass archetype)
        {
            return archetype == UnitClass.CavalleriaPesante ? GameRules.CavalrySpacing : GameRules.SoldierSpacing;
        }

        public static float SpacingFor(UnitClass archetype, FormationKind kind)
        {
            return SpacingFor(archetype) * (kind == FormationKind.Sparso ? GameRules.LooseSpacingMul : 1f);
        }

        /// <summary>Arretramento delle ali del cuneo per metro di distanza dal centro.</summary>
        public const float WedgeSweep = 0.6f;

        /// <summary>
        /// Posto nella formazione. Il cuneo è una punta di freccia: le righe della linea con le ali arretrate, così il centro urta per
        /// primo ma il fronte resta largo (un triangolo pieno metteva a contatto solo la punta e l'urto valeva meno di quello in linea).
        /// </summary>
        public static Vec2 SlotPosition(Vec2 anchor, Vec2 facing, int columns, int formationSize, float spacing, int slot, FormationKind kind)
        {
            var p = SlotPosition(anchor, facing, columns, formationSize, spacing, slot);
            if (kind != FormationKind.Cuneo) return p;
            var right = Right(facing);
            float lx = Vec2.Dot(p - anchor, right);
            int cols = Math.Max(1, columns);
            float half = (cols - 1) * 0.5f * spacing;
            // Arretramento centrato: il baricentro resta sull'ancora
            return p - facing * (WedgeSweep * (Math.Abs(lx) - half * 0.5f));
        }

        /// <summary>Vettore "destra" della formazione dato il fronte (rotazione oraria di 90°).</summary>
        public static Vec2 Right(Vec2 facing) { return new Vec2(facing.Y, -facing.X); }

        public static Vec2 SlotPosition(Vec2 anchor, Vec2 facing, int columns, int formationSize, float spacing, int slot)
        {
            int cols = Math.Max(1, columns);
            int size = Math.Max(1, formationSize);
            int rows = (size + cols - 1) / cols;
            int row = slot / cols;
            int col = slot % cols;
            int inRow = row == rows - 1 ? size - row * cols : cols;
            if (row >= rows) inRow = cols;
            float lx = (col - (Math.Max(1, inRow) - 1) * 0.5f) * spacing;
            float lz = ((rows - 1) * 0.5f - row) * spacing;
            return anchor + Right(facing) * lx + facing * lz;
        }

        public static Vec2 RotateTowards(Vec2 from, Vec2 to, float maxRadians)
        {
            float a = (float)Math.Atan2(from.X, from.Y);
            float b = (float)Math.Atan2(to.X, to.Y);
            float d = b - a;
            while (d > Math.PI) d -= 2f * (float)Math.PI;
            while (d < -Math.PI) d += 2f * (float)Math.PI;
            d = Math.Max(-maxRadians, Math.Min(maxRadians, d));
            float r = a + d;
            return new Vec2((float)Math.Sin(r), (float)Math.Cos(r));
        }

        public static float HeadingOf(Vec2 dir) { return (float)Math.Atan2(dir.X, dir.Y); }
    }

    /// <summary>Numeri pseudo-casuali senza stato: stesso input, stesso valore su ogni piattaforma.</summary>
    public static class Hash
    {
        public static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16; x *= 0x7feb352du;
                x ^= x >> 15; x *= 0x846ca68bu;
                x ^= x >> 16;
                return x;
            }
        }

        /// <summary>Valore in [0, 1).</summary>
        public static float Unit(uint a, uint b)
        {
            unchecked { return (Mix(a * 0x9E3779B1u ^ Mix(b + 0x85ebca6bu)) >> 8) * (1f / 16777216f); }
        }

        public static float Range(uint a, uint b, float min, float max) { return min + (max - min) * Unit(a, b); }
    }
}
