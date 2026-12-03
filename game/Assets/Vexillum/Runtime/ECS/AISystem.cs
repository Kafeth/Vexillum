using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    /// <summary>
    /// IA a regole (GDD 9): recluta secondo la composizione della propria civiltà, difende la capitale,
    /// attacca i reggimenti nemici quando è in vantaggio locale, altrimenti avanza regione per regione.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(TerritorySystem))]
    public partial class AISystem : SystemBase
    {
        const float Tick = 1.5f;
        const float StrategyTick = 10f;

        float _timer;
        readonly float[] _strategyTimer = new float[4];
        readonly int[] _targetRegion = { -1, -1, -1, -1 };
        EntityQuery _stateQuery, _regionQuery, _regimentQuery;

        struct RegView
        {
            public Entity Entity;
            public Regiment Reg;
            public RegimentOrder Order;
            public float Speed;
        }

        protected override void OnCreate()
        {
            _stateQuery = GetEntityQuery(ComponentType.ReadOnly<GameState>());
            _regionQuery = GetEntityQuery(ComponentType.ReadOnly<RegionData>());
            _regimentQuery = GetEntityQuery(ComponentType.ReadOnly<Regiment>(), ComponentType.ReadWrite<RegimentOrder>(), ComponentType.ReadOnly<RegimentStats>());
            RequireForUpdate<GameState>();
        }

        protected override void OnStartRunning()
        {
            for (int i = 0; i < 4; i++) { _targetRegion[i] = -1; _strategyTimer[i] = 0f; }
        }

        protected override void OnUpdate()
        {
            float dt = math.min(World.Time.DeltaTime, 0.1f);
            if (dt <= 0f || MatchContext.Map == null) return;
            _timer += dt;
            for (int i = 0; i < 4; i++) _strategyTimer[i] -= dt;
            if (_timer < Tick) return;
            _timer = 0f;
            CompleteDependency();

            var em = EntityManager;
            var gs = _stateQuery.GetSingleton<GameState>();
            if (gs.Winner != ReplayFormat.NoTeam) return;

            var entities = _regimentQuery.ToEntityArray(Allocator.Temp);
            var regs = _regimentQuery.ToComponentDataArray<Regiment>(Allocator.Temp);
            var orders = _regimentQuery.ToComponentDataArray<RegimentOrder>(Allocator.Temp);
            var stats = _regimentQuery.ToComponentDataArray<RegimentStats>(Allocator.Temp);
            var regions = _regionQuery.ToComponentDataArray<RegionData>(Allocator.Temp);

            for (int t = 0; t < MatchContext.TeamEntities.Length; t++)
            {
                var td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[t]);
                if (!td.IsAI || td.Eliminated) continue;
                Recruit(em, t, td, regs, regions);

                var own = new List<RegView>();
                var enemies = new List<Regiment>();
                for (int i = 0; i < regs.Length; i++)
                {
                    if (regs[i].Alive <= 0) continue;
                    if (regs[i].Team == t) own.Add(new RegView { Entity = entities[i], Reg = regs[i], Order = orders[i], Speed = stats[i].Value.Speed });
                    else enemies.Add(regs[i]);
                }
                if (own.Count == 0) continue;

                // 1) Difesa della capitale
                var threats = enemies.FindAll(e => math.distance(e.Centroid, td.CapitalPos) < 380f && e.Mode != RegimentMode.Rotta);
                var assigned = new HashSet<Entity>();
                if (threats.Count > 0)
                {
                    own.Sort((a, b) => math.distance(a.Reg.Centroid, td.CapitalPos).CompareTo(math.distance(b.Reg.Centroid, td.CapitalPos)));
                    int defenders = math.max(1, (own.Count * 2 + 2) / 3);
                    for (int k = 0; k < own.Count && k < defenders; k++)
                    {
                        var r = own[k];
                        if (r.Reg.Mode == RegimentMode.Rotta || r.Reg.Mode == RegimentMode.Combattimento) { assigned.Add(r.Entity); continue; }
                        var threat = Nearest(threats, r.Reg.Centroid);
                        Attack(em, r.Entity, threat);
                        assigned.Add(r.Entity);
                    }
                }

                // 2) Obiettivo strategico
                if (_strategyTimer[t] <= 0f || _targetRegion[t] < 0 || Owner(regions, _targetRegion[t]) == t)
                {
                    _targetRegion[t] = ChooseTarget(t, own, enemies, regions, gs.BattleMode);
                    _strategyTimer[t] = StrategyTick;
                }

                // 3) Ordini ai reggimenti liberi
                float2 armyCenter = float2.zero;
                foreach (var r in own) armyCenter += r.Reg.Centroid;
                armyCenter /= own.Count;
                float2 targetPos = _targetRegion[t] >= 0 ? RegionPos(regions, _targetRegion[t]) : armyCenter;
                float2 approach = math.normalizesafe(targetPos - armyCenter, new float2(0f, 1f));
                float2 right = Formation.Right(approach);

                int lineIndex = 0;
                foreach (var r in own)
                {
                    if (assigned.Contains(r.Entity)) continue;
                    var reg = r.Reg;
                    if (reg.Mode == RegimentMode.Rotta || reg.Mode == RegimentMode.Combattimento) continue;

                    // Nemico vicino e forze locali favorevoli: attacca
                    if (enemies.Count > 0)
                    {
                        var near = Nearest(enemies, reg.Centroid);
                        float d = math.distance(near.Centroid, reg.Centroid);
                        if (d < 220f && near.Mode != RegimentMode.Rotta)
                        {
                            float ownForce = LocalForce(own, near.Centroid, 250f);
                            float enemyForce = LocalForce(enemies, near.Centroid, 250f);
                            if (ownForce >= enemyForce * 0.8f || near.Mode == RegimentMode.Rotta)
                            {
                                if (!(r.Order.Active && r.Order.Target != Entity.Null)) Attack(em, r.Entity, near);
                                continue;
                            }
                        }
                    }

                    if (r.Order.Active) continue;
                    if (_targetRegion[t] < 0) continue;
                    // Si dispongono in linea davanti all'obiettivo
                    int side = lineIndex % 2 == 0 ? 1 : -1;
                    float lateral = side * ((lineIndex + 1) / 2) * 44f;
                    lineIndex++;
                    float2 dest = targetPos + right * lateral - approach * 10f;
                    if (math.distance(dest, reg.Anchor) < 8f) continue;
                    em.SetComponentData(r.Entity, new RegimentOrder
                    {
                        Active = true, Destination = dest, HasFacing = true, FinalFacing = approach, Target = Entity.Null,
                    });
                }
            }
        }

        static float2 RegionPos(NativeArray<RegionData> regions, int id)
        {
            for (int i = 0; i < regions.Length; i++) if (regions[i].Id == id) return regions[i].Position;
            return float2.zero;
        }

        static int Owner(NativeArray<RegionData> regions, int id)
        {
            for (int i = 0; i < regions.Length; i++)
                if (regions[i].Id == id) return regions[i].Owner == ReplayFormat.NoTeam ? -1 : regions[i].Owner;
            return -1;
        }

        static Regiment Nearest(List<Regiment> list, float2 p)
        {
            Regiment best = list[0];
            float bd = float.MaxValue;
            foreach (var e in list)
            {
                float d = math.distancesq(e.Centroid, p);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        static float LocalForce(List<RegView> list, float2 p, float radius)
        {
            float f = 0f;
            foreach (var r in list)
                if (math.distance(r.Reg.Centroid, p) < radius) f += r.Reg.Alive * (r.Reg.Morale / 100f);
            return f;
        }

        static float LocalForce(List<Regiment> list, float2 p, float radius)
        {
            float f = 0f;
            foreach (var r in list)
                if (math.distance(r.Centroid, p) < radius) f += r.Alive * (r.Morale / 100f);
            return f;
        }

        void Attack(EntityManager em, Entity who, Regiment target)
        {
            // L'entità del bersaglio si ritrova dall'id
            var targetEntity = FindRegiment(target.Id);
            if (targetEntity == Entity.Null) return;
            em.SetComponentData(who, new RegimentOrder { Active = true, Destination = target.Centroid, Target = targetEntity });
        }

        Entity FindRegiment(ushort id)
        {
            var entities = _regimentQuery.ToEntityArray(Allocator.Temp);
            var regs = _regimentQuery.ToComponentDataArray<Regiment>(Allocator.Temp);
            for (int i = 0; i < regs.Length; i++) if (regs[i].Id == id) return entities[i];
            return Entity.Null;
        }

        /// <summary>Sceglie la prossima regione da prendere: confinante con il proprio territorio collegato.</summary>
        int ChooseTarget(int team, List<RegView> own, List<Regiment> enemies, NativeArray<RegionData> regions, bool battle)
        {
            var map = MatchContext.Map;
            float2 center = float2.zero;
            foreach (var r in own) center += r.Reg.Centroid;
            center /= math.max(1, own.Count);

            int best = -1;
            float bestScore = float.MinValue;
            foreach (var def in map.Regions)
            {
                int owner = Owner(regions, def.Id);
                if (owner == team) continue;
                bool frontier = false;
                foreach (int nb in def.Neighbors)
                {
                    if (Owner(regions, nb) != team) continue;
                    for (int i = 0; i < regions.Length; i++)
                        if (regions[i].Id == nb && regions[i].Connected) frontier = true;
                }
                if (!frontier && !battle) continue;

                float value;
                switch (def.Kind)
                {
                    case RegionKind.Villaggio: value = 3f; break;
                    case RegionKind.Rocca: value = 2.5f; break;
                    default: value = 2f; break;
                }
                if (def.CapitalOf >= 0 && def.CapitalOf != team) value += 4f;
                if (owner >= 0) value += 1.5f; // togliere territorio al nemico taglia i suoi rifornimenti
                float2 p = new float2(def.X, def.Z);
                float dist = math.distance(p, center);
                float enemyNear = LocalForce(enemies, p, 200f);
                float ownTotal = 0f;
                foreach (var r in own) ownTotal += r.Reg.Alive;
                float score = value - dist / 350f - (ownTotal > 0f ? enemyNear / ownTotal * 2f : 0f);
                if (battle) score = -dist / 100f + (def.CapitalOf >= 0 && def.CapitalOf != team ? 2f : 0f);
                if (score > bestScore) { bestScore = score; best = def.Id; }
            }
            return best;
        }

        /// <summary>
        /// Economia dell'IA: fattorie quando il cibo non basta, evoluzione del municipio quando l'esercito
        /// è adeguato al tier, altrimenti reclutamento secondo la composizione della civiltà
        /// (solo classi sbloccate, pesi rinormalizzati).
        /// </summary>
        static void Recruit(EntityManager em, int team, TeamData td, NativeArray<Regiment> regs, NativeArray<RegionData> regions)
        {
            // 1) Cibo: se la produzione netta è bassa, costruisce una fattoria nella regione collegata con più posti liberi
            if (td.FoodRate < 2f + td.Upkeep * 0.25f && td.Wood >= GameRules.FarmCostWood)
            {
                int best = -1, bestFree = 0, building = 0;
                foreach (var rd in regions)
                {
                    if (rd.Owner != team) continue;
                    if (rd.FarmBuildLeft > 0f) { building++; continue; }
                    int free = rd.FarmSlots - rd.Farms;
                    if (rd.Connected && free > bestFree) { bestFree = free; best = rd.Id; }
                }
                if (best >= 0 && building < 2 && MatchSetup.TryBuildFarm(em, team, best))
                    td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[team]);
            }

            var queue = em.GetBuffer<RecruitOrder>(MatchContext.TeamEntities[team]);
            int army = queue.Length;
            for (int i = 0; i < regs.Length; i++) if (regs[i].Team == team && regs[i].Alive > 0) army++;

            // 2) Municipio: con un esercito sufficiente risparmia per il tier successivo
            if (td.Tier < GameRules.MaxTier && td.TierTimeLeft <= 0f && army >= 3 + 2 * td.Tier)
            {
                MatchSetup.TryUpgradeTier(em, team);
                return;
            }

            // 3) Reclutamento
            queue = em.GetBuffer<RecruitOrder>(MatchContext.TeamEntities[team]);
            if (queue.Length >= 2) return;
            var civ = MatchContext.Civs[team];
            var counts = new float[UnitClasses.Count];
            float total = 0f, weightSum = 0f;
            for (int i = 0; i < regs.Length; i++)
                if (regs[i].Team == team) { counts[(int)regs[i].Class] += 1f; total += 1f; }
            for (int i = 0; i < queue.Length; i++) { counts[(int)queue[i].Class] += 1f; total += 1f; }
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
            if (pick >= 0) MatchSetup.TryRecruit(em, team, (UnitClass)pick);
        }
    }
}
