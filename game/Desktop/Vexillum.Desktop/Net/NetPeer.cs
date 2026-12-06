using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Vexillum.Desktop.Net
{
    /// <summary>
    /// Canale di messaggi binari con l'altro giocatore (WebSocket). Invio e ricezione avvengono su thread propri:
    /// il gioco legge i messaggi arrivati con <see cref="TryReceive"/> e ne accoda di nuovi con <see cref="Send"/>, senza mai bloccarsi.
    /// </summary>
    public abstract class NetPeer : IDisposable
    {
        readonly ConcurrentQueue<byte[]> _in = new ConcurrentQueue<byte[]>();
        readonly BlockingCollection<byte[]> _out = new BlockingCollection<byte[]>();
        Thread _writer;
        public volatile bool Connected;
        string _error;
        public string Error { get { return _error; } }
        public long BytesIn, BytesOut;

        protected void Deliver(byte[] m) { Interlocked.Add(ref BytesIn, m.Length); _in.Enqueue(m); }
        public bool TryReceive(out byte[] m) { return _in.TryDequeue(out m); }
        public void Send(byte[] m) { if (Connected && !_out.IsAddingCompleted) { try { _out.Add(m); } catch (InvalidOperationException) { } } }

        /// <summary>Scrive un messaggio sul canale (chiamato dal thread di scrittura).</summary>
        protected abstract void WriteMessage(byte[] m);

        protected void StartWriter()
        {
            _writer = new Thread(() =>
            {
                try
                {
                    foreach (var m in _out.GetConsumingEnumerable())
                    {
                        WriteMessage(m);
                        Interlocked.Add(ref BytesOut, m.Length);
                    }
                }
                catch (Exception e) { Fail(e.Message); }
            }) { IsBackground = true, Name = "net-writer" };
            _writer.Start();
        }

        protected void Fail(string why)
        {
            if (_error == null) _error = why;
            Connected = false;
        }

        public virtual void Dispose()
        {
            Connected = false;
            try { _out.CompleteAdding(); } catch (Exception) { }
        }
    }

    // ───────────── Lato ospite: server WebSocket minimale su TCP ─────────────
    // Cloudflare (o la rete locale) consegna al gioco una normale richiesta HTTP con "Upgrade: websocket":
    // la gestiamo a mano (handshake RFC 6455 + frame), così non servono permessi di amministratore né librerie esterne.

    public sealed class WsServerPeer : NetPeer
    {
        readonly TcpClient _tcp;
        readonly Stream _s;
        readonly object _wlock = new object();

        WsServerPeer(TcpClient tcp, Stream s) { _tcp = tcp; _s = s; }

        public static WsServerPeer Accept(TcpClient tcp)
        {
            tcp.NoDelay = true;
            var s = tcp.GetStream();
            s.ReadTimeout = 10000;
            var head = ReadHead(s);
            if (head == null) { tcp.Close(); return null; }
            string key = null; bool upgrade = false;
            foreach (var line in head.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                int c = line.IndexOf(':');
                if (c < 0) continue;
                string name = line.Substring(0, c).Trim().ToLowerInvariant(), val = line.Substring(c + 1).Trim();
                if (name == "sec-websocket-key") key = val;
                else if (name == "upgrade" && val.ToLowerInvariant().Contains("websocket")) upgrade = true;
            }
            if (!upgrade || key == null)
            {
                string body = "Vexillum: partita in attesa di un giocatore. Apri il gioco e incolla questo link in Multigiocatore > Entra.";
                var resp = Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: " + Encoding.UTF8.GetByteCount(body) + "\r\nConnection: close\r\n\r\n" + body);
                try { s.Write(resp, 0, resp.Length); } catch (Exception) { }
                tcp.Close();
                return null;
            }
            string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
            var ok = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
            s.Write(ok, 0, ok.Length);
            s.ReadTimeout = Timeout.Infinite;
            var peer = new WsServerPeer(tcp, s) { Connected = true };
            peer.StartWriter();
            new Thread(peer.ReadLoop) { IsBackground = true, Name = "net-reader" }.Start();
            return peer;
        }

        static string ReadHead(Stream s)
        {
            var sb = new StringBuilder();
            var one = new byte[1];
            try
            {
                while (sb.Length < 16384)
                {
                    if (s.Read(one, 0, 1) <= 0) return null;
                    sb.Append((char)one[0]);
                    if (sb.Length >= 4 && sb[sb.Length - 1] == '\n' && sb[sb.Length - 2] == '\r' && sb[sb.Length - 3] == '\n' && sb[sb.Length - 4] == '\r') return sb.ToString();
                }
            }
            catch (Exception) { }
            return null;
        }

        void ReadFully(byte[] buf, int n)
        {
            int got = 0;
            while (got < n)
            {
                int r = _s.Read(buf, got, n - got);
                if (r <= 0) throw new IOException("connessione chiusa");
                got += r;
            }
        }

        void ReadLoop()
        {
            var assembled = new MemoryStream();
            var hdr = new byte[8];
            try
            {
                while (Connected)
                {
                    ReadFully(hdr, 2);
                    bool fin = (hdr[0] & 0x80) != 0; int op = hdr[0] & 0x0F;
                    bool masked = (hdr[1] & 0x80) != 0; long len = hdr[1] & 0x7F;
                    if (len == 126) { ReadFully(hdr, 2); len = (hdr[0] << 8) | hdr[1]; }
                    else if (len == 127) { ReadFully(hdr, 8); len = 0; for (int i = 0; i < 8; i++) len = (len << 8) | hdr[i]; }
                    if (len > 8 * 1024 * 1024) throw new IOException("messaggio troppo grande");
                    var mask = new byte[4];
                    if (masked) ReadFully(mask, 4);
                    var payload = new byte[len];
                    if (len > 0) ReadFully(payload, (int)len);
                    if (masked) for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i & 3];
                    if (op == 0x8) { Fail("l'altro giocatore ha chiuso la connessione"); break; }
                    if (op == 0x9) { WriteFrame(0xA, payload); continue; }
                    if (op == 0xA) continue;
                    if (op == 0x2 || op == 0x1 || op == 0x0)
                    {
                        assembled.Write(payload, 0, payload.Length);
                        if (fin)
                        {
                            if (op != 0x1) Deliver(assembled.ToArray());
                            assembled.SetLength(0);
                        }
                    }
                }
            }
            catch (Exception e) { Fail(e.Message); }
            Connected = false;
        }

        void WriteFrame(int op, byte[] payload)
        {
            lock (_wlock)
            {
                var ms = new MemoryStream();
                ms.WriteByte((byte)(0x80 | op));
                if (payload.Length < 126) ms.WriteByte((byte)payload.Length);
                else if (payload.Length <= 0xFFFF) { ms.WriteByte(126); ms.WriteByte((byte)(payload.Length >> 8)); ms.WriteByte((byte)payload.Length); }
                else { ms.WriteByte(127); for (int i = 7; i >= 0; i--) ms.WriteByte((byte)((long)payload.Length >> (8 * i))); }
                ms.Write(payload, 0, payload.Length);
                var b = ms.ToArray();
                _s.Write(b, 0, b.Length);
                _s.Flush();
            }
        }

        protected override void WriteMessage(byte[] m) { WriteFrame(0x2, m); }

        public override void Dispose()
        {
            base.Dispose();
            try { WriteFrame(0x8, new byte[0]); } catch (Exception) { }
            try { _tcp.Close(); } catch (Exception) { }
        }
    }

    /// <summary>Ascolta le connessioni in arrivo (da Cloudflare o dalla rete locale) e consegna il primo giocatore che entra.</summary>
    public sealed class HostListener : IDisposable
    {
        TcpListener _l;
        volatile bool _stop;
        public int Port { get; private set; }
        public volatile WsServerPeer Peer;
        public string Error;

        public bool Start(int preferredPort)
        {
            for (int p = preferredPort; p < preferredPort + 20; p++)
            {
                try
                {
                    _l = new TcpListener(IPAddress.Any, p);
                    _l.Start();
                    Port = p;
                    new Thread(AcceptLoop) { IsBackground = true, Name = "net-accept" }.Start();
                    return true;
                }
                catch (SocketException e) { Error = e.Message; }
            }
            return false;
        }

        void AcceptLoop()
        {
            while (!_stop)
            {
                TcpClient c;
                try { c = _l.AcceptTcpClient(); }
                catch (Exception) { return; }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        var p = WsServerPeer.Accept(c);
                        if (p == null) return;
                        if (Peer == null || !Peer.Connected) Peer = p; else p.Dispose();
                    }
                    catch (Exception) { try { c.Close(); } catch (Exception) { } }
                });
            }
        }

        public void StopListening() { _stop = true; try { _l.Stop(); } catch (Exception) { } }
        public void Dispose() { StopListening(); }
    }

    // ───────────── Lato ospitato: client WebSocket ─────────────

    public sealed class WsClientPeer : NetPeer
    {
        readonly ClientWebSocket _ws = new ClientWebSocket();
        readonly CancellationTokenSource _cts = new CancellationTokenSource();
        public volatile bool Connecting = true;

        /// <summary>Accetta un link https://…, wss://…, ws://… oppure "indirizzo:porta".</summary>
        public static Uri ParseLink(string text)
        {
            string t = (text ?? "").Trim();
            if (t.Length == 0) return null;
            if (t.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) t = "wss://" + t.Substring(8);
            else if (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) t = "ws://" + t.Substring(7);
            else if (!t.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) && !t.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
                t = (t.Contains("trycloudflare.com") || t.Contains(".") && !t.Contains(":") ? "wss://" : "ws://") + t;
            return Uri.TryCreate(t, UriKind.Absolute, out var u) ? u : null;
        }

        public WsClientPeer(Uri uri)
        {
            _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            Task.Run(async () =>
            {
                try
                {
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
                        await _ws.ConnectAsync(uri, cts.Token);
                    Connected = true;
                    Connecting = false;
                    StartWriter();
                    await ReadLoop();
                }
                catch (Exception e) { Fail(e is OperationCanceledException ? "tempo scaduto: l'host non risponde" : (e.InnerException?.Message ?? e.Message)); }
                Connecting = false;
                Connected = false;
            });
        }

        async Task ReadLoop()
        {
            var buf = new byte[64 * 1024];
            var ms = new MemoryStream();
            while (Connected)
            {
                var r = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), _cts.Token);
                if (r.MessageType == WebSocketMessageType.Close) { Fail("l'altro giocatore ha chiuso la connessione"); return; }
                ms.Write(buf, 0, r.Count);
                if (r.EndOfMessage)
                {
                    if (r.MessageType == WebSocketMessageType.Binary) Deliver(ms.ToArray());
                    ms.SetLength(0);
                }
            }
        }

        protected override void WriteMessage(byte[] m)
        {
            _ws.SendAsync(new ArraySegment<byte>(m), WebSocketMessageType.Binary, true, _cts.Token).GetAwaiter().GetResult();
        }

        public override void Dispose()
        {
            base.Dispose();
            try { _cts.Cancel(); } catch (Exception) { }
            try { _ws.Abort(); _ws.Dispose(); } catch (Exception) { }
        }
    }
}
