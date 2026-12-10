using System;
using System.Collections.Generic;

namespace Vexillum.Core.Sim
{
    /// <summary>
    /// Visione e conoscenza per squadra (nebbia di guerra). Terreno, giacimenti e posizioni di partenza sono noti; ciò che va visto è
    /// ciò che si muove o si costruisce. Ogni <see cref="GameRules.VisionTick"/> s si calcola una griglia di visione (celle di 8 m)
    /// con un bit per giocatore: le sorgenti sono reggimenti, lavoratori ed edifici finiti, con raggio che cresce guardando in basso
    /// e crolla guardando in alto, e con la linea di vista coperta dal terreno (creste, bordi delle alture). La stessa griglia
    /// serve all'IA, alla scelta dei bersagli e alla nebbia del giocatore umano.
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

        // Griglia di visione: un bit per giocatore (fino a 8) per cella
        int _visN;
        byte[] _visMask, _visNext;
        float[] _visH;
        float _visTimer = 1e9f;
        readonly Dictionary<ushort, int[]> _visBuildingCells = new Dictionary<ushort, int[]>();
        readonly List<int> _visTmp = new List<int>();

        /// <summary>Raggio di visione di base di un reggimento (m), in piano.</summary>
        public static float VisionOfRegiment(SimRegiment r)
        {
            if (r.Class == UnitClass.Esploratore) return GameRules.VisionScout;
            if (GameRules.IsSiegeClass(r.Class)) return GameRules.VisionSiege;
            if (r.St.IsCavalry) return GameRules.VisionCavalry;
            return r.St.RangedDamage > 0f ? GameRules.VisionRanged : GameRules.VisionInfantry;
        }

        /// <summary>Raggio di visione di base di un edificio (m), in piano.</summary>
        public static float VisionOfBuilding(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return GameRules.VisionMunicipio;
                case BuildingKind.Castello: return GameRules.VisionCastello;
                case BuildingKind.Torre: return GameRules.VisionTorre;
                default: return GameRules.VisionBuilding;
            }
        }

        static float EyeOfBuilding(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return 10f;
                case BuildingKind.Castello: return 18f;
                case BuildingKind.Torre: return 16f;
                default: return 5f;
            }
        }

        /// <summary>Vede sopra le alture (niente cecità in salita, solo le montagne coprono): esploratori, torri, castelli.</summary>
        static bool HighSight(BuildingKind k) { return k == BuildingKind.Torre || k == BuildingKind.Castello; }

        void VisInit()
        {
            _visN = (int)Math.Ceiling(Map.Size / GameRules.VisionCell);
            _visMask = new byte[_visN * _visN];
            _visNext = new byte[_visN * _visN];
            _visH = new float[_visN * _visN];
            for (int iz = 0; iz < _visN; iz++)
                for (int ix = 0; ix < _visN; ix++)
                    _visH[iz * _visN + ix] = Map.HeightAt(VisX(ix), VisZ(iz));
        }

        float VisX(int ix) { return -Map.Half + (ix + 0.5f) * GameRules.VisionCell; }
        float VisZ(int iz) { return -Map.Half + (iz + 0.5f) * GameRules.VisionCell; }
        int VisCell(float x, float z)
        {
            int ix = (int)Math.Floor((x + Map.Half) / GameRules.VisionCell), iz = (int)Math.Floor((z + Map.Half) / GameRules.VisionCell);
            ix = ix < 0 ? 0 : (ix >= _visN ? _visN - 1 : ix);
            iz = iz < 0 ? 0 : (iz >= _visN ? _visN - 1 : iz);
            return iz * _visN + ix;
        }

        /// <summary>
        /// Celle viste da una sorgente in <paramref name="p"/> con raggio di base <paramref name="radius"/>, occhio a
        /// <paramref name="eye"/> m dal suolo. Con <paramref name="high"/> (esploratori, torri) non c'è cecità in salita e copre solo
        /// il terreno più alto del bersaglio stesso (una montagna, non il bordo dell'altura su cui sta il bersaglio).
        /// </summary>
        void VisCast(Vec2 p, float radius, float eye, bool high, List<int> outCells)
        {
            float h0 = Map.HeightAt(p.X, p.Y), eyeH = h0 + eye;
            float rmax = radius * (1f + GameRules.VisionUpGain);
            float cell = GameRules.VisionCell;
            int x0 = (int)Math.Floor((p.X - rmax + Map.Half) / cell), x1 = (int)Math.Floor((p.X + rmax + Map.Half) / cell);
            int z0 = (int)Math.Floor((p.Y - rmax + Map.Half) / cell), z1 = (int)Math.Floor((p.Y + rmax + Map.Half) / cell);
            if (x0 < 0) x0 = 0; if (z0 < 0) z0 = 0; if (x1 >= _visN) x1 = _visN - 1; if (z1 >= _visN) z1 = _visN - 1;
            float contact2 = GameRules.VisionContact * GameRules.VisionContact;
            for (int iz = z0; iz <= z1; iz++)
                for (int ix = x0; ix <= x1; ix++)
                {
                    float cx = VisX(ix), cz = VisZ(iz);
                    float dx = cx - p.X, dz = cz - p.Y, d2 = dx * dx + dz * dz;
                    if (d2 > rmax * rmax) continue;
                    int c = iz * _visN + ix;
                    if (d2 <= contact2) { outCells.Add(c); continue; }
                    float ht = _visH[c], dh = h0 - ht;
                    float reach;
                    if (dh >= 0f) reach = radius * (1f + GameRules.VisionUpGain * Math.Min(dh, GameRules.VisionUpRef) / GameRules.VisionUpRef);
                    else if (high) reach = radius * Math.Max(0.75f, 1f + dh / 80f);
                    else reach = radius * Math.Max(0f, 1f + dh / GameRules.VisionUphillBlind);
                    if (d2 > reach * reach) continue;
                    // Linea di vista: campioni ogni ~10 m tra l'occhio e il bersaglio (1,5 m da terra)
                    float d = (float)Math.Sqrt(d2), tgt = ht + 1.5f;
                    int n = (int)(d / 10f);
                    bool clear = true;
                    for (int k = 1; k < n && clear; k++)
                    {
                        float f = k / (float)n;
                        float hs = Map.HeightAt(p.X + dx * f, p.Y + dz * f);
                        float line = eyeH + (tgt - eyeH) * f;
                        // Copre solo il terreno più alto di chi guarda: dall'alto si vede tutto ciò che sta sotto (niente angoli morti
                        // sotto il bordo dell'altura), dal basso il bordo dell'altura copre chi sta sopra
                        if (hs <= h0 + 1f) continue;
                        if (high) { if (hs > Math.Max(line, ht) + 2f) clear = false; }
                        else if (hs > line + 0.3f) clear = false;
                    }
                    if (clear) outCells.Add(c);
                }
        }

        void VisMark(List<int> cells, byte bits)
        {
            for (int i = 0; i < cells.Count; i++) _visNext[cells[i]] |= bits;
        }

        byte AlliedBits(int team)
        {
            byte b = 0;
            for (int o = 0; o < N; o++) if (Allied(o, team)) b |= (byte)(1 << o);
            return b;
        }

        void VisionUpdate(float dt)
        {
            if (_visMask == null) VisInit();
            _visTimer += dt;
            if (_visTimer < GameRules.VisionTick) return;
            _visTimer = 0f;
            Array.Clear(_visNext, 0, _visNext.Length);
            var bitsOf = new byte[N];
            for (int t = 0; t < N; t++) bitsOf[t] = AlliedBits(t);
            foreach (var r in Regiments)
            {
                if (r.Alive <= 0 || r.Destroyed) continue;
                _visTmp.Clear();
                bool scout = r.Class == UnitClass.Esploratore;
                VisCast(r.Centroid, VisionOfRegiment(r), scout ? 4f : (r.St.IsCavalry ? 3f : 2f), scout, _visTmp);
                VisMark(_visTmp, bitsOf[r.Team]);
            }
            foreach (var w in Workers)
            {
                if (w.Dead) continue;
                _visTmp.Clear();
                VisCast(w.Pos, GameRules.WorkerVision, 1.8f, false, _visTmp);
                VisMark(_visTmp, bitsOf[w.Team]);
            }
            foreach (var b in Buildings)
            {
                if (b.Destroyed || !b.Complete) continue;
                // Gli edifici non si muovono: le loro celle si calcolano una volta sola
                if (!_visBuildingCells.TryGetValue(b.Id, out var cells))
                {
                    var tmp = new List<int>();
                    VisCast(b.Pos, VisionOfBuilding(b.Kind) + b.Radius, EyeOfBuilding(b.Kind), HighSight(b.Kind), tmp);
                    cells = tmp.ToArray();
                    _visBuildingCells[b.Id] = cells;
                }
                byte bits = bitsOf[b.Team];
                for (int i = 0; i < cells.Length; i++) _visNext[cells[i]] |= bits;
            }
            if (Settings.RevealAll) for (int i = 0; i < _visNext.Length; i++) _visNext[i] = 0xFF;
            var swap = _visMask; _visMask = _visNext; _visNext = swap;
        }

        /// <summary>Il punto (con il suo raggio <paramref name="pad"/>) è visibile alla squadra adesso.</summary>
        public bool IsVisibleTo(int team, Vec2 p, float pad = 0f)
        {
            if (_visMask == null) return false;
            byte bit = (byte)(1 << team);
            if ((_visMask[VisCell(p.X, p.Y)] & bit) != 0) return true;
            if (pad <= 2f) return false;
            float q = pad * 0.7f;
            return (_visMask[VisCell(p.X + q, p.Y + q)] & bit) != 0 || (_visMask[VisCell(p.X - q, p.Y + q)] & bit) != 0
                || (_visMask[VisCell(p.X + q, p.Y - q)] & bit) != 0 || (_visMask[VisCell(p.X - q, p.Y - q)] & bit) != 0;
        }

        /// <summary>Cella di visione vista dalla squadra (per la nebbia: x, z in metri).</summary>
        public bool IsPointVisible(int team, float x, float z)
        {
            return _visMask != null && (_visMask[VisCell(x, z)] & (1 << team)) != 0;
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
            VisionUpdate(dt);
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
                var intel = _intel[t];
                var vis = _visibleEnemies[t];
                vis.Clear();
                foreach (var e in Regiments)
                {
                    if (Allied(e.Team, t) || e.Alive <= 0) continue;
                    if (!IsVisibleTo(t, e.Centroid, 4f)) continue;
                    vis.Add(e);
                    intel[e.Id] = new IntelReg { Class = e.Class == UnitClass.Speciale ? e.Archetype : e.Class, Alive = e.Alive, Pos = e.Centroid, Seen = Time };
                }
                // Informazioni scadute o sul posto visibile ma ormai vuoto/morto
                var drop = new List<ushort>();
                foreach (var kv in intel)
                {
                    if (Time - kv.Value.Seen > IntelTtl) { drop.Add(kv.Key); continue; }
                    if (kv.Value.Seen == Time) continue;
                    if (IsVisibleTo(t, kv.Value.Pos)) drop.Add(kv.Key);
                }
                foreach (var id in drop) intel.Remove(id);

                // Edifici nemici: entrano nella conoscenza quando sono visti
                foreach (var b in Buildings)
                {
                    if (Allied(b.Team, t) || b.Destroyed) continue;
                    if (IsVisibleTo(t, b.Pos, b.Radius))
                    {
                        _knownBuildings[t].Add(b.Id);
                        if (b.Kind == BuildingKind.Municipio) _capitalSeen[t] = Time;
                    }
                }
            }
        }
    }
}
