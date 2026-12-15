using System;
using System.Runtime.InteropServices.JavaScript;

namespace Vexillum.Web
{
    /// <summary>
    /// Avvio nel browser: Main prepara finestra e partita (Program.Main), poi main.js chiama Frame()
    /// a ogni requestAnimationFrame. Un ciclo bloccante in C# congelerebbe la pagina.
    /// </summary>
    public static partial class WebHost
    {
        [JSImport("loadSettings", "main.js")]
        internal static partial string LoadSettings();

        [JSImport("saveSettings", "main.js")]
        internal static partial void SaveSettings(string text);

        public static int Main(string[] args)
        {
            Vexillum.Desktop.Settings.WebRead = () => { try { return LoadSettings(); } catch (Exception) { return null; } };
            Vexillum.Desktop.Settings.WebWrite = t => { try { SaveSettings(t); } catch (Exception) { } };
            return Vexillum.Desktop.Program.Main(args ?? new string[0]);
        }

        /// <summary>Un fotogramma; false se il gioco è finito o c'è stato un errore.</summary>
        [JSExport]
        public static bool Frame()
        {
            var f = Vexillum.Desktop.Program.WebFrame;
            if (f == null) return false;
            try { return f(); }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                Vexillum.Desktop.Program.WebFrame = null;
                LastError = e.Message;
                return false;
            }
        }

        public static string LastError = "";

        [JSExport]
        public static string Error() { return LastError; }
    }
}
