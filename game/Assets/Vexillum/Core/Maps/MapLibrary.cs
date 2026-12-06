using System;
using System.Collections.Generic;

namespace Vexillum.Core
{
    /// <summary>
    /// Mappe 1 contro 1 progettate a mano. Ogni mappa è descritta solo nella metà ovest (x &lt; 0) e specchiata
    /// sull'asse x = 0: giacimenti, alture, valli e montagne sono identici per i due lati, a parità di distanza.
    /// Le coordinate sono in metri; la mappa misura 1000 m per lato (da −500 a +500); oltre ai giacimenti disegnati a mano ne vengono aggiunti altri in posti validi.
    /// </summary>
    public static class MapLibrary
    {
        public const string ValleDelFalco = "valle-del-falco";
        public const string PassoDelCorvo = "passo-del-corvo";
        public const string Altopiano = "altopiano";
        public const string TreStrade = "tre-strade";
        public const string Anello = "anello";
        public const string RocceSparse = "rocce-sparse";

        static TerrainMap[] _all;

        public static TerrainMap[] All
        {
            get
            {
                if (_all == null) _all = new[] { BuildValle(), BuildPasso(), BuildAltopiano(), BuildTreStrade(), BuildAnello(), BuildRocceSparse() };
                return _all;
            }
        }

        public static TerrainMap Get(string id)
        {
            foreach (var m in All) if (m.Id == id) return m;
            throw new ArgumentException("Mappa sconosciuta: " + id);
        }

        /// <summary>
        /// Valle del Falco: due basi su terrazze alte, una valle centrale ampia attraversata dalla linea di mezzeria,
        /// due creste montuose a V che la chiudono a nord e a sud lasciando un corridoio. Una collina sull'asse domina il centro.
        /// </summary>
        static TerrainMap BuildValle()
        {
            var b = new TerrainBuilder();
            b.Mesa(-386f, 0f, 121f, 10f);                        // terrazza di partenza
            b.Hill(-178f, 0f, 79f, -7f);                        // la valle si apre verso il centro
            b.Ridge(-236f, -357f, -21f, -186f, 41f, 80f);        // cresta nord (impraticabile al centro)
            b.Ridge(-236f, 357f, -21f, 186f, 41f, 80f);          // cresta sud
            b.Hill(-164f, -86f, 46f, 18f);                      // alture di guardia sul corridoio
            b.Hill(-164f, 86f, 46f, 18f);
            b.Hill(0f, 0f, 50f, 14f);                            // collina centrale sull'asse
            b.Deposit(DepositKind.Legno, -436f, -79f);
            b.Deposit(DepositKind.Legno, -436f, 79f);
            b.Deposit(DepositKind.Oro, -336f, -121f);
            b.Deposit(DepositKind.Oro, -336f, 121f);
            b.Deposit(DepositKind.Legno, -171f, -136f);          // legno sulle alture di guardia
            b.Deposit(DepositKind.Legno, -171f, 136f);
            b.Deposit(DepositKind.Oro, 0f, 0f);                  // oro centrale sulla collina, conteso
            b.Deposit(DepositKind.Legno, -371f, -186f);          // punti di rete: più giacimenti, ciascuno con resa bassa
            b.Deposit(DepositKind.Legno, -371f, 186f);
            b.Deposit(DepositKind.Legno, -43f, -121f);
            b.Deposit(DepositKind.Legno, -43f, 121f);
            b.Deposit(DepositKind.Oro, -93f, -50f);
            b.Deposit(DepositKind.Oro, -93f, 50f);
            b.Deposit(DepositKind.Oro, -271f, 0f);
            b.AutoDeposits(13, 55f, 11u);
            return b.Build(ValleDelFalco, "Valle del Falco",
                "Due terrazze, una valle ampia e due creste a V. Il centro dà oro a chi tiene la collina.",
                1000f, 100, -380f, 0f);
        }

        /// <summary>
        /// Passo del Corvo: un massiccio impraticabile spezza la mappa lungo l'asse; si passa dal valico centrale stretto
        /// o dai due sentieri esterni. Alture sopra il valico per gli arcieri.
        /// </summary>
        static TerrainMap BuildPasso()
        {
            var b = new TerrainBuilder();
            b.Mesa(-386f, 0f, 121f, 8f);
            b.Ridge(0f, -436f, 0f, -89f, 46f, 95f);             // massiccio nord
            b.Ridge(0f, 89f, 0f, 436f, 46f, 95f);               // massiccio sud
            b.Hill(-93f, -136f, 43f, 24f);                      // alture sopra il valico
            b.Hill(-93f, 136f, 43f, 24f);
            b.Hill(-236f, -214f, 64f, 13f);
            b.Hill(-236f, 214f, 64f, 13f);
            b.Deposit(DepositKind.Legno, -436f, -71f);
            b.Deposit(DepositKind.Legno, -436f, 71f);
            b.Deposit(DepositKind.Oro, -343f, 107f);
            b.Deposit(DepositKind.Oro, -343f, -107f);
            b.Deposit(DepositKind.Legno, -107f, -207f);
            b.Deposit(DepositKind.Legno, -107f, 207f);
            b.Deposit(DepositKind.Oro, -64f, 0f);                // oro davanti al valico, due copie speculari
            b.Deposit(DepositKind.Oro, -178f, -86f);
            b.Deposit(DepositKind.Oro, -178f, 86f);
            b.Deposit(DepositKind.Legno, -300f, -214f);
            b.Deposit(DepositKind.Legno, -300f, 214f);
            b.Deposit(DepositKind.Legno, -107f, -371f);
            b.Deposit(DepositKind.Legno, -107f, 371f);
            b.Deposit(DepositKind.Legno, -214f, 0f);
            b.AutoDeposits(13, 55f, 23u);
            return b.Build(PassoDelCorvo, "Passo del Corvo",
                "Un massiccio al centro con un valico stretto e due sentieri esterni. Chi tiene le alture comanda il passo.",
                1000f, 100, -380f, 0f);
        }

        /// <summary>
        /// Altopiano: le basi stanno in conche, il centro è un altopiano raggiungibile da rampe ripide (lente da salire),
        /// chiuso da creste a nord e a sud. L'oro migliore è in alto.
        /// </summary>
        static TerrainMap BuildAltopiano()
        {
            var b = new TerrainBuilder();
            b.Hill(-386f, 0f, 136f, -6f);                        // base in conca
            b.Mesa(0f, 0f, 193f, 26f);                           // altopiano centrale
            b.Ridge(-307f, -243f, -93f, -193f, 39f, 78f);       // creste che stringono gli accessi
            b.Ridge(-307f, 243f, -93f, 193f, 39f, 78f);
            b.Hill(-236f, 0f, 57f, 10f);                         // dosso sulla strada principale
            b.Deposit(DepositKind.Legno, -443f, -93f);
            b.Deposit(DepositKind.Legno, -443f, 93f);
            b.Deposit(DepositKind.Oro, -336f, 136f);
            b.Deposit(DepositKind.Oro, -336f, -136f);
            b.Deposit(DepositKind.Legno, -178f, -43f);
            b.Deposit(DepositKind.Legno, -178f, 43f);
            b.Deposit(DepositKind.Oro, -64f, -79f);             // oro sull'altopiano
            b.Deposit(DepositKind.Oro, -64f, 79f);
            b.Deposit(DepositKind.Legno, -236f, -107f);
            b.Deposit(DepositKind.Legno, -236f, 107f);
            b.Deposit(DepositKind.Legno, -71f, -143f);
            b.Deposit(DepositKind.Legno, -71f, 143f);
            b.Deposit(DepositKind.Oro, -143f, 0f);
            b.Deposit(DepositKind.Oro, -21f, -29f);
            b.Deposit(DepositKind.Oro, -21f, 29f);
            b.AutoDeposits(13, 55f, 37u);
            return b.Build(Altopiano, "Altopiano",
                "Basi in conca e un altopiano centrale con l'oro migliore, raggiungibile da rampe ripide.",
                1000f, 100, -380f, 0f);
        }

        /// <summary>
        /// Tre Strade: due lunghe creste parallele all'asse dividono la mappa in tre corsie (centrale, nord, sud), a loro volta divise da creste più esterne.
        /// Le corsie comunicano agli estremi e in un valico centrale: si può spingere al centro, aggirare dai lati o fare il giro largo.
        /// </summary>
        static TerrainMap BuildTreStrade()
        {
            var b = new TerrainBuilder();
            b.Mesa(-380f, 0f, 121f, 8f);
            b.Ridge(-290f, -125f, -45f, -125f, 26f, 85f);
            b.Ridge(-290f, 125f, -45f, 125f, 26f, 85f);
            b.Ridge(-250f, -300f, -95f, -300f, 26f, 85f);
            b.Ridge(-250f, 300f, -95f, 300f, 26f, 85f);
            b.Hill(-150f, 0f, 55f, 12f);                          // altura nella corsia centrale
            b.Hill(-170f, -215f, 50f, 14f);                       // alture nelle corsie intermedie
            b.Hill(-170f, 215f, 50f, 14f);
            b.Deposit(DepositKind.Legno, -310f, -60f);
            b.Deposit(DepositKind.Legno, -310f, 60f);
            b.Deposit(DepositKind.Oro, -200f, -70f);
            b.Deposit(DepositKind.Oro, -200f, 70f);
            b.Deposit(DepositKind.Oro, -170f, -215f);
            b.Deposit(DepositKind.Oro, -170f, 215f);
            b.Deposit(DepositKind.Legno, -170f, -410f);
            b.Deposit(DepositKind.Legno, -170f, 410f);
            b.Deposit(DepositKind.Legno, -60f, -215f);
            b.Deposit(DepositKind.Legno, -60f, 215f);
            b.AutoDeposits(15, 55f, 41u);
            return b.Build(TreStrade, "Tre Strade",
                "Corsie parallele separate da creste: al centro, ai lati o nel giro largo, con valichi che le collegano.",
                1000f, 100, -380f, 0f);
        }

        /// <summary>
        /// L'Anello: un massiccio impraticabile al centro e quattro pilastri attorno obbligano a girare: si passa a nord, a sud o negli spazi tra i pilastri.
        /// Nessuna linea retta tra le basi; chi aggira può prendere alle spalle.
        /// </summary>
        static TerrainMap BuildAnello()
        {
            var b = new TerrainBuilder();
            b.Mesa(-380f, 0f, 121f, 8f);
            b.Hill(0f, 0f, 100f, 95f);                            // massiccio centrale
            b.Hill(-175f, -170f, 45f, 85f);                       // pilastri
            b.Hill(-175f, 170f, 45f, 85f);
            b.Hill(-250f, 0f, 55f, 12f);                          // dosso davanti alla base
            b.Mesa(-110f, -310f, 65f, 12f);                       // altopiani sugli archi nord e sud
            b.Mesa(-110f, 310f, 65f, 12f);
            b.Deposit(DepositKind.Legno, -310f, -80f);
            b.Deposit(DepositKind.Legno, -310f, 80f);
            b.Deposit(DepositKind.Oro, -250f, -130f);
            b.Deposit(DepositKind.Oro, -250f, 130f);
            b.Deposit(DepositKind.Oro, -110f, -310f);
            b.Deposit(DepositKind.Oro, -110f, 310f);
            b.Deposit(DepositKind.Legno, -120f, -110f);
            b.Deposit(DepositKind.Legno, -120f, 110f);
            b.AutoDeposits(17, 55f, 53u);
            return b.Build(Anello, "L'Anello",
                "Un massiccio centrale e quattro pilastri: si gira attorno, a nord, a sud o tra i pilastri. Non c'è una linea retta.",
                1000f, 100, -380f, 0f);
        }

        /// <summary>
        /// Rocce Sparse: un campo di pilastri impraticabili e qualche altopiano lascia molte strade strette e larghe che si incrociano:
        /// imboscate, aggiramenti e molti punti in cui tenere la posizione.
        /// </summary>
        static TerrainMap BuildRocceSparse()
        {
            var b = new TerrainBuilder();
            b.Mesa(-380f, 0f, 121f, 8f);
            b.Hill(-300f, -170f, 34f, 80f);
            b.Hill(-300f, 170f, 34f, 80f);
            b.Hill(-230f, -65f, 30f, 80f);
            b.Hill(-230f, 65f, 30f, 80f);
            b.Hill(-160f, -235f, 38f, 80f);
            b.Hill(-160f, 235f, 38f, 80f);
            b.Hill(-140f, 0f, 32f, 80f);
            b.Hill(-90f, -135f, 34f, 80f);
            b.Hill(-90f, 135f, 34f, 80f);
            b.Hill(-40f, -65f, 28f, 80f);
            b.Hill(-40f, 65f, 28f, 80f);
            b.Hill(-30f, -235f, 34f, 80f);
            b.Hill(-30f, 235f, 34f, 80f);
            b.Mesa(-200f, -350f, 70f, 12f);
            b.Mesa(-200f, 350f, 70f, 12f);
            b.Hill(-60f, 0f, 40f, 14f);
            b.Deposit(DepositKind.Legno, -320f, -90f);
            b.Deposit(DepositKind.Legno, -320f, 90f);
            b.Deposit(DepositKind.Oro, -200f, -150f);
            b.Deposit(DepositKind.Oro, -200f, 150f);
            b.Deposit(DepositKind.Oro, -200f, -350f);
            b.Deposit(DepositKind.Oro, -200f, 350f);
            b.Deposit(DepositKind.Legno, -100f, -40f);
            b.Deposit(DepositKind.Legno, -100f, 40f);
            b.AutoDeposits(17, 55f, 67u);
            return b.Build(RocceSparse, "Rocce Sparse",
                "Un campo di pilastri impraticabili con molte strade che si incrociano: imboscate, aggiramenti, nessuna via obbligata.",
                1000f, 100, -380f, 0f);
        }
    }
}
