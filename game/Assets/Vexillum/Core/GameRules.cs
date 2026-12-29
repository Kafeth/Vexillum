namespace Vexillum.Core
{
    /// <summary>Tipo di edificio. Il valore numerico è usato nel formato replay: non cambiarlo.</summary>
    public enum BuildingKind : byte
    {
        // I valori sono usati nel formato replay: non cambiarli, solo aggiungere in coda.
        /// <summary>Edificio principale: uno per squadra, si evolve di tier. Se cade, la squadra perde.</summary>
        Municipio = 0,
        /// <summary>Produce cibo, costruibile quasi ovunque.</summary>
        Fattoria = 1,
        /// <summary>Estrattore di legno, solo su un giacimento di legno.</summary>
        Segheria = 2,
        /// <summary>Estrattore d'oro, solo su un giacimento d'oro.</summary>
        Miniera = 3,
        /// <summary>Torre di guardia: tira frecce sui nemici a portata.</summary>
        Torre = 4,
        /// <summary>Torre con mangano: pietre ad area a lungo raggio.</summary>
        /// <summary>Fortezza: molti punti vita, tiro forte, rende servito il cantiere nel suo raggio.</summary>
        Castello = 5,
        /// <summary>Segmento di muro: i nemici non lo attraversano, i propri soldati sì (cancello).</summary>
        Muro = 6,
        /// <summary>Fabbro: sblocca i potenziamenti di attacco e armatura.</summary>
        Fabbro = 7,
        /// <summary>Caserma: centro di addestramento di unità singole, con coda e autoproduzione proprie.</summary>
        Caserma = 8,
        /// <summary>Granaio: solo le fattorie entro il suo raggio (fino a un massimo) producono cibo; il Municipio conta come granaio.</summary>
        Granaio = 9,
        /// <summary>Tiro con l'arco: addestra arcieri e balestrieri.</summary>
        TiroConArco = 10,
        /// <summary>Scuderia: addestra la cavalleria (leggera, pesante, arcieri a cavallo).</summary>
        Scuderia = 11,
        /// <summary>Laboratorio d'assedio: addestra arieti, mangani e baliste.</summary>
        LaboratorioAssedio = 12,
        /// <summary>Università: ricerca le tecnologie maggiori (vedi <see cref="GameRules.TechName"/>).</summary>
        Universita = 13,
    }

    /// <summary>Tipo di giacimento sulla mappa (infinito: conta chi ci costruisce sopra e lo tiene).</summary>
    public enum DepositKind : byte
    {
        Legno = 0,
        Oro = 1,
    }

    /// <summary>Costanti di gioco del prototipo (GDD sezioni 4–6). Da bilanciare.</summary>
    public static class GameRules
    {
        // ───────── Economia: tre risorse ─────────
        // Il cibo viene dalle fattorie (costruibili liberamente), legno e oro dai giacimenti fissi della mappa
        // tramite estrattori da costruire e difendere.
        public const float StartFood = 600f;
        public const float StartWood = 400f;
        public const float StartGold = 300f;

        // Produzione di base del Municipio (al secondo)
        public const float TownFood = 1.5f, TownWood = 0.8f, TownGold = 0.6f;
        /// <summary>Moltiplicatore del consumo di cibo dei soldati: l'esercito pesa di più sull'economia e si autolimita.</summary>
        public const float UpkeepScale = 3f;

        // ───────── Edifici ─────────
        public const float MunicipioHp = 10000f / PointScale, FattoriaHp = 800f / PointScale, SegheriaHp = 1500f / PointScale, MineHp = 1500f / PointScale;
        public const float MunicipioRadius = 14f, BuildingRadius = 5f;
        public const float FarmCostWood = 60f, FarmBuildTime = 30f, FarmFood = 1.0f;
        /// <summary>
        /// Commercio al Municipio (dal tier 2): si cede un lotto di 100 di una risorsa per un'altra, al rapporto dei prezzi meno il 30%
        /// di commissione. Ogni scambio abbassa del 3% il prezzo della risorsa ceduta e alza del 3% quello della comprata; i prezzi
        /// tornano verso 1 dello 0,5% al secondo. Serve a spendere la risorsa che si accumula quando il collo di bottiglia è un'altra.
        /// </summary>
        public const int TradeTier = 2;
        public const float TradeLot = 100f, TradeFee = 0.30f, TradeStep = 0.03f, TradeRecover = 0.005f, TradeMinPrice = 0.3f, TradeMaxPrice = 3f;
        public const float SawmillCostWood = 80f, SawmillBuildTime = 20f, SawmillWood = 0.45f;
        public const float MineCostWood = 100f, MineBuildTime = 20f, MineGold = 0.35f;
        /// <summary>Fattorie massime per squadra (freno di sicurezza: nel gioco il vero freno è il costo e il rischio).</summary>
        public const int MaxFarms = 32;
        /// <summary>Granai: una fattoria produce cibo solo se è entro <see cref="GranaryReach"/> da un granaio completo (il Municipio conta come granaio) che ne serve al massimo <see cref="GranaryCapacity"/>.</summary>
        public const float GranaryReach = 55f;
        public const int GranaryCapacity = 8, MaxGranaries = 5;
        /// <summary>Fattoria senza un lavoratore assegnato: rende questa frazione (con il lavoratore il 100%).</summary>
        public const float FarmIdleMul = 0.5f;
        /// <summary>
        /// Posti fattoria: griglia 3×3 attorno a un granaio (o al Municipio), che sta al centro; 8 posti. Il passo della griglia
        /// lascia una fattoria libera dall'altra e dal granaio.
        /// </summary>
        public static float FarmSlotPitch(BuildingKind host) { return System.Math.Max(2f * BuildingRadiusOf(BuildingKind.Fattoria) + 6f, BuildingRadiusOf(host) + BuildingRadiusOf(BuildingKind.Fattoria) + 3f); }
        public const float GranaryHp = 2500f / PointScale, GranaryRadius = 7f;
        /// <summary>Distanza minima tra i centri di due edifici (m).</summary>
        public const float BuildingSpacing = 11f;
        /// <summary>Per costruire un edificio e portarlo avanti serve un reggimento amico entro questo raggio (m), con almeno <see cref="BuilderMinSoldiers"/> soldati.</summary>
        public const float BuilderRadius = 45f;
        public const int BuilderMinSoldiers = 2;
        // ───────── Lavoratori ─────────
        /// <summary>
        /// Lavoratori: si addestrano al Municipio e sono gli unici che costruiscono. Un cantiere avanza solo se almeno un lavoratore
        /// ci sta lavorando; ogni lavoratore in più aggiunge <see cref="WorkerExtraRate"/> della velocità di uno solo.
        /// </summary>
        public const float WorkerCostFood = 50f, WorkerTrainTime = 12f, WorkerHp = 60f / PointScale, WorkerSpeed = 5f, WorkerVision = 30f;
        public const int StartWorkers = 3, MaxWorkerQueue = 20;
        /// <summary>Voci massime nella sequenza dell'autoproduzione di un edificio.</summary>
        public const int MaxAutoPattern = 12;

        // ───────── Visione (dicembre 2026) ─────────
        // Raggi bassi per soldati ed edifici, alti per esploratori e torri. L'altezza conta: chi sta in alto vede più lontano
        // (fino a +60% con 30 m di dislivello), chi sta sotto non vede su un'altura (a 10 m di dislivello la vista è già nulla,
        // salvo il contatto ravvicinato), e il terreno copre la linea di vista. Esploratori, torri e castelli vedono sopra le alture.
        public const float VisionInfantry = 55f, VisionRanged = 62f, VisionCavalry = 70f, VisionSiege = 40f, VisionScout = 170f;
        public const float VisionBuilding = 35f, VisionMunicipio = 85f, VisionCastello = 140f, VisionTorre = 190f;
        /// <summary>Guadagno di raggio guardando in basso: +60% a <see cref="VisionUpRef"/> m di dislivello.</summary>
        public const float VisionUpGain = 0.6f, VisionUpRef = 30f;
        /// <summary>Dislivello (m) a cui, guardando in alto, un soldato o un edificio non vede più nulla oltre il contatto.</summary>
        public const float VisionUphillBlind = 10f;
        /// <summary>Distanza (m) a cui si vede sempre, anche senza linea di vista (mischia, chi ti sta addosso).</summary>
        public const float VisionContact = 16f;
        /// <summary>Lato (m) delle celle della griglia di visione.</summary>
        public const float VisionCell = 8f;
        /// <summary>Ogni quanto (s di partita) si ricalcola la visione.</summary>
        public const float VisionTick = 0.5f;
        /// <summary>Gittata in più per metro di dislivello sul bersaglio (tiratori e assedio in alto), fino a 25 m.</summary>
        public const float HeightRangeGain = 0.012f;
        /// <summary>Non c'è più un limite ai lavoratori (dicembre 2026): resta solo per i testi, come valore molto alto.</summary>
        public const int MaxWorkers = 9999;
        /// <summary>Lavoratori al massimo su un giacimento (segheria o miniera, dicembre 2026: prima nessun limite); negli edifici avanzati (livello 2 e oltre) il doppio.</summary>
        public const int GatherCap = 5, GatherCapAdvanced = 10;
        /// <summary>Limite di lavoratori su un giacimento al livello indicato.</summary>
        public static int GatherCapFor(int level) { return level >= 2 ? GatherCapAdvanced : GatherCap; }
        /// <summary>Lavoratori ai giacimenti: il primo aggiunge il 50% della resa di base, ogni altro l'80% del precedente (tetto teorico ×3,5).</summary>
        public const float GatherFirst = 0.5f, GatherDecay = 0.8f;
        public const float WorkerExtraRate = 0.6f;
        /// <summary>Distanza dal bordo dell'edificio entro cui un lavoratore lavora al cantiere (m).</summary>
        public const float WorkerReach = 3f;
        /// <summary>Un lavoratore libero cerca da solo un cantiere proprio non finito entro questo raggio (m); per l'IA il raggio è illimitato.</summary>
        public const float WorkerAutoSeek = 70f;
        /// <summary>Un reggimento nemico entro questo raggio (m) ferisce il lavoratore di <see cref="WorkerDamagePerSecond"/> punti al secondo.</summary>
        public const float WorkerDangerRadius = 14f, WorkerDamagePerSecond = 30f / PointScale;
        /// <summary>
        /// Un reggimento in marcia (ordine di movimento, nessun nemico a contatto) non fa danni: né ai lavoratori che incrocia né ai soldati
        /// o agli edifici. Fino a dicembre 2026 una sola unità veloce uccideva un lavoratore in 4 s semplicemente passandogli accanto.
        /// Per colpire bisogna fermarsi o ricevere un ordine d'attacco.
        /// </summary>
        public const float WorkerDangerMovingMul = 0f;
        /// <summary>Riparazione: punti vita al secondo per lavoratore, in frazione dei punti vita massimi divisi per il tempo di costruzione.</summary>
        public const float WorkerRepairRate = 0.5f;

        /// <summary>Le fattorie vicino al proprio Municipio completato (m) non richiedono presenza di truppe.</summary>
        public const float FarmSafeRadius = 110f;
        /// <summary>Un edificio in costruzione parte da questa frazione dei punti vita e cresce fino al massimo.</summary>
        public const float BuildingStartHpFraction = 0.35f;
        /// <summary>Le armi in mischia fanno questa frazione del danno contro gli edifici, le frecce molto meno.</summary>
        public const float BuildingMeleeFactor = 0.5f, BuildingArrowFactor = 0.15f;
        /// <summary>
        /// Le unità che non sono armi d'assedio fanno solo questa frazione del danno contro gli edifici (mischia e frecce): un Municipio
        /// non cade a forza di fanteria, serve l'assedio (ariete ×8, mangano ×5). Fino a dicembre 2026 un reggimento di fanteria pesante
        /// (2000 danni/s di mischia, ×0,5 contro gli edifici) faceva più di un ariete (120 × 0,5 × 8 = 480).
        /// </summary>
        public const float NonSiegeBuildingMul = 0.04f;
        /// <summary>
        /// Contro gli edifici non fortificati (fattorie, segherie, miniere, granai, caserme e altri) le unità normali fanno questa frazione:
        /// l'incursione nelle retrovie ha senso (10 fanti abbattono una segheria in circa un minuto), mentre Municipio, torri, mura e castello
        /// restano a <see cref="NonSiegeBuildingMul"/> e chiedono l'assedio.
        /// </summary>
        public const float NonSiegeSoftBuildingMul = 0.5f;

        /// <summary>Municipio, torri, mura e castello: quasi immuni alle unità normali, servono le armi d'assedio.</summary>
        public static bool IsFortified(BuildingKind k) { return k == BuildingKind.Municipio || k == BuildingKind.Torre || k == BuildingKind.Muro || k == BuildingKind.Castello; }

        /// <summary>Frazione del danno che un'unità fa a un edificio: 1 per l'assedio, poi secondo che l'edificio sia fortificato o no.</summary>
        public static float BuildingDamageMul(bool siege, BuildingKind k) { return siege ? 1f : IsFortified(k) ? NonSiegeBuildingMul : NonSiegeSoftBuildingMul; }
        /// <summary>Distanza dal bordo di un edificio oltre la quale un reggimento non lo attacca da solo (m).</summary>
        public const float BuildingEngageDistance = 25f;

        // ───────── Terreno ─────────
        /// <summary>Altezza (m) da cui un punto è montagna impraticabile.</summary>
        public const float MountainHeight = 45f;
        /// <summary>Acqua: lo specchio è a −0,3 m; sotto questa quota (m) l'acqua è profonda e non si attraversa (più in alto è un guado).</summary>
        public const float WaterLevel = -0.3f, DeepWater = -1.2f;
        /// <summary>Pendenza (dislivello su distanza) da cui il terreno è impraticabile.</summary>
        public const float CliffGrade = 0.75f;
        /// <summary>Vantaggio d'altura: ±15% di danno ogni 10 m di dislivello, fino a ±15%.</summary>
        public const float HeightAdvantagePer10m = 0.15f;
        public const float HeightAdvantageMax = 0.15f;

        // ───────── Municipio e tier ─────────
        public const int StartTier = 1;
        public const int MaxTier = 4;

        // ───────── Combattimento ─────────
        public const float EngageDistance = 45f;
        /// <summary>
        /// Scala delle unità (dicembre 2026): i valori di progetto delle civiltà sono per uomo; ogni unità simulata ne vale
        /// <see cref="SoldierScale"/>, con vita, danno e mantenimento moltiplicati e reggimenti divisi (costo e tempo per unità
        /// crescono di conseguenza, quindi escono meno unità). Le spaziature crescono di √16 = 4, così un reggimento occupa la
        /// stessa area e le armi ad area colpiscono la stessa quota di reggimento. Nessun tetto di popolazione: l'esercito è
        /// limitato dal reddito e dal mantenimento in cibo.
        /// </summary>
        public const int SoldierScale = 16;
        /// <summary>
        /// Numeri piccoli (dicembre 2026): punti vita e danni sono espressi per uomo, non per unità da <see cref="SoldierScale"/> uomini
        /// (fante 100 PV e 12 di danno, non 1.600 e 192). Tutti i valori di combattimento, edifici compresi, sono divisi per questo
        /// fattore, potenza di due, quindi la simulazione resta identica bit per bit: cambia solo la scala di ciò che si legge.
        /// </summary>
        public const float PointScale = 16f;
        /// <summary>Danno di un dardo di torre o castello: 12 per uomo diviso <see cref="PointScale"/> (0,75).</summary>
        public const float TowerDartDamage = 12f / PointScale;
        public const float SpacingScale = 4f;
        public const float SoldierSpacing = 1.4f * SpacingScale;
        public const float CavalrySpacing = 2.6f * SpacingScale;

        // ───────── Replay ─────────
        public const float ReplaySampleInterval = 0.5f;
        public const float ReplaySegmentSeconds = 10f;

        /// <summary>
        /// Tier del municipio che sblocca una classe. Uguale per tutte le civiltà:
        /// 1 fanteria leggera e arcieri, 2 fanteria pesante, picchieri, balestrieri, cavalleria leggera e arieti, 3 cavalleria pesante, arcieri a cavallo, mangani e baliste, 4 unità speciale.
        /// </summary>
        public static int TierOf(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaLeggera:
                case UnitClass.Esploratore:
                case UnitClass.Arcieri: return 1;
                case UnitClass.FanteriaPesante:
                case UnitClass.Picchieri:
                case UnitClass.Balestrieri:
                case UnitClass.CavalleriaLeggera:
                case UnitClass.Ariete: return 2;
                case UnitClass.CavalleriaPesante:
                case UnitClass.ArcieriACavallo:
                case UnitClass.Mangano:
                case UnitClass.Balista: return 3;
                default: return 4;
            }
        }

        /// <summary>Costo e durata dell'evoluzione del municipio al tier indicato (2–4). Uguali per tutte le civiltà.</summary>
        public static bool TierUpgrade(int toTier, out float food, out float wood, out float gold, out float seconds)
        {
            switch (toTier)
            {
                case 2: food = 300f; wood = 250f; gold = 100f; seconds = 45f; return true;
                case 3: food = 600f; wood = 400f; gold = 300f; seconds = 75f; return true;
                case 4: food = 900f; wood = 600f; gold = 600f; seconds = 105f; return true;
                default: food = wood = gold = seconds = 0f; return false;
            }
        }

        // ───── Formazioni (GDD 6.5) ─────
        /// <summary>Colonna di marcia: velocità fuori dal combattimento e danno subito.</summary>
        public const float ColumnSpeedMul = 1.25f, ColumnDamageTakenMul = 1.3f;
        /// <summary>Quadrato: velocità, danno subito in mischia dalla cavalleria e dai tiri.</summary>
        public const float SquareSpeedMul = 0.6f, SquareCavalryTakenMul = 0.5f, SquareMissileTakenMul = 1.25f;
        /// <summary>Cuneo: moltiplicatore del bonus di carica e danno subito in mischia.</summary>
        public const float WedgeChargeMul = 1.4f, WedgeMeleeTakenMul = 1.15f;
        /// <summary>Ordine sparso: spaziatura (le frecce colpiscono chi trovano, quindi colpiscono meno) e danno subito in mischia.</summary>
        public const float LooseSpacingMul = 1.6f, LooseMeleeTakenMul = 1.3f;

        // ── Formazioni usate dall'IA (Media e Difficile; vedi SimMatch.Formations.cs). Distanze in metri dal reggimento al nemico avvistato ──
        /// <summary>Colonna di marcia: si assume se nessun nemico avvistato è entro <see cref="AiColumnEnemyOut"/> e la meta è oltre <see cref="AiColumnMinTravel"/>; si torna in linea quando un nemico entra in <see cref="AiColumnEnemyIn"/>.</summary>
        /// <summary>Interruttori di taratura (dicembre 2026): colonna e quadrato dell'IA sono spenti perché nelle misure A/B facevano calare le partite decise (Valle del Falco, Difficile contro Media, 6.000 s: 14 decise senza formazioni, 4 con tutte, 8 senza colonna, 10 anche senza quadrato). Restano disponibili al giocatore.</summary>
        public const bool AiUseColumn = false, AiUseSquare = false;
        public const float AiColumnMinTravel = 80f, AiColumnEnemyOut = 220f, AiColumnEnemyIn = 160f;
        /// <summary>Quadrato: fanteria e picchieri con cavalleria nemica avvistata entro questa distanza; si scioglie oltre <see cref="AiSquareCavalryOut"/>.</summary>
        public const float AiSquareCavalryIn = 110f, AiSquareCavalryOut = 170f;
        /// <summary>Ordine sparso: tiratori con tiratori nemici entro <see cref="AiLooseRangedIn"/> e nessuna mischia nemica entro <see cref="AiLooseMeleeClear"/>.</summary>
        public const float AiLooseRangedIn = 120f, AiLooseMeleeClear = 60f;
        /// <summary>Cuneo: cavalleria pesante con un bersaglio d'ordine a meno di <see cref="AiWedgeNear"/> m; in combattimento torna in linea.</summary>
        public const float AiWedgeNear = 120f;
        /// <summary>Secondi minimi tra due cambi di formazione dello stesso reggimento (isteresi).</summary>
        public const float AiFormationDwell = 8f;

        public static string FormationName(FormationKind k)
        {
            switch (k)
            {
                case FormationKind.Colonna: return "Colonna";
                case FormationKind.Quadrato: return "Quadrato";
                case FormationKind.Cuneo: return "Cuneo";
                case FormationKind.Sparso: return "Ordine sparso";
                default: return "Linea";
            }
        }

        /// <summary>La formazione è permessa a questa classe? (archetipo = comportamento della classe, vedi <see cref="UnitStats.Archetype"/>).</summary>
        public static bool FormationAllowed(UnitClass cls, UnitClass archetype, FormationKind k)
        {
            if (k == FormationKind.Linea) return true;
            if (IsSiegeClass(cls)) return false;
            switch (k)
            {
                case FormationKind.Colonna: return true;
                case FormationKind.Quadrato: return archetype == UnitClass.FanteriaPesante || archetype == UnitClass.Picchieri;
                case FormationKind.Cuneo: return archetype == UnitClass.CavalleriaPesante;
                case FormationKind.Sparso: return archetype == UnitClass.Arcieri;
                default: return false;
            }
        }

        public static string TierName(int tier)
        {
            switch (tier)
            {
                case 1: return "Borgo";
                case 2: return "Castello";
                case 3: return "Città murata";
                default: return "Capitale";
            }
        }

        // ── Miglioramenti degli estrattori (livelli 2 e 3, in stile Planetary Annihilation) ──
        public const int MaxExtractorLevel = 3;

        /// <summary>Moltiplicatore di resa di un segheria o miniera al livello indicato (1–3).</summary>
        public static float ExtractorYield(int level)
        {
            return level >= 3 ? 4.0f : level == 2 ? 2.2f : 1f;
        }

        /// <summary>Costo (legno, oro) e durata del miglioramento al livello indicato (2–3). Richiede un Municipio di tier almeno pari al livello.</summary>
        public static bool ExtractorUpgrade(int toLevel, out float wood, out float gold, out float seconds)
        {
            switch (toLevel)
            {
                case 2: wood = 200f; gold = 120f; seconds = 30f; return true;
                case 3: wood = 500f; gold = 400f; seconds = 60f; return true;
                default: wood = gold = seconds = 0f; return false;
            }
        }

        // ── Mura: livelli dei segmenti (palizzata → muro di pietra → mura merlate) ──
        public const int MaxWallLevel = 3;
        /// <summary>Le armi non d'assedio fanno ai muri solo questa frazione del danno (spade e frecce scalfiscono appena la pietra).</summary>
        public const float WallNonSiegeDamageMul = 0.4f;
        /// <summary>Mura merlate (livello 3): arcieri sui camminamenti. Portata (m), frecce per raffica, danno per freccia, secondi tra raffiche.</summary>
        public const float WallArcherRange = 45f, WallArcherDamage = 12f / PointScale, WallArcherInterval = 2f;
        public const int WallArcherShots = 1;

        public static string WallLevelName(int level)
        {
            return level >= 3 ? "mura merlate" : level == 2 ? "muro di pietra" : "palizzata";
        }

        /// <summary>Costo (legno, oro) e durata del miglioramento di un segmento di muro al livello indicato (2–3); richiede il tier pari al livello.</summary>
        public static bool WallUpgrade(int toLevel, out float wood, out float gold, out float seconds)
        {
            switch (toLevel)
            {
                case 2: wood = 25f; gold = 15f; seconds = 10f; return true;
                case 3: wood = 40f; gold = 35f; seconds = 15f; return true;
                default: wood = gold = seconds = 0f; return false;
            }
        }

        // ── Fabbro: potenziamenti di squadra ──
        public const int UpgradeLines = 5;
        public const int MaxUpgradeLevel = 3;
        /// <summary>0 danno in mischia, 1 danno a distanza, 2 armatura fanteria, 3 armatura cavalleria, 4 armatura tiratori.</summary>
        public static string UpgradeName(int line)
        {
            switch (line)
            {
                case 0: return "Armi da mischia";
                case 1: return "Armi da tiro";
                case 2: return "Armatura della fanteria";
                case 3: return "Armatura della cavalleria";
                default: return "Armatura dei tiratori";
            }
        }
        /// <summary>Costo (legno, oro) e durata del livello indicato (1–3). Il livello L richiede un Municipio di tier L+1 e un Fabbro completo.</summary>
        public static bool UpgradeCost(int level, out float wood, out float gold, out float seconds)
        {
            switch (level)
            {
                case 1: wood = 100f; gold = 100f; seconds = 40f; return true;
                case 2: wood = 250f; gold = 250f; seconds = 70f; return true;
                case 3: wood = 500f; gold = 500f; seconds = 100f; return true;
                default: wood = gold = seconds = 0f; return false;
            }
        }
        public const float UpgradeAttackStep = 0.10f, UpgradeArmorStep = 0.05f, MaxArmor = 0.8f;
        /// <summary>Linea di armatura di una classe (2 fanteria, 3 cavalleria, 4 tiratori); -1 per le armi d'assedio.</summary>
        public static int ArmorLineOf(UnitClass cls, UnitClass archetype)
        {
            if (IsSiegeClass(cls)) return -1;
            if (archetype == UnitClass.CavalleriaPesante) return 3;
            if (archetype == UnitClass.Arcieri) return 4;
            return 2;
        }

        // ── Fortificazioni ──
        public const float TorreHp = 1800f / PointScale, CastelloHp = 9000f / PointScale, MuroHp = 4500f / PointScale, FabbroHp = 2500f / PointScale, CasermaHp = 3000f / PointScale;
        public const float TorreRadius = 5f, CastelloRadius = 12f, MuroRadius = 4f, FabbroRadius = 6f, CasermaRadius = 7f;
        /// <summary>Un Castello rende servito il cantiere di ogni edificio entro questo raggio (m), senza truppe vicine.</summary>
        public const float CastleSupportRadius = 110f;
        /// <summary>Distanza minima (m) tra i centri di due segmenti di muro.</summary>
        public const float WallSpacing = 5f;
        /// <summary>Margine (m) oltre il raggio del muro entro cui un soldato nemico viene fermato.</summary>
        public const float WallMargin = 0.8f;

        /// <summary>
        /// Edificio che addestra una classe. Il Municipio addestra solo la fanteria leggera (per poter iniziare senza edifici);
        /// fanteria pesante e picchieri la Caserma (che fa anche la fanteria leggera), tiratori il Tiro con l'arco, cavalleria la Scuderia,
        /// assedio il Laboratorio d'assedio, l'unità unica della civiltà il Castello.
        /// </summary>
        public static bool CanTrain(BuildingKind k, UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaLeggera:
                case UnitClass.FanteriaPesante:
                case UnitClass.Picchieri: return k == BuildingKind.Caserma;
                case UnitClass.Arcieri:
                case UnitClass.Balestrieri: return k == BuildingKind.TiroConArco;
                case UnitClass.CavalleriaPesante:
                case UnitClass.CavalleriaLeggera:
                case UnitClass.ArcieriACavallo: return k == BuildingKind.Scuderia;
                case UnitClass.Ariete:
                case UnitClass.Mangano:
                case UnitClass.Balista: return k == BuildingKind.LaboratorioAssedio;
                case UnitClass.Speciale: return k == BuildingKind.Castello;
                case UnitClass.Esploratore: return k == BuildingKind.Municipio || k == BuildingKind.Scuderia;
                default: return false;
            }
        }

        /// <summary>Edificio da costruire per addestrare una classe (il principale, se più d'uno).</summary>
        public static BuildingKind ProducerOf(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaLeggera: return BuildingKind.Municipio;
                case UnitClass.FanteriaPesante:
                case UnitClass.Picchieri: return BuildingKind.Caserma;
                case UnitClass.Arcieri:
                case UnitClass.Balestrieri: return BuildingKind.TiroConArco;
                case UnitClass.CavalleriaPesante:
                case UnitClass.CavalleriaLeggera:
                case UnitClass.ArcieriACavallo: return BuildingKind.Scuderia;
                case UnitClass.Speciale: return BuildingKind.Castello;
                case UnitClass.Esploratore: return BuildingKind.Municipio;
                default: return BuildingKind.LaboratorioAssedio;
            }
        }

        public static bool IsTrainingBuilding(BuildingKind k)
        {
            return k == BuildingKind.Caserma || k == BuildingKind.TiroConArco || k == BuildingKind.Scuderia
                || k == BuildingKind.LaboratorioAssedio || k == BuildingKind.Castello;
        }

        // ───────── Università: tecnologie maggiori (una alla volta, una volta sola) ─────────
        public const int TechCount = 23;
        public const int TechArchitettura = 0, TechBalistica = 1, TechIngegneria = 2, TechMuratura = 3, TechArgano = 4,
            TechTorreGuardia = 5, TechTorreFortificata = 6, TechBastione = 7, TechMuraFortificate = 8, TechChimica = 9,
            TechRotazione = 10, TechAratro = 11, TechSergenti = 12, TechMaestriArco = 13, TechStallieri = 14, TechAllevamento = 15,
            TechMarciaForzata = 16, TechCaricaGrifone = 17, TechCarroccio = 18, TechArchiLunghi = 19, TechTesoroCorona = 20,
            TechCaditoie = 21, TechMedicina = 22;
        /// <summary>Caditoie: torri e castelli +50% di danno ai nemici sotto le mura (entro raggio + 12 m).</summary>
        public const float MurderHolesMul = 1.5f, MurderHolesReach = 12f;
        /// <summary>Medicina: i reggimenti fuori combattimento vicino a un proprio edificio maggiore recuperano l'1,5% dei punti vita al secondo.</summary>
        public const float MedicineRate = 0.015f, MedicineReach = 80f;
        /// <summary>Mura fortificate: muri +50% punti vita.</summary>
        public const float FortifiedWallHp = 0.5f;
        /// <summary>Chimica: +10% al danno a distanza (si somma alla balistica).</summary>
        public const float ChemistryMul = 1.10f;
        /// <summary>Rotazione delle colture e aratro pesante: +20% cibo delle fattorie ciascuna.</summary>
        public const float FarmTechBonus = 0.20f;
        /// <summary>Sergenti, maestri d'arco, stallieri: tempo di addestramento −25% per le classi del proprio edificio.</summary>
        public const float FastTrainMul = 0.75f;
        /// <summary>Allevamento: la cavalleria subisce 1/1,2 del danno (equivale a +20% punti vita).</summary>
        public const float HorseHpMul = 1.2f;
        /// <summary>Marcia forzata: fanteria +10% di velocità.</summary>
        public const float ForcedMarchMul = 1.10f;
        /// <summary>Tecnologie uniche del Castello.</summary>
        public const float GriffinChargeMul = 1.5f, CarroccioDamageMul = 0.85f, LongbowRangeMul = 1.15f, CrownGoldMul = 1.2f;
        /// <summary>Muratura e Architettura (ognuna): edifici +10% punti vita e −10% danni subiti.</summary>
        public const float MasonryHpBonus = 0.10f, MasonryDamageMul = 0.9f;
        /// <summary>Argano: i cantieri avanzano il 20% più in fretta.</summary>
        public const float CraneBuildMul = 1.2f;
        /// <summary>Torri, per livello (0–3): punti vita +25%, danno per dardo +30%, portata +5 m, +1 dardo dal livello 2.</summary>
        public const float TowerHpStep = 0.25f, TowerDamageStep = 0.30f, TowerRangeStep = 5f;
        /// <summary>Compatibilità: effetto complessivo di Architettura sul danno subito.</summary>
        public const float ArchitectureDamageMul = MasonryDamageMul;
        /// <summary>Balistica: +15% al danno di tutti i tiri delle unità.</summary>
        public const float BallisticsMul = 1.15f;
        /// <summary>Ingegneria d'assedio: +25% al danno delle armi d'assedio contro gli edifici.</summary>
        public const float EngineeringMul = 1.25f;

        public static string TechName(int t)
        {
            switch (t)
            {
                case TechArchitettura: return "architettura";
                case TechBalistica: return "balistica";
                case TechMuratura: return "muratura";
                case TechArgano: return "argano";
                case TechTorreGuardia: return "torre di guardia";
                case TechTorreFortificata: return "torre fortificata";
                case TechBastione: return "bastione";
                case TechMuraFortificate: return "mura fortificate";
                case TechChimica: return "chimica";
                case TechRotazione: return "rotazione delle colture";
                case TechAratro: return "aratro pesante";
                case TechSergenti: return "sergenti istruttori";
                case TechMaestriArco: return "maestri d'arco";
                case TechStallieri: return "stallieri";
                case TechAllevamento: return "allevamento";
                case TechMarciaForzata: return "marcia forzata";
                case TechCaricaGrifone: return "carica del Grifone";
                case TechCarroccio: return "carroccio";
                case TechArchiLunghi: return "archi lunghi";
                case TechTesoroCorona: return "tesoro della Corona";
                case TechCaditoie: return "caditoie";
                case TechMedicina: return "medicina";
                default: return "ingegneria d'assedio";
            }
        }

        public static void TechCost(int t, out float wood, out float gold, out float seconds)
        {
            switch (t)
            {
                case TechArchitettura: wood = 300f; gold = 200f; seconds = 60f; break;
                case TechBalistica: wood = 250f; gold = 300f; seconds = 60f; break;
                case TechMuratura: wood = 175f; gold = 150f; seconds = 50f; break;
                case TechArgano: wood = 200f; gold = 100f; seconds = 40f; break;
                case TechTorreGuardia: wood = 100f; gold = 250f; seconds = 40f; break;
                case TechTorreFortificata: wood = 250f; gold = 400f; seconds = 60f; break;
                case TechBastione: wood = 400f; gold = 600f; seconds = 80f; break;
                case TechMuraFortificate: wood = 200f; gold = 100f; seconds = 50f; break;
                case TechChimica: wood = 300f; gold = 300f; seconds = 70f; break;
                case TechRotazione: wood = 150f; gold = 50f; seconds = 40f; break;
                case TechAratro: wood = 300f; gold = 150f; seconds = 60f; break;
                case TechSergenti: wood = 150f; gold = 100f; seconds = 40f; break;
                case TechMaestriArco: wood = 150f; gold = 100f; seconds = 40f; break;
                case TechStallieri: wood = 150f; gold = 150f; seconds = 50f; break;
                case TechAllevamento: wood = 200f; gold = 200f; seconds = 50f; break;
                case TechMarciaForzata: wood = 200f; gold = 200f; seconds = 50f; break;
                case TechCaricaGrifone: case TechCarroccio: case TechArchiLunghi: case TechTesoroCorona: wood = 300f; gold = 400f; seconds = 60f; break;
                case TechCaditoie: wood = 200f; gold = 200f; seconds = 50f; break;
                case TechMedicina: wood = 150f; gold = 250f; seconds = 50f; break;
                default: wood = 300f; gold = 300f; seconds = 75f; break;
            }
        }

        /// <summary>Edificio che ricerca la tecnologia.</summary>
        public static BuildingKind TechBuilding(int t)
        {
            switch (t)
            {
                case TechRotazione: case TechAratro: return BuildingKind.Granaio;
                case TechSergenti: case TechMarciaForzata: return BuildingKind.Caserma;
                case TechMaestriArco: return BuildingKind.TiroConArco;
                case TechStallieri: case TechAllevamento: return BuildingKind.Scuderia;
                case TechCaricaGrifone: case TechCarroccio: case TechArchiLunghi: case TechTesoroCorona: return BuildingKind.Castello;
                default: return BuildingKind.Universita;
            }
        }

        /// <summary>Civiltà a cui è riservata la tecnologia (null per tutte).</summary>
        public static string TechCiv(int t)
        {
            switch (t)
            {
                case TechCaricaGrifone: return Civilizations.Grifone;
                case TechCarroccio: return Civilizations.Comuni;
                case TechArchiLunghi: return Civilizations.Selvascura;
                case TechTesoroCorona: return Civilizations.Aldria;
                default: return null;
            }
        }

        /// <summary>Tier minimo del Municipio per ricercare una tecnologia.</summary>
        public static int TechTier(int t)
        {
            switch (t)
            {
                case TechArchitettura: case TechBastione: case TechChimica: return 4;
                case TechRotazione: return 1;
                case TechSergenti: case TechMaestriArco: case TechAratro: case TechAllevamento: return 2;
                default: return 3;
            }
        }

        /// <summary>Tecnologia richiesta prima di questa (−1 nessuna).</summary>
        public static int TechRequires(int t)
        {
            switch (t)
            {
                case TechArchitettura: return TechMuratura;
                case TechTorreFortificata: return TechTorreGuardia;
                case TechBastione: return TechTorreFortificata;
                case TechAratro: return TechRotazione;
                case TechChimica: return TechBalistica;
                default: return -1;
            }
        }

        /// <summary>Descrizione dell'effetto di una tecnologia.</summary>
        public static string TechEffect(int t)
        {
            switch (t)
            {
                case TechMuratura: case TechArchitettura: return "edifici +10% punti vita e −10% danni subiti";
                case TechBalistica: return "+15% di danno a distanza";
                case TechIngegneria: return "+25% di danno dell'assedio agli edifici";
                case TechArgano: return "cantieri e miglioramenti degli estrattori +20% più veloci";
                case TechTorreGuardia: return "torri livello 1: +25% punti vita, +30% danno, +5 m di portata";
                case TechMuraFortificate: return "muri +50% punti vita";
                case TechChimica: return "altro +10% di danno a distanza";
                case TechRotazione: case TechAratro: return "fattorie +20% cibo";
                case TechSergenti: return "fanteria (leggera, pesante, picchieri): addestramento −25% di tempo";
                case TechMaestriArco: return "arcieri e balestrieri: addestramento −25% di tempo";
                case TechStallieri: return "cavalleria: addestramento −25% di tempo";
                case TechAllevamento: return "cavalleria +20% punti vita (subisce 1/1,2 del danno)";
                case TechMarciaForzata: return "fanteria +10% di velocità";
                case TechCaricaGrifone: return "solo Grifone: carica della cavalleria +50%";
                case TechCarroccio: return "solo Comuni: la fanteria subisce −15% di danni";
                case TechArchiLunghi: return "solo Selvascura: tiratori +15% di portata";
                case TechTesoroCorona: return "solo Aldria: oro +20%";
                case TechCaditoie: return "torri e castelli +50% di danno ai nemici sotto le mura (entro 12 m dal bordo)";
                case TechMedicina: return "reggimenti fuori combattimento entro 80 m da Municipio, castello, università o edificio di addestramento: +1,5% punti vita al secondo";
                case TechTorreFortificata: return "torri livello 2: +50% punti vita, +60% danno, +10 m, 4 dardi";
                default: return "torri livello 3: +75% punti vita, +90% danno, +15 m, 5 dardi";
            }
        }

        /// <summary>Tier del Municipio che sblocca la costruzione di un edificio.</summary>
        public static int BuildingTier(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Muro:
                case BuildingKind.Fabbro:
                case BuildingKind.LaboratorioAssedio: return 2;
                case BuildingKind.Castello:
                case BuildingKind.Universita: return 3;
                default: return 1;
            }
        }

        /// <summary>Armamento di un edificio: portata, colpi per raffica, danno per colpo, secondi tra raffiche, raggio ad area (0 = singolo) e portata minima. false se non spara.</summary>
        public static bool BuildingWeapon(BuildingKind k, out float range, out int shots, out float damage, out float interval, out float splash, out float minRange)
        {
            splash = 0f; minRange = 0f;
            switch (k)
            {
                // Danno per freccia invariato con la scala: le torri non si dividono per 4 come i reggimenti, e il fuoco è
                // concentrato su un bersaglio (stesso danno al secondo di prima su un'unità che vale 4 uomini)
                case BuildingKind.Torre: range = 75f; shots = 3; damage = TowerDartDamage; interval = 1.5f; return true;
                // gittata misurata dal centro: cresce con il raggio del Castello ingrandito, così dalle mura si tira come prima
                case BuildingKind.Castello: range = 95f + CastelloRadius * (BuildingSizeMul(BuildingKind.Castello) - 1.3f); shots = 8; damage = TowerDartDamage; interval = 1.5f; return true;
                default: range = 0f; shots = 0; damage = 0f; interval = 0f; return false;
            }
        }

        /// <summary>Costo completo (legno, oro) e durata di costruzione.</summary>
        /// <summary>
        /// Costruzione e addestramento più lenti (dicembre 2026, "stile Planetary Annihilation"): i tempi di base si moltiplicano per questi
        /// fattori, e il costo non si paga più tutto subito ma si consuma poco a poco mentre il lavoro avanza (vedi SimMatch.Economy).
        /// </summary>
        public const float BuildTimeScale = 2f, TrainTimeScale = 1.5f;

        /// <summary>Costo (legno, oro) e tempo di lavoro di un edificio, già con <see cref="BuildTimeScale"/>.</summary>
        public static void BuildingCostFull(BuildingKind k, out float wood, out float gold, out float seconds)
        {
            BuildingCostBase(k, out wood, out gold, out seconds);
            seconds *= BuildTimeScale;
        }

        /// <summary>Edifici avanzati costruibili direttamente: Segheria e Miniera di livello 2 dal tier 2.</summary>
        public static bool HasAdvanced(BuildingKind k) { return k == BuildingKind.Segheria || k == BuildingKind.Miniera; }

        /// <summary>Costo e tempo di un edificio costruito direttamente al livello indicato (base più i miglioramenti fino a quel livello).</summary>
        public static void BuildingCostAt(BuildingKind k, int level, out float wood, out float gold, out float seconds)
        {
            BuildingCostFull(k, out wood, out gold, out seconds);
            if (!HasAdvanced(k)) return;
            for (int l = 2; l <= level; l++)
                if (ExtractorUpgrade(l, out float uw, out float ug, out float us)) { wood += uw; gold += ug; seconds += us * BuildTimeScale; }
        }

        /// <summary>Nome dell'estrattore al livello indicato (dal 2: avanzato).</summary>
        public static string ExtractorName(BuildingKind k, int level)
        {
            string n = k == BuildingKind.Segheria ? "segheria" : "miniera d'oro";
            return level >= 3 ? n + " avanzata (liv. 3)" : level == 2 ? n + " avanzata" : n;
        }

        static void BuildingCostBase(BuildingKind k, out float wood, out float gold, out float seconds)
        {
            gold = 0f;
            switch (k)
            {
                case BuildingKind.Torre: wood = 120f; gold = 40f; seconds = 25f; break;
                case BuildingKind.Castello: wood = 500f; gold = 400f; seconds = 90f; break;
                case BuildingKind.Muro: wood = 30f; seconds = 6f; break;
                case BuildingKind.Fabbro: wood = 150f; gold = 50f; seconds = 30f; break;
                case BuildingKind.Caserma: wood = 150f; gold = 0f; seconds = 30f; break;
                case BuildingKind.Granaio: wood = 120f; gold = 0f; seconds = 50f; break;
                case BuildingKind.TiroConArco: wood = 150f; gold = 0f; seconds = 30f; break;
                case BuildingKind.Scuderia: wood = 175f; gold = 25f; seconds = 35f; break;
                case BuildingKind.LaboratorioAssedio: wood = 200f; gold = 50f; seconds = 40f; break;
                case BuildingKind.Universita: wood = 250f; gold = 150f; seconds = 60f; break;
                default: BuildingCost(k, out wood, out seconds); break;
            }
        }

        public static float BuildingMaxHp(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Torre: return TorreHp;
                case BuildingKind.Castello: return CastelloHp;
                case BuildingKind.Muro: return MuroHp;
                case BuildingKind.Fabbro: return FabbroHp;
                case BuildingKind.Caserma: return CasermaHp;
                case BuildingKind.Granaio: return GranaryHp;
                case BuildingKind.TiroConArco:
                case BuildingKind.Scuderia:
                case BuildingKind.LaboratorioAssedio: return CasermaHp;
                case BuildingKind.Universita: return 3500f / PointScale;
                case BuildingKind.Municipio: return MunicipioHp;
                case BuildingKind.Fattoria: return FattoriaHp;
                case BuildingKind.Segheria: return SegheriaHp;
                default: return MineHp;
            }
        }

        /// <summary>
        /// Ingrandimento degli edifici rispetto alle misure di base (dicembre 2026, richiesta dei giocatori: "devono sembrare strutture").
        /// Vale per tutto: ingombro, distanze di posa, punto in cui si combatte, escono le unità e lavorano i lavoratori. Le mura no.
        /// </summary>
        public static float BuildingSizeMul(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Muro: return 1f;
                case BuildingKind.Municipio: return 1.3f;
                case BuildingKind.Castello: return 3.9f; // tre volte più grande di prima (richiesta dei giocatori): una fortezza, non una torre grossa
                case BuildingKind.Torre: return 1.4f;
                default: return 1.6f;
            }
        }

        public static float BuildingRadiusOf(BuildingKind k) { return BaseRadiusOf(k) * BuildingSizeMul(k); }

        static float BaseRadiusOf(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return MunicipioRadius;
                case BuildingKind.Torre: return TorreRadius;
                case BuildingKind.Castello: return CastelloRadius;
                case BuildingKind.Muro: return MuroRadius;
                case BuildingKind.Fabbro: return FabbroRadius;
                case BuildingKind.Caserma: return CasermaRadius;
                case BuildingKind.Granaio: return GranaryRadius;
                case BuildingKind.TiroConArco:
                case BuildingKind.Scuderia:
                case BuildingKind.LaboratorioAssedio:
                case BuildingKind.Universita: return CasermaRadius;
                default: return BuildingRadius;
            }
        }

        /// <summary>Costo in legno e durata di costruzione (il Municipio non si costruisce: esiste dall'inizio).</summary>
        public static void BuildingCost(BuildingKind k, out float wood, out float seconds)
        {
            switch (k)
            {
                case BuildingKind.Fattoria: wood = FarmCostWood; seconds = FarmBuildTime; break;
                case BuildingKind.Segheria: wood = SawmillCostWood; seconds = SawmillBuildTime; break;
                case BuildingKind.Miniera: wood = MineCostWood; seconds = MineBuildTime; break;
                default: wood = 0f; seconds = 0f; break;
            }
        }

        public static string BuildingName(BuildingKind k)
        {
            switch (k)
            {
                case BuildingKind.Municipio: return "municipio";
                case BuildingKind.Fattoria: return "fattoria";
                case BuildingKind.Segheria: return "segheria";
                case BuildingKind.Torre: return "torre";
                case BuildingKind.Castello: return "castello";
                case BuildingKind.Muro: return "muro";
                case BuildingKind.Fabbro: return "fabbro";
                case BuildingKind.Caserma: return "caserma";
                case BuildingKind.Granaio: return "granaio";
                case BuildingKind.TiroConArco: return "tiro con l'arco";
                case BuildingKind.Scuderia: return "scuderia";
                case BuildingKind.LaboratorioAssedio: return "laboratorio d'assedio";
                case BuildingKind.Universita: return "università";
                default: return "miniera";
            }
        }

        public static string DepositName(DepositKind k) { return k == DepositKind.Legno ? "legno" : "oro"; }

        // ───────── Addestramento di unità singole ─────────
        /// <summary>Soldati minimi per formare un reggimento dal gruppo di unità addestrate.</summary>
        public const int MinGroup = 3;
        /// <summary>Quota del costo restituita demolendo un cantiere non finito.</summary>
        public const float DemolishRefund = 0.75f;
        /// <summary>Budget della battaglia campale per ogni reggimento richiesto (risorse totali): gli eserciti costano uguale.</summary>
        public const float BattleRegimentBudget = 300f;
        /// <summary>Raggio massimo (m) della disposizione conservata da un movimento in armata: oltre, si stringe.</summary>
        public const float ArmyMoveSpread = 120f;
        /// <summary>Distanza massima fra due reggimenti da unire (comando Unisci).</summary>
        public const float MergeReach = 80f;
        /// <summary>Unità minime per formare un reggimento della classe (al più il reggimento pieno: assedio e reggimenti piccoli).</summary>
        /// <summary>Lotto di addestramento dell'IA e sua unità di misura dell'esercito (unità singole): 8, o meno per l'assedio.</summary>
        public const int AiLot = 8;
        public static int AiLotFor(UnitStats st) { return IsSiegeStats(st) ? 2 : AiLot; }

        public static int MinGroupFor(UnitStats st) { return System.Math.Min(MinGroup, System.Math.Max(1, st.RegimentSize)); }

        // Scala RTS (dicembre 2026): un addestramento = un soldato, che compare da solo ed è subito selezionabile, con costi e tempi
        // da unità singola (fanteria ~12 s, ~60 cibo e ~30 oro; prima 9 cibo e 1,5 s). I valori del reggimento restano il riferimento di bilancio tra le classi:
        // il costo e il tempo per soldato sono quelli del reggimento diviso i suoi soldati, moltiplicati per queste scale.
        public const float UnitCostScale = 6.5f, UnitTimeScale = 8f;
        public const float SiegeCostScale = 1f, SiegeTimeScale = 1f;
        public const float MinUnitTrainTime = 8f, MaxUnitTrainTime = 30f;

        /// <summary>Macchine d'assedio (danno forte agli edifici o all'assedio): una macchina era già un'unità da RTS, costi e tempi restano.</summary>
        static bool IsSiegeStats(UnitStats st) { return st.BuildingMul >= 4f || st.SiegeMul > 1f; }

        /// <summary>Costo di una singola unità.</summary>
        public static void UnitCost(UnitStats st, out float food, out float wood, out float gold)
        {
            float k = (IsSiegeStats(st) ? SiegeCostScale : UnitCostScale) / System.Math.Max(1, st.RegimentSize);
            food = (float)System.Math.Round(st.CostFood * k); wood = (float)System.Math.Round(st.CostWood * k); gold = (float)System.Math.Round(st.CostGold * k);
        }

        /// <summary>Tempo per addestrare una singola unità (s). Più edifici, più velocità.</summary>
        public static float UnitTrainTime(UnitStats st)
        {
            float t = st.RecruitTime / System.Math.Max(1, st.RegimentSize) * (IsSiegeStats(st) ? SiegeTimeScale : UnitTimeScale);
            return System.Math.Clamp(t, MinUnitTrainTime, MaxUnitTrainTime) * TrainTimeScale;
        }

        /// <summary>Armi d'assedio: arieti, mangani e baliste.</summary>
        public static bool IsSiegeClass(UnitClass c) { return c == UnitClass.Ariete || c == UnitClass.Mangano || c == UnitClass.Balista; }

        /// <summary>Esploratori: non attaccano e non scelgono bersagli, servono solo a vedere.</summary>
        public static bool IsNonCombat(UnitClass c) { return c == UnitClass.Esploratore; }

        public static string ClassName(UnitClass c)
        {
            switch (c)
            {
                case UnitClass.FanteriaPesante: return "fanteria pesante";
                case UnitClass.FanteriaLeggera: return "fanteria leggera";
                case UnitClass.Balestrieri: return "balestrieri";
                case UnitClass.CavalleriaLeggera: return "cavalleria leggera";
                case UnitClass.ArcieriACavallo: return "arcieri a cavallo";
                case UnitClass.Picchieri: return "picchieri";
                case UnitClass.Arcieri: return "arcieri";
                case UnitClass.CavalleriaPesante: return "cavalleria pesante";
                case UnitClass.Ariete: return "ariete";
                case UnitClass.Mangano: return "mangano";
                case UnitClass.Balista: return "balista";
                case UnitClass.Esploratore: return "esploratore";
                default: return "speciale";
            }
        }

        public static string ModeName(RegimentMode m)
        {
            switch (m)
            {
                case RegimentMode.Fermo: return "fermo";
                case RegimentMode.Marcia: return "marcia";
                default: return "combattimento";
            }
        }
    }
}
