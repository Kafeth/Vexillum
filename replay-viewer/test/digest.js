// Stampa la stessa impronta di `VexillumTool digest` usando il lettore JavaScript.
// Uso: node test/digest.js file.vxr > js.txt   (poi confronto con l'uscita del tool C#)
const fs = require('fs');
const R = require('../src/replay.js');

// Tempi in millesimi troncati, come il C# (toFixed e il formato F2 arrotondano diversamente i casi a metà)
(async () => {
  const replay = R.open(fs.readFileSync(process.argv[2]));
  const out = [];
  const M = 1000000007;
  for (const seg of replay.segments) {
    const { frames, events } = await R.decodeSegment(seg);
    for (const f of frames) {
      const s = f.soldiers;
      let sum = 0;
      for (let i = 0; i < s.count; i++) sum = (sum * 31 + s.id[i] + s.x[i] * 7 + s.z[i] * 13 + s.reg[i] * 17 + s.hp[i]) % M;
      let rs = 0;
      for (const g of f.regiments) rs = (rs * 31 + g.id + g.team + g.unitClass + g.mode + g.soldiers + g.x + g.z + g.facing) % M;
      let ts = 0;
      for (const t of f.teams) ts = (ts * 31 + Math.floor(t.food) + Math.floor(t.wood) + Math.floor(t.gold) + t.flags) % M;
      let gs = 0;
      for (const g of f.buildings) gs = (gs * 31 + g.id + g.team + g.kind + g.x + g.z + g.hp + g.flags) % M;
      out.push(`F ${Math.floor(f.time * 1000)} ${s.count} ${sum} ${f.regiments.length} ${rs} ${ts} ${gs}`);
    }
    // stesso ordine del C#: eventi nell'ordine del file (il lettore JS li ordina per tempo, l'ordinamento è stabile)
    for (const e of events) {
      let ps = 0;
      for (const b of e.payload) ps = (ps * 31 + b) & 0xFFFFFF;
      out.push(`E ${Math.floor(e.time * 1000)} ${e.kind} ${ps}`);
    }
  }
  console.log(out.join('\n'));
})().catch((e) => { console.error(e); process.exit(1); });
