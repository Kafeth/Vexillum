using System.Collections.Generic;
using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Vexillum.Core;

namespace Vexillum.Desktop.Net
{
    public static class Protocol
    {
        public const byte Hello = 1, Start = 2, Turn = 3, Hash = 4, Bye = 6, Reject = 7;
        /// <summary>Le due copie del gioco devono essere la stessa compilazione, altrimenti le simulazioni divergono.</summary>
        public static string Version { get { return typeof(Protocol).Assembly.ManifestModule.ModuleVersionId.ToString("N"); } }
    }

    /// <summary>Parametri concordati della partita online.</summary>
    public sealed class NetSetup : IDisposable
    {
        public int Seed;
        public string MapId, CivA, CivB;
        public bool Battle;
        public int LocalTeam;
        /// <summary>Partita a squadre: giocatori per lato (1 = 1 contro 1), posto dell'ospite (1 avversario, 2 alleato), livello dell'IA, civiltà di tutti.</summary>
        public int PerSide = 1, GuestSlot = 1;
        public Vexillum.Core.Sim.AiLevel Level = Vexillum.Core.Sim.AiLevel.Media;
        public string[] Civs;
        /// <summary>Squadra dell'altro giocatore umano.</summary>
        public int RemoteTeam { get { return LocalTeam == 0 ? GuestSlot : 0; } }

        /// <summary>Giocatori della partita a squadre (null nel 1 contro 1): host al posto 0, ospite al suo posto, IA negli altri.</summary>
        public Vexillum.Core.Sim.SimPlayer[] Players
        {
            get
            {
                if (PerSide <= 1) return null;
                var p = new Vexillum.Core.Sim.SimPlayer[PerSide * 2];
                for (int i = 0; i < p.Length; i++)
                    p[i] = new Vexillum.Core.Sim.SimPlayer { Civ = Civs != null && i < Civs.Length ? Civs[i] : CivA, Side = i % 2, Level = Level, Human = i == 0 || i == GuestSlot };
                return p;
            }
        }

        /// <summary>Parte della partita a squadre nel messaggio di avvio (dopo i campi del 1 contro 1).</summary>
        public void WriteTeams(BinaryWriter w)
        {
            w.Write((byte)PerSide); w.Write((byte)GuestSlot); w.Write((byte)Level);
            int n = PerSide * 2;
            for (int i = 0; i < n; i++) w.Write(Civs != null && i < Civs.Length && Civs[i] != null ? Civs[i] : CivA);
        }

        public void ReadTeams(BinaryReader r)
        {
            PerSide = r.ReadByte(); GuestSlot = r.ReadByte(); Level = (Vexillum.Core.Sim.AiLevel)r.ReadByte();
            int n = PerSide * 2;
            Civs = new string[n];
            for (int i = 0; i < n; i++) Civs[i] = r.ReadString();
        }
        public NetPeer Peer;
        /// <summary>Tunnel e ascoltatore da tenere in vita finché dura la partita.</summary>
        public IDisposable[] Keep = new IDisposable[0];

        public void Dispose()
        {
            try { Peer?.Dispose(); } catch (Exception) { }
            foreach (var k in Keep) try { k?.Dispose(); } catch (Exception) { }
        }
    }

    /// <summary>Lato che crea la partita: ascolta, apre il tunnel Cloudflare e aspetta il secondo giocatore.</summary>
    public sealed class HostLobby : IDisposable
    {
        public readonly HostListener Listener = new HostListener();
        public readonly Cloudflared Tunnel = new Cloudflared();
        /// <summary>Connessione diretta: porta aperta sul router via UPnP e indirizzo pubblico.</summary>
        public DirectHost Direct;
        readonly string _map, _civ; readonly bool _battle; readonly int _seed;
        readonly int _perSide, _guestSlot; readonly Vexillum.Core.Sim.AiLevel _level; readonly string[] _aiCivs;
        public string Error = "";
        public string GuestInfo = "";
        bool _closed;

        /// <param name="perSide">Giocatori per lato (1–4).</param>
        /// <param name="guestAlly">Nella partita a squadre l'ospite gioca nel lato dell'host.</param>
        /// <param name="aiCivs">Civiltà dei giocatori dell'IA per posto (null = scelte a caso dal seme).</param>
        public HostLobby(string mapId, string civ, bool battle, int seed, int perSide = 1, bool guestAlly = false, Vexillum.Core.Sim.AiLevel level = Vexillum.Core.Sim.AiLevel.Media, string[] aiCivs = null)
        {
            _map = mapId; _civ = civ; _battle = battle; _seed = seed;
            _perSide = Math.Max(1, Math.Min(4, perSide)); _guestSlot = _perSide > 1 && guestAlly ? 2 : 1; _level = level; _aiCivs = aiCivs;
        }

        public bool Open(bool useTunnel = true)
        {
            if (!Listener.Start(7777)) { Error = "Impossibile aprire la porta: " + Listener.Error; return false; }
            if (useTunnel) Tunnel.Start(Listener.Port);
            Direct = new DirectHost(Listener.Port);
            return true;
        }

        /// <summary>Tutti gli indirizzi IPv4 di questo computer (rete locale e reti VPN come Radmin, ZeroTier, Tailscale).</summary>
        public static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !ua.Address.ToString().StartsWith("169.254."))
                        {
                            string name = ni.Name.ToLowerInvariant() + " " + ni.Description.ToLowerInvariant();
                            string tag = name.Contains("radmin") ? " (Radmin VPN)" : name.Contains("zerotier") ? " (ZeroTier)" : name.Contains("tailscale") ? " (Tailscale)" : name.Contains("hamachi") ? " (Hamachi)" : "";
                            list.Add(ua.Address + tag);
                        }
                }
            }
            catch (Exception) { }
            return list;
        }

        public static string LanAddress(int port)
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            return ua.Address + ":" + port;
                }
            }
            catch (Exception) { }
            return "localhost:" + port;
        }

        /// <summary>Controlla se è entrato un giocatore; quando lo scambio iniziale è completo restituisce i parametri della partita.</summary>
        public NetSetup Poll()
        {
            var p = Listener.Peer;
            if (p == null) return null;
            GuestInfo = "Un giocatore si sta collegando…";
            byte[] msg;
            while (p.TryReceive(out msg))
            {
                try
                {
                    using (var r = new BinaryReader(new MemoryStream(msg)))
                    {
                        if (r.ReadByte() != Protocol.Hello) continue;
                        string version = r.ReadString(), civ = r.ReadString();
                        if (version != Protocol.Version)
                        {
                            Reject(p, "Versioni diverse del gioco: servono due copie identiche (stesso zip).");
                            GuestInfo = "Un giocatore con una versione diversa è stato rifiutato.";
                            Listener.Peer = null;
                            return null;
                        }
                        var setup = new NetSetup { Seed = _seed, MapId = _map, CivA = _civ, CivB = civ, Battle = _battle, LocalTeam = 0, Peer = p, PerSide = _perSide, GuestSlot = _guestSlot, Level = _level };
                        if (_perSide > 1)
                        {
                            var all = Civilizations.All;
                            setup.Civs = new string[_perSide * 2];
                            for (int i = 0; i < setup.Civs.Length; i++)
                                setup.Civs[i] = i == 0 ? _civ : i == _guestSlot ? civ : (_aiCivs != null && i < _aiCivs.Length && _aiCivs[i] != null ? _aiCivs[i] : all[(int)((uint)(_seed * 7919 + i * 104729) % (uint)all.Length)].Id);
                        }
                        using (var ms = new MemoryStream())
                        using (var w = new BinaryWriter(ms))
                        {
                            w.Write(Protocol.Start); w.Write(Protocol.Version); w.Write(setup.Seed); w.Write(setup.MapId); w.Write(setup.CivA); w.Write(setup.CivB); w.Write(setup.Battle);
                            setup.WriteTeams(w);
                            p.Send(ms.ToArray());
                        }
                        Listener.StopListening();
                        setup.Keep = new IDisposable[] { Tunnel, Listener, Direct };
                        _closed = true;
                        return setup;
                    }
                }
                catch (Exception) { }
            }
            if (!p.Connected) { Listener.Peer = null; GuestInfo = ""; }
            return null;
        }

        static void Reject(NetPeer p, string why)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms)) { w.Write(Protocol.Reject); w.Write(why); p.Send(ms.ToArray()); }
            System.Threading.Thread.Sleep(100);
            p.Dispose();
        }

        public void Dispose()
        {
            if (_closed) return; // passato alla partita
            Listener.Peer?.Dispose();
            Tunnel.Dispose();
            Direct?.Dispose();
            Listener.Dispose();
        }
    }

    /// <summary>Lato che entra: si collega al link dell'host.</summary>
    public sealed class GuestLobby : IDisposable
    {
        WsClientPeer _peer;
        readonly string _civ;
        bool _helloSent, _done;
        public string Status = "";
        public bool Failed;

        public GuestLobby(string link, string civ)
        {
            _civ = civ;
            var uri = WsClientPeer.ParseLink(link);
            if (uri == null) { Failed = true; Status = "Link non valido."; return; }
            Status = "Mi collego a " + uri.Host + "…";
            _peer = new WsClientPeer(uri);
        }

        public NetSetup Poll()
        {
            if (_peer == null || Failed) return null;
            if (_peer.Error != null && !_peer.Connected) { Failed = true; Status = "Collegamento non riuscito: " + _peer.Error; return null; }
            if (_peer.Connected && !_helloSent)
            {
                _helloSent = true;
                Status = "Collegato. Aspetto che l'host avvii la partita…";
                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms)) { w.Write(Protocol.Hello); w.Write(Protocol.Version); w.Write(_civ); _peer.Send(ms.ToArray()); }
            }
            byte[] msg;
            while (_peer.TryReceive(out msg))
            {
                try
                {
                    using (var r = new BinaryReader(new MemoryStream(msg)))
                    {
                        byte k = r.ReadByte();
                        if (k == Protocol.Reject) { Failed = true; Status = r.ReadString(); return null; }
                        if (k != Protocol.Start) continue;
                        string version = r.ReadString();
                        if (version != Protocol.Version) { Failed = true; Status = "Versioni diverse del gioco."; return null; }
                        var s = new NetSetup { Seed = r.ReadInt32(), MapId = r.ReadString(), CivA = r.ReadString(), CivB = r.ReadString(), Battle = r.ReadBoolean(), Peer = _peer };
                        s.ReadTeams(r);
                        s.LocalTeam = s.GuestSlot;
                        _done = true;
                        return s;
                    }
                }
                catch (Exception e) { Failed = true; Status = "Risposta non valida: " + e.Message; return null; }
            }
            return null;
        }

        public void Dispose() { if (!_done) _peer?.Dispose(); }
    }
}
