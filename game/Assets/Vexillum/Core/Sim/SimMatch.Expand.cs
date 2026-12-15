using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Correzioni dell'IA di dicembre 2026, misurate contro l'IA precedente (SimSettings.Classic):
    /// <list type="bullet">
    /// <item>Espansione: segherie e miniere sui giacimenti liberi più sicuri, con un obiettivo per tier. Prima l'IA ne piazzava una
    /// solo dove un suo reggimento passava per caso (regola dei tempi senza lavoratori): in una partita tracciata una squadra ha
    /// giocato 33 minuti senza miniera, con 0,6 oro al secondo.</item>
    /// <item>Lavoratori: tanti quanti ne servono a fattorie ed estrattori, e via dai cantieri dove c'è il nemico (prima ne perdeva
    /// fino a 43 in mezz'ora, mandati uno dopo l'altro sugli stessi estrattori sotto attacco).</item>
    /// <item>Miglioramenti degli estrattori appena le scorte li pagano: prima chiedevano 120 di margine su legno e oro e non partivano mai.</item>
    /// </list>
    /// </summary>
    public sealed partial class SimMatch
    {
        /// <summary>Fino a quando (s di partita) l'edificio è considerato in pericolo dai lavoratori dell'IA.</summary>
        readonly Dictionary<ushort, float> _aiDanger = new Dictionary<ushort, float>();
        const float AiDangerRadius = 55f, AiDangerTime = 35f;

        bool AiSiteDangerous(SimBuilding b)
        {
            return _aiDanger.TryGetValue(b.Id, out float until) && until > Time;
        }

        /// <summary>Segherie e miniere volute al tier corrente (prima del limite dei giacimenti liberi).</summary>
        void ExtractorTargets(int t, SimTeam td, out int wood, out int gold)
        {
            int extra = Settings.LevelOf(t) == AiLevel.Difficile ? 1 : Settings.LevelOf(t) == AiLevel.Facile ? -1 : 0;
            // Tier 1: due segherie e una miniera (tre con Difficile), poi crescono col tier
            wood = td.Tier <= 1 ? 2 + Math.Max(0, extra) : 2 + td.Tier + extra;
            gold = td.Tier <= 1 ? 1 : td.Tier + extra + 1;
            if (gold < 1) gold = 1;
            var n = _needs[t];
            if (n.Wood) wood++;
            if (n.Gold) gold++;
        }

        /// <summary>
        /// Espansione: un estrattore per volta sul giacimento libero migliore (vicino al proprio Municipio, lontano dal nemico, senza
        /// nemici noti attorno). Il cantiere non ha bisogno di truppe, solo di lavoratori: li manda la logica dei lavoratori.
        /// </summary>
        void AIExpand(int t, SimTeam td)
        {
            if (Settings.Classic(t)) return;
            int seg = 0, min = 0, building = 0;
            foreach (var b in Buildings)
            {
                if (b.Team != t || b.Destroyed) continue;
                if (b.Kind == BuildingKind.Segheria) seg++;
                else if (b.Kind == BuildingKind.Miniera) min++;
                else continue;
                if (!b.Complete) building++;
            }
            int maxBuilding = Settings.LevelOf(t) == AiLevel.Difficile ? 2 : 1;
            if (building >= maxBuilding) return;
            ExtractorTargets(t, td, out int wantW, out int wantG);
            // Prima la risorsa più indietro rispetto all'obiettivo; a parità l'oro, che senza miniera non arriva quasi
            float lackW = wantW - seg, lackG = wantG - min;
            if (lackW <= 0f && lackG <= 0f) return;
            var first = lackG >= lackW ? BuildingKind.Miniera : BuildingKind.Segheria;
            var second = first == BuildingKind.Miniera ? BuildingKind.Segheria : BuildingKind.Miniera;
            foreach (var kind in new[] { first, second })
            {
                if ((kind == BuildingKind.Segheria ? lackW : lackG) <= 0f) continue;
                GameRules.BuildingCostFull(kind, out float cw, out float cg, out _);
                // L'estrattore è un investimento: passa davanti alla riserva del build order, non a quella per l'evoluzione
                // (salvo il primo di ogni tipo, che sblocca una risorsa)
                bool firstOfKind = kind == BuildingKind.Segheria ? seg == 0 : min == 0;
                // Rispetta le riserve (evoluzione, edificio del build order come la prima Caserma), salvo la prima segheria
                float reserve = kind == BuildingKind.Segheria && firstOfKind ? 0f : td.ReserveWood;
                if (td.Wood < cw + reserve || td.Gold < cg) continue;
                int dep = PickDeposit(t, td, kind);
                if (dep < 0) continue;
                if (TryPlace(t, kind, new Vec2(Map.Deposits[dep].X, Map.Deposits[dep].Z)) != null) return;
            }
        }

        /// <summary>Giacimento libero più conveniente del tipo, o -1: distanza dal proprio Municipio, penalità verso il nemico, scarto se ci sono nemici noti.</summary>
        int PickDeposit(int t, SimTeam td, BuildingKind kind)
        {
            var want = kind == BuildingKind.Segheria ? DepositKind.Legno : DepositKind.Oro;
            var foe = Teams[PrimaryFoe(t)].CapitalPos;
            int best = -1; float bestScore = float.MaxValue;
            for (int i = 0; i < Map.Deposits.Length; i++)
            {
                var d = Map.Deposits[i];
                if (d.Kind != want || DepositOwner[i] != null) continue;
                var p = new Vec2(d.X, d.Z);
                float own = Vec2.Distance(p, td.CapitalPos), enemy = Vec2.Distance(p, foe);
                // Mai nella metà nemica: lì i lavoratori muoiono e l'estrattore cade alla prima incursione
                if (enemy < own * 0.9f) continue;
                if (IntelForce(t, p, 90f) > 0f) continue;
                bool hostile = false;
                foreach (var b in Buildings)
                {
                    if (Allied(b.Team, t) || b.Destroyed || !IsBuildingKnown(t, b)) continue;
                    if ((b.Kind == BuildingKind.Torre || b.Kind == BuildingKind.Castello) && Vec2.Distance(b.Pos, p) < 110f) { hostile = true; break; }
                }
                if (hostile) continue;
                float score = own + Math.Max(0f, 1.6f * own - enemy) * 1.5f;
                if (score < bestScore && CanPlace(t, kind, p, out _)) { bestScore = score; best = i; }
            }
            return best;
        }

        /// <summary>Lavoratori voluti: uno per fattoria, tre per estrattore, più i costruttori; cresce con il tier.</summary>
        int AIWorkersWanted(int t, SimTeam td)
        {
            int farms = 0, extractors = 0, sites = 0;
            foreach (var b in Buildings)
            {
                if (b.Team != t || b.Destroyed) continue;
                if (b.Kind == BuildingKind.Fattoria) farms++;
                else if (b.Kind == BuildingKind.Segheria || b.Kind == BuildingKind.Miniera) extractors++;
                if (!b.Complete) sites++;
            }
            int per = Settings.LevelOf(t) == AiLevel.Facile ? 2 : 3;
            return farms + per * extractors + 2 + Math.Min(4, sites);
        }

        /// <summary>
        /// Lavoratori al sicuro: un lavoratore con un reggimento nemico visto a meno di <see cref="AiDangerRadius"/> (più l'ingombro del
        /// reggimento) scappa nella direzione opposta, e l'edificio a cui lavorava diventa pericoloso per <see cref="AiDangerTime"/> secondi:
        /// nessuno ci viene mandato. Vale anche vicino al Municipio, dove prima morivano a decine durante gli assalti alla base.
        /// </summary>
        void AIWorkerSafety(int t)
        {
            if (Settings.Classic(t)) return;
            var vis = _visibleEnemies[t];
            if (vis.Count == 0) return;
            var home = Teams[t].CapitalPos;
            foreach (var w in Workers)
            {
                if (w.Dead || w.Team != t) continue;
                SimRegiment threat = null; float td2 = float.MaxValue;
                foreach (var e in vis)
                {
                    if (e.Alive <= 0 || GameRules.IsNonCombat(e.Class)) continue;
                    float r = AiDangerRadius * 0.6f + Math.Min(20f, (float)Math.Sqrt(e.Alive) * 2f);
                    float d2 = Vec2.DistanceSq(e.Centroid, w.Pos);
                    if (d2 <= r * r && d2 < td2) { td2 = d2; threat = e; }
                }
                if (threat == null) continue;
                if (w.Site != 0) _aiDanger[w.Site] = Time + AiDangerTime;
                // Lontano dal nemico; se dietro c'è un ostacolo, verso il lato del Municipio opposto al nemico
                var away = Vec2.NormalizeSafe(w.Pos - threat.Centroid, Vec2.NormalizeSafe(home - threat.Centroid, new Vec2(1f, 0f)));
                var to = w.Pos + away * 45f;
                if (Map.IsBlockedAt(to.X, to.Y)) to = home + Vec2.NormalizeSafe(home - threat.Centroid, new Vec2(1f, 0f)) * (GameRules.MunicipioRadius + 30f);
                if (w.State == WorkerState.Moving && w.Site == 0 && Vec2.Distance(w.Dest, to) < 20f) continue;
                SendWorker(w, to, 0);
            }
            // Gli edifici con il nemico addosso restano pericolosi anche se nessuno ci lavorava
            foreach (var b in Buildings)
            {
                if (b.Team != t || b.Destroyed || b.Kind == BuildingKind.Municipio) continue;
                foreach (var e in vis)
                {
                    if (e.Alive <= 0 || GameRules.IsNonCombat(e.Class)) continue;
                    if (Vec2.DistanceSq(e.Centroid, b.Pos) <= AiDangerRadius * AiDangerRadius) { _aiDanger[b.Id] = Time + AiDangerTime; break; }
                }
            }
        }

        /// <summary>
        /// Miglioramenti degli estrattori (correzione): il più servito di lavoratori e più vicino a casa, appena le scorte lo pagano
        /// con un piccolo margine. Il cantiere deve essere servito (Municipio vicino o due soldati), sennò il miglioramento non avanza.
        /// </summary>
        void AIUpgradeExtractors(int t, SimTeam td)
        {
            var ai = _ai[t];
            if (ai.UpgradeMax < 2 || _aiSaving[t]) return;
            int upgrading = 0;
            SimBuilding pick = null; float pickScore = float.MaxValue;
            var n = _needs[t];
            foreach (var e in Buildings)
            {
                if (e.Team != t || e.Destroyed || !e.Complete) continue;
                if (e.Kind != BuildingKind.Segheria && e.Kind != BuildingKind.Miniera) continue;
                if (e.UpgradeTo > 0) { upgrading++; continue; }
                int to = e.Level + 1;
                if (to > ai.UpgradeMax || td.Tier < to) continue;
                if (WorkersAssigned(e) < 2 || AiSiteDangerous(e) || !IsSupported(e)) continue;
                GameRules.ExtractorUpgrade(to, out float uw, out float ug, out _);
                if (td.Wood < uw + 40f + td.ReserveWood || td.Gold < ug + 30f + td.ReserveGold) continue;
                bool serves = (e.Kind == BuildingKind.Segheria && n.Wood) || (e.Kind == BuildingKind.Miniera && n.Gold);
                float sc = e.Level * 1000f + Vec2.Distance(e.Pos, td.CapitalPos) - (serves ? 500f : 0f) - WorkersAssigned(e) * 20f;
                if (sc < pickScore) { pickScore = sc; pick = e; }
            }
            if (pick != null && upgrading < (Settings.LevelOf(t) == AiLevel.Difficile ? 2 : 1)) TryUpgradeExtractor(t, pick);
        }
    
        readonly float[] _aiSiegeSince = PerPlayer(-1f);
        readonly ushort[] _aiSiegeTarget = new ushort[SimSettings.MaxPlayers];
        /// <summary>Macchine d'assedio già partite contro il bersaglio corrente (le altre aspettano al punto di raduno).</summary>
        readonly HashSet<ushort>[] _aiSiegeReleased = PerPlayerNew<HashSet<ushort>>();

        /// <summary>Da dove arriva l'assalto: il centro delle macchine d'assedio dell'ondata, o dell'ondata, o dell'esercito.</summary>
        Vec2 AssaultFrom(int t, List<SimRegiment> own, Vec2 fallback)
        {
            Vec2 s = Vec2.Zero, w = Vec2.Zero; float ns = 0f, nw = 0f;
            foreach (var r in own)
            {
                if (!_aiWaveSet[t].Contains(r.Id)) continue;
                w += r.Centroid * r.Alive; nw += r.Alive;
                if (GameRules.IsSiegeClass(r.Class) && r.Class != UnitClass.Balista) { s += r.Centroid; ns++; }
            }
            if (ns > 0f) return s / ns;
            if (nw > 0f) return w / nw;
            return fallback;
        }

        /// <summary>
        /// Raduno delle macchine d'assedio davanti al bersaglio, fuori portata: le macchine aspettano al punto <paramref name="rally"/>
        /// e partono a gruppi, quando ce ne sono almeno due (o il 60% di quelle in arrivo) o dopo 60 s dal primo arrivo. Le partite
        /// restano partite; quelle che arrivano dopo aspettano il gruppo successivo. Prima ogni ariete caricava appena arrivato e cadeva
        /// da solo sotto torri e difensori (in una partita tracciata 17 arieti sparsi su 500 m, Municipio nemico intatto, 204 soldati contro 24).
        /// </summary>
        bool SiegeGathering(int t, List<SimRegiment> own, SimBuilding target, Vec2 from, out Vec2 rally)
        {
            float hold = target.Kind == BuildingKind.Castello ? 125f : target.Kind == BuildingKind.Torre ? 110f : 95f;
            var dir = Vec2.NormalizeSafe(from - target.Pos, ToEnemy(t) * -1f);
            rally = target.Pos + dir * hold;
            if (Map.IsBlockedAt(rally.X, rally.Y)) rally = target.Pos + dir * (hold + 30f);
            var released = _aiSiegeReleased[t];
            if (_aiSiegeTarget[t] != target.Id) { _aiSiegeTarget[t] = target.Id; released.Clear(); _aiSiegeSince[t] = -1f; }
            int waiting = 0, atRally = 0;
            foreach (var r in own)
            {
                if (!_aiWaveSet[t].Contains(r.Id) || !GameRules.IsSiegeClass(r.Class) || r.Class == UnitClass.Balista || released.Contains(r.Id)) continue;
                waiting++;
                if (Vec2.Distance(r.Centroid, rally) < 45f) atRally++;
            }
            if (atRally > 0 && _aiSiegeSince[t] < 0f) _aiSiegeSince[t] = Time;
            if (atRally == 0) _aiSiegeSince[t] = -1f;
            bool go = atRally > 0 && (atRally >= Math.Max(2, (int)Math.Ceiling(waiting * 0.6f)) || Time - _aiSiegeSince[t] > 60f);
            if (go)
            {
                foreach (var r in own)
                    if (_aiWaveSet[t].Contains(r.Id) && GameRules.IsSiegeClass(r.Class) && Vec2.Distance(r.Centroid, rally) < 45f) released.Add(r.Id);
                _aiSiegeSince[t] = -1f;
            }
            return waiting > 0;
        }

        /// <summary>La macchina deve ancora aspettare al raduno (non è tra quelle già partite).</summary>
        bool SiegeMustWait(int t, SimRegiment r) { return !_aiSiegeReleased[t].Contains(r.Id); }
    }
}
