using System;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>
        /// Impronta dello stato della partita (passo, risorse, edifici, reggimenti, posizioni dei soldati).
        /// Serve al multigiocatore in lockstep: due simulazioni che hanno ricevuto gli stessi comandi devono dare la stessa impronta.
        /// </summary>
        public ulong StateHash()
        {
            ulong h = 14695981039346656037UL;
            void Mix(long v) { h ^= (ulong)v; h *= 1099511628211UL; h ^= h >> 29; }
            void MixF(float f) { Mix(BitConverter.SingleToInt32Bits(f)); }
            Mix(StepCount);
            for (int t = 0; t < N; t++)
            {
                var td = Teams[t];
                MixF(td.Food); MixF(td.Wood); MixF(td.Gold);
                Mix(td.Tier);
            }
            Mix(Buildings.Count);
            foreach (var b in Buildings) { Mix(b.Id); MixF(b.Hp); MixF(b.Pos.X); MixF(b.Pos.Y); }
            Mix(Regiments.Count);
            foreach (var r in Regiments) { Mix(r.Id); Mix(r.Alive); MixF(r.Centroid.X); MixF(r.Centroid.Y); }
            Mix(Workers.Count);
            foreach (var w in Workers) { Mix(w.Id); Mix((int)w.State); Mix(w.Site); MixF(w.Pos.X); MixF(w.Pos.Y); MixF(w.Hp); }
            for (int t = 0; t < N; t++) { Mix(Teams[t].WorkerQueue); MixF(Teams[t].WorkerLeft); }
            Mix(SoldierCount);
            for (int i = 0; i < SoldierCount; i++) { Mix(SoldierId(i)); MixF(SoldierX(i)); MixF(SoldierZ(i)); MixF(SoldierHealth(i)); }
            return h;
        }
    }
}
