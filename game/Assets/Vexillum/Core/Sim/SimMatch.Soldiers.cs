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
        int[] _slot = new int[4096], _lastVolley = new int[4096], _cell = new int[4096], _next = new int[4096];
        uint[] _id = new uint[4096];
        SimRegiment[] _reg = new SimRegiment[4096];
        readonly int[] _head = MakeHead();

        struct Hit { public int Target; public float Amount; public SimRegiment Src; }
        struct ArrowSpawn { public Vec2 From, To; public float Damage, Delay; public int Team; public SimRegiment Src; }
        struct Arrow
        {
            public float Px, Py, Pz, Vx, Vy, Vz, Delay, Damage;
            public int Team;
            public SimRegiment Src;
        }

        readonly List<Hit> _hits = new List<Hit>();
        readonly List<ArrowSpawn> _spawns = new List<ArrowSpawn>();
        readonly List<Arrow> _arrows = new List<Arrow>();

        public int SoldierCount { get { return _n; } }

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
                float speed = st.Speed;
                Vec2 desired = Formation.SlotPosition(reg.Anchor, reg.Facing, reg.Columns, reg.FormationSize, reg.Spacing, _slot[i]);
                Vec2 face = reg.Facing;

                float sepX = 0f, sepY = 0f;
                int enemy = -1;
                if (reg.EnemyDistance < 40f || reg.Mode == RegimentMode.Combattimento)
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
                                if (_reg[k].Team != reg.Team)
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
                            if (_reg[enemy].Archetype == UnitClass.Cavalleria) dmg *= st.BonusVsCavalry;
                            if (st.ChargeBonus > 0f && _run[i] > 20f) dmg *= 1f + st.ChargeBonus;
                            _hits.Add(new Hit { Target = enemy, Amount = dmg, Src = reg });
                            _cd[i] = st.MeleeInterval * Hash.Range(_id[i] * 7919u, tick, 0.85f, 1.15f);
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
                            float dmg = st.MeleeDamage * GameRules.BuildingMeleeFactor;
                            DamageBuilding(bd, dmg, reg);
                            _cd[i] = st.MeleeInterval * Hash.Range(_id[i] * 7919u, tick, 0.85f, 1.15f);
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
                        float ang = Hash.Unit(seed, 11u) * 6.2831853f;
                        float rad = (float)Math.Sqrt(Hash.Unit(seed, 12u)) * reg.VolleySpread;
                        _spawns.Add(new ArrowSpawn
                        {
                            From = new Vec2(px, py),
                            To = reg.VolleyTarget + new Vec2((float)Math.Sin(ang), (float)Math.Cos(ang)) * rad,
                            Damage = st.RangedDamage * HeightMul(new Vec2(px, py), reg.VolleyTarget), Delay = Hash.Range(seed, 13u, 0f, 0.7f), Team = reg.Team, Src = reg,
                        });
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
                vx += sepX * 3f;
                vy += sepY * 3f;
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
                    else { nx = px; ny = py; }
                }
                _px[i] = nx;
                _py[i] = ny;
                float vlen = (float)Math.Sqrt(vx * vx + vy * vy);
                if (vlen > st.Speed * 0.7f) _run[i] += vlen * dt;
                else if (!inMelee) _run[i] = 0f;
            }

            UpdateArrows(dt);

            // Applicazione dei danni (simultanea)
            for (int h = 0; h < _hits.Count; h++)
            {
                var hit = _hits[h];
                ApplyHit(hit.Target, hit.Amount, hit.Src);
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
            if (b.Hp <= 0f) return;
            src.DamageDealt += Math.Min(b.Hp, amount);
            b.Hp -= amount;
        }

        void ApplyHit(int target, float amount, SimRegiment src)
        {
            float hp = _hp[target];
            if (hp <= 0f) return;
            float dealt = Math.Min(hp, amount);
            _hp[target] = hp - amount;
            src.DamageDealt += dealt;
            if (_hp[target] <= 0f)
            {
                src.Kills++;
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
                    Delay = sp.Delay, Damage = sp.Damage, Team = sp.Team, Src = sp.Src,
                });
            }
        }

        void ArrowImpact(Arrow a)
        {
            float px = a.Px, pz = a.Pz;
            int cell = CellOf(px, pz);
            int cx = cell % GridSide, cz = cell / GridSide;
            float best = 0.9f * 0.9f;
            int hit = -1;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= GridSide || z >= GridSide) continue;
                    for (int k = _head[z * GridSide + x]; k >= 0; k = _next[k])
                    {
                        if (_reg[k].Team == a.Team || _hp[k] <= 0f) continue;
                        float ddx = _px[k] - px, ddz = _py[k] - pz;
                        float d2 = ddx * ddx + ddz * ddz;
                        if (d2 < best) { best = d2; hit = k; }
                    }
                }
            if (hit >= 0) { ApplyHit(hit, a.Damage, a.Src); return; }
            foreach (var b in Buildings)
            {
                if (b.Team == a.Team || b.Destroyed) continue;
                float ddx = b.Pos.X - px, ddz = b.Pos.Y - pz;
                float rr = b.Radius + 0.5f;
                if (ddx * ddx + ddz * ddz <= rr * rr) { DamageBuilding(b, a.Damage * GameRules.BuildingArrowFactor, a.Src); break; }
            }
        }
    }
}
