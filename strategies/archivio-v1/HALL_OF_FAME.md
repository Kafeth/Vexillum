# Strategie apprese dall'IA

Generato da `VexillumTool evolve` (ricerca evolutiva con auto-gioco, livello Media). Il punteggio è la media sulle partite della generazione (vittoria ≈ 1, pareggio per tempo 0,4, sconfitta ≈ 0): non è confrontabile tra generazioni, perché gli avversari cambiano.

## Campioni attuali (generazione 4)
- **grifone** (punteggio 0.620, assalto ×1.00, torri di avvistamento +0): caserma fino a 1, 3 reggimenti di fanteria leggera, 2 reggimenti di arcieri, Municipio al tier 2, caserma fino a 2, Municipio al tier 3, 3 reggimenti di cavalleria pesante, 1 reggimenti di cavalleria leggera. `B8x1 R8x3 R2x2 T2 B8x2 T3 R3x3 R10x1`
- **comuni** (punteggio 0.741, assalto ×1.10, torri di avvistamento +0): fattorie fino a 2, 3 reggimenti di fanteria leggera, 2 reggimenti di arcieri, 4 reggimenti di fanteria leggera, Municipio al tier 2, 4 reggimenti di fanteria pesante, 2 reggimenti di arcieri, 1 reggimenti di cavalleria leggera, Municipio al tier 3, 2 reggimenti di fanteria pesante, 3 reggimenti di picchieri. `F2 R8x3 R2x2 R8x4 T2 R0x4 R2x2 R10x1 T3 R0x2 R1x3`
- **selvascura** (punteggio 0.380, assalto ×1.00, torri di avvistamento +0): fattorie fino a 2, 3 reggimenti di arcieri, 1 reggimenti di fanteria leggera, 2 reggimenti di arcieri, 1 reggimenti di arcieri, Municipio al tier 2, 2 reggimenti di balestrieri, fattorie fino a 3, 2 reggimenti di fanteria leggera, 2 reggimenti di arcieri, 1 reggimenti di cavalleria leggera, Municipio al tier 3, 2 reggimenti di arcieri a cavallo. `F2 R2x3 R8x1 R2x2 R2x1 T2 R9x2 F3 R8x2 R2x2 R10x1 T3 R11x2`
- **aldria** (punteggio 1.073, assalto ×1.00, torri di avvistamento +1): fattorie fino a 2, 4 reggimenti di fanteria leggera, 3 reggimenti di fanteria leggera, Municipio al tier 2, 4 reggimenti di fanteria pesante, 2 reggimenti di arcieri, Municipio al tier 3, 3 reggimenti di cavalleria pesante, 2 reggimenti di fanteria pesante. `F2 R8x4 R8x3 T2 R0x4 R2x2 T3 R3x3 R0x2`

## Archivio storico (ogni campione nuovo)
- g1 grifone 0.905 (stile 3): `grifone|F2 B8x1 R8x3 R2x2 T2 B8x2 R10x4 T3 R3x3 R10x2|1.00|0|0.905`
- g1 comuni 0.864 (stile 1): `comuni|F2 R8x4 R2x2 R8x3 T2 R0x4 R2x2 T3 R1x3 R0x2|1.00|0|0.864`
- g1 selvascura 0.626 (stile 0): `selvascura|F2 R2x3 R8x1 T2 R9x2 F3 R2x2 R10x1 T3 R11x3|1.00|0|0.626`
- g1 aldria 0.848 (stile 0): `aldria|F2 R8x2 R2x2 T2 R0x1 R10x1 F3 R1x1 T3 R3x1|1.00|0|0.848`
- g2 grifone 0.613 (mutazione): `grifone|B8x1 R8x3 R2x2 T2 B8x2 R10x4 T3 R3x3 R10x1|1.00|0|0.613`
- g2 comuni 0.913 (mutazione): `comuni|F2 R8x4 R2x2 R8x4 T2 R0x4 R2x2 T3 R1x3 R0x2|1.00|0|0.913`
- g2 selvascura 0.478 (mutazione): `selvascura|F2 R2x3 R8x1 R2x2 R2x1 T2 R9x2 F3 R2x2 R10x1 T3 R11x3|1.00|0|0.478`
- g2 aldria 0.846 (mutazione): `aldria|F2 R8x4 R2x2 R8x3 T2 R0x4 T3 R2x2 R3x3 R0x2|1.00|1|0.846`
- g3 grifone 0.613 (mutazione): `grifone|B8x1 R8x3 R2x2 T2 B8x2 T3 R3x3 R10x1|1.00|0|0.613`
- g3 comuni 0.610 (mutazione): `comuni|F2 R8x4 R2x2 F6 R8x4 T2 R0x4 R2x2 B4x1 T3 R0x2 R1x3|1.00|0|0.610`
- g3 aldria 0.722 (sopravvissuto g2): `aldria|F2 R8x4 R2x2 R8x3 T2 R0x4 R2x2 T3 R3x3 R0x2|1.00|1|0.722`
- g4 comuni 0.741 (mutazione): `comuni|F2 R8x3 R2x2 R8x4 T2 R0x4 R2x2 R10x1 T3 R0x2 R1x3|1.10|0|0.741`
- g4 selvascura 0.380 (mutazione): `selvascura|F2 R2x3 R8x1 R2x2 R2x1 T2 R9x2 F3 R8x2 R2x2 R10x1 T3 R11x2|1.00|0|0.380`
- g4 aldria 1.073 (mutazione): `aldria|F2 R8x4 R8x3 T2 R0x4 R2x2 T3 R3x3 R0x2|1.00|1|1.073`
