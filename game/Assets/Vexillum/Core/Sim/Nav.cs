using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Percorsi sul terreno: griglia di navigazione a celle da 20 m ricavata dalle zone impraticabili della mappa,
    /// A* a 8 direzioni con costo che cresce con la pendenza, poi tracciato accorciato dove la linea retta è libera.
    /// Un'istanza per partita (non è thread-safe).
    /// </summary>
    public sealed class NavGrid
    {
        public const float CellSize = 20f;

        readonly TerrainMap _map;
        readonly int _n;
        readonly bool[] _blocked;
        readonly bool[] _extra;
        readonly float[] _g;
        readonly int[] _parent;
        readonly int[] _stamp;
        int _gen;
        readonly List<long> _heap = new List<long>();
        // Squadra a est: a parità di costo sceglie lo specchio di ciò che sceglie quella a ovest (vedi il costruttore)
        readonly bool _mirror;

        /// <summary>
        /// Con <paramref name="mirrorX"/> i pareggi (stesso costo, stessa distanza) si rompono verso est invece che verso ovest:
        /// le mappe sono speculari rispetto a x = 0 e le due squadre devono trovare percorsi e celle libere speculari.
        /// Prima entrambe preferivano la cella più a ovest, cioè verso casa per la squadra 0 e verso il nemico per la squadra 1.
        /// </summary>
        public NavGrid(TerrainMap map, bool mirrorX = false)
        {
            _map = map;
            _mirror = mirrorX;
            _n = (int)Math.Round(map.Size / CellSize);
            _blocked = new bool[_n * _n];
            _extra = new bool[_n * _n];
            _g = new float[_n * _n];
            _parent = new int[_n * _n];
            _stamp = new int[_n * _n];
            for (int z = 0; z < _n; z++)
                for (int x = 0; x < _n; x++)
                {
                    float cx = Cx(x), cz = Cz(z);
                    // La cella è chiusa se il centro o uno dei quattro punti a 6 m è impraticabile
                    bool b = map.IsBlockedAt(cx, cz) || map.IsBlockedAt(cx - 6f, cz - 6f) || map.IsBlockedAt(cx + 6f, cz - 6f)
                          || map.IsBlockedAt(cx - 6f, cz + 6f) || map.IsBlockedAt(cx + 6f, cz + 6f);
                    _blocked[z * _n + x] = b;
                }
        }

        float Cx(int x) { return -_map.Half + (x + 0.5f) * CellSize; }
        float Cz(int z) { return -_map.Half + (z + 0.5f) * CellSize; }
        int IX(float x) { return Math.Max(0, Math.Min(_n - 1, (int)Math.Floor((x + _map.Half) / CellSize))); }
        int IZ(float z) { return Math.Max(0, Math.Min(_n - 1, (int)Math.Floor((z + _map.Half) / CellSize))); }

        bool B(int i) { return _blocked[i] || _extra[i]; }
        public bool IsBlockedCell(int x, int z) { return B(z * _n + x); }

        /// <summary>
        /// Chiude le celle toccate da ostacoli dinamici (muri nemici): ogni punto è un cerchio di raggio <paramref name="radius"/>.
        /// Sostituisce il disegno precedente. Va richiamato solo quando i muri cambiano.
        /// </summary>
        public void SetObstacles(List<Vec2> centers, float radius)
        {
            Array.Clear(_extra, 0, _extra.Length);
            float reach = radius + CellSize * 0.5f;
            foreach (var c in centers)
            {
                int x0 = IX(c.X - reach), x1 = IX(c.X + reach), z0 = IZ(c.Y - reach), z1 = IZ(c.Y + reach);
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = Cx(x) - c.X, dz = Cz(z) - c.Y;
                        if (Math.Abs(dx) <= reach && Math.Abs(dz) <= reach) _extra[z * _n + x] = true;
                    }
            }
        }

        /// <summary>true se il segmento non attraversa zone impraticabili.</summary>
        public bool LineClear(Vec2 a, Vec2 b)
        {
            float len = Vec2.Distance(a, b);
            int steps = Math.Max(1, (int)(len / 6f));
            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                float px = a.X + (b.X - a.X) * t, pz = a.Y + (b.Y - a.Y) * t;
                if (_map.IsBlockedAt(px, pz) || _extra[IZ(pz) * _n + IX(px)]) return false;
            }
            return true;
        }

        /// <summary>
        /// Prossima tappa per un soldato rimasto incastrato tra le rocce mentre andava verso <paramref name="to"/>: prima il centro
        /// della cella libera più vicina (le celle libere hanno 6 m di margine dagli ostacoli), poi il primo punto del percorso da lì.
        /// </summary>
        public Vec2 Unstick(Vec2 from, Vec2 to)
        {
            NearestFree(from, out int sx, out int sz);
            var c = new Vec2(Cx(sx), Cz(sz));
            if (Vec2.Distance(c, from) > 3f) return c;
            var p = FindPath(c, to);
            return p.Count > 0 ? p[0] : to;
        }

        /// <summary>
        /// Il punto stesso se è praticabile, altrimenti il centro della cella libera più vicina: serve a non mandare ancore e
        /// destinazioni dentro le rocce (prima un reggimento poteva entrarci e i suoi soldati non riuscivano più a raggiungerlo).
        /// </summary>
        /// <summary>Celle raggiungibili da un punto (riempimento a 8 direzioni senza tagliare gli angoli), come fa A*.</summary>
        public bool[] Reachable(Vec2 from)
        {
            var seen = new bool[_n * _n];
            NearestFree(from, out int fx, out int fz);
            var q = new Queue<int>();
            int s0 = fz * _n + fx;
            seen[s0] = true; q.Enqueue(s0);
            while (q.Count > 0)
            {
                int cur = q.Dequeue(), cx = cur % _n, cz = cur / _n;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cx + dx, z = cz + dz;
                        if ((dx == 0 && dz == 0) || x < 0 || z < 0 || x >= _n || z >= _n) continue;
                        int nb = z * _n + x;
                        if (seen[nb] || B(nb)) continue;
                        if (dx != 0 && dz != 0 && (B(cz * _n + x) || B(z * _n + cx))) continue;
                        seen[nb] = true; q.Enqueue(nb);
                    }
            }
            return seen;
        }

        /// <summary>Il punto cade in una cella raggiungibile secondo <see cref="Reachable"/>.</summary>
        public bool ReachableAt(bool[] reach, float x, float z) { return reach[IZ(z) * _n + IX(x)]; }

        public Vec2 FreePoint(Vec2 p)
        {
            if (!_map.IsBlockedAt(p.X, p.Y) && !_extra[IZ(p.Y) * _n + IX(p.X)]) return p;
            NearestFree(p, out int fx, out int fz);
            return new Vec2(Cx(fx), Cz(fz));
        }

        /// <summary>Cella libera più vicina al punto (ricerca ad anelli).</summary>
        void NearestFree(Vec2 p, out int fx, out int fz)
        {
            int cx = IX(p.X), cz = IZ(p.Y);
            if (!B(cz * _n + cx)) { fx = cx; fz = cz; return; }
            for (int r = 1; r < _n; r++)
            {
                float best = float.MaxValue; fx = -1; fz = -1;
                for (int dz = -r; dz <= r; dz++)
                    for (int ddx = -r; ddx <= r; ddx++)
                    {
                        if (Math.Max(Math.Abs(ddx), Math.Abs(dz)) != r) continue;
                        int dx = _mirror ? -ddx : ddx;
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= _n || z >= _n || B(z * _n + x)) continue;
                        float d = (Cx(x) - p.X) * (Cx(x) - p.X) + (Cz(z) - p.Y) * (Cz(z) - p.Y);
                        if (d < best) { best = d; fx = x; fz = z; }
                    }
                if (fx >= 0) return;
            }
            fx = cx; fz = cz;
        }

        // Indice usato per rompere i pareggi nello heap: specchiato in x per la squadra a est
        int TieKey(int node) { return _mirror ? (node / _n) * _n + (_n - 1 - node % _n) : node; }

        void Push(float f, int node)
        {
            long key = ((long)BitConverter.SingleToInt32Bits(f) << 32) | (uint)TieKey(node);
            _heap.Add(key);
            int i = _heap.Count - 1;
            while (i > 0)
            {
                int p = (i - 1) / 2;
                if (_heap[p] <= _heap[i]) break;
                long t = _heap[p]; _heap[p] = _heap[i]; _heap[i] = t;
                i = p;
            }
        }

        int Pop(out float f)
        {
            long top = _heap[0];
            long last = _heap[_heap.Count - 1];
            _heap.RemoveAt(_heap.Count - 1);
            if (_heap.Count > 0)
            {
                _heap[0] = last;
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < _heap.Count && _heap[l] < _heap[m]) m = l;
                    if (r < _heap.Count && _heap[r] < _heap[m]) m = r;
                    if (m == i) break;
                    long t = _heap[m]; _heap[m] = _heap[i]; _heap[i] = t;
                    i = m;
                }
            }
            f = BitConverter.Int32BitsToSingle((int)(top >> 32));
            return TieKey((int)(top & 0xFFFFFFFF));
        }

        /// <summary>
        /// Percorso da <paramref name="from"/> a <paramref name="to"/> come elenco di punti da raggiungere in ordine
        /// (l'ultimo è la destinazione, spostata sul punto libero più vicino se cade in una zona impraticabile).
        /// </summary>
        public List<Vec2> FindPath(Vec2 from, Vec2 to)
        {
            var path = new List<Vec2>();
            int tx, tz;
            NearestFree(to, out tx, out tz);
            var goal = B(IZ(to.Y) * _n + IX(to.X)) ? new Vec2(Cx(tx), Cz(tz)) : to;
            if (LineClear(from, goal)) { path.Add(goal); return path; }

            int sx, sz;
            NearestFree(from, out sx, out sz);
            int start = sz * _n + sx, end = tz * _n + tx;
            _gen++;
            _heap.Clear();
            _g[start] = 0f; _parent[start] = -1; _stamp[start] = _gen;
            Push(Heuristic(sx, sz, tx, tz), start);
            bool found = false;
            while (_heap.Count > 0)
            {
                int cur = Pop(out float fcur);
                int cx = cur % _n, cz = cur / _n;
                if (cur == end) { found = true; break; }
                if (fcur - Heuristic(cx, cz, tx, tz) > _g[cur] + 1e-3f) continue; // voce superata
                for (int dz = -1; dz <= 1; dz++)
                    for (int ddx = -1; ddx <= 1; ddx++)
                    {
                        if (ddx == 0 && dz == 0) continue;
                        int dx = _mirror ? -ddx : ddx;
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= _n || z >= _n || B(z * _n + x)) continue;
                        // Niente angoli tagliati attraverso le montagne
                        if (dx != 0 && dz != 0 && (B(cz * _n + x) || B(z * _n + cx))) continue;
                        float step = (dx != 0 && dz != 0) ? 1.4142f : 1f;
                        float dh = _map.HeightAt(Cx(x), Cz(z)) - _map.HeightAt(Cx(cx), Cz(cz));
                        float grade = Math.Abs(dh) / (CellSize * step);
                        float cost = step * (1f + 2.5f * grade);
                        int nb = z * _n + x;
                        float ng = _g[cur] + cost;
                        if (_stamp[nb] == _gen && _g[nb] <= ng) continue;
                        _stamp[nb] = _gen; _g[nb] = ng; _parent[nb] = cur;
                        Push(ng + Heuristic(x, z, tx, tz), nb);
                    }
            }
            if (!found) { path.Add(goal); return path; } // irraggiungibile: ci prova in linea retta

            var cells = new List<Vec2>();
            for (int c = end; c >= 0; c = _parent[c]) cells.Add(new Vec2(Cx(c % _n), Cz(c / _n)));
            cells.Reverse();
            cells.Add(goal);

            // Accorcia: da ogni punto salta al più lontano raggiungibile in linea retta
            var cur2 = from;
            int i0 = 0;
            while (i0 < cells.Count)
            {
                int far = i0;
                for (int k = cells.Count - 1; k > i0; k--)
                    if (LineClear(cur2, cells[k])) { far = k; break; }
                path.Add(cells[far]);
                cur2 = cells[far];
                i0 = far + 1;
            }
            return path;
        }

        static float Heuristic(int x, int z, int tx, int tz)
        {
            int dx = Math.Abs(x - tx), dz = Math.Abs(z - tz);
            return Math.Max(dx, dz) + 0.4142f * Math.Min(dx, dz);
        }
    }
}
