using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        // Soldati in array paralleli, ordinati per id crescente (la compattazione mantiene l'ordine).
        int _n;
        float[] _px = new float[4096], _py = new float[4096];
        float[] _hp = new float[4096], _cd = new float[4096], _run = new float[4096];
        // Soldati incastrati: secondi senza avanzare, e deviazione in corso (tappa e secondi rimasti)
        float[] _stk = new float[4096], _dtx = new float[4096], _dty = new float[4096], _dtt = new float[4096];
        int[] _slot = new int[4096], _lastVolley = new int[4096], _cell = new int[4096], _next = new int[4096];
        uint[] _id = new uint[4096];
        SimRegiment[] _reg = new SimRegiment[4096];
        readonly int[] _head = MakeHead();

        struct Hit { public int Target; public float Amount; public SimRegiment Src; }
        struct ArrowSpawn { public Vec2 From, To; public float Damage, Delay, Splash, BMul, SMul; public bool Siege; public int Team; public SimRegiment Src; }
        struct Arrow
        {
            public float Px, Py, Pz, Vx, Vy, Vz, Delay, Damage, Splash, BMul, SMul; public bool Siege;
            public int Team;
            public SimRegiment Src;
        }

        readonly List<Hit> _hits = new List<Hit>();
        readonly List<ArrowSpawn> _spawns = new List<ArrowSpawn>();
        readonly List<Arrow> _arrows = new List<Arrow>();

        public int SoldierCount { get { return _n; } }

        // Accesso in sola lettura per la presentazione (gioco Unity): indici 0..SoldierCount-1, validi fino al passo successivo.
        public uint SoldierId(int i) { return _id[i]; }
        public float SoldierX(int i) { return _px[i]; }
        public float SoldierZ(int i) { return _py[i]; }
        public SimRegiment SoldierRegiment(int i) { return _reg[i]; }
        /// <summary>Vita del soldato in frazione del massimo (0..1).</summary>
        public float SoldierHealth(int i) { float m = _reg[i].St.Health; return m > 0f ? _hp[i] / m : 0f; }
        /// <summary>Proiettili in volo (frecce, dardi, pietre) per la presentazione.</summary>
        public int ProjectileCount { get { return _arrows.Count; } }
        /// <summary>Posizione e velocità del proiettile <paramref name="i"/>; false se è ancora in attesa di partire (raffica scaglionata).</summary>
        public bool GetProjectile(int i, out float x, out float y, out float z, out float vx, out float vy, out float vz, out bool heavy)
        {
            var a = _arrows[i];
            x = a.Px; y = a.Py; z = a.Pz; vx = a.Vx; vy = a.Vy; vz = a.Vz;
            heavy = a.Splash > 0f;
            return a.Delay <= 0f;
        }

        static int[] MakeHead()
        {
            var h = new int[GridSide * GridSide];
            for (int i = 0; i < h.Length; i++) h[i] = -1;
            return h;
        }

        void EnsureSoldierCapacity(int need)
        {
            if (need <= _px.Length) return;
            int cap = Math.Max(need, _px.Length * 2);
            Array.Resize(ref _px, cap); Array.Resize(ref _py, cap);
            Array.Resize(ref _hp, cap); Array.Resize(ref _cd, cap); Array.Resize(ref _run, cap);
            Array.Resize(ref _slot, cap); Array.Resize(ref _lastVolley, cap); Array.Resize(ref _cell, cap); Array.Resize(ref _next, cap);
            Array.Resize(ref _id, cap); Array.Resize(ref _reg, cap);
            Array.Resize(ref _stk, cap); Array.Resize(ref _dtx, cap); Array.Resize(ref _dty, cap); Array.Resize(ref _dtt, cap);
        }

        static int CellOf(float x, float y)
        {
            int cx = (int)Math.Floor(x / CellSize) + GridHalf;
            int cz = (int)Math.Floor(y / CellSize) + GridHalf;
            if (cx < 0) cx = 0; else if (cx >= GridSide) cx = GridSide - 1;
            if (cz < 0) cz = 0; else if (cz >= GridSide) cz = GridSide - 1;
            return cz * GridSide + cx;
        }

        /// <summary>Griglia → decisione e movimento → frecce → danni → somme per reggimento (stesso ordine dei job ECS).</summary>
        void SoldierUpdate(float dt)
        {
            int n = _n;
            for (int i = 0; i < n; i++)
            {
                int c = CellOf(_px[i], _py[i]);
                _cell[i] = c;
                _next[i] = _head[c];
                _head[c] = i;
            }
            _hits.Clear();
            _spawns.Clear();
            uint tick = (uint)StepCount;

            for (int i = 0; i < n; i++)
            {
                var reg = _reg[i];
                var st = reg.St;
                _cd[i] -= dt;
                bool inMelee = false;

                float px = _px[i], py = _py[i];
                float speed = st.Speed * MoveSpeedMul(reg);
                Vec2 desired = Formation.SlotPosition(reg.Anchor, reg.Facing, reg.Columns, reg.FormationSize, reg.Spacing, _slot[i], reg.Kind);
                Vec2 face = reg.Facing;

                float sepX = 0f, sepY = 0f;
                int enemy = -1;
                if (reg.EnemyDistance < 40f || reg.Mode == RegimentMode.Combattimento || reg.FormationSize <= 1) // i soldati singoli si scostano sempre: non si sovrappongono
                {
                    float best = CellSize * CellSize;
                    float personal = reg.Spacing * 0.55f;
                    int cell = _cell[i];
                    int cx = cell % GridSide, cz = cell / GridSide;
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int x = cx + dx, z = cz + dz;
                            if (x < 0 || z < 0 || x >= GridSide || z >= GridSide) continue;
                            for (int k = _head[z * GridSide + x]; k >= 0; k = _next[k])
                            {
                                if (k == i) continue;
                                float ddx = _px[k] - px, ddy = _py[k] - py;
                                float d2 = ddx * ddx + ddy * ddy;
                                if (!Allied(_reg[k].Team, reg.Team))
                                {
                                    if (d2 < best) { best = d2; enemy = k; }
                                }
                                else if (d2 < personal * personal && d2 > 1e-6f)
                                {
                                    float d = (float)Math.Sqrt(d2);
                                    float f = (personal - d) / d;
                                    sepX -= ddx * f;
                                    sepY -= ddy * f;
                                }
                            }
                        }
                }

                if (enemy >= 0 && GameRules.IsNonCombat(reg.Class)) enemy = -1; // gli esploratori non combattono
                if (enemy >= 0 && reg.Mode == RegimentMode.Marcia) enemy = -1; // in marcia non si colpisce: si passa e basta
                if (enemy >= 0)
                {
                    float ex = _px[enemy] - px, ey = _py[enemy] - py;
                    float dist = Math.Max((float)Math.Sqrt(ex * ex + ey * ey), 1e-4f);
                    face = new Vec2(ex / dist, ey / dist);
                    if (dist <= st.MeleeRange)
                    {
                        inMelee = true;
                        desired = new Vec2(px, py);
                        if (_cd[i] <= 0f)
                        {
                            float dmg = st.MeleeDamage * HeightMul(new Vec2(px, py), new Vec2(_px[enemy], _py[enemy]));
                            if (_reg[enemy].Archetype == UnitClass.CavalleriaPesante) dmg *= st.BonusVsCavalry;
                            if (st.ChargeBonus > 0f && _run[i] > 20f)
                                dmg *= 1f + st.ChargeBonus * (Teams[reg.Team].Techs[GameRules.TechCaricaGrifone] ? GameRules.GriffinChargeMul : 1f)
                                                           * (reg.Kind == FormationKind.Cuneo ? GameRules.WedgeChargeMul : 1f);
                            dmg *= st.UnitFactor * AttackMul(reg.Team, 0);
                            _hits.Add(new Hit { Target = enemy, Amount = dmg, Src = reg });
                            _cd[i] = st.MeleeInterval * Hash.Range(_salt ^ _id[i] * 7919u, tick, 0.85f, 1.15f);
                            _run[i] = 0f;
                        }
                    }
                    else if (reg.Mode == RegimentMode.Combattimento || dist < 2.5f)
                    {
                        desired = new Vec2(_px[enemy], _py[enemy]) - face * (st.MeleeRange * 0.85f);
                    }
                }

                else if (reg.EnemyBuilding != null && !reg.EnemyBuilding.Destroyed)
                {
                    var bd = reg.EnemyBuilding;
                    float bx = bd.Pos.X - px, by = bd.Pos.Y - py;
                    float bl = Math.Max((float)Math.Sqrt(bx * bx + by * by), 1e-4f);
                    float edge = bl - bd.Radius;
                    if (edge <= st.MeleeRange + 0.5f)
                    {
                        inMelee = true;
                        desired = new Vec2(px, py);
                        face = new Vec2(bx / bl, by / bl);
                        if (_cd[i] <= 0f)
                        {
                            float dmg = st.MeleeDamage * GameRules.BuildingMeleeFactor * st.BuildingFactor * GameRules.BuildingDamageMul(GameRules.IsSiegeClass(reg.Class), bd.Kind) * AttackMul(reg.Team, 0);
                            DamageBuilding(bd, dmg, reg);
                            _cd[i] = st.MeleeInterval * Hash.Range(_salt ^ _id[i] * 7919u, tick, 0.85f, 1.15f);
                            _run[i] = 0f;
                        }
                    }
                    else if (reg.Mode == RegimentMode.Combattimento && st.RangedDamage <= 0f)
                    {
                        desired = bd.Pos - new Vec2(bx / bl, by / bl) * (bd.Radius + st.MeleeRange * 0.85f);
                    }
                }

                // Tiro: ogni arciere scocca una freccia per ogni nuova salva del reggimento
                if (st.RangedDamage > 0f && reg.VolleyCounter != _lastVolley[i])
                {
                    _lastVolley[i] = reg.VolleyCounter;
                    if (!inMelee && reg.Mode == RegimentMode.Combattimento)
                    {
                        uint seed = _id[i] * 2654435761u + (uint)reg.VolleyCounter;
                        float ang = Hash.Unit(_salt ^ seed, 11u) * 6.2831853f;
                        float rad = (float)Math.Sqrt(Hash.Unit(_salt ^ seed, 12u)) * reg.VolleySpread;
                        _spawns.Add(new ArrowSpawn
                        {
                            From = new Vec2(px, py),
                            To = reg.VolleyTarget + new Vec2((float)Math.Sin(ang), (float)Math.Cos(ang)) * rad,
                            Damage = st.RangedDamage * AttackMul(reg.Team, 1) * HeightMul(new Vec2(px, py), reg.VolleyTarget), Delay = Hash.Range(_salt ^ seed, 13u, 0f, 0.7f), Team = reg.Team, Src = reg, Splash = st.Splash, BMul = st.BuildingFactor, Siege = GameRules.IsSiegeClass(reg.Class), SMul = st.SiegeFactor,
                        });
                    }
                }

                // Deviazione: un soldato rimasto dietro una roccia segue il percorso sulla griglia finché non vede di nuovo il suo posto
                if (_dtt[i] > 0f)
                {
                    if (inMelee) _dtt[i] = 0f;
                    else
                    {
                        _dtt[i] -= dt;
                        float wx = _dtx[i] - px, wy = _dty[i] - py;
                        if (wx * wx + wy * wy < 6.25f)
                        {
                            var here = new Vec2(px, py);
                            if (NavFor[reg.Team].LineClear(here, desired)) _dtt[i] = 0f;
                            else { var w = NavFor[reg.Team].Unstick(here, desired); _dtx[i] = w.X; _dty[i] = w.Y; _dtt[i] = 8f; }
                        }
                        if (_dtt[i] > 0f) desired = new Vec2(_dtx[i], _dty[i]);
                    }
                }

                // Movimento
                float tx = desired.X - px, ty = desired.Y - py;
                float toLen = (float)Math.Sqrt(tx * tx + ty * ty);
                float vx = 0f, vy = 0f;
                if (toLen > 0.05f)
                {
                    float catchUp = toLen > 4f ? 1.3f : 1f;
                    float v0 = Math.Min(toLen / dt, speed * catchUp);
                    vx = tx / toLen * v0;
                    vy = ty / toLen * v0;
                }
                // Separazione: una piccola sovrapposizione si ignora e in mischia la spinta è debole, così chi combatte resta al suo posto
                // invece di scostarsi a scatti a ogni passo (prima i soldati in mischia si agitavano di continuo)
                float sepL2 = sepX * sepX + sepY * sepY;
                float dead = reg.Spacing * 0.12f;
                if (sepL2 > dead * dead)
                {
                    float sk = inMelee ? 0.8f : 3f;
                    vx += sepX * sk;
                    vy += sepY * sk;
                }
                float vl0 = (float)Math.Sqrt(vx * vx + vy * vy);
                if (vl0 > 1e-4f)
                {
                    float sf = SlopeFactor(px, py, vx / vl0, vy / vl0);
                    vx *= sf; vy *= sf;
                }
                float nx = px + vx * dt, ny = py + vy * dt;
                if (Map.IsBlockedAt(nx, ny) && !Map.IsBlockedAt(px, py))
                {
                    // Parete o montagna: scivola lungo un asse se possibile, altrimenti resta
                    if (!Map.IsBlockedAt(nx, py)) ny = py;
                    else if (!Map.IsBlockedAt(px, ny)) nx = px;
                    else
                    {
                        // Angolo: prova direzioni ruotate di 45° e 90° (prima i soldati restavano incastrati negli spigoli tra le celle)
                        float mx = nx - px, my = ny - py;
                        nx = px; ny = py;
                        for (int a = 1; a <= 4; a++)
                        {
                            float ang = (a & 1) == 1 ? (a + 1) / 2 * 0.785398f : -(a / 2) * 0.785398f;
                            float ca = (float)Math.Cos(ang), sa = (float)Math.Sin(ang);
                            float qx = px + mx * ca - my * sa, qy = py + mx * sa + my * ca;
                            if (!Map.IsBlockedAt(qx, qy)) { nx = qx; ny = qy; break; }
                        }
                    }
                }
                if (_foeWalls[reg.Team].Count > 0 && WallBlocks(reg.Team, nx, ny) && !WallBlocks(reg.Team, px, py))
                {
                    // Muro nemico: scivola lungo un asse se libero, altrimenti si ferma
                    if (!WallBlocks(reg.Team, nx, py) && !Map.IsBlockedAt(nx, py)) ny = py;
                    else if (!WallBlocks(reg.Team, px, ny) && !Map.IsBlockedAt(px, ny)) nx = px;
                    else { nx = px; ny = py; }
                }
                // Incastrato: vuole andare lontano ma non si muove (parete concava, rocce sparse)
                if (!inMelee && toLen > 6f && (nx - px) * (nx - px) + (ny - py) * (ny - py) < 0.04f * speed * speed * dt * dt)
                {
                    _stk[i] += dt;
                    if (_stk[i] > 1.5f)
                    {
                        _stk[i] = 0f;
                        var w = NavFor[reg.Team].Unstick(new Vec2(px, py), _dtt[i] > 0f ? reg.Anchor : desired);
                        _dtx[i] = w.X; _dty[i] = w.Y; _dtt[i] = 8f;
                    }
                }
                else if (_stk[i] > 0f) _stk[i] = Math.Max(0f, _stk[i] - dt);
                _px[i] = nx;
                _py[i] = ny;
                float vlen = (float)Math.Sqrt(vx * vx + vy * vy);
                if (vlen > st.Speed * MoveSpeedMul(reg) * 0.7f) _run[i] += vlen * dt;
                else if (!inMelee) _run[i] = 0f;
            }

            TowersUpdate(dt);
            UpdateArrows(dt);

            // Applicazione dei danni (simultanea)
            for (int h = 0; h < _hits.Count; h++)
            {
                var hit = _hits[h];
                ApplyHit(hit.Target, hit.Amount, hit.Src, true);
            }

            // Pulizia della griglia, poi somme per reggimento e compattazione dei morti
            for (int i = 0; i < n; i++) _head[_cell[i]] = -1;
            foreach (var r in Regiments) { r.AccValid = true; r.AccCount = 0; r.AccSum = Vec2.Zero; }
            int j = 0;
            for (int i = 0; i < n; i++)
            {
                if (_hp[i] <= 0f) continue;
                var r = _reg[i];
                int slot = _slot[i];
                if (r.Reform) slot = r.AccCount;
                r.AccCount++;
                r.AccSum += new Vec2(_px[i], _py[i]);
                if (j != i)
                {
                    _px[j] = _px[i]; _py[j] = _py[i]; _hp[j] = _hp[i]; _cd[j] = _cd[i]; _run[j] = _run[i];
                    _lastVolley[j] = _lastVolley[i]; _id[j] = _id[i]; _reg[j] = r;
                    _stk[j] = _stk[i]; _dtx[j] = _dtx[i]; _dty[j] = _dty[i]; _dtt[j] = _dtt[i];
                }
                _slot[j] = slot;
                j++;
            }
            for (int k = j; k < n; k++) _reg[k] = null;
            // I soldati nati durante questo passo non esistono ancora (i reggimenti si creano a fine passo), quindi n == _n
            _n = j;
        }

        void DamageBuilding(SimBuilding b, float amount, SimRegiment src)
        {
            if (b.Hp <= 0f || Settings.BattleMode) return; // battaglia campale: gli edifici non si danneggiano
            if (Teams[b.Team].Techs[GameRules.TechMuratura]) amount *= GameRules.MasonryDamageMul;
            if (Teams[b.Team].Techs[GameRules.TechArchitettura]) amount *= GameRules.MasonryDamageMul;
            if (src != null && GameRules.IsSiegeClass(src.Class) && Teams[src.Team].Techs[GameRules.TechIngegneria]) amount *= GameRules.EngineeringMul;
            if (b.Kind == BuildingKind.Muro && (src == null || !GameRules.IsSiegeClass(src.Class))) amount *= GameRules.WallNonSiegeDamageMul;
            if (src != null) src.DamageDealt += Math.Min(b.Hp, amount);
            if (src != null && _firstHitAt[b.Team] < 0f) _firstHitAt[b.Team] = Time;
            b.Hp -= amount;
        }

        bool WallBlocks(int team, float x, float y)
        {
            var list = _foeWalls[team];
            for (int i = 0; i < list.Count; i++)
            {
                var w = list[i];
                float r = w.Radius + GameRules.WallMargin;
                float dx = w.Pos.X - x, dy = w.Pos.Y - y;
                if (dx * dx + dy * dy < r * r) return true;
            }
            return false;
        }

        /// <summary>Raccoglie fino a buf.Length soldati nemici (di una squadra diversa da <paramref name="team"/>) vivi entro il raggio.</summary>
        int GatherEnemies(Vec2 pos, float range, int team, int[] buf)
        {
            int n = 0;
            int c0 = CellOf(pos.X - range, pos.Y - range), c1 = CellOf(pos.X + range, pos.Y + range);
            int x0 = c0 % GridSide, z0 = c0 / GridSide, x1 = c1 % GridSide, z1 = c1 / GridSide;
            float r2 = range * range;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    for (int k = _head[z * GridSide + x]; k >= 0; k = _next[k])
                    {
                        if (Allied(_reg[k].Team, team) || _hp[k] <= 0f) continue;
                        float dx = _px[k] - pos.X, dy = _py[k] - pos.Y;
                        if (dx * dx + dy * dy > r2) continue;
                        buf[n++] = k;
                        if (n == buf.Length) return n;
                    }
            return n;
        }

        readonly int[] _gather = new int[96];

        /// <summary>Colpo ad area: danneggia tutti i soldati nemici nel raggio e gli edifici nemici toccati.</summary>
        void SplashDamage(Vec2 center, float radius, float damage, int team, SimRegiment src, float buildingMul, bool siege = true)
        {
            var buf = new int[512];
            // Le unità sono distanziate SpacingScale volte di più: il raggio sui soldati cresce come la spaziatura, così ogni colpo
            // prende la stessa quota di reggimento e lo stesso danno per bersaglio di progetto (gli edifici usano il raggio originale)
            int n = GatherEnemies(center, radius * GameRules.SpacingScale, team, buf);
            for (int i = 0; i < n; i++) ApplyHit(buf[i], damage, src);
            foreach (var b in Buildings)
            {
                if (Allied(b.Team, team) || b.Destroyed) continue;
                float rr = radius + b.Radius;
                float dx = b.Pos.X - center.X, dy = b.Pos.Y - center.Y;
                if (dx * dx + dy * dy <= rr * rr) DamageBuilding(b, damage * GameRules.BuildingArrowFactor * buildingMul * GameRules.BuildingDamageMul(siege, b.Kind), src);
            }
        }

        /// <summary>Torri e castelli: a ogni raffica colpiscono i soldati nemici a portata (tiro diretto, concentrato sul più vicino).</summary>
        void TowersUpdate(float dt)
        {
            uint tick = (uint)StepCount;
            for (int bi = 0; bi < Buildings.Count; bi++)
            {
                var b = Buildings[bi];
                if (b.Destroyed || !b.Complete) continue;
                float range, damage, interval, splash, minRange; int shots;
                if (b.Kind == BuildingKind.Muro && b.Level >= 3)
                {
                    range = GameRules.WallArcherRange; shots = GameRules.WallArcherShots; damage = GameRules.WallArcherDamage;
                    interval = GameRules.WallArcherInterval; splash = 0f; minRange = 0f;
                }
                else if (!GameRules.BuildingWeapon(b.Kind, out range, out shots, out damage, out interval, out splash, out minRange)) continue;
                if (b.Kind == BuildingKind.Torre)
                {
                    int tl = TowerLevel(b.Team);
                    damage *= 1f + GameRules.TowerDamageStep * tl;
                    range += GameRules.TowerRangeStep * tl;
                    if (tl >= 2) shots += tl - 1;
                }
                b.FireTimer -= dt;
                if (b.FireTimer > 0f) continue;
                int n = GatherEnemies(b.Pos, range, b.Team, _gather);
                if (minRange > 0f)
                {
                    int m = 0;
                    for (int i = 0; i < n; i++)
                        if (Vec2.Distance(new Vec2(_px[_gather[i]], _py[_gather[i]]), b.Pos) >= minRange) _gather[m++] = _gather[i];
                    n = m;
                }
                if (n == 0) { b.FireTimer = 0.3f; continue; }
                b.FireTimer = interval;
                uint seed = tick * 2654435761u + b.Id * 40503u;
                if (splash > 0f)
                {
                    int k = _gather[(int)(Hash.Unit(_salt ^ seed, 21u) * n) % n];
                    var at = new Vec2(_px[k], _py[k]);
                    SplashDamage(at, splash, damage * HeightMul(b.Pos, at), b.Team, null, 3f);
                }
                else
                {
                    // Fuoco concentrato: tutte le frecce della raffica sul soldato nemico più vicino
                    int best = _gather[0];
                    float bd = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        int k = _gather[i];
                        float dx = _px[k] - b.Pos.X, dy = _py[k] - b.Pos.Y;
                        float d2 = dx * dx + dy * dy;
                        if (d2 < bd) { bd = d2; best = k; }
                    }
                    float dmg = damage * HeightMul(b.Pos, new Vec2(_px[best], _py[best]));
                    float reach = b.Radius + GameRules.MurderHolesReach;
                    if (bd <= reach * reach && Teams[b.Team].Techs[GameRules.TechCaditoie]) dmg *= GameRules.MurderHolesMul;
                    for (int s = 0; s < shots; s++)
                        ApplyHit(best, dmg, null);
                }
            }
        }

        /// <summary>Danno subito per le tecnologie: allevamento (cavalleria), carroccio (fanteria dei Comuni).</summary>
        float TechDamageTakenMul(SimRegiment r)
        {
            var td = Teams[r.Team];
            var p = GameRules.ProducerOf(r.Class);
            float m = 1f;
            if (p == BuildingKind.Scuderia && td.Techs[GameRules.TechAllevamento]) m /= GameRules.HorseHpMul;
            if ((p == BuildingKind.Caserma || r.Class == UnitClass.Speciale && !r.St.IsCavalry && r.St.RangedDamage <= 0f) && td.Techs[GameRules.TechCarroccio]) m *= GameRules.CarroccioDamageMul;
            return m;
        }

        /// <summary>Velocità di movimento: tecnologie e formazione (colonna più veloce fuori dal combattimento, quadrato lento).</summary>
        float MoveSpeedMul(SimRegiment r)
        {
            float m = TechSpeedMul(r);
            if (r.Kind == FormationKind.Colonna && r.Mode != RegimentMode.Combattimento) m *= GameRules.ColumnSpeedMul;
            else if (r.Kind == FormationKind.Quadrato) m *= GameRules.SquareSpeedMul;
            return m;
        }

        /// <summary>Danno subito per la formazione del bersaglio (<paramref name="melee"/>: colpo in mischia; <paramref name="src"/> può mancare: torri).</summary>
        static float FormationTakenMul(SimRegiment target, SimRegiment src, bool melee)
        {
            switch (target.Kind)
            {
                case FormationKind.Colonna: return GameRules.ColumnDamageTakenMul;
                case FormationKind.Quadrato:
                    if (!melee) return GameRules.SquareMissileTakenMul;
                    return src != null && src.Archetype == UnitClass.CavalleriaPesante ? GameRules.SquareCavalryTakenMul : 1f;
                case FormationKind.Cuneo: return melee ? GameRules.WedgeMeleeTakenMul : 1f;
                case FormationKind.Sparso: return melee ? GameRules.LooseMeleeTakenMul : 1f;
                default: return 1f;
            }
        }

        /// <summary>Moltiplicatore di velocità per le tecnologie: marcia forzata (fanteria).</summary>
        float TechSpeedMul(SimRegiment r)
        {
            return GameRules.ProducerOf(r.Class) == BuildingKind.Caserma && Teams[r.Team].Techs[GameRules.TechMarciaForzata] ? GameRules.ForcedMarchMul : 1f;
        }

        /// <summary>Portata dei tiri per le tecnologie: archi lunghi (tiratori a piedi di Selvascura).</summary>
        float TechRange(SimRegiment r)
        {
            float range = r.St.RangedRange;
            if (Teams[r.Team].Techs[GameRules.TechArchiLunghi] && !r.St.IsCavalry && !GameRules.IsSiegeClass(r.Class)) range *= GameRules.LongbowRangeMul;
            return range;
        }

        /// <summary>Moltiplicatore di danno del potenziamento della squadra (0 mischia, 1 tiro).</summary>
        float AttackMul(int team, int line)
        {
            float m = 1f + GameRules.UpgradeAttackStep * Teams[team].Upgrade[line];
            if (line == 1 && Teams[team].Techs[GameRules.TechBalistica]) m *= GameRules.BallisticsMul;
            if (line == 1 && Teams[team].Techs[GameRules.TechChimica]) m *= GameRules.ChemistryMul;
            return m;
        }

        /// <summary>Corazza effettiva del reggimento (base + potenziamenti del fabbro).</summary>
        float ArmorOf(SimRegiment r)
        {
            float armor = r.St.Armor;
            int line = GameRules.ArmorLineOf(r.Class, r.Archetype);
            if (line >= 0) armor += GameRules.UpgradeArmorStep * Teams[r.Team].Upgrade[line];
            return armor;
        }

        void ApplyHit(int target, float amount, SimRegiment src, bool melee = false)
        {
            float hp = _hp[target];
            if (hp <= 0f) return;
            float pierce = src != null ? src.St.Pierce : 0f;
            amount *= 1f - Math.Min(GameRules.MaxArmor, Math.Max(0f, ArmorOf(_reg[target]) - pierce));
            amount *= TechDamageTakenMul(_reg[target]);
            amount *= FormationTakenMul(_reg[target], src, melee);
            float dealt = Math.Min(hp, amount);
            _hp[target] = hp - amount;
            if (src != null) src.DamageDealt += dealt;
            if (_hp[target] <= 0f)
            {
                if (src != null) src.Kills++;
                _reg[target].Lost++;
            }
        }

        void UpdateArrows(float dt)
        {
            const float gravity = 9.81f;
            const float launchHeight = 1.5f;
            float sub = dt / ArrowSubsteps;
            for (int s = 0; s < ArrowSubsteps; s++)
            {
                for (int i = _arrows.Count - 1; i >= 0; i--)
                {
                    var a = _arrows[i];
                    if (a.Delay > 0f) { a.Delay -= sub; _arrows[i] = a; continue; }
                    a.Vy -= gravity * sub;
                    a.Px += a.Vx * sub; a.Py += a.Vy * sub; a.Pz += a.Vz * sub;
                    if (a.Py <= 0f)
                    {
                        ArrowImpact(a);
                        int last = _arrows.Count - 1;
                        _arrows[i] = _arrows[last];
                        _arrows.RemoveAt(last);
                        continue;
                    }
                    _arrows[i] = a;
                }
            }
            for (int i = 0; i < _spawns.Count; i++)
            {
                var sp = _spawns[i];
                float dx = sp.To.X - sp.From.X, dz = sp.To.Y - sp.From.Y;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                float t = 0.6f + dist / 45f;
                float vy = (0f - launchHeight + 0.5f * gravity * t * t) / t;
                _arrows.Add(new Arrow
                {
                    Px = sp.From.X, Py = launchHeight, Pz = sp.From.Y, Vx = dx / t, Vy = vy, Vz = dz / t,
                    Delay = sp.Delay, Damage = sp.Damage, Splash = sp.Splash, BMul = sp.BMul, SMul = sp.SMul, Siege = sp.Siege, Team = sp.Team, Src = sp.Src,
                });
            }
        }

        void ArrowImpact(Arrow a)
        {
            float px = a.Px, pz = a.Pz;
            if (a.Splash > 0f) { SplashDamage(new Vec2(px, pz), a.Splash, a.Damage, a.Team, a.Src, a.BMul, a.Siege); return; }
            int cell = CellOf(px, pz);
            int cx = cell % GridSide, cz = cell / GridSide;
            const float hitR = 0.9f * GameRules.SpacingScale; // raggio di impatto proporzionale alla spaziatura
            float best = hitR * hitR;
            int hit = -1;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= GridSide || z >= GridSide) continue;
                    for (int k = _head[z * GridSide + x]; k >= 0; k = _next[k])
                    {
                        if (Allied(_reg[k].Team, a.Team) || _hp[k] <= 0f) continue;
                        float ddx = _px[k] - px, ddz = _py[k] - pz;
                        float d2 = ddx * ddx + ddz * ddz;
                        if (d2 < best) { best = d2; hit = k; }
                    }
                }
            if (hit >= 0)
            {
                float dmg = a.Damage;
                if (a.SMul > 1f && GameRules.IsSiegeClass(_reg[hit].Class)) dmg *= a.SMul;
                ApplyHit(hit, dmg, a.Src);
                return;
            }
            foreach (var b in Buildings)
            {
                if (Allied(b.Team, a.Team) || b.Destroyed) continue;
                float ddx = b.Pos.X - px, ddz = b.Pos.Y - pz;
                float rr = b.Radius + 0.5f;
                if (ddx * ddx + ddz * ddz <= rr * rr) { DamageBuilding(b, a.Damage * GameRules.BuildingArrowFactor * a.BMul * GameRules.BuildingDamageMul(a.Siege, b.Kind), a.Src); break; }
            }
        }
    }
}
