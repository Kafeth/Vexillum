using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace Vexillum.Desktop.Net
{
    /// <summary>
    /// Avvia un tunnel Cloudflare "rapido" (cloudflared tunnel --url ...) che dà all'host un indirizzo https pubblico da passare all'amico.
    /// Serve l'eseguibile cloudflared: accanto al gioco, nella cartella dati, oppure nel PATH.
    /// </summary>
    public sealed class Cloudflared : IDisposable
    {
        Process _p;
        public volatile string Url;
        public volatile string Status = "";
        public bool Found { get; private set; }

        public static string FindExe()
        {
            string name = OperatingSystem.IsWindows() ? "cloudflared.exe" : "cloudflared";
            string[] dirs =
            {
                AppContext.BaseDirectory,
                Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vexillum"),
            };
            foreach (var d in dirs)
            {
                if (string.IsNullOrEmpty(d)) continue;
                string f = Path.Combine(d, name);
                if (File.Exists(f)) return f;
            }
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var d in path.Split(Path.PathSeparator))
            {
                try { string f = Path.Combine(d.Trim('"'), name); if (File.Exists(f)) return f; } catch (Exception) { }
            }
            return null;
        }

        public void Start(int port)
        {
            string exe = FindExe();
            if (exe == null) { Status = "cloudflared non trovato"; return; }
            Found = true;
            Status = "Creo il tunnel Cloudflare…";
            try
            {
                var psi = new ProcessStartInfo(exe, "tunnel --no-autoupdate --url http://localhost:" + port)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                };
                _p = Process.Start(psi);
                var rx = new Regex(@"https://[a-z0-9-]+\.trycloudflare\.com", RegexOptions.IgnoreCase);
                DataReceivedEventHandler h = (s, e) =>
                {
                    if (e.Data == null) return;
                    var m = rx.Match(e.Data);
                    if (m.Success && Url == null) { Url = m.Value; Status = "Tunnel pronto"; }
                    else if (Url == null && e.Data.Contains("ERR")) Status = "Cloudflare: " + e.Data.Substring(Math.Max(0, e.Data.IndexOf("ERR")), Math.Min(90, e.Data.Length - Math.Max(0, e.Data.IndexOf("ERR"))));
                };
                _p.ErrorDataReceived += h;
                _p.OutputDataReceived += h;
                _p.BeginErrorReadLine();
                _p.BeginOutputReadLine();
            }
            catch (Exception e) { Status = "Impossibile avviare cloudflared: " + e.Message; }
        }

        public void Dispose()
        {
            try { if (_p != null && !_p.HasExited) _p.Kill(true); } catch (Exception) { }
            try { _p?.Dispose(); } catch (Exception) { }
            _p = null;
        }
    }
}
