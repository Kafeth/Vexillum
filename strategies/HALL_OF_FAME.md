# Strategie apprese dall'IA

Generato da `VexillumTool evolve` (ricerca evolutiva con auto-gioco, livello Media). Il punteggio è la media sulle partite della generazione (vittoria ≈ 1, pareggio per tempo 0,4, sconfitta ≈ 0): non è confrontabile tra generazioni, perché gli avversari cambiano.

## Campioni attuali (generazione 9)
- **grifone** (punteggio 0.738, assalto ×0.90, torri di avvistamento +0): fattorie fino a 2, 4 reggimenti di fanteria leggera, 3 reggimenti di fanteria leggera, 2 reggimenti di arcieri, 2 reggimenti di arcieri, Municipio al tier 2, 1 reggimenti di picchieri, 4 reggimenti di fanteria pesante, Municipio al tier 3, 3 reggimenti di picchieri, 2 reggimenti di fanteria pesante. `F2 R8x4 R8x3 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2`
- **comuni** (punteggio 0.746, assalto ×1.00, torri di avvistamento +0): fattorie fino a 3, 4 reggimenti di fanteria leggera, 3 reggimenti di fanteria leggera, caserma fino a 1, 2 reggimenti di arcieri, 2 reggimenti di arcieri, Municipio al tier 2, 1 reggimenti di picchieri, 4 reggimenti di fanteria pesante, Municipio al tier 3, 3 reggimenti di picchieri, 2 reggimenti di fanteria pesante. `F3 R8x4 R8x3 B8x1 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2`
- **selvascura** (punteggio 0.802, assalto ×0.90, torri di avvistamento +0): fattorie fino a 2, 2 reggimenti di fanteria leggera, 4 reggimenti di fanteria leggera, 3 reggimenti di fanteria leggera, 2 reggimenti di arcieri, 2 reggimenti di arcieri, Municipio al tier 2, fabbro fino a 1, 1 reggimenti di picchieri, 4 reggimenti di fanteria pesante, Municipio al tier 3, 3 reggimenti di picchieri, 2 reggimenti di fanteria pesante. `F2 R8x2 R8x4 R8x3 R2x2 R2x2 T2 B7x1 R1x1 R0x4 T3 R1x3 R0x2`
- **aldria** (punteggio 0.914, assalto ×0.80, torri di avvistamento +0): fattorie fino a 2, 4 reggimenti di fanteria leggera, 3 reggimenti di fanteria leggera, 2 reggimenti di arcieri, 2 reggimenti di arcieri, Municipio al tier 2, 1 reggimenti di picchieri, 4 reggimenti di fanteria pesante, Municipio al tier 3, 3 reggimenti di picchieri, 2 reggimenti di fanteria pesante. `F2 R8x4 R8x3 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2`

## Archivio storico (ogni campione nuovo)
- g1 grifone 0.922 (stile 1): `grifone|F2 R8x4 R2x2 R8x3 T2 R10x4 R2x2 T3 R3x3 R10x2|1.00|0|0.922`
- g1 comuni 1.118 (stile 1): `comuni|F2 R8x4 R2x2 R8x3 T2 R0x4 R2x2 T3 R1x3 R0x2|1.00|0|1.118`
- g1 selvascura 0.966 (stile 1): `selvascura|F2 R8x4 R2x2 R8x3 T2 R9x4 R2x2 T3 R11x3 R9x2|1.00|0|0.966`
- g1 aldria 0.919 (stile 3): `aldria|F2 B8x1 R8x3 R2x2 T2 B8x2 R0x4 T3 R3x3 R0x2|1.00|0|0.919`
- g2 grifone 0.560 (sopravvissuto g1): `grifone|F2 B8x1 R8x3 R2x2 T2 B8x2 R10x4 T3 R3x3 R10x2|1.00|0|0.560`
- g2 selvascura 0.631 (mutazione): `selvascura|R2x1 F3 T2 F5 R2x2 T3 F7 R9x2 R8x4|1.00|0|0.631`
- g3 grifone 0.744 (mutazione): `grifone|F2 B8x1 R8x2 R8x3 R2x2 T2 B8x2 R10x4 T3 R3x3 R10x2|1.00|0|0.744`
- g3 comuni 0.746 (mutazione): `comuni|F2 R8x4 R2x2 F6 R8x4 T2 R0x4 R2x2 B4x1 T3 R1x3 R0x2|1.00|0|0.746`
- g3 selvascura 0.619 (mutazione): `selvascura|R8x1 F3 T2 F5 B7x1 R2x2 F7 T3 R9x2 R8x4|1.00|0|0.619`
- g3 aldria 0.923 (mutazione): `aldria|F2 B8x1 R2x2 T2 B8x2 R0x4 T3 R3x3 R0x2|1.10|0|0.923`
- g4 grifone 0.743 (mutazione): `grifone|F2 B8x1 R8x3 R2x2 T2 B8x2 R10x4 T3 R3x3 R10x2|1.00|0|0.743`
- g4 comuni 0.803 (sopravvissuto g3): `comuni|F2 R8x4 R2x2 R8x3 T2 R0x4 R2x2 T3 R1x3 R0x2|1.00|0|0.803`
- g4 selvascura 0.736 (mutazione): `selvascura|R2x1 F2 T2 F5 R2x2 T3 F7 R9x2 R8x5|1.00|0|0.736`
- g4 aldria 1.113 (sopravvissuto g3): `aldria|F2 F6 B8x1 R8x3 R2x2 T2 B8x2 R0x4 T3 R3x3 R0x2|1.10|0|1.113`
- g5 grifone 0.561 (mutazione): `grifone|F2 B8x1 R8x3 R2x2 T2 B8x2 R10x4 T3 R2x3 R1x3 R10x2 R3x3|1.00|0|0.561`
- g5 comuni 0.791 (mutazione): `comuni|F3 F2 R8x4 R2x3 T2 R8x3 R2x1 R0x4 T3 R7x3 R1x3 R0x2|1.00|0|0.791`
- g5 selvascura 0.620 (mutazione): `selvascura|R2x1 F2 F5 R2x2 T2 R2x2 T3 F7 R9x2 R8x5|1.10|0|0.620`
- g5 aldria 0.565 (mutazione): `aldria|F2 F6 B4x1 B8x1 R8x3 R2x2 T2 B8x2 R0x4 T3 R3x3 R0x2|1.10|0|0.565`
- g6 grifone 0.630 (mutazione): `grifone|F2 B8x1 R2x2 T2 B8x2 R10x4 T3 R3x3 R1x3 B7x2 R10x2|1.00|0|0.630`
- g6 comuni 0.809 (mutazione): `comuni|F2 R8x4 R8x3 R2x2 R2x2 T2 R0x4 T3 R1x3 R0x2|1.00|0|0.809`
- g6 selvascura 0.987 (mutazione): `selvascura|R2x1 F2 F5 R2x2 T2 R9x2 T3 F7 R9x2 R8x5|1.10|0|0.987`
- g6 aldria 0.623 (sopravvissuto g5): `aldria|F2 F6 B8x1 R8x3 R2x2 B8x2 T2 R0x4 T3 R3x3 R0x2|1.10|0|0.623`
- g7 comuni 0.811 (mutazione): `comuni|F2 R8x4 R8x3 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2|1.00|0|0.811`
- g7 selvascura 0.714 (mutazione): `selvascura|R2x1 F2 F5 R2x2 R9x2 T2 T3 R8x2 F7 R9x2 R7x5|1.10|0|0.714`
- g7 aldria 0.627 (mutazione): `aldria|F2 F6 B8x1 R8x3 R2x2 R2x2 B8x1 T2 R0x4 T3 R3x3 R0x2 B4x1|1.10|1|0.627`
- g8 grifone 0.540 (migrante da comuni): `grifone|F2 R8x4 R8x3 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2|1.00|0|0.540`
- g8 comuni 0.994 (mutazione): `comuni|F2 R8x4 R8x3 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2|0.90|0|0.994`
- g8 selvascura 0.748 (mutazione): `selvascura|F3 R8x4 R8x3 B8x1 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2|1.00|0|0.748`
- g8 aldria 0.927 (migrante da selvascura): `aldria|R2x1 F2 F5 R2x2 R9x2 T2 T3 R8x2 F7 R9x2 R7x5|1.10|0|0.927`
- g9 grifone 0.738 (migrante da comuni): `grifone|F2 R8x4 R8x3 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2|0.90|0|0.738`
- g9 comuni 0.746 (migrante da selvascura): `comuni|F3 R8x4 R8x3 B8x1 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2|1.00|0|0.746`
- g9 selvascura 0.802 (mutazione): `selvascura|F2 R8x2 R8x4 R8x3 R2x2 R2x2 T2 B7x1 R1x1 R0x4 T3 R1x3 R0x2|0.90|0|0.802`
- g9 aldria 0.914 (mutazione): `aldria|F2 R8x4 R8x3 R2x2 R2x2 T2 R1x1 R0x4 T3 R1x3 R0x2|0.80|0|0.914`
