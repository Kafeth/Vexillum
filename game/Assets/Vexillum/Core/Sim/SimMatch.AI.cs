using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        const float AiTick = 1.5f;
        const float AiStrategyTick = 10f;
        float _aiTimer;
        readonly float[] _aiStrategyTimer = new float[2];
        readonly int[] _aiTargetRegion = { -1, -1 };

        /// <summary>
        /// IA a regole (GDD 9): recluta secondo la composizione della propria civiltà, difende la capitale,
        /// attacca i reggimenti nemici quando è in vantaggio locale, altrimenti avanza regione per regione.
        /// </summary>
        void AIUpdate(float dt)
        {
            _aiTimer += dt;
            for (int i = 0; i < 2; i++) _aiStrategyTimer[i] -= dt;
            if (_aiTimer < AiTick) return;
            _aiTimer = 0f;
            if (Over) return;

            for (int t = 0; t < 2; t++)
            {
                var td = Teams[t];
                if (td.Eliminated) continue;
                // In battaglia campale gli eserciti sono quelli schierati: l'IA non costruisce né recluta
                if (!Settings.BattleMode) AIRecruit(t, td);

                var own = new List<SimRegiment>();
                var enemies = new List<SimRegiment>();
                foreach (var r in Regiments)
                {
                    if (r.Alive <= 0) continue;
                    if (r.Team == t) own.Add(r); else enemies.Add(r);
                }
                if (own.Count == 0) continue;

                // 1) Difesa della capitale
                var threats = enemies.FindAll(e => Vec2.Distance(e.Centroid, td.CapitalPos) < 380f);
                var assigned = new HashSet<SimRegiment>();
                if (threats.Count > 0)
                {
                    own.Sort((a, b) => Vec2.Distance(a.Centroid, td.CapitalPos).CompareTo(Vec2.Distance(b.Centroid, td.CapitalPos)));
                    int defenders = Math.Max(1, (own.Count * 2 + 2) / 3);
                    for (int k = 0; k < own.Count && k < defenders; k++)
                    {
                        var r = own[k];
                        if (r.Mode == RegimentMode.Combattimento) { assigned.Add(r); continue; }
                        Attack(r, Nearest(threats, r.Centroid));
                        assigned.Add(r);
                    }
                }

                // 2) Obiettivo strategico
                if (_aiStrategyTimer[t] <= 0f || _aiTargetRegion[t] < 0 || Regions[_aiTargetRegion[t]].Owner == t)
                {
                    _aiTargetRegion[t] = ChooseTarget(t, own, enemies);
                    _aiStrategyTimer[t] = AiStrategyTick;
                }

                // 3) Ordini ai reggimenti liberi
                var armyCenter = Vec2.Zero;
                foreach (var r in own) armyCenter += r.Centroid;
                armyCenter = armyCenter / own.Count;
                var targetPos = _aiTargetRegion[t] >= 0 ? Regions[_aiTargetRegion[t]].Pos : armyCenter;
                var approach = Vec2.NormalizeSafe(targetPos - armyCenter, new Vec2(0f, 1f));
                var right = Formation.Right(approach);

                int lineIndex = 0;
                foreach (var r in own)
                {
                    if (assigned.Contains(r)) continue;
                    if (r.Mode == RegimentMode.Combattimento) continue;

                    // Nemico vicino e forze locali favorevoli: attacca
                    if (enemies.Count > 0)
                    {
                        var near = Nearest(enemies, r.Centroid);
                        float d = Vec2.Distance(near.Centroid, r.Centroid);
                        if (d < 220f)
                        {
                            float ownForce = LocalForce(own, near.Centroid, 250f);
                            float enemyForce = LocalForce(enemies, near.Centroid, 250f);
                            if (ownForce >= enemyForce * 0.8f)
                            {
                                if (!(r.Order.Active && r.Order.Target != null)) Attack(r, near);
                                continue;
                            }
                        }
                    }

                    if (r.Order.Active) continue;
                    if (_aiTargetRegion[t] < 0) continue;
                    // Si dispongono in linea davanti all'obiettivo
                    int side = lineIndex % 2 == 0 ? 1 : -1;
                    float lateral = side * ((lineIndex + 1) / 2) * 44f;
                    lineIndex++;
                    var dest = targetPos + right * lateral - approach * 10f;
                    if (Vec2.Distance(dest, r.Anchor) < 8f) continue;
                    r.Order = new SimOrder { Active = true, Destination = dest, HasFacing = true, FinalFacing = approach, Target = null };
                }
            }
        }

        static SimRegiment Nearest(List<SimRegiment> list, Vec2 p)
        {
            var best = list[0];
            float bd = float.MaxValue;
            foreach (var e in list)
            {
                float d = Vec2.DistanceSq(e.Centroid, p);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        static float LocalForce(List<SimRegiment> list, Vec2 p, float radius)
        {
            float f = 0f;
            foreach (var r in list)
                if (Vec2.Distance(r.Centroid, p) < radius) f += r.Alive;
            return f;
        }

        static void Attack(SimRegiment who, SimRegiment target)
        {
            who.Order = new SimOrder { Active = true, Destination = target.Centroid, Target = target };
        }

        /// <summary>Sceglie la prossima regione da prendere: confinante con il proprio territorio.</summary>
        int ChooseTarget(int team, List<SimRegiment> own, List<SimRegiment> enemies)
        {
            bool battle = Settings.BattleMode;
            // In battaglia campale l'obiettivo è l'esercito nemico, che difende la propria capitale: si marcia là
            if (battle)
                foreach (var def in Map.Regions)
                    if (def.CapitalOf >= 0 && def.CapitalOf != team) return def.Id;
            var center = Vec2.Zero;
            foreach (var r in own) center += r.Centroid;
            center = center / Math.Max(1, own.Count);

            int best = -1;
            float bestScore = float.MinValue;
            foreach (var def in Map.Regions)
            {
                int owner = Regions[def.Id].Owner;
                if (owner == team) continue;
                bool frontier = false;
                foreach (int nb in def.Neighbors)
                    if (Regions[nb].Owner == team) { frontier = true; break; }
                if (!frontier && !battle) continue;

                float value;
                switch (def.Kind)
                {
                    case RegionKind.Villaggio: value = 3f; break;
                    case RegionKind.Rocca: value = 2.5f; break;
                    default: value = 2f; break;
                }
                if (def.CapitalOf >= 0 && def.CapitalOf != team) value += 4f;
                if (owner >= 0) value += 1.5f; // togliere territorio al nemico ne riduce la produzione
                var p = new Vec2(def.X, def.Z);
                float dist = Vec2.Distance(p, center);
                float enemyNear = LocalForce(enemies, p, 200f);
                float ownTotal = 0f;
                foreach (var r in own) ownTotal += r.Alive;
                float score = value - dist / 350f - (ownTotal > 0f ? enemyNear / ownTotal * 2f : 0f);
                if (score > bestScore) { bestScore = score; best = def.Id; }
            }
            return best;
        }

        /// <summary>
        /// Economia dell'IA: fattorie quando il cibo non basta, evoluzione del municipio quando l'esercito
        /// è adeguato al tier, altrimenti reclutamento secondo la composizione della civiltà
        /// (solo classi sbloccate, pesi rinormalizzati).
        /// </summary>
        void AIRecruit(int team, SimTeam td)
        {
            // 1) Cibo: se la produzione netta è bassa, costruisce una fattoria nella regione propria con più posti liberi
            if (td.FoodRate < 2f + td.Upkeep * 0.25f && td.Wood >= GameRules.FarmCostWood)
            {
                int best = -1, bestFree = 0, building = 0;
                foreach (var rd in Regions)
                {
                    if (rd.Owner != team) continue;
                    if (rd.FarmBuildLeft > 0f) { building++; continue; }
                    int free = rd.FarmSlots - rd.Farms;
                    if (free > bestFree) { bestFree = free; best = rd.Id; }
                }
                if (best >= 0 && building < 2) TryBuildFarm(team, best);
            }

            int army = td.Queue.Count;
            foreach (var r in Regiments) if (r.Team == team && r.Alive > 0) army++;

            // 2) Municipio: con un esercito sufficiente risparmia per il tier successivo
            if (td.Tier < GameRules.MaxTier && td.TierTimeLeft <= 0f && army >= 3 + 2 * td.Tier)
            {
                TryUpgradeTier(team);
                return;
            }

            // 3) Reclutamento
            if (td.Queue.Count >= 2) return;
            var civ = td.Civ;
            var counts = new float[UnitClasses.Count];
            float total = 0f, weightSum = 0f;
            foreach (var r in Regiments)
                if (r.Team == team) { counts[(int)r.Class] += 1f; total += 1f; }
            foreach (var q in td.Queue) { counts[(int)q.Class] += 1f; total += 1f; }
            for (int c = 0; c < UnitClasses.Count; c++)
                if (civ.Stats((UnitClass)c).Tier <= td.Tier) weightSum += civ.AiComposition[c];
            if (weightSum <= 0f) return;

            int pick = -1;
            float bestDeficit = float.MinValue;
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var st = civ.Stats((UnitClass)c);
                if (st.Tier > td.Tier) continue;
                if (td.Food < st.CostFood + 60f || td.Wood < st.CostWood || td.Gold < st.CostGold) continue;
                float deficit = civ.AiComposition[c] / weightSum * (total + 1f) - counts[c];
                if (deficit > bestDeficit) { bestDeficit = deficit; pick = c; }
            }
            if (pick >= 0) TryRecruit(team, (UnitClass)pick);
        }
    }
}
