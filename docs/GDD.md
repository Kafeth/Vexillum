# Vexillum — Game Design Document

Versione 0.1 (bozza di lavoro). *Vexillum* è un titolo provvisorio.

## 1. Visione

RTS medievale su scala di teatro operativo: decine di migliaia di soldati simulati uno per uno, comandati a livello di reggimento e di armata. Il giocatore pensa da generale, non da caporale: sceglie dove combattere, quali giacimenti tenere e quando evolvere il municipio, e rompe le linee nemiche con cariche e aggiramenti. Il riferimento di genere sono gli RTS "macro" come *Ashes of the Singularity* (territorio diviso in regioni, eserciti come meta-unità, zoom strategico continuo), trasposti in un medioevo dove contano formazioni, composizione dell'esercito ed economia.

## 2. Pilastri

1. **Scala reale.** Ogni soldato ha posizione, vita e bersaglio propri. Battaglie da 10.000–50.000 soldati.
2. **Comando, non micro.** Si ordinano reggimenti e armate; i soldati eseguono da soli (formazione, ingaggio, inseguimento, ripiegamento).
3. **Territorio ed economia.** Ogni regione posseduta produce: il territorio è reddito. Conquistare e tenere i giacimenti decide quanto esercito ci si può permettere.
4. **Niente morale, niente rifornimenti.** Nessun sistema di morale e nessuna rete di rifornimento (scelta di design): un reggimento combatte finché non è annientato. Le battaglie si decidono con composizione, terreno, tempi di carica e numeri.

## 3. Numeri di riferimento

| Parametro | Prototipo (M0) | Obiettivo |
|---|---|---|
| Mappa | 1,6 × 1,6 km | fino a 8 × 8 km |
| Regioni | ~25 | 60–120 |
| Soldati simultanei | 10–20k | 50k+ |
| Soldati per reggimento | 60–300 | 60–400 |
| Reggimenti per giocatore | 10–40 | 30–100 |
| Giocatori | 1 contro 1 IA | fino a 4 (umani o IA) |
| Durata partita | 15–25 min | 25–45 min |

## 4. Mappa e territorio

- **Regioni (feudi).** La mappa è divisa in regioni generate proceduralmente (diagramma di Voronoi). Ogni regione ha un nodo:
  - **Villaggio**: terra fertile, 6 posti per fattorie (le altre regioni ne hanno 2, la capitale 4).
  - **Segheria**: giacimento di legno, infinito.
  - **Miniera**: giacimento d'oro, infinito.
  - **Rocca**: poco legno e poco oro.
- **Cattura.** Un nodo passa al giocatore che lo presidia senza nemici entro il raggio di cattura per un tempo dato. Se il nodo è conteso la cattura si ferma. Catturare un nodo nemico richiede più tempo che uno neutrale.
- **Capitale.** Una Rocca speciale per giocatore. Perderla significa sconfitta (condizione base; in seguito punti vittoria opzionali).

## 5. Economia

Tre risorse, con il modello di *Planetary Annihilation*: una risorsa si **costruisce**, le altre si **conquistano**.

| Risorsa | Fonte | Uso |
|---|---|---|
| **Cibo** | fattorie, costruibili in qualunque regione propria (come le centrali energetiche di PA), più una piccola rendita della capitale | reclutamento e mantenimento dell'esercito |
| **Legno** | segherie: giacimenti fissi e infiniti sulla mappa (come il metallo di PA), più poco dalle Rocche e dalla capitale | fattorie, arcieri, picchieri, evoluzioni del municipio |
| **Oro** | miniere d'oro: giacimenti fissi e infiniti, più poco dalle Rocche e dalla capitale | fanteria pesante, cavalleria, unità speciali, evoluzioni del municipio |

- **Fattorie.** Costo 60 legno, 15 s di costruzione, +1,5 cibo/s ciascuna. Una costruzione alla volta per regione; posti limitati per regione (villaggio 6, capitale 4, altre 2). Se la regione cade in mano nemica le fattorie vengono distrutte. La capitale parte con 2 fattorie.
- **Giacimenti.** Non si esauriscono: il valore sta nel prenderli e tenerli. Ogni regione posseduta produce, anche se isolata dal resto del territorio.
- **Mantenimento.** Ogni soldato vivo consuma cibo al secondo, che si sottrae alla produzione: il numero di fattorie è il tetto naturale dell'esercito, come l'energia in PA. Con il cibo a zero non si può reclutare né evolvere, ma gli eserciti già in campo non ne risentono.
- **Risorse iniziali**: 600 cibo, 400 legno, 300 oro.
- **Reclutamento**: nella capitale, con coda e tempo di addestramento. Un reggimento appena reclutato compare davanti alla capitale.
- **Prestigio** (M2): risorsa globale da Rocche e vittorie, per dottrine e abilità del comandante.

### 5.1 Municipio e tier

L'edificio principale della capitale è il **municipio**. Evolverlo sblocca le unità di tier superiore. Costi e struttura sono **uguali per tutte le civiltà** (per ora simmetrico).

| Tier | Nome | Sblocca | Costo evoluzione (cibo / legno / oro) | Durata |
|---|---|---|---|---|
| 1 | Borgo | fanteria, arcieri | — (iniziale) | — |
| 2 | Castello | picchieri | 300 / 250 / 100 | 45 s |
| 3 | Città murata | cavalleria | 600 / 400 / 300 | 75 s |
| 4 | Capitale | unità speciale della civiltà | 900 / 600 / 600 | 105 s |

Il costo si paga all'avvio; l'evoluzione si può annullare con rimborso e si ferma se la capitale è contesa. In battaglia campale tutte le unità sono disponibili da subito.

## 6. Unità

### 6.1 Gerarchia

- **Soldato**: entità simulata singolarmente.
- **Reggimento**: 60–300 soldati dello stesso tipo, con stendardo e formazione propri. È l'unità minima di comando.
- **Armata**: gruppo di reggimenti che si muove alla velocità del più lento mantenendo la disposizione relativa. Si comanda come una sola unità.

### 6.2 Classi e tier

Quattro classi base, comuni a tutte le civiltà, più un'**unità speciale** per civiltà al tier 4 (sezione 7). L'unità speciale si comporta come una delle classi base (il suo *archetipo*) ma con statistiche proprie; tutte le unità speciali costano 420 risorse in totale.

| Classe | Ruolo | Forte contro | Debole contro |
|---|---|---|---|
| Fanteria | linea di mischia, tiene il terreno | picchieri in mischia stretta | arcieri (se ferma), cariche ai fianchi |
| Picchieri | muro anti-cavalleria | cavalleria (danno ×2) | fanteria, arcieri |
| Arcieri | logoramento a distanza | tutto ciò che sta fermo | cavalleria |
| Cavalleria | velocità, carica, aggiramento | arcieri | picchieri |

Le frecce sono proiettili balistici simulati: partono verso un punto, cadono con dispersione e colpiscono chi c'è. Un reggimento compatto e fermo subisce più colpi di uno in movimento.

### 6.3 Statistiche di partenza (prototipo, da bilanciare)

| Classe | Tier | Soldati | Vita | Danno | Cadenza (s) | Portata (m) | Velocità (m/s) | Costo (cibo/legno/oro) |
|---|---|---|---|---|---|---|---|---|
| Fanteria | 1 | 200 | 100 | 12 | 1,2 | 1,6 | 3,2 | 120 / 0 / 60 |
| Arcieri | 1 | 150 | 70 | 9 | 3,0 | 90 | 3,2 | 90 / 90 / 0 |
| Picchieri | 2 | 200 | 90 | 10 | 1,4 | 2,6 | 2,8 | 110 / 40 / 30 |
| Cavalleria | 3 | 80 | 160 | 18 | 1,4 | 1,8 | 8,0 | 160 / 0 / 120 |

Esercito iniziale in partita, uguale per tutti: 3 reggimenti di fanteria e 2 di arcieri.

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
| Abilità (M2) | Carica a cuneo | Muro di scudi | Pioggia di frecce | Requisizione (reddito extra dalle regioni conquistate) |

### 7.1 Ordine del Grifone (cavalleria)

Ordine cavalleresco feudale: pochi, costosi, decisivi.
- Cavalleria: danno di carica +25%, velocità +10%, costo in oro −15%.
- Fanteria: vita −15%.
- I cavalli pesano sul cibo: mantenimento della cavalleria +30%.
- **Cavalieri corazzati** (tier 4): 60 cavalieri, vita 260, danno 26, carica +160%, velocità 7,6. Costo 220 cibo / 200 oro.
- Gioco tipico: schermo leggero di fanteria, colpi di maglio con la cavalleria sui fianchi e sulle retrovie. La specialità arriva al tier 3: fase iniziale più debole, da tenere d'occhio nel bilanciamento.

### 7.2 Lega dei Liberi Comuni (fanteria)

Città libere che armano le proprie milizie.
- Fanteria e picchieri: vita +20%, reggimenti +20% soldati.
- Tempo di reclutamento −20%.
- Cavalleria: danno −20%, costo +20%.
- **Guardia del Carroccio** (tier 4): 240 fanti scelti, vita 140, danno 15, +30% contro cavalleria. Costo 220 cibo / 40 legno / 160 oro.
- Gioco tipico: linee profonde e compatte che avanzano regione per regione e non si rompono.

### 7.3 Clan di Selvascura (arcieri)

Clan delle foreste, cacciatori e arcieri.
- Arcieri: portata +25%, cadenza +15%, dispersione −30%, reggimenti +25% soldati.
- Produzione di legname +20%.
- Fanteria e picchieri: danno −10%. Cavalleria: vita −20%.
- **Veterani dell'arco** (tier 4): 180 arcieri, danno 13, gittata 125 m, cadenza 2,4 s, dispersione minima. Costo 200 cibo / 180 legno / 40 oro.
- Gioco tipico: logorare a distanza, cedere terreno, colpire chi insegue.

### 7.4 Corona di Aldria (polivalente)

Regno centralizzato, nessuna punta ma nessun buco.
- Nessun modificatore di classe.
- Produzione di tutte le risorse +15%, mantenimento −15%.
- **Compagnia d'arme** (tier 4): 200 uomini d'arme con alabarda, vita 135, danno 15, +80% contro cavalleria. Costo 210 cibo / 50 legno / 160 oro.
- Gioco tipico: economia più ampia, eserciti misti, adattamento all'avversario.

## 8. Comandi

| Azione | Comando (prototipo) |
|---|---|
| Selezione | clic sinistro su uno stendardo; trascinamento per selezione multipla; Shift aggiunge |
| Movimento | clic destro: i reggimenti selezionati si muovono mantenendo la disposizione (armata) |
| Fronte | clic destro e trascinamento: definisce linea e orientamento di arrivo |
| Telecamera | WASD o frecce, rotella per lo zoom fino alla vista strategica, Q/E per ruotare, tasto centrale per trascinare |
| Gruppi | Ctrl+1…9 salva, 1…9 richiama |
| Reclutamento | pannello in basso (5 pulsanti, quelli oltre il tier attuale sono bloccati) |
| Fattoria | F, poi clic su una regione propria (Shift per costruirne più di una) |
| Evoluzione del municipio | T o pulsante nel pannello |
| Pausa / velocità | Spazio, + e − |

Allo zoom strategico i soldati spariscono e restano gli stendardi dei reggimenti in scala costante, con colore di squadra e simbolo di classe.

## 9. IA

- **Prototipo**: a regole. Ogni pochi secondi valuta le regioni vicine non possedute, i reggimenti nemici più deboli entro una distanza e la minaccia alla capitale. Economia: costruisce fattorie quando il cibo netto scende sotto una soglia, evolve il municipio quando l'esercito ha almeno 3 + 2 × tier reggimenti, altrimenti recluta seguendo la composizione preferita della civiltà tra le classi sbloccate.
- **Battaglia campale**: l'IA non costruisce né recluta; marcia verso la capitale nemica e attacca ogni reggimento nemico con forze locali adeguate (almeno l'80% di quelle avversarie entro 250 m).
- **Obiettivo**: IA a due livelli. Livello operativo (fronti, regioni di confine, priorità dei giacimenti) e livello tattico (posizionamento, aggiramenti).

## 10. Replay

Ogni partita registra automaticamente un replay leggibile **senza il gioco installato**, con un visualizzatore web separato (`replay-viewer/`).
- Il replay è a **istantanee** (posizioni e stato a intervalli regolari), non a comandi. Un replay a comandi richiederebbe di rieseguire la simulazione, cioè avere il motore nel visualizzatore e una simulazione deterministica identica su tutte le piattaforme; con la fisica in virgola mobile compilata da Burst non è garantito.
- Il formato è specificato in [`REPLAY_FORMAT.md`](REPLAY_FORMAT.md).
- Usi: rivedere le partite dal telefono, analisi post-partita (andamento delle forze, territorio, perdite), bilanciamento, debug, in futuro condivisione e commento.

## 11. Architettura tecnica

- **Motore**: Unity 6.3 LTS, pacchetti DOTS (Entities 1.5, Burst, Collections, Mathematics). Dal 6.4 i pacchetti ECS sono "core" e legati alla versione dell'editor: l'aggiornamento va fatto in un passo dedicato.
- **Simulazione (ECS)**: soldati come entità con posizione 2D sul piano (terreno piatto in M0, altezza da M1). Ogni frame si ricostruisce una griglia spaziale (hash multiplo) per la ricerca dei vicini, la separazione e la scelta dei bersagli. Le frecce sono entità balistiche. La logica per reggimento (pochi elementi) gira sul thread principale con Burst; quella per soldato (molti elementi) in job paralleli.
- **Rendering**: GPU instancing a lotti (`Graphics.RenderMeshInstanced`), con le matrici calcolate in un job Burst. Sopra una certa quota di telecamera si disegnano solo stendardi e icone.
- **Percorsi**: M0 su terreno aperto, linea retta. Da M1 *flow field* per reggimento o armata su una griglia di costo (fiumi, guadi, ponti, boschi).
- **Determinismo e multiplayer**: il multiplayer lockstep richiederebbe aritmetica a virgola fissa. Decisione da prendere entro M3; il replay a istantanee ne è indipendente.
- **Budget**: frame da 16 ms; simulazione di 20k soldati entro 4 ms, rendering entro 4 ms su PC di fascia media (obiettivi da misurare con il Profiler).

### 11.1 Simulatore e bilanciamento

Le regole vivono due volte con lo stesso contenuto: nei sistemi ECS del gioco (`game/Assets/Vexillum/Runtime/ECS`, in tempo reale dentro Unity) e nel simulatore headless `game/Assets/Vexillum/Core/Sim` (C# puro, senza Unity, a passo fisso di 0,1 s). Il simulatore usa le stesse costanti e le stesse formule e produce replay `.vxr` identici nel formato; serve a giocare migliaia di partite IA contro IA da riga di comando:

```sh
dotnet VexillumTool.dll balance --mode both --games 30 --save-dir anomalie
```

- Ogni coppia di civiltà (compresi gli specchi) si gioca su ogni seme a lati scambiati, per eliminare il vantaggio di posizione.
- Il rapporto riporta tassi di vittoria con intervallo di confidenza al 95%, vantaggio di lato, durata, pareggi per tempo e l'efficienza per classe (danno per reggimento, perdite, danno per 100 risorse).
- Le partite con esiti estremi o in stallo vengono rigiocate e salvate in replay per guardarle nel visualizzatore.
- **Limite noto**: i due codici non sono lo stesso codice. Se si cambia una regola in uno, va cambiata nell'altro; il passo fisso del simulatore (0,1 s contro il passo dei fotogrammi) e il generatore casuale a hash danno differenze statistiche piccole ma non nulle. La soluzione definitiva è far chiamare al gioco lo stesso `Core/Sim`.

## 12. Roadmap

| Tappa | Contenuto |
|---|---|
| **M0 – Prototipo di scala** (questo) | mappa a regioni, 4 classi + unità speciale, municipio a 4 tier, 4 civiltà, combattimento, cattura, economia a 3 risorse con fattorie e giacimenti, reclutamento, IA a regole, registrazione replay |
| M1 – Terreno e movimento | altezza, fiumi e boschi, flow field, formazioni, colonna di marcia |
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
