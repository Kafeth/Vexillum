using System;
using System.Collections.Generic;

namespace Vexillum.Core
{
    /// <summary>
    /// Mappe 1 contro 1 progettate a mano. Ogni mappa è descritta solo nella metà ovest (x &lt; 0) e specchiata
    /// sull'asse x = 0: giacimenti, alture, valli e montagne sono identici per i due lati, a parità di distanza.
    /// Le coordinate sono in metri; la mappa misura 1400 m per lato (da −700 a +700).
    /// </summary>
    public static class MapLibrary
    {
        public const string ValleDelFalco = "valle-del-falco";
        public const string PassoDelCorvo = "passo-del-corvo";
        public const string Altopiano = "altopiano";

        static TerrainMap[] _all;

        public static TerrainMap[] All
        {
            get
            {
                if (_all == null) _all = new[] { BuildValle(), BuildPasso(), BuildAltopiano() };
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
            b.Mesa(-540f, 0f, 170f, 12f);                        // terrazza di partenza
            b.Hill(-250f, 0f, 110f, -9f);                        // la valle si apre verso il centro
            b.Ridge(-330f, -500f, -30f, -260f, 55f, 80f);        // cresta nord (impraticabile al centro)
            b.Ridge(-330f, 500f, -30f, 260f, 55f, 80f);          // cresta sud
            b.Hill(-230f, -120f, 65f, 22f);                      // alture di guardia sul corridoio
            b.Hill(-230f, 120f, 65f, 22f);
            b.Hill(0f, 0f, 70f, 18f);                            // collina centrale sull'asse
            b.Deposit(DepositKind.Legno, -610f, -110f);
            b.Deposit(DepositKind.Legno, -610f, 110f);
            b.Deposit(DepositKind.Oro, -470f, -170f);
            b.Deposit(DepositKind.Oro, -470f, 170f);
            b.Deposit(DepositKind.Legno, -240f, -190f);          // legno sulle alture di guardia
            b.Deposit(DepositKind.Legno, -240f, 190f);
            b.Deposit(DepositKind.Oro, 0f, 0f);                  // oro centrale sulla collina, conteso
            b.Deposit(DepositKind.Legno, -520f, -260f);          // punti di rete: più giacimenti, ciascuno con resa bassa
            b.Deposit(DepositKind.Legno, -520f, 260f);
            b.Deposit(DepositKind.Legno, -60f, -170f);
            b.Deposit(DepositKind.Legno, -60f, 170f);
            b.Deposit(DepositKind.Oro, -130f, -70f);
            b.Deposit(DepositKind.Oro, -130f, 70f);
            b.Deposit(DepositKind.Oro, -380f, 0f);
            return b.Build(ValleDelFalco, "Valle del Falco",
                "Due terrazze, una valle ampia e due creste a V. Il centro dà oro a chi tiene la collina.",
                1400f, 140, -540f, 0f);
        }

        /// <summary>
        /// Passo del Corvo: un massiccio impraticabile spezza la mappa lungo l'asse; si passa dal valico centrale stretto
        /// o dai due sentieri esterni. Alture sopra il valico per gli arcieri.
        /// </summary>
        static TerrainMap BuildPasso()
        {
            var b = new TerrainBuilder();
            b.Mesa(-540f, 0f, 170f, 10f);
            b.Ridge(0f, -610f, 0f, -125f, 62f, 95f);             // massiccio nord
            b.Ridge(0f, 125f, 0f, 610f, 62f, 95f);               // massiccio sud
            b.Hill(-130f, -190f, 60f, 30f);                      // alture sopra il valico
            b.Hill(-130f, 190f, 60f, 30f);
            b.Hill(-330f, -300f, 90f, 16f);
            b.Hill(-330f, 300f, 90f, 16f);
            b.Deposit(DepositKind.Legno, -610f, -100f);
            b.Deposit(DepositKind.Legno, -610f, 100f);
            b.Deposit(DepositKind.Oro, -480f, 150f);
            b.Deposit(DepositKind.Oro, -480f, -150f);
            b.Deposit(DepositKind.Legno, -150f, -290f);
            b.Deposit(DepositKind.Legno, -150f, 290f);
            b.Deposit(DepositKind.Oro, -90f, 0f);                // oro davanti al valico, due copie speculari
            b.Deposit(DepositKind.Oro, -250f, -120f);
            b.Deposit(DepositKind.Oro, -250f, 120f);
            b.Deposit(DepositKind.Legno, -420f, -300f);
            b.Deposit(DepositKind.Legno, -420f, 300f);
            b.Deposit(DepositKind.Legno, -150f, -520f);
            b.Deposit(DepositKind.Legno, -150f, 520f);
            b.Deposit(DepositKind.Legno, -300f, 0f);
            return b.Build(PassoDelCorvo, "Passo del Corvo",
                "Un massiccio al centro con un valico stretto e due sentieri esterni. Chi tiene le alture comanda il passo.",
                1400f, 140, -540f, 0f);
        }

        /// <summary>
        /// Altopiano: le basi stanno in conche, il centro è un altopiano raggiungibile da rampe ripide (lente da salire),
        /// chiuso da creste a nord e a sud. L'oro migliore è in alto.
        /// </summary>
        static TerrainMap BuildAltopiano()
        {
            var b = new TerrainBuilder();
            b.Hill(-540f, 0f, 190f, -8f);                        // base in conca
            b.Mesa(0f, 0f, 270f, 36f);                           // altopiano centrale
            b.Ridge(-430f, -340f, -130f, -270f, 52f, 78f);       // creste che stringono gli accessi
            b.Ridge(-430f, 340f, -130f, 270f, 52f, 78f);
            b.Hill(-330f, 0f, 80f, 12f);                         // dosso sulla strada principale
            b.Deposit(DepositKind.Legno, -620f, -130f);
            b.Deposit(DepositKind.Legno, -620f, 130f);
            b.Deposit(DepositKind.Oro, -470f, 190f);
            b.Deposit(DepositKind.Oro, -470f, -190f);
            b.Deposit(DepositKind.Legno, -250f, -60f);
            b.Deposit(DepositKind.Legno, -250f, 60f);
            b.Deposit(DepositKind.Oro, -90f, -110f);             // oro sull'altopiano
            b.Deposit(DepositKind.Oro, -90f, 110f);
            b.Deposit(DepositKind.Legno, -330f, -150f);
            b.Deposit(DepositKind.Legno, -330f, 150f);
            b.Deposit(DepositKind.Legno, -100f, -200f);
            b.Deposit(DepositKind.Legno, -100f, 200f);
            b.Deposit(DepositKind.Oro, -200f, 0f);
            b.Deposit(DepositKind.Oro, -30f, -40f);
            b.Deposit(DepositKind.Oro, -30f, 40f);
            return b.Build(Altopiano, "Altopiano",
                "Basi in conca e un altopiano centrale con l'oro migliore, raggiungibile da rampe ripide.",
                1400f, 140, -540f, 0f);
        }
    }
}
