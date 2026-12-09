# Guida alle unità

Questo documento è generato dai dati del gioco (`VexillumTool docs`): i numeri sono quelli usati dalla simulazione, già con i modificatori della civiltà applicati. Non modificarlo a mano.

## Come leggere le schede

- **Reggimento**: l'unità che comandi. Ha un numero fisso di unità simulate una per una (ognuna vale 16 uomini dei valori di progetto: vita e danno sono già moltiplicati); ordini, selezione e formazione valgono per l'intero reggimento. Nessun tetto di popolazione: l'esercito è limitato dal reddito e dal mantenimento.
- **Tier**: livello del Municipio richiesto. Si sale evolvendo il Municipio (costo e tempo in fondo al documento).
- **Danno mischia / intervallo**: danno per colpo e secondi tra due colpi di ogni unità. Il danno al secondo è il rapporto.
- **Mantenimento**: cibo al secondo consumato da ogni unità viva; l'esercito intero consuma la somma.
- **Terreno**: tutte le unità rallentano in salita e accelerano un po' in discesa; da un'altura infliggono fino al +15% di danno, da un fondovalle subiscono fino al −15% (10 m di dislivello = 15%).
- **Edifici**: la mischia infligge il 50% del danno agli edifici, le frecce il 15%. Per abbatterli servono gli arieti.
- **Armi d'assedio**: arieti (edifici), mangani (soldati ammassati, danno ad area) e baliste (anti-assedio, dardo singolo). Sono deboli da sole: vanno scortate.

## Le quattro classi base

| Classe | Ruolo | Forte contro | Debole contro |
|---|---|---|---|
| Fanteria | Linea di battaglia, regge e uccide in mischia | Arcieri a contatto, picchieri senza supporto | Cavalleria in carica sul fianco, frecce prolungate |
| Picchieri | Muro anticavalleria (danno doppio contro i cavalli) | Cavalleria | Frecce, fanteria che li aggira |
| Arcieri | Danno a distanza, volée coordinate del reggimento | Fanteria lenta che avanza allo scoperto | Cavalleria, qualsiasi contatto in mischia |
| Cavalleria | Carica veloce, aggiramento dei fianchi e caccia agli arcieri | Arcieri, fanteria colta di fianco | Picchieri, fanteria in formazione |

La **carica** della cavalleria aggiunge un bonus al primo colpo dopo una corsa: funziona sul fianco e sul retro, molto meno contro un muro di picche.

## Ordine del Grifone

*Specialità: Cavalleria.* Ordine cavalleresco feudale: pochi, costosi, decisivi.

Economia: cibo ×1.05.

| Unità | Tier | Unità per reggimento | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Scudieri | 2 | 13 | 1462 | 184.62 / 1.2 | — | 3.2 m/s | 120 / 0 / 60 | 20 s | 0.0692 |
| Lancieri feudali | 2 | 13 | 1385 | 153.85 / 1.4 | — | 2.8 m/s | 110 / 40 / 30 | 20 s | 0.0692 |
| Arcieri feudali | 1 | 9 | 1167 | 83.33 / 1.4 | 150 a 90 m / 3 | 3.2 m/s | 90 / 90 / 0 | 22 s | 0.075 |
| Cavalieri del Grifone | 3 | 5 | 2560 | 288 / 1.4 | — | 8.8 m/s | 110 / 0 / 68 | 30 s | 0.192 |
| Cavalieri corazzati | 4 | 4 | 3900 | 390 / 1.4 | — | 7.6 m/s | 220 / 0 / 200 | 40 s | 0.27 |
| Arieti dell'Ordine | 2 | 1 | 2640 | 264 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 28 s | 0.144 |
| Mangani dell'Ordine | 3 | 1 | 1600 | 80 / 1.5 | 1200 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 34 s | 0.24 |
| Baliste dell'Ordine | 3 | 1 | 900 | 40 / 1.5 | 400 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 30 s | 0.12 |
| Fanti di scorta | 1 | 11 | 1145 | 147.27 / 1 | — | 4 m/s | 100 / 0 / 35 | 16 s | 0.0589 |
| Balestrieri del Grifone | 2 | 8 | 1200 | 75 / 1.4 | 240 a 75 m / 4.5 | 3 m/s | 100 / 80 / 50 | 24 s | 0.0675 |
| Cavalleggeri dell'Ordine | 1 | 6 | 1667 | 200 / 1.3 | — | 10.45 m/s | 85 / 0 / 34 | 22 s | 0.15 |
| Arcieri a cavallo dell'Ordine | 3 | 6 | 1200 | 90 / 1.4 | 120 a 70 m / 3 | 9.35 m/s | 80 / 60 / 43 | 28 s | 0.135 |
| Esploratori | 1 | 1 | 880 | 0 / 2 | — | 10.5 m/s | 12 / 0 / 0 | 3 s | 0.096 |

Schede:

- **Scudieri** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 2000 danni/s; corazza 30%.
- **Lancieri feudali** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1429 danni/s; corazza 15%.
- **Arcieri feudali** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 536 danni/s; potenza a distanza teorica 450 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalieri del Grifone** (tier 3): comportamento da cavalleria pesante; carica +125% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1029 danni/s; corazza 30%.
- **Cavalieri corazzati** (tier 4): comportamento da cavalleria pesante; carica +160% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1114 danni/s; corazza 30%. Cavalleria pesante corazzata: la carica più forte del gioco.
- **Arieti dell'Ordine** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 120 danni/s; corazza 30%; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani dell'Ordine** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 53 danni/s; perforante (ignora 40% di corazza); ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste dell'Ordine** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 27 danni/s; perforante (ignora 50% di corazza); ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Fanti di scorta** (tier 1): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 1620 danni/s; corazza 5%; ×1 contro gli edifici.
- **Balestrieri del Grifone** (tier 2): comportamento da arcieri; potenza di mischia teorica del reggimento 429 danni/s; corazza 10%; perforante (ignora 35% di corazza); potenza a distanza teorica 427 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalleggeri dell'Ordine** (tier 1): comportamento da cavalleria pesante; carica +75% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 923 danni/s; corazza 10%.
- **Arcieri a cavallo dell'Ordine** (tier 3): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 386 danni/s; corazza 5%; potenza a distanza teorica 240 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Esploratori** (tier 1): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 0 danni/s; corazza 5%.

## Lega dei Liberi Comuni

*Specialità: Fanteria.* Città libere che armano le proprie milizie.

| Unità | Tier | Unità per reggimento | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Fanti della Lega | 2 | 15 | 1648 | 192 / 1.2 | — | 3.2 m/s | 140 / 0 / 70 | 23 s | 0.072 |
| Picchieri comunali | 2 | 15 | 1483 | 160 / 1.4 | — | 2.8 m/s | 128 / 47 / 35 | 23 s | 0.072 |
| Arcieri comunali | 1 | 9 | 1167 | 83.33 / 1.4 | 150 a 90 m / 3 | 3.2 m/s | 90 / 90 / 0 | 21 s | 0.075 |
| Cavalieri cittadini | 3 | 5 | 2560 | 230.4 / 1.4 | — | 8 m/s | 132 / 0 / 96 | 29 s | 0.192 |
| Guardia del Carroccio | 4 | 15 | 2240 | 240 / 1.2 | — | 3 m/s | 220 / 40 / 160 | 39 s | 0.096 |
| Arieti comunali | 2 | 1 | 2640 | 264 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 27 s | 0.144 |
| Mangani comunali | 3 | 1 | 1600 | 80 / 1.5 | 1200 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 33 s | 0.24 |
| Baliste comunali | 3 | 1 | 900 | 40 / 1.5 | 400 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 29 s | 0.12 |
| Milizia cittadina | 1 | 14 | 1080 | 138.86 / 1 | — | 4 m/s | 116 / 0 / 41 | 19 s | 0.0555 |
| Balestrieri comunali | 2 | 8 | 1200 | 75 / 1.4 | 240 a 75 m / 4.5 | 3 m/s | 100 / 80 / 50 | 23 s | 0.0675 |
| Cavalleggeri cittadini | 2 | 6 | 1667 | 160 / 1.3 | — | 9.5 m/s | 102 / 0 / 48 | 21 s | 0.15 |
| Arcieri a cavallo comunali | 3 | 6 | 1200 | 72 / 1.4 | 120 a 70 m / 3 | 8.5 m/s | 96 / 72 / 60 | 27 s | 0.135 |
| Esploratori | 1 | 1 | 880 | 0 / 2 | — | 10.5 m/s | 12 / 0 / 0 | 2 s | 0.096 |

Schede:

- **Fanti della Lega** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 2400 danni/s; corazza 30%.
- **Picchieri comunali** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1714 danni/s; corazza 15%.
- **Arcieri comunali** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 536 danni/s; potenza a distanza teorica 450 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalieri cittadini** (tier 3): comportamento da cavalleria pesante; carica +100% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 823 danni/s; corazza 30%.
- **Guardia del Carroccio** (tier 4): comportamento da fanteria pesante; ×1.3 contro la cavalleria; potenza di mischia teorica del reggimento 3000 danni/s; corazza 30%. Fanteria scelta a difesa del carro-stendardo: non arretra.
- **Arieti comunali** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 120 danni/s; corazza 30%; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani comunali** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 53 danni/s; perforante (ignora 40% di corazza); ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste comunali** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 27 danni/s; perforante (ignora 50% di corazza); ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Milizia cittadina** (tier 1): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 1944 danni/s; corazza 5%; ×1 contro gli edifici.
- **Balestrieri comunali** (tier 2): comportamento da arcieri; potenza di mischia teorica del reggimento 429 danni/s; corazza 10%; perforante (ignora 35% di corazza); potenza a distanza teorica 427 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalleggeri cittadini** (tier 2): comportamento da cavalleria pesante; carica +60% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 738 danni/s; corazza 10%.
- **Arcieri a cavallo comunali** (tier 3): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 309 danni/s; corazza 5%; potenza a distanza teorica 240 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Esploratori** (tier 1): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 0 danni/s; corazza 5%.

## Clan di Selvascura

*Specialità: Arcieri.* Clan delle foreste, cacciatori e arcieri.

Economia: legno ×1.2.

| Unità | Tier | Unità per reggimento | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Guerrieri del clan | 2 | 13 | 1538 | 175.38 / 1.2 | — | 3.2 m/s | 120 / 0 / 60 | 20 s | 0.0692 |
| Lance di frassino | 2 | 13 | 1385 | 146.15 / 1.4 | — | 2.8 m/s | 110 / 40 / 30 | 20 s | 0.0692 |
| Arcieri lunghi | 1 | 12 | 1097 | 78.33 / 1.4 | 155.1 a 113 m / 2.61 | 3.2 m/s | 90 / 90 / 0 | 22 s | 0.0705 |
| Cacciatori a cavallo | 3 | 5 | 2048 | 288 / 1.4 | — | 8 m/s | 110 / 0 / 80 | 30 s | 0.192 |
| Veterani dell'arco | 4 | 11 | 1391 | 130.91 / 1.4 | 212.73 a 125 m / 2.4 | 3.4 m/s | 200 / 180 / 40 | 40 s | 0.0982 |
| Arieti del clan | 2 | 1 | 2640 | 264 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 28 s | 0.144 |
| Mangani del clan | 3 | 1 | 1600 | 80 / 1.5 | 1200 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 34 s | 0.24 |
| Baliste del clan | 3 | 1 | 900 | 40 / 1.5 | 400 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 30 s | 0.12 |
| Esploratori del clan | 1 | 11 | 1145 | 147.27 / 1 | — | 4 m/s | 100 / 0 / 35 | 16 s | 0.0589 |
| Balestrieri del clan | 2 | 8 | 1200 | 75 / 1.4 | 264 a 75 m / 4.5 | 3 m/s | 100 / 80 / 50 | 24 s | 0.0675 |
| Cavalleggeri del clan | 2 | 6 | 1333 | 200 / 1.3 | — | 9.5 m/s | 85 / 0 / 40 | 22 s | 0.15 |
| Arcieri a cavallo del clan | 3 | 7 | 1280 | 96 / 1.4 | 140.8 a 88 m / 2.61 | 8.5 m/s | 80 / 60 / 50 | 28 s | 0.144 |
| Esploratori | 1 | 1 | 880 | 0 / 2 | — | 10.5 m/s | 12 / 0 / 0 | 3 s | 0.096 |

Schede:

- **Guerrieri del clan** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 1900 danni/s; corazza 30%.
- **Lance di frassino** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1357 danni/s; corazza 15%.
- **Arcieri lunghi** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 671 danni/s; potenza a distanza teorica 713 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cacciatori a cavallo** (tier 3): comportamento da cavalleria pesante; carica +100% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1029 danni/s; corazza 30%.
- **Veterani dell'arco** (tier 4): comportamento da arcieri; potenza di mischia teorica del reggimento 1029 danni/s; corazza 5%; potenza a distanza teorica 975 danni/s a bersaglio centrato (le frecce si disperdono con la distanza). Arcieri veterani: gittata e precisione superiori a ogni altro tiratore.
- **Arieti del clan** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 120 danni/s; corazza 30%; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani del clan** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 53 danni/s; perforante (ignora 40% di corazza); ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste del clan** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 27 danni/s; perforante (ignora 50% di corazza); ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Esploratori del clan** (tier 1): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 1620 danni/s; corazza 5%; ×1 contro gli edifici.
- **Balestrieri del clan** (tier 2): comportamento da arcieri; potenza di mischia teorica del reggimento 429 danni/s; corazza 10%; perforante (ignora 35% di corazza); potenza a distanza teorica 469 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalleggeri del clan** (tier 2): comportamento da cavalleria pesante; carica +60% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 923 danni/s; corazza 10%.
- **Arcieri a cavallo del clan** (tier 3): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 480 danni/s; corazza 5%; potenza a distanza teorica 378 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Esploratori** (tier 1): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 0 danni/s; corazza 5%.

## Corona di Aldria

*Specialità: Polivalente.* Regno centralizzato, nessuna punta ma nessun buco.

| Unità | Tier | Unità per reggimento | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Fanteria regia | 2 | 13 | 1538 | 184.62 / 1.2 | — | 3.2 m/s | 120 / 0 / 60 | 20 s | 0.0692 |
| Picchieri regi | 2 | 13 | 1385 | 153.85 / 1.4 | — | 2.8 m/s | 110 / 40 / 30 | 20 s | 0.0692 |
| Arcieri regi | 1 | 9 | 1167 | 83.33 / 1.4 | 150 a 90 m / 3 | 3.2 m/s | 90 / 90 / 0 | 22 s | 0.075 |
| Cavalleria regia | 3 | 5 | 2560 | 288 / 1.4 | — | 8 m/s | 110 / 0 / 80 | 30 s | 0.192 |
| Compagnia d'arme | 4 | 13 | 2077 | 230.77 / 1.3 | — | 3.1 m/s | 210 / 50 / 160 | 40 s | 0.0923 |
| Arieti regi | 2 | 1 | 2640 | 264 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 28 s | 0.144 |
| Mangani regi | 3 | 1 | 1600 | 80 / 1.5 | 1200 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 34 s | 0.24 |
| Baliste regi | 3 | 1 | 900 | 40 / 1.5 | 400 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 30 s | 0.12 |
| Fanteria leggera regia | 1 | 11 | 1145 | 147.27 / 1 | — | 4 m/s | 100 / 0 / 35 | 16 s | 0.0589 |
| Balestrieri regi | 2 | 8 | 1200 | 75 / 1.4 | 240 a 75 m / 4.5 | 3 m/s | 100 / 80 / 50 | 24 s | 0.0675 |
| Cavalleria leggera regia | 2 | 6 | 1667 | 200 / 1.3 | — | 9.5 m/s | 85 / 0 / 40 | 22 s | 0.15 |
| Arcieri a cavallo regi | 3 | 6 | 1200 | 90 / 1.4 | 120 a 70 m / 3 | 8.5 m/s | 80 / 60 / 50 | 28 s | 0.135 |
| Esploratori | 1 | 1 | 880 | 0 / 2 | — | 10.5 m/s | 12 / 0 / 0 | 3 s | 0.096 |

Schede:

- **Fanteria regia** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 2000 danni/s; corazza 30%.
- **Picchieri regi** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1429 danni/s; corazza 15%.
- **Arcieri regi** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 536 danni/s; potenza a distanza teorica 450 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalleria regia** (tier 3): comportamento da cavalleria pesante; carica +100% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1029 danni/s; corazza 30%.
- **Compagnia d'arme** (tier 4): comportamento da picchieri; ×1.8 contro la cavalleria; potenza di mischia teorica del reggimento 2308 danni/s; corazza 15%. Uomini d'arme con alabarda: buoni contro fanteria e cavalleria.
- **Arieti regi** (tier 2): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 120 danni/s; corazza 30%; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani regi** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 53 danni/s; perforante (ignora 40% di corazza); ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste regi** (tier 3): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 27 danni/s; perforante (ignora 50% di corazza); ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Fanteria leggera regia** (tier 1): comportamento da fanteria pesante; potenza di mischia teorica del reggimento 1620 danni/s; corazza 5%; ×1 contro gli edifici.
- **Balestrieri regi** (tier 2): comportamento da arcieri; potenza di mischia teorica del reggimento 429 danni/s; corazza 10%; perforante (ignora 35% di corazza); potenza a distanza teorica 427 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalleria leggera regia** (tier 2): comportamento da cavalleria pesante; carica +60% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 923 danni/s; corazza 10%.
- **Arcieri a cavallo regi** (tier 3): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 386 danni/s; corazza 5%; potenza a distanza teorica 240 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Esploratori** (tier 1): comportamento da cavalleria pesante; potenza di mischia teorica del reggimento 0 danni/s; corazza 5%.

## Evoluzione del Municipio

| Verso | Nome | Cibo | Legno | Oro | Tempo |
|---|---|---|---|---|---|
| Tier 2 | Castello | 300 | 250 | 100 | 45 s |
| Tier 3 | Città murata | 600 | 400 | 300 | 75 s |
| Tier 4 | Capitale | 900 | 600 | 600 | 105 s |

Sblocchi: tier 1 fanteria leggera e arcieri; tier 2 fanteria pesante, picchieri, balestrieri, cavalleria leggera e arieti; tier 3 cavalleria pesante, arcieri a cavallo, mangani e baliste; tier 4 l'unità speciale della civiltà.

## Edifici

| Edificio | Punti vita | Costo | Costruzione | Produzione |
|---|---|---|---|---|---|
| municipio | 10000 | — | — | base 1.5 cibo, 0.8 legno, 0.6 oro al secondo; addestra fanteria leggera e evolve |
| fattoria | 800 | 60 legno | 30 s | 1 cibo/s, solo se entro 55 m da un granaio o dal Municipio che ne serve al massimo 8 |
| segheria | 1500 | 80 legno | 20 s | 0.45 legno/s (su un giacimento di legno) |
| miniera | 1500 | 100 legno | 20 s | 0.35 oro/s (su un giacimento d'oro) |
| torre | 1800 | 120 legno + 40 oro | 25 s | tiro diretto, 3 dardi da 12 ogni 1,5 s fino a 75 m |
| muro | 4500 | 30 legno (tier 2) | 6 s | sbarra il passo ai nemici (non ai propri soldati); si abbatte con gli arieti |
| castello | 9000 | 500 legno + 400 oro (tier 3) | 90 s | 8 dardi da 12 ogni 1,5 s fino a 95 m; rende serviti i cantieri entro 110 m |
| fabbro | 2500 | 150 legno + 50 oro (tier 2) | 30 s | sblocca i potenziamenti di attacco e armatura (uno per giocatore) |
| caserma | 3000 | 150 legno | 30 s | addestra fanteria leggera, fanteria pesante e picchieri (una unità alla volta, con coda e autoproduzione) |
| tiro con l'arco | 3000 | 150 legno | 30 s | addestra arcieri e balestrieri |
| scuderia | 3000 | 175 legno + 25 oro | 35 s | addestra cavalleria leggera, cavalleria pesante e arcieri a cavallo |
| laboratorio d'assedio | 3000 | 200 legno + 50 oro (tier 2) | 40 s | costruisce arieti, mangani e baliste |
| università | 3500 | 250 legno + 150 oro (tier 3) | 60 s | ricerca le tecnologie maggiori (una alla volta, ciascuna una volta sola) |
| granaio | 2500 | 120 legno | 50 s | centro del cibo: serve fino a 8 fattorie entro 55 m (massimo 5 granai) |

L'unità unica di ogni civiltà (classe Speciale) si addestra solo nel Castello.

## Tecnologie

Una ricerca alla volta per tipo di edificio; edifici diversi ricercano in parallelo. Il Municipio vale anche come granaio. Le tecnologie del castello sono riservate alla civiltà indicata.

| Tecnologia | Edificio | Costo | Ricerca | Requisiti | Effetto |
|---|---|---|---|---|---|
| architettura | università | 300 legno + 200 oro | 60 s | tier 4, dopo muratura | edifici +10% punti vita e −10% danni subiti |
| balistica | università | 250 legno + 300 oro | 60 s | tier 3 | +15% di danno a distanza |
| ingegneria d'assedio | università | 300 legno + 300 oro | 75 s | tier 3 | +25% di danno dell'assedio agli edifici |
| muratura | università | 175 legno + 150 oro | 50 s | tier 3 | edifici +10% punti vita e −10% danni subiti |
| argano | università | 200 legno + 100 oro | 40 s | tier 3 | cantieri e miglioramenti degli estrattori +20% più veloci |
| torre di guardia | università | 100 legno + 250 oro | 40 s | tier 3 | torri livello 1: +25% punti vita, +30% danno, +5 m di portata |
| torre fortificata | università | 250 legno + 400 oro | 60 s | tier 3, dopo torre di guardia | torri livello 2: +50% punti vita, +60% danno, +10 m, 4 dardi |
| bastione | università | 400 legno + 600 oro | 80 s | tier 4, dopo torre fortificata | torri livello 3: +75% punti vita, +90% danno, +15 m, 5 dardi |
| mura fortificate | università | 200 legno + 100 oro | 50 s | tier 3 | muri +50% punti vita |
| chimica | università | 300 legno + 300 oro | 70 s | tier 4, dopo balistica | altro +10% di danno a distanza |
| rotazione delle colture | granaio | 150 legno + 50 oro | 40 s | tier 1 | fattorie +20% cibo |
| aratro pesante | granaio | 300 legno + 150 oro | 60 s | tier 2, dopo rotazione delle colture | fattorie +20% cibo |
| sergenti istruttori | caserma | 150 legno + 100 oro | 40 s | tier 2 | fanteria (leggera, pesante, picchieri): addestramento −25% di tempo |
| maestri d'arco | tiro con l'arco | 150 legno + 100 oro | 40 s | tier 2 | arcieri e balestrieri: addestramento −25% di tempo |
| stallieri | scuderia | 150 legno + 150 oro | 50 s | tier 3 | cavalleria: addestramento −25% di tempo |
| allevamento | scuderia | 200 legno + 200 oro | 50 s | tier 2 | cavalleria +20% punti vita (subisce 1/1,2 del danno) |
| marcia forzata | caserma | 200 legno + 200 oro | 50 s | tier 3 | fanteria +10% di velocità |
| carica del Grifone | castello | 300 legno + 400 oro | 60 s | tier 3 | solo Grifone: carica della cavalleria +50% |
| carroccio | castello | 300 legno + 400 oro | 60 s | tier 3 | solo Comuni: la fanteria subisce −15% di danni |
| archi lunghi | castello | 300 legno + 400 oro | 60 s | tier 3 | solo Selvascura: tiratori +15% di portata |
| tesoro della Corona | castello | 300 legno + 400 oro | 60 s | tier 3 | solo Aldria: oro +20% |
| caditoie | università | 200 legno + 200 oro | 50 s | tier 3 | torri e castelli +50% di danno ai nemici sotto le mura (entro 12 m dal bordo) |
| medicina | università | 150 legno + 250 oro | 50 s | tier 3 | reggimenti fuori combattimento entro 80 m da Municipio, castello, università o edificio di addestramento: +1,5% punti vita al secondo |

## Potenziamenti del fabbro

Cinque linee, tre livelli ciascuna, una ricerca alla volta per giocatore. Il livello L richiede un Fabbro completo e un Municipio di tier L + 1. Armi: +10% di danno per livello; armature: +5% di corazza per livello (massimo 80% in totale).

| Livello | Costo | Durata |
|---|---|---|
| 1 | 100 legno + 100 oro | 40 s |
| 2 | 250 legno + 250 oro | 70 s |
| 3 | 500 legno + 500 oro | 100 s |

Linee: Armi da mischia, Armi da tiro, Armatura della fanteria, Armatura della cavalleria, Armatura dei tiratori.

## Miglioramenti degli estrattori

| Livello | Municipio | Costo | Durata | Resa |
|---|---|---|---|---|---|
| 2 | tier 2 | 200 legno + 120 oro | 30 s | ×2.2 (segheria 0.99 legno/s, miniera 0.77 oro/s) |
| 3 | tier 3 | 500 legno + 400 oro | 60 s | ×4 (segheria 1.8 legno/s, miniera 1.4 oro/s) |

