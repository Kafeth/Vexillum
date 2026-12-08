using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Desktop.Net
{
    /// <summary>
    /// Prova senza finestra del multigiocatore: ospite e ospitato girano in due thread dello stesso processo,
    /// collegati da un vero WebSocket su localhost, con ordini scritti a mano. Alla fine le due simulazioni devono avere la stessa impronta.
    /// Con <c>desync</c> l'ospitato altera di nascosto il proprio stato: la prova riesce se la divergenza viene rilevata.
    /// </summary>
    public static class NetTest
    {
        public static int Run(int steps, bool desync, bool throughHttp = false, int perSide = 1, bool ally = false)
        {
            var host = new HostLobby(MapLibrary.ValleDelFalco, Civilizations.Grifone, false, 7, perSide, ally);
            if (!host.Open(false)) { Console.WriteLine("FALLITO: porta non apribile " + host.Error); return 1; }
            var guest = new GuestLobby("ws://127.0.0.1:" + host.Listener.Port, Civilizations.All[1].Id);
            NetSetup hs = null, gs = null;
            var sw = Stopwatch.StartNew();
            while ((hs == null || gs == null) && sw.ElapsedMilliseconds < 8000)
            {
                hs = hs ?? host.Poll();
                gs = gs ?? guest.Poll();
                Thread.Sleep(5);
            }
            if (hs == null || gs == null) { Console.WriteLine("FALLITO: scambio iniziale (" + guest.Status + ")"); return 1; }
            Console.WriteLine("Collegati: ospite " + hs.CivA + " / ospitato " + gs.CivB + " mappa " + gs.MapId + " seme " + gs.Seed + " (" + sw.ElapsedMilliseconds + " ms)");
            string[] res = new string[2], info = new string[2];
            ulong[] hashes = new ulong[2];
            NetStatus[] status = new NetStatus[2];
            long[] done = new long[2];
            var threads = new List<Thread>();
            foreach (var setup in new[] { hs, gs })
            {
                var s = setup;
                var t = new Thread(() =>
                {
                    int me = s.LocalTeam;
                    int role = me == 0 ? 0 : 1;
                    var settings = new SimSettings { Seed = s.Seed, MapId = s.MapId, CivA = s.CivA, CivB = s.CivB, HumanA = true, HumanB = true, BattleMode = s.Battle, Players = s.Players };
                    var m = new SimMatch(settings);
                    var ls = new Lockstep(s.Peer, me, s.RemoteTeam, m);
                    var enemyCap = m.Teams[m.PrimaryFoe(me)].CapitalPos;
                    var cap = m.Teams[me].CapitalPos;
                    while (m.StepCount < steps && !m.Over && ls.Status == NetStatus.Running)
                    {
                        ls.Pump();
                        if (!ls.CanStep) { Thread.Sleep(0); continue; }
                        long k = m.StepCount;
                        if (k == 3 + role) ls.Issue(GameCommand.Build(me, BuildingKind.Fattoria, new Vec2(cap.X + 14f, cap.Y + (role == 0 ? 14f : -14f))));
                        if (k > 8 && k < 200 && k % 7 == role) ls.Issue(GameCommand.Recruit(me, UnitClass.FanteriaLeggera));
                        if (k == 120) ls.Issue(GameCommand.UpgradeTier(me));
                        if (k > 150 && k % 40 == 0)
                        {
                            var regs = new List<ushort>();
                            foreach (var r in m.Regiments) if (r.Team == me && r.Alive > 0) regs.Add(r.Id);
                            if (regs.Count > 0) ls.Issue(GameCommand.Move(me, regs.ToArray(), enemyCap));
                        }
                        foreach (var c in ls.TakeCommands()) m.Apply(c);
                        if (desync && role == 1 && k == 205) m.Teams[me].Food += 500f; // alterazione locale nascosta
                        m.Step();
                        ls.AfterStep();
                        if (k % 300 == 0) Thread.Sleep(0);
                    }
                    hashes[role] = m.StateHash(); info[role] = m.N + " giocatori, " + m.SoldierCount + " soldati, " + m.Regiments.Count + " reggimenti, " + m.Buildings.Count + " edifici"; status[role] = ls.Status; done[role] = m.StepCount; res[role] = ls.Message;
                }) { IsBackground = true };
                threads.Add(t); t.Start();
            }
            foreach (var t in threads) if (!t.Join(120000)) { Console.WriteLine("FALLITO: tempo scaduto (blocco)"); return 1; }
            Console.WriteLine("Passi eseguiti: " + done[0] + " / " + done[1] + " · stato: " + status[0] + " / " + status[1] + " · tempo " + sw.ElapsedMilliseconds + " ms");
            Console.WriteLine("Stato finale: " + info[0] + " | " + info[1]);
            Console.WriteLine("Impronte: " + hashes[0].ToString("x16") + " / " + hashes[1].ToString("x16"));
            hs.Dispose(); gs.Dispose();
            if (desync)
            {
                bool detected = status[0] == NetStatus.Desync || status[1] == NetStatus.Desync;
                Console.WriteLine(detected ? "OK: la desincronizzazione è stata rilevata (" + (res[0] + res[1]) + ")" : "FALLITO: desincronizzazione NON rilevata");
                return detected ? 0 : 1;
            }
            bool ok = status[0] == NetStatus.Running && status[1] == NetStatus.Running && hashes[0] == hashes[1] && done[0] == done[1] && done[0] >= steps;
            Console.WriteLine(ok ? "OK: le due simulazioni sono identiche" : "FALLITO: divergenza o stallo " + res[0] + " " + res[1]);
            return ok ? 0 : 1;
        }
    }
}
