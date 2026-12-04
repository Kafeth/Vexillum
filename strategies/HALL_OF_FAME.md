# Strategie apprese dall'IA

Generato da `VexillumTool evolve` (ricerca evolutiva con auto-gioco, livello Media). Il punteggio è la media sulle partite della generazione (vittoria ≈ 1, pareggio per tempo 0,4, sconfitta ≈ 0): non è confrontabile tra generazioni, perché gli avversari cambiano.

## Campioni attuali (generazione 4)
- **grifone** (punteggio 0.743, assalto ×1.00, torri di avvistamento +0): fattorie fino a 2, caserma fino a 1, 3 reggimenti di fanteria leggera, 2 reggimenti di arcieri, Municipio al tier 2, caserma fino a 2, 4 reggimenti di cavalleria leggera, Municipio al tier 3, 3 reggimenti di cavalleria pesante, 2 reggimenti di cavalleria leggera. `F2 B8x1 R8x3 R2x2 T2 B8x2 R10x4 T3 R3x3 R10x2`
- **comuni** (punteggio 0.803, assalto ×1.00, torri di avvistamento +0): fattorie fino a 2, 4 reggimenti di fanteria leggera, 2 reggimenti di arcieri, 3 reggimenti di fanteria leggera, Municipio al tier 2, 4 reggimenti di fanteria pesante, 2 reggimenti di arcieri, Municipio al tier 3, 3 reggimenti di picchieri, 2 reggimenti di fanteria pesante. `F2 R8x4 R2x2 R8x3 T2 R0x4 R2x2 T3 R1x3 R0x2`
- **selvascura** (punteggio 0.736, assalto ×1.00, torri di avvistamento +0): 1 reggimenti di arcieri, fattorie fino a 2, Municipio al tier 2, fattorie fino a 5, 2 reggimenti di arcieri, Municipio al tier 3, fattorie fino a 7, 2 reggimenti di balestrieri, 5 reggimenti di fanteria leggera. `R2x1 F2 T2 F5 R2x2 T3 F7 R9x2 R8x5`
- **aldria** (punteggio 1.113, assalto ×1.10, torri di avvistamento +0): fattorie fino a 2, fattorie fino a 6, caserma fino a 1, 3 reggimenti di fanteria leggera, 2 reggimenti di arcieri, Municipio al tier 2, caserma fino a 2, 4 reggimenti di fanteria pesante, Municipio al tier 3, 3 reggimenti di cavalleria pesante, 2 reggimenti di fanteria pesante. `F2 F6 B8x1 R8x3 R2x2 T2 B8x2 R0x4 T3 R3x3 R0x2`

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
