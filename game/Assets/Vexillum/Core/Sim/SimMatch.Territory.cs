using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        const float TerritoryTick = 0.2f;
        float _territoryAccum;

        /// <summary>
        /// Territorio ed economia (5 volte al secondo): cattura dei nodi, produzione, reclutamento,
        /// evoluzione del municipio, condizioni di vittoria. Ogni regione posseduta produce.
        /// </summary>
        void TerritoryUpdate(float dt)
        {
            _territoryAccum += dt;
            if (_territoryAccum < TerritoryTick) return;
            float step = _territoryAccum;
            _territoryAccum = 0f;

            int teamCount = 2;
            int nRegions = Regions.Length;

            // Presenza nei raggi di cattura
            var presence = new int[teamCount, nRegions];
            foreach (var r in Regiments)
            {
                if (r.Alive <= 0) continue;
                for (int i = 0; i < nRegions; i++)
                    if (Vec2.DistanceSq(Regions[i].Pos, r.Centroid) <= GameRules.CaptureRadius * GameRules.CaptureRadius)
                        presence[r.Team, i] += r.Alive;
            }

            for (int i = 0; i < nRegions; i++)
            {
                var rd = Regions[i];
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
                        rd.Progress = Math.Max(0f, rd.Progress - step / GameRules.CaptureTimeEnemy);
                        if (rd.Progress <= 0f) rd.CapturingTeam = -1;
                    }
                }
                else
                {
                    if (rd.CapturingTeam != present) { rd.CapturingTeam = present; rd.Progress = 0f; }
                    float needed = rd.Owner < 0 ? GameRules.CaptureTimeNeutral : GameRules.CaptureTimeEnemy;
                    rd.Progress += step / needed;
                    if (rd.Progress >= 1f)
                    {
                        if (Settings.RecordEvents)
                            Events.Add(ReplayEvent.RegionCaptured(Time, rd.Id, (byte)present, rd.Owner < 0 ? ReplayFormat.NoTeam : (byte)rd.Owner));
                        rd.Owner = present;
                        // Le fattorie del vecchio proprietario vengono distrutte
                        rd.Farms = 0;
                        rd.FarmBuildLeft = 0f;
                        rd.CapturingTeam = -1;
                        rd.Progress = 0f;
                    }
                }

                // Costruzione delle fattorie
                if (rd.FarmBuildLeft > 0f && rd.Owner >= 0)
                {
                    rd.FarmBuildLeft -= step;
                    if (rd.FarmBuildLeft <= 0f)
                    {
                        rd.FarmBuildLeft = 0f;
                        rd.Farms = Math.Min(rd.FarmSlots, rd.Farms + 1);
                        if (Settings.RecordEvents) Events.Add(ReplayEvent.FarmBuilt(Time, rd.Id, (byte)rd.Owner, (byte)rd.Farms));
                    }
                }
            }

            // Economia e reclutamento
            var spawnClass = new UnitClass[teamCount];
            var spawn = new bool[teamCount];
            for (int t = 0; t < teamCount; t++)
            {
                var td = Teams[t];
                var civ = td.Civ;
                float pf = 0f, pw = 0f, pg = 0f;
                for (int i = 0; i < nRegions; i++)
                {
                    var rd = Regions[i];
                    if (rd.Owner != t) continue;
                    GameRules.Production(rd.Kind, rd.CapitalOf == t, out float f, out float w, out float g);
                    f += rd.Farms * GameRules.FarmFood;
                    pf += f; pw += w; pg += g;
                }
                pf *= civ.FoodProduction; pw *= civ.WoodProduction; pg *= civ.GoldProduction;

                float upkeep = 0f;
                int soldiers = 0, regiments = 0;
                foreach (var r in Regiments)
                {
                    if (r.Team != t) continue;
                    upkeep += r.Alive * r.St.UpkeepFood * r.UpkeepMul;
                    soldiers += r.Alive;
                    regiments++;
                }
                td.Food = Math.Max(0f, td.Food + (pf - upkeep) * step);
                td.Wood += pw * step;
                td.Gold += pg * step;
                td.FoodRate = pf - upkeep;
                td.WoodRate = pw;
                td.GoldRate = pg;
                td.Upkeep = upkeep;
                td.Soldiers = soldiers;
                td.Regiments = regiments;

                bool capitalHeld = Regions[td.CapitalRegion].Owner == t;
                if (td.Queue.Count > 0 && capitalHeld)
                {
                    var o = td.Queue[0];
                    o.TimeLeft -= step;
                    if (o.TimeLeft <= 0f)
                    {
                        spawn[t] = true;
                        spawnClass[t] = o.Class;
                        td.Queue.RemoveAt(0);
                    }
                    else td.Queue[0] = o;
                }

                // Evoluzione del municipio (si ferma se la capitale non è in mano propria)
                if (td.TierTimeLeft > 0f && capitalHeld)
                {
                    td.TierTimeLeft -= step;
                    if (td.TierTimeLeft <= 0f)
                    {
                        td.TierTimeLeft = 0f;
                        td.TierTotalTime = 0f;
                        td.Tier = Math.Min(GameRules.MaxTier, td.Tier + 1);
                        if (Settings.RecordEvents) Events.Add(ReplayEvent.TierReached(Time, (byte)t, (byte)td.Tier));
                    }
                }

                // Eliminazione
                if (!Over && !td.Eliminated)
                {
                    bool lost = !capitalHeld;
                    bool noArmy = soldiers == 0 && td.Queue.Count == 0 && !spawn[t];
                    if (Settings.BattleMode && noArmy && Time > 5f) lost = true;
                    if (!Settings.BattleMode && noArmy && regiments == 0 && !CanAffordAny(td)) lost = true;
                    if (lost) td.Eliminated = true;
                }
            }

            // Vittoria: resta una sola squadra non eliminata
            if (!Over)
            {
                int alive = 0, last = -1;
                for (int t = 0; t < teamCount; t++)
                    if (!Teams[t].Eliminated) { alive++; last = t; }
                if (alive <= 1)
                {
                    Over = true;
                    Winner = alive == 1 ? last : -1;
                    EndReason = Settings.BattleMode ? "esercito nemico annientato" : (alive == 1 ? "capitale conquistata" : "nessun superstite");
                    if (Settings.RecordEvents) Events.Add(ReplayEvent.MatchEnded(Time, Winner < 0 ? ReplayFormat.NoTeam : (byte)Winner));
                }
            }

            // Nuovi reggimenti (a fine passo)
            for (int t = 0; t < teamCount; t++)
            {
                if (!spawn[t]) continue;
                var td = Teams[t];
                var toCenter = Vec2.NormalizeSafe(-td.CapitalPos, new Vec2(0f, 1f));
                var right = Formation.Right(toCenter);
                float lateral = ((_nextRegimentId % 3) - 1) * 48f;
                SpawnRegiment(t, spawnClass[t], td.CapitalPos + toCenter * 60f + right * lateral, toCenter);
            }
        }

        bool CanAffordAny(SimTeam td)
        {
            for (int c = 0; c < UnitClasses.Count; c++)
            {
                var st = td.Civ.Stats((UnitClass)c);
                if (st.Tier > td.Tier) continue;
                if (td.Food >= st.CostFood && td.Wood >= st.CostWood && td.Gold >= st.CostGold) return true;
            }
            return false;
        }
    }
}
