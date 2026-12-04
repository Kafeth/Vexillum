using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        const float EconomyTick = 0.2f;
        float _economyAccum;

        // ───────────────────────── Piazzamento ─────────────────────────

        /// <summary>true se in <paramref name="pos"/> si può piazzare l'edificio (terreno, distanze, giacimento); non controlla il legno.</summary>
        public bool CanPlace(int team, BuildingKind kind, Vec2 pos, out int deposit)
        {
            deposit = -1;
            if (kind == BuildingKind.Municipio) return false;
            float rad = GameRules.BuildingRadiusOf(kind);

            if (kind == BuildingKind.Segheria || kind == BuildingKind.Miniera)
            {
                var want = kind == BuildingKind.Segheria ? DepositKind.Legno : DepositKind.Oro;
                float best = 12f * 12f;
                for (int i = 0; i < Map.Deposits.Length; i++)
                {
                    var d = Map.Deposits[i];
                    if (d.Kind != want || DepositOwner[i] != null) continue;
                    float d2 = Vec2.DistanceSq(new Vec2(d.X, d.Z), pos);
                    if (d2 < best) { best = d2; deposit = i; }
                }
                if (deposit < 0) return false;
                pos = new Vec2(Map.Deposits[deposit].X, Map.Deposits[deposit].Z);
            }
            else if (kind == BuildingKind.Fabbro)
            {
                foreach (var b in Buildings)
                    if (b.Team == team && b.Kind == BuildingKind.Fabbro && !b.Destroyed) return false;
            }
            else if (kind == BuildingKind.Fattoria)
            {
                int farms = 0;
                foreach (var b in Buildings)
                    if (b.Team == team && b.Kind == BuildingKind.Fattoria) farms++;
                if (farms >= GameRules.MaxFarms) return false;
            }
            if (Teams[team].Tier < GameRules.BuildingTier(kind)) return false;

            // Terreno: libero e abbastanza piano
            if (Map.IsBlockedAt(pos.X, pos.Y)) return false;
            for (int k = 0; k < 4; k++)
            {
                float ax = (k & 1) == 0 ? -rad : rad, az = (k & 2) == 0 ? -rad : rad;
                if (Map.IsBlockedAt(pos.X + ax, pos.Y + az)) return false;
            }
            Map.GradientAt(pos.X, pos.Y, out float gx, out float gz);
            if (gx * gx + gz * gz > 0.30f * 0.30f) return false;

            foreach (var b in Buildings)
            {
                if (b.Destroyed) continue;
                float need = (kind == BuildingKind.Muro && b.Kind == BuildingKind.Muro) ? GameRules.WallSpacing : rad + b.Radius + 1f;
                if (Vec2.Distance(b.Pos, pos) < need) return false;
            }
            return true;
        }

        /// <summary>Piazza un edificio pagando il legno. Parte da un terzo dei punti vita e avanza solo con un cantiere servito.</summary>
        public SimBuilding TryPlace(int team, BuildingKind kind, Vec2 pos)
        {
            if (!CanPlace(team, kind, pos, out int deposit)) return null;
            var td = Teams[team];
            GameRules.BuildingCostFull(kind, out float wood, out float gold, out float seconds);
            if (td.Wood < wood || td.Gold < gold) return null;
            td.Wood -= wood;
            td.Gold -= gold;
            if (deposit >= 0) pos = new Vec2(Map.Deposits[deposit].X, Map.Deposits[deposit].Z);
            return AddBuilding(team, kind, pos, false, deposit);
        }

        /// <summary>Cantiere servito: entro il raggio sicuro dal proprio Municipio o da un proprio Castello completato, oppure truppe amiche (almeno 20 soldati) entro il raggio.</summary>
        bool IsSupported(SimBuilding b)
        {
            {
                var m = Teams[b.Team].Municipio;
                if (m != null && !m.Destroyed && Vec2.Distance(m.Pos, b.Pos) <= GameRules.FarmSafeRadius) return true;
            }
            if (b.Kind != BuildingKind.Castello && b.Kind != BuildingKind.Municipio)
                foreach (var c in Buildings)
                    if (c.Team == b.Team && c.Kind == BuildingKind.Castello && c.Complete && !c.Destroyed
                        && Vec2.Distance(c.Pos, b.Pos) <= GameRules.CastleSupportRadius) return true;
            int soldiers = 0;
            float r2 = GameRules.BuilderRadius * GameRules.BuilderRadius;
            foreach (var r in Regiments)
                if (r.Team == b.Team && r.Alive > 0 && Vec2.DistanceSq(r.Centroid, b.Pos) <= r2) soldiers += r.Alive;
            return soldiers >= GameRules.BuilderMinSoldiers;
        }

        // ───────────────────────── Ordini ─────────────────────────

        /// <summary>Ordina un reclutamento se le risorse bastano.</summary>
        public bool TryRecruit(int team, UnitClass cls)
        {
            var td = Teams[team];
            var st = td.Civ.Stats(cls);
            if (st.Tier > td.Tier) return false;
            if (td.Food < st.CostFood || td.Wood < st.CostWood || td.Gold < st.CostGold) return false;
            if (td.Queue.Count >= 8) return false;
            td.Food -= st.CostFood;
            td.Wood -= st.CostWood;
            td.Gold -= st.CostGold;
            td.Queue.Add(new SimRecruit { Class = cls, TimeLeft = st.RecruitTime });
            return true;
        }

        /// <summary>Avvia il miglioramento di un estrattore al livello successivo (costo pagato subito). Richiede Municipio di tier pari al livello di arrivo.</summary>
        public bool TryUpgradeExtractor(int team, SimBuilding b)
        {
            if (b == null || b.Team != team || b.Destroyed || !b.Complete || b.UpgradeTo > 0) return false;
            if (b.Kind != BuildingKind.Segheria && b.Kind != BuildingKind.Miniera) return false;
            int to = b.Level + 1;
            if (to > GameRules.MaxExtractorLevel) return false;
            var td = Teams[team];
            if (td.Tier < to) return false;
            if (!GameRules.ExtractorUpgrade(to, out float wood, out float gold, out float seconds)) return false;
            if (td.Wood < wood || td.Gold < gold) return false;
            td.Wood -= wood; td.Gold -= gold;
            b.UpgradeTo = to;
            b.UpgradeLeft = b.UpgradeTotal = seconds;
            return true;
        }

        /// <summary>true se la squadra ha un Fabbro completo.</summary>
        public bool HasSmith(int team)
        {
            foreach (var b in Buildings)
                if (b.Team == team && b.Kind == BuildingKind.Fabbro && b.Complete && !b.Destroyed) return true;
            return false;
        }

        /// <summary>Avvia un potenziamento del fabbro (linea 0–4, livello successivo). Richiede Fabbro completo, Municipio di tier pari al livello + 1 e nessuna ricerca in corso.</summary>
        public bool TryResearch(int team, int line)
        {
            var td = Teams[team];
            if (line < 0 || line >= GameRules.UpgradeLines || td.ResearchLine >= 0) return false;
            int to = td.Upgrade[line] + 1;
            if (to > GameRules.MaxUpgradeLevel || td.Tier < to + 1) return false;
            if (!HasSmith(team)) return false;
            if (!GameRules.UpgradeCost(to, out float wood, out float gold, out float seconds)) return false;
            if (td.Wood < wood || td.Gold < gold) return false;
            td.Wood -= wood; td.Gold -= gold;
            td.ResearchLine = line;
            td.ResearchLeft = td.ResearchTotal = seconds;
            return true;
        }

        /// <summary>Avvia l'evoluzione del municipio al tier successivo (costo pagato subito).</summary>
        public bool TryUpgradeTier(int team)
        {
            var td = Teams[team];
            if (td.Tier >= GameRules.MaxTier || td.TierTimeLeft > 0f) return false;
            if (!GameRules.TierUpgrade(td.Tier + 1, out float f, out float w, out float g, out float seconds)) return false;
            if (td.Food < f || td.Wood < w || td.Gold < g) return false;
            td.Food -= f; td.Wood -= w; td.Gold -= g;
            td.TierTimeLeft = td.TierTotalTime = seconds;
            return true;
        }

        // ───────────────────────── Economia (5 volte al secondo) ─────────────────────────

        void EconomyUpdate(float dt)
        {
            _economyAccum += dt;
            if (_economyAccum < EconomyTick) return;
            float step = _economyAccum;
            _economyAccum = 0f;

            // Costruzione: avanza solo se servita, i punti vita crescono fino al massimo
            foreach (var b in Buildings)
            {
                if (b.Destroyed || b.Complete) continue;
                if (!IsSupported(b)) continue;
                b.BuildLeft -= step;
                b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * (1f - GameRules.BuildingStartHpFraction) * step / b.BuildTime);
                if (b.BuildLeft <= 0f)
                {
                    b.BuildLeft = 0f;
                    b.Complete = true;
                    if (Settings.RecordEvents) Events.Add(ReplayEvent.BuildingCompleted(Time, b.Id, (byte)b.Team, (byte)b.Kind));
                }
            }

            // Miglioramenti degli estrattori: avanzano se l'edificio è servito
            foreach (var b in Buildings)
            {
                if (b.Destroyed || b.UpgradeTo == 0) continue;
                if (!IsSupported(b)) continue;
                b.UpgradeLeft -= step;
                if (b.UpgradeLeft > 0f) continue;
                b.Level = b.UpgradeTo;
                b.UpgradeTo = 0;
                b.UpgradeLeft = 0f;
                float frac = b.Hp / b.MaxHp;
                b.MaxHp = GameRules.BuildingMaxHp(b.Kind) * (1f + 0.5f * (b.Level - 1));
                b.Hp = b.MaxHp * frac;
                if (Settings.RecordEvents) Events.Add(ReplayEvent.ExtractorUpgraded(Time, b.Id, (byte)b.Team, (byte)b.Level));
            }

            // Ricerca del fabbro: avanza finché esiste un Fabbro completo
            for (int t = 0; t < 2; t++)
            {
                var td = Teams[t];
                if (td.ResearchLine < 0 || !HasSmith(t)) continue;
                td.ResearchLeft -= step;
                if (td.ResearchLeft > 0f) continue;
                td.Upgrade[td.ResearchLine]++;
                if (Settings.RecordEvents) Events.Add(ReplayEvent.UpgradeResearched(Time, (byte)t, (byte)td.ResearchLine, (byte)td.Upgrade[td.ResearchLine]));
                td.ResearchLine = -1;
                td.ResearchLeft = 0f;
            }

            // Distruzioni
            bool removed = false;
            foreach (var b in Buildings)
            {
                if (b.Destroyed || b.Hp > 0f) continue;
                b.Destroyed = true;
                removed = true;
                if (b.Deposit >= 0) DepositOwner[b.Deposit] = null;
                if (b.Kind == BuildingKind.Muro) { _walls[b.Team].Remove(b); _wallsDirty = true; }
                if (Settings.RecordEvents)
                    Events.Add(ReplayEvent.BuildingDestroyed(Time, b.Id, (byte)b.Team, (byte)b.Kind, (byte)(1 - b.Team)));
            }
            if (removed) Buildings.RemoveAll(b => b.Destroyed);

            if (_wallsDirty)
            {
                _wallsDirty = false;
                // I muri di una squadra sono ostacoli per la navigazione dell'altra
                for (int t = 0; t < 2; t++)
                {
                    var centers = new List<Vec2>();
                    foreach (var w in _walls[1 - t]) centers.Add(w.Pos);
                    NavFor[t].SetObstacles(centers, GameRules.MuroRadius);
                }
            }

            var spawnClass = new UnitClass[2];
            var spawn = new bool[2];
            for (int t = 0; t < 2; t++)
            {
                var td = Teams[t];
                var civ = td.Civ;
                bool townAlive = !td.Municipio.Destroyed;
                float pf = 0f, pw = 0f, pg = 0f;
                if (townAlive) { pf += GameRules.TownFood; pw += GameRules.TownWood; pg += GameRules.TownGold; }
                foreach (var b in Buildings)
                {
                    if (b.Team != t || !b.Complete) continue;
                    switch (b.Kind)
                    {
                        case BuildingKind.Fattoria: pf += GameRules.FarmFood; break;
                        case BuildingKind.Segheria: pw += GameRules.SawmillWood * GameRules.ExtractorYield(b.Level); break;
                        case BuildingKind.Miniera: pg += GameRules.MineGold * GameRules.ExtractorYield(b.Level); break;
                    }
                }
                pf *= civ.FoodProduction; pw *= civ.WoodProduction; pg *= civ.GoldProduction;

                float upkeep = 0f;
                int soldiers = 0, regiments = 0;
                foreach (var r in Regiments)
                {
                    if (r.Team != t) continue;
                    upkeep += r.Alive * r.St.UpkeepFood * r.UpkeepMul * GameRules.UpkeepScale;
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

                if (td.Queue.Count > 0 && townAlive)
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

                if (td.TierTimeLeft > 0f && townAlive)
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

                if (!Over && !td.Eliminated)
                {
                    bool lost = !townAlive;
                    bool noArmy = soldiers == 0 && td.Queue.Count == 0 && !spawn[t];
                    if (Settings.BattleMode && noArmy && Time > 5f) lost = true;
                    if (!Settings.BattleMode && noArmy && regiments == 0 && !CanAffordAny(td)) lost = true;
                    if (lost) td.Eliminated = true;
                }
            }

            if (!Over)
            {
                int alive = 0, last = -1;
                for (int t = 0; t < 2; t++)
                    if (!Teams[t].Eliminated) { alive++; last = t; }
                if (alive <= 1)
                {
                    Over = true;
                    Winner = alive == 1 ? last : -1;
                    bool townDown = Teams[0].Municipio.Destroyed || Teams[1].Municipio.Destroyed;
                    EndReason = townDown ? "Municipio distrutto" : (Settings.BattleMode ? "esercito nemico annientato" : "nessun superstite");
                    if (Settings.RecordEvents) Events.Add(ReplayEvent.MatchEnded(Time, Winner < 0 ? ReplayFormat.NoTeam : (byte)Winner));
                }
            }

            // Nuovi reggimenti (a fine passo), davanti al Municipio verso il nemico
            for (int t = 0; t < 2; t++)
            {
                if (!spawn[t]) continue;
                var td = Teams[t];
                var toEnemy = Vec2.NormalizeSafe(Teams[1 - t].CapitalPos - td.CapitalPos, new Vec2(1f, 0f));
                var right = Formation.Right(toEnemy);
                float lateral = ((_nextRegimentId % 3) - 1) * 48f;
                SpawnRegiment(t, spawnClass[t], td.CapitalPos + toEnemy * 60f + right * lateral, toEnemy);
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
