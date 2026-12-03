using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>
        /// Logica dei reggimenti: conteggi e baricentri, scelta del nemico, movimento dell'ancora della formazione
        /// e ritmo delle salve. Senza morale: un reggimento combatte finché non è annientato.
        /// </summary>
        void RegimentUpdate(float dt)
        {
            int n = Regiments.Count;

            // 1) Conteggi e baricentri dai soldati
            for (int i = 0; i < n; i++)
            {
                var r = Regiments[i];
                if (!r.AccValid) continue;
                r.Alive = r.AccCount;
                if (r.AccCount > 0) r.Centroid = r.AccSum / r.AccCount;
            }

            bool anyDestroyed = false;

            // 2) Decisioni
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

                // Nemico più vicino
                SimRegiment nearest = null;
                float nearestDist = float.MaxValue;
                for (int j = 0; j < n; j++)
                {
                    var e = Regiments[j];
                    if (e.Team == r.Team || e.Alive == 0 || e.Destroyed) continue;
                    float d = Vec2.Distance(e.Centroid, r.Centroid);
                    if (d < nearestDist) { nearestDist = d; nearest = e; }
                }
                r.Enemy = nearest;
                r.EnemyPos = nearest != null ? nearest.Centroid : r.Centroid;
                r.EnemyDistance = nearestDist;

                // Bersaglio esplicito
                SimRegiment target = null;
                if (o.Active && o.Target != null)
                {
                    if (!o.Target.Destroyed && o.Target.Alive > 0) { target = o.Target; o.Destination = target.Centroid; }
                    else { o.Active = false; o.Target = null; }
                }

                bool ranged = st.RangedDamage > 0f;
                float speed = st.Speed;
                Vec2 moveTo = r.Anchor;
                Vec2 wantFacing = r.Facing;
                bool fireVolley = false;
                Vec2 volleyAt = Vec2.Zero;
                float volleyDist = 0f;

                bool contact = nearestDist < 14f;
                float range = st.RangedRange * 0.95f;
                if (target != null)
                {
                    float td = Vec2.Distance(target.Centroid, r.Centroid);
                    if (ranged && td <= range && td > 14f)
                    {
                        r.Mode = RegimentMode.Combattimento;
                        fireVolley = true; volleyAt = target.Centroid; volleyDist = td;
                        wantFacing = Vec2.NormalizeSafe(volleyAt - r.Centroid, r.Facing);
                    }
                    else if (td <= (ranged ? 14f : GameRules.EngageDistance))
                    {
                        r.Mode = RegimentMode.Combattimento;
                        moveTo = target.Centroid;
                        wantFacing = Vec2.NormalizeSafe(moveTo - r.Centroid, r.Facing);
                    }
                    else
                    {
                        r.Mode = RegimentMode.Marcia;
                        moveTo = o.Destination;
                        wantFacing = Vec2.NormalizeSafe(moveTo - r.Anchor, r.Facing);
                    }
                }
                else if (o.Active && !contact)
                {
                    r.Mode = RegimentMode.Marcia;
                    moveTo = o.Destination;
                    if (o.SpeedLimit > 0f) speed = Math.Min(speed, o.SpeedLimit);
                    float remaining = Vec2.Distance(r.Anchor, o.Destination);
                    wantFacing = remaining > 3f ? Vec2.NormalizeSafe(o.Destination - r.Anchor, r.Facing) : r.Facing;
                    if (remaining < 1f)
                    {
                        o.Active = false;
                        r.Mode = RegimentMode.Fermo;
                        if (o.HasFacing) r.DesiredFacing = o.FinalFacing;
                    }
                }
                else if (nearest != null)
                {
                    if (ranged && nearestDist <= range && nearestDist > 14f)
                    {
                        r.Mode = RegimentMode.Combattimento;
                        fireVolley = true; volleyAt = r.EnemyPos; volleyDist = nearestDist;
                        wantFacing = Vec2.NormalizeSafe(volleyAt - r.Centroid, r.Facing);
                    }
                    else if (nearestDist <= (ranged ? 14f : GameRules.EngageDistance))
                    {
                        r.Mode = RegimentMode.Combattimento;
                        moveTo = r.EnemyPos;
                        wantFacing = Vec2.NormalizeSafe(moveTo - r.Centroid, r.Facing);
                    }
                    else r.Mode = o.Active ? RegimentMode.Marcia : RegimentMode.Fermo;
                }
                else r.Mode = RegimentMode.Fermo;

                // Salve di frecce
                r.VolleyTimer -= dt;
                if (fireVolley && r.VolleyTimer <= 0f)
                {
                    r.VolleyTimer = st.RangedInterval;
                    r.VolleyCounter++;
                    r.VolleyTarget = volleyAt;
                    r.VolleySpread = 6f + st.Spread * volleyDist;
                    if (Settings.RecordEvents)
                        Events.Add(ReplayEvent.Volley(Time, r.Id, ReplayFormat.ToCoord(volleyAt.X), ReplayFormat.ToCoord(volleyAt.Y), (ushort)Math.Min(r.Alive, 65535)));
                }

                // Movimento dell'ancora: non si allontana troppo dai soldati (la formazione non si sfilaccia)
                Vec2 delta = moveTo - r.Anchor;
                float dist = delta.Length;
                float lag = Vec2.Distance(r.Anchor, r.Centroid);
                bool waitForTroops = lag > 10f && r.Mode != RegimentMode.Combattimento;
                if (dist > 0.05f && !waitForTroops)
                    r.Anchor += delta / dist * Math.Min(dist, speed * dt);

                // Fronte
                if (r.Mode == RegimentMode.Fermo) wantFacing = r.DesiredFacing;
                else r.DesiredFacing = wantFacing;
                float turnRate = r.Archetype == UnitClass.Cavalleria ? 1.6f : 0.9f;
                r.Facing = Formation.RotateTowards(r.Facing, Vec2.NormalizeSafe(wantFacing, r.Facing), turnRate * dt);

                // Ricompattamento dopo le perdite, fuori dalla mischia
                if (r.Alive > 0 && r.Alive < r.FormationSize && r.Mode != RegimentMode.Combattimento)
                {
                    r.FormationSize = r.Alive;
                    r.Columns = Formation.ColumnsFor(r.Alive, r.Archetype);
                    r.Reform = true;
                }

                r.Order = o;
            }

            if (anyDestroyed) Regiments.RemoveAll(r => r.Destroyed);
        }
    }
}
