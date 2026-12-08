using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Vexillum.Desktop.Net
{
    /// <summary>
    /// Connessione diretta senza Cloudflare: chiede al router (UPnP IGD) di inoltrare la porta TCP della partita a questo computer
    /// e scopre l'indirizzo pubblico (dal router, oppure da api.ipify.org). Tutto in background; alla chiusura la regola sul router
    /// viene tolta. Se il router non ha l'UPnP attivo, la schermata spiega come aprire la porta a mano.
    /// </summary>
    public sealed class DirectHost : IDisposable
    {
        public volatile string PublicIp;
        /// <summary>La ricerca dell'indirizzo pubblico è finita (anche senza risultato).</summary>
        public volatile bool LookupDone;
        public volatile string Status = "Cerco il router (UPnP)…";
        /// <summary>0 in corso, 1 porta aperta sul router, 2 UPnP non disponibile.</summary>
        public volatile int UpnpState;
        readonly int _port;
        string _controlUrl, _serviceType, _localIp;
        bool _mapped;
        readonly CancellationTokenSource _cts = new CancellationTokenSource();

        public DirectHost(int port)
        {
            _port = port;
            Task.Run(Work);
        }

        async Task Work()
        {
            try
            {
                var found = await Upnp.Discover(TimeSpan.FromSeconds(3), _cts.Token);
                if (found != null)
                {
                    _controlUrl = found.Value.controlUrl; _serviceType = found.Value.serviceType; _localIp = found.Value.localIp;
                    bool ok = await Upnp.AddPortMapping(_controlUrl, _serviceType, _port, _localIp, "Vexillum", _cts.Token);
                    if (ok)
                    {
                        _mapped = true;
                        UpnpState = 1;
                        Status = "Porta " + _port + " aperta automaticamente sul router (UPnP).";
                    }
                    else { UpnpState = 2; Status = "Il router ha rifiutato l'apertura automatica della porta."; }
                    string ext = await Upnp.GetExternalIp(_controlUrl, _serviceType, _cts.Token);
                    if (IsPublic(ext)) PublicIp = ext;
                }
                else { UpnpState = 2; Status = "Nessun router UPnP trovato: la porta va aperta a mano."; }
            }
            catch (Exception) { UpnpState = 2; Status = "UPnP non disponibile: la porta va aperta a mano."; }
            if (PublicIp == null)
            {
                try
                {
                    using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) })
                    {
                        string ip = (await http.GetStringAsync("https://api.ipify.org", _cts.Token)).Trim();
                        if (IPAddress.TryParse(ip, out _)) PublicIp = ip;
                    }
                }
                catch (Exception) { }
            }
            LookupDone = true;
        }

        /// <summary>Gli indirizzi privati o del CGNAT (100.64/10) non sono raggiungibili da Internet: lì serve una VPN o Cloudflare.</summary>
        public static bool IsPublic(string ip)
        {
            if (!IPAddress.TryParse(ip ?? "", out var a) || a.AddressFamily != AddressFamily.InterNetwork) return false;
            var b = a.GetAddressBytes();
            if (b[0] == 10 || b[0] == 127 || b[0] == 0) return false;
            if (b[0] == 172 && b[1] >= 16 && b[1] < 32) return false;
            if (b[0] == 192 && b[1] == 168) return false;
            if (b[0] == 100 && b[1] >= 64 && b[1] < 128) return false;
            if (b[0] == 169 && b[1] == 254) return false;
            return true;
        }

        public void Dispose()
        {
            _cts.Cancel();
            if (_mapped)
            {
                _mapped = false;
                try { Upnp.DeletePortMapping(_controlUrl, _serviceType, _port).Wait(1500); } catch (Exception) { }
            }
        }
    }

    /// <summary>Client UPnP IGD minimale: scoperta SSDP, descrizione del dispositivo, comandi SOAP.</summary>
    public static class Upnp
    {
        static readonly string[] ServiceTypes =
        {
            "urn:schemas-upnp-org:service:WANIPConnection:2",
            "urn:schemas-upnp-org:service:WANIPConnection:1",
            "urn:schemas-upnp-org:service:WANPPPConnection:1",
        };

        public static async Task<(string controlUrl, string serviceType, string localIp)?> Discover(TimeSpan timeout, CancellationToken ct)
        {
            var locations = new List<string>();
            using (var udp = new UdpClient(AddressFamily.InterNetwork))
            {
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                var target = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
                foreach (var st in new[] { "urn:schemas-upnp-org:device:InternetGatewayDevice:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:2", "urn:schemas-upnp-org:service:WANIPConnection:1" })
                {
                    string req = "M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: " + st + "\r\n\r\n";
                    var data = Encoding.ASCII.GetBytes(req);
                    await udp.SendAsync(data, data.Length, target);
                }
                var end = DateTime.UtcNow + timeout;
                while (DateTime.UtcNow < end && !ct.IsCancellationRequested)
                {
                    var left = end - DateTime.UtcNow;
                    var recv = udp.ReceiveAsync();
                    var done = await Task.WhenAny(recv, Task.Delay(left, ct));
                    if (done != recv) break;
                    string text = Encoding.ASCII.GetString(recv.Result.Buffer);
                    var m = Regex.Match(text, @"(?im)^location:\s*(\S+)\s*$");
                    if (m.Success && !locations.Contains(m.Groups[1].Value)) locations.Add(m.Groups[1].Value);
                    if (locations.Count >= 4) break;
                }
            }
            foreach (var loc in locations)
            {
                var r = await FromDescription(loc, ct);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>Legge la descrizione del dispositivo e trova il servizio di connessione WAN (anche per le prove con un router finto).</summary>
        public static async Task<(string controlUrl, string serviceType, string localIp)?> FromDescription(string location, CancellationToken ct)
        {
            try
            {
                string xml;
                using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) }) xml = await http.GetStringAsync(location, ct);
                var baseUri = new Uri(location);
                var mb = Regex.Match(xml, @"<URLBase>\s*([^<\s]+)\s*</URLBase>", RegexOptions.IgnoreCase);
                if (mb.Success && Uri.TryCreate(mb.Groups[1].Value, UriKind.Absolute, out var ub)) baseUri = ub;
                foreach (var st in ServiceTypes)
                {
                    int i = xml.IndexOf("<serviceType>" + st + "</serviceType>", StringComparison.OrdinalIgnoreCase);
                    if (i < 0) continue;
                    int endSvc = xml.IndexOf("</service>", i, StringComparison.OrdinalIgnoreCase);
                    string block = endSvc > i ? xml.Substring(i, endSvc - i) : xml.Substring(i);
                    var mc = Regex.Match(block, @"<controlURL>\s*([^<\s]+)\s*</controlURL>", RegexOptions.IgnoreCase);
                    if (!mc.Success) continue;
                    var control = new Uri(baseUri, mc.Groups[1].Value).ToString();
                    return (control, st, LocalIpToward(baseUri.Host));
                }
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>Indirizzo locale con cui questo computer raggiunge il router.</summary>
        static string LocalIpToward(string host)
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    var addr = IPAddress.TryParse(host, out var a) ? a : Dns.GetHostAddresses(host)[0];
                    s.Connect(new IPEndPoint(addr, 1900));
                    return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
                }
            }
            catch (Exception) { return "127.0.0.1"; }
        }

        static async Task<string> Soap(string controlUrl, string serviceType, string action, string args, CancellationToken ct)
        {
            string body = "<?xml version=\"1.0\"?>\r\n<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                          "<s:Body><u:" + action + " xmlns:u=\"" + serviceType + "\">" + args + "</u:" + action + "></s:Body></s:Envelope>";
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) })
            {
                var req = new HttpRequestMessage(HttpMethod.Post, controlUrl) { Content = new StringContent(body, Encoding.UTF8, "text/xml") };
                req.Content.Headers.ContentType.CharSet = "utf-8";
                req.Headers.TryAddWithoutValidation("SOAPAction", "\"" + serviceType + "#" + action + "\"");
                var resp = await http.SendAsync(req, ct);
                string text = await resp.Content.ReadAsStringAsync(ct);
                return resp.IsSuccessStatusCode ? text : null;
            }
        }

        public static async Task<bool> AddPortMapping(string controlUrl, string serviceType, int port, string localIp, string description, CancellationToken ct)
        {
            string args = "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>TCP</NewProtocol>" +
                          "<NewInternalPort>" + port + "</NewInternalPort><NewInternalClient>" + localIp + "</NewInternalClient>" +
                          "<NewEnabled>1</NewEnabled><NewPortMappingDescription>" + description + "</NewPortMappingDescription><NewLeaseDuration>0</NewLeaseDuration>";
            try
            {
                if (await Soap(controlUrl, serviceType, "AddPortMapping", args, ct) != null) return true;
                // Alcuni router accettano solo una durata limitata
                args = args.Replace("<NewLeaseDuration>0</NewLeaseDuration>", "<NewLeaseDuration>7200</NewLeaseDuration>");
                return await Soap(controlUrl, serviceType, "AddPortMapping", args, ct) != null;
            }
            catch (Exception) { return false; }
        }

        public static async Task DeletePortMapping(string controlUrl, string serviceType, int port)
        {
            string args = "<NewRemoteHost></NewRemoteHost><NewExternalPort>" + port + "</NewExternalPort><NewProtocol>TCP</NewProtocol>";
            try { await Soap(controlUrl, serviceType, "DeletePortMapping", args, CancellationToken.None); } catch (Exception) { }
        }

        public static async Task<string> GetExternalIp(string controlUrl, string serviceType, CancellationToken ct)
        {
            try
            {
                string r = await Soap(controlUrl, serviceType, "GetExternalIPAddress", "", ct);
                if (r == null) return null;
                var m = Regex.Match(r, @"<NewExternalIPAddress>\s*([^<\s]+)\s*</NewExternalIPAddress>", RegexOptions.IgnoreCase);
                return m.Success ? m.Groups[1].Value : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Prova automatica con un router finto in locale (descrizione + comandi SOAP): <c>Vexillum --upnptest</c>.
        /// Verifica la lettura della descrizione, AddPortMapping, GetExternalIPAddress e DeletePortMapping.
        /// </summary>
        public static int SelfTest()
        {
            var listener = new HttpListener();
            int port = 0;
            for (int p = 18900; p < 18950 && port == 0; p++)
            {
                try { listener.Prefixes.Clear(); listener.Prefixes.Add("http://127.0.0.1:" + p + "/"); listener.Start(); port = p; }
                catch (Exception) { listener = new HttpListener(); }
            }
            if (port == 0) { Console.WriteLine("UPNPTEST: nessuna porta libera"); return 1; }
            var actions = new List<string>();
            var cts = new CancellationTokenSource();
            Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    HttpListenerContext ctx;
                    try { ctx = await listener.GetContextAsync(); } catch (Exception) { break; }
                    string resp;
                    if (ctx.Request.HttpMethod == "GET")
                        resp = "<?xml version=\"1.0\"?><root><device><deviceType>urn:schemas-upnp-org:device:InternetGatewayDevice:1</deviceType><deviceList><device><serviceList>" +
                               "<service><serviceType>urn:schemas-upnp-org:service:Layer3Forwarding:1</serviceType><controlURL>/l3f</controlURL></service>" +
                               "<service><serviceType>urn:schemas-upnp-org:service:WANIPConnection:1</serviceType><controlURL>/ctl/IPConn</controlURL></service>" +
                               "</serviceList></device></deviceList></device></root>";
                    else
                    {
                        string body = new System.IO.StreamReader(ctx.Request.InputStream).ReadToEnd();
                        string act = ctx.Request.Headers["SOAPAction"] ?? "";
                        lock (actions) actions.Add(ctx.Request.Url.AbsolutePath + " " + act + (body.Contains("<NewInternalClient>127.0.0.1</NewInternalClient>") ? " client-ok" : ""));
                        resp = act.Contains("GetExternalIPAddress") ? "<s:Envelope><s:Body><u:GetExternalIPAddressResponse><NewExternalIPAddress>93.184.216.34</NewExternalIPAddress></u:GetExternalIPAddressResponse></s:Body></s:Envelope>" : "<s:Envelope><s:Body/></s:Envelope>";
                    }
                    var bytes = Encoding.UTF8.GetBytes(resp);
                    ctx.Response.ContentType = "text/xml";
                    ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    ctx.Response.Close();
                }
            });
            bool ok = true;
            var found = FromDescription("http://127.0.0.1:" + port + "/desc.xml", CancellationToken.None).Result;
            ok &= found != null && found.Value.controlUrl.EndsWith("/ctl/IPConn") && found.Value.serviceType.EndsWith("WANIPConnection:1") && found.Value.localIp == "127.0.0.1";
            Console.WriteLine("UPNPTEST descrizione: " + (found == null ? "non trovata" : found.Value.controlUrl + " " + found.Value.localIp));
            if (found != null)
            {
                ok &= AddPortMapping(found.Value.controlUrl, found.Value.serviceType, 7777, found.Value.localIp, "Vexillum", CancellationToken.None).Result;
                string ip = GetExternalIp(found.Value.controlUrl, found.Value.serviceType, CancellationToken.None).Result;
                ok &= ip == "93.184.216.34" && DirectHost.IsPublic(ip);
                DeletePortMapping(found.Value.controlUrl, found.Value.serviceType, 7777).Wait();
                Console.WriteLine("UPNPTEST IP esterno: " + ip);
            }
            ok &= !DirectHost.IsPublic("192.168.1.5") && !DirectHost.IsPublic("100.70.1.2") && !DirectHost.IsPublic("10.0.0.1");
            lock (actions)
            {
                foreach (var a in actions) Console.WriteLine("UPNPTEST richiesta: " + a);
                ok &= actions.Exists(a => a.Contains("#AddPortMapping") && a.Contains("client-ok")) && actions.Exists(a => a.Contains("#DeletePortMapping")) && actions.TrueForAll(a => a.StartsWith("/ctl/IPConn"));
            }
            cts.Cancel();
            listener.Stop();
            Console.WriteLine("UPNPTEST: " + (ok ? "OK" : "FALLITO"));
            return ok ? 0 : 1;
        }
    }
}
