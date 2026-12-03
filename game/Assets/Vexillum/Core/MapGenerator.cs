using System;
using System.Collections.Generic;

namespace Vexillum.Core
{
    public sealed class RegionDef
    {
        public int Id;
        public string Name;
        public RegionKind Kind;
        /// <summary>Posizione del nodo (e seme della cella di Voronoi), in metri, origine al centro della mappa.</summary>
        public float X, Z;
        public int[] Neighbors = Array.Empty<int>();
        /// <summary>Squadra di cui è la capitale, -1 se nessuna.</summary>
        public int CapitalOf = -1;
    }

    /// <summary>
    /// Mappa del prototipo: rettangolo piatto diviso in regioni (celle di Voronoi dei nodi).
    /// </summary>
    public sealed class MapDefinition
    {
        public int Seed;
        public float Width, Height;
        public RegionDef[] Regions = Array.Empty<RegionDef>();
        /// <summary>Indice della regione capitale per ogni squadra.</summary>
        public int[] Capitals = Array.Empty<int>();

        /// <summary>Regione che contiene il punto (nodo più vicino).</summary>
        public int RegionAt(float x, float z)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < Regions.Length; i++)
            {
                float dx = Regions[i].X - x, dz = Regions[i].Z - z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
    }

    public static class MapGenerator
    {
        static readonly string[] NamePool =
        {
            "Valbruna", "Roccafosca", "Pietralta", "Borgoscuro", "Querceta", "Fontalba", "Campogrande", "Selvapiana",
            "Castelrame", "Torrevetra", "Acquaserena", "Piandoro", "Vallefonda", "Colleferrato", "Rivabianca", "Monteluce",
            "Brugheria", "Castagneto", "Guadoalto", "Prataverde", "Serralunga", "Ventamara", "Sassonero", "Lagobruno",
            "Cerreto", "Faggeta", "Poggiorosso", "Mulinaccio", "Ferraia", "Spinaccia", "Ronchetto", "Ponteselva",
            "Valdicorvo", "Orsaia", "Gualdrata", "Cavanella", "Montebrado", "Pietrafranca", "Ripalta", "Querciolo",
        };

        /// <summary>
        /// Genera la mappa. Con 2 squadre la mappa è simmetrica rispetto al centro (equa per l'1 contro 1).
        /// </summary>
        public static MapDefinition Generate(int seed, int teams = 2, float size = GameRules.MapSize, int grid = GameRules.RegionGrid)
        {
            if (teams < 1 || teams > 4) throw new ArgumentOutOfRangeException(nameof(teams));
            var rng = new Rng((ulong)seed);
            int n = grid * grid;
            var xs = new float[n];
            var zs = new float[n];
            float cell = size / grid;
            float half = size * 0.5f;
            bool symmetric = teams == 2;

            for (int i = 0; i < n; i++)
            {
                int gx = i % grid, gz = i / grid;
                float cx = -half + (gx + 0.5f) * cell;
                float cz = -half + (gz + 0.5f) * cell;
                int mirror = n - 1 - i;
                if (symmetric && mirror < i)
                {
                    xs[i] = -xs[mirror];
                    zs[i] = -zs[mirror];
                    continue;
                }
                if (symmetric && mirror == i)
                {
                    xs[i] = 0f; zs[i] = 0f;
                    continue;
                }
                xs[i] = cx + rng.Range(-0.3f, 0.3f) * cell;
                zs[i] = cz + rng.Range(-0.3f, 0.3f) * cell;
            }

            var map = new MapDefinition { Seed = seed, Width = size, Height = size, Regions = new RegionDef[n] };
            for (int i = 0; i < n; i++)
                map.Regions[i] = new RegionDef { Id = i, X = xs[i], Z = zs[i] };

            ComputeNeighbors(map, 200);

            // Capitali: la regione più vicina a ciascun angolo.
            float c = size * 0.4f;
            float[,] corners = { { -c, -c }, { c, c }, { -c, c }, { c, -c } };
            map.Capitals = new int[teams];
            for (int t = 0; t < teams; t++)
            {
                int r = map.RegionAt(corners[t, 0], corners[t, 1]);
                map.Capitals[t] = r;
                map.Regions[r].CapitalOf = t;
                map.Regions[r].Kind = RegionKind.Rocca;
            }

            // Tipi dei nodi: proporzioni fisse, mescolate; con la simmetria si assegna solo la prima metà
            // (centro compreso) e la metà speculare la copia.
            int free = 0;
            for (int i = 0; i < n; i++)
            {
                if (map.Regions[i].CapitalOf >= 0) continue;
                if (symmetric && n - 1 - i < i) continue;
                free++;
            }
            var kinds = new List<RegionKind>();
            int villages = (int)Math.Round(free * 0.40), mills = (int)Math.Round(free * 0.25), mines = (int)Math.Round(free * 0.20);
            for (int i = 0; i < villages; i++) kinds.Add(RegionKind.Villaggio);
            for (int i = 0; i < mills; i++) kinds.Add(RegionKind.Segheria);
            for (int i = 0; i < mines; i++) kinds.Add(RegionKind.Miniera);
            while (kinds.Count < free) kinds.Add(RegionKind.Rocca);
            if (!kinds.Contains(RegionKind.Rocca) && kinds.Count > 0) kinds[kinds.Count - 1] = RegionKind.Rocca;
            for (int i = kinds.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                var tmp = kinds[i]; kinds[i] = kinds[j]; kinds[j] = tmp;
            }
            int k = 0;
            for (int i = 0; i < n; i++)
            {
                if (map.Regions[i].CapitalOf >= 0) continue;
                int mirror = n - 1 - i;
                if (symmetric && mirror < i && map.Regions[mirror].CapitalOf < 0)
                {
                    map.Regions[i].Kind = map.Regions[mirror].Kind;
                    continue;
                }
                map.Regions[i].Kind = kinds[k++ % kinds.Count];
            }

            // Ogni capitale deve avere almeno un villaggio confinante.
            foreach (int cap in map.Capitals)
            {
                bool hasVillage = false;
                foreach (int nb in map.Regions[cap].Neighbors)
                    if (map.Regions[nb].Kind == RegionKind.Villaggio && map.Regions[nb].CapitalOf < 0) hasVillage = true;
                if (!hasVillage)
                {
                    foreach (int nb in map.Regions[cap].Neighbors)
                    {
                        if (map.Regions[nb].CapitalOf >= 0) continue;
                        map.Regions[nb].Kind = RegionKind.Villaggio;
                        if (symmetric) map.Regions[n - 1 - nb].Kind = RegionKind.Villaggio;
                        break;
                    }
                }
            }

            // Nomi
            var names = new List<string>(NamePool);
            for (int i = names.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                var tmp = names[i]; names[i] = names[j]; names[j] = tmp;
            }
            for (int i = 0; i < n; i++)
                map.Regions[i].Name = i < names.Count ? names[i] : "Regione " + (i + 1);

            return map;
        }

        /// <summary>Adiacenze calcolate rasterizzando le celle di Voronoi su una griglia.</summary>
        static void ComputeNeighbors(MapDefinition map, int res)
        {
            int n = map.Regions.Length;
            var owner = new int[res * res];
            float half = map.Width * 0.5f;
            float step = map.Width / res;
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                    owner[y * res + x] = map.RegionAt(-half + (x + 0.5f) * step, -half + (y + 0.5f) * step);

            var sets = new HashSet<int>[n];
            for (int i = 0; i < n; i++) sets[i] = new HashSet<int>();
            for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    int a = owner[y * res + x];
                    if (x + 1 < res)
                    {
                        int b = owner[y * res + x + 1];
                        if (a != b) { sets[a].Add(b); sets[b].Add(a); }
                    }
                    if (y + 1 < res)
                    {
                        int b = owner[(y + 1) * res + x];
                        if (a != b) { sets[a].Add(b); sets[b].Add(a); }
                    }
                }
            for (int i = 0; i < n; i++)
            {
                var list = new List<int>(sets[i]);
                list.Sort();
                map.Regions[i].Neighbors = list.ToArray();
            }
        }

        /// <summary>
        /// Regioni collegate alla capitale di una squadra attraverso regioni possedute da quella squadra.
        /// </summary>
        public static void ComputeConnected(MapDefinition map, int[] owners, int team, bool[] result)
        {
            for (int i = 0; i < result.Length; i++) result[i] = false;
            if (team < 0 || team >= map.Capitals.Length) return;
            int cap = map.Capitals[team];
            if (owners[cap] != team) return;
            var stack = new Stack<int>();
            stack.Push(cap);
            result[cap] = true;
            while (stack.Count > 0)
            {
                int r = stack.Pop();
                foreach (int nb in map.Regions[r].Neighbors)
                {
                    if (result[nb] || owners[nb] != team) continue;
                    result[nb] = true;
                    stack.Push(nb);
                }
            }
        }
    }
}
