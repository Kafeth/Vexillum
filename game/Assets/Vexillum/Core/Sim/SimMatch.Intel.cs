using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Visione e conoscenza per squadra (nebbia di guerra). Ipotesi: terreno, giacimenti e posizioni di partenza sono noti
    /// (le mappe sono fisse e simmetriche); ciò che va visto è ciò che si muove o si costruisce: reggimenti ed edifici nemici.
    /// Le sorgenti di visione sono i propri reggimenti e i propri edifici, senza occlusione del terreno.
    /// Il modulo è quello che userà anche la nebbia di un giocatore umano (<see cref="IsVisibleTo"/>).
    /// </summary>
    public sealed partial class SimMatch
    {
        /// <summary>Ultimo avvistamento di un reggimento nemico.</summary>
        public struct IntelReg
        {
            public UnitClass Class;
            public int Alive;
            public Vec2 Pos;
            public float Seen;
        }

        /// <summary>Dopo questo tempo senza rivederlo, un reggimento nemico non conta più nella stima delle sue forze (s).</summary>
        public const float IntelTtl = 150f;
        const float IntelTick = 1f;

        readonly Dictionary<ushort, IntelReg>[] _intel = PerPlayerNew<Dictionary<ushort, IntelReg>>();
        readonly HashSet<ushort>[] _knownBuildings = PerPlayerNew<HashSet<ushort>>();
        // Reggimenti nemici in vista adesso (oggetti reali, aggiornati ogni IntelTick)
        readonly List<SimRegiment>[] _visibleEnemies = PerPlayerNew<List<SimRegiment>>();
        readonly float[] _capitalSeen = PerPlayer(-1e9f);
        float _intelTimer = 1e9f;
        bool _intelInit;

        /// <summary>Raggio di visione di un reggimento (m): la cavalleria vede più lontano, l'assedio meno.</summary>
        public static float VisionOfRegiment(SimRegiment r)
        {
            if (GameRules.IsSiegeClass(r.Class)) return 60f;
            return r.St.IsCavalry ? 130f : 90f;
        }

        /// <summary>Raggio di visione di un edificio (m).</summary>
        public static float VisionOfBuilding(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return 150f;
                case BuildingKind.Castello: return 180f;
                case BuildingKind.Torre: return 120f;
                default: return 55f;
            }
        }

        /// <summary>Vero se il punto è visibile alla squadra (<paramref name="pad"/> = raggio dell'oggetto osservato).</summary>
        public bool IsVisibleTo(int team, Vec2 p, float pad = 0f)
        {
            foreach (var r in Regiments)
            {
                if (!Allied(r.Team, team) || r.Alive <= 0) continue;
                float v = VisionOfRegiment(r) + pad;
                if (Vec2.DistanceSq(r.Centroid, p) <= v * v) return true;
            }
            foreach (var b in Buildings)
            {
                if (!Allied(b.Team, team) || b.Destroyed || !b.Complete) continue;
                float v = VisionOfBuilding(b.Kind) + pad;
                if (Vec2.DistanceSq(b.Pos, p) <= v * v) return true;
            }
            foreach (var w in Workers)
            {
                if (!Allied(w.Team, team) || w.Dead) continue;
                float v = GameRules.WorkerVision + pad;
                if (Vec2.DistanceSq(w.Pos, p) <= v * v) return true;
            }
            return false;
        }

        /// <summary>Conosce la squadra questo edificio? I propri sì; i nemici solo se visti (il Municipio è noto: la posizione di partenza lo è).</summary>
        public bool IsBuildingKnown(int team, SimBuilding b)
        {
            return Allied(b.Team, team) || _knownBuildings[team].Contains(b.Id);
        }

        /// <summary>Estrattore o altro edificio su un giacimento, ma solo se la squadra lo conosce.</summary>
        SimBuilding KnownOwner(int team, int deposit)
        {
            var o = DepositOwner[deposit];
            if (o == null || o.Destroyed) return null;
            return IsBuildingKnown(team, o) ? o : null;
        }

        /// <summary>Secondi trascorsi dall'ultima volta che la squadra ha visto il Municipio avversario.</summary>
        public float CapitalIntelAge(int team) { return Time - _capitalSeen[team]; }

        /// <summary>Forze nemiche note (ultimi avvistamenti non scaduti) entro il raggio dal punto; senza punto, tutte.</summary>
        float IntelForce(int team, Vec2 p, float radius)
        {
            float f = 0f;
            foreach (var kv in _intel[team])
                if (radius <= 0f || Vec2.Distance(kv.Value.Pos, p) < radius) f += kv.Value.Alive;
            return f;
        }

        void IntelUpdate(float dt)
        {
            _intelTimer += dt;
            if (_intelTimer < IntelTick) return;
            _intelTimer = 0f;
            if (!_intelInit)
            {
                _intelInit = true;
                for (int t = 0; t < N; t++) for (int o = 0; o < N; o++) if (!Allied(o, t)) _knownBuildings[t].Add(Teams[o].Municipio.Id);
            }
            for (int t = 0; t < N; t++)
            {
                if (Teams[t].Eliminated) continue;
                // Sorgenti di visione della squadra
                var srcPos = new List<Vec2>(); var srcR = new List<float>();
                foreach (var r in Regiments)
                    if (Allied(r.Team, t) && r.Alive > 0) { srcPos.Add(r.Centroid); srcR.Add(VisionOfRegiment(r)); }
                foreach (var b in Buildings)
                    if (Allied(b.Team, t) && !b.Destroyed && b.Complete) { srcPos.Add(b.Pos); srcR.Add(VisionOfBuilding(b.Kind)); }

                var intel = _intel[t];
                var vis = _visibleEnemies[t];
                vis.Clear();
                foreach (var e in Regiments)
                {
                    if (Allied(e.Team, t) || e.Alive <= 0) continue;
                    bool seen = false;
                    for (int i = 0; i < srcPos.Count && !seen; i++)
                        seen = Vec2.DistanceSq(srcPos[i], e.Centroid) <= srcR[i] * srcR[i];
                    if (!seen) continue;
                    vis.Add(e);
                    intel[e.Id] = new IntelReg { Class = e.Class == UnitClass.Speciale ? e.Archetype : e.Class, Alive = e.Alive, Pos = e.Centroid, Seen = Time };
                }
                // Informazioni scadute o sul posto visibile ma ormai vuoto/morto
                var drop = new List<ushort>();
                foreach (var kv in intel)
                {
                    if (Time - kv.Value.Seen > IntelTtl) { drop.Add(kv.Key); continue; }
                    if (kv.Value.Seen == Time) continue;
                    bool posVisible = false;
                    for (int i = 0; i < srcPos.Count && !posVisible; i++)
                        posVisible = Vec2.DistanceSq(srcPos[i], kv.Value.Pos) <= srcR[i] * srcR[i];
                    if (posVisible) drop.Add(kv.Key);
                }
                foreach (var id in drop) intel.Remove(id);

                // Edifici nemici: entrano nella conoscenza quando sono visti
                foreach (var b in Buildings)
                {
                    if (Allied(b.Team, t) || b.Destroyed) continue;
                    for (int i = 0; i < srcPos.Count; i++)
                    {
                        float v = srcR[i] + b.Radius;
                        if (Vec2.DistanceSq(srcPos[i], b.Pos) <= v * v)
                        {
                            _knownBuildings[t].Add(b.Id);
                            if (b.Kind == BuildingKind.Municipio) _capitalSeen[t] = Time;
                            break;
                        }
                    }
                }
            }
        }
    }
}
