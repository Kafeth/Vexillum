using System;
using System.Collections.Generic;
using System.IO;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop.Net
{
    public enum NetStatus { Running, Desync, Disconnected }

    /// <summary>
    /// Sincronizzazione "lockstep": le due simulazioni sono identiche (deterministiche) e si scambiano solo i comandi.
    /// Ogni comando emesso ora viene eseguito, da entrambe, al passo corrente + <see cref="Delay"/>; un passo di simulazione
    /// si esegue solo quando sono arrivati i comandi (anche vuoti) dell'altro giocatore per quel passo.
    /// Ogni <see cref="HashEvery"/> passi i due giochi confrontano l'impronta dello stato per accorgersi subito di una desincronizzazione.
    /// </summary>
    public sealed class Lockstep
    {
        public const int Delay = 3;
        public const int HashEvery = 20;

        readonly NetPeer _peer;
        readonly SimMatch _m;
        public readonly int LocalTeam;
        /// <summary>Squadra dell'altro giocatore umano (1 nel 1 contro 1; nelle partite a squadre può essere un alleato o un avversario).</summary>
        public readonly int RemoteTeam;
        readonly List<GameCommand> _outgoing = new List<GameCommand>();
        readonly Dictionary<long, List<GameCommand>> _local = new Dictionary<long, List<GameCommand>>();
        readonly Dictionary<long, List<GameCommand>> _remote = new Dictionary<long, List<GameCommand>>();
        readonly Dictionary<long, ulong> _myHash = new Dictionary<long, ulong>();
        readonly Dictionary<long, ulong> _theirHash = new Dictionary<long, ulong>();
        long _sentUpTo;
        public NetStatus Status { get; private set; } = NetStatus.Running;
        public string Message { get; private set; } = "";
        public long LastCheckedStep { get; private set; }
        public long TurnsReceived { get; private set; }

        public Lockstep(NetPeer peer, int localTeam, int remoteTeam, SimMatch match)
        {
            _peer = peer; LocalTeam = localTeam; RemoteTeam = remoteTeam; _m = match;
        }

        /// <summary>Ordine del giocatore locale: sarà eseguito (da entrambi) tra <see cref="Delay"/> passi.</summary>
        public void Issue(GameCommand c)
        {
            if (Status != NetStatus.Running) return;
            c.Team = LocalTeam;
            _outgoing.Add(c);
        }

        void Stop(NetStatus s, string msg) { if (Status == NetStatus.Running) { Status = s; Message = msg; } }

        /// <summary>Legge i messaggi arrivati e spedisce i comandi dei prossimi passi. Da chiamare a ogni fotogramma.</summary>
        public void Pump()
        {
            if (Status != NetStatus.Running) return;
            byte[] msg;
            while (_peer.TryReceive(out msg))
            {
                try { Handle(msg); }
                catch (Exception e) { Stop(NetStatus.Disconnected, "messaggio non valido dall'altro giocatore (" + e.Message + ")"); return; }
            }
            if (!_peer.Connected)
            {
                // Svuota prima eventuali messaggi arrivati insieme alla chiusura
                while (_peer.TryReceive(out msg)) { try { Handle(msg); } catch (Exception) { } }
                if (Status == NetStatus.Running) Stop(NetStatus.Disconnected, _peer.Error ?? "connessione persa");
                return;
            }
            while (_sentUpTo <= _m.StepCount + Delay) SendTurn();
        }

        void SendTurn()
        {
            long step = _sentUpTo++;
            var cmds = new List<GameCommand>(_outgoing);
            _outgoing.Clear();
            foreach (var c in cmds) c.Tick = (int)step;
            _local[step] = cmds;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Protocol.Turn); w.Write(step); w.Write((ushort)cmds.Count);
                foreach (var c in cmds) { var b = c.ToBytes(); w.Write((ushort)b.Length); w.Write(b); }
                _peer.Send(ms.ToArray());
            }
        }

        void Handle(byte[] msg)
        {
            using (var r = new BinaryReader(new MemoryStream(msg)))
            {
                byte kind = r.ReadByte();
                if (kind == Protocol.Turn)
                {
                    long step = r.ReadInt64(); int n = r.ReadUInt16();
                    var list = new List<GameCommand>();
                    for (int i = 0; i < n; i++)
                    {
                        int len = r.ReadUInt16();
                        var c = GameCommand.FromBytes(r.ReadBytes(len));
                        c.Team = RemoteTeam; // l'altro giocatore può comandare solo la propria squadra
                        list.Add(c);
                    }
                    _remote[step] = list;
                    TurnsReceived++;
                }
                else if (kind == Protocol.Hash)
                {
                    long step = r.ReadInt64(); ulong h = r.ReadUInt64();
                    if (_myHash.TryGetValue(step, out var mine)) Compare(step, mine, h);
                    else _theirHash[step] = h;
                }
                else if (kind == Protocol.Bye) Stop(NetStatus.Disconnected, "l'altro giocatore ha lasciato la partita");
            }
        }

        void Compare(long step, ulong mine, ulong theirs)
        {
            LastCheckedStep = Math.Max(LastCheckedStep, step);
            if (mine != theirs) Stop(NetStatus.Desync, "le due partite si sono separate al passo " + step + " (versioni diverse del gioco o errore di sincronizzazione)");
        }

        /// <summary>Arrivati i comandi dell'altro giocatore per il passo corrente?</summary>
        public bool CanStep { get { return Status == NetStatus.Running && _remote.ContainsKey(_m.StepCount) && _local.ContainsKey(_m.StepCount); } }

        /// <summary>Comandi da eseguire prima del passo corrente, nell'ordine fisso squadra 0 poi squadra 1.</summary>
        public List<GameCommand> TakeCommands()
        {
            long s = _m.StepCount;
            var res = new List<GameCommand>();
            var a = LocalTeam == 0 ? _local : _remote;
            var b = LocalTeam == 0 ? _remote : _local;
            if (a.TryGetValue(s, out var la)) res.AddRange(la);
            if (b.TryGetValue(s, out var lb)) res.AddRange(lb);
            _local.Remove(s); _remote.Remove(s);
            return res;
        }

        /// <summary>Da chiamare subito dopo <see cref="SimMatch.Step"/>.</summary>
        public void AfterStep()
        {
            long s = _m.StepCount;
            if (s % HashEvery != 0) return;
            ulong h = _m.StateHash();
            _myHash[s] = h;
            if (_theirHash.TryGetValue(s, out var theirs)) { _theirHash.Remove(s); Compare(s, h, theirs); }
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms)) { w.Write(Protocol.Hash); w.Write(s); w.Write(h); _peer.Send(ms.ToArray()); }
            if (_myHash.Count > 8) { var old = new List<long>(); foreach (var k in _myHash.Keys) if (k < s - HashEvery * 6) old.Add(k); foreach (var k in old) _myHash.Remove(k); }
        }

        public void SayBye() { _peer.Send(new[] { Protocol.Bye }); }
    }
}
