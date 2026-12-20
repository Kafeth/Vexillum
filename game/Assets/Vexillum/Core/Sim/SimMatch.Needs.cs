using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>Che cosa serve alla squadra adesso, dedotto dalle scorte e dalle entrate (non da un copione).</summary>
        public struct AiNeeds
        {
            public bool Food, Wood, Gold;      // risorsa che manca da un po' e blocca l'esercito
            public bool FoodGlut, WoodGlut, GoldGlut; // risorsa ferma in magazzino
            public bool Frugal { get { return Food || Wood; } } // niente spese facoltative: ciò che c'è va alle risorse mancanti
        }

        readonly AiNeeds[] _needs = new AiNeeds[SimSettings.MaxPlayers];
        readonly float[,] _needTimer = new float[SimSettings.MaxPlayers, 6]; // secondi consecutivi di scarsità (0-2) e di abbondanza (3-5)
        public AiNeeds NeedsOf(int t) { return _needs[t]; }

        /// <summary>
        /// Diagnosi dei bisogni, con isteresi: una scarsità conta dopo 25 s consecutivi e finisce quando la scorta si riprende.
        /// Scarsità = scorta bassa con entrata che non la risolve; abbondanza = scorta alta ferma.
        /// </summary>
        void UpdateNeeds(int t, SimTeam td, float dt)
        {
            if (Settings.Legacy(t)) { _needs[t] = default(AiNeeds); return; }
            float[] stock = { td.Food - td.ReserveFood, td.Wood - td.ReserveWood, td.Gold - td.ReserveGold };
            float[] rate = { td.FoodRate, td.WoodRate, td.GoldRate };
            float[] low = { 140f, 90f, 70f };
            float[] rateOk = { 2.5f, 1.5f, 1.0f };
            float[] glut = { 1200f, 900f, 900f };
            for (int r = 0; r < 3; r++)
            {
                bool short_ = stock[r] < low[r] && rate[r] < rateOk[r];
                bool plenty = stock[r] > glut[r];
                _needTimer[t, r] = short_ ? _needTimer[t, r] + dt : Math.Max(0f, _needTimer[t, r] - 2f * dt);
                _needTimer[t, 3 + r] = plenty ? _needTimer[t, 3 + r] + dt : 0f;
            }
            var n = new AiNeeds();
            n.Food = _needTimer[t, 0] > 25f; n.Wood = _needTimer[t, 1] > 25f; n.Gold = _needTimer[t, 2] > 25f;
            n.FoodGlut = _needTimer[t, 3] > 20f; n.WoodGlut = _needTimer[t, 4] > 20f; n.GoldGlut = _needTimer[t, 5] > 20f;
            _needs[t] = n;
        }

        /// <summary>
        /// Bisogno militare "chiudere": con una superiorità netta sul noto dell'esercito nemico (2,2×, almeno 60 soldati) non serve girare
        /// attorno né aspettare il raduno completo: si va dritti al Municipio e l'ondata non si chiude per stallo.
        /// </summary>
        bool DominantOver(int t, List<SimRegiment> own)
        {
            if (Settings.Legacy(t) || Settings.BattleMode) return false;
            float o = 0f;
            foreach (var r in own) o += r.Alive;
            float e = IntelForce(t, Vec2.Zero, 0f);
            return o >= 60f && o >= 2.2f * e;
        }

        /// <summary>Peso (moltiplicatore della distanza, più basso = preferito) con cui l'IA manda un lavoratore libero a un giacimento, secondo i bisogni.</summary>
        float NeedWeight(int team, BuildingKind kind)
        {
            var n = _needs[team];
            if (kind == BuildingKind.Fattoria) return n.Food ? 0.1f : 1f;
            if (kind == BuildingKind.Segheria) return n.Wood ? 0.15f : (n.Food && !n.Gold ? 2f : 1f);
            if (kind == BuildingKind.Miniera) return n.Gold ? 0.15f : (n.Food && !n.Wood ? 2f : 1f);
            return 1f;
        }

        static bool Serves(BuildingKind kind, AiNeeds n)
        {
            return (kind == BuildingKind.Fattoria && n.Food) || (kind == BuildingKind.Segheria && n.Wood) || (kind == BuildingKind.Miniera && n.Gold);
        }

        /// <summary>
        /// Con una scarsità in corso l'IA sposta lavoratori dai giacimenti che non servono (o dal più affollato) a quelli che servono:
        /// prima le fattorie senza lavoratore (ne raddoppia la resa), poi la segheria o la miniera meno servita. Un lavoratore per volta,
        /// per non svuotare un giacimento in un colpo solo.
        /// </summary>
        void AIRebalanceWorkers(int t)
        {
            var n = _needs[t];
            if (!n.Food && !n.Wood && !n.Gold) return;
            // Destinazione: il giacimento che serve con meno lavoratori (fattorie scoperte per prime)
            SimBuilding dest = null; int destHad = int.MaxValue;
            foreach (var b in Buildings)
            {
                if (b.Team != t || !IsGatherSite(b) || !Serves(b.Kind, n) || AiSiteDangerous(b)) continue;
                int had = WorkersAssigned(b);
                if (b.Kind == BuildingKind.Fattoria) { if (had > 0) continue; had = -1; }
                else if (had >= GatherCapOf(b)) continue;
                if (had < destHad) { destHad = had; dest = b; }
            }
            if (dest == null) return;
            // Chi c'è già vicino a lavorare non si sposta oltre il terzo lavoratore: rendimenti decrescenti
            if (dest.Kind != BuildingKind.Fattoria && destHad >= 3) return;
            // Donatore: prima un lavoratore libero, poi uno di un giacimento che non serve con più lavoratori
            SimWorker pick = null;
            foreach (var w in Workers) if (!w.Dead && w.Team == t && w.State == WorkerState.Idle) { pick = w; break; }
            if (pick == null)
            {
                SimBuilding donor = null; int dHad = 1;
                foreach (var b in Buildings)
                {
                    if (b.Team != t || !IsGatherSite(b) || Serves(b.Kind, n) || b.Kind == BuildingKind.Fattoria) continue;
                    int had = WorkersAssigned(b);
                    if (had > dHad) { dHad = had; donor = b; }
                }
                if (donor == null) return;
                float bd = float.MaxValue;
                foreach (var w in Workers)
                {
                    if (w.Dead || w.Site != donor.Id) continue;
                    float d = Vec2.DistanceSq(w.Pos, dest.Pos);
                    if (d < bd) { bd = d; pick = w; }
                }
            }
            if (pick != null) SendWorker(pick, WorkSpot(pick, dest), dest.Id);
        }

        public string NeedsDebug(int t)
        {
            var n = _needs[t];
            return "bisogni:" + (n.Food ? " CIBO" : "") + (n.Wood ? " LEGNO" : "") + (n.Gold ? " ORO" : "") + (n.FoodGlut ? " +cibo" : "") + (n.WoodGlut ? " +legno" : "") + (n.GoldGlut ? " +oro" : "");
        }
    }
}
