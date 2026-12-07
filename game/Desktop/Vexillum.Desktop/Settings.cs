using System;
using System.Globalization;
using System.IO;

namespace Vexillum.Desktop
{
    /// <summary>Impostazioni del giocatore salvate tra una sessione e l'altra (file di testo chiave=valore in %LOCALAPPDATA%\Vexillum).</summary>
    public static class Settings
    {
        /// <summary>Dimensioni possibili di caratteri e interfaccia.</summary>
        public static readonly float[] TextScales = { 0.85f, 1f, 1.15f, 1.3f, 1.5f, 1.75f, 2f };

        /// <summary>Indice in <see cref="TextScales"/> scelto dal giocatore.</summary>
        public static int TextScaleIndex = 1;

        public static float TextScale { get { return TextScales[Math.Clamp(TextScaleIndex, 0, TextScales.Length - 1)]; } }

        static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vexillum", "impostazioni.txt"); }
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim(), value = raw.Substring(eq + 1).Trim();
                    if (key == "dimensione_testo" && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float s))
                    {
                        // Il valore salvato è la scala: si sceglie la voce più vicina
                        int best = 1;
                        for (int i = 0; i < TextScales.Length; i++) if (Math.Abs(TextScales[i] - s) < Math.Abs(TextScales[best] - s)) best = i;
                        TextScaleIndex = best;
                    }
                }
            }
            catch (Exception) { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllText(FilePath, "dimensione_testo=" + TextScale.ToString("0.##", CultureInfo.InvariantCulture) + "\n");
            }
            catch (Exception) { }
        }

    }
}
