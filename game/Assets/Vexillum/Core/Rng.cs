namespace Vexillum.Core
{
    /// <summary>
    /// Generatore pseudo-casuale deterministico (xorshift64*), identico su ogni piattaforma.
    /// Usato per la generazione della mappa, così gioco e strumenti producono la stessa mappa dallo stesso seme.
    /// </summary>
    public struct Rng
    {
        ulong _state;

        public Rng(ulong seed)
        {
            // SplitMix64 per evitare stati iniziali degeneri.
            ulong z = seed + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            _state = (z ^ (z >> 31)) | 1UL;
        }

        public ulong NextULong()
        {
            _state ^= _state >> 12;
            _state ^= _state << 25;
            _state ^= _state >> 27;
            return _state * 2685821657736338717UL;
        }

        /// <summary>Valore in [0, 1).</summary>
        public float NextFloat()
        {
            return (NextULong() >> 40) * (1.0f / (1UL << 24));
        }

        /// <summary>Valore in [min, max).</summary>
        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        /// <summary>Intero in [min, max).</summary>
        public int Range(int min, int max)
        {
            if (max <= min) return min;
            return min + (int)(NextULong() % (ulong)(max - min));
        }
    }
}
