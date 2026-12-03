/*
 * Visualizzatore dei replay Vexillum. Usa VexillumReplay (replay.js). Nessuna dipendenza esterna.
 * Coordinate del mondo: x verso est, z verso nord, in metri; sullo schermo il nord è in alto.
 */
(function () {
  'use strict';
  const R = window.VexillumReplay;
  const EV = R.EVENT;
  const NO_TEAM = R.NO_TEAM;

  // ───────────── Stato ─────────────
  const S = {
    replay: null, header: null, scale: 0.1, regions: [], teams: [], civs: [],
    duration: 0, t: 0, playing: false, speed: 4,
    cache: new Map(), pending: new Map(), segFrames: [],
    stats: null, events: [], logEvents: [],
    cam: { x: 0, z: 0, zoom: 1 }, fitZoom: 1,
    show: { soldiers: true, banners: true, orders: false, names: true },
    selected: -1, lastFrames: null, territoryKey: '', territory: null, regionOfPixel: null,
    loading: false,
  };
  const CLASS_GLYPH = ['F', 'P', 'A', 'C', '★'];
  const CLASS_NAME = ['fanteria', 'picchieri', 'arcieri', 'cavalleria', 'speciale'];
  const MODE_NAME = ['fermo', 'in marcia', 'in combattimento', 'in rotta'];
  const KIND_LABEL = { villaggio: 'Villaggio', segheria: 'Segheria', miniera: "Miniera d'oro", rocca: 'Rocca' };
  const TIER_NAME = ['', 'Borgo', 'Castello', 'Città murata', 'Capitale'];

  const UI_FONT = '"Alegreya Sans", "Segoe UI", system-ui, sans-serif';
  const $ = (id) => document.getElementById(id);
  let SEA = '';
  const map = $('map'), ctx = map.getContext('2d');
  const tl = $('timeline'), tctx = tl.getContext('2d');

  // ───────────── Utilità ─────────────
  function fmtTime(t) {
    t = Math.max(0, t);
    const m = Math.floor(t / 60), s = Math.floor(t % 60);
    return String(m).padStart(2, '0') + ':' + String(s).padStart(2, '0');
  }
  function hexToRgb(h) {
    const n = parseInt(h.slice(1), 16);
    return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
  }
  function teamColor(t, alpha) {
    const team = S.teams[t];
    if (!team) return alpha == null ? '#9a9a90' : `rgba(154,154,144,${alpha})`;
    const [r, g, b] = team.rgb;
    return alpha == null ? team.color : `rgba(${r},${g},${b},${alpha})`;
  }
  function mix(rgb, other, k) { return rgb.map((v, i) => Math.round(v + (other[i] - v) * k)); }
  function rgbStr(c, a) { return a == null ? `rgb(${c[0]},${c[1]},${c[2]})` : `rgba(${c[0]},${c[1]},${c[2]},${a})`; }
  function civOf(team) { return S.teams[team] ? S.teams[team].civ : null; }
  function unitName(team, cls) {
    const civ = civOf(team);
    if (civ && civ.units && civ.units[cls]) return typeof civ.units[cls] === 'string' ? civ.units[cls] : civ.units[cls].name;
    return CLASS_NAME[cls] || 'reggimento';
  }
  function unitInfo(team, cls) {
    const civ = civOf(team);
    const u = civ && civ.units ? civ.units[cls] : null;
    return u && typeof u === 'object' ? u : null;
  }
  function teamName(t) { return t === NO_TEAM || !S.teams[t] ? 'nessuno' : S.teams[t].name; }
  function regionName(id) { return S.regions[id] ? S.regions[id].name : 'regione ' + id; }
  const regimentNames = new Map(); // id → { team, cls }
  function regimentLabel(id) {
    const r = regimentNames.get(id);
    return r ? unitName(r.team, r.cls) + ' n. ' + id : 'Reggimento ' + id;
  }

  // ───────────── Caricamento ─────────────
  async function loadBuffer(buf, name) {
    if (S.loading) return;
    S.loading = true;
    setStatus('Lettura di ' + name + '…');
    try {
      const replay = R.open(buf);
      S.replay = replay;
      S.header = replay.header;
      S.scale = replay.header.coordScale || 0.1;
      S.regions = replay.header.map.regions;
      S.civs = replay.header.civs || [];
      S.teams = replay.header.teams.map((t) => ({
        ...t, rgb: hexToRgb(t.color), civ: S.civs.find((c) => c.id === t.civ) || null,
      }));
      S.cache.clear(); S.pending.clear(); S.segFrames = [];
      S.selected = -1; S.territoryKey = ''; S.lastFrames = null;
      regimentNames.clear();
      buildRegionRaster();
      fitView();
      await scan(name);
      S.t = 0;
      S.playing = true;
      updatePlayButton();
      document.body.classList.add('loaded');
      renderInfo(name);
      buildEventList();
      setStatus('');
    } catch (e) {
      console.error(e);
      setStatus('Impossibile leggere il replay: ' + e.message, true);
    } finally {
      S.loading = false;
    }
  }

  /** Prima passata: decodifica tutti i segmenti per statistiche ed eventi, tenendo in memoria solo i primi. */
  async function scan(name) {
    const segs = S.replay.segments;
    const stats = { time: [], soldiers: [], regiments: [], regions: [], res: [], tier: [], farms: [] };
    const events = [];
    const nTeams = S.teams.length;
    let decodedBytes = 0;
    for (let i = 0; i < segs.length; i++) {
      const d = await R.decodeSegment(segs[i]);
      decodedBytes += d.rawLength;
      S.segFrames[i] = { start: d.frames.length ? d.frames[0].time : segs[i].startTime, end: d.frames.length ? d.frames[d.frames.length - 1].time : segs[i].endTime, count: d.frames.length };
      for (const f of d.frames) {
        stats.time.push(f.time);
        const sol = new Array(nTeams).fill(0), reg = new Array(nTeams).fill(0), rgn = new Array(nTeams).fill(0), farms = new Array(nTeams).fill(0);
        for (const g of f.regiments) {
          if (g.team < nTeams) { sol[g.team] += g.soldiers; reg[g.team]++; }
          if (!regimentNames.has(g.id)) regimentNames.set(g.id, { team: g.team, cls: g.unitClass });
        }
        for (let k = 0; k < f.regions.owner.length; k++) {
          const o = f.regions.owner[k];
          if (o < nTeams) { rgn[o]++; farms[o] += (f.regions.flags[k] >> 1) & 7; }
        }
        stats.soldiers.push(sol); stats.regiments.push(reg); stats.regions.push(rgn); stats.farms.push(farms);
        stats.res.push(f.teams.map((t) => [t.food, t.wood, t.gold]));
        stats.tier.push(f.teams.map((t) => t.tier));
      }
      for (const e of d.events) {
        events.push(e);
        if (e.kind === EV.RegimentRaised && !regimentNames.has(e.regiment)) regimentNames.set(e.regiment, { team: e.team, cls: e.unitClass });
      }
      if (i < 3) S.cache.set(i, d);
      if (i % 4 === 0) {
        setStatus(`Lettura di ${name}: ${Math.round(((i + 1) / segs.length) * 100)}%`);
        await new Promise((r) => setTimeout(r, 0));
      }
    }
    events.sort((a, b) => a.time - b.time);
    S.stats = stats;
    S.events = events;
    S.logEvents = events.filter((e) => e.kind !== EV.Volley);
    const last = stats.time.length ? stats.time[stats.time.length - 1] : 0;
    S.duration = Math.max(last, S.replay.result && S.replay.result.duration ? Math.min(S.replay.result.duration, last + 1) : 0);
    S.decodedBytes = decodedBytes;
  }

  function setStatus(text, error) {
    const el = $('status');
    el.textContent = text;
    el.hidden = !text;
    el.classList.toggle('error', !!error);
  }

  // ───────────── Accesso ai frame ─────────────
  function segmentAt(t) {
    const f = S.segFrames;
    let lo = 0, hi = f.length - 1, ans = 0;
    while (lo <= hi) {
      const mid = (lo + hi) >> 1;
      if (f[mid].start <= t) { ans = mid; lo = mid + 1; } else hi = mid - 1;
    }
    return ans;
  }
  function request(i) {
    if (i < 0 || i >= S.replay.segments.length) return null;
    const c = S.cache.get(i);
    if (c) { S.cache.delete(i); S.cache.set(i, c); return c; } // LRU
    if (!S.pending.has(i)) {
      S.pending.set(i, R.decodeSegment(S.replay.segments[i]).then((d) => {
        S.pending.delete(i);
        S.cache.set(i, d);
        while (S.cache.size > 8) S.cache.delete(S.cache.keys().next().value);
      }));
    }
    return null;
  }
  /** Frame A e B attorno al tempo t, con il fattore di interpolazione. */
  function framesAt(t) {
    const si = segmentAt(t);
    const seg = request(si);
    request(si + 1);
    if (!seg || !seg.frames.length) return S.lastFrames;
    const fr = seg.frames;
    let i = 0;
    while (i + 1 < fr.length && fr[i + 1].time <= t) i++;
    const a = fr[i];
    let b = fr[i + 1];
    if (!b) { const next = S.cache.get(si + 1); b = next && next.frames.length ? next.frames[0] : null; }
    const k = b && b.time > a.time ? Math.min(1, Math.max(0, (t - a.time) / (b.time - a.time))) : 0;
    const out = { a, b: b || a, k: b ? k : 0, events: seg.events };
    S.lastFrames = out;
    return out;
  }
  function statIndexAt(t) {
    const tm = S.stats.time;
    let lo = 0, hi = tm.length - 1, ans = 0;
    while (lo <= hi) { const mid = (lo + hi) >> 1; if (tm[mid] <= t) { ans = mid; lo = mid + 1; } else hi = mid - 1; }
    return ans;
  }

  // ───────────── Vista ─────────────
  function resize() {
    const dpr = Math.min(2, window.devicePixelRatio || 1);
    for (const c of [map, tl]) {
      const r = c.getBoundingClientRect();
      c.width = Math.max(1, Math.round(r.width * dpr));
      c.height = Math.max(1, Math.round(r.height * dpr));
      c._dpr = dpr;
    }
    if (S.header) fitView(true);
  }
  function fitView(keepIfMoved) {
    const w = map.width / map._dpr, h = map.height / map._dpr;
    const m = S.header.map;
    const fit = Math.min(w / (m.width * 1.04), h / (m.height * 1.04));
    if (keepIfMoved && S.fitZoom && Math.abs(S.cam.zoom - S.fitZoom) > 1e-6) { S.fitZoom = fit; return; }
    S.fitZoom = fit;
    S.cam = { x: 0, z: 0, zoom: fit };
  }
  function toScreen(x, z) {
    const w = map.width / map._dpr, h = map.height / map._dpr;
    return [w / 2 + (x - S.cam.x) * S.cam.zoom, h / 2 - (z - S.cam.z) * S.cam.zoom];
  }
  function toWorld(sx, sy) {
    const w = map.width / map._dpr, h = map.height / map._dpr;
    return [S.cam.x + (sx - w / 2) / S.cam.zoom, S.cam.z - (sy - h / 2) / S.cam.zoom];
  }

  // ───────────── Territorio ─────────────
  const RASTER = 512;
  function buildRegionRaster() {
    const m = S.header.map;
    const pix = new Int16Array(RASTER * RASTER);
    for (let y = 0; y < RASTER; y++) {
      const z = m.height / 2 - (y + 0.5) / RASTER * m.height;
      for (let x = 0; x < RASTER; x++) {
        const wx = -m.width / 2 + (x + 0.5) / RASTER * m.width;
        let best = 0, bd = Infinity;
        for (let i = 0; i < S.regions.length; i++) {
          const r = S.regions[i];
          const d = (r.x - wx) * (r.x - wx) + (r.z - z) * (r.z - z);
          if (d < bd) { bd = d; best = i; }
        }
        pix[y * RASTER + x] = best;
      }
    }
    S.regionOfPixel = pix;
    S.territory = document.createElement('canvas');
    S.territory.width = S.territory.height = RASTER;
  }
  function paintTerritory(frame) {
    const reg = frame.regions;
    let key = '';
    for (let i = 0; i < reg.owner.length; i++) key += reg.owner[i] + ':' + (reg.flags[i] & 1) + ',';
    if (key === S.territoryKey) return;
    S.territoryKey = key;
    const tctx2 = S.territory.getContext('2d');
    const img = tctx2.createImageData(RASTER, RASTER);
    const d = img.data, pix = S.regionOfPixel;
    const grass = [86, 112, 64];
    for (let y = 0; y < RASTER; y++) {
      for (let x = 0; x < RASTER; x++) {
        const i = y * RASTER + x;
        const r = pix[i];
        const v = ((r * 2654435761) >>> 24) / 255 - 0.5;
        let c = [grass[0] + v * 14, grass[1] + v * 12, grass[2] + v * 8];
        const o = reg.owner[r];
        if (o !== NO_TEAM && S.teams[o]) {
          const conn = (reg.flags[r] & 1) !== 0;
          c = mix(c, S.teams[o].rgb, conn ? 0.38 : 0.2);
          if (!conn && ((x + y) >> 2) % 2 === 0) c = c.map((q) => q * 0.82);
        }
        const border = (x + 1 < RASTER && pix[i + 1] !== r) || (y + 1 < RASTER && pix[i + RASTER] !== r);
        if (border) c = c.map((q) => q * 0.5);
        d[i * 4] = c[0]; d[i * 4 + 1] = c[1]; d[i * 4 + 2] = c[2]; d[i * 4 + 3] = 255;
      }
    }
    tctx2.putImageData(img, 0, 0);
  }

  // ───────────── Disegno della mappa ─────────────
  const classOfReg = new Uint8Array(65536);
  const teamOfReg = new Uint8Array(65536);

  function draw() {
    const dpr = map._dpr || 1;
    const w = map.width / dpr, h = map.height / dpr;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    if (!SEA) SEA = getComputedStyle(document.body).getPropertyValue('--sea').trim() || '#1d2421';
    ctx.fillStyle = SEA;
    ctx.fillRect(0, 0, w, h);
    if (!S.replay || !S.stats) return;
    const fr = framesAt(S.t);
    if (!fr) return;
    const { a, b, k } = fr;
    const m = S.header.map;
    const z = S.cam.zoom;

    // Terreno e territorio
    paintTerritory(k < 0.5 ? a : b);
    const [x0, y0] = toScreen(-m.width / 2, m.height / 2);
    ctx.imageSmoothingEnabled = true;
    ctx.drawImage(S.territory, x0, y0, m.width * z, m.height * z);

    drawRegions(k < 0.5 ? a : b, z);

    // Classi dei reggimenti nel frame
    for (const g of a.regiments) { classOfReg[g.id] = g.unitClass; teamOfReg[g.id] = g.team; }
    for (const g of b.regiments) { classOfReg[g.id] = g.unitClass; teamOfReg[g.id] = g.team; }

    if (S.show.soldiers) drawSoldiers(a, b, k, z, w, h);
    drawVolleys(a, b, k, fr.events);
    if (S.show.banners) drawRegiments(a, b, k, z);
  }

  function drawRegions(f, z) {
    const sc = S.scale;
    const iconR = Math.max(5, Math.min(14, 9 * Math.sqrt(z / S.fitZoom)));
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    for (let i = 0; i < S.regions.length; i++) {
      const r = S.regions[i];
      const [sx, sy] = toScreen(r.x, r.z);
      const owner = f.regions.owner[i];
      const capRadius = 45 * z;
      // Raggio di cattura e avanzamento
      if (capRadius > 10) {
        ctx.beginPath();
        ctx.arc(sx, sy, capRadius, 0, Math.PI * 2);
        ctx.strokeStyle = owner === NO_TEAM ? 'rgba(235,228,210,0.35)' : teamColor(owner, 0.7);
        ctx.lineWidth = 1;
        ctx.stroke();
      }
      const cap = f.regions.capturing[i];
      if (cap !== NO_TEAM && f.regions.progress[i] > 0) {
        ctx.beginPath();
        ctx.arc(sx, sy, iconR + 5, -Math.PI / 2, -Math.PI / 2 + (f.regions.progress[i] / 255) * Math.PI * 2);
        ctx.strokeStyle = teamColor(cap);
        ctx.lineWidth = 3;
        ctx.stroke();
      }
      // Fattorie
      const farms = (f.regions.flags[i] >> 1) & 7;
      const building = (f.regions.flags[i] & 0x10) !== 0;
      const total = farms + (building ? 1 : 0);
      for (let k = 0; k < total; k++) {
        const ang = (k / 7) * Math.PI * 2 + 0.4;
        const d = iconR + 9;
        ctx.fillStyle = k < farms ? '#d8bc5a' : 'rgba(216,188,90,0.35)';
        ctx.fillRect(sx + Math.sin(ang) * d - 2.5, sy - Math.cos(ang) * d - 2, 5, 4);
      }
      // Icona del nodo
      ctx.fillStyle = owner === NO_TEAM ? '#d9d3c2' : teamColor(owner);
      ctx.strokeStyle = '#1a1712';
      ctx.lineWidth = 1.5;
      ctx.beginPath();
      if (r.kind === 'rocca') ctx.rect(sx - iconR, sy - iconR, iconR * 2, iconR * 2);
      else if (r.kind === 'miniera') { ctx.moveTo(sx, sy - iconR * 1.1); ctx.lineTo(sx + iconR, sy); ctx.lineTo(sx, sy + iconR * 1.1); ctx.lineTo(sx - iconR, sy); ctx.closePath(); }
      else if (r.kind === 'segheria') { ctx.moveTo(sx, sy - iconR * 1.1); ctx.lineTo(sx + iconR, sy + iconR * 0.8); ctx.lineTo(sx - iconR, sy + iconR * 0.8); ctx.closePath(); }
      else ctx.arc(sx, sy, iconR * 0.9, 0, Math.PI * 2);
      ctx.fill();
      ctx.stroke();
      ctx.fillStyle = '#1a1712';
      ctx.font = `600 ${Math.round(iconR * 1.05)}px ${UI_FONT}`;
      const glyph = r.capitalOf >= 0 ? '♛' : r.kind === 'miniera' ? 'O' : r.kind === 'segheria' ? 'L' : r.kind === 'rocca' ? 'R' : 'V';
      ctx.fillText(glyph, sx, sy + 1);
      if (S.show.names && z > S.fitZoom * 1.3) {
        ctx.font = `500 12px ${UI_FONT}`;
        ctx.fillStyle = 'rgba(245,240,226,0.92)';
        ctx.strokeStyle = 'rgba(20,18,14,0.8)';
        ctx.lineWidth = 3;
        ctx.strokeText(r.name, sx, sy + iconR + 14);
        ctx.fillText(r.name, sx, sy + iconR + 14);
      }
    }
    void sc;
  }

  function drawSoldiers(a, b, k, z, w, h) {
    const sa = a.soldiers, sb = b.soldiers, sc = S.scale;
    const size = Math.max(1.3, Math.min(4, 1.1 * z));
    const half = size / 2;
    const paths = S.teams.map(() => new Path2D());
    const special = S.teams.map(() => new Path2D());
    let i = 0, j = 0;
    const margin = 10;
    function add(id, x, zz, reg) {
      const sx = w / 2 + (x * sc - S.cam.x) * z, sy = h / 2 - (zz * sc - S.cam.z) * z;
      if (sx < -margin || sy < -margin || sx > w + margin || sy > h + margin) return;
      const t = teamOfReg[reg];
      if (t >= paths.length) return;
      (classOfReg[reg] === 4 ? special : paths)[t].rect(sx - half, sy - half, size, size);
    }
    // Fusione ordinata per id: interpolazione dei soldati presenti in entrambi i frame
    while (i < sa.count || j < sb.count) {
      const ia = i < sa.count ? sa.id[i] : Infinity;
      const ib = j < sb.count ? sb.id[j] : Infinity;
      if (ia === ib) {
        add(ia, sa.x[i] + (sb.x[j] - sa.x[i]) * k, sa.z[i] + (sb.z[j] - sa.z[i]) * k, sb.reg[j]);
        i++; j++;
      } else if (ia < ib) {
        if (k < 0.5) add(ia, sa.x[i], sa.z[i], sa.reg[i]); // morto nel frame successivo
        i++;
      } else {
        if (k >= 0.5) add(ib, sb.x[j], sb.z[j], sb.reg[j]); // nuovo
        j++;
      }
    }
    for (let t = 0; t < paths.length; t++) {
      ctx.fillStyle = rgbStr(mix(S.teams[t].rgb, [255, 255, 255], 0.12));
      ctx.fill(paths[t]);
      ctx.fillStyle = rgbStr(mix(S.teams[t].rgb, [255, 214, 90], 0.55));
      ctx.fill(special[t]);
    }
  }

  function regimentPositions(a, b, k) {
    const sc = S.scale;
    const out = new Map();
    const bm = new Map();
    for (const g of b.regiments) bm.set(g.id, g);
    for (const g of a.regiments) {
      const g2 = bm.get(g.id) || g;
      out.set(g.id, { g: k < 0.5 ? g : g2, x: (g.x + (g2.x - g.x) * k) * sc, z: (g.z + (g2.z - g.z) * k) * sc });
    }
    for (const g of b.regiments) if (!out.has(g.id) && k >= 0.5) out.set(g.id, { g, x: g.x * sc, z: g.z * sc });
    return out;
  }

  function drawRegiments(a, b, k, z) {
    const pos = regimentPositions(a, b, k);
    S.hit = [];
    const sc = S.scale;
    for (const [id, p] of pos) {
      const g = p.g;
      const [sx, sy] = toScreen(p.x, p.z);
      const routed = g.mode === 3;
      if (S.show.orders && !routed) {
        const [tx, ty] = toScreen(g.targetX * sc, g.targetZ * sc);
        if (Math.hypot(tx - sx, ty - sy) > 8) {
          ctx.setLineDash([4, 4]);
          ctx.strokeStyle = teamColor(g.team, 0.75);
          ctx.lineWidth = 1;
          ctx.beginPath(); ctx.moveTo(sx, sy); ctx.lineTo(tx, ty); ctx.stroke();
          ctx.setLineDash([]);
        }
      }
      const fw = g.unitClass === 4 ? 20 : 16, fh = 12, pole = 18;
      const fx = sx, fy = sy - pole;
      ctx.strokeStyle = '#1a1712';
      ctx.lineWidth = 1.5;
      ctx.beginPath(); ctx.moveTo(sx, sy); ctx.lineTo(sx, fy); ctx.stroke();
      ctx.fillStyle = routed ? '#f2eee4' : teamColor(g.team);
      ctx.fillRect(fx, fy, fw, fh);
      ctx.strokeRect(fx, fy, fw, fh);
      if (g.unitClass === 4) { ctx.strokeStyle = '#e4bd4c'; ctx.lineWidth = 1.5; ctx.strokeRect(fx + 1.5, fy + 1.5, fw - 3, fh - 3); }
      ctx.fillStyle = routed ? teamColor(g.team) : '#f8f4ea';
      ctx.font = `700 9px ${UI_FONT}`;
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText(CLASS_GLYPH[g.unitClass] || '?', fx + fw / 2, fy + fh / 2 + 0.5);
      // Morale
      ctx.fillStyle = 'rgba(20,18,14,0.75)';
      ctx.fillRect(fx, fy + fh + 1, fw, 3);
      ctx.fillStyle = g.morale > 120 ? '#9fd49f' : g.morale > 64 ? '#e8c45a' : '#e07a6a';
      ctx.fillRect(fx, fy + fh + 1, fw * (g.morale / 255), 3);
      if (id === S.selected) {
        ctx.strokeStyle = '#ffd75a';
        ctx.lineWidth = 2;
        ctx.beginPath(); ctx.arc(sx, sy, 10 + Math.sqrt(g.soldiers) * 0.6 * Math.min(1.5, z / S.fitZoom), 0, Math.PI * 2); ctx.stroke();
      }
      S.hit.push({ id, x: fx + fw / 2, y: fy + fh / 2, sx, sy });
    }
    if (S.selected >= 0) updateSelection(pos.get(S.selected));
  }

  function drawVolleys(a, b, k, events) {
    if (!events) return;
    const pos = regimentPositions(a, b, k);
    const sc = S.scale;
    for (const e of events) {
      if (e.kind !== EV.Volley) continue;
      const age = S.t - e.time;
      if (age < 0 || age > 1.6) continue;
      const p = pos.get(e.regiment);
      if (!p) continue;
      const [x1, y1] = toScreen(p.x, p.z);
      const [x2, y2] = toScreen(e.x * sc, e.z * sc);
      const alpha = 1 - age / 1.6;
      const mx = (x1 + x2) / 2, my = (y1 + y2) / 2 - Math.hypot(x2 - x1, y2 - y1) * 0.25;
      ctx.strokeStyle = `rgba(250,236,200,${0.55 * alpha})`;
      ctx.lineWidth = 1;
      ctx.beginPath(); ctx.moveTo(x1, y1); ctx.quadraticCurveTo(mx, my, x2, y2); ctx.stroke();
      ctx.fillStyle = `rgba(250,236,200,${0.35 * alpha})`;
      ctx.beginPath(); ctx.arc(x2, y2, Math.max(2, 8 * S.cam.zoom), 0, Math.PI * 2); ctx.fill();
    }
  }

  // ───────────── Timeline e grafico delle forze ─────────────
  function drawTimeline() {
    const dpr = tl._dpr || 1;
    const w = tl.width / dpr, h = tl.height / dpr;
    tctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    tctx.clearRect(0, 0, w, h);
    if (!S.stats || !S.duration) return;
    const st = S.stats;
    const pad = 6, gh = h - 18;
    let max = 1;
    for (const s of st.soldiers) for (const v of s) max = Math.max(max, v);
    const X = (t) => pad + (t / S.duration) * (w - pad * 2);
    const Y = (v) => 4 + (1 - v / max) * (gh - 6);
    // griglia
    tctx.strokeStyle = 'rgba(232,222,196,0.08)';
    tctx.lineWidth = 1;
    for (let q = 1; q < 4; q++) { const y = Math.round(Y((max * q) / 4)) + 0.5; tctx.beginPath(); tctx.moveTo(pad, y); tctx.lineTo(w - pad, y); tctx.stroke(); }
    for (let t = 0; t < S.teams.length; t++) {
      tctx.beginPath();
      for (let i = 0; i < st.time.length; i++) {
        const x = X(st.time[i]), y = Y(st.soldiers[i][t]);
        if (i === 0) tctx.moveTo(x, y); else tctx.lineTo(x, y);
      }
      tctx.strokeStyle = teamColor(t);
      tctx.lineWidth = 1.6;
      tctx.stroke();
      tctx.lineTo(X(st.time[st.time.length - 1]), gh);
      tctx.lineTo(X(st.time[0]), gh);
      tctx.closePath();
      tctx.fillStyle = teamColor(t, 0.1);
      tctx.fill();
    }
    // marcatori di eventi
    for (const e of S.logEvents) {
      let col = null;
      if (e.kind === EV.RegionCaptured) col = teamColor(e.team);
      else if (e.kind === EV.TierReached) col = '#e4bd4c';
      else if (e.kind === EV.RegimentRouted) col = 'rgba(240,236,226,0.45)';
      else if (e.kind === EV.MatchEnded) col = '#ffffff';
      if (!col) continue;
      const x = Math.round(X(e.time)) + 0.5;
      tctx.strokeStyle = col;
      tctx.lineWidth = e.kind === EV.TierReached || e.kind === EV.MatchEnded ? 2 : 1;
      tctx.beginPath(); tctx.moveTo(x, gh + 3); tctx.lineTo(x, h - 2); tctx.stroke();
    }
    // testina
    const px = X(S.t);
    tctx.fillStyle = 'rgba(255,215,90,0.12)';
    tctx.fillRect(pad, 0, px - pad, gh);
    tctx.strokeStyle = '#ffd75a';
    tctx.lineWidth = 2;
    tctx.beginPath(); tctx.moveTo(px, 0); tctx.lineTo(px, h); tctx.stroke();
    tctx.fillStyle = 'rgba(232,222,196,0.55)';
    tctx.font = `11px ${UI_FONT}`;
    tctx.textBaseline = 'top';
    tctx.textAlign = 'left';
    tctx.fillText(max.toLocaleString('it-IT') + ' soldati', pad + 2, 3);
  }

  // ───────────── Pannelli ─────────────
  function renderInfo(name) {
    const h = S.header, r = S.replay;
    const res = r.result;
    let outcome = 'Partita senza esito registrato' + (r.truncated ? ' (file troncato)' : '');
    if (res) outcome = res.winner >= 0 ? 'Vince ' + teamName(res.winner) + (res.reason ? ' · ' + res.reason : '') : 'Pareggio' + (res.reason ? ' · ' + res.reason : '');
    $('match-title').textContent = S.teams.map((t) => (t.civ ? t.civ.name : t.civ)).join(' contro ');
    $('match-meta').textContent = [
      h.mode === 'battaglia' ? 'Battaglia campale' : 'Partita',
      'mappa ' + h.map.seed, fmtTime(S.duration),
      (r.byteLength / 1e6).toFixed(1).replace('.', ',') + ' MB', outcome,
    ].join(' · ');
    $('file-name').textContent = name;
  }

  function teamCards(idx) {
    const st = S.stats;
    const box = $('teams');
    let html = '';
    for (let t = 0; t < S.teams.length; t++) {
      const team = S.teams[t];
      const res = st.res[idx][t] || [0, 0, 0];
      const tier = st.tier[idx][t] || 0;
      const civ = team.civ;
      html += `<div class="team" style="--team:${team.color}">
        <div class="team-head"><span class="swatch"></span><b>${esc(team.name)}</b><span class="civ">${esc(civ ? civ.name : team.civ)}</span></div>
        <div class="team-row"><span>Soldati</span><b>${st.soldiers[idx][t].toLocaleString('it-IT')}</b></div>
        <div class="team-row"><span>Reggimenti</span><b>${st.regiments[idx][t]}</b></div>
        <div class="team-row"><span>Regioni</span><b>${st.regions[idx][t]}</b></div>
        ${S.header.mode === 'battaglia' ? '' : `
        <div class="team-row"><span>Tier</span><b>${tier ? tier + ' · ' + TIER_NAME[tier] : '–'}</b></div>
        <div class="team-row"><span>Fattorie</span><b>${st.farms[idx][t]}</b></div>
        <div class="res"><span title="Cibo">C ${Math.floor(res[0])}</span><span title="Legno">L ${Math.floor(res[1])}</span><span title="Oro">O ${Math.floor(res[2])}</span></div>`}
      </div>`;
    }
    if (box._html !== html) { box.innerHTML = html; box._html = html; }
  }

  function esc(s) { return String(s).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c])); }

  function describe(e) {
    switch (e.kind) {
      case EV.RegionCaptured: return `${esc(regionName(e.region))} conquistata da <b style="color:${teamColor(e.team)}">${esc(teamName(e.team))}</b>`;
      case EV.RegimentRaised: return `${esc(regimentLabel(e.regiment))} reclutati (${e.soldiers})`;
      case EV.RegimentDestroyed: return `${esc(regimentLabel(e.regiment))} annientati`;
      case EV.RegimentRouted: return `${esc(regimentLabel(e.regiment))} in rotta`;
      case EV.RegimentRallied: return `${esc(regimentLabel(e.regiment))} si riorganizzano`;
      case EV.TierReached: return `<b style="color:${teamColor(e.team)}">${esc(teamName(e.team))}</b>: municipio al tier ${e.tier} (${TIER_NAME[e.tier] || ''})`;
      case EV.FarmBuilt: return `Fattoria a ${esc(regionName(e.region))} (${e.farms})`;
      case EV.MatchEnded: return e.team === NO_TEAM ? 'Fine: pareggio' : `Fine: vince <b>${esc(teamName(e.team))}</b>`;
      case EV.Message: return esc(e.text || '');
      default: return 'Evento ' + e.kind;
    }
  }
  function eventTeam(e) {
    if (e.team != null && e.team !== NO_TEAM) return e.team;
    const r = regimentNames.get(e.regiment);
    return r ? r.team : -1;
  }

  function buildEventList() {
    const list = $('events');
    const filter = $('event-filter').value;
    const keep = (e) => {
      if (e.kind === EV.RegimentRaised && e.time < 1) return false;
      if (filter === 'all') return true;
      if (filter === 'territory') return e.kind === EV.RegionCaptured || e.kind === EV.FarmBuilt || e.kind === EV.TierReached || e.kind === EV.MatchEnded;
      return e.kind !== EV.FarmBuilt;
    };
    const items = S.logEvents.filter(keep);
    list.innerHTML = items.map((e, i) => {
      const t = eventTeam(e);
      return `<li data-t="${e.time}" data-i="${i}" style="--team:${t >= 0 ? teamColor(t) : 'transparent'}"><time>${fmtTime(e.time)}</time><span>${describe(e)}</span></li>`;
    }).join('') || '<li class="empty">Nessun evento</li>';
    list._items = items;
    list._current = -1;
  }

  function highlightEvents() {
    const list = $('events');
    const items = list._items;
    if (!items || !items.length) return;
    let cur = -1;
    for (let i = 0; i < items.length; i++) { if (items[i].time <= S.t) cur = i; else break; }
    if (cur === list._current) return;
    const lis = list.children;
    if (list._current >= 0 && lis[list._current]) lis[list._current].classList.remove('now');
    list._current = cur;
    for (let i = 0; i < lis.length; i++) lis[i].classList.toggle('past', i <= cur);
    if (cur >= 0 && lis[cur]) {
      lis[cur].classList.add('now');
      if (S.playing) lis[cur].scrollIntoView({ block: 'nearest' });
    }
  }

  function updateSelection(p) {
    const box = $('selection');
    if (!p) { box.hidden = true; return; }
    const g = p.g;
    const info = unitInfo(g.team, g.unitClass);
    const cls = g.unitClass === 4 && info ? 'unità speciale · ' + info.archetype : CLASS_NAME[g.unitClass];
    const html = `<div class="sel-head" style="--team:${teamColor(g.team)}"><span class="swatch"></span><b>${esc(unitName(g.team, g.unitClass))} n. ${g.id}</b></div>
      <div class="sel-sub">${esc(teamName(g.team))} · ${esc(cls)}${info ? ' · tier ' + info.tier : ''}</div>
      <div class="team-row"><span>Soldati</span><b>${g.soldiers} / ${g.maxSoldiers}</b></div>
      <div class="team-row"><span>Morale</span><b>${Math.round((g.morale / 255) * 100)}</b></div>
      <div class="team-row"><span>Stato</span><b>${MODE_NAME[g.mode] || '–'}</b></div>`;
    if (box._html !== html) { box.innerHTML = html + '<button class="close" id="sel-close" aria-label="Chiudi">×</button>'; box._html = html; $('sel-close').onclick = () => { S.selected = -1; box.hidden = true; }; }
    box.hidden = false;
  }

  // ───────────── Controlli ─────────────
  function updatePlayButton() {
    $('play').textContent = S.playing ? '❚❚' : '▶';
    $('play').setAttribute('aria-label', S.playing ? 'Pausa' : 'Riproduci');
  }
  function seek(t) {
    S.t = Math.max(0, Math.min(S.duration, t));
  }

  let lastTs = 0;
  function frame(ts) {
    const dt = lastTs ? Math.min(0.1, (ts - lastTs) / 1000) : 0;
    lastTs = ts;
    if (S.playing && S.duration) {
      S.t += dt * S.speed;
      if (S.t >= S.duration) { S.t = S.duration; S.playing = false; updatePlayButton(); }
    }
    draw();
    drawTimeline();
    if (S.stats) {
      $('clock').textContent = fmtTime(S.t) + ' / ' + fmtTime(S.duration);
      teamCards(statIndexAt(S.t));
      highlightEvents();
    }
    requestAnimationFrame(frame);
  }

  function bind() {
    window.addEventListener('resize', resize);
    $('file').addEventListener('change', (e) => {
      const f = e.target.files[0];
      if (f) f.arrayBuffer().then((b) => loadBuffer(b, f.name));
      e.target.value = '';
    });
    $('sample').addEventListener('click', loadSample);
    $('play').addEventListener('click', () => { if (S.t >= S.duration) S.t = 0; S.playing = !S.playing; updatePlayButton(); });
    $('speed').addEventListener('change', (e) => { S.speed = parseFloat(e.target.value); });
    $('event-filter').addEventListener('change', buildEventList);
    for (const key of Object.keys(S.show)) {
      const el = $('show-' + key);
      if (el) { el.checked = S.show[key]; el.addEventListener('change', () => { S.show[key] = el.checked; }); }
    }
    $('fit').addEventListener('click', () => fitView());
    $('events').addEventListener('click', (e) => {
      const li = e.target.closest('li[data-t]');
      if (li) seek(parseFloat(li.dataset.t) - 2);
    });

    // Drag & drop
    window.addEventListener('dragover', (e) => { e.preventDefault(); document.body.classList.add('drop'); });
    window.addEventListener('dragleave', (e) => { if (!e.relatedTarget) document.body.classList.remove('drop'); });
    window.addEventListener('drop', (e) => {
      e.preventDefault();
      document.body.classList.remove('drop');
      const f = e.dataTransfer.files[0];
      if (f) f.arrayBuffer().then((b) => loadBuffer(b, f.name));
    });

    // Timeline: trascinamento
    let scrub = false;
    const scrubTo = (e) => {
      const r = tl.getBoundingClientRect();
      seek(((e.clientX - r.left - 6) / (r.width - 12)) * S.duration);
    };
    tl.addEventListener('pointerdown', (e) => { if (!S.stats) return; scrub = true; tl.setPointerCapture(e.pointerId); scrubTo(e); });
    tl.addEventListener('pointermove', (e) => { if (scrub) scrubTo(e); });
    tl.addEventListener('pointerup', () => { scrub = false; });

    // Mappa: pan, zoom (rotella e due dita), selezione
    const pointers = new Map();
    let moved = 0, pinch = null;
    map.addEventListener('pointerdown', (e) => {
      map.setPointerCapture(e.pointerId);
      pointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
      moved = 0;
      if (pointers.size === 2) {
        const [p1, p2] = [...pointers.values()];
        pinch = { d: Math.hypot(p1.x - p2.x, p1.y - p2.y), zoom: S.cam.zoom };
      }
    });
    map.addEventListener('pointermove', (e) => {
      const p = pointers.get(e.pointerId);
      if (!p || !S.header) return;
      const dx = e.clientX - p.x, dy = e.clientY - p.y;
      p.x = e.clientX; p.y = e.clientY;
      if (pointers.size === 1) {
        moved += Math.abs(dx) + Math.abs(dy);
        S.cam.x -= dx / S.cam.zoom;
        S.cam.z += dy / S.cam.zoom;
      } else if (pointers.size === 2 && pinch) {
        const [p1, p2] = [...pointers.values()];
        const d = Math.hypot(p1.x - p2.x, p1.y - p2.y);
        const r = map.getBoundingClientRect();
        zoomAt((p1.x + p2.x) / 2 - r.left, (p1.y + p2.y) / 2 - r.top, (pinch.zoom * d) / pinch.d / S.cam.zoom);
        moved = 99;
      }
    });
    const up = (e) => {
      const wasTap = pointers.size === 1 && moved < 6;
      pointers.delete(e.pointerId);
      if (pointers.size < 2) pinch = null;
      if (wasTap && S.hit) {
        const r = map.getBoundingClientRect();
        const x = e.clientX - r.left, y = e.clientY - r.top;
        let best = -1, bd = 22;
        for (const h of S.hit) {
          const d = Math.min(Math.hypot(h.x - x, h.y - y), Math.hypot(h.sx - x, h.sy - y));
          if (d < bd) { bd = d; best = h.id; }
        }
        S.selected = best;
        if (best < 0) $('selection').hidden = true;
      }
    };
    map.addEventListener('pointerup', up);
    map.addEventListener('pointercancel', up);
    map.addEventListener('wheel', (e) => {
      e.preventDefault();
      const r = map.getBoundingClientRect();
      zoomAt(e.clientX - r.left, e.clientY - r.top, Math.pow(0.9985, e.deltaY));
    }, { passive: false });

    window.addEventListener('keydown', (e) => {
      if (e.target.closest('select, input')) return;
      if (e.code === 'Space') { e.preventDefault(); $('play').click(); }
      else if (e.code === 'ArrowRight') seek(S.t + 5);
      else if (e.code === 'ArrowLeft') seek(S.t - 5);
      else if (e.key === '+' || e.key === '=') { const sel = $('speed'); sel.selectedIndex = Math.min(sel.options.length - 1, sel.selectedIndex + 1); sel.dispatchEvent(new Event('change')); }
      else if (e.key === '-') { const sel = $('speed'); sel.selectedIndex = Math.max(0, sel.selectedIndex - 1); sel.dispatchEvent(new Event('change')); }
    });
  }

  function zoomAt(sx, sy, factor) {
    if (!S.header) return;
    const [wx, wz] = toWorld(sx, sy);
    S.cam.zoom = Math.max(S.fitZoom * 0.6, Math.min(S.fitZoom * 40, S.cam.zoom * factor));
    const [wx2, wz2] = toWorld(sx, sy);
    S.cam.x += wx - wx2;
    S.cam.z += wz - wz2;
  }

  async function loadSample() {
    // L'esempio può essere servito anche in base64 (.b64.txt) dove l'hosting non serve file binari
    const candidates = ['esempio.vxr', '../samples/esempio.vxr', '../../samples/esempio.vxr', 'esempio.vxr.b64.txt'];
    for (const url of candidates) {
      try {
        setStatus('Scaricamento del replay di esempio…');
        const res = await fetch(url);
        if (!res.ok) continue;
        const total = Number(res.headers.get('Content-Length')) || 0;
        const reader = res.body.getReader();
        const chunks = [];
        let got = 0;
        for (;;) {
          const { done, value } = await reader.read();
          if (done) break;
          chunks.push(value);
          got += value.length;
          setStatus(`Scaricamento del replay di esempio: ${(got / 1e6).toFixed(1).replace('.', ',')} MB` + (total ? ` di ${(total / 1e6).toFixed(1).replace('.', ',')}` : ''));
        }
        let buf = new Uint8Array(got);
        let o = 0;
        for (const c of chunks) { buf.set(c, o); o += c.length; }
        if (url.endsWith('.b64.txt')) {
          const bin = atob(new TextDecoder().decode(buf).replace(/\s+/g, ''));
          buf = new Uint8Array(bin.length);
          for (let i = 0; i < bin.length; i++) buf[i] = bin.charCodeAt(i);
        }
        await loadBuffer(buf, 'esempio.vxr');
        return;
      } catch (e) { /* prossimo candidato */ }
    }
    setStatus('Replay di esempio non disponibile qui: apri un file .vxr.', true);
  }

  bind();
  resize();
  requestAnimationFrame(frame);
  if (window.VEXILLUM_AUTOLOAD === 'sample') loadSample();
})();
