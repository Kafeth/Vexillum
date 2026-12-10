using System;
using System.Collections.Generic;

namespace Vexillum.Core
{
    /// <summary>
    /// Mappe disegnate e scolpite (vedi <see cref="MapSculpt"/>): ognuna è descritta solo nella metà ovest (x &lt; 0) e specchiata
    /// sull'asse x = 0, quindi giacimenti, alture, passi e acqua sono identici per i due lati. Lato 1400 m (da −700 a +700),
    /// griglia di 7 m. Le basi non stanno per forza una di fronte all'altra: ci sono golfi, stretti, catene da aggirare,
    /// valichi stretti e alture da cui si vede e si colpisce chi sta sotto.
    /// </summary>
    public static class MapLibrary
    {
        public const string ValleDelFalco = "valle-del-falco";
        public const string PassoDelCorvo = "passo-del-corvo";
        public const string Altopiano = "altopiano";
        public const string TreStrade = "tre-strade";
        public const string Anello = "anello";
        public const string RocceSparse = "rocce-sparse";
        public const string Golfo = "golfo";
        public const string Stretto = "stretto";
        public const string Fiume = "fiume";
        public const string Laghi = "laghi";

        public const float MapSize = 1400f;
        public const int MapGrid = 200;

        sealed class Design
        {
            public string Id, Name, Description;
            public Func<MapSculpt> Make;
            /// <summary>Basi del lato ovest per 1, 2, 3 e 4 giocatori per lato.</summary>
            public Vec2[][] Starts;
            public Vec2 Battle = new Vec2(-110f, 0f);
        }

        static Vec2 P(float x, float z) { return new Vec2(x, z); }
        static float[] L(params float[] v) { return v; }

        static readonly Design[] Designs = BuildDesigns();

        static TerrainMap[] _all;
        static readonly Dictionary<string, TerrainMap> _cache = new Dictionary<string, TerrainMap>();

        /// <summary>Le mappe 1 contro 1, nell'ordine del menu.</summary>
        public static TerrainMap[] All
        {
            get
            {
                if (_all == null)
                {
                    var list = new TerrainMap[Designs.Length];
                    for (int i = 0; i < Designs.Length; i++) list[i] = Get(Designs[i].Id, 1);
                    _all = list;
                }
                return _all;
            }
        }

        public static TerrainMap Get(string id) { return Get(id, 1); }

        /// <summary>
        /// Mappa per <paramref name="perSide"/> giocatori per lato (1–4). Stesso disegno; le basi di un lato stanno nella metà ovest,
        /// specchiate a est, ognuna su uno spiazzo piano con legno e oro vicini. Posizioni a coppie: indice 2k ovest e 2k+1 est.
        /// </summary>
        public static TerrainMap Get(string id, int perSide)
        {
            perSide = Math.Max(1, Math.Min(4, perSide));
            string key = id + "#" + perSide;
            lock (_cache)
            {
                if (_cache.TryGetValue(key, out var m)) return m;
                Design d = null;
                foreach (var x in Designs) if (x.Id == id) d = x;
                if (d == null) throw new ArgumentException("Mappa sconosciuta: " + id);
                m = d.Make().Build(d.Id, d.Name, d.Description, MapSize, MapGrid, d.Starts[perSide - 1], d.Battle);
                _cache[key] = m;
                return m;
            }
        }

        static Design[] BuildDesigns()
        {
            var list = new List<Design>();

            // ── Valle del Falco: una valle tra due catene, con valli nascoste dietro i passi e la Rocca al centro ──
            list.Add(new Design
            {
                Id = ValleDelFalco, Name = "Valle del Falco",
                Description = "Una valle tra due catene. Dietro i passi stretti ci sono valli nascoste con l'oro; al centro la Rocca, un'altura con due sole rampe.",
                Battle = new Vec2(-120f, -260f),
                Starts = new[] { new[] { P(-540, 40) }, new[] { P(-540, -170), P(-520, 230) }, new[] { P(-560, -320), P(-500, 30), P(-560, 360) }, new[] { P(-590, -400), P(-430, -140), P(-430, 190), P(-590, 440) } },
                Make = () => new MapSculpt(101u).Base(4f, 260f)
                    .Range(62f, 85f, L(-720, -480, -470, -420, -230, -470, 0, -400), 0.38f, 30f, 6f, 0.9f, 34f, 5f)
                    .Range(62f, 85f, L(-720, 520, -500, 460, -260, 520, 0, 450), 0.55f, 32f, 6f)
                    .Range(34f, 60f, L(-300, -440, -255, -270), 0.5f, 26f, 8f)
                    .Plateau(0f, 30f, 150f, 16f, 160f, 42f, 205f, 42f)
                    .Plateau(-330f, 270f, 70f, 12f, 290f, 34f)
                    .Hill(-330f, 120f, 70f, 9f).Hill(-170f, -170f, 60f, 10f).Hill(-450f, -240f, 70f, 7f)
                    .Rocks(-130f, 300f, 90f, 60f, 0.5f)
                    .Deposit(DepositKind.Oro, -60f, 20f).Deposit(DepositKind.Oro, -370f, -600f).Deposit(DepositKind.Legno, -170f, -610f)
                    .Deposit(DepositKind.Legno, -420f, 630f).Deposit(DepositKind.Oro, -150f, 610f).Deposit(DepositKind.Oro, -330f, 270f)
                    .Extra(20),
            });

            // ── Passo del Corvo: una catena sull'asse da un bordo all'altro, tre valichi; quello centrale è una gola sorvegliata ──
            list.Add(new Design
            {
                Id = PassoDelCorvo, Name = "Passo del Corvo",
                Description = "Una catena divide la mappa da un bordo all'altro. Si passa dalla gola centrale, stretta e dominata da due alture, o dai due valichi larghi ai lati.",
                Starts = new[] { new[] { P(-540, 0) }, new[] { P(-540, -210), P(-540, 210) }, new[] { P(-550, -380), P(-520, 0), P(-550, 380) }, new[] { P(-570, -470), P(-450, -160), P(-450, 160), P(-570, 470) } },
                Battle = new Vec2(-150f, 0f),
                Make = () => new MapSculpt(202u).Base(4.5f, 240f)
                    .Range(95f, 95f, L(0, -760, 0, 760), 0.5f, 24f, 9f, 0.17f, 46f, 5f, 0.83f, 46f, 5f)
                    .Plateau(-150f, -95f, 62f, 15f, 180f, 30f)
                    .Plateau(-150f, 105f, 52f, 13f, 200f, 28f)
                    .Range(36f, 58f, L(-430, -300, -270, -230, -230, -150), 0.2f, 22f, 6f)
                    .Range(36f, 58f, L(-430, 320, -290, 250))
                    .Hill(-330f, 0f, 80f, 8f).Hill(-250f, -470f, 80f, 12f).Hill(-260f, 480f, 70f, 11f)
                    .Rocks(-560f, 520f, 120f, 90f, 0.45f)
                    .Deposit(DepositKind.Oro, -150f, -95f).Deposit(DepositKind.Oro, -120f, -330f).Deposit(DepositKind.Oro, -120f, 330f)
                    .Deposit(DepositKind.Legno, -230f, 0f).Deposit(DepositKind.Legno, -150f, -560f).Deposit(DepositKind.Legno, -150f, 560f)
                    .Extra(20),
            });

            // ── Altopiano: un grande tavolato al centro, sei rampe in tutto; le basi stanno in basso, ai lati ──
            list.Add(new Design
            {
                Id = Altopiano, Name = "Altopiano",
                Description = "Un grande tavolato al centro con l'oro migliore, raggiungibile solo da tre rampe per lato. Chi lo tiene vede tutta la pianura; da sotto non si vede chi c'è sopra.",
                Starts = new[] { new[] { P(-560, -230) }, new[] { P(-560, -300), P(-540, 260) }, new[] { P(-580, -440), P(-560, 0), P(-560, 440) }, new[] { P(-600, -500), P(-560, -170), P(-560, 170), P(-600, 500) } },
                Battle = new Vec2(-200f, -400f),
                Make = () => new MapSculpt(303u).Base(3.5f, 230f)
                    .Plateau(0f, 0f, 300f, 24f, 140f, 42f, 180f, 30f, 225f, 42f)
                    .Plateau(-430f, 200f, 85f, 12f, 0f, 34f)
                    .Plateau(-300f, -520f, 70f, 14f, 90f, 30f)
                    .Hill(-110f, -110f, 60f, 7f).Hill(-120f, 150f, 50f, 6f)
                    .Rocks(-60f, 20f, 90f, 130f, 0.35f, 40f)
                    .Range(44f, 70f, L(-720, 620, -520, 560, -360, 640))
                    .Hill(-380f, -340f, 70f, -3f)
                    .Deposit(DepositKind.Oro, -150f, -30f).Deposit(DepositKind.Oro, -170f, 120f).Deposit(DepositKind.Oro, -60f, -220f)
                    .Deposit(DepositKind.Legno, -430f, 200f).Deposit(DepositKind.Oro, -300f, -520f)
                    .Extra(20),
            });

            // ── Tre Strade: due catene ondulate da est a ovest fanno tre corsie, collegate da pochi passi ──
            list.Add(new Design
            {
                Id = TreStrade, Name = "Tre Strade",
                Description = "Due catene tagliano la mappa in tre corsie. Pochi passi stretti le collegano: si spinge al centro o si aggira lungo le corsie esterne.",
                Starts = new[] { new[] { P(-570, 0) }, new[] { P(-580, -380), P(-580, 380) }, new[] { P(-580, -440), P(-570, 0), P(-580, 440) }, new[] { P(-600, -470), P(-560, -90), P(-560, 160), P(-600, 500) } },
                Make = () => new MapSculpt(404u).Base(3.5f, 220f)
                    .Range(48f, 75f, L(-500, -200, -360, -250, -160, -180, 0, -230), 0.3f, 30f, 6f, 0.85f, 26f, 7f)
                    .Range(48f, 75f, L(-500, 230, -330, 190, -150, 260, 0, 210), 0.15f, 30f, 6f, 0.62f, 28f, 7f)
                    .Hill(-200f, 0f, 70f, 13f).Hill(-300f, -430f, 70f, 11f).Hill(-300f, 450f, 60f, 10f)
                    .Plateau(-120f, -430f, 60f, 14f, 0f, 30f, 180f, 30f)
                    .Rocks(-80f, 420f, 70f, 90f, 0.5f)
                    .Deposit(DepositKind.Oro, -120f, -430f).Deposit(DepositKind.Oro, -200f, 0f).Deposit(DepositKind.Legno, -420f, -560f)
                    .Deposit(DepositKind.Legno, -400f, 580f).Deposit(DepositKind.Oro, -60f, 600f)
                    .Extra(20),
            });

            // ── L'Anello: un massiccio al centro e un anello di alture e rocce; nessuna strada dritta ──
            list.Add(new Design
            {
                Id = Anello, Name = "L'Anello",
                Description = "Un massiccio impraticabile al centro, circondato da alture e rocce: si gira attorno a nord o a sud, e chi prende le alture vede arrivare l'aggiramento.",
                Starts = new[] { new[] { P(-560, 60) }, new[] { P(-560, -200), P(-560, 260) }, new[] { P(-570, -380), P(-560, 40), P(-570, 420) }, new[] { P(-590, -480), P(-520, -170), P(-520, 170), P(-590, 480) } },
                Battle = new Vec2(-150f, -380f),
                Make = () => new MapSculpt(505u).Base(4f, 240f)
                    .Hill(0f, 0f, 170f, 120f)
                    .Plateau(-250f, -250f, 75f, 17f, 200f, 32f, 45f, 30f)
                    .Plateau(-250f, 270f, 70f, 16f, 160f, 32f, 300f, 30f)
                    .Rocks(-300f, 20f, 60f, 110f, 0.55f)
                    .Hill(-140f, -480f, 80f, 10f).Hill(-150f, 470f, 80f, 9f)
                    .Range(40f, 65f, L(-720, -620, -520, -560))
                    .Deposit(DepositKind.Oro, -250f, -250f).Deposit(DepositKind.Oro, -250f, 270f).Deposit(DepositKind.Oro, -60f, -330f)
                    .Deposit(DepositKind.Oro, -60f, 330f).Deposit(DepositKind.Legno, -420f, 0f)
                    .Extra(20),
            });

            // ── Rocce Sparse: un dedalo di pinnacoli e piccoli tavolati, sentieri stretti dappertutto ──
            list.Add(new Design
            {
                Id = RocceSparse, Name = "Rocce Sparse",
                Description = "Un dedalo di pinnacoli e piccoli tavolati: molti sentieri stretti, imboscate e alture da prendere. Le basi stanno negli angoli.",
                Starts = new[] { new[] { P(-540, -420) }, new[] { P(-560, -470), P(-560, 300) }, new[] { P(-580, -500), P(-560, -60), P(-560, 450) }, new[] { P(-600, -530), P(-560, -220), P(-560, 160), P(-600, 500) } },
                Battle = new Vec2(-130f, -200f),
                Make = () => new MapSculpt(606u).Base(4f, 200f).Warp(30f, 160f)
                    .Rocks(-300f, 0f, 420f, 700f, 0.62f, 60f)
                    .Plateau(-250f, -180f, 55f, 13f, 180f, 26f)
                    .Plateau(-120f, 240f, 60f, 15f, 270f, 26f, 90f, 26f)
                    .Plateau(-400f, 300f, 50f, 12f, 0f, 26f)
                    .Hill(-80f, -420f, 70f, 8f)
                    .Clearing(-110f, -200f).Clearing(-380f, -140f).Clearing(-300f, 120f)
                    .Deposit(DepositKind.Oro, -250f, -180f).Deposit(DepositKind.Oro, -120f, 240f).Deposit(DepositKind.Legno, -400f, 300f)
                    .Extra(22),
            });

            // ── Il Golfo: il mare entra da nord fino al centro; le basi si guardano sull'acqua ma per terra devono girare attorno ──
            list.Add(new Design
            {
                Id = Golfo, Name = "Il Golfo",
                Description = "Il mare entra da un bordo fino al centro della mappa. Le basi si guardano sull'acqua, ma per terra si gira in fondo al golfo; una lingua di sabbia stretta lo attraversa a metà.",
                Starts = new[] { new[] { P(-330, -400) }, new[] { P(-360, -470), P(-480, -110) }, new[] { P(-330, -520), P(-520, -250), P(-470, 120) }, new[] { P(-300, -540), P(-520, -380), P(-540, -50), P(-480, 260) } },
                Battle = new Vec2(-200f, 300f),
                Make = () => new MapSculpt(707u).Base(4f, 240f)
                    .Water(0f, -800f, 0f, -560f, 150f).Lake(0f, -430f, 180f).Lake(-30f, -260f, 140f).Water(0f, -260f, 0f, -110f, 90f)
                    .Sandbar(-160f, -250f, 0f, -250f, 10f)
                    .Plateau(-170f, 40f, 62f, 14f, 120f, 30f, 240f, 30f)
                    .Range(55f, 80f, L(-720, 300, -480, 260, -330, 330), 0.85f, 30f, 6f)
                    .Range(40f, 65f, L(-160, 520, -40, 440))
                    .Hill(-560f, -560f, 90f, 12f).Hill(-300f, 120f, 60f, 8f).Hill(-420f, 480f, 80f, 10f)
                    .Rocks(-600f, 560f, 100f, 100f, 0.5f)
                    .Deposit(DepositKind.Oro, -170f, 40f).Deposit(DepositKind.Oro, -100f, 260f).Deposit(DepositKind.Legno, -560f, -560f)
                    .Deposit(DepositKind.Oro, -560f, 620f).Deposit(DepositKind.Legno, -250f, 600f)
                    .Extra(20),
            });

            // ── Lo Stretto: un braccio di mare divide la mappa; si passa da due istmi e da un guado di sabbia ──
            list.Add(new Design
            {
                Id = Stretto, Name = "Lo Stretto",
                Description = "Un braccio di mare taglia la mappa da un bordo all'altro. Si passa solo dai due istmi, stretti e dominati da alture, o dal guado di sabbia in mezzo.",
                Starts = new[] { new[] { P(-520, 0) }, new[] { P(-530, -230), P(-530, 230) }, new[] { P(-540, -400), P(-500, 0), P(-540, 400) }, new[] { P(-560, -480), P(-470, -160), P(-470, 160), P(-560, 480) } },
                Battle = new Vec2(-170f, 330f),
                Make = () => new MapSculpt(808u).Base(4f, 240f)
                    .Water(0f, -800f, 0f, -620f, 140f).Lake(0f, -500f, 105f).Water(0f, -240f, 0f, -120f, 80f).Lake(-20f, -20f, 115f).Lake(0f, 170f, 85f).Lake(0f, 470f, 110f).Water(0f, 600f, 0f, 800f, 150f)
                    .Sandbar(-120f, -10f, 0f, -10f, 9f)
                    .Plateau(-170f, -330f, 50f, 13f, 200f, 28f)
                    .Plateau(-170f, 320f, 48f, 13f, 160f, 28f)
                    .Hill(-330f, -560f, 80f, 10f).Hill(-330f, 560f, 80f, 10f).Hill(-300f, 0f, 70f, 7f)
                    .Range(40f, 70f, L(-440, -320, -300, -200), 0.6f, 22f, 6f)
                    .Rocks(-620f, -600f, 90f, 90f, 0.5f)
                    .Deposit(DepositKind.Oro, -170f, -330f).Deposit(DepositKind.Oro, -170f, 320f).Deposit(DepositKind.Oro, -150f, 80f)
                    .Deposit(DepositKind.Legno, -300f, 0f).Deposit(DepositKind.Legno, -400f, -600f)
                    .Extra(20),
            });

            // ── Il Fiume: un fiume profondo scorre sull'asse con quattro guadi; un affluente e un lago per lato ──
            list.Add(new Design
            {
                Id = Fiume, Name = "Il Fiume",
                Description = "Un fiume profondo divide la mappa e si passa solo da quattro guadi. Un affluente con il suo guado e un lago per lato chiudono le strade dirette.",
                Starts = new[] { new[] { P(-530, 220) }, new[] { P(-540, -260), P(-540, 280) }, new[] { P(-560, -440), P(-520, -40), P(-560, 400) }, new[] { P(-580, -500), P(-520, -190), P(-520, 160), P(-580, 480) } },
                Battle = new Vec2(-160f, 180f),
                Make = () => new MapSculpt(909u).Base(3.5f, 230f)
                    .River(40f, L(0, -760, 0, 760), 0.13f, 40f, 0.4f, 34f, 0.64f, 34f, 0.88f, 40f)
                    .River(22f, L(-720, -380, -600, -300, -470, -310, -340, -220, -200, -200, -90, -130, 0, -120), 0.38f, 30f)
                    .Lake(-360f, 80f, 85f)
                    .Plateau(-150f, 30f, 60f, 13f, 200f, 28f, 90f, 26f)
                    .Hill(-280f, -500f, 90f, 12f).Hill(-250f, 430f, 80f, 10f).Hill(-560f, -60f, 70f, 7f)
                    .Range(45f, 70f, L(-720, 640, -500, 600, -380, 660))
                    .Deposit(DepositKind.Oro, -150f, 30f).Deposit(DepositKind.Oro, -120f, -420f).Deposit(DepositKind.Legno, -360f, 220f)
                    .Deposit(DepositKind.Oro, -100f, 560f)
                    .Extra(20),
            });

            // ── I Laghi: laghi sparsi lasciano corridoi stretti tra le rive; colline e un'altura sul corridoio centrale ──
            list.Add(new Design
            {
                Id = Laghi, Name = "I Laghi",
                Description = "Laghi sparsi lasciano tra le rive corridoi stretti e qualche lingua di sabbia. Un'altura sorveglia la strada di mezzo.",
                Starts = new[] { new[] { P(-560, -330) }, new[] { P(-570, -380), P(-560, 250) }, new[] { P(-580, -470), P(-560, -60), P(-560, 420) }, new[] { P(-600, -530), P(-560, -230), P(-560, 150), P(-590, 480) } },
                Battle = new Vec2(-130f, 420f),
                Make = () => new MapSculpt(1010u).Base(4f, 230f)
                    .Lake(-300f, -60f, 125f).Lake(-150f, 230f, 105f).Lake(-430f, 380f, 90f).Lake(-120f, -360f, 115f).Lake(0f, 40f, 95f)
                    .Lake(-360f, -560f, 75f).Lake(-560f, 180f, 55f)
                    .Sandbar(-300f, -60f, -300f, 70f, 9f)
                    .Plateau(-180f, -130f, 50f, 12f, 180f, 26f, 0f, 24f)
                    .Hill(-520f, 80f, 70f, 9f).Hill(-260f, 500f, 80f, 11f).Hill(-60f, 560f, 70f, 9f)
                    .Rocks(-620f, 600f, 90f, 80f, 0.5f)
                    .Deposit(DepositKind.Oro, -180f, -130f).Deposit(DepositKind.Oro, -60f, 230f).Deposit(DepositKind.Legno, -430f, 230f)
                    .Deposit(DepositKind.Oro, -220f, -560f)
                    .Extra(20),
            });

            return list.ToArray();
        }
    }
}
