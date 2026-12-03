using Unity.Mathematics;
using Vexillum.Core;

namespace Vexillum.Runtime
{
    /// <summary>Geometria delle formazioni (funzioni pure, compatibili con Burst).</summary>
    public static class Formation
    {
        /// <summary>Colonne della formazione in linea: fanteria e picchieri 4:1, arcieri 3:1, cavalleria 2:1.</summary>
        public static int ColumnsFor(int soldiers, UnitClass cls)
        {
            float aspect = cls == UnitClass.CavalleriaPesante ? 2f : (cls == UnitClass.Arcieri ? 3f : 4f);
            return math.max(4, (int)math.round(math.sqrt(math.max(1, soldiers) * aspect)));
        }

        public static float SpacingFor(UnitClass cls)
        {
            return cls == UnitClass.CavalleriaPesante ? GameRules.CavalrySpacing : GameRules.SoldierSpacing;
        }

        /// <summary>Vettore "destra" della formazione dato il fronte (rotazione oraria di 90°).</summary>
        public static float2 Right(float2 facing)
        {
            return new float2(facing.y, -facing.x);
        }

        /// <summary>Posizione del posto <paramref name="slot"/> nella formazione, centrata sull'ancora.</summary>
        public static float2 SlotPosition(float2 anchor, float2 facing, int columns, int formationSize, float spacing, int slot)
        {
            int cols = math.max(1, columns);
            int size = math.max(1, formationSize);
            int rows = (size + cols - 1) / cols;
            int row = slot / cols;
            int col = slot % cols;
            int inRow = row == rows - 1 ? size - row * cols : cols;
            if (row >= rows) inRow = cols;
            float lx = (col - (math.max(1, inRow) - 1) * 0.5f) * spacing;
            float lz = ((rows - 1) * 0.5f - row) * spacing;
            return anchor + Right(facing) * lx + facing * lz;
        }

        /// <summary>Semi-larghezza e semi-profondità della formazione.</summary>
        public static float2 HalfExtents(int columns, int formationSize, float spacing)
        {
            int cols = math.max(1, columns);
            int rows = (math.max(1, formationSize) + cols - 1) / cols;
            return new float2(cols * spacing * 0.5f, rows * spacing * 0.5f);
        }

        public static float HeadingOf(float2 dir)
        {
            return math.atan2(dir.x, dir.y);
        }

        /// <summary>Ruota il versore <paramref name="from"/> verso <paramref name="to"/> di al massimo <paramref name="maxRadians"/>.</summary>
        public static float2 RotateTowards(float2 from, float2 to, float maxRadians)
        {
            float a = math.atan2(from.x, from.y);
            float b = math.atan2(to.x, to.y);
            float d = b - a;
            while (d > math.PI) d -= 2f * math.PI;
            while (d < -math.PI) d += 2f * math.PI;
            d = math.clamp(d, -maxRadians, maxRadians);
            float r = a + d;
            return new float2(math.sin(r), math.cos(r));
        }
    }
}
