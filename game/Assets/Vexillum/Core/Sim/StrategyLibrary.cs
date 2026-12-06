using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Archivio delle strategie vincenti, ricavate dall'evoluzione con auto-gioco (strumento <c>evolve</c>). Ogni voce è una riga di testo
    /// <c>civiltà|ordine|moltiplicatore d'assalto|torri di avvistamento in più|punteggio</c>; l'ordine è l'elenco di passi dell'apertura
    /// (<c>F2</c> fattorie totali, <c>R8x3</c> reclutamenti classe 8 per 3 reggimenti, <c>T2</c> evoluzione al tier 2, <c>B8x1</c> edificio tipo 8 fino a 1).
    /// Le righe stanno in <see cref="StrategyLibraryData"/>, generato dallo strumento.
    /// </summary>
    public static class StrategyLibrary
    {
        /// <summary>Strategia scelta per una civiltà: ordine di apertura e due parametri di stile.</summary>
        public sealed class Entry
        {
            public string Civ = "";
            public string Order = "";
            public float AssaultMul = 1f;
            public int VisionExtra;
            public float Score;

            public override string ToString()
            {
                return Civ + "|" + Order + "|" + AssaultMul.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "|" + VisionExtra + "|" + Score.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
            }

            public static Entry Parse(string line)
            {
                var p = line.Split('|');
                if (p.Length < 5) return null;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                return new Entry { Civ = p[0], Order = p[1], AssaultMul = float.Parse(p[2], ci), VisionExtra = int.Parse(p[3], ci), Score = float.Parse(p[4], ci) };
            }
        }

        /// <summary>Miglior strategia nota per la civiltà, o null.</summary>
        public static Entry Best(string civId)
        {
            Entry best = null;
            foreach (var line in StrategyLibraryData.Entries)
            {
                var e = Entry.Parse(line);
                if (e != null && e.Civ == civId && (best == null || e.Score > best.Score)) best = e;
            }
            return best;
        }
    }
}
