# Vexillum — Game Design Document

Versione 0.2 (bozza di lavoro: sistema libero, mappe fisse simmetriche). *Vexillum* è un titolo provvisorio.

## 1. Visione

RTS medievale su scala di battaglia campale: da qualche decina a qualche centinaio di unità per giocatore, senza tetto, simulate una per una e comandate a livello di reggimento e di armata. Il giocatore pensa da generale, non da caporale: sceglie dove combattere, quali giacimenti tenere e quando evolvere il municipio, e rompe le linee nemiche con cariche e aggiramenti. Il riferimento di genere sono gli RTS "macro" come *Ashes of the Singularity* (eserciti come meta-unità, zoom strategico continuo) e *Planetary Annihilation* (costruzione libera, giacimenti da conquistare e tenere), trasposti in un medioevo dove contano formazioni, composizione dell'esercito ed economia.

## 2. Pilastri

1. **Scala leggibile.** Ogni unità ha posizione, vita e bersaglio propri. In un 1 contro 1 le unità in campo restano sotto il migliaio (nel torneo di prova 361 in media al picco, 844 al massimo) senza alcun tetto: è il costo delle unità a tenerne basso il numero. Alla portata di un PC medio.
2. **Comando, non micro.** Si ordinano reggimenti e armate; i soldati eseguono da soli (formazione, ingaggio, inseguimento, ripiegamento).
3. **Libertà e terreno.** Nessuna zona da conquistare: si costruisce dove si vuole su terreno praticabile. I giacimenti fissi della mappa, le alture e i passi obbligati decidono dove si combatte.
4. **Niente morale, niente rifornimenti.** Nessun sistema di morale e nessuna rete di rifornimento (scelta di design): un reggimento combatte finché non è annientato. Le battaglie si decidono con composizione, terreno, tempi di carica e numeri.

## 3. Numeri di riferimento

| Parametro | Prototipo (M0) | Obiettivo |
|---|---|---|
| Mappa | 1,4 × 1,4 km, 10 mappe fisse simmetriche (4 con acqua) | fino a 8 × 8 km |
| Giacimenti | 50–58 per mappa (25–29 per lato) | in proporzione alla mappa |
| Unità simultanee (1 contro 1) | in media circa 360 al picco, al massimo circa 850 (nessun tetto) | qualche migliaio nelle partite a 4–8 giocatori |
| Unità per reggimento | 4–15 (assedio 1) | 1–20 |
| Reggimenti per giocatore | 10–25 | 10–30 |
| Giocatori | 1 contro 1 IA | fino a 4 (umani o IA) |
| Durata partita | obiettivo 15–25 min; misurata (IA Media contro Media): mediana 43 min nelle partite decise, solo il 14% sotto i 25 min, 24% di pareggi al limite di 100 min | 25–45 min |

## 4. Mappe e terreno

Le mappe **non sono casuali** ma nemmeno figure geometriche: sono **scolpite** (`Core/Maps/MapGen.cs`). Ogni mappa è un disegno (catene montuose lungo una spezzata con i loro passi, alture a cima piatta con pareti a strapiombo e poche rampe, colline, campi di rocce, mare, laghi, fiumi con i guadi, lingue di sabbia) a cui il rumore dà forma naturale: contorni deformati, picchi e speroni a creste, altezze che cambiano lungo le catene, colline sparse in pianura, rive frastagliate. Sono **simmetriche** per l'1 contro 1 (specchio sull'asse x = 0, con una piega morbida perché la cucitura non si veda; altezze, montagne, acqua, giacimenti e basi identici per i due lati, verificato da test automatici). Le basi si spianano da sole; i giacimenti (disegnati più quelli generati) stanno solo dove si costruisce e si arriva, e ogni base ne ha due di legno e uno d'oro a 65–110 m. Le basi non stanno per forza una di fronte all'altra: sul Golfo si guardano sull'acqua ma per terra si gira in fondo al golfo.

| Mappa | Carattere |
|---|---|
| **Valle del Falco** | Una valle tra due catene. Dietro passi stretti, valli nascoste con l'oro; al centro la Rocca, un'altura con due sole rampe. |
| **Passo del Corvo** | Una catena divide la mappa da un bordo all'altro: una gola centrale stretta dominata da due alture e due valichi larghi ai lati. |
| **Altopiano** | Un grande tavolato al centro con l'oro migliore, tre rampe per lato. Chi lo tiene vede la pianura; da sotto non si vede chi c'è sopra. |
| **Tre Strade** | Due catene ondulate fanno tre corsie collegate da pochi passi stretti. |
| **L'Anello** | Un massiccio impraticabile al centro, alture e rocce attorno: si gira a nord o a sud. |
| **Rocce Sparse** | Un dedalo di pinnacoli e piccoli tavolati, sentieri stretti, basi negli angoli. |
| **Il Golfo** | Il mare entra da un bordo fino al centro; per terra si gira in fondo al golfo; una lingua di sabbia lo attraversa a metà. |
| **Lo Stretto** | Un braccio di mare taglia la mappa: due istmi stretti dominati da alture e un guado di sabbia. |
| **Il Fiume** | Un fiume profondo sull'asse con quattro guadi, un affluente con il suo guado e un lago per lato. |
| **I Laghi** | Laghi sparsi lasciano corridoi stretti e qualche lingua di sabbia; un'altura sorveglia la strada di mezzo. |

- **Altezze.** Il terreno è una griglia di altezze (200 × 200 punti per 1,4 km: celle da 7 m).
- **Impraticabile.** Oltre 45 m di quota, con pendenza sopra 0,75 (misurata sul lato più ripido, così una parete di un gradino resta una parete) o nell'acqua profonda (sotto −1,2 m) il terreno è invalicabile: montagne, pareti delle alture, mare, laghi e fiumi. L'acqua bassa (guadi, lingue di sabbia, rive) si attraversa. L'acqua è vera e bloccante anche in vista delle future unità navali. I reggimenti aggirano gli ostacoli da soli con un percorso A* su griglia da 20 m (costo crescente con la pendenza).
- **Pendenza.** Salendo si rallenta (fino al 40% della velocità), scendendo si accelera un po' (fino al +20%).
- **Altura.** Dislivello a favore: fino al +15% di danno (10 m = 15%); a sfavore fino al −15%. Vale per mischia e frecce.
- **Giacimenti.** Punti fissi di legno o oro, infiniti. Chi vi costruisce sopra un estrattore ne ricava la risorsa.
- **Visione e alture.** Raggi bassi per soldati (fanti 55 m, tiratori 62, cavalleria 70, assedio 40), lavoratori (30) ed edifici (35, Municipio 85), alti per esploratori (170), torri (190) e castelli (140). Guardando in basso il raggio cresce (fino a +60% con 30 m di dislivello); guardando in alto crolla (a 10 m di dislivello non si vede più nulla oltre il contatto, 16 m), e copre il terreno più alto di chi guarda (creste, bordo dell'altura). Esploratori, torri e castelli vedono sopra le alture: li copre solo una montagna. I bersagli si scelgono solo tra i nemici visti, quindi chi sta su un'altura colpisce chi sta sotto senza essere visto; dall'alto i tiratori tirano anche più lontano (+1,2% di gittata per metro di dislivello, fino a 25 m). La stessa griglia di visione (celle da 8 m, ogni 0,5 s) serve all'IA e alla nebbia del giocatore.

## 5. Economia

Tre risorse, con il modello di *Planetary Annihilation*: una risorsa si **costruisce**, le altre si **conquistano**.

| Risorsa | Fonte | Uso |
|---|---|---|
| **Cibo** | fattorie attorno a **granai** (il Municipio conta come granaio), più una piccola rendita del Municipio | reclutamento e mantenimento dell'esercito |
| **Legno** | segherie sui giacimenti di legno (come il metallo di PA), più poco dal Municipio | fattorie, estrattori, arcieri, picchieri, evoluzioni |
| **Oro** | miniere sui giacimenti d'oro, più poco dal Municipio | fanteria pesante, cavalleria, unità speciali, evoluzioni |

- **Edifici.** Municipio (10.000 pv, uno per giocatore, già costruito), fattoria (800 pv, 60 legno, 15 s, +1 cibo/s, al massimo 24), segheria (1.500 pv, 80 legno, 20 s, +0,45 legno/s), miniera (1.500 pv, 100 legno, 20 s, +0,35 oro/s); il Municipio dà 1,5 cibo, 0,8 legno e 0,6 oro al secondo. Gli estrattori si piazzano solo su un giacimento libero.
- **Molti punti, poca resa.** Ogni mappa ha circa 26 giacimenti per lato (circa 50 in tutto: quelli disegnati a mano più altri generati in posti piani, a distanza minima di 55 m, i primi quattro a 60–110 m dal Municipio): ciascuno rende poco, quindi conta controllare molti punti, non tenerne pochi fermi.
- **Miglioramenti degli estrattori** (stile Planetary Annihilation): livello 2 (Municipio tier 2, 200 legno + 120 oro, 30 s, resa ×2,2) e livello 3 (Municipio tier 3, 500 legno + 400 oro, 60 s, resa ×4). I punti vita crescono del 50% per livello. Durante il miglioramento l'estrattore produce al livello vecchio e il lavoro avanza solo se il cantiere è servito. Perdere un estrattore migliorato è un danno economico pesante.
- **Cantiere.** L'edificio parte con il 35% dei punti vita e cresce fino al massimo. Avanza solo se un proprio reggimento (almeno 2 unità) è entro 45 m; le fattorie entro 110 m dal proprio Municipio avanzano da sole. Distanza minima tra edifici: somma dei raggi + 1 m.
- **Conquistare e tenere.** Un estrattore ha punti vita: il nemico lo distrugge e ci costruisce il proprio. Non esistono zone né cattura.
- **Commercio** (dal tier 2, al Municipio). Si cede un lotto di 100 di una risorsa per un'altra al rapporto dei prezzi, meno il 30% di commissione: al primo scambio 100 oro valgono 70 cibo. Ogni scambio abbassa del 3% il prezzo della risorsa ceduta e alza del 3% quello della comprata (minimo 0,3, massimo 3); i prezzi tornano verso la base dello 0,5% al secondo. I prezzi sono di ciascun giocatore. Serve a spendere la risorsa che si accumula quando il collo di bottiglia è un'altra (tipicamente oro fermo con il cibo a zero, o cibo fermo mentre manca il legno). Comando `GameCommand.Trade`.
- **Mantenimento.** Ogni unità viva consuma cibo al secondo (il consumo base è moltiplicato per 3: l'esercito si autolimita e le risorse non crescono più senza freno): il numero di fattorie è il tetto naturale dell'esercito. Con il cibo a zero non si può reclutare né evolvere.
- **Danni agli edifici.** La mischia infligge il 50% del danno, le frecce il 15%: per abbattere un edificio serve fanteria.
- **Risorse iniziali**: 600 cibo, 400 legno, 300 oro; il Municipio parte con 2 fattorie.
- **Reclutamento**: unità singole al Municipio o alle Caserme, poi raggruppate in reggimenti (vedi sezione 8); il reggimento compare davanti al Municipio, verso il nemico.
- **Vittoria**: distruggere il Municipio avversario.

### 5.1 Municipio e tier

L'edificio principale della capitale è il **municipio**. Evolverlo sblocca le unità di tier superiore. Costi e struttura sono **uguali per tutte le civiltà** (per ora simmetrico).

| Tier | Nome | Sblocca | Costo evoluzione (cibo / legno / oro) | Durata |
|---|---|---|---|---|
| 1 | Borgo | fanteria, arcieri | — (iniziale) | — |
| 2 | Castello | picchieri | 300 / 250 / 100 | 45 s |
| 3 | Città murata | cavalleria | 600 / 400 / 300 | 75 s |
| 4 | Capitale | unità speciale della civiltà | 900 / 600 / 600 | 105 s |

Il costo si paga all'avvio; l'evoluzione procede finché il Municipio esiste. In battaglia campale tutte le unità sono disponibili da subito.

## 6. Unità

### 6.1 Gerarchia

- **Unità** (soldato): entità simulata singolarmente.
- **Reggimento**: 4–15 unità dello stesso tipo (fanteria 11–15, tiratori 8–9, cavalleria 4–7; ogni arma d'assedio è una sola unità), con stendardo e formazione propri. È l'unità minima di comando.
- **Armata**: gruppo di reggimenti che si muove alla velocità del più lento mantenendo la disposizione relativa. Si comanda come una sola unità.

### 6.1.1 Scala delle unità

Fino a novembre 2026 ogni reggimento aveva 60–300 soldati e una partita avanzata arrivava a 2.000–3.000 soldati per lato (in media 5.200 in campo al picco, con punte di 8.600): troppi da disegnare e simulare uno per uno su un PC medio, e troppi da seguire per chi gioca. Dal dicembre 2026 ogni unità simulata vale 16 uomini dei valori di progetto (`GameRules.SoldierScale`): le statistiche delle civiltà (sezione 6.3) restano scritte "per uomo", e alla fine della costruzione delle civiltà ogni classe ha reggimento ÷ 16 (arrotondato, almeno 1) e vita, danno e mantenimento moltiplicati per il rapporto esatto fra la dimensione di progetto e quella nuova. Il reggimento conserva quindi costo, tempo di addestramento, vita totale, danno totale e mantenimento totale; ogni unità costa e richiede un tempo di addestramento proporzionalmente maggiore, quindi ne escono meno. La Fanteria pesante passa da 200 soldati da 100 punti vita e 12 di danno a 13 unità da circa 1.540 e 185.

**Numeri piccoli (28 dicembre 2026).** Tutti i punti vita e i danni sono divisi per 16 (`GameRules.PointScale`): un'unità di fanteria pesante dei Comuni ha circa 96 PV e 11 di danno invece di 1.500 e 180, il Municipio 625 PV invece di 10.000, la torre tira frecce da 0,75 invece di 12. Costi, tempi, risorse e mantenimento non cambiano. Il divisore è una potenza di due, quindi la simulazione resta identica bit per bit: stesso seme, stesso replay (partita IA contro IA di 900 s e battaglia campale, hash SHA-256 uguali prima e dopo), e le misure di bilanciamento di questo documento restano valide.

Perché le battaglie restino le stesse:
- **Spaziatura ×4** (√16): il reggimento occupa la stessa area e ha lo stesso fronte. Prova `VexillumTool duel` (reggimento contro reggimento, scala 16 contro scala 4): Fanteria pesante contro Fanteria pesante 50 s contro 57 s; le altre coppie entro 3 s, con lo stesso vincitore; fa eccezione Balista contro Ariete, che ora vince la balista, perché ogni macchina d'assedio è una sola unità.
- **Tiro diretto**: il raggio d'impatto della freccia cresce con la spaziatura (0,9 → 3,6 m), così la probabilità di colpire un reggimento non cambia.
- **Tiro ad area** (mangano): il raggio sui soldati cresce come la spaziatura (7 → 28 m), così ogni colpo prende la stessa quota di reggimento; sugli edifici resta 7 m. Torri e castelli restano invariati: non si dividono come i reggimenti e concentrano le frecce su un bersaglio, quindi tolgono gli stessi punti vita al secondo di prima.
- **Soglie**: un cantiere avanza con un reggimento di almeno 2 unità (prima 20 soldati); il gruppo minimo per formare un reggimento è 3 unità (o il reggimento intero, se più piccolo).

**Nessun tetto di popolazione.** Il numero di unità lo limitano il reddito (giacimenti e fattorie, cioè territorio) e il mantenimento in cibo. Torneo di prova (288 partite 1 contro 1, IA Media, limite 6.000 s): al picco ci sono in media 361 unità in campo sommando i due giocatori (mediana 319, 9 partite su 10 sotto 592), al massimo 844. Nelle partite a 4–8 giocatori, quando ci saranno, il totale può arrivare a qualche migliaio. Un tetto di 600–1.000 unità per giocatore con 4 uomini per unità è stato provato e scartato: il numero di unità va ridotto alla fonte, non bloccato da un limite. Come riferimento, *Age of Empires II: Definitive Edition* usa 200 di popolazione per giocatore nelle partite classificate e al massimo 500 in partita personalizzata; *Medieval II: Total War* limita l'esercito a 20 unità (reparti); *Cossacks 3* arriva a circa 10.000 soldati e *Ashes of the Singularity* è stato progettato per decine di migliaia di unità, ma sono eccezioni costruite apposta (motore dedicato, unità semplici) (fonti: forum ufficiale e discussioni Steam di AoE II DE, discussioni Steam di Medieval II DE, PC Gamer per Cossacks 3, GamesBeat e Destructoid per Ashes; dicembre 2026).

### 6.2 Classi e tier

Otto classi di soldati, comuni a tutte le civiltà, più un'**unità speciale** per civiltà al tier 4 (sezione 7). L'unità speciale si comporta come una delle classi base (il suo *archetipo*) ma con statistiche proprie; tutte le unità speciali costano 420 risorse in totale. Le varianti leggere e i balestrieri usano comportamento e formazione di una classe base (fanteria pesante, arcieri, cavalleria pesante).

| Classe | Tier | Ruolo | Forte contro | Debole contro |
|---|---|---|---|---|
| Fanteria leggera | 1 | veloce, economica; combatte e abbatte edifici (×1,25) | arcieri a contatto, edifici | cavalleria, tiratori, corazzati |
| Arcieri | 1 | logoramento a distanza (gittata 90 m) | tutto ciò che sta fermo, fanteria leggera | cavalleria |
| Fanteria pesante | 2 | linea corazzata (corazza 30%) | tiratori semplici, fanteria leggera | balestrieri, pietre, cariche ai fianchi |
| Picchieri | 2 | muro anti-cavalleria (danno ×2), corazza 15% | cavalleria | tiratori, pietre |
| Balestrieri | 2 | tiro lento e perforante (ignora il 35% di corazza, 75 m) | fanteria e cavalleria pesanti | cavalleria leggera, mischia |
| Cavalleria leggera | 2 | velocità 9,5 m/s; caccia arcieri e balestrieri, distrugge le armi d'assedio | tiratori, arieti, mangani | picchieri, fanteria corazzata |
| Cavalleria pesante | 3 | carica devastante, corazza 30% | fanteria, arcieri | picchieri, balestrieri |
| Arcieri a cavallo | 3 | tiratori mobili (70 m, 8,5 m/s), fragili e costosi | fanteria lenta | cavalleria leggera, picchieri |
| Esploratori | 1 | a cavallo (10,5 m/s), **non combattono**: vedono a 170 m e sopra le alture; 80 cibo, 20 s, dal Municipio e dalla Scuderia | — (danno a nessuno) | tutto: vanno tenuti lontani dal nemico |

**Corazza e perforazione.** Ogni unità ha una corazza (0–80%) che riduce il danno di frecce, mischia e pietre. Un colpo perforante ignora una quota della corazza: i balestrieri (35%), le baliste (50%), i mangani (40%). Gli arcieri non perforano, quindi contro la fanteria pesante fanno pochissimo.

**Fabbro e potenziamenti.** Il Fabbro (tier 2, 150 legno + 50 oro, uno per giocatore) sblocca cinque linee di ricerca da tre livelli ciascuna: armi da mischia (+10% danno per livello), armi da tiro (+10%), armatura della fanteria, della cavalleria e dei tiratori (+5% di corazza per livello; le armi d'assedio non ne beneficiano). Costo livello 1: 100 legno + 100 oro, 40 s; livello 2: 250 + 250, 70 s (Municipio tier 3); livello 3: 500 + 500, 100 s (tier 4). Una ricerca alla volta per giocatore; i potenziamenti valgono per tutti i reggimenti, anche quelli già in campo.

**Abilità uniche.** Da progettare: ogni civiltà avrà abilità proprie legate alle sue unità (non ancora presenti nel prototipo).

### 6.2.1 Assedio e fortificazioni

Tre armi d'assedio, uguali per tutte le civiltà, con ruoli distinti (numeri in UNITS.md):

| Arma | Tier | Ruolo | Note |
|---|---|---|---|
| Ariete | 2 | sfonda gli edifici (×8) | quasi inutile contro i soldati (×0,3); lento, va scortato |
| Mangano | 3 | distrugge i soldati ammassati | pietra ad area (7 m) a 150 m, ogni 9 s; fragile, impreciso; ×5 contro gli edifici |
| Balista | 3 | anti-assedio | dardo singolo preciso a 130 m ogni 4 s; ×5 contro arieti e mangani; normale contro i soldati |

Triangolo: fanteria e cavalleria cacciano le baliste (fragili in mischia); le baliste fermano arieti e mangani; mangani e arieti rompono fanteria ammassata e difese. Non esistono torri d'assedio: il danno ad area sta nelle unità, non negli edifici.

Fortificazioni (si costruiscono dentro il territorio servito, cioè entro 110 m dal proprio Municipio o da un proprio Castello completato):

| Edificio | Tier | Costo | Funzione |
|---|---|---|---|
| Torre | 1 | 120 legno + 40 oro | spara ai soldati nemici entro 75 m; si mette accanto agli estrattori |
| Muro | 2 | 30 legno | segmenti da 5 m; i nemici non passano, i propri sì; si abbatte con gli arieti |
| Castello | 3 | 500 legno + 400 oro | 9000 pv, 8 dardi ogni 1,5 s entro 95 m; estende di 110 m l'area servita |

Edifici di produzione e ricerca (implementati nel nucleo; ogni classe si addestra solo nel suo edificio):

| Edificio | Tier | Costo | Addestra / funzione |
|---|---|---|---|
| Municipio | — | già costruito | lavoratori, esploratori; evoluzione dei tier |
| Caserma | 1 | 150 legno, 30 s | fanteria leggera, fanteria pesante, picchieri |
| Tiro con l'arco | 1 | 150 legno, 30 s | arcieri, balestrieri |
| Scuderia | 1 | 175 legno + 25 oro, 35 s | cavalleria leggera, cavalleria pesante, arcieri a cavallo, esploratori |
| Laboratorio d'assedio | 2 | 200 legno + 50 oro, 40 s | arieti, mangani, baliste |
| Fabbro | 2 | — | potenziamenti di attacco e armatura per linea |
| Università | 3 | 250 legno + 150 oro, 60 s | tecnologie maggiori (elenco sotto) |
| Castello | 3 | 500 legno + 400 oro | unica fonte dell'**unità unica** della civiltà, oltre alla difesa |
| Granaio, segheria, miniera, fattoria | 1 | vedi economia | strutture di raccolta |

Tecnologie dell'Università (tier 3 salvo indicazione; una alla volta, ciascuna una volta sola): **Muratura** e **Architettura** (questa dopo la muratura, tier 4), ognuna +10% punti vita agli edifici, anche quelli già costruiti, e −10% danni subiti; **Argano**, cantieri e miglioramenti degli estrattori +20% più veloci; torri su tre livelli, **Torre di guardia** → **Torre fortificata** → **Bastione** (tier 4), per livello +25% punti vita, +30% danno per dardo, +5 m di portata e un dardo in più dal secondo livello; **Balistica**, +15% danno a distanza; **Ingegneria d'assedio**, +25% danno dell'assedio agli edifici. Università, inoltre: **Mura fortificate** (muri +50% punti vita), **Chimica** (tier 4, dopo la balistica: altro +10% danno a distanza), **Caditoie** (torri e castelli +50% di danno ai nemici entro 12 m dal bordo, cioè a chi assalta l'edificio) e **Medicina** (i reggimenti fuori combattimento entro 80 m da Municipio, castello, università o edificio di addestramento recuperano l'1,5% dei punti vita al secondo; senza medicina non si guarisce).

Tecnologie degli altri edifici (una ricerca alla volta per tipo di edificio, edifici diversi in parallelo): granaio (anche il Municipio) **Rotazione delle colture** (tier 1) e **Aratro pesante** (tier 2), +20% cibo delle fattorie ciascuna; caserma **Sergenti istruttori** (fanteria −25% tempo di addestramento) e **Marcia forzata** (fanteria +10% velocità); tiro con l'arco **Maestri d'arco** (−25% tempo); scuderia **Stallieri** (−25% tempo) e **Allevamento** (cavalleria +20% punti vita, realizzato come danno subito diviso 1,2). Castello, una tecnologia unica per civiltà: Grifone **Carica del Grifone** (carica +50%), Comuni **Carroccio** (fanteria −15% danni subiti), Selvascura **Archi lunghi** (tiratori a piedi +15% portata), Aldria **Tesoro della Corona** (oro +20%). Tabella completa in UNITS.md.

Ordine di ricerca dell'IA all'Università: ingegneria, balistica, muratura, torre di guardia, argano, torre fortificata, architettura, chimica, medicina, caditoie, mura fortificate, bastione; le tecnologie degli altri edifici le ricerca dal tier 2, quando legno e oro superano costo e riserva di almeno 300 e 200 (con soglie più basse le partite si allungavano: mediana da circa 1.200 a 1.700 s su 16 prove).

Assunzione: il Municipio addestra solo fanteria leggera, così una squadra può sempre ricostruire un esercito minimo. L'IA costruisce l'edificio della classe che vuole addestrare quando manca (vicino al Municipio, rispettando tier e costo) e, nel frattempo, addestra le classi che può già produrre; Media e Difficile costruiscono l'Università al tier 3 quando legno e oro sono in avanzo e ricercano nell'ordine indicato sopra. Facile non costruisce castelli, quindi non schiera l'unità unica.

Le frecce sono proiettili balistici simulati: partono verso un punto, cadono con dispersione e colpiscono chi c'è. Un reggimento compatto e fermo subisce più colpi di uno in movimento.

### 6.3 Statistiche di partenza (prototipo, da bilanciare)

| Classe | Tier | Soldati | Vita | Danno | Cadenza (s) | Portata (m) | Velocità (m/s) | Costo (cibo/legno/oro) |
|---|---|---|---|---|---|---|---|---|
| Fanteria | 1 | 200 | 100 | 12 | 1,2 | 1,6 | 3,2 | 120 / 0 / 60 |
| Arcieri | 1 | 150 | 70 | 9 | 3,0 | 90 | 3,2 | 90 / 90 / 0 |
| Picchieri | 2 | 200 | 90 | 10 | 1,4 | 2,6 | 2,8 | 110 / 40 / 30 |
| Cavalleria | 3 | 80 | 160 | 18 | 1,4 | 1,8 | 8,0 | 110 / 0 / 80 |

Nessun esercito iniziale: tutti partono da zero, con il solo Municipio e due fattorie, e i reggimenti si addestrano mano a mano. La battaglia campale (eserciti già schierati) resta una modalità di prova per il bilanciamento.

### 6.4 Nessun morale

Non esiste morale né rotta: i soldati combattono fino alla morte e un reggimento esce di scena solo quando l'ultimo soldato cade. Conseguenze di design: le cariche contano per il danno del primo impatto e non per spezzare le linee; i fianchi contano perché espongono più soldati al combattimento; le perdite pesano sul reddito (il mantenimento scende) e sul tempo di reclutamento, non su un valore nascosto.

### 6.5 Formazioni

Ogni reggimento ha una formazione, scelta con il comando Formazione (pannello del reggimento); nasce in linea. Chi non può assumere la formazione chiesta la ignora, così lo stesso ordine vale per una selezione mista.

| Formazione | Chi | Disposizione | Effetti |
|---|---|---|---|
| Linea | tutti | righe larghe (fanteria 4:1, arcieri 3:1, cavalleria 2:1) | nessuno |
| Colonna di marcia | tutti tranne l'assedio | 3 file (cavalleria 2) | velocità ×1,25 fuori dal combattimento; danno subito ×1,3 |
| Quadrato | fanteria e picchieri (anche le speciali con quell'archetipo) | blocco di lato √n | velocità ×0,6; danno subito in mischia dalla cavalleria ×0,5; dai tiri ×1,25 |
| Cuneo | cavalleria | punta di freccia: le righe della linea con le ali arretrate (0,6 m per metro dal centro) | bonus di carica ×1,4; danno subito in mischia ×1,15 |
| Ordine sparso | tiratori (anche a cavallo) | linea con spaziatura ×1,6 | le frecce colpiscono chi trovano, quindi colpiscono meno; danno subito in mischia ×1,3 |

Misure (test automatici, Valle del Falco, Aldria): 250 m di marcia in 63 s in colonna, 78 s in linea, 130 s in quadrato. Carica di un reggimento di cavalleria pesante su fanteria pesante, danno nei primi 5 s dal primo colpo: 4.636 in linea, 1.312 contro il quadrato, 5.160 con il cuneo. Arcieri bersagliati da arcieri per 30 s: 9.385 di danno in linea, 6.213 in ordine sparso. Un primo cuneo a triangolo pieno (righe di 1, 3, 5… posti) metteva a contatto solo la punta e nell'urto faceva meno danno della linea (3.105 contro 4.636): è stato sostituito dalla punta di freccia.

Dicembre 2026: a Media e Difficile, nelle partite complete (non in battaglia campale), l'IA cambia formazione in base ai nemici avvistati: ordine sparso (tiratori con tiratori nemici entro 120 m e nessuna mischia entro 60 m) e cuneo (cavalleria pesante con un bersaglio d'ordine entro 120 m, non in combattimento); almeno 8 s tra due cambi. Quadrato e colonna di marcia sono implementati ma **spenti** (`GameRules.AiUseSquare`, `AiUseColumn`): nelle misure A/B facevano calare le partite decise (Valle del Falco, Difficile contro Media, 6.000 s, stessi 32 semi: 14 decise senza formazioni, 4 con tutte, 8 senza colonna, 10 anche senza quadrato; Tre Strade: 9 contro 11). Facile resta in linea. `SimSettings.NoForm` (`levels --noform`, `--both-noform`) ripristina l'IA di prima. Codice: `SimMatch.Formations.cs`, costanti in `GameRules.Ai*`.

## 7. Le quattro civiltà

Ogni civiltà ha le quattro classi base con nomi e modificatori propri e un'unità speciale al tier 4; da M2 si aggiunge un'abilità. I valori sono di partenza, da tarare con i test.

| | Ordine del Grifone | Lega dei Liberi Comuni | Clan di Selvascura | Corona di Aldria |
|---|---|---|---|---|
| Specialità | **Cavalleria** | **Fanteria** | **Arcieri** | **Polivalente** |
| Fanteria | Scudieri | Fanti della Lega | Guerrieri del clan | Fanteria regia |
| Picchieri | Lancieri feudali | Picchieri comunali | Lance di frassino | Picchieri regi |
| Arcieri | Balestrieri | Balestrieri comunali | Arcieri lunghi | Arcieri regi |
| Cavalleria | Cavalieri del Grifone | Cavalieri cittadini | Cacciatori a cavallo | Cavalleria regia |
| **Tier 4 (speciale)** | **Cavalieri corazzati** | **Guardia del Carroccio** | **Veterani dell'arco** | **Compagnia d'arme** |
| Archetipo della speciale | cavalleria | fanteria | arcieri | picchieri |
| Abilità (M2) | Carica a cuneo | Muro di scudi | Pioggia di frecce | Requisizione (reddito extra dagli estrattori) |

### 7.1 Ordine del Grifone (cavalleria)

Ordine cavalleresco feudale: pochi, costosi, decisivi.
- Cavalleria: danno di carica +25%, velocità +10%, costo in oro −15%.
- Fanteria pesante: vita −5%.
- Vassalli feudali: nessun bonus di cibo (era +5%, poi +2%: con l'IA che spende tutte le risorse valeva un esercito più grande; con +2% il Grifone vinceva il 56% di 864 partite, senza bonus il 48,8%).
- Cavalleggeri dell'Ordine già al tier 1 (la scuderia si costruisce dal tier 1 per tutti, ma le altre civiltà hanno la cavalleria leggera al tier 2).
- **Cavalieri corazzati** (tier 4): 60 cavalieri, vita 260, danno 26, carica +160%, velocità 7,6. Costo 220 cibo / 200 oro.
- Gioco tipico: schermo leggero di fanteria, colpi di maglio con la cavalleria sui fianchi e sulle retrovie. Senza cavalleria al tier 1 il Grifone vinceva il 12% delle partite: per questo i cavalleggeri arrivano subito.

### 7.2 Lega dei Liberi Comuni (fanteria)

Città libere che armano le proprie milizie.
- Fanteria pesante e picchieri: vita +3%. Fanteria leggera, pesante e picchieri: reggimenti +20% soldati, con lo stesso costo e lo stesso tempo per soldato.
- Fanteria leggera, pesante e picchieri: costo −3%.
- Tempo di addestramento −3% (conta poco: la produzione è limitata dal reddito, non dagli edifici).
- Cavalleria: danno −20%, costo +20%.
- **Guardia del Carroccio** (tier 4): 240 fanti scelti, vita 140, danno 15, +30% contro cavalleria. Costo 220 cibo / 40 legno / 160 oro.
- Gioco tipico: linee profonde e compatte che avanzano giacimento per giacimento e non si rompono.

### 7.3 Clan di Selvascura (arcieri)

Clan delle foreste, cacciatori e arcieri.
- Arcieri: portata +25%, cadenza +15%, dispersione −30%, reggimenti +25% soldati allo stesso costo (ogni arciere costa e si addestra il 20% in meno).
- Tiratori (arcieri, balestrieri, arcieri a cavallo): danno a distanza +10%.
- Produzione di legname +20%.
- Fanteria e picchieri: danno −5%. Cavalleria: vita −20%.
- **Veterani dell'arco** (tier 4): 180 arcieri, danno 13, gittata 125 m, cadenza 2,4 s, dispersione minima. Costo 200 cibo / 180 legno / 40 oro.
- Gioco tipico: logorare a distanza, cedere terreno, colpire chi insegue.

### 7.4 Corona di Aldria (polivalente)

Regno centralizzato, nessuna punta ma nessun buco.
- Nessun modificatore di classe e nessun bonus economico. Fino a dicembre 2026 aveva produzione +3% e mantenimento −10%: a parità di reddito voleva dire un esercito più grande del 10–15%, e con l'IA che spende tutte le risorse Aldria vinceva l'81% delle partite decise.
- **Compagnia d'arme** (tier 4): 200 uomini d'arme con alabarda, vita 135, danno 15, +80% contro cavalleria. Costo 210 cibo / 50 legno / 160 oro.
- Gioco tipico: eserciti misti, adattamento all'avversario.

## 8. Comandi

> **Addestramento e reggimenti (implementato nel nucleo).** I centri di addestramento (Municipio, Caserma, Tiro con l'arco, Scuderia, Laboratorio d'assedio e Castello, ognuno per le sue classi) addestrano **unità singole**, una alla volta, ciascuna con la propria coda. Una unità costa il costo del reggimento diviso i suoi soldati e si addestra nel tempo del reggimento diviso i suoi soldati (stessa resa complessiva: più caserme addestrano in parallelo). Il costo si paga unità per unità, quando comincia l'addestramento. Le unità finite restano nel **gruppo** della squadra, per classe, e consumano mantenimento. **I reggimenti nascono solo da un gruppo**: comando *Raggruppa* con almeno 3 unità (o il reggimento intero, se più piccolo; al massimo un reggimento pieno), oppure raggruppamento automatico quando il gruppo di una classe raggiunge un reggimento pieno (acceso per le squadre dell'IA). Ogni edificio ha la sua **autoproduzione**: una classe addestrata di continuo, una unità alla volta, finché non si spegne o mancano le risorse. Il comando *Recluta* mette in coda al Municipio le unità di un reggimento intero; anche l'IA recluta così.


Ogni azione del giocatore diventa un `GameCommand` del nucleo, applicato tra un passo di simulazione e l'altro (le stesse funzioni che usa l'IA).

| Azione | Comando nel gioco | Nel nucleo |
|---|---|---|
| Selezione | clic sinistro su un reggimento o un edificio; riquadro trascinando; Maiusc aggiunge; doppio clic: tutti i reggimenti della stessa classe in vista | — |
| Movimento | clic destro: i reggimenti selezionati si muovono **in armata**, mantenendo la disposizione relativa e marciando alla velocità del più lento (disposizioni sparse oltre 120 m si stringono) | `Move` |
| Attacco | clic destro su un reggimento o un edificio nemico | `Attack`, `AttackBuilding` |
| Fronte | clic destro trascinato: i reggimenti si affiancano sulla linea nell'ordine in cui stavano, fronte perpendicolare verso cui si avanzava | `Line` |
| Formazione | pulsanti Linea, Colonna, Quadrato, Cuneo, Ordine sparso nel pannello del reggimento (attivi se almeno un reggimento selezionato può assumerla; il pallino segna quella di tutti) | `Formation` |
| Pattuglia, tieni, fermati | Ctrl+destro; H; X | `Patrol`, `Hold`, `Stop` |
| Unisci | M: il primo reggimento selezionato assorbe gli altri della stessa classe entro 80 m, fino al reggimento pieno | `Merge` |
| Gruppi | Ctrl+1…9 salva, 1…9 richiama (due volte: centra la telecamera) | — |
| Costruzione | pannello a sinistra, poi clic sul terreno (Maiusc: più edifici); segherie e miniere si agganciano al giacimento libero più vicino; anteprima verde o rossa | `Build` |
| Addestramento | pannello dell'edificio: clic per una unità, Maiusc+clic per un reggimento intero; annulla l'ultima o svuota la coda (rimborso dell'unità in corso); autoproduzione | `Train`, `CancelTrain`, `AutoProduce` |
| Reggimenti | pannello «Reclute»: «Forma» raggruppa le unità pronte (almeno 3), oppure raggruppamento automatico | `Group`, `AutoGroup` |
| Punto di raduno | edificio selezionato, clic destro sul terreno: i reggimenti appena formati ci vanno da soli | `Rally` |
| Demolizione | pulsante o Canc, con conferma: un cantiere rende il 75% del costo, un edificio finito niente; il Municipio non si demolisce | `Demolish` |
| Evoluzione, ricerca, commercio | pannello del Municipio, del Fabbro, dell'Università e degli edifici con tecnologie | `UpgradeTier`, `Research`, `ResearchTech`, `Trade`, `UpgradeExtractor` |
| Telecamera | WASD o frecce, rotella per lo zoom, Q/E per ruotare, tasto centrale per trascinare, clic sulla minimappa | — |
| Pausa / velocità | P, + e − (×0,5–×8); Esc menu; F1 aiuto; F2 nebbia | — |

Da lontano (oltre 420 m dalla telecamera) ogni blocco di figure diventa un parallelepipedo del colore di squadra; gli stendardi restano visibili a ogni distanza.

## 9. IA

- **Prototipo**: a regole. Economia: fattorie dietro al Municipio quando il cibo netto scende sotto una soglia, estrattori sui giacimenti dove un proprio reggimento (≥ 2 unità) è vicino, evoluzione del Municipio con almeno 3 + 2 × tier reggimenti, altrimenti reclutamento secondo la composizione preferita della civiltà (nessun limite al numero di reggimenti). Dal prototipo 2: composizione adattiva (le classi che contrastano l'esercito e le fortificazioni nemiche pesano di più; il fattore di adattamento cresce da Facile a Difficile), forze distaccate su più giacimenti (gruppi da 3 reggimenti) e ondate d'assalto coordinate (raduno e partenza insieme), miglioramento degli estrattori.
- **Strategia**: l'obiettivo è il giacimento libero o nemico più conveniente (valore meno distanza meno forze nemiche vicine); con superiorità di almeno 1,3 volte e 400 uomini (25 unità) marcia sul Municipio nemico. Difende il Municipio se minacciato. **Pressione nel tempo**: da un istante che dipende dal livello (Facile 720 s, Media 420 s, Difficile 300 s; fino a dicembre 2026 900, 600 e 420 s) la superiorità richiesta e la forza minima calano gradualmente, a pieno effetto dopo 300 s (prima 600 s). L'ondata parte quando al punto di raccolta c'è il 70% dei reggimenti impegnati o dopo 150 s di attesa. **Tregua per i principianti**: Facile non assalta il Municipio prima di 900 s. Misura con `VexillumTool idlecheck` (giocatore umano fermo, 4 civiltà × 6 mappe, primo colpo al Municipio umano, prima della tregua): Facile in mediana a 19,3 minuti ma il caso peggiore a 11,7; Media 7,8 (minimo 6,7); Difficile 7,6 (minimo 6,1). Con la tregua Facile non tocca il Municipio prima di 15 minuti; Media e Difficile restano severi per scelta: chi non fa nulla per 7 minuti perde. **Rinforzi a gruppi**: i reggimenti nati durante un'ondata aspettano al punto di raccolta finché non sono almeno il 30% di quelli impegnati, o 90 s, e partono insieme invece che uno alla volta (anche durante il colpo di grazia).
- **Battaglia campale**: l'IA non costruisce né recluta; ogni reggimento attacca il reggimento nemico visto più vicino e, se non ne vede, marcia verso il reggimento nemico più vicino. Gli edifici non contano: non si possono attaccare né danneggiare, e si vince solo annientando l'esercito. Fino a dicembre 2026 l'IA marciava sul Municipio nemico e attaccava solo con forze locali adeguate: la cavalleria del Grifone, più veloce, aggirava la battaglia e abbatteva il Municipio in 100 s pur avendola persa (117.000 punti vita rimasti contro 420.000 in una battaglia tracciata), e il Grifone vinceva il 98% delle battaglie. **Bilanciamento** (dicembre 2026): in uno scontro già schierato non conta l'economia che in partita pareggia le civiltà, quindi ogni civiltà ha un moltiplicatore del budget valido solo in questa modalità (`CivDefinition.BattleBudget`: Grifone 1,14, Comuni 0,88, Selvascura 0,78, Aldria 1,03). Il numero di reggimenti per classe si calcola sul budget comune e il moltiplicatore cambia solo le unità per reggimento (anche oltre la dimensione normale), così lo schieramento non cambia: prima, con reggimenti interi più uno parziale, ogni reggimento in più spostava tutta la linea e uno 0,6% di budget portava il Grifone dal 42% al 64%. Verifica su 1.152 battaglie (6 mappe, 16 coppie a lati scambiati, 12 semi): Grifone 48,4% [43,7–53,2], Comuni 52,6% [47,7–57,4], Selvascura 46,2% [41,5–51,0], Aldria 52,9% [48,1–57,7]; vantaggio di lato 49,0%; pareggi 6,3%. Restano forti contromosse fra coppie: Aldria batte il Grifone nel 71% delle battaglie decise, il Grifone batte Selvascura nel 68%.
- **Obiettivo**: IA a due livelli. Livello operativo (fronti, priorità dei giacimenti, alture da tenere) e livello tattico (posizionamento, aggiramenti).

- **Nebbia di guerra e scouting.** L'IA non conosce l'esercito nemico per magia: usa la griglia di visione della sezione 4 (raggi, altezza, linea di vista), la stessa della nebbia del giocatore. Ipotesi: terreno, giacimenti e posizioni di partenza sono noti; ciò che va visto sono reggimenti ed edifici nemici. Ogni reggimento nemico visto lascia un avvistamento (classe, soldati, posizione) che scade dopo 150 s; gli edifici visti restano noti. La stima delle forze nemiche, l'adattamento della composizione e la scelta dei giacimenti usano solo questa conoscenza. L'assalto al Municipio parte solo con un avvistamento recente del Municipio nemico (Facile 240 s, Media 180 s, Difficile 120 s), salvo a partita molto lunga. **Esploratori** (dicembre 2026): l'IA addestra dal Municipio un esploratore dopo 25 s (due al livello Difficile); il primo gira tra i punti panoramici della mappa (cime praticabili che dominano i dintorni), la zona del Municipio nemico e i giacimenti della sua metà; il secondo fa da vedetta all'esercito, sul punto panoramico più vicino o 70 m davanti. Scappano quando un nemico combattente si avvicina; se ne muore uno, un altro parte dopo 50 s. Senza esploratori (prima che esca il primo) resta il vecchio ripiego: il reggimento non d'assedio più veloce.
- **Corsie e aggiramenti.** Al lancio di un'ondata l'IA sceglie una corsia: un punto intermedio a frazioni 0,4–0,6 della linea tra il punto di raccolta e il Municipio nemico, con scarti laterali fino a 330 m, raggiungibile e non più lungo di 2,4 volte il percorso diretto. Il costo pesa poco l'allungamento e molto le forze nemiche note vicino al punto, e penalizza la corsia dell'ondata precedente: le ondate si alternano tra il centro e i fianchi. L'ondata marcia prima al punto intermedio (basta che metà dei reggimenti impegnati ci sia) e solo poi attacca il Municipio.
- **Anti-stallo del movimento.** Se i soldati restano indietro oltre 10 m dall'ancora (incastrati dietro un ostacolo) l'ancora aspetta al massimo 6 s e riparte; se il ritardo supera 40 m per 15 s, i soldati lontani oltre 40 m dal loro posto vengono riportati sull'ancora. Prima di questa correzione reggimenti interi restavano in marcia per ore contro i pilastri.
- **Ancore e destinazioni fuori dalle rocce** (dicembre 2026). Il percorso può tagliare lo spigolo di una roccia (il controllo in linea retta campiona ogni 6 m), e un'ancora poteva fermarsi lì dentro: i soldati non la raggiungevano, il ritardo restava a 60 m (oltre la soglia di ripartenza), il recupero dei soldati non poteva metterli su un punto impraticabile e il reggimento restava fermo per sempre. Ora il recupero (dopo 15 s di ritardo oltre 40 m) riporta prima l'ancora sulla cella libera più vicina; una destinazione dentro le rocce diventa il punto libero più vicino, così l'ordine si conclude; lo schieramento della battaglia campale evita le rocce. Sulle Rocce Sparse 23 delle 31 battaglie campali pareggiate su 288 finivano così, con eserciti interi immobili per 450 s. Un primo tentativo che vietava all'ancora di entrare nelle rocce a ogni passo, ricalcolando il percorso a ogni urto, rallentava le partite di 10 volte (45 s invece di 4,5 per 40 minuti di partita) ed è stato scartato.
- **Torri di avvistamento.** Dal tier 2 l'IA costruisce torri (Media 1, Difficile 2, oltre al limite delle torri difensive) dove un proprio reggimento sosta fuori dalla visione di ogni suo edificio, preferendo l'altura: la torre dà 120 m di visione stabile anche quando l'esercito se ne va. Facile non ne costruisce. Il cantiere avanza grazie al reggimento presente. Effetto collaterale misurato: con le torri una parte maggiore delle partite si allunga (su 8 prove da 2 a 4 restano in stallo oltre 8.000 s; con queste partite l'esito cambia molto a ogni piccola modifica, quindi la differenza è incerta).
- **Assalto a un Municipio fortificato.** La superiorità richiesta cresce di 0,1 per ogni torre e 0,5 per un castello visti entro 150 m dal Municipio nemico; a partita lunga la soglia cala al massimo di 0,5 e la forza minima del 50%. Prove dopo la correzione del movimento: su 8 partite sulle mappe vecchie (limite 8.000 s) 6 finiscono, sulle nuove 7 su 8 (limite 6.000 s); gli stalli residui sono Difficile contro Difficile.
- **Adattamento a sé e al nemico.** I pesi di composizione tengono conto delle classi nemiche viste (contromisure) e di ciò che l'IA ha già: quote obiettivo per ruolo (fronte 40%, tiratori 30%, cavalleria 20%, assedio 10%) e potenziamenti del Fabbro già ricercati.
- **Build order.** Ogni civiltà ha un'apertura di 10 passi (fattorie, reclutamenti, evoluzioni), eseguita finché dura: Grifone tier 2 rapido e cavalleria leggera; Comuni massa di fanteria; Selvascura arcieri; Aldria misto. Un passo non riuscito entro 120 s si salta; durante l'apertura fortificazioni, ricerche e miglioramenti sono fermi. Dal dicembre 2026 un passo che aspetta un edificio (fattoria, edificio, o l'edificio di produzione di un reclutamento) mette da parte il suo costo in legno e oro e lascia addestrare il resto: prima fermava tutte le caserme anche per 120 s. Facile esegue 6 passi, Media 8, Difficile tutti; poi segue la logica libera.
- **Spesa delle risorse (dicembre 2026).** Problema segnalato: l'IA accumulava risorse senza adeguare la produzione. Il torneo ora misura le scorte medie (cibo + legno + oro), la quota di edifici di produzione fermi pur potendo pagare un'unità che addestrano e il motivo (riserva per l'evoluzione, coda bloccata, nessun ordine). Cause trovate e correzioni:
  - un passo dell'apertura in attesa fermava tutto l'addestramento fino a 120 s: ora riserva solo il proprio costo (vedi Build order);
  - una sola coda di 2 reggimenti per tutta la squadra: ora un lotto per ogni edificio di produzione, più 1–2 con scorte oltre 1.500 o 3.000 e cibo netto positivo, e un edificio fermo con la coda vuota riceve comunque un lotto;
  - per mettere in coda un lotto serviva il costo del gruppo minimo intero in anticipo: ora bastano 2 unità, il resto si paga man mano;
  - il risparmio per l'evoluzione congelava l'addestramento da subito: ora parte solo con tre quarti del costo in ogni risorsa o dopo 150 s, e la risorsa che manca si compra al commercio con quella in eccesso;
  - nessuna espansione della produzione: con nessun edificio fermo e scorte libere oltre 900 l'IA costruisce un altro edificio di produzione della classe più richiesta (al più 1 + il limite del livello per tipo, uno alla volta);
  - classe scelta solo dalla composizione: ora salgono di priorità le classi che occupano un edificio fermo, e quelle pagate con le risorse in eccesso;
  - fattorie: con legno oltre 350 sopra le riserve e cibo sotto 800 l'obiettivo di fattorie si triplica;
  - commercio (dal tier 2, non Facile): fino a 2 scambi per turno dalla risorsa più abbondante (oltre 600 sopra le riserve) alla più scarsa (sotto 200);
  - resti delle ondate: i reggimenti sotto metà effettivo della stessa classe, fuori combattimento ed entro 80 m si fondono (comando Unisci).
  Esito (288 partite, senza tetto, 16 uomini per unità): scorte medie 669 contro 2.236 del prototipo precedente. Gli edifici fermi pur potendo pagare un'unità sono il 54%: 31 punti per la riserva dell'evoluzione (voluta: si risparmia per il tier), 23 senza ordini (soprattutto il Municipio, che addestra solo fanteria leggera, e il laboratorio d'assedio fermo per il limite del 15% di macchine d'assedio), 0 per code bloccate. Il limite reale della produzione è il reddito: cibo e legno si consumano quasi a zero per gran parte della partita.
- **Colpo di grazia.** Un Municipio nemico visto sotto il 30% dei punti vita si attacca anche con forze pari a 0,6 volte quelle nemiche e metà della forza minima; l'ondata parte quando al punto di raccolta c'è il 40% dei reggimenti (o dopo 60 s), va diritta senza corsia d'aggiramento. Fino a dicembre 2026 i rinforzi del colpo di grazia partivano subito, uno alla volta: un filo di reggimenti da 1–9 unità teneva impegnata la difesa nemica senza raggiungere il Municipio, che in una partita tracciata è rimasto a 158 punti vita per 700 s; ora partono a gruppi come nelle altre ondate. Con queste regole un Municipio sceso sotto metà vita cade in una mediana di 12 s (vedi 11.1).
- **Strategie apprese (auto-gioco).** Il comando `VexillumTool evolve --gens N --pop P --dir strategies --core game/Assets/Vexillum/Core/Sim` è una ricerca evolutiva, non una rete neurale: per ogni civiltà una popolazione di strategie (apertura come testo `F2 R8x3 T2 B8x1…`, moltiplicatore della soglia d'assalto, torri di avvistamento extra) gioca a livello Media contro i campioni delle altre civiltà su mappe diverse; la fitness è la media dei risultati (vittoria 1 più bonus velocità, pareggio 0,4, sconfitta ≈0). Le due migliori sopravvivono e generano mutanti (conteggi, classi valide per il tier, passi inseriti/tolti/scambiati, parametri). Ogni campione nuovo resta nell'archivio (`strategies/library.json`, riepilogo in `strategies/HALL_OF_FAME.md`) e il campione di ogni civiltà finisce in `StrategyLibraryData.cs`, che l'IA usa quando non è imposto uno stile (`SimSettings.StyleA/B` o `GenomeA/B`). Con un'apertura appresa Media e Difficile eseguono tutti i passi; Facile resta a 6. I punteggi non sono confrontabili tra generazioni perché gli avversari cambiano. Prima esecuzione (4 generazioni, popolazione 6): negli specchi (stessa civiltà, appresa contro apertura base, 24 partite su 3 mappe, entrambi i lati) l'appresa vince 11, perde 8, 5 pareggi per tempo: miglioramento modesto, entro il rumore. Servono più generazioni e più partite per cella. Torneo precedente degli stili base (240 partite): migliori Aldria stile 0 (0,75), Comuni stile 0 (0,67), Selvascura stile 1 (0,62), Grifone stile 3 (0,58).
- **Reclutamento visibile.** Ogni unità addestrata compare nell'edificio che l'ha prodotta e raggiunge il **reggimento in formazione** della sua classe, davanti al Municipio: il blocco cresce un soldato alla volta, senza che centinaia di soldati compaiano di colpo. Quando raggiunge la dimensione piena si scioglie dalla formazione e diventa un reggimento comandabile (raggruppamento automatico dell'IA); un giocatore può raggruppare prima almeno 3 unità con il comando Gruppo, che stacca un reggimento dal blocco. L'IA non comanda i reggimenti in formazione e non li conta come esercito. Test: nessun reggimento cresce di più di 3 soldati per passo e nessuno nasce intero in una partita di 400 s.
- **Granai e territorio.** Una fattoria produce cibo solo se è entro 55 m da un granaio completo (o dal Municipio) che ne serve al massimo 6; le fattorie oltre il limite o senza granaio non producono, e non si possono costruire fuori dalla portata di un granaio con un posto libero. Il granaio (tier 1, 120 legno, 50 s, 2.500 punti vita, massimo 5 per squadra) è un edificio come gli altri: lontano dal Municipio il cantiere avanza solo con un reggimento presente, e se viene distrutto le fattorie attorno smettono di produrre finché non ne ha un altro. Così il cibo, cioè il tetto dell'esercito, si ottiene controllando territorio. L'IA costruisce il primo granaio quando il Municipio ha le fattorie al completo, a 70–100 m dietro il Municipio, verso i giacimenti della propria metà; 
- **Incursioni.** Fattorie (800 punti vita, 60 legno, 30 s di costruzione) e granai (2.500 punti vita, 120 legno, 50 s) si distruggono e non si ricostruiscono all'istante: così un'incursione costa al nemico cibo, legno e tempo. L'IA ha squadre d'incursione (Media 1, Difficile 2, Facile nessuna; dopo 240 s): i reggimenti non d'assedio più grandi con velocità ≥ 3,9 m/s (fanteria leggera e cavalleria) vanno contro i granai nemici noti, poi le fattorie, scegliendo il bersaglio più vicino e meno presidiato (si evitano i bersagli con forze nemiche note oltre 1,2 volte le proprie); se il Municipio è minacciato tornano alla difesa. Gli incursori non fanno parte dell'ondata d'assalto. In 4 partite di prova (4.000 s, Media contro Difficile) sono state distrutte da 2 a 12 fattorie e fino a 2 granai per squadra.

- **Reggimenti da gruppi di unità.** Si addestrano solo unità singole; il reggimento si forma dopo, raggruppando le unità radunate. L'IA mette in coda lotti di unità grandi quanto le scorte permettono (almeno 3, al massimo un reggimento pieno); le unità si pagano una per una quando parte il loro addestramento, quindi per mettere in coda un lotto all'IA basta poterne pagare due; quando il lotto di una classe è finito e le unità radunate sono almeno 3, diventano un reggimento (a dimensione piena si raggruppano subito). I reggimenti dell'IA hanno quindi dimensioni diverse (da 3 unità al reggimento pieno). Il giocatore raggruppa quando vuole con il comando Gruppo (almeno 3 unità).
- **Correzioni contro gli stalli (diagnosi con `VexillumTool timeline`).** Il comando stampa ogni 100 s soldati, reggimenti, soldati in combattimento, tier, scorte, cibo netto, punti vita dei Municipi, distanza media dal Municipio nemico, obiettivo e ondata (con `--dump T` l'elenco dei reggimenti all'istante T), e a fine partita il legno speso per voce. Cosa è emerso e cosa è cambiato:
  - *Evoluzione bloccata*: l'addestramento a unità singole pagava unità per unità anche mentre l'IA risparmiava per il tier, e le scorte non arrivavano mai al costo. Ora, mentre risparmia, l'IA fissa una **riserva** (`SimTeam.ReserveFood/Wood/Gold`) sotto cui l'addestramento non scende, e recluta solo classi che non intaccano le risorse riservate.
  - *Legno*: è la risorsa che serve a tutto (circa il 70% va in unità, il resto in edifici ed evoluzioni). Con meno segherie che miniere, i giacimenti di legno valgono di più nella scelta degli obiettivi. Aumentare la resa del legno (prova con Municipio 1,2 e segheria 0,65) allungava le partite ed è stato scartato.
  - *Cibo fermo*: con scorte sopra 1.500 o 3.000 e cibo netto positivo l'IA tiene in coda più unità (1 o 2 reggimenti equivalenti in più); con cibo netto negativo e meno di 5 minuti di scorte non ne avvia di nuovi (prima un esercito cresciuto troppo moriva di fame).
  - *Ondate che non arrivano*: i reggimenti nati durante un'ondata restavano al punto di raccolta finché l'ondata non era distrutta; ora la raggiungono. Un'ondata che in 10 minuti non scalfisce il Municipio nemico si chiude e si riparte dal raduno.
  - *Assedio in eccesso*: le armi d'assedio (poche macchine per reggimento; oggi una sola) contate a reggimenti si moltiplicavano (fino a 15 baliste su 33 reggimenti); tetto al 15% dei reggimenti, almeno 2.
  - Effetto su 16 partite di prova (6 mappe, tutte le civiltà, Facile/Media/Difficile, limite 6.000 s): prima 14 finite, dopo 16, con durate tra 530 e 4.950 s (mediana circa 1.430 s).
  - Le strategie apprese prima di granai, incursioni e queste correzioni sono in `strategies/archivio-v1/`; l'archivio corrente è stato rifatto da zero con 4 generazioni (popolazione 6, 144 partite per generazione). Con i campioni nuovi, sulle stesse 16 partite di prova ne finiscono 15.
  - `VexillumTool sample ... --interval S` campiona il replay ogni S secondi (predefinito 0,5): i replay dell'artifact usano 1–1,5 s per restare sotto i limiti di dimensione.

## 10. Replay

Ogni partita registra automaticamente un replay leggibile **senza il gioco installato**, con un visualizzatore web separato (`replay-viewer/`).
- Il replay è a **istantanee** (posizioni e stato a intervalli regolari), non a comandi. Un replay a comandi richiederebbe di rieseguire la simulazione, cioè avere il motore nel visualizzatore e una simulazione deterministica identica su tutte le piattaforme; con la fisica in virgola mobile compilata da Burst non è garantito.
- Il formato è specificato in [`REPLAY_FORMAT.md`](REPLAY_FORMAT.md).
- Usi: rivedere le partite dal telefono, analisi post-partita (andamento delle forze, territorio, perdite), bilanciamento, debug, in futuro condivisione e commento.

## 10.1 Multigiocatore 1 contro 1 (progetto)

Il simulatore è deterministico a passo fisso e produce un hash di stato: si presta al **lockstep**. Ogni giocatore invia solo i propri comandi (ordini, reclutamenti, costruzioni) etichettati con il passo di esecuzione; tutti i client simulano la stessa partita e confrontano l'hash di tanto in tanto per rilevare le divergenze. Servono: un livello di comandi serializzabili (oggi l'IA modifica lo stato direttamente), un relay semplice o peer-to-peer, la nebbia per giocatore (riuso del modulo di visione) e una lobby. Da decidere dopo che l'utente avrà giocato il prototipo.

## 11. Architettura tecnica

- **Motore**: Unity 6.3 LTS, senza pacchetti DOTS (dicembre 2026: con 16 uomini per unità le unità in campo sono al più qualche centinaio per parte e il simulatore in C# puro sta 20 volte sotto il budget, quindi Entities e Burst non servono più). Pacchetti: Input System e moduli standard.
- **Simulazione**: il gioco esegue lo stesso `Core/Sim/SimMatch` dello strumento a riga di comando, a passo fisso di 0,1 s, nel thread principale (`Runtime/Match/GameSession`). Soldati in array paralleli con posizione 2D sul piano, altezza e pendenza lette dal campo di altezze della mappa, griglia spaziale per vicini e bersagli, frecce balistiche. Gli ordini del giocatore diventano `GameCommand` applicati tra un passo e l'altro; la squadra del giocatore ha `SimSettings.HumanA` (l'IA non la comanda e i suoi gruppi non si raggruppano da soli).
- **Rendering**: GPU instancing a lotti (`Graphics.RenderMeshInstanced`) con mesh e materiali generati da codice; posizioni dei soldati interpolate tra gli ultimi due passi; un'unità simulata è un blocco di 4×4 figure (16 uomini), un parallelepipedo da lontano; le armi d'assedio sono una macchina con quattro serventi. Terreno come mesh della griglia di altezze con una texture calcolata (altezza, pendenza, zone impraticabili) che porta anche la nebbia di guerra: mai visto scuro, visto velato, in vista pieno colore; i nemici si vedono solo nel raggio di visione dei propri reggimenti ed edifici (le stesse regole dell'IA), gli edifici nemici restano noti una volta visti. Interfaccia in IMGUI.
- **Replay**: il gioco registra con `MatchRecorder`, lo stesso registratore dello strumento (file identici byte per byte a parità di partita).
- **Percorsi**: A* su griglia da 20 m per reggimento (zone impraticabili, costo per pendenza), ripianificato ogni 3 s o se il bersaglio si sposta di oltre 25 m; i soldati seguono l'ancora della formazione e scivolano lungo le pareti. Da M1 *flow field* per le masse.
- **Determinismo e multiplayer**: il multiplayer lockstep richiederebbe aritmetica a virgola fissa. Decisione da prendere entro M3; il replay a istantanee ne è indipendente.
- **Budget**: frame da 16 ms; simulazione delle unità in campo (in un 1 contro 1 al massimo circa 850 nel torneo di prova) entro 4 ms, rendering entro 4 ms su PC di fascia media (obiettivi da misurare con il Profiler). Il simulatore headless, a passo fisso di 0,1 s, gioca un torneo di 288 partite (fino a 100 minuti di gioco ciascuna) in circa 3 minuti su 4 core; con la scala precedente ne servivano 22. Misura del simulatore (comando `VexillumTool perf`, un thread, IA compresa, due partite intere): 0,1 ms per passo in media e 0,19 ms nel minuto attorno al picco di 568 unità, cioè circa 20 volte sotto il budget; restano picchi isolati di 3–7 ms (un passo su mille) e 14 ms al primo passo.

### 11.1 Simulatore e bilanciamento

Le regole vivono una volta sola, nel simulatore `game/Assets/Vexillum/Core/Sim` (C# puro, senza Unity, a passo fisso di 0,1 s): lo stesso codice gira nel gioco e nello strumento, che lo usa per giocare migliaia di partite IA contro IA da riga di comando (fino al 5 dicembre 2026 il gioco aveva una seconda copia delle regole in sistemi ECS, ora rimossa):

```sh
dotnet VexillumTool.dll balance --mode both --games 30 --map all --save-dir anomalie
```

- Ogni coppia di civiltà (compresi gli specchi) si gioca su ogni seme a lati scambiati, per eliminare il vantaggio di posizione.
- Il rapporto riporta tassi di vittoria con intervallo di confidenza al 95%, vantaggio di lato, durata, pareggi per tempo e l'efficienza per classe (danno per reggimento, perdite, danno per 100 risorse).
- Le partite con esiti estremi o in stallo vengono rigiocate e salvate in replay per guardarle nel visualizzatore.
- Opzioni della modalità partita: `--cap S` (limite di tempo, predefinito 6000 s: oltre è pareggio), `--level facile|media|difficile`, `--order "F2 R8x4 …"` (stessa apertura per tutte le civiltà, per separare le statistiche delle civiltà dalla qualità delle strategie apprese), `--csv`. Il rapporto riporta anche la durata per civiltà e, per ogni tecnologia, quante squadre l'avevano a fine partita e quanto hanno vinto.
- Il seme (`Seed`) entra nel generatore a hash della simulazione: fino a dicembre 2026 non entrava, e partite con semi diversi erano identiche (i tornei "a 3 semi" erano la stessa partita ripetuta tre volte).
- **Taratura di dicembre 2026** (IA Media contro Media, 6 mappe, ogni coppia a lati scambiati, 288 partite per prova, limite 6000 s). Partenza: Grifone 12%, Selvascura 40%, Aldria 74%, Comuni 74% di vittorie nelle partite decise. Cause trovate, in ordine di peso: (1) con l'addestramento a unità singole un reggimento più grande vuol dire unità più economiche e più rapide da addestrare, quindi i reggimenti +20% dei Comuni erano uno sconto del 17% e un'accelerazione del 33%; (2) le strategie apprese non erano alla pari: con la stessa apertura per tutti i Comuni erano anzi i più deboli (39%), quindi la ricerca evolutiva ora prova anche le aperture campioni delle altre civiltà ("migranti"); (3) la fanteria leggera rendeva per risorsa circa 1,7 volte ogni altra classe e la cavalleria circa un terzo della fanteria, quindi una civiltà che spende in cavalleria (Grifone) perdeva comunque; (4) il seme non cambiava la partita. Correzioni: costo e tempo per soldato indipendenti dalla dimensione del reggimento (Comuni); Comuni con vita +10% solo a fanteria pesante e picchieri e addestramento −10%; Aldria produzione +3% e mantenimento −10%; Selvascura tiratori +10% di danno; Grifone cavalleggeri e scuderia al tier 1, cibo +5%, senza mantenimento extra dei cavalli, fanteria pesante −5% di vita; cavalleria leggera 85/0/40, pesante 110/0/80, arcieri a cavallo 80/60/50; fanteria leggera 100/0/35; turni dell'IA alternati tra le squadre. Esito: Grifone 45%, Selvascura 46%, Aldria 51%, Comuni 59% (intervalli al 95% di circa ±10 punti, tutti compatibili con il 50% tranne il margine superiore dei Comuni); vantaggio di lato 47,5%; durata media 2.309 s; pareggi per tempo 11,5% (erano 4% all'inizio: con civiltà alla pari e difese tardive più forti le partite al tier 4 si chiudono meno). Le strategie in archivio sono state apprese prima degli ultimi due ritocchi ai costi.
- **Scala ridotta e spesa delle risorse (dicembre 2026)**, stesso torneo (288 partite, IA Media, limite 6.000 s), 16 uomini per unità, nessun tetto, prima della nuova taratura: pareggi per tempo 20,5% (erano 11,5%; con 4 uomini per unità e tetto di 800 erano il 31%); unità in campo al picco 361 in media, 844 al massimo (prima 5.203 soldati in media, 8.638 al massimo); calcolo dell'intero torneo circa 3 minuti contro 22. Civiltà: Grifone 45%, Selvascura 43%, Comuni 32%, Aldria 81%.
- **Taratura con la nuova scala (dicembre 2026).** Con la stessa apertura per tutte le civiltà (`--order`) Aldria vinceva ancora il 77% e i Comuni il 25%: la causa era nelle civiltà, non nelle strategie apprese. Togliendo ad Aldria produzione +3% e mantenimento −10% scendeva al 52%: ora che l'IA spende tutto, un bonus economico vale un esercito più grande in proporzione, e negli scontri di massa il vantaggio numerico pesa più che linearmente. Emergeva allora il Grifone (62%, con cibo +5%), mentre i Comuni restavano deboli perché il loro −10% sul tempo di addestramento non conta quando la produzione è limitata dal reddito. Correzioni: Aldria senza bonus economici; Grifone cibo +2%; Comuni fanteria −12% di costo. Inoltre le macchine d'assedio, che con la nuova scala sono reggimenti da una sola unità, non si costruivano quasi più (circa 15 mangani per civiltà ogni 288 partite contro circa 380 con la scala precedente), perché l'IA chiedeva di poterne pagare due in anticipo, cioè il legno di due reggimenti: ora per le classi da una sola unità ne basta una (in 864 partite 610 arieti, 859 mangani, 536 baliste in tutto). Verifica su 864 partite (semi 1000–1008): Grifone 50,4%, Comuni 48,6%, Selvascura 50,2%, Aldria 50,8% (intervalli al 95% di circa ±6 punti, tutti compatibili con il 50%); scontri diretti fra 44,6% e 55,4%; vantaggio di lato 52,6% (per mappa al massimo 62 vittorie contro 49 su Rocce sparse); durata media 3.651 s; tier 4 nel 65% delle squadre; unità in campo al picco 347 in media, 893 al massimo. Problema aperto: pareggi per tempo al 24% (erano 11,5% prima della nuova scala); nelle partite pareggiate gli eserciti si logorano a metà mappa e i Municipi restano per lo più intatti; tra varianti quasi identiche dell'IA il tasso oscilla di 5–10 punti. Le strategie in archivio sono state apprese prima di questi cambiamenti; le aperture delle quattro civiltà sono quasi uguali, quindi pesano poco sul risultato.
- **Verifiche di dicembre 2026.** Livelli dell'IA (`VexillumTool levels --levels X,Y`: 6 mappe, tutte le 16 coppie ordinate di civiltà, livelli scambiati fra i lati, 192 partite per confronto): Difficile batte Media nel 64% delle partite decise [56–71%] con il 22% di pareggi; Media batte Facile nel 68% [61–75%]; Difficile batte Facile nell'80% [74–85%]. L'ordine è giusto, ma lo scarto è piccolo: Facile vince ancora una partita su cinque contro Difficile. Tornei a livello unico (96 partite): Difficile 20,8% di pareggi, civiltà fra il 41% e il 62% (intervalli di ±15 punti, compatibili con il 50%); Facile 17,7% di pareggi, civiltà fra il 43% e il 56%, scorte medie 2.535 (Facile non commercia e tiene una sola coda). Determinismo: le stesse 16 partite danno risultati identici con 1 e con 4 thread. Replay: i lettori C# e JavaScript danno la stessa impronta su 9 replay (il confronto ora usa i millesimi di secondo troncati: con due decimali i tempi a metà, come 4.280,625 s, si arrotondavano diversamente nei due linguaggi); il visualizzatore apre una partita di 92 minuti senza errori. Trovati e corretti: il visualizzatore compilato (`dist/`) non riconosceva gli edifici 10–13 (tiro con l'arco, scuderia, laboratorio d'assedio, università), perché non era stato ricompilato dopo l'ultima modifica ai sorgenti; i replay d'esempio erano della scala precedente (fino a 5.600 soldati) e sono stati rigenerati (ora 0,6–5 MB invece di 2–11 MB). Battaglia campale (288 partite): Grifone 100%, Aldria 66%, Selvascura 18%, Comuni 17%; prima della nuova scala Grifone 83%, Aldria 67%, Comuni 44%, Selvascura 6%. Gli eserciti avevano lo stesso numero di reggimenti ma non lo stesso costo. Dopo la correzione (stesso budget, 300 risorse per reggimento; le classi fanteria leggera e assedio, prima dimenticate nello schieramento, ora hanno il loro posto: fanti davanti, tiratori dietro, cavalleria sui fianchi, assedio in fondo; il costo schierato resta entro il 2% del budget) il risultato non cambia: Grifone 98,1%, Aldria 65,7%, Selvascura 36,1%, Comuni 0%; con la stessa composizione per tutti (`--same-mix`) Grifone 93,5%, Aldria 64,8%, Selvascura 30,8%, Comuni 10,3%.
- **Ritmo delle partite (5 dicembre 2026).** Punto di partenza (288 partite, IA Media, limite 6.000 s): 22,9% di pareggi per tempo, mediana delle partite decise 2.712 s (45 minuti). Nei pareggi gli eserciti si logoravano a metà mappa e le ondate arrivavano sgranate. Cambiamenti: pressione dell'IA che cresce in 300 s invece di 600; rinforzi che partono a gruppi (vedi 9); colpo di grazia diretto, senza corsia, con soglia di partenza più bassa. Provato e scartato: Municipio a 15.000 punti vita (pareggi 18,4%, ma il Grifone saliva al 64%). Esito su 864 partite (semi 1000–1008, 6 mappe, 16 coppie a lati scambiati): pareggi per tempo 24,8%; partite decise con mediana 1.995 s (33 minuti), il 34% sotto i 25 minuti e il 52% sotto i 35; tier 2, 3 e 4 in mediana a 630, 1.320 e 2.280 s; il Municipio che cade subisce il primo danno in mediana a 1.430 s, scende sotto metà a 1.800 s e cade a 1.995 s (12 s da metà vita alla caduta, prima l'ultimo colpo poteva mancare per centinaia di secondi). Nei pareggi 206 Municipi su 214 sono stati colpiti e 103 sono scesi sotto metà: le partite non sono più ferme, ma l'obiettivo di 15–25 minuti non è raggiunto. I pareggi vengono soprattutto dagli scontri fra IA uguali: tra livelli diversi sono il 5% (Difficile contro Facile) e negli specchi 18–21%.
- **Ritmo, seconda tornata (5 dicembre 2026, sera).** Stesse 864 partite. Cambiamenti: pressione anticipata (Facile 720 s, Media 420 s, Difficile 300 s), raduno dell'ondata fino a 150 s, rinforzi a gruppi anche nel colpo di grazia, simmetria dei lati (vedi sotto), Municipio a 10.000 punti vita. Il Municipio a 15.000, con la simmetria, dava pareggi per tempo 22,5–23,3% e mediana delle partite decise 2.215 s (37 minuti): in una partita tracciata il Municipio restava a 158 punti vita su 15.000 per 700 s, con un filo di reggimenti da 1–9 unità che partivano uno alla volta e morivano contro la difesa. Con 10.000: pareggi 16,9%, mediana 2.033 s (34 minuti), il 30% sotto i 25 minuti e il 52% sotto i 35; primo danno al Municipio che cade in mediana a 1.530 s, caduta 76 s dopo il primo danno (erano 260 s con 15.000): un giocatore umano ha meno tempo per reagire a un assalto. Civiltà: Grifone 56,3% [50,4–62,0], Comuni 50,0% [44,0–56,0], Aldria 47,8% [41,9–53,7], Selvascura 45,5% [39,5–51,6]; vantaggio di lato 48,6%. Il limite rimane il primo assalto: l'IA Media colpisce il Municipio nemico in mediana a 25 minuti, dopo il tier 2, e finché non attacca prima l'obiettivo di 15–25 minuti non si raggiunge.
- **Taratura finale (5 dicembre 2026)**, stesse 864 partite: con l'IA più decisa il Grifone (cibo +2%) vinceva il 56,0% [49,9–61,9]; senza bonus di cibo: Grifone 48,8% [42,6–55,0], Comuni 51,8% [45,6–57,9], Selvascura 49,8% [43,6–56,0], Aldria 49,6% [43,3–55,8]; scontri diretti fra 42,9% e 57,1% (Comuni contro Grifone il più sbilanciato); vantaggio di lato 52,5%.
- **Simmetria dei lati (dicembre 2026).** Nei tornei la squadra 0 (a ovest) vinceva il 57% delle partite decise e il 57–59% degli scontri speculari (stessa civiltà), su due tornei da 864 partite. L'ordine di decisione dell'IA era già alternato a ogni passo; la causa erano le scelte laterali. Le mappe sono speculari rispetto a x = 0, ma ogni "destra" (`Formation.Right`) e ogni ricerca di posto ad angoli alternati girava nello stesso verso per entrambe le squadre, cioè era una rotazione e non uno specchio: la squadra 0 metteva il primo edificio, la prima fattoria, il primo candidato di corsia e lo schieramento della battaglia campale a sud, la squadra 1 a nord. Allo stesso modo il pathfinding (A* e cella libera più vicina) a parità di costo sceglieva sempre la cella più a ovest, verso casa per una squadra e verso il nemico per l'altra. Ora `SideOf`/`Hand` danno alla squadra a est lo specchio delle scelte di quella a ovest, e la griglia di navigazione della squadra a est rompe i pareggi verso est. Esito (864 partite): vantaggio di lato 48,8%. Effetto collaterale: gli scontri tra IA uguali sono più equilibrati e i pareggi per tempo sono saliti dal 17,6% al 22,5%, con mediana delle partite decise da 28 a 37 minuti: parte della "decisività" precedente veniva dal vantaggio di lato.
- **Edifici e assedio (5 dicembre 2026, notte).** Richiesta: il Municipio deve cadere in fretta sotto le armi d'assedio, mentre le altre unità devono faticare molto contro gli edifici. Ora fanteria, tiratori e cavalleria fanno il 4% del danno agli edifici (`GameRules.NonSiegeBuildingMul`, in mischia e a distanza); ariete e mangano restano come prima (ariete ×8, mangano ×5). Prima un reggimento di fanteria pesante, con 2.000 danni/s di mischia ×0,5 contro gli edifici, faceva più di un ariete (120 × 0,5 × 8). Misura (un reggimento contro un Municipio da 10.000 punti vita): l'ariete è nell'ordine di 10.000 in 60 s, la fanteria pesante meno di un terzo. Contro un giocatore fermo (`idlecheck`) il primo colpo resta a 7,8–8,0 minuti (Media, Difficile) ma il Municipio cade in mediana a 12,9 e 12,6. Cambiamenti all'IA: dal tier 2 tiene almeno 24 unità d'assedio o il 30% dei suoi soldati; gli arieti dell'assalto vanno diritti al Municipio, ma prima le torri e i castelli entro 200 m dal Municipio nemico (difese statiche), con la fanteria che si ferma a 125–140 m dal bersaglio. **Causa vera dei pareggi**: con la fanteria al 4% i pareggi per tempo fra IA erano l'84%; non dipendevano dal danno ma dalla coda di addestramento: `TryRecruit` rifiutava ogni reggimento quando la coda aveva già 8 reggimenti equivalenti, e le macchine d'assedio (reggimenti da una sola unità, costose) restavano indietro; ora l'IA le mette in coda ignorando quel limite (`ignoreBacklog`). Dopo la correzione i pareggi per tempo sono il 24–28% (864 partite; erano 17–23% prima della richiesta), la mediana delle partite decise è 2.077 s, il 52% si chiude entro 35 minuti; dal momento in cui il Municipio scende sotto metà vita alla caduta passano in mediana 33 s. Provati senza effetto: ariete con 400 punti vita e 45% di corazza, scorta degli arieti dietro la fanteria, quote di assedio in reggimenti. Verifica di bilanciamento su 864 partite dopo queste modifiche: Grifone 46,4%, Comuni 61,3% [54,9–67,3], Selvascura 46,6%, Aldria 45,9% (la fanteria dei Comuni, che regge sotto le torri, ne esce favorita; i ritocchi a vita, costo e composizione dell'IA l'hanno portata da circa 64% a 61% senza eliminare il vantaggio); vantaggio di lato 46,3%.
- **Contabilità del legno.** `WoodSpent` aveva 14 voci (una per tipo di edificio) ma riceveva anche unità, miglioramenti degli estrattori ed evoluzioni con indici fuori posto: ora ha 17 voci (`SpentUnits`, `SpentExtractorUpgrades`, `SpentTier`) e il rapporto di `timeline` le legge per nome.

## 12. Roadmap

| Tappa | Contenuto |
|---|---|
| **M0 – Prototipo di scala** (questo) | mappe fisse simmetriche con rilievo, 4 classi + unità speciale, municipio a 4 tier, 4 civiltà, combattimento con terreno, edifici e giacimenti, economia a 3 risorse, reclutamento, IA a regole, registrazione replay |
| M1 – Movimento di massa | fiumi e boschi, flow field al posto dei percorsi per reggimento, colonna di marcia (altezza e A* già presenti) |
| M2 – Civiltà e strategia | abilità, Prestigio e dottrine, assedi alle Rocche, eventuali asimmetrie tra civiltà nei tier |
| M3 – IA e bilanciamento | IA operativa; **campagne di test automatiche** (IA contro IA con replay): il simulatore headless `Core/Sim` e il comando `balance` dello strumento sono già in piedi (vedi sezione 11.1); scelta su determinismo e multiplayer |
| M4 – Presentazione | URP, modelli e animazioni via texture (VAT), audio, interfaccia definitiva |
| R0 – Replay viewer | vista dall'alto 2D, timeline, velocità, eventi, grafico delle forze |
| R1 – Replay analitico | heatmap delle perdite, confronto tra partite, esportazione |

## 13. Rischi aperti

- **Prestazioni**: in un 1 contro 1 al picco 361 unità in campo in media e 844 al massimo, senza tetto; il carico è ridotto di circa 15 volte rispetto al prototipo precedente (5.203 soldati in media al picco). Nelle partite a più giocatori il totale crescerà; resta da misurare il rendering in Unity.
- **Leggibilità**: a questa scala il giocatore deve capire chi sta vincendo a colpo d'occhio. Stendardi, barre di forza residua e vista strategica sono parte del nucleo, non rifinitura.
- **Masse che si incastrano**: migliaia di soldati che attraversano un ponte. Richiede flow field e colonne di marcia (M1).
- **Ambito**: il progetto è grande. Ogni tappa deve chiudersi con qualcosa di giocabile.

**Stato (5 dicembre 2026, notte).** Il nucleo (`Core`, simulatore, IA, replay) è completo per l'1 contro 1 e coperto da 1.345 verifiche automatiche; il gioco in Unity esegue lo stesso simulatore con un giocatore umano contro l'IA, ma non è ancora stato aperto nell'editor. Verificato: determinismo, ordine dei livelli dell'IA, simmetria dei lati (46,3% in partita, 49,0% in battaglia campale), bilanciamento delle civiltà in partita (Grifone 46%, Comuni 61%, Selvascura 47%, Aldria 46% su 864 partite) e in battaglia campale (fra 46,2% e 52,9% su 1.152), lettori di replay C# e JavaScript identici sui 7 replay d'esempio, registratore del gioco identico byte per byte a quello dello strumento, runtime compilato senza errori contro UnityEngine. Manca o è aperto, in ordine di peso:
1. **Gioco mai eseguito in Unity**: runtime riscritto sopra `Core/Sim` (`Runtime/Match/GameSession`, `Presentation/TerrainView` e `WorldView`, `Input/PlayerInput`, `UI/Hud`), compilato contro UnityEngine 2021.3 con il vecchio Input Manager; i nomi dell'API dell'Input System usati sono stati confrontati con il sorgente del pacchetto, ma l'aspetto a schermo (materiali, proporzioni delle figure, leggibilità, prestazioni del rendering) resta da verificare al primo avvio. Nessun audio, nessuna animazione.
2. **Partite fra IA che non si chiudono**: i pareggi per tempo fra IA sono il 26% (864 partite, limite 6000 s; erano il 17% prima che il Municipio cadesse solo sotto l'assedio, il 62–84% prima della correzione della coda di addestramento). Contro un giocatore umano il limite di tempo non c'è e il Municipio cade (a Media e Difficile in mediana a 12,6–12,9 minuti se il giocatore non fa nulla). Aperto: i Comuni vincono il 61% delle partite decise (intervallo 55–67%) contro il 46% delle altre civiltà.
3. **Giocatore umano fermo** (`VexillumTool idlecheck`): Facile non assalta prima di 16,9 minuti (primo colpo in mediana a 19,2) e abbatte il Municipio in mediana a 20,1; Media e Difficile colpiscono il Municipio in mediana a 8,0 e 7,8 minuti e lo abbattono a 12,9 e 12,6 (l'assedio impiega tempo ad arrivare). È una scelta: chi non fa nulla perde, ma a Facile ha un quarto d'ora per imparare.
4. **Funzioni del GDD non ancora presenti**: abilità delle civiltà, fiumi e boschi, flow field, multigiocatore, grafica e audio definitivi (tappe M1–M4). Le formazioni (linea, colonna, quadrato, cuneo, ordine sparso; vedi 6.5) e il comando per cambiarle ci sono, e dal dicembre 2026 l'IA a Media e Difficile le usa (vedi 6.5).
5. **Battaglia campale**: bilanciata con un moltiplicatore di budget per civiltà, che vale solo lì; restano contromosse forti fra alcune coppie (vedi 9). Annullare un cantiere si fa con la demolizione (75% di rimborso).
