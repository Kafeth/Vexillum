using System;

namespace Vexillum.Core
{
    /// <summary>Vettore 2D (x, z sul piano di gioco). Sostituisce Unity.Mathematics nel nucleo senza dipendenze da Unity.</summary>
    public struct Vec2
    {
        public float X, Y;

        public Vec2(float x, float y) { X = x; Y = y; }

        public static readonly Vec2 Zero = new Vec2(0f, 0f);

        public static Vec2 operator +(Vec2 a, Vec2 b) { return new Vec2(a.X + b.X, a.Y + b.Y); }
        public static Vec2 operator -(Vec2 a, Vec2 b) { return new Vec2(a.X - b.X, a.Y - b.Y); }
        public static Vec2 operator -(Vec2 a) { return new Vec2(-a.X, -a.Y); }
        public static Vec2 operator *(Vec2 a, float k) { return new Vec2(a.X * k, a.Y * k); }
        public static Vec2 operator *(float k, Vec2 a) { return new Vec2(a.X * k, a.Y * k); }
        public static Vec2 operator /(Vec2 a, float k) { return new Vec2(a.X / k, a.Y / k); }

        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y); } }
        public float LengthSq { get { return X * X + Y * Y; } }

        public static float Dot(Vec2 a, Vec2 b) { return a.X * b.X + a.Y * b.Y; }
        public static float Distance(Vec2 a, Vec2 b) { return (a - b).Length; }
        public static float DistanceSq(Vec2 a, Vec2 b) { return (a - b).LengthSq; }

        /// <summary>Versore, oppure <paramref name="fallback"/> se il vettore è (quasi) nullo.</summary>
        public static Vec2 NormalizeSafe(Vec2 v, Vec2 fallback)
        {
            float l2 = v.LengthSq;
            if (l2 <= 1.17549435e-38f) return fallback;
            return v / (float)Math.Sqrt(l2);
        }

        public static Vec2 NormalizeSafe(Vec2 v) { return NormalizeSafe(v, Zero); }
    }
}
