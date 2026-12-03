# Guida alle unità

Questo documento è generato dai dati del gioco (`VexillumTool docs`): i numeri sono quelli usati dalla simulazione, già con i modificatori della civiltà applicati. Non modificarlo a mano.

## Come leggere le schede

- **Reggimento**: l'unità che comandi. Ha un numero fisso di soldati simulati uno per uno; ordini, selezione e formazione valgono per l'intero reggimento.
- **Tier**: livello del Municipio richiesto. Si sale evolvendo il Municipio (costo e tempo in fondo al documento).
- **Danno mischia / intervallo**: danno per colpo e secondi tra due colpi di ogni soldato. Il danno al secondo è il rapporto.
- **Mantenimento**: cibo al secondo consumato da ogni soldato vivo; l'esercito intero consuma la somma.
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

| Unità | Tier | Soldati | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Scudieri | 1 | 200 | 85 | 12 / 1.2 | — | 3.2 m/s | 120 / 0 / 60 | 20 s | 0.0015 |
| Lancieri feudali | 2 | 200 | 90 | 10 / 1.4 | — | 2.8 m/s | 110 / 40 / 30 | 20 s | 0.0015 |
| Balestrieri | 1 | 150 | 70 | 5 / 1.4 | 9 a 90 m / 3 | 3.2 m/s | 90 / 90 / 0 | 22 s | 0.0015 |
| Cavalieri del Grifone | 3 | 80 | 160 | 18 / 1.4 | — | 8.8 m/s | 160 / 0 / 102 | 30 s | 0.0052 |
| Cavalieri corazzati | 4 | 60 | 260 | 26 / 1.4 | — | 7.6 m/s | 220 / 0 / 200 | 40 s | 0.006 |
| Arieti dell'Ordine | 2 | 12 | 220 | 22 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 28 s | 0.004 |
| Mangani dell'Ordine | 3 | 20 | 80 | 4 / 1.5 | 60 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 34 s | 0.004 |
| Baliste dell'Ordine | 3 | 10 | 90 | 4 / 1.5 | 40 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 30 s | 0.004 |

Schede:

- **Scudieri** (tier 1): comportamento da fanteria; potenza di mischia teorica del reggimento 2000 danni/s.
- **Lancieri feudali** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1429 danni/s.
- **Balestrieri** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 536 danni/s; potenza a distanza teorica 450 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalieri del Grifone** (tier 3): comportamento da cavalleria; carica +125% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1029 danni/s.
- **Cavalieri corazzati** (tier 4): comportamento da cavalleria; carica +160% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1114 danni/s. Cavalleria pesante corazzata: la carica più forte del gioco.
- **Arieti dell'Ordine** (tier 2): comportamento da fanteria; potenza di mischia teorica del reggimento 120 danni/s; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani dell'Ordine** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 53 danni/s; ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste dell'Ordine** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 27 danni/s; ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).

## Lega dei Liberi Comuni

*Specialità: Fanteria.* Città libere che armano le proprie milizie.

| Unità | Tier | Soldati | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Fanti della Lega | 1 | 240 | 120 | 12 / 1.2 | — | 3.2 m/s | 120 / 0 / 60 | 16 s | 0.0015 |
| Picchieri comunali | 2 | 240 | 108 | 10 / 1.4 | — | 2.8 m/s | 110 / 40 / 30 | 16 s | 0.0015 |
| Balestrieri comunali | 1 | 150 | 70 | 5 / 1.4 | 9 a 90 m / 3 | 3.2 m/s | 90 / 90 / 0 | 18 s | 0.0015 |
| Cavalieri cittadini | 3 | 80 | 160 | 14.4 / 1.4 | — | 8 m/s | 192 / 0 / 144 | 24 s | 0.004 |
| Guardia del Carroccio | 4 | 240 | 140 | 15 / 1.2 | — | 3 m/s | 220 / 40 / 160 | 32 s | 0.002 |
| Arieti comunali | 2 | 12 | 220 | 22 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 22 s | 0.004 |
| Mangani comunali | 3 | 20 | 80 | 4 / 1.5 | 60 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 27 s | 0.004 |
| Baliste comunali | 3 | 10 | 90 | 4 / 1.5 | 40 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 24 s | 0.004 |

Schede:

- **Fanti della Lega** (tier 1): comportamento da fanteria; potenza di mischia teorica del reggimento 2400 danni/s.
- **Picchieri comunali** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1714 danni/s.
- **Balestrieri comunali** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 536 danni/s; potenza a distanza teorica 450 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalieri cittadini** (tier 3): comportamento da cavalleria; carica +100% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 823 danni/s.
- **Guardia del Carroccio** (tier 4): comportamento da fanteria; ×1.3 contro la cavalleria; potenza di mischia teorica del reggimento 3000 danni/s. Fanteria scelta a difesa del carro-stendardo: non arretra.
- **Arieti comunali** (tier 2): comportamento da fanteria; potenza di mischia teorica del reggimento 120 danni/s; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani comunali** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 53 danni/s; ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste comunali** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 27 danni/s; ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).

## Clan di Selvascura

*Specialità: Arcieri.* Clan delle foreste, cacciatori e arcieri.

Economia: legno ×1.2.

| Unità | Tier | Soldati | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Guerrieri del clan | 1 | 200 | 100 | 10.8 / 1.2 | — | 3.2 m/s | 120 / 0 / 60 | 20 s | 0.0015 |
| Lance di frassino | 2 | 200 | 90 | 9 / 1.4 | — | 2.8 m/s | 110 / 40 / 30 | 20 s | 0.0015 |
| Arcieri lunghi | 1 | 188 | 70 | 5 / 1.4 | 9 a 113 m / 2.61 | 3.2 m/s | 90 / 90 / 0 | 22 s | 0.0015 |
| Cacciatori a cavallo | 3 | 80 | 128 | 18 / 1.4 | — | 8 m/s | 160 / 0 / 120 | 30 s | 0.004 |
| Veterani dell'arco | 4 | 180 | 85 | 8 / 1.4 | 13 a 125 m / 2.4 | 3.4 m/s | 200 / 180 / 40 | 40 s | 0.002 |
| Arieti del clan | 2 | 12 | 220 | 22 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 28 s | 0.004 |
| Mangani del clan | 3 | 20 | 80 | 4 / 1.5 | 60 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 34 s | 0.004 |
| Baliste del clan | 3 | 10 | 90 | 4 / 1.5 | 40 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 30 s | 0.004 |

Schede:

- **Guerrieri del clan** (tier 1): comportamento da fanteria; potenza di mischia teorica del reggimento 1800 danni/s.
- **Lance di frassino** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1286 danni/s.
- **Arcieri lunghi** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 671 danni/s; potenza a distanza teorica 649 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cacciatori a cavallo** (tier 3): comportamento da cavalleria; carica +100% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1029 danni/s.
- **Veterani dell'arco** (tier 4): comportamento da arcieri; potenza di mischia teorica del reggimento 1029 danni/s; potenza a distanza teorica 975 danni/s a bersaglio centrato (le frecce si disperdono con la distanza). Arcieri veterani: gittata e precisione superiori a ogni altro tiratore.
- **Arieti del clan** (tier 2): comportamento da fanteria; potenza di mischia teorica del reggimento 120 danni/s; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani del clan** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 53 danni/s; ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste del clan** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 27 danni/s; ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).

## Corona di Aldria

*Specialità: Polivalente.* Regno centralizzato, nessuna punta ma nessun buco.

Economia: cibo ×1.15; legno ×1.15; oro ×1.15; mantenimento ×0.85.

| Unità | Tier | Soldati | Vita | Mischia (danno / s) | Gittata (danno / s) | Velocità | Costo (cibo / legno / oro) | Addestr. | Mant. |
|---|---|---|---|---|---|---|---|---|---|
| Fanteria regia | 1 | 200 | 100 | 12 / 1.2 | — | 3.2 m/s | 120 / 0 / 60 | 20 s | 0.0015 |
| Picchieri regi | 2 | 200 | 90 | 10 / 1.4 | — | 2.8 m/s | 110 / 40 / 30 | 20 s | 0.0015 |
| Arcieri regi | 1 | 150 | 70 | 5 / 1.4 | 9 a 90 m / 3 | 3.2 m/s | 90 / 90 / 0 | 22 s | 0.0015 |
| Cavalleria regia | 3 | 80 | 160 | 18 / 1.4 | — | 8 m/s | 160 / 0 / 120 | 30 s | 0.004 |
| Compagnia d'arme | 4 | 200 | 135 | 15 / 1.3 | — | 3.1 m/s | 210 / 50 / 160 | 40 s | 0.002 |
| Arieti regi | 2 | 12 | 220 | 22 / 2.2 | — | 2.4 m/s | 100 / 180 / 60 | 28 s | 0.004 |
| Mangani regi | 3 | 20 | 80 | 4 / 1.5 | 60 a 150 m / 9 | 1.9 m/s | 120 / 220 / 140 | 34 s | 0.004 |
| Baliste regi | 3 | 10 | 90 | 4 / 1.5 | 40 a 130 m / 4 | 2.2 m/s | 80 / 200 / 100 | 30 s | 0.004 |

Schede:

- **Fanteria regia** (tier 1): comportamento da fanteria; potenza di mischia teorica del reggimento 2000 danni/s.
- **Picchieri regi** (tier 2): comportamento da picchieri; ×2 contro la cavalleria; potenza di mischia teorica del reggimento 1429 danni/s.
- **Arcieri regi** (tier 1): comportamento da arcieri; potenza di mischia teorica del reggimento 536 danni/s; potenza a distanza teorica 450 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Cavalleria regia** (tier 3): comportamento da cavalleria; carica +100% al primo colpo dopo una corsa; potenza di mischia teorica del reggimento 1029 danni/s.
- **Compagnia d'arme** (tier 4): comportamento da picchieri; ×1.8 contro la cavalleria; potenza di mischia teorica del reggimento 2308 danni/s. Uomini d'arme con alabarda: buoni contro fanteria e cavalleria.
- **Arieti regi** (tier 2): comportamento da fanteria; potenza di mischia teorica del reggimento 120 danni/s; ×8 contro gli edifici; solo ×0.3 contro i soldati.
- **Mangani regi** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 53 danni/s; ×5 contro gli edifici; danno ad area (raggio 7 m); potenza a distanza teorica 133 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).
- **Baliste regi** (tier 3): comportamento da fanteria; potenza di mischia teorica del reggimento 27 danni/s; ×5 contro le armi d'assedio nemiche (colpo singolo preciso); potenza a distanza teorica 100 danni/s a bersaglio centrato (le frecce si disperdono con la distanza).

## Evoluzione del Municipio

| Verso | Nome | Cibo | Legno | Oro | Tempo |
|---|---|---|---|---|---|
| Tier 2 | Castello | 300 | 250 | 100 | 45 s |
| Tier 3 | Città murata | 600 | 400 | 300 | 75 s |
| Tier 4 | Capitale | 900 | 600 | 600 | 105 s |

Sblocchi: tier 1 fanteria e arcieri; tier 2 picchieri e arieti; tier 3 cavalleria, mangani e baliste; tier 4 l'unità speciale della civiltà.

## Edifici

| Edificio | Punti vita | Costo | Costruzione | Produzione |
|---|---|---|---|---|
| municipio | 20000 | — | — | base 2 cibo, 1.5 legno, 1 oro al secondo; addestra e evolve |
| fattoria | 800 | 60 legno | 15 s | 1.5 cibo/s |
| segheria | 1500 | 80 legno | 20 s | 1 legno/s (su un giacimento di legno) |
| miniera | 1500 | 100 legno | 20 s | 0.7 oro/s (su un giacimento d'oro) |
| torre | 1800 | 120 legno + 40 oro | 25 s | tiro diretto, 3 dardi da 12 ogni 1,5 s fino a 75 m |
| muro | 3000 | 30 legno (tier 2) | 6 s | sbarra il passo ai nemici (non ai propri soldati); si abbatte con gli arieti |
| castello | 9000 | 500 legno + 400 oro (tier 3) | 90 s | 8 dardi da 12 ogni 1,5 s fino a 95 m; rende serviti i cantieri entro 110 m |

## Miglioramenti degli estrattori

| Livello | Municipio | Costo | Durata | Resa |
|---|---|---|---|---|
| 2 | tier 2 | 200 legno + 120 oro | 30 s | ×2.2 (segheria 2.2 legno/s, miniera 1.54 oro/s) |
| 3 | tier 3 | 500 legno + 400 oro | 60 s | ×4 (segheria 4 legno/s, miniera 2.8 oro/s) |

