using System;
using System.Collections.Generic;
using Vexillum.Core.Replay;

namespace Vexillum.Core.Sim
{
    public sealed partial class SimMatch
    {
        /// <summary>Diagnostica: legno speso per squadra; indici 0–9 edifici per tipo, 10 unità, 11 miglioramenti degli estrattori, 12 evoluzioni del Municipio.</summary>
        /// <summary>Legno speso per voce: 0–13 per tipo di edificio, poi <see cref="SpentUnits"/>, <see cref="SpentExtractorUpgrades"/>, <see cref="SpentTier"/>.</summary>
        public readonly float[,] WoodSpent = new float[SimSettings.MaxPlayers, 17];
        public const int SpentUnits = 14, SpentExtractorUpgrades = 15, SpentTier = 16;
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
                if (!FindFarmSlot(team, pos, out var slot, out _)) return false;
                pos = slot;
            }
            else if (kind == BuildingKind.Granaio)
            {
                int granaries = 0;
                foreach (var b in Buildings)
                    if (b.Team == team && b.Kind == BuildingKind.Granaio && !b.Destroyed) granaries++;
                if (granaries >= GameRules.MaxGranaries) return false;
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

        /// <summary>Perché l'edificio non si può piazzare qui (testo per il giocatore), null se si può. Stesse regole di <see cref="CanPlace"/>, più il costo.</summary>
        public string PlaceProblem(int team, BuildingKind kind, Vec2 pos)
        {
            if (kind == BuildingKind.Municipio) return "Il Municipio non si costruisce";
            if (kind == BuildingKind.Fattoria && FindFarmSlot(team, pos, out var fslot, out _)) pos = fslot;
            var td = Teams[team];
            if (td.Tier < GameRules.BuildingTier(kind)) return "Richiede il tier " + GameRules.BuildingTier(kind) + " (" + GameRules.TierName(GameRules.BuildingTier(kind)) + ")";
            // Nessun controllo delle scorte: il costo si consuma mentre si costruisce (stile Planetary Annihilation)
            if (WorkerCount(team) == 0) return "Nessun lavoratore: addestralo dal Municipio";
            if (CanPlace(team, kind, pos, out _)) return null;
            if (kind == BuildingKind.Segheria || kind == BuildingKind.Miniera) return kind == BuildingKind.Segheria ? "Va su un giacimento di legno libero" : "Va su un giacimento d'oro libero";
            int count = 0;
            foreach (var b in Buildings) if (b.Team == team && b.Kind == kind && !b.Destroyed) count++;
            if (kind == BuildingKind.Fabbro && count > 0) return "Si può avere un solo Fabbro";
            if (kind == BuildingKind.Fattoria && count >= GameRules.MaxFarms) return "Numero massimo di fattorie raggiunto";
            if (kind == BuildingKind.Fattoria && !HasFarmSlot(team, pos)) return "Le fattorie vanno nei posti attorno a un granaio o al Municipio: qui non ce n'è uno libero";
            if (kind == BuildingKind.Granaio && count >= GameRules.MaxGranaries) return "Numero massimo di granai raggiunto";
            float rad = GameRules.BuildingRadiusOf(kind);
            if (Map.IsBlockedAt(pos.X, pos.Y)) return "Terreno impraticabile";
            for (int k = 0; k < 4; k++)
            {
                float ax = (k & 1) == 0 ? -rad : rad, az = (k & 2) == 0 ? -rad : rad;
                if (Map.IsBlockedAt(pos.X + ax, pos.Y + az)) return "Terreno impraticabile";
            }
            Map.GradientAt(pos.X, pos.Y, out float gx, out float gz);
            if (gx * gx + gz * gz > 0.30f * 0.30f) return "Terreno troppo ripido";
            return "Troppo vicino a un altro edificio";
        }

        static bool IsGranaryBuilding(SimBuilding b) { return !b.Destroyed && (b.Kind == BuildingKind.Municipio || b.Kind == BuildingKind.Granaio); }

        /// <summary>Fattorie (anche in costruzione) della squadra entro il raggio di un granaio.</summary>
        int FarmsInReach(int team, SimBuilding g)
        {
            int n = 0;
            float r2 = GameRules.GranaryReach * GameRules.GranaryReach;
            foreach (var f in Buildings)
                if (f.Team == team && f.Kind == BuildingKind.Fattoria && !f.Destroyed && Vec2.DistanceSq(f.Pos, g.Pos) <= r2) n++;
            return n;
        }

        /// <summary>Esiste un posto fattoria libero vicino a <paramref name="pos"/>?</summary>
        public bool HasFarmSlot(int team, Vec2 pos) { return FindFarmSlot(team, pos, out _, out _); }

        /// <summary>Gli 8 posti fattoria attorno a un granaio o al Municipio: griglia 3×3 col granaio al centro, allineata agli assi.</summary>
        public static Vec2[] FarmSlotsOf(BuildingKind host, Vec2 center)
        {
            float p = GameRules.FarmSlotPitch(host);
            var s = new Vec2[8];
            int k = 0;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dz != 0) s[k++] = center + new Vec2(dx * p, dz * p);
            return s;
        }

        /// <summary>Il posto è occupato da un edificio (fattoria o altro) che ci sta sopra?</summary>
        public bool FarmSlotTaken(Vec2 slot)
        {
            float fr = GameRules.BuildingRadiusOf(BuildingKind.Fattoria);
            foreach (var b in Buildings)
                if (!b.Destroyed && Vec2.Distance(b.Pos, slot) < (b.Kind == BuildingKind.Muro ? GameRules.WallSpacing : b.Radius + fr + 1f) - 0.01f) return true;
            return false;
        }

        /// <summary>
        /// Posto fattoria libero più vicino a <paramref name="pos"/> (entro mezzo passo), attorno a un proprio granaio o al Municipio,
        /// anche in costruzione. La fattoria si posa esattamente lì.
        /// </summary>
        public bool FindFarmSlot(int team, Vec2 pos, out Vec2 slot, out SimBuilding host)
        {
            slot = pos; host = null;
            float bd = float.MaxValue;
            foreach (var g in Buildings)
            {
                if (g.Team != team || !IsGranaryBuilding(g)) continue;
                float snap = GameRules.FarmSlotPitch(g.Kind) * 0.6f;
                if (Vec2.Distance(g.Pos, pos) > GameRules.FarmSlotPitch(g.Kind) * 2f) continue;
                foreach (var s in FarmSlotsOf(g.Kind, g.Pos))
                {
                    float d = Vec2.Distance(s, pos);
                    if (d > snap || d >= bd || FarmSlotTaken(s)) continue;
                    bd = d; slot = s; host = g;
                }
            }
            return host != null;
        }

        /// <summary>
        /// Ogni fattoria completa è servita dal granaio (o Municipio) completo nella cui griglia di posti sta; se quello cade non produce,
        /// e non passa a un altro granaio (una fattoria fuori da ogni griglia non produce).
        /// </summary>
        void AssignFarms(int team)
        {
            var slots = new Dictionary<SimBuilding, int>();
            foreach (var g in Buildings)
                if (g.Team == team && IsGranaryBuilding(g) && g.Complete) slots[g] = 0;
            foreach (var f in Buildings)
            {
                if (f.Team != team || f.Kind != BuildingKind.Fattoria) continue;
                f.Granary = null;
                if (f.Destroyed || !f.Complete) continue;
                SimBuilding host = null;
                foreach (var g in Buildings)
                {
                    if (g.Team != team || !IsGranaryBuilding(g)) continue;
                    foreach (var sl in FarmSlotsOf(g.Kind, g.Pos)) if (Vec2.DistanceSq(sl, f.Pos) < 0.25f) { host = g; break; }
                    if (host != null) break;
                }
                if (host != null && host.Complete && slots.TryGetValue(host, out int used) && used < GameRules.GranaryCapacity) { f.Granary = host; slots[host] = used + 1; }
            }
        }

        /// <summary>
        /// Piazza un cantiere. Non si paga nulla subito (dicembre 2026, stile Planetary Annihilation): il costo si consuma man mano che
        /// i lavoratori costruiscono, e senza risorse il cantiere rallenta fino a fermarsi. L'IA però non posa un cantiere che le sue scorte
        /// libere (tolto quanto già impegnato negli altri cantieri) non coprono. <paramref name="level"/> 2 = Segheria o Miniera avanzata
        /// (dal tier 2), con il costo e il tempo dei miglioramenti in più.
        /// </summary>
        public SimBuilding TryPlace(int team, BuildingKind kind, Vec2 pos, int level = 1)
        {
            if (kind == BuildingKind.Fattoria && FindFarmSlot(team, pos, out var fs, out _)) pos = fs; // nel posto della griglia
            if (level < 1 || level > 2 || (level > 1 && (!GameRules.HasAdvanced(kind) || Teams[team].Tier < level))) return null;
            if (!CanPlace(team, kind, pos, out int deposit)) return null;
            var td = Teams[team];
            GameRules.BuildingCostAt(kind, level, out float wood, out float gold, out float seconds);
            if (_aiViewTeam == team)
            {
                if (td.Wood < wood || td.Gold < gold) return null;
                // Le scorte che l'IA vede scendono subito, come prima: così non impegna due volte le stesse risorse
                td.Wood -= wood; td.Gold -= gold; _aiViewWood += wood; _aiViewGold += gold;
            }
            if (deposit >= 0) pos = new Vec2(Map.Deposits[deposit].X, Map.Deposits[deposit].Z);
            return AddBuilding(team, kind, pos, false, deposit, level);
        }

        // ───────────────────────── Consumo graduale (stile Planetary Annihilation) ─────────────────────────

        /// <summary>Squadra per cui l'IA sta decidendo (−1 nessuna) e risorse impegnate nei cantieri posati in questa decisione.</summary>
        int _aiViewTeam = -1;
        float _aiViewWood, _aiViewGold;
        float _aiRealFood, _aiRealWood, _aiRealGold, _aiShownFood, _aiShownWood, _aiShownGold;

        /// <summary>Risorse ancora da consumare per cantieri e unità in addestramento della squadra.</summary>
        public void Committed(int team, out float food, out float wood, out float gold)
        {
            food = wood = gold = 0f;
            var civ = Teams[team].Civ;
            foreach (var b in Buildings)
            {
                if (b.Team != team || b.Destroyed || b.Demolished) continue;
                if (!b.Complete)
                {
                    float left = 1f - BuildPaidFraction(b);
                    wood += b.CostWood * left; gold += b.CostGold * left;
                }
                if (b.Training >= 0)
                {
                    GameRules.UnitCost(civ.Stats((UnitClass)b.Training), out float f, out float w, out float g);
                    float left = 1f - TrainPaidFraction(b);
                    food += f * left; wood += w * left; gold += g * left;
                }
            }
        }

        /// <summary>
        /// Prima di una decisione dell'IA: le scorte che vede sono quelle libere (tolto quanto resta da consumare nei cantieri e
        /// nell'addestramento in corso), cioè quelle che vedeva quando tutto si pagava subito. <see cref="EndAiView"/> rimette le scorte vere,
        /// con le spese fatte nella decisione.
        /// </summary>
        void BeginAiView(int team)
        {
            var td = Teams[team];
            Committed(team, out float f, out float w, out float g);
            _aiViewTeam = team; _aiViewWood = _aiViewGold = 0f;
            _aiRealFood = td.Food; _aiRealWood = td.Wood; _aiRealGold = td.Gold;
            td.Food = _aiShownFood = Math.Max(0f, td.Food - f);
            td.Wood = _aiShownWood = Math.Max(0f, td.Wood - w);
            td.Gold = _aiShownGold = Math.Max(0f, td.Gold - g);
        }

        void EndAiView(int team)
        {
            if (_aiViewTeam != team) return;
            var td = Teams[team];
            td.Food = _aiRealFood + (td.Food - _aiShownFood);
            td.Wood = _aiRealWood + (td.Wood - _aiShownWood) + _aiViewWood;
            td.Gold = _aiRealGold + (td.Gold - _aiShownGold) + _aiViewGold;
            if (td.Food < 0f) td.Food = 0f;
            if (td.Wood < 0f) td.Wood = 0f;
            if (td.Gold < 0f) td.Gold = 0f;
            _aiViewTeam = -1;
        }

        /// <summary>
        /// Quota di avanzamento possibile per ogni risorsa quando la domanda supera le scorte: tutti i lavori della squadra rallentano
        /// insieme, in proporzione (come in Planetary Annihilation), invece di fermarne alcuni e servirne altri per intero.
        /// </summary>
        static float Share(float have, float demand) { return demand <= 1e-6f ? 1f : Math.Min(1f, Math.Max(0f, have) / demand); }

        /// <summary>Quota con cui avanza un lavoro che consuma le risorse indicate (1 = a piena velocità, 0 = fermo).</summary>
        static float WorkShare(float f, float w, float g, float sf, float sw, float sg)
        {
            float e = 1f;
            if (f > 0f) e = Math.Min(e, sf);
            if (w > 0f) e = Math.Min(e, sw);
            if (g > 0f) e = Math.Min(e, sg);
            return e;
        }

        /// <summary>Ultima quota di avanzamento dei cantieri e dell'addestramento, per squadra (1 = nessuna penuria): la mostra l'interfaccia.</summary>
        public float[] BuildShare = PerPlayer(1f), TrainShare = PerPlayer(1f);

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

        /// <summary>
        /// Mette in coda un lotto di unità singole di una classe (<paramref name="units"/>; ≤ 0 = quante le scorte ne pagano, fino a un reggimento pieno).
        /// Servono almeno <see cref="GameRules.MinGroup"/> unità pagabili (con <paramref name="payAsTrained"/> basta il lotto minimo: le unità si pagano quando inizia il loro addestramento); il lotto, finito l'addestramento, si raggruppa in un reggimento.
        /// </summary>
        public bool TryRecruit(int team, UnitClass cls, int units = 0, bool payAsTrained = false, bool ignoreBacklog = false)
        {
            var td = Teams[team];
            var st = td.Civ.Stats(cls);
            if (st.Tier > td.Tier) return false;
            GameRules.UnitCost(st, out float uf, out float uw, out float ug);
            float afford = float.MaxValue;
            if (uf > 0f) afford = Math.Min(afford, td.Food / uf);
            if (uw > 0f) afford = Math.Min(afford, td.Wood / uw);
            if (ug > 0f) afford = Math.Min(afford, td.Gold / ug);
            int n = units > 0 ? units : (int)Math.Min(GameRules.AiLotFor(st), Math.Floor(afford));
            if (n < GameRules.MinGroupFor(st) || (!payAsTrained && n > afford + 0.001f)) return false;
            if (!ignoreBacklog && RegimentBacklog(team) >= 8f) return false;
            // Non esistono reggimenti pronti: si addestrano unità singole, una alla volta, che poi si raggruppano
            // Va all'edificio meno carico: con più caserme l'addestramento è in parallelo
            SimBuilding best = null; int bestLoad = int.MaxValue;
            foreach (var b in Buildings)
            {
                if (b.Team != team || !IsUnitTrainer(b) || !GameRules.CanTrain(b.Kind, cls)) continue;
                int load = b.TrainQueue.Count + (b.Training >= 0 ? 1 : 0);
                if (load < bestLoad) { bestLoad = load; best = b; }
            }
            return best != null && TryTrain(team, best.Id, cls, n);
        }

        /// <summary>Reggimenti equivalenti ancora da addestrare (in coda o in corso) in tutti gli edifici della squadra.</summary>
        public float RegimentBacklog(int team)
        {
            float n = 0f;
            var civ = Teams[team].Civ;
            foreach (var b in Buildings)
            {
                if (b.Team != team || b.Destroyed) continue;
                foreach (var c in b.TrainQueue) n += 1f / GameRules.AiLotFor(civ.Stats(c));
                if (b.Training >= 0) n += 1f / GameRules.AiLotFor(civ.Stats((UnitClass)b.Training));
            }
            return n;
        }

        /// <summary>Unità di una classe già addestrate, in addestramento o in coda, in reggimenti equivalenti.</summary>
        public float ClassPipeline(int team, UnitClass cls)
        {
            float units = Teams[team].Pool[(int)cls];
            foreach (var b in Buildings)
            {
                if (b.Team != team || b.Destroyed) continue;
                foreach (var c in b.TrainQueue) if (c == cls) units++;
                if (b.Training == (int)cls) units++;
            }
            return units / GameRules.AiLotFor(Teams[team].Civ.Stats(cls));
        }

        /// <summary>Avvia il miglioramento di un estrattore al livello successivo (costo pagato subito). Richiede Municipio di tier pari al livello di arrivo.</summary>
        public bool TryUpgradeExtractor(int team, SimBuilding b)
        {
            if (b == null || b.Team != team || b.Destroyed || !b.Complete || b.UpgradeTo > 0) return false;
            bool wall = b.Kind == BuildingKind.Muro;
            if (b.Kind != BuildingKind.Segheria && b.Kind != BuildingKind.Miniera && !wall) return false;
            int to = b.Level + 1;
            if (to > (wall ? GameRules.MaxWallLevel : GameRules.MaxExtractorLevel)) return false;
            var td = Teams[team];
            if (td.Tier < to) return false;
            float wood, gold, seconds;
            if (!(wall ? GameRules.WallUpgrade(to, out wood, out gold, out seconds) : GameRules.ExtractorUpgrade(to, out wood, out gold, out seconds))) return false;
            if (td.Wood < wood || td.Gold < gold) return false;
            td.Wood -= wood; td.Gold -= gold; WoodSpent[team, SpentExtractorUpgrades] += wood;
            b.UpgradeTo = to;
            b.UpgradeLeft = b.UpgradeTotal = seconds;
            return true;
        }

        /// <summary>true se la squadra ha un edificio completo di questo tipo.</summary>
        /// <summary>Come HasBuilding, ma il Municipio vale anche come granaio.</summary>
        public bool HasTechBuilding(int team, BuildingKind kind)
        {
            if (kind == BuildingKind.Granaio && !Teams[team].Municipio.Destroyed) return true;
            return HasBuilding(team, kind);
        }

        public bool HasBuilding(int team, BuildingKind kind)
        {
            foreach (var b in Buildings)
                if (b.Team == team && b.Kind == kind && b.Complete && !b.Destroyed) return true;
            return false;
        }

        /// <summary>Livello delle torri della squadra (0–3) dalle tecnologie dell'Università.</summary>
        public int TowerLevel(int team)
        {
            var td = Teams[team];
            return td.Techs[GameRules.TechBastione] ? 3 : td.Techs[GameRules.TechTorreFortificata] ? 2 : td.Techs[GameRules.TechTorreGuardia] ? 1 : 0;
        }

        /// <summary>Punti vita massimi di un edificio: base, livello dell'estrattore, muratura/architettura, livello delle torri.</summary>
        public float BuildingMaxHpFor(SimBuilding b) { return BuildingMaxHpFor(b.Team, b.Kind, b.Level); }

        float BuildingMaxHpFor(int team, BuildingKind kind, int level)
        {
            var td = Teams[team];
            float hp = GameRules.BuildingMaxHp(kind) * (1f + 0.5f * (Math.Max(1, level) - 1));
            float mul = 1f;
            if (td.Techs[GameRules.TechMuratura]) mul += GameRules.MasonryHpBonus;
            if (td.Techs[GameRules.TechArchitettura]) mul += GameRules.MasonryHpBonus;
            if (kind == BuildingKind.Torre) mul += GameRules.TowerHpStep * TowerLevel(team);
            if (kind == BuildingKind.Muro && td.Techs[GameRules.TechMuraFortificate]) mul += GameRules.FortifiedWallHp;
            return hp * mul;
        }

        /// <summary>Avvia una tecnologia dell'Università (una alla volta, una volta sola). Richiede un'Università completa.</summary>
        public bool TryResearchTech(int team, int tech)
        {
            var td = Teams[team];
            if (tech < 0 || tech >= GameRules.TechCount || td.Techs[tech] || td.TechRunning[tech]) return false;
            var where = GameRules.TechBuilding(tech);
            if (!HasTechBuilding(team, where) || IsResearchingAt(team, where)) return false;
            var civ = GameRules.TechCiv(tech);
            if (civ != null && civ != td.Civ.Id) return false;
            if (td.Tier < GameRules.TechTier(tech)) return false;
            int req = GameRules.TechRequires(tech);
            if (req >= 0 && !td.Techs[req]) return false;
            GameRules.TechCost(tech, out float wood, out float gold, out float seconds);
            if (td.Wood < wood || td.Gold < gold) return false;
            td.Wood -= wood; td.Gold -= gold;
            td.TechRunning[tech] = true;
            td.TechLeft[tech] = seconds;
            return true;
        }

        /// <summary>Diagnostica: punti vita totali dei soldati vivi di un reggimento.</summary>
        public float RegimentHp(SimRegiment r)
        {
            float sum = 0f;
            for (int i = 0; i < _n; i++) if (_reg[i] == r && _hp[i] > 0f) sum += _hp[i];
            return sum;
        }

        /// <summary>Per i test: porta i soldati vivi di un reggimento a una frazione dei punti vita massimi.</summary>
        public void SetRegimentHpFraction(SimRegiment r, float frac)
        {
            for (int i = 0; i < _n; i++) if (_reg[i] == r && _hp[i] > 0f) _hp[i] = r.St.Health * frac;
        }

        /// <summary>
        /// Partita a squadre: un giocatore che perde il Municipio esce dal gioco e i suoi edifici, reggimenti e lavoratori scompaiono
        /// (gli edifici crollano nel passo seguente). Gli alleati continuano.
        /// </summary>
        void DisbandPlayer(int t)
        {
            foreach (var b in Buildings) if (b.Team == t && !b.Destroyed) b.Hp = 0f;
            for (int i = 0; i < _n; i++) if (_reg[i] != null && _reg[i].Team == t) _hp[i] = 0f;
            foreach (var r in Regiments) if (r.Team == t) r.Order = default;
            foreach (var w in Workers) if (w.Team == t && !w.Dead) w.Dead = true;
            Workers.RemoveAll(x => x.Dead);
            var td = Teams[t];
            td.Queue.Clear(); td.WorkerQueue = 0; td.HasRally = false;
            for (int c = 0; c < td.Pool.Length; c++) td.Pool[c] = 0;
        }

        void MedicineUpdate(float step)
        {
            bool anyMed = false;
            for (int t = 0; t < N; t++) anyMed |= Teams[t].Techs[GameRules.TechMedicina];
            if (!anyMed) return;
            bool any = false;
            float reach2 = GameRules.MedicineReach * GameRules.MedicineReach;
            foreach (var r in Regiments)
            {
                r.Healing = false;
                if (r.Alive <= 0 || !Teams[r.Team].Techs[GameRules.TechMedicina]) continue;
                if (r.Mode == RegimentMode.Combattimento || r.EnemyDistance < 40f) continue;
                foreach (var b in Buildings)
                {
                    if (b.Team != r.Team || b.Destroyed || !b.Complete) continue;
                    if (!GameRules.IsTrainingBuilding(b.Kind) && b.Kind != BuildingKind.Universita) continue;
                    float dx = b.Pos.X - r.Centroid.X, dy = b.Pos.Y - r.Centroid.Y;
                    if (dx * dx + dy * dy <= reach2) { r.Healing = true; any = true; break; }
                }
            }
            if (!any) return;
            for (int i = 0; i < _n; i++)
            {
                var r = _reg[i];
                if (!r.Healing || _hp[i] <= 0f) continue;
                float max = r.St.Health;
                if (_hp[i] < max) _hp[i] = Math.Min(max, _hp[i] + max * GameRules.MedicineRate * step);
            }
        }


        /// <summary>Popolazione della squadra: unità vive (anche nei blocchi in formazione) più quelle in addestramento.</summary>
        public int PopulationOf(int team)
        {
            int n = 0;
            foreach (var r in Regiments) if (r.Team == team && r.Alive > 0) n += r.Alive;
            foreach (var b in Buildings) if (b.Team == team && !b.Destroyed && b.Training >= 0) n++;
            return n;
        }

        /// <summary>true se un edificio di quel tipo sta già ricercando una tecnologia.</summary>
        public bool IsResearchingAt(int team, BuildingKind kind)
        {
            var td = Teams[team];
            for (int t = 0; t < GameRules.TechCount; t++) if (td.TechRunning[t] && GameRules.TechBuilding(t) == kind) return true;
            return false;
        }

        /// <summary>Moltiplicatore del tempo di addestramento di una classe per le tecnologie della squadra.</summary>
        public float TrainTimeMul(int team, UnitClass cls)
        {
            var td = Teams[team];
            switch (GameRules.ProducerOf(cls))
            {
                case BuildingKind.Caserma: return td.Techs[GameRules.TechSergenti] ? GameRules.FastTrainMul : 1f;
                case BuildingKind.TiroConArco: return td.Techs[GameRules.TechMaestriArco] ? GameRules.FastTrainMul : 1f;
                case BuildingKind.Scuderia: return td.Techs[GameRules.TechStallieri] ? GameRules.FastTrainMul : 1f;
                default: return 1f;
            }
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
            td.Food -= f; td.Wood -= w; td.Gold -= g; WoodSpent[team, SpentTier] += w;
            td.TierTimeLeft = td.TierTotalTime = seconds;
            return true;
        }

        // ───────────────────────── Economia (5 volte al secondo) ─────────────────────────

        readonly float[] _buildDemW = new float[SimSettings.MaxPlayers], _buildDemG = new float[SimSettings.MaxPlayers];
        readonly float[] _buildShareW = PerPlayer(1f), _buildShareG = PerPlayer(1f);

        /// <summary>Secondi di lavoro che i lavoratori al cantiere fanno in questo passo, a risorse piene.</summary>
        float NominalBuildStep(SimBuilding b, float step)
        {
            int workers = WorkersAt(b);
            if (workers == 0) return 0f;
            return (Teams[b.Team].Techs[GameRules.TechArgano] ? step * GameRules.CraneBuildMul : step) * BuildRate(workers);
        }

        void EconomyUpdate(float dt)
        {
            _economyAccum += dt;
            if (_economyAccum < EconomyTick) return;
            float step = _economyAccum;
            _economyAccum = 0f;
            // Prezzi del commercio: tornano verso il valore base
            foreach (var tp in Teams)
                for (int r = 0; r < 3; r++) tp.Price[r] += (1f - tp.Price[r]) * Math.Min(1f, GameRules.TradeRecover * step);

            // Domanda dei cantieri in questo passo, per squadra: se supera le scorte, tutti avanzano in proporzione
            for (int t = 0; t < N; t++) { _buildDemW[t] = 0f; _buildDemG[t] = 0f; }
            foreach (var b in Buildings)
            {
                if (b.Destroyed || b.Demolished || b.Complete || b.BuildTime <= 0f) continue;
                float ns = Math.Min(NominalBuildStep(b, step), b.BuildLeft);
                if (ns <= 0f) continue;
                _buildDemW[b.Team] += b.CostWood * ns / b.BuildTime;
                _buildDemG[b.Team] += b.CostGold * ns / b.BuildTime;
            }
            for (int t = 0; t < N; t++)
            {
                _buildShareW[t] = Share(Teams[t].Wood, _buildDemW[t]);
                _buildShareG[t] = Share(Teams[t].Gold, _buildDemG[t]);
                BuildShare[t] = Math.Min(_buildDemW[t] > 0f ? _buildShareW[t] : 1f, _buildDemG[t] > 0f ? _buildShareG[t] : 1f);
            }

            // Costruzione: avanza solo con lavoratori al cantiere (più lavoratori, più veloce); i punti vita crescono fino al massimo.
            // Gli edifici finiti ma danneggiati vengono riparati dai lavoratori che ci lavorano.
            foreach (var b in Buildings)
            {
                if (b.Destroyed || b.Demolished) continue;
                if (b.Complete)
                {
                    if (b.Hp >= b.MaxHp) continue;
                    int rn = WorkersAt(b);
                    if (rn > 0) b.Hp = Math.Min(b.MaxHp, b.Hp + rn * GameRules.WorkerRepairRate * b.MaxHp / Math.Max(10f, b.BuildTime) * step);
                    continue;
                }
                float bstep = NominalBuildStep(b, step);
                if (bstep <= 0f) continue;
                // Il costo si consuma con l'avanzamento; con poche risorse tutti i cantieri della squadra rallentano insieme
                float share = WorkShare(0f, b.CostWood, b.CostGold, 1f, _buildShareW[b.Team], _buildShareG[b.Team]);
                bstep = Math.Min(bstep * share, b.BuildLeft);
                if (bstep <= 0f) continue;
                if (b.BuildTime > 0f)
                {
                    var bt = Teams[b.Team];
                    float pw = b.CostWood * bstep / b.BuildTime, pg = b.CostGold * bstep / b.BuildTime;
                    bt.Wood = Math.Max(0f, bt.Wood - pw); bt.Gold = Math.Max(0f, bt.Gold - pg);
                    WoodSpent[b.Team, (int)b.Kind] += pw;
                }
                b.BuildLeft -= bstep;
                b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * (1f - GameRules.BuildingStartHpFraction) * bstep / b.BuildTime);
                if (b.BuildLeft <= 0f)
                {
                    b.BuildLeft = 0f;
                    b.Complete = true;
                    if (Settings.RecordEvents) Events.Add(ReplayEvent.BuildingCompleted(Time, b.Id, (byte)b.Team, (byte)b.Kind));
                }
            }

            // Medicina: i reggimenti fuori combattimento vicino a un edificio maggiore si curano
            MedicineUpdate(step);

            // Miglioramenti degli estrattori: avanzano se l'edificio è servito
            foreach (var b in Buildings)
            {
                if (b.Destroyed || b.UpgradeTo == 0) continue;
                if (!IsSupported(b)) continue;
                b.UpgradeLeft -= Teams[b.Team].Techs[GameRules.TechArgano] ? step * GameRules.CraneBuildMul : step;
                if (b.UpgradeLeft > 0f) continue;
                b.Level = b.UpgradeTo;
                b.UpgradeTo = 0;
                b.UpgradeLeft = 0f;
                float frac = b.Hp / b.MaxHp;
                b.MaxHp = BuildingMaxHpFor(b);
                b.Hp = b.MaxHp * frac;
                if (Settings.RecordEvents) Events.Add(ReplayEvent.ExtractorUpgraded(Time, b.Id, (byte)b.Team, (byte)b.Level));
            }

            // Ricerca dell'Università: avanza finché esiste un'Università completa
            for (int t = 0; t < N; t++)
            {
                var td = Teams[t];
                bool changed = false;
                for (int tech = 0; tech < GameRules.TechCount; tech++)
                {
                    if (!td.TechRunning[tech] || !HasTechBuilding(t, GameRules.TechBuilding(tech))) continue;
                    td.TechLeft[tech] -= step;
                    if (td.TechLeft[tech] > 0f) continue;
                    td.Techs[tech] = true;
                    td.TechRunning[tech] = false;
                    td.TechLeft[tech] = 0f;
                    changed = true;
                }
                if (!changed) continue;
                // Muratura, architettura e livelli delle torri cambiano i punti vita degli edifici esistenti (in proporzione)
                foreach (var b in Buildings)
                {
                    if (b.Team != t || b.Destroyed) continue;
                    float mx = BuildingMaxHpFor(b);
                    if (Math.Abs(mx - b.MaxHp) < 0.01f / GameRules.PointScale) continue;
                    b.Hp *= mx / b.MaxHp;
                    b.MaxHp = mx;
                }
            }

            // Ricerca del fabbro: avanza finché esiste un Fabbro completo
            for (int t = 0; t < N; t++)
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
                if (b.Destroyed || (b.Hp > 0f && !b.Demolished)) continue; // un cantiere demolito non deve rinascere con l'avanzamento
                b.Destroyed = true;
                removed = true;
                if (b.Deposit >= 0) DepositOwner[b.Deposit] = null;
                if (!b.Demolished && b.Team >= 0 && b.Team < N) _buildingsLost[b.Team]++;
                if (b.Kind == BuildingKind.Muro) { _walls[b.Team].Remove(b); WallsChanged(); }
                if (Settings.RecordEvents)
                    Events.Add(ReplayEvent.BuildingDestroyed(Time, b.Id, (byte)b.Team, (byte)b.Kind, (byte)(b.Demolished ? b.Team : PrimaryFoe(b.Team))));
            }
            if (removed) Buildings.RemoveAll(b => b.Destroyed);

            if (_wallsDirty)
            {
                _wallsDirty = false;
                // I muri di una squadra sono ostacoli per la navigazione dell'altra
                for (int t = 0; t < N; t++)
                {
                    var centers = new List<Vec2>();
                    foreach (var w in _foeWalls[t]) centers.Add(w.Pos);
                    NavFor[t].SetObstacles(centers, GameRules.MuroRadius);
                }
            }

            var spawnClass = new UnitClass[N];
            var spawn = new bool[N];
            for (int t = 0; t < N; t++)
            {
                var td = Teams[t];
                var civ = td.Civ;
                bool townAlive = !td.Municipio.Destroyed;
                float pf = 0f, pw = 0f, pg = 0f;
                if (townAlive) { pf += GameRules.TownFood; pw += GameRules.TownWood; pg += GameRules.TownGold; }
                AssignFarms(t);
                foreach (var b in Buildings)
                {
                    if (b.Team != t || !b.Complete) continue;
                    switch (b.Kind)
                    {
                        case BuildingKind.Fattoria: if (b.Granary != null) pf += GameRules.FarmFood * FarmMul(b) * (1f + (td.Techs[GameRules.TechRotazione] ? GameRules.FarmTechBonus : 0f) + (td.Techs[GameRules.TechAratro] ? GameRules.FarmTechBonus : 0f)); break;
                        case BuildingKind.Segheria: pw += GameRules.SawmillWood * GameRules.ExtractorYield(b.Level) * GatherMul(Math.Min(WorkersAt(b), GatherCapOf(b))); break;
                        case BuildingKind.Miniera: pg += GameRules.MineGold * GameRules.ExtractorYield(b.Level) * GatherMul(Math.Min(WorkersAt(b), GatherCapOf(b))); break;
                    }
                }
                pf *= civ.FoodProduction; pw *= civ.WoodProduction; pg *= civ.GoldProduction;
                if (td.Techs[GameRules.TechTesoroCorona]) pg *= GameRules.CrownGoldMul;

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
                    bool noArmy = soldiers == 0 && td.Queue.Count == 0 && !spawn[t] && PoolTotal(td) == 0 && !AnyTraining(t);
                    if (Settings.BattleMode && noArmy && Time > 5f) lost = true;
                    // Fuori dalla battaglia campale si perde solo con la distruzione del Municipio (dicembre 2026: prima si perdeva
                    // anche senza esercito e senza risorse per addestrarne uno).
                    if (lost) { td.Eliminated = true; td.EliminatedAt = Time; if (TeamGame) DisbandPlayer(t); }
                }
            }

            if (!Over)
            {
                // Vince il lato che resta con almeno un giocatore in gioco (nel 1 contro 1 il lato è la squadra)
                int aliveSides = 0, lastSide = -1;
                for (int side = 0; side < 2; side++)
                {
                    bool any = false;
                    for (int t = 0; t < N; t++) if (Teams[t].Side == side && !Teams[t].Eliminated) any = true;
                    if (any) { aliveSides++; lastSide = side; }
                }
                if (aliveSides <= 1)
                {
                    Over = true;
                    Winner = aliveSides == 1 ? lastSide : -1;
                    bool townDown = false;
                    for (int t = 0; t < N; t++) townDown |= Teams[t].Municipio.Destroyed;
                    EndReason = townDown ? (TeamGame ? "Municipi nemici distrutti" : "Municipio distrutto") : (Settings.BattleMode ? "esercito nemico annientato" : "nessun superstite");
                    if (Settings.RecordEvents) Events.Add(ReplayEvent.MatchEnded(Time, Winner < 0 ? ReplayFormat.NoTeam : (byte)Winner));
                }
            }

            // Nuovi reggimenti (a fine passo), davanti al Municipio verso il nemico
            for (int t = 0; t < N; t++)
            {
                if (!spawn[t]) continue;
                var td = Teams[t];
                var toEnemy = ToEnemy(t);
                var right = SideOf(t, toEnemy);
                float lateral = ((_nextRegimentId % 3) - 1) * 48f;
                SpawnRegiment(t, spawnClass[t], td.CapitalPos + toEnemy * 60f + right * lateral, toEnemy);
            }
        }

        static int PoolTotal(SimTeam td) { int n = 0; foreach (var p in td.Pool) n += p; return n; }

        bool AnyTraining(int team)
        {
            foreach (var b in Buildings)
                if (b.Team == team && !b.Destroyed && (b.Training >= 0 || b.TrainQueue.Count > 0 || b.AutoClass >= 0)) return true;
            return false;
        }

        /// <summary>Edificio che addestra: il Municipio o una Caserma completa.</summary>
        public static bool IsProducer(SimBuilding b) { return !b.Destroyed && b.Complete && GameRules.IsTrainingBuilding(b.Kind); }

        /// <summary>Edificio con una coda di unità: quelli militari e il Municipio (che oltre ai lavoratori addestra gli esploratori).</summary>
        public static bool IsUnitTrainer(SimBuilding b) { return IsProducer(b) || (!b.Destroyed && b.Complete && b.Kind == BuildingKind.Municipio); }

        /// <summary>La squadra ha un edificio completo che addestra questa classe?</summary>
        public bool HasProducer(int team, UnitClass cls)
        {
            foreach (var b in Buildings) if (b.Team == team && IsProducer(b) && GameRules.CanTrain(b.Kind, cls)) return true;
            return false;
        }

        /// <summary>Mette in coda <paramref name="n"/> unità singole di una classe in un edificio che addestra. Il costo si paga unità per unità, quando comincia l'addestramento.</summary>
        public bool TryTrain(int team, ushort building, UnitClass cls, int n)
        {
            var b = Buildings.Find(x => x.Id == building && x.Team == team);
            if (b == null || !IsUnitTrainer(b) || n <= 0 || !GameRules.CanTrain(b.Kind, cls)) return false;
            if (Teams[team].Civ.Stats(cls).Tier > Teams[team].Tier) return false;
            if (b.TrainQueue.Count + n > 2000) return false;
            for (int i = 0; i < n; i++) b.TrainQueue.Add(cls);
            return true;
        }

        /// <summary>
        /// Raggruppa unità addestrate in un reggimento (almeno <see cref="GameRules.MinGroup"/>, al massimo un reggimento pieno).
        /// <paramref name="count"/> ≤ 0 prende tutte quelle disponibili fino al massimo. Il reggimento compare davanti al Municipio.
        /// </summary>
        public SimRegiment TryGroup(int team, UnitClass cls, int count)
        {
            var td = Teams[team];
            var st = td.Civ.Stats(cls);
            int c = (int)cls;
            SyncForming(td, c);
            var f = td.Forming[c];
            int avail = f != null ? f.Alive : 0;
            int n = count <= 0 ? Math.Min(avail, st.RegimentSize) : Math.Min(count, st.RegimentSize);
            if (f == null || n < GameRules.MinGroupFor(st) || n > avail || td.Municipio.Destroyed) return null;
            if (n == avail)
            {
                f.Forming = false; td.Forming[c] = null; td.Pool[c] = 0;
                SendToRally(td, f);
                return f;
            }
            // Si stacca un gruppo di n soldati dal reggimento in formazione (gli ultimi arrivati)
            var grp = SpawnRegiment(team, cls, f.Anchor, f.Facing, n);
            _n -= n; // i soldati nuovi non servono: si spostano quelli in formazione
            int moved = 0;
            for (int k = _n - 1; k >= 0 && moved < n; k--)
                if (_reg[k] == f) { _reg[k] = grp; _slot[k] = moved++; }
            f.Alive -= n; f.FormationSize = f.Alive; f.MaxSoldiers = Math.Max(f.Alive, 1);
            f.AccValid = false; grp.AccValid = false; // conteggi già esatti: niente ricalcolo con gli accumulatori vecchi
            f.Columns = Formation.ColumnsFor(Math.Max(1, f.Alive), f.Archetype, f.Kind); f.Reform = true;
            td.Pool[c] = f.Alive;
            SendToRally(td, grp);
            return grp;
        }

        void SendToRally(SimTeam td, SimRegiment r)
        {
            if (td.HasRally) r.Order = new SimOrder { Active = true, Destination = td.Rally };
        }

        /// <summary>Quanto si riceve cedendo un lotto di <paramref name="from"/> per <paramref name="to"/> ai prezzi attuali.</summary>
        public float TradeQuote(int team, int from, int to)
        {
            var td = Teams[team];
            return GameRules.TradeLot * td.Price[from] / td.Price[to] * (1f - GameRules.TradeFee);
        }

        /// <summary>Commercio al Municipio: cede un lotto di una risorsa per un'altra (dal tier 2, Municipio in piedi).</summary>
        public bool TryTrade(int team, int from, int to)
        {
            var td = Teams[team];
            if (from == to || from < 0 || from > 2 || to < 0 || to > 2) return false;
            if (td.Tier < GameRules.TradeTier || td.Municipio == null || td.Municipio.Destroyed) return false;
            if (td.GetRes(from) < GameRules.TradeLot) return false;
            float get = TradeQuote(team, from, to);
            td.AddRes(from, -GameRules.TradeLot); td.AddRes(to, get);
            td.Traded[from] += GameRules.TradeLot;
            td.Price[from] = Math.Max(GameRules.TradeMinPrice, td.Price[from] * (1f - GameRules.TradeStep));
            td.Price[to] = Math.Min(GameRules.TradeMaxPrice, td.Price[to] * (1f + GameRules.TradeStep));
            return true;
        }

        /// <summary>Sposta nel reggimento dst le unità di src (stessa classe) finché dst non è pieno; restituisce quante.</summary>
        public int MergeRegiments(SimRegiment dst, SimRegiment src)
        {
            int n = Math.Min(Math.Max(0, dst.St.RegimentSize - dst.Alive), src.Alive);
            if (n <= 0) return 0;
            int moved = 0;
            for (int k = 0; k < _n && moved < n; k++)
                if (_reg[k] == src && _hp[k] > 0f) { _reg[k] = dst; _slot[k] = dst.FormationSize + moved; moved++; }
            dst.Alive += moved; dst.FormationSize += moved; dst.MaxSoldiers += moved;
            dst.Columns = Formation.ColumnsFor(Math.Max(1, dst.FormationSize), dst.Archetype, dst.Kind); dst.Reform = true;
            src.Alive -= moved; src.FormationSize = Math.Max(0, src.Alive); src.MaxSoldiers = Math.Max(1, src.Alive);
            src.Columns = Formation.ColumnsFor(Math.Max(1, src.Alive), src.Archetype, src.Kind); src.Reform = true;
            dst.AccValid = false; src.AccValid = false; // conteggi già esatti fino al prossimo passo
            return moved;
        }

        /// <summary>Ci sono unità di questa classe in coda o in addestramento in qualche edificio della squadra?</summary>
        bool ClassInTraining(int team, int c)
        {
            foreach (var b in Buildings)
            {
                if (b.Team != team || b.Destroyed) continue;
                if (b.Training == c) return true;
                foreach (var q in b.TrainQueue) if ((int)q == c) return true;
            }
            return false;
        }

        void SyncForming(SimTeam td, int c)
        {
            var f = td.Forming[c];
            if (f != null && (f.Destroyed || f.Alive <= 0 || !f.Forming)) { td.Forming[c] = null; f = null; }
            td.Pool[c] = f != null ? f.Alive : 0;
        }

        Vec2 FormingPoint(int team, int c)
        {
            var td = Teams[team];
            var toEnemy = ToEnemy(team);
            var right = SideOf(team, toEnemy);
            return td.CapitalPos + toEnemy * (55f + (c / 4) * 45f) + right * (((c % 4) - 1.5f) * 70f);
        }

        /// <summary>
        /// Una unità appena addestrata compare accanto all'edificio come unità a sé (reggimento di un soldato), subito selezionabile,
        /// e va al punto di raduno se c'è. Si possono unire in blocchi col comando Unisci.
        /// </summary>
        void AddRecruit(int team, UnitClass cls, Vec2 from, float radius = 6f, SimBuilding src = null)
        {
            var td = Teams[team];
            var toEnemy = ToEnemy(team);
            var right = SideOf(team, toEnemy);
            // Uscita davanti all'edificio, sparse a ventaglio perché non si sovrappongano
            int k = (int)(_nextRegimentId % 9);
            var pos = from + toEnemy * (radius + 4f + (k / 3) * 2.5f) + right * ((k % 3 - 1) * 3f);
            if (Map.IsBlockedAt(pos.X, pos.Y)) pos = from + toEnemy * (radius + 2f);
            var reg = SpawnRegiment(team, cls, pos, toEnemy, 1);
            _px[_n - 1] = from.X + toEnemy.X * radius; _py[_n - 1] = from.Y + toEnemy.Y * radius;
            // Il raduno dell'edificio da cui esce; senza, quello generale della squadra (solo comandi vecchi o IA)
            if (src != null && src.HasRally) reg.Order = new SimOrder { Active = true, Destination = src.Rally };
            else SendToRally(td, reg);
        }

        /// <summary>Addestramento delle unità singole in ogni edificio che addestra, autoproduzione e raggruppamento automatico.</summary>
        void TrainingUpdate(float dt)
        {
            for (int t = 0; t < N; t++)
            {
                var td = Teams[t];
                if (td.Eliminated) continue;
                for (int c = 0; c < UnitClasses.Count; c++) SyncForming(td, c);
                // Avvio: ogni edificio libero prende la prossima unità dalla coda, altrimenti dall'autoproduzione (in ordine di sequenza).
                // Non si paga nulla all'avvio: il costo si consuma mentre l'unità si addestra.
                foreach (var b in Buildings)
                {
                    if (b.Team != t || !IsUnitTrainer(b) || b.Training >= 0) continue;
                    StartNextTraining(t, td, b);
                }
                // Domanda di questo passo e quota possibile per risorsa (oltre la riserva che l'IA tiene per l'evoluzione)
                float df = 0f, dw = 0f, dg = 0f;
                foreach (var b in Buildings)
                {
                    if (b.Team != t || !IsUnitTrainer(b) || b.Training < 0 || b.TrainTotal <= 0f) continue;
                    GameRules.UnitCost(td.Civ.Stats((UnitClass)b.Training), out float f, out float w, out float g);
                    float k = Math.Min(dt, b.TrainLeft) / b.TrainTotal;
                    df += f * k; dw += w * k; dg += g * k;
                }
                float sf = Share(td.Food - td.ReserveFood, df), sw = Share(td.Wood - td.ReserveWood, dw), sg = Share(td.Gold - td.ReserveGold, dg);
                TrainShare[t] = Math.Min(df > 0f ? sf : 1f, Math.Min(dw > 0f ? sw : 1f, dg > 0f ? sg : 1f));
                foreach (var b in Buildings)
                {
                    if (b.Team != t || !IsUnitTrainer(b) || b.Training < 0) continue;
                    // Più unità nello stesso passo se il tempo per unità è inferiore al passo (il tempo residuo si riporta)
                    float rem = dt;
                    for (int guard = 0; guard < 40 && b.Training >= 0 && rem > 1e-6f; guard++)
                    {
                        var cls = (UnitClass)b.Training;
                        GameRules.UnitCost(td.Civ.Stats(cls), out float f, out float w, out float g);
                        float share = WorkShare(f, w, g, sf, sw, sg);
                        if (share <= 0f) break;
                        float adv = Math.Min(rem * share, b.TrainLeft);
                        if (b.TrainTotal > 0f && adv > 0f)
                        {
                            float k = adv / b.TrainTotal;
                            td.Food = Math.Max(0f, td.Food - f * k); td.Wood = Math.Max(0f, td.Wood - w * k); td.Gold = Math.Max(0f, td.Gold - g * k);
                            WoodSpent[t, SpentUnits] += w * k;
                        }
                        b.TrainLeft -= adv;
                        rem -= adv / share;
                        if (b.TrainLeft > 1e-5f) break;
                        AddRecruit(t, cls, b.Pos, b.Radius, b); b.Training = -1; b.TrainLeft = 0f; b.TrainTotal = 0f;
                        // La prossima parte subito, nello stesso passo
                        StartNextTraining(t, td, b);
                    }
                }
                // Raggruppamento automatico: le unità radunate diventano un reggimento quando sono almeno MinGroup
                // e il lotto di quella classe è finito (nessuna in coda o in addestramento), oppure a reggimento pieno
                if (td.AutoGroup)
                {
                    for (int c = 0; c < UnitClasses.Count; c++)
                        if (td.Pool[c] >= GameRules.MinGroupFor(td.Civ.Stats((UnitClass)c)) && (td.Pool[c] >= td.Civ.Stats((UnitClass)c).RegimentSize || !ClassInTraining(t, c)))
                            TryGroup(t, (UnitClass)c, 0);
                }
            }
        }

        /// <summary>Avvia la prossima unità dell'edificio: prima la coda, poi la sequenza dell'autoproduzione. false se non c'è nulla da fare.</summary>
        bool StartNextTraining(int t, SimTeam td, SimBuilding b)
        {
            bool fromQueue = b.TrainQueue.Count > 0;
            int next = fromQueue ? (int)b.TrainQueue[0] : b.AutoClass;
            if (next < 0) return false;
            var st = td.Civ.Stats((UnitClass)next);
            if (st.Tier > td.Tier) return false;
            if (fromQueue) b.TrainQueue.RemoveAt(0);
            else b.AutoIndex = (b.AutoIndex + 1) % b.AutoPattern.Count;
            b.Training = next;
            b.TrainLeft = b.TrainTotal = GameRules.UnitTrainTime(st) * TrainTimeMul(t, (UnitClass)next);
            return true;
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
