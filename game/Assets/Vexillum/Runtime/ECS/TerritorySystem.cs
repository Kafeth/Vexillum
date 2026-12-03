using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Vexillum.Core;
using Vexillum.Core.Replay;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Territorio ed economia (pochi elementi, gestito, 5 volte al secondo):
    /// cattura dei nodi, rete di rifornimento, produzione e mantenimento, reclutamento, condizioni di vittoria.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(SoldierSystem))]
    public partial class TerritorySystem : SystemBase
    {
        const float Tick = 0.2f;
        float _accum;
        EntityQuery _stateQuery, _regionQuery, _regimentQuery, _teamQuery;

        protected override void OnCreate()
        {
            _stateQuery = GetEntityQuery(ComponentType.ReadWrite<GameState>());
            _regionQuery = GetEntityQuery(ComponentType.ReadWrite<RegionData>());
            _regimentQuery = GetEntityQuery(ComponentType.ReadOnly<Regiment>(), ComponentType.ReadOnly<RegimentStats>());
            _teamQuery = GetEntityQuery(ComponentType.ReadWrite<TeamData>());
            RequireForUpdate<GameState>();
        }

        protected override void OnUpdate()
        {
            float dt = math.min(World.Time.DeltaTime, 0.1f);
            if (dt <= 0f || MatchContext.Map == null) return;
            _accum += dt;
            if (_accum < Tick) return;
            float step = _accum;
            _accum = 0f;
            CompleteDependency();

            var em = EntityManager;
            var map = MatchContext.Map;
            var gs = _stateQuery.GetSingleton<GameState>();
            var stateEntity = _stateQuery.GetSingletonEntity();
            int teamCount = MatchContext.TeamEntities.Length;
            int nRegions = map.Regions.Length;

            var regionEntities = _regionQuery.ToEntityArray(Allocator.Temp);
            var regionData = _regionQuery.ToComponentDataArray<RegionData>(Allocator.Temp);
            var regs = _regimentQuery.ToComponentDataArray<Regiment>(Allocator.Temp);
            var regStats = _regimentQuery.ToComponentDataArray<RegimentStats>(Allocator.Temp);

            // Indice per id di regione
            var byId = new int[nRegions];
            for (int i = 0; i < regionData.Length; i++) byId[regionData[i].Id] = i;

            // Presenza nei raggi di cattura
            var presence = new int[teamCount, nRegions];
            for (int k = 0; k < regs.Length; k++)
            {
                var r = regs[k];
                if (r.Mode == RegimentMode.Rotta || r.Alive <= 0 || r.Team >= teamCount) continue;
                for (int i = 0; i < nRegions; i++)
                {
                    var p = regionData[byId[i]].Position;
                    if (math.distancesq(p, r.Centroid) <= GameRules.CaptureRadius * GameRules.CaptureRadius)
                        presence[r.Team, i] += r.Alive;
                }
            }

            var events = em.GetBuffer<GameEvent>(stateEntity);
            bool changed = false;
            for (int i = 0; i < nRegions; i++)
            {
                int idx = byId[i];
                var rd = regionData[idx];
                int present = -1, teamsPresent = 0;
                for (int t = 0; t < teamCount; t++)
                {
                    if (presence[t, i] > 0) teamsPresent++;
                    if (presence[t, i] >= GameRules.CaptureMinSoldiers) present = t;
                }
                if (teamsPresent != 1 || present < 0 || present == rd.Owner)
                {
                    // Contesa: la cattura si ferma. Presidiata dal proprietario o vuota: decade lentamente.
                    if (teamsPresent == 0 || present == rd.Owner)
                    {
                        rd.Progress = math.max(0f, rd.Progress - step / GameRules.CaptureTimeEnemy);
                        if (rd.Progress <= 0f) rd.CapturingTeam = ReplayFormat.NoTeam;
                    }
                    regionData[idx] = rd;
                    continue;
                }
                if (rd.CapturingTeam != present)
                {
                    rd.CapturingTeam = (byte)present;
                    rd.Progress = 0f;
                }
                float needed = rd.Owner == ReplayFormat.NoTeam ? GameRules.CaptureTimeNeutral : GameRules.CaptureTimeEnemy;
                rd.Progress += step / needed;
                if (rd.Progress >= 1f)
                {
                    events.Add(new GameEvent
                    {
                        Time = gs.Time, Kind = ReplayEventKind.RegionCaptured, Region = (ushort)rd.Id,
                        Team = (byte)present, Other = rd.Owner,
                    });
                    rd.Owner = (byte)present;
                    // Le fattorie del vecchio proprietario vengono distrutte
                    rd.Farms = 0;
                    rd.FarmBuildLeft = 0f;
                    rd.CapturingTeam = ReplayFormat.NoTeam;
                    rd.Progress = 0f;
                    changed = true;
                }
                regionData[idx] = rd;
            }

            // Rete di rifornimento
            var owners = new int[nRegions];
            for (int i = 0; i < nRegions; i++)
            {
                byte o = regionData[byId[i]].Owner;
                owners[i] = o == ReplayFormat.NoTeam ? -1 : o;
            }
            var connected = new bool[teamCount][];
            for (int t = 0; t < teamCount; t++)
            {
                connected[t] = new bool[nRegions];
                MapGenerator.ComputeConnected(map, owners, t, connected[t]);
            }
            for (int i = 0; i < nRegions; i++)
            {
                int idx = byId[i];
                var rd = regionData[idx];
                bool c = owners[i] >= 0 && owners[i] < teamCount && connected[owners[i]][i];
                if (c != rd.Connected) changed = true;
                rd.Connected = c;
                // Costruzione delle fattorie
                if (rd.FarmBuildLeft > 0f && owners[i] >= 0)
                {
                    rd.FarmBuildLeft -= step;
                    if (rd.FarmBuildLeft <= 0f)
                    {
                        rd.FarmBuildLeft = 0f;
                        rd.Farms = math.min(rd.FarmSlots, rd.Farms + 1);
                        changed = true;
                        events = em.GetBuffer<GameEvent>(stateEntity);
                        events.Add(new GameEvent
                        {
                            Time = gs.Time, Kind = ReplayEventKind.FarmBuilt, Region = (ushort)rd.Id,
                            Team = (byte)owners[i], Count = (ushort)rd.Farms,
                        });
                    }
                }
                regionData[idx] = rd;
            }
            _regionQuery.CopyFromComponentDataArray(regionData);
            if (changed) MatchContext.TerritoryDirty = true;

            // Economia e reclutamento
            var spawnTeam = new int[teamCount];
            var spawnClass = new UnitClass[teamCount];
            for (int t = 0; t < teamCount; t++)
            {
                spawnTeam[t] = -1;
                var teamEntity = MatchContext.TeamEntities[t];
                var td = em.GetComponentData<TeamData>(teamEntity);
                float pf = 0f, pw = 0f, pi = 0f;
                for (int i = 0; i < nRegions; i++)
                {
                    if (owners[i] != t || !connected[t][i]) continue;
                    var def = map.Regions[i];
                    GameRules.Production(def.Kind, def.CapitalOf == t, out float f, out float w, out float ir);
                    f += regionData[byId[i]].Farms * GameRules.FarmFood;
                    pf += f; pw += w; pi += ir;
                }
                pf *= td.FoodMul; pw *= td.WoodMul; pi *= td.GoldMul;

                float upkeep = 0f;
                int soldiers = 0, regiments = 0, active = 0;
                for (int k = 0; k < regs.Length; k++)
                {
                    if (regs[k].Team != t) continue;
                    upkeep += regs[k].Alive * regStats[k].Value.UpkeepFood * regStats[k].UpkeepMul;
                    soldiers += regs[k].Alive;
                    regiments++;
                    if (regs[k].Mode != RegimentMode.Rotta && regs[k].Alive > 0) active++;
                }
                td.Food = math.max(0f, td.Food + (pf - upkeep) * step);
                td.Wood += pw * step;
                td.Gold += pi * step;
                td.FoodRate = pf - upkeep;
                td.WoodRate = pw;
                td.GoldRate = pi;
                td.Upkeep = upkeep;
                td.Soldiers = soldiers;
                td.Regiments = regiments;

                var queue = em.GetBuffer<RecruitOrder>(teamEntity);
                bool capitalHeld = owners[td.CapitalRegion] == t;
                if (queue.Length > 0 && capitalHeld)
                {
                    var o = queue[0];
                    o.TimeLeft -= step;
                    if (o.TimeLeft <= 0f)
                    {
                        spawnTeam[t] = t;
                        spawnClass[t] = o.Class;
                        queue.RemoveAt(0);
                    }
                    else queue[0] = o;
                }

                // Evoluzione del municipio (si ferma se la capitale non è in mano propria)
                if (td.TierTimeLeft > 0f && capitalHeld)
                {
                    td.TierTimeLeft -= step;
                    if (td.TierTimeLeft <= 0f)
                    {
                        td.TierTimeLeft = 0f;
                        td.TierTotalTime = 0f;
                        td.Tier = math.min(GameRules.MaxTier, td.Tier + 1);
                        em.GetBuffer<GameEvent>(stateEntity).Add(new GameEvent
                        {
                            Time = gs.Time, Kind = ReplayEventKind.TierReached, Team = (byte)t, Count = (ushort)td.Tier,
                        });
                        queue = em.GetBuffer<RecruitOrder>(teamEntity);
                    }
                }

                // Eliminazione
                if (gs.Winner == ReplayFormat.NoTeam && !td.Eliminated)
                {
                    bool lost = !capitalHeld;
                    bool noArmy = active == 0 && queue.Length == 0 && spawnTeam[t] < 0;
                    if (gs.BattleMode && noArmy && gs.Time > 5f) lost = true;
                    if (!gs.BattleMode && noArmy && regiments == 0 && !CanAffordAny(t, td)) lost = true;
                    if (lost) td.Eliminated = true;
                }
                em.SetComponentData(teamEntity, td);
            }

            // Vittoria: resta una sola squadra non eliminata
            if (gs.Winner == ReplayFormat.NoTeam)
            {
                int alive = 0, last = -1;
                for (int t = 0; t < teamCount; t++)
                {
                    var td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[t]);
                    if (!td.Eliminated) { alive++; last = t; }
                }
                if (alive <= 1)
                {
                    var g = _stateQuery.GetSingleton<GameState>();
                    g.Winner = alive == 1 ? (byte)last : ReplayFormat.NoTeam;
                    _stateQuery.SetSingleton(g);
                    em.GetBuffer<GameEvent>(stateEntity).Add(new GameEvent { Time = gs.Time, Kind = ReplayEventKind.MatchEnded, Team = g.Winner });
                    MatchContext.Over = true;
                    MatchContext.Winner = alive == 1 ? last : -1;
                    MatchContext.EndReason = gs.BattleMode ? "esercito nemico distrutto o in rotta" : "capitale conquistata";
                }
            }

            // Nuovi reggimenti (cambi strutturali alla fine)
            for (int t = 0; t < teamCount; t++)
            {
                if (spawnTeam[t] < 0) continue;
                var td = em.GetComponentData<TeamData>(MatchContext.TeamEntities[t]);
                float2 toCenter = math.normalizesafe(-td.CapitalPos, new float2(0f, 1f));
                float2 right = Formation.Right(toCenter);
                float lateral = ((MatchContext.NextRegimentId % 3) - 1) * 48f;
                float2 pos = td.CapitalPos + toCenter * 60f + right * lateral;
                Spawner.SpawnRegiment(em, t, spawnClass[t], pos, toCenter, gs.Time);
            }
        }

        static bool CanAffordAny(int team, TeamData td)
        {
            var civ = MatchContext.Civs[team];
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var st = civ.Stats((UnitClass)c);
                if (st.Tier > td.Tier) continue;
                if (td.Food >= st.CostFood && td.Wood >= st.CostWood && td.Gold >= st.CostGold) return true;
            }
            return false;
        }
    }
}
