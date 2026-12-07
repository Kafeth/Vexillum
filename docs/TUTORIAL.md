# Tutorial: la tua prima partita

Percorso in sei passi sulla mappa **Valle del Falco**. Le schede complete delle unità sono in [UNITS.md](UNITS.md). Il tutorial descrive le regole e i comandi del gioco Unity attuale (edifici e giacimenti, senza zone conquistate, senza morale né rifornimenti). F1 in partita mostra tutti i comandi.

## 1. Cosa devi sapere in un minuto

- Vinci **distruggendo il Municipio nemico** (10.000 punti vita). Se perdi il tuo, perdi la partita.
- Non ci sono zone da conquistare: costruisci dove vuoi, sul terreno praticabile e abbastanza piano.
- Si parte **senza soldati**: solo Municipio e due fattorie.
- Tre risorse: **cibo** (fattorie, e il consumo dell'esercito lo drena), **legno** e **oro** (solo dai giacimenti della mappa, con un estrattore costruito sopra).
- Comandi **reggimenti**, non singoli soldati: ognuno è un blocco di unità (ogni unità vale 16 uomini) che marcia e combatte in formazione finché non è annientato. Gli edifici addestrano unità singole; i reggimenti si formano raggruppandole.
- La mappa è **simmetrica** (specchio sull'asse centrale): nessun lato è avvantaggiato.

## 2. Leggere la mappa

- Le **basi** stanno su due terrazze ai lati opposti. Il Municipio è già costruito, con due fattorie.
- I **giacimenti** sono coppie speculari: legno vicino alla base, oro un po' più avanti, e un oro centrale sulla collina che divide la valle. Più lontano dalla base = più ricco di contesa, non di produzione.
- Le **montagne** e le pareti ripide sono impraticabili: i reggimenti le aggirano da soli (trovano il percorso). Le **alture** sono praticabili ma rallentano la salita.
- Chi sta più in alto infligge fino al **+15% di danno**, chi sta più in basso lo subisce al −15%. Le frecce dall'alto contano.

## 3. Primi minuti: economia

1. Hai 600 cibo, 400 legno, 300 oro. Il Municipio produce una piccola base di tutto.
2. **Lavoratori**: parti con 3 lavoratori davanti al Municipio. Sono gli unici che costruiscono: un cantiere avanza solo se almeno un lavoratore ci lavora, e più lavoratori lo finiscono prima (ognuno in più aggiunge il 60%). Se ne addestrano altri al Municipio (50 cibo, 12 s; tasto V, Maiusc+V per cinque). Il tasto «.» seleziona il prossimo lavoratore libero; un lavoratore libero va da solo al cantiere vicino (entro 70 m). Clic destro di un lavoratore su un cantiere o su un edificio danneggiato: ci lavora (anche per ripararlo). I reggimenti nemici vicini li uccidono: tienili lontano dagli scontri.
3. **Costruisci fattorie** (pannello «Costruisci» a sinistra, o quello del lavoratore selezionato, poi clic sul terreno; 60 legno, 30 s di lavoro): ci va il lavoratore selezionato, altrimenti il più vicino libero. Una fattoria produce solo entro 55 m da un granaio o dal Municipio, che ne servono 6 ciascuno: oltre la sesta costruisci un **granaio** (120 legno). L'anteprima è verde dove si può costruire, rossa dove no.
4. **Si parte senza soldati**. Seleziona il Municipio (clic) e addestra **fanteria leggera** (clic: una unità; Maiusc+clic: un reggimento intero). Le unità compaiono una alla volta davanti al Municipio e si radunano nel pannello **Reclute** in basso a sinistra: «Forma» crea il reggimento (almeno 3 unità), oppure spunta «Raggruppa da solo». Gli **arcieri** si addestrano al Tiro con l'arco, da costruire.
5. Con un edificio selezionato, clic destro sul terreno fissa il **punto di raduno**: i reggimenti appena formati ci vanno da soli.
6. Tieni d'occhio il saldo del cibo nella barra in alto (è già al netto del consumo dell'esercito): se scende sotto zero, il cibo si esaurisce e non puoi più addestrare.

## 4. Giacimenti: conquistare e tenere

1. Seleziona un reggimento e portalo **su un giacimento libero** (clic destro; alberi = legno, rocce dorate = oro).
2. Piazza lì una **segheria** (80 legno, 20 s) o una **miniera** (100 legno, 20 s): l'anteprima si aggancia da sola al giacimento libero più vicino. Ci va a piedi un lavoratore: scortalo, perché i reggimenti nemici lo uccidono e senza lavoratori il cantiere si ferma. Un cantiere sbagliato si demolisce (Canc) con il 75% di rimborso.
3. Un estrattore ha punti vita e può essere **distrutto**: il nemico lo abbatte e costruisce il suo sopra. Per tenerlo devi difenderlo, non basta costruirlo.
4. Gli arcieri fanno poco danno agli edifici (15%), la mischia molto di più (50%): per abbattere un estrattore o il Municipio manda **fanteria**.

## 5. Evolvere il Municipio

Il Municipio sale di tier pagando risorse e tempo (valori in UNITS.md): Borgo → Castello → Città murata → Capitale.

| Tier | Sblocca |
|---|---|
| 1 | Fanteria leggera, arcieri |
| 2 | Fanteria pesante, picchieri, balestrieri, cavalleria leggera, arieti, muri, fabbro |
| 3 | Cavalleria pesante, arcieri a cavallo, mangani, baliste, castelli |
| 4 | L'unità speciale della civiltà |

Mentre evolve, il Municipio continua a funzionare. Se viene distrutto la partita finisce, quindi non lasciarlo scoperto.

## 5a. Corazza, balestrieri e fabbro

- Le unità pesanti hanno una **corazza** che riduce il danno. Gli arcieri semplici la scalfiscono appena: contro fanteria e cavalleria pesanti servono i **balestrieri**, i cui colpi ignorano parte della corazza.
- La **fanteria leggera** è economica e veloce: ottima per abbattere edifici e per le prime fasi, fragile contro cavalleria e frecce.
- La **cavalleria leggera** è la risposta alle armi d'assedio e ai tiratori; i **picchieri** fermano ogni cavalleria.
- Il **Fabbro** (tier 2) migliora tutto l'esercito: armi da mischia e da tiro, armatura di fanteria, cavalleria e tiratori. Si ricerca un livello alla volta.

## 5b. Assedio e fortificazioni

- **Ariete**: l'unico modo rapido per abbattere edifici e muri. Contro i soldati vale poco: scortalo.
- **Mangano**: lancia pietre ad area da lontano; punisce i reggimenti fermi e ammassati. Fragile e impreciso sui bersagli in movimento.
- **Balista**: dardo singolo preciso; spara per prima alle armi d'assedio nemiche. È la risposta ad arieti e mangani, ma cade se la cavalleria la raggiunge.
- **Torre** (tier 1): difende gli estrattori. **Muro** (tier 2): sbarra il passo ai nemici, non ai tuoi. **Castello** (tier 3): fortezza che spara e estende il territorio servito di 110 m.

## 6. Combattere

- **Fianchi e retro**: la cavalleria che carica sul fianco o sul retro (corsa lunga prima del colpo) vale molto più di una carica frontale. Contro una fila di picchieri vale poco.
- **Picchieri sul fronte** contro la cavalleria nemica; **arcieri dietro** la fanteria; **fanteria al centro**.
- **Altura prima di tutto**: se puoi scegliere, aspetta il nemico in cima e fai combattere lui in salita.
- **Formazioni** (pulsanti nel pannello del reggimento): **colonna** per le marce lunghe (+25% di velocità, ma si subisce il 30% di danno in più: torna in linea prima del contatto); **quadrato** per fanteria e picchieri minacciati dalla cavalleria (metà del danno dalle sue cariche, ma lento e più esposto alle frecce); **cuneo** per la cavalleria che deve caricare (urto più forte, fianchi più esposti in mischia); **ordine sparso** per i tiratori sotto le frecce nemiche (meno colpiti, deboli in mischia).
- Non c'è morale: un reggimento non scappa. Una battaglia persa si perde fino in fondo, quindi **ritira tu** i reggimenti in svantaggio prima di perderli.
- Non attaccare il Municipio nemico senza superiorità: ha molti punti vita e il nemico ha tutto il tempo di addestrare difensori. Prima i giacimenti, poi la pressione.

## Il piano in breve

1. Fattorie vicine, due reggimenti di fanteria e arcieri subito.
2. Un reggimento su legno e oro vicini, estrattori piazzati e **difesi**.
3. Evolvi al tier 2 appena l'esercito è di 3–5 reggimenti; picchieri se il nemico ha cavalleria.
4. Contendi l'oro centrale dall'altura.
5. A superiorità netta, assedia il Municipio con la fanteria, con arcieri e cavalleria a proteggerla.

## Esercizi

1. Sulla Valle del Falco, costruisci un estrattore d'oro su un giacimento centrale e difendilo per 2 minuti.
2. Con la civiltà dei Comuni, batti un esercito di cavalleria senza perdere un reggimento di picchieri.
3. Su Passo del Corvo, tieni le alture di guardia e blocca il valico con un solo reggimento di arcieri e uno di fanteria.
