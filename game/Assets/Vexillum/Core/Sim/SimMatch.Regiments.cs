using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>Fattore di velocità in salita o discesa: lungo la pendenza (dh/dm) la salita rallenta, la discesa accelera un po'.</summary>
        float SlopeFactor(float x, float z, float dirX, float dirZ)
        {
            Map.GradientAt(x, z, out float gx, out float gz);
            float slope = gx * dirX + gz * dirZ;
            float f = 1f - 1.5f * slope;
            return f < 0.4f ? 0.4f : (f > 1.2f ? 1.2f : f);
        }

        /// <summary>Moltiplicatore di danno per dislivello: +15% al massimo da sopra, −15% da sotto (10 m = ±15%).</summary>
        float HeightMul(Vec2 attacker, Vec2 target)
        {
            float dh = Map.HeightAt(attacker.X, attacker.Y) - Map.HeightAt(target.X, target.Y);
            float m = dh / 10f * GameRules.HeightAdvantagePer10m;
            if (m > GameRules.HeightAdvantageMax) m = GameRules.HeightAdvantageMax;
            else if (m < -GameRules.HeightAdvantageMax) m = -GameRules.HeightAdvantageMax;
            return 1f + m;
        }

        /// <summary>Muove l'ancora verso <paramref name="goal"/> lungo un percorso che evita le zone impraticabili.</summary>
        /// <summary>Riporta al loro posto (o sull'ancora, se il posto è su terreno impraticabile) i soldati del reggimento lontani oltre 40 m dallo slot.</summary>
        void RescueSoldiers(SimRegiment r)
        {
            // Ancora finita dentro una roccia (il percorso taglia gli spigoli: il controllo in linea retta campiona ogni 6 m): torna sulla
            // cella libera più vicina, altrimenti i soldati non possono raggiungerla e il reggimento resta fermo per sempre (succedeva sulle
            // Rocce Sparse a eserciti interi). Un controllo a ogni passo con ricalcolo del percorso rallentava la simulazione di 10 volte.
            if (Map.IsBlockedAt(r.Anchor.X, r.Anchor.Y)) { r.Anchor = NavFor[r.Team].FreePoint(r.Anchor); r.Path = null; }
            for (int k = 0; k < _n; k++)
            {
                if (_reg[k] != r) continue;
                var want = Formation.SlotPosition(r.Anchor, r.Facing, r.Columns, r.FormationSize, r.Spacing, _slot[k], r.Kind);
                if (Vec2.Distance(new Vec2(_px[k], _py[k]), want) <= 40f) continue;
                if (Map.IsBlockedAt(want.X, want.Y)) want = r.Anchor;
                if (Map.IsBlockedAt(want.X, want.Y)) continue;
                _px[k] = want.X; _py[k] = want.Y;
            }
        }

        void StepAnchor(SimRegiment r, Vec2 goal, float speed, float dt)
        {
            r.PathTimer -= dt;
            if (r.Path == null || r.PathTimer <= 0f || Vec2.Distance(r.PathGoal, goal) > 25f)
            {
                r.PathGoal = goal;
                r.PathTimer = 3f;
                r.PathIndex = 0;
                if (NavFor[r.Team].LineClear(r.Anchor, goal))
                {
                    if (r.Path == null) r.Path = new List<Vec2>(); else r.Path.Clear();
                    r.Path.Add(goal);
                }
                else r.Path = NavFor[r.Team].FindPath(r.Anchor, goal);
            }
            if (r.PathIndex >= r.Path.Count) return;
            var wp = r.Path[r.PathIndex];
            var delta = wp - r.Anchor;
            float dist = delta.Length;
            if (dist < 0.05f) { r.PathIndex++; return; }
            var dir = delta / dist;
            float move = speed * SlopeFactor(r.Anchor.X, r.Anchor.Y, dir.X, dir.Y) * dt;
            if (move >= dist) { r.Anchor = wp; r.PathIndex++; }
            else r.Anchor += dir * move;
        }

        /// <summary>
        /// Logica dei reggimenti: conteggi e baricentri, scelta del bersaglio (reggimento o edificio), movimento
        /// dell'ancora lungo il percorso e ritmo delle salve. Senza morale: si combatte finché non si è annientati.
        /// </summary>
        void RegimentUpdate(float dt)
        {
            int n = Regiments.Count;

            for (int i = 0; i < n; i++)
            {
                var r = Regiments[i];
                if (!r.AccValid) continue;
                r.Alive = r.AccCount;
                if (r.AccCount > 0) r.Centroid = r.AccSum / r.AccCount;
            }

            bool anyDestroyed = false;

            for (int i = 0; i < n; i++)
            {
                var r = Regiments[i];
                var o = r.Order;
                var st = r.St;
                r.Age += dt;
                r.Reform = false;

                if (r.Alive == 0 && r.AccValid)
                {
                    r.Destroyed = true;
                    anyDestroyed = true;
                    if (Settings.RecordEvents) Events.Add(ReplayEvent.RegimentDestroyed(Time, r.Id, (byte)r.Team));
                    continue;
                }

                // Nemico più vicino tra quelli visti (o a contatto): chi sta su un'altura non visibile non si sceglie come bersaglio
                bool nonCombat = GameRules.IsNonCombat(r.Class);
                SimRegiment nearest = null;
                float nearestDist = float.MaxValue;
                for (int j = 0; j < n && !nonCombat; j++)
                {
                    var e = Regiments[j];
                    if (Allied(e.Team, r.Team) || e.Alive == 0 || e.Destroyed) continue;
                    float d = Vec2.Distance(e.Centroid, r.Centroid);
                    if (d > GameRules.VisionContact + 8f && !IsVisibleTo(r.Team, e.Centroid, 4f)) continue;
                    // Le baliste scelgono per prime le armi d'assedio nemiche a portata
                    if (st.SiegeMul > 1f && GameRules.IsSiegeClass(e.Class) && d <= st.RangedRange * 0.95f) d -= 1000f;
                    if (d < nearestDist) { nearestDist = d; nearest = e; }
                }
                r.Enemy = nearest;
                if (nearestDist < 0f) nearestDist += 1000f;
                r.EnemyPos = nearest != null ? nearest.Centroid : r.Centroid;
                r.EnemyDistance = nearestDist;

                // Edificio nemico più vicino (distanza dal bordo)
                SimBuilding nearB = null;
                float nearBDist = float.MaxValue;
                // In battaglia campale gli edifici non sono bersagli: si vince solo annientando l'esercito
                if (!Settings.BattleMode && !nonCombat)
                foreach (var b in Buildings)
                {
                    if (Allied(b.Team, r.Team) || b.Destroyed) continue;
                    float d = Vec2.Distance(b.Pos, r.Centroid) - b.Radius;
                    if (d < nearBDist) { nearBDist = d; nearB = b; }
                }
                r.EnemyBuilding = null;

                // Bersaglio esplicito
                bool hasT = false, tBuilding = false;
                Vec2 tPos = Vec2.Zero;
                float tRad = 0f;
                // Gli esploratori non attaccano: un ordine d'attacco diventa uno spostamento sul posto
                if (nonCombat && o.Active && (o.Target != null || o.TargetBuilding != null))
                {
                    o.Destination = o.Target != null ? o.Target.Centroid : o.TargetBuilding.Pos;
                    o.Target = null; o.TargetBuilding = null;
                }
                if (o.Active)
                {
                    if (o.Target != null)
                    {
                        if (!o.Target.Destroyed && o.Target.Alive > 0) { hasT = true; tPos = o.Target.Centroid; o.Destination = tPos; }
                        else { o.Active = false; o.Target = null; }
                    }
                    else if (o.TargetBuilding != null)
                    {
                        if (!o.TargetBuilding.Destroyed) { hasT = true; tBuilding = true; tPos = o.TargetBuilding.Pos; tRad = o.TargetBuilding.Radius; }
                        else { o.Active = false; o.TargetBuilding = null; }
                    }
                    // Destinazione dentro le rocce: si va al punto libero più vicino (prima l'ordine non si concludeva mai)
                    else if (Map.IsBlockedAt(o.Destination.X, o.Destination.Y)) o.Destination = NavFor[r.Team].FreePoint(o.Destination);
                }

                bool ranged = st.RangedDamage > 0f;
                float speed = st.Speed * MoveSpeedMul(r);
                Vec2 moveTo = r.Anchor;
                Vec2 wantFacing = r.Facing;
                bool fireVolley = false, steer = false;
                Vec2 volleyAt = Vec2.Zero;
                float volleyDist = 0f;

                bool contact = nearestDist < 14f;
                float range = TechRange(r) * 0.95f;
                // Dall'alto si tira più lontano: +1,2% di gittata per metro di dislivello sul bersaglio (fino a 25 m)
                if (ranged)
                {
                    var aim = o.Active && o.Target != null ? o.Target.Centroid : (o.Active && o.TargetBuilding != null ? o.TargetBuilding.Pos : (nearest != null ? nearest.Centroid : r.Centroid));
                    float dh = Map.HeightAt(r.Centroid.X, r.Centroid.Y) - Map.HeightAt(aim.X, aim.Y);
                    if (dh > 0f) range *= 1f + GameRules.HeightRangeGain * Math.Min(dh, 25f);
                }
                if (hasT)
                {
                    float td = Vec2.Distance(tPos, r.Centroid) - tRad;
                    var toT = Vec2.NormalizeSafe(tPos - r.Centroid, r.Facing);
                    float melee = ranged ? 14f : (tBuilding ? GameRules.BuildingEngageDistance : GameRules.EngageDistance);
                    if (ranged && td <= range && td > 14f)
                    {
                        r.Mode = RegimentMode.Combattimento;
                        fireVolley = true; volleyAt = tPos; volleyDist = td + tRad;
                        wantFacing = toT;
                        if (tBuilding) r.EnemyBuilding = o.TargetBuilding;
                    }
                    else if (td <= melee)
                    {
                        r.Mode = RegimentMode.Combattimento;
                        moveTo = tPos - toT * tRad;
                        steer = true;
                        wantFacing = toT;
                        if (tBuilding) r.EnemyBuilding = o.TargetBuilding;
                    }
                    else
                    {
                        r.Mode = RegimentMode.Marcia;
                        moveTo = tPos - toT * tRad;
                        steer = true;
                        wantFacing = Vec2.NormalizeSafe(moveTo - r.Anchor, r.Facing);
                    }
                }
                else if (o.Active && !contact && nearB != null && nearB.Kind == BuildingKind.Muro && nearBDist <= 20f)
                {
                    // Un muro nemico sbarra la strada: si abbatte
                    r.Mode = RegimentMode.Combattimento;
                    r.EnemyBuilding = nearB;
                    var toW = Vec2.NormalizeSafe(nearB.Pos - r.Centroid, r.Facing);
                    wantFacing = toW;
                    if (ranged && nearBDist > 14f) { fireVolley = true; volleyAt = nearB.Pos; volleyDist = nearBDist + nearB.Radius; }
                    else { moveTo = nearB.Pos - toW * nearB.Radius; steer = true; }
                }
                else if (o.Active && !contact)
                {
                    r.Mode = RegimentMode.Marcia;
                    moveTo = o.Destination;
                    steer = true;
                    if (o.SpeedLimit > 0f) speed = Math.Min(speed, o.SpeedLimit);
                    float remaining = Vec2.Distance(r.Anchor, o.Destination);
                    wantFacing = remaining > 3f ? Vec2.NormalizeSafe(o.Destination - r.Anchor, r.Facing) : r.Facing;
                    if (remaining < 1f)
                    {
                        o.Active = false;
                        r.Mode = RegimentMode.Fermo;
                        steer = false;
                        if (o.HasFacing) r.DesiredFacing = o.FinalFacing;
                    }
                }
                else if (nearest != null && (nearestDist <= (ranged ? range : GameRules.EngageDistance)))
                {
                    if (ranged && nearestDist > 14f)
                    {
                        r.Mode = RegimentMode.Combattimento;
                        fireVolley = true; volleyAt = r.EnemyPos; volleyDist = nearestDist;
                        wantFacing = Vec2.NormalizeSafe(volleyAt - r.Centroid, r.Facing);
                    }
                    else
                    {
                        r.Mode = RegimentMode.Combattimento;
                        moveTo = r.EnemyPos;
                        steer = true;
                        wantFacing = Vec2.NormalizeSafe(moveTo - r.Centroid, r.Facing);
                    }
                }
                else if (nearB != null && nearBDist <= (ranged ? range : GameRules.BuildingEngageDistance))
                {
                    // Nessun reggimento nemico a portata: attacca l'edificio vicino
                    r.Mode = RegimentMode.Combattimento;
                    r.EnemyBuilding = nearB;
                    var toB = Vec2.NormalizeSafe(nearB.Pos - r.Centroid, r.Facing);
                    wantFacing = toB;
                    if (ranged && nearBDist > 14f) { fireVolley = true; volleyAt = nearB.Pos; volleyDist = nearBDist + nearB.Radius; }
                    else { moveTo = nearB.Pos - toB * nearB.Radius; steer = true; }
                }
                else r.Mode = o.Active ? RegimentMode.Marcia : RegimentMode.Fermo;

                // Salve di frecce
                r.VolleyTimer -= dt;
                if (fireVolley && r.VolleyTimer <= 0f)
                {
                    r.VolleyTimer = st.RangedInterval;
                    r.VolleyCounter++;
                    r.VolleyTarget = volleyAt;
                    r.VolleySpread = (st.SiegeMul > 1f ? 1.5f : 6f) + st.Spread * volleyDist;
                    if (Settings.RecordEvents)
                        Events.Add(ReplayEvent.Volley(Time, r.Id, ReplayFormat.ToCoord(volleyAt.X), ReplayFormat.ToCoord(volleyAt.Y), (ushort)Math.Min(r.Alive, 65535)));
                }

                // Movimento dell'ancora lungo il percorso; non si allontana troppo dai soldati
                float lag = Vec2.Distance(r.Anchor, r.Centroid);
                bool waitForTroops = lag > 10f && r.Mode != RegimentMode.Combattimento;
                // Anti-stallo: soldati incastrati dietro un ostacolo non devono fermare per sempre l'ancora. Dopo 6 s l'ancora riparte (fino a 60 m di ritardo);
                // se il ritardo resta oltre 40 m per 15 s i soldati lontani dal loro posto vengono riportati sull'ancora.
                if (waitForTroops) r.WaitTimer += dt; else r.WaitTimer = 0f;
                if (waitForTroops && r.WaitTimer > 6f && lag < 60f) waitForTroops = false;
                if (lag > 40f && r.Mode != RegimentMode.Combattimento) r.StuckTimer += dt; else r.StuckTimer = 0f;
                if (r.StuckTimer > 15f) { RescueSoldiers(r); r.StuckTimer = 0f; }
                if (steer && !waitForTroops)
                {
                    if (r.Mode == RegimentMode.Combattimento)
                    {
                        // A contatto: movimento diretto, senza percorso
                        var delta = moveTo - r.Anchor;
                        float dist = delta.Length;
                        if (dist > 0.05f)
                        {
                            var dir = delta / dist;
                            float step = Math.Min(dist, speed * SlopeFactor(r.Anchor.X, r.Anchor.Y, dir.X, dir.Y) * dt);
                            var np = r.Anchor + dir * step;
                            if (!Map.IsBlockedAt(np.X, np.Y)) r.Anchor = np;
                        }
                        r.Path = null;
                    }
                    else StepAnchor(r, moveTo, speed, dt);
                }

                if (r.Mode == RegimentMode.Fermo) wantFacing = r.DesiredFacing;
                else r.DesiredFacing = wantFacing;
                float turnRate = r.Archetype == UnitClass.CavalleriaPesante ? 1.6f : 0.9f;
                r.Facing = Formation.RotateTowards(r.Facing, Vec2.NormalizeSafe(wantFacing, r.Facing), turnRate * dt);

                if (r.Alive > 0 && r.Alive < r.FormationSize && r.Mode != RegimentMode.Combattimento)
                {
                    r.FormationSize = r.Alive;
                    r.Columns = Formation.ColumnsFor(r.Alive, r.Archetype, r.Kind);
                    r.Reform = true;
                }

                r.Order = o;
            }

            if (anyDestroyed) Regiments.RemoveAll(r => r.Destroyed);
        }
    }
}
