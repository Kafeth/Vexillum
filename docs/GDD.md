# Vexillum — Game Design Document

Versione 0.2 (bozza di lavoro: sistema libero, mappe fisse simmetriche). *Vexillum* è un titolo provvisorio.

## 1. Visione

RTS medievale su scala di teatro operativo: decine di migliaia di soldati simulati uno per uno, comandati a livello di reggimento e di armata. Il giocatore pensa da generale, non da caporale: sceglie dove combattere, quali giacimenti tenere e quando evolvere il municipio, e rompe le linee nemiche con cariche e aggiramenti. Il riferimento di genere sono gli RTS "macro" come *Ashes of the Singularity* (eserciti come meta-unità, zoom strategico continuo) e *Planetary Annihilation* (costruzione libera, giacimenti da conquistare e tenere), trasposti in un medioevo dove contano formazioni, composizione dell'esercito ed economia.

## 2. Pilastri

1. **Scala reale.** Ogni soldato ha posizione, vita e bersaglio propri. Battaglie da 10.000–50.000 soldati.
2. **Comando, non micro.** Si ordinano reggimenti e armate; i soldati eseguono da soli (formazione, ingaggio, inseguimento, ripiegamento).
3. **Libertà e terreno.** Nessuna zona da conquistare: si costruisce dove si vuole su terreno praticabile. I giacimenti fissi della mappa, le alture e i passi obbligati decidono dove si combatte.
4. **Niente morale, niente rifornimenti.** Nessun sistema di morale e nessuna rete di rifornimento (scelta di design): un reggimento combatte finché non è annientato. Le battaglie si decidono con composizione, terreno, tempi di carica e numeri.

## 3. Numeri di riferimento

| Parametro | Prototipo (M0) | Obiettivo |
|---|---|---|
| Mappa | 1 × 1 km, 3 mappe fisse simmetriche | fino a 8 × 8 km |
| Giacimenti | 7–9 per mappa | 20–40 |
| Soldati simultanei | 10–20k | 50k+ |
| Soldati per reggimento | 60–300 | 60–400 |
| Reggimenti per giocatore | 10–40 | 30–100 |
| Giocatori | 1 contro 1 IA | fino a 4 (umani o IA) |
| Durata partita | 15–25 min | 25–45 min |

## 4. Mappe e terreno

Le mappe **non sono casuali**: sono progettate a mano e **simmetriche** per l'1 contro 1 (specchio sull'asse centrale x = 0: altezze, montagne, giacimenti e basi sono identici per i due lati, verificato da test automatici). Ogni mappa è descritta nella sola metà ovest e specchiata.

| Mappa | Carattere |
|---|---|
| **Valle del Falco** | Due terrazze di partenza, valle ampia, due creste montuose a V che lasciano un corridoio; una collina sull'asse con l'oro centrale. |
| **Passo del Corvo** | Un massiccio lungo l'asse con un solo valico stretto e due sentieri esterni; chi tiene le alture di guardia comanda il passo. |
| **Altopiano** | Basi in conca e un altopiano centrale con l'oro migliore, raggiungibile da rampe ripide. |
| **Tre Strade** | Creste parallele all'asse dividono la mappa in cinque corsie (centrale, due intermedie, due esterne) collegate agli estremi e da un valico centrale: si spinge al centro, si aggira dai lati o si fa il giro largo. |
| **L'Anello** | Un massiccio centrale e quattro pilastri: non esiste una linea retta tra le basi, si gira a nord, a sud o tra i pilastri. |
| **Rocce Sparse** | Un campo di pilastri impraticabili e altopiani: molte strade strette e larghe che si incrociano, imboscate e aggiramenti. |

- **Altezze.** Le mappe hanno colline, valli, mesas e creste. Il terreno è una griglia di altezze (100 × 100 punti per 1 km: celle da 10 m).
- **Impraticabile.** Oltre 45 m di quota o con pendenza sopra 0,75 il terreno è invalicabile: montagne e pareti. I reggimenti le aggirano da soli con un percorso A* su griglia da 20 m (le mappe misurano 1 km per lato, basi a ±380 m) (costo crescente con la pendenza).
- **Pendenza.** Salendo si rallenta (fino al 40% della velocità), scendendo si accelera un po' (fino al +20%).
- **Altura.** Dislivello a favore: fino al +15% di danno (10 m = 15%); a sfavore fino al −15%. Vale per mischia e frecce.
- **Giacimenti.** Punti fissi di legno o oro, infiniti. Chi vi costruisce sopra un estrattore ne ricava la risorsa.

## 5. Economia

Tre risorse, con il modello di *Planetary Annihilation*: una risorsa si **costruisce**, le altre si **conquistano**.

| Risorsa | Fonte | Uso |
|---|---|---|
| **Cibo** | fattorie attorno a **granai** (il Municipio conta come granaio), più una piccola rendita del Municipio | reclutamento e mantenimento dell'esercito |
| **Legno** | segherie sui giacimenti di legno (come il metallo di PA), più poco dal Municipio | fattorie, estrattori, arcieri, picchieri, evoluzioni |
| **Oro** | miniere sui giacimenti d'oro, più poco dal Municipio | fanteria pesante, cavalleria, unità speciali, evoluzioni |

- **Edifici.** Municipio (20.000 pv, uno per giocatore, già costruito), fattoria (800 pv, 60 legno, 15 s, +1 cibo/s, al massimo 24), segheria (1.500 pv, 80 legno, 20 s, +0,45 legno/s), miniera (1.500 pv, 100 legno, 20 s, +0,35 oro/s); il Municipio dà 1,5 cibo, 0,8 legno e 0,6 oro al secondo. Gli estrattori si piazzano solo su un giacimento libero.
- **Molti punti, poca resa.** Ogni mappa ha circa 26 giacimenti per lato (circa 50 in tutto: quelli disegnati a mano più altri generati in posti piani, a distanza minima di 55 m, i primi quattro a 60–110 m dal Municipio): ciascuno rende poco, quindi conta controllare molti punti, non tenerne pochi fermi.
- **Miglioramenti degli estrattori** (stile Planetary Annihilation): livello 2 (Municipio tier 2, 200 legno + 120 oro, 30 s, resa ×2,2) e livello 3 (Municipio tier 3, 500 legno + 400 oro, 60 s, resa ×4). I punti vita crescono del 50% per livello. Durante il miglioramento l'estrattore produce al livello vecchio e il lavoro avanza solo se il cantiere è servito. Perdere un estrattore migliorato è un danno economico pesante.
- **Cantiere.** L'edificio parte con il 35% dei punti vita e cresce fino al massimo. Avanza solo se un proprio reggimento (almeno 20 soldati) è entro 45 m; le fattorie entro 110 m dal proprio Municipio avanzano da sole. Distanza minima tra edifici: somma dei raggi + 1 m.
- **Conquistare e tenere.** Un estrattore ha punti vita: il nemico lo distrugge e ci costruisce il proprio. Non esistono zone né cattura.
- **Mantenimento.** Ogni soldato vivo consuma cibo al secondo (il consumo base è moltiplicato per 3: l'esercito si autolimita e le risorse non crescono più senza freno): il numero di fattorie è il tetto naturale dell'esercito. Con il cibo a zero non si può reclutare né evolvere.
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

- **Soldato**: entità simulata singolarmente.
- **Reggimento**: 60–300 soldati dello stesso tipo, con stendardo e formazione propri. È l'unità minima di comando.
- **Armata**: gruppo di reggimenti che si muove alla velocità del più lento mantenendo la disposizione relativa. Si comanda come una sola unità.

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
| Municipio | — | già costruito | fanteria leggera; evoluzione dei tier |
| Caserma | 1 | 150 legno, 30 s | fanteria leggera, fanteria pesante, picchieri |
| Tiro con l'arco | 1 | 150 legno, 30 s | arcieri, balestrieri |
| Scuderia | 1 | 175 legno + 25 oro, 35 s | cavalleria leggera, cavalleria pesante, arcieri a cavallo |
| Laboratorio d'assedio | 2 | 200 legno + 50 oro, 40 s | arieti, mangani, baliste |
| Fabbro | 2 | — | potenziamenti di attacco e armatura per linea |
| Università | 3 | 250 legno + 150 oro, 60 s | tecnologie maggiori (elenco sotto) |
| Castello | 3 | 500 legno + 400 oro | unica fonte dell'**unità unica** della civiltà, oltre alla difesa |
| Granaio, segheria, miniera, fattoria | 1 | vedi economia | strutture di raccolta |

Tecnologie dell'Università (tier 3 salvo indicazione; una alla volta, ciascuna una volta sola): **Muratura** e **Architettura** (questa dopo la muratura, tier 4), ognuna +10% punti vita agli edifici, anche quelli già costruiti, e −10% danni subiti; **Argano**, cantieri e miglioramenti degli estrattori +20% più veloci; torri su tre livelli, **Torre di guardia** → **Torre fortificata** → **Bastione** (tier 4), per livello +25% punti vita, +30% danno per dardo, +5 m di portata e un dardo in più dal secondo livello; **Balistica**, +15% danno a distanza; **Ingegneria d'assedio**, +25% danno dell'assedio agli edifici. Università, inoltre: **Mura fortificate** (muri +50% punti vita), **Chimica** (tier 4, dopo la balistica: altro +10% danno a distanza), **Caditoie** (torri e castelli +50% di danno ai nemici entro 12 m dal bordo, cioè a chi assalta l'edificio) e **Medicina** (i reggimenti fuori combattimento entro 80 m da Municipio, castello, università o edificio di addestramento recuperano l'1,5% dei punti vita al secondo; senza medicina non si guarisce).

Tecnologie degli altri edifici (una ricerca alla volta per tipo di edificio, edifici diversi in parallelo): granaio (anche il Municipio) **Rotazione delle colture** (tier 1) e **Aratro pesante** (tier 2), +20% cibo delle fattorie ciascuna; caserma **Sergenti istruttori** (fanteria −25% tempo di addestramento) e **Marcia forzata** (fanteria +10% velocità); tiro con l'arco **Maestri d'arco** (−25% tempo); scuderia **Stallieri** (−25% tempo) e **Allevamento** (cavalleria +20% punti vita, realizzato come danno subito diviso 1,2). Castello, una tecnologia unica per civiltà: Grifone **Carica del Grifone** (carica +50%), Comuni **Carroccio** (fanteria −15% danni subiti), Selvascura **Archi lunghi** (tiratori a piedi +15% portata), Aldria **Tesoro della Corona** (oro +20%). Tabella completa in UNITS.md.

Ordine di ricerca dell'IA all'Università: ingegneria, balistica, muratura, torre di guardia, argano, torre fortificata, architettura, chimica, medicina, caditoie, mura fortificate, bastione; le tecnologie degli altri edifici le ricerca dal tier 2, quando legno e oro superano costo e riserva di almeno 300 e 200 (con soglie più basse le partite si allungavano: mediana da circa 1.200 a 1.700 s su 16 prove).

Assunzione: il Municipio addestra solo fanteria leggera, così una squadra può sempre ricostruire un esercito minimo. L'IA costruisce l'edificio della classe che vuole addestrare quando manca (vicino al Municipio, rispettando tier e costo) e, nel frattempo, addestra le classi che può già produrre; Media e Difficile costruiscono l'Università al tier 3 quando legno e oro sono in avanzo e ricercano nell'ordine Ingegneria, Balistica, Architettura. Facile non costruisce castelli, quindi non schiera l'unità unica.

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

- Prototipo: linea con larghezza automatica in base al numero di soldati.
- M1: linea, colonna di marcia (più veloce, vulnerabile), quadrato (anti-cavalleria, lento), cuneo (cavalleria), ordine sparso (arcieri, meno vulnerabili alle frecce).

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
- Vassalli feudali: produzione di cibo +5%.
- Cavalleggeri dell'Ordine già al tier 1 (la scuderia si costruisce dal tier 1 per tutti, ma le altre civiltà hanno la cavalleria leggera al tier 2).
- **Cavalieri corazzati** (tier 4): 60 cavalieri, vita 260, danno 26, carica +160%, velocità 7,6. Costo 220 cibo / 200 oro.
- Gioco tipico: schermo leggero di fanteria, colpi di maglio con la cavalleria sui fianchi e sulle retrovie. Senza cavalleria al tier 1 il Grifone vinceva il 12% delle partite: per questo i cavalleggeri arrivano subito.

### 7.2 Lega dei Liberi Comuni (fanteria)

Città libere che armano le proprie milizie.
- Fanteria pesante e picchieri: vita +10%. Fanteria leggera, pesante e picchieri: reggimenti +20% soldati, con lo stesso costo e lo stesso tempo per soldato.
- Tempo di addestramento −10%.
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
- Nessun modificatore di classe.
- Produzione di tutte le risorse +3%, mantenimento −10%.
- **Compagnia d'arme** (tier 4): 200 uomini d'arme con alabarda, vita 135, danno 15, +80% contro cavalleria. Costo 210 cibo / 50 legno / 160 oro.
- Gioco tipico: economia più ampia, eserciti misti, adattamento all'avversario.

## 8. Comandi

> **Addestramento e reggimenti (implementato nel nucleo).** I centri di addestramento (Municipio, Caserma, Tiro con l'arco, Scuderia, Laboratorio d'assedio e Castello, ognuno per le sue classi) addestrano **unità singole**, una alla volta, ciascuna con la propria coda. Una unità costa il costo del reggimento diviso i suoi soldati e si addestra nel tempo del reggimento diviso i suoi soldati (stessa resa complessiva: più caserme addestrano in parallelo). Il costo si paga unità per unità, quando comincia l'addestramento. Le unità finite restano nel **gruppo** della squadra, per classe, e consumano mantenimento. **I reggimenti nascono solo da un gruppo**: comando *Raggruppa* con almeno 20 unità (al massimo un reggimento pieno), oppure raggruppamento automatico quando il gruppo di una classe raggiunge un reggimento pieno (acceso per le squadre dell'IA). Ogni edificio ha la sua **autoproduzione**: una classe addestrata di continuo, una unità alla volta, finché non si spegne o mancano le risorse. Il comando *Recluta* mette in coda al Municipio le unità di un reggimento intero; anche l'IA recluta così.


| Azione | Comando (prototipo) |
|---|---|
| Selezione | clic sinistro su uno stendardo; trascinamento per selezione multipla; Shift aggiunge |
| Movimento | clic destro: i reggimenti selezionati si muovono mantenendo la disposizione (armata) |
| Fronte | clic destro e trascinamento: definisce linea e orientamento di arrivo |
| Telecamera | WASD o frecce, rotella per lo zoom fino alla vista strategica, Q/E per ruotare, tasto centrale per trascinare |
| Gruppi | Ctrl+1…9 salva, 1…9 richiama |
| Reclutamento | pannello in basso (5 pulsanti, quelli oltre il tier attuale sono bloccati) |
| Edifici | (da portare al nuovo sistema) clic sul terreno per piazzare fattorie; clic su un giacimento libero per segheria o miniera |
| Evoluzione del municipio | T o pulsante nel pannello |
| Pausa / velocità | Spazio, + e − |

Allo zoom strategico i soldati spariscono e restano gli stendardi dei reggimenti in scala costante, con colore di squadra e simbolo di classe.

## 9. IA

- **Prototipo**: a regole. Economia: fattorie dietro al Municipio quando il cibo netto scende sotto una soglia, estrattori sui giacimenti dove un proprio reggimento (≥ 20 soldati) è vicino, evoluzione del Municipio con almeno 3 + 2 × tier reggimenti, altrimenti reclutamento secondo la composizione preferita della civiltà (tetto di 80 reggimenti). Dal prototipo 2: composizione adattiva (le classi che contrastano l'esercito e le fortificazioni nemiche pesano di più; il fattore di adattamento cresce da Facile a Difficile), forze distaccate su più giacimenti (gruppi da 3 reggimenti) e ondate d'assalto coordinate (raduno e partenza insieme), miglioramento degli estrattori.
- **Strategia**: l'obiettivo è il giacimento libero o nemico più conveniente (valore meno distanza meno forze nemiche vicine); con superiorità di almeno 1,3 volte e 400 soldati marcia sul Municipio nemico. Difende il Municipio se minacciato. Limite noto: l'IA è troppo passiva e molte partite finiscono per tempo (vedi 11.1).
- **Battaglia campale**: l'IA non costruisce né recluta; marcia sul Municipio nemico e attacca ogni reggimento con forze locali adeguate (almeno l'80% di quelle avversarie entro 250 m).
- **Obiettivo**: IA a due livelli. Livello operativo (fronti, priorità dei giacimenti, alture da tenere) e livello tattico (posizionamento, aggiramenti).

- **Nebbia di guerra e scouting.** L'IA non conosce l'esercito nemico per magia. Si vede solo nel raggio di visione di propri reggimenti (90 m; cavalleria 130 m; assedio 60 m) e di propri edifici (Municipio 150 m, castello 180 m, torre 120 m, altri 55 m), senza occlusione del terreno. Ipotesi: terreno, giacimenti e posizioni di partenza sono noti (mappe fisse e simmetriche); ciò che va visto sono reggimenti ed edifici nemici. Ogni reggimento nemico visto lascia un avvistamento (classe, soldati, posizione) che scade dopo 150 s; gli edifici visti restano noti. La stima delle forze nemiche, l'adattamento della composizione e la scelta dei giacimenti usano solo questa conoscenza. L'assalto al Municipio parte solo con un avvistamento recente del Municipio nemico (Facile 240 s, Media 180 s, Difficile 120 s), salvo a partita molto lunga. Un **esploratore** (il reggimento non d'assedio più veloce, dopo 90 s) gira tra la zona del Municipio nemico e i giacimenti della sua metà; se muore ne parte un altro dopo 45 s. Il modulo di visione (`IsVisibleTo`) è pensato per riusarsi come nebbia di un giocatore umano.
- **Corsie e aggiramenti.** Al lancio di un'ondata l'IA sceglie una corsia: un punto intermedio a frazioni 0,4–0,6 della linea tra il punto di raccolta e il Municipio nemico, con scarti laterali fino a 330 m, raggiungibile e non più lungo di 2,4 volte il percorso diretto. Il costo pesa poco l'allungamento e molto le forze nemiche note vicino al punto, e penalizza la corsia dell'ondata precedente: le ondate si alternano tra il centro e i fianchi. L'ondata marcia prima al punto intermedio (basta che metà dei reggimenti impegnati ci sia) e solo poi attacca il Municipio.
- **Anti-stallo del movimento.** Se i soldati restano indietro oltre 10 m dall'ancora (incastrati dietro un ostacolo) l'ancora aspetta al massimo 6 s e riparte; se il ritardo supera 40 m per 15 s, i soldati lontani oltre 40 m dal loro posto vengono riportati sull'ancora. Prima di questa correzione reggimenti interi restavano in marcia per ore contro i pilastri.
- **Torri di avvistamento.** Dal tier 2 l'IA costruisce torri (Media 1, Difficile 2, oltre al limite delle torri difensive) dove un proprio reggimento sosta fuori dalla visione di ogni suo edificio, preferendo l'altura: la torre dà 120 m di visione stabile anche quando l'esercito se ne va. Facile non ne costruisce. Il cantiere avanza grazie al reggimento presente. Effetto collaterale misurato: con le torri una parte maggiore delle partite si allunga (su 8 prove da 2 a 4 restano in stallo oltre 8.000 s; con queste partite l'esito cambia molto a ogni piccola modifica, quindi la differenza è incerta).
- **Assalto a un Municipio fortificato.** La superiorità richiesta cresce di 0,1 per ogni torre e 0,5 per un castello visti entro 150 m dal Municipio nemico; a partita lunga la soglia cala al massimo di 0,5 e la forza minima del 50%. Prove dopo la correzione del movimento: su 8 partite sulle mappe vecchie (limite 8.000 s) 6 finiscono, sulle nuove 7 su 8 (limite 6.000 s); gli stalli residui sono Difficile contro Difficile.
- **Adattamento a sé e al nemico.** I pesi di composizione tengono conto delle classi nemiche viste (contromisure) e di ciò che l'IA ha già: quote obiettivo per ruolo (fronte 40%, tiratori 30%, cavalleria 20%, assedio 10%) e potenziamenti del Fabbro già ricercati.
- **Build order.** Ogni civiltà ha un'apertura di 10 passi (fattorie, reclutamenti, evoluzioni), eseguita finché dura: Grifone tier 2 rapido e cavalleria leggera; Comuni massa di fanteria; Selvascura arcieri; Aldria misto. Un passo non riuscito entro 120 s si salta; durante l'apertura fortificazioni, ricerche e miglioramenti sono fermi. Facile esegue 6 passi, Media 8, Difficile tutti; poi segue la logica libera.
- **Strategie apprese (auto-gioco).** Il comando `VexillumTool evolve --gens N --pop P --dir strategies --core game/Assets/Vexillum/Core/Sim` è una ricerca evolutiva, non una rete neurale: per ogni civiltà una popolazione di strategie (apertura come testo `F2 R8x3 T2 B8x1…`, moltiplicatore della soglia d'assalto, torri di avvistamento extra) gioca a livello Media contro i campioni delle altre civiltà su mappe diverse; la fitness è la media dei risultati (vittoria 1 più bonus velocità, pareggio 0,4, sconfitta ≈0). Le due migliori sopravvivono e generano mutanti (conteggi, classi valide per il tier, passi inseriti/tolti/scambiati, parametri). Ogni campione nuovo resta nell'archivio (`strategies/library.json`, riepilogo in `strategies/HALL_OF_FAME.md`) e il campione di ogni civiltà finisce in `StrategyLibraryData.cs`, che l'IA usa quando non è imposto uno stile (`SimSettings.StyleA/B` o `GenomeA/B`). Con un'apertura appresa Media e Difficile eseguono tutti i passi; Facile resta a 6. I punteggi non sono confrontabili tra generazioni perché gli avversari cambiano. Prima esecuzione (4 generazioni, popolazione 6): negli specchi (stessa civiltà, appresa contro apertura base, 24 partite su 3 mappe, entrambi i lati) l'appresa vince 11, perde 8, 5 pareggi per tempo: miglioramento modesto, entro il rumore. Servono più generazioni e più partite per cella. Torneo precedente degli stili base (240 partite): migliori Aldria stile 0 (0,75), Comuni stile 0 (0,67), Selvascura stile 1 (0,62), Grifone stile 3 (0,58).
- **Reclutamento visibile.** Ogni unità addestrata compare nell'edificio che l'ha prodotta e raggiunge il **reggimento in formazione** della sua classe, davanti al Municipio: il blocco cresce un soldato alla volta, senza che centinaia di soldati compaiano di colpo. Quando raggiunge la dimensione piena si scioglie dalla formazione e diventa un reggimento comandabile (raggruppamento automatico dell'IA); un giocatore può raggruppare prima almeno 20 unità con il comando Gruppo, che stacca un reggimento dal blocco. L'IA non comanda i reggimenti in formazione e non li conta come esercito. Test: nessun reggimento cresce di più di 3 soldati per passo e nessuno nasce intero in una partita di 400 s.
- **Granai e territorio.** Una fattoria produce cibo solo se è entro 55 m da un granaio completo (o dal Municipio) che ne serve al massimo 6; le fattorie oltre il limite o senza granaio non producono, e non si possono costruire fuori dalla portata di un granaio con un posto libero. Il granaio (tier 1, 120 legno, 50 s, 2.500 punti vita, massimo 5 per squadra) è un edificio come gli altri: lontano dal Municipio il cantiere avanza solo con un reggimento presente, e se viene distrutto le fattorie attorno smettono di produrre finché non ne ha un altro. Così il cibo, cioè il tetto dell'esercito, si ottiene controllando territorio. L'IA costruisce il primo granaio quando il Municipio ha le fattorie al completo, a 70–100 m dietro il Municipio, verso i giacimenti della propria metà; 
- **Incursioni.** Fattorie (800 punti vita, 60 legno, 30 s di costruzione) e granai (2.500 punti vita, 120 legno, 50 s) si distruggono e non si ricostruiscono all'istante: così un'incursione costa al nemico cibo, legno e tempo. L'IA ha squadre d'incursione (Media 1, Difficile 2, Facile nessuna; dopo 240 s): i reggimenti non d'assedio più grandi con velocità ≥ 3,9 m/s (fanteria leggera e cavalleria) vanno contro i granai nemici noti, poi le fattorie, scegliendo il bersaglio più vicino e meno presidiato (si evitano i bersagli con forze nemiche note oltre 1,2 volte le proprie); se il Municipio è minacciato tornano alla difesa. Gli incursori non fanno parte dell'ondata d'assalto. In 4 partite di prova (4.000 s, Media contro Difficile) sono state distrutte da 2 a 12 fattorie e fino a 2 granai per squadra.

- **Reggimenti da gruppi di unità.** Si addestrano solo unità singole; il reggimento si forma dopo, raggruppando le unità radunate. L'IA mette in coda lotti di unità grandi quanto le scorte permettono (almeno 20, al massimo un reggimento pieno); quando il lotto di una classe è finito e le unità radunate sono almeno 20, diventano un reggimento (a dimensione piena si raggruppano subito). I reggimenti dell'IA hanno quindi dimensioni diverse (in una partita di prova da 56 a 240 soldati). Il giocatore raggruppa quando vuole con il comando Gruppo (almeno 20 unità).
- **Correzioni contro gli stalli (diagnosi con `VexillumTool timeline`).** Il comando stampa ogni 100 s soldati, reggimenti, soldati in combattimento, tier, scorte, cibo netto, punti vita dei Municipi, distanza media dal Municipio nemico, obiettivo e ondata (con `--dump T` l'elenco dei reggimenti all'istante T), e a fine partita il legno speso per voce. Cosa è emerso e cosa è cambiato:
  - *Evoluzione bloccata*: l'addestramento a unità singole pagava unità per unità anche mentre l'IA risparmiava per il tier, e le scorte non arrivavano mai al costo. Ora, mentre risparmia, l'IA fissa una **riserva** (`SimTeam.ReserveFood/Wood/Gold`) sotto cui l'addestramento non scende, e recluta solo classi che non intaccano le risorse riservate.
  - *Legno*: è la risorsa che serve a tutto (circa il 70% va in unità, il resto in edifici ed evoluzioni). Con meno segherie che miniere, i giacimenti di legno valgono di più nella scelta degli obiettivi. Aumentare la resa del legno (prova con Municipio 1,2 e segheria 0,65) allungava le partite ed è stato scartato.
  - *Cibo fermo*: con scorte sopra 1.500 o 3.000 e cibo netto positivo l'IA tiene in coda più unità (1 o 2 reggimenti equivalenti in più); con cibo netto negativo e meno di 5 minuti di scorte non ne avvia di nuovi (prima un esercito cresciuto troppo moriva di fame).
  - *Ondate che non arrivano*: i reggimenti nati durante un'ondata restavano al punto di raccolta finché l'ondata non era distrutta; ora la raggiungono. Un'ondata che in 10 minuti non scalfisce il Municipio nemico si chiude e si riparte dal raduno.
  - *Assedio in eccesso*: le armi d'assedio (10–20 serventi per reggimento) contate a reggimenti si moltiplicavano (fino a 15 baliste su 33 reggimenti); tetto al 15% dei reggimenti, almeno 2.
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

- **Motore**: Unity 6.3 LTS, pacchetti DOTS (Entities 1.5, Burst, Collections, Mathematics). Dal 6.4 i pacchetti ECS sono "core" e legati alla versione dell'editor: l'aggiornamento va fatto in un passo dedicato.
- **Simulazione (ECS)**: soldati come entità con posizione 2D sul piano, con altezza e pendenza lette dal campo di altezze della mappa. Ogni frame si ricostruisce una griglia spaziale (hash multiplo) per la ricerca dei vicini, la separazione e la scelta dei bersagli. Le frecce sono entità balistiche. La logica per reggimento (pochi elementi) gira sul thread principale con Burst; quella per soldato (molti elementi) in job paralleli.
- **Rendering**: GPU instancing a lotti (`Graphics.RenderMeshInstanced`), con le matrici calcolate in un job Burst. Sopra una certa quota di telecamera si disegnano solo stendardi e icone.
- **Percorsi**: A* su griglia da 20 m per reggimento (zone impraticabili, costo per pendenza), ripianificato ogni 3 s o se il bersaglio si sposta di oltre 25 m; i soldati seguono l'ancora della formazione e scivolano lungo le pareti. Da M1 *flow field* per le masse.
- **Determinismo e multiplayer**: il multiplayer lockstep richiederebbe aritmetica a virgola fissa. Decisione da prendere entro M3; il replay a istantanee ne è indipendente.
- **Budget**: frame da 16 ms; simulazione di 20k soldati entro 4 ms, rendering entro 4 ms su PC di fascia media (obiettivi da misurare con il Profiler).

### 11.1 Simulatore e bilanciamento

Le regole vivono due volte con lo stesso contenuto: nei sistemi ECS del gioco (`game/Assets/Vexillum/Runtime/ECS`, in tempo reale dentro Unity) e nel simulatore headless `game/Assets/Vexillum/Core/Sim` (C# puro, senza Unity, a passo fisso di 0,1 s). Il simulatore usa le stesse costanti e le stesse formule e produce replay `.vxr` identici nel formato; serve a giocare migliaia di partite IA contro IA da riga di comando:

```sh
dotnet VexillumTool.dll balance --mode both --games 30 --map all --save-dir anomalie
```

- Ogni coppia di civiltà (compresi gli specchi) si gioca su ogni seme a lati scambiati, per eliminare il vantaggio di posizione.
- Il rapporto riporta tassi di vittoria con intervallo di confidenza al 95%, vantaggio di lato, durata, pareggi per tempo e l'efficienza per classe (danno per reggimento, perdite, danno per 100 risorse).
- Le partite con esiti estremi o in stallo vengono rigiocate e salvate in replay per guardarle nel visualizzatore.
- Opzioni della modalità partita: `--cap S` (limite di tempo, predefinito 6000 s: oltre è pareggio), `--level facile|media|difficile`, `--order "F2 R8x4 …"` (stessa apertura per tutte le civiltà, per separare le statistiche delle civiltà dalla qualità delle strategie apprese), `--csv`. Il rapporto riporta anche la durata per civiltà e, per ogni tecnologia, quante squadre l'avevano a fine partita e quanto hanno vinto.
- Il seme (`Seed`) entra nel generatore a hash della simulazione: fino a dicembre 2026 non entrava, e partite con semi diversi erano identiche (i tornei "a 3 semi" erano la stessa partita ripetuta tre volte).
- **Taratura di dicembre 2026** (IA Media contro Media, 6 mappe, ogni coppia a lati scambiati, 288 partite per prova, limite 6000 s). Partenza: Grifone 12%, Selvascura 40%, Aldria 74%, Comuni 74% di vittorie nelle partite decise. Cause trovate, in ordine di peso: (1) con l'addestramento a unità singole un reggimento più grande vuol dire unità più economiche e più rapide da addestrare, quindi i reggimenti +20% dei Comuni erano uno sconto del 17% e un'accelerazione del 33%; (2) le strategie apprese non erano alla pari: con la stessa apertura per tutti i Comuni erano anzi i più deboli (39%), quindi la ricerca evolutiva ora prova anche le aperture campioni delle altre civiltà ("migranti"); (3) la fanteria leggera rendeva per risorsa circa 1,7 volte ogni altra classe e la cavalleria circa un terzo della fanteria, quindi una civiltà che spende in cavalleria (Grifone) perdeva comunque; (4) il seme non cambiava la partita. Correzioni: costo e tempo per soldato indipendenti dalla dimensione del reggimento (Comuni); Comuni con vita +10% solo a fanteria pesante e picchieri e addestramento −10%; Aldria produzione +3% e mantenimento −10%; Selvascura tiratori +10% di danno; Grifone cavalleggeri e scuderia al tier 1, cibo +5%, senza mantenimento extra dei cavalli, fanteria pesante −5% di vita; cavalleria leggera 85/0/40, pesante 110/0/80, arcieri a cavallo 80/60/50; fanteria leggera 100/0/35; turni dell'IA alternati tra le squadre. Esito: Grifone 45%, Selvascura 46%, Aldria 51%, Comuni 59% (intervalli al 95% di circa ±10 punti, tutti compatibili con il 50% tranne il margine superiore dei Comuni); vantaggio di lato 47,5%; durata media 2.309 s; pareggi per tempo 11,5% (erano 4% all'inizio: con civiltà alla pari e difese tardive più forti le partite al tier 4 si chiudono meno). Le strategie in archivio sono state apprese prima degli ultimi due ritocchi ai costi.
- **Limite noto**: i due codici non sono lo stesso codice. Se si cambia una regola in uno, va cambiata nell'altro; il passo fisso del simulatore (0,1 s contro il passo dei fotogrammi) e il generatore casuale a hash danno differenze statistiche piccole ma non nulle. La soluzione definitiva è far chiamare al gioco lo stesso `Core/Sim`.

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

- **Prestazioni**: 50k soldati su PC medi. Mitigazione: misurare presto, LOD aggressivo, simulazione dei soldati lontani a frequenza ridotta.
- **Leggibilità**: a questa scala il giocatore deve capire chi sta vincendo a colpo d'occhio. Stendardi, barre di forza residua e vista strategica sono parte del nucleo, non rifinitura.
- **Masse che si incastrano**: migliaia di soldati che attraversano un ponte. Richiede flow field e colonne di marcia (M1).
- **Ambito**: il progetto è grande. Ogni tappa deve chiudersi con qualcosa di giocabile.

**Stato (3 dicembre 2026).** Prima prova sul sistema libero: 96 partite di campagna sulle tre mappe, 2 semi per accoppiamento. Il 71% finisce per tempo (limite 1500 s di gioco simulato): l'IA è troppo passiva e le percentuali di vittoria per civiltà non sono ancora significative. Prima di ribilanciare le civiltà va resa più decisa l'IA (assedio del Municipio, uso del terreno). Le partite non hanno limite di tempo: finiscono solo quando un Municipio viene distrutto (il limite `MaxSeconds` esiste solo come parametro opzionale per le prove). Per garantirlo, dopo la fase di pressione l'IA abbassa progressivamente la soglia di superiorità fino ad attaccare comunque; resta un caso lento noto (due eserciti enormi in stallo sul Passo del Corvo, oltre 3 ore simulate).
