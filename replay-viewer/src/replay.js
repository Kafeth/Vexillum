/*
 * Lettore del formato replay Vexillum (.vxr), versione 3 — docs/REPLAY_FORMAT.md.
 * Nessuna dipendenza: funziona nel browser (DecompressionStream) e in Node (zlib) per i test.
 */
(function (root, factory) {
  if (typeof module === 'object' && module.exports) module.exports = factory();
  else root.VexillumReplay = factory();
})(typeof self !== 'undefined' ? self : this, function () {
  'use strict';

  const NO_TEAM = 255;
  const MAGIC = 'VXRP';
  const RECORD_KEYFRAME = 1, RECORD_DELTA = 2, RECORD_EVENTS = 3;

  const EVENT = {
    BuildingCompleted: 1, RegimentRaised: 2, RegimentDestroyed: 3, /* 4 e 5 riservati (erano rotta e riorganizzazione) */
    Volley: 6, MatchEnded: 7, Message: 8, TierReached: 9, /* 10 riservato */ BuildingDestroyed: 11, ExtractorUpgraded: 12, UpgradeResearched: 13,
  };

  class Cursor {
    constructor(u8) {
      this.u8 = u8;
      this.dv = new DataView(u8.buffer, u8.byteOffset, u8.byteLength);
      this.p = 0;
    }
    get remaining() { return this.u8.length - this.p; }
    u8v() { return this.u8[this.p++]; }
    u16() { const v = this.dv.getUint16(this.p, true); this.p += 2; return v; }
    i16() { const v = this.dv.getInt16(this.p, true); this.p += 2; return v; }
    u32() { const v = this.dv.getUint32(this.p, true); this.p += 4; return v; }
    f32() { const v = this.dv.getFloat32(this.p, true); this.p += 4; return v; }
    bytes(n) { const b = this.u8.subarray(this.p, this.p + n); this.p += n; return b; }
    tag() { return String.fromCharCode(this.u8[this.p++], this.u8[this.p++], this.u8[this.p++], this.u8[this.p++]); }
    varuint() {
      // LEB128; i valori del formato stanno in 35 bit: si usa la moltiplicazione per non perdere bit
      let result = 0, mul = 1, b;
      do {
        b = this.u8[this.p++];
        result += (b & 0x7f) * mul;
        mul *= 128;
      } while (b & 0x80);
      return result;
    }
    varint() {
      const n = this.varuint();
      // zigzag: (n >>> 1) ^ -(n & 1) su 32 bit
      const half = Math.floor(n / 2);
      return n % 2 === 0 ? half | 0 : (-half - 1) | 0;
    }
  }

  const utf8 = new TextDecoder('utf-8');

  /** Legge struttura, intestazione e blocchi del file (senza decomprimere i segmenti). */
  function open(buffer) {
    const u8 = buffer instanceof Uint8Array ? buffer : new Uint8Array(buffer);
    const c = new Cursor(u8);
    if (u8.length < 12 || c.tag() !== MAGIC) throw new Error('Non è un replay Vexillum (.vxr)');
    const version = c.u16();
    if (version !== 3) throw new Error('Versione del formato non supportata: ' + version + ' (attesa 3)');
    c.u16();
    const headerLength = c.u32();
    const header = JSON.parse(utf8.decode(c.bytes(headerLength)));
    const segments = [];
    let result = null, truncated = false;
    while (c.remaining > 0) {
      if (c.remaining < 8) { truncated = true; break; }
      const tag = c.tag();
      const len = c.u32();
      if (c.remaining < len) { truncated = true; break; }
      const start = c.p;
      if (tag === 'SEGM') {
        const startTime = c.f32(), endTime = c.f32(), frameCount = c.u32(), uncompressedLength = c.u32();
        segments.push({ index: segments.length, startTime, endTime, frameCount, uncompressedLength, data: u8.subarray(c.p, start + len) });
      } else if (tag === 'RSLT') {
        result = JSON.parse(utf8.decode(c.bytes(len)));
      }
      c.p = start + len;
    }
    return { version, header, result, segments, truncated, byteLength: u8.length };
  }

  async function gunzip(bytes) {
    if (typeof DecompressionStream !== 'undefined') {
      const stream = new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip'));
      return new Uint8Array(await new Response(stream).arrayBuffer());
    }
    if (typeof require === 'function') return new Uint8Array(require('zlib').gunzipSync(bytes));
    throw new Error('Questo browser non supporta la decompressione gzip (serve un browser recente)');
  }

  function readFrame(c, prev) {
    const time = c.f32();
    const nb = c.u16();
    const buildings = [];
    for (let i = 0; i < nb; i++) {
      buildings.push({ id: c.u16(), team: c.u8v(), kind: c.u8v(), x: c.i16(), z: c.i16(), hp: c.u8v(), flags: c.u8v() });
    }
    const nt = c.u8v();
    const teams = [];
    for (let i = 0; i < nt; i++) {
      const food = c.f32(), wood = c.f32(), gold = c.f32(), flags = c.u8v();
      teams.push({ food, wood, gold, flags, eliminated: (flags & 1) !== 0, tier: (flags >> 1) & 7, upgrading: (flags & 0x10) !== 0 });
    }
    const ng = c.u16();
    const regiments = new Array(ng);
    for (let i = 0; i < ng; i++) {
      regiments[i] = {
        id: c.u16(), team: c.u8v(), unitClass: c.u8v(), mode: c.u8v(),
        soldiers: c.u16(), maxSoldiers: c.u16(), x: c.i16(), z: c.i16(), facing: c.u8v(),
        targetX: c.i16(), targetZ: c.i16(),
      };
    }
    const n = c.u32();
    const s = { count: n, id: new Uint32Array(n), x: new Int16Array(n), z: new Int16Array(n), reg: new Uint16Array(n), hp: new Uint8Array(n) };
    let lastId = 0, p = 0;
    const ps = prev ? prev.soldiers : null;
    for (let i = 0; i < n; i++) {
      if (!ps) {
        lastId += c.varuint();
        s.id[i] = lastId; s.x[i] = c.i16(); s.z[i] = c.i16(); s.reg[i] = c.u16(); s.hp[i] = c.u8v();
      } else {
        const v = c.varuint();
        lastId += Math.floor(v / 2);
        const isNew = v % 2 === 1;
        while (p < ps.count && ps.id[p] < lastId) p++;
        s.id[i] = lastId;
        if (isNew) {
          s.x[i] = c.i16(); s.z[i] = c.i16(); s.reg[i] = c.u16(); s.hp[i] = c.u8v();
        } else {
          if (p >= ps.count || ps.id[p] !== lastId) throw new Error('Delta riferito a un soldato inesistente: ' + lastId);
          const dx = c.varint(), dz = c.varint();
          s.x[i] = ps.x[p] + dx; // Int16Array tronca come il cast a short del C#
          s.z[i] = ps.z[p] + dz;
          s.reg[i] = ps.reg[p];
          s.hp[i] = c.u8v();
        }
      }
    }
    return { time, buildings, teams, regiments, soldiers: s };
  }

  function decodeEvent(time, kind, pl) {
    const e = { time, kind, payload: pl };
    const u16 = (o) => pl[o] | (pl[o + 1] << 8);
    const i16 = (o) => (u16(o) << 16) >> 16;
    switch (kind) {
      case EVENT.BuildingCompleted: e.building = u16(0); e.team = pl[2]; e.bkind = pl[3]; break;
      case EVENT.UpgradeResearched: e.team = pl[0]; e.line = pl[1]; e.level = pl[2]; break;
      case EVENT.ExtractorUpgraded: e.building = u16(0); e.team = pl[2]; e.level = pl[3]; break;
      case EVENT.BuildingDestroyed: e.building = u16(0); e.team = pl[2]; e.bkind = pl[3]; e.destroyer = pl[4]; break;
      case EVENT.RegimentRaised: e.regiment = u16(0); e.team = pl[2]; e.unitClass = pl[3]; e.soldiers = u16(4); break;
      case EVENT.RegimentDestroyed: e.regiment = u16(0); e.team = pl[2]; break;
      case EVENT.Volley: e.regiment = u16(0); e.x = i16(2); e.z = i16(4); e.arrows = u16(6); break;
      case EVENT.MatchEnded: e.team = pl[0]; break;
      case EVENT.Message: e.text = utf8.decode(pl); break;
      case EVENT.TierReached: e.team = pl[0]; e.tier = pl[1]; break;
    }
    return e;
  }

  /** Decomprime e decodifica un segmento: frame completi ed eventi. */
  async function decodeSegment(seg) {
    const raw = await gunzip(seg.data);
    const c = new Cursor(raw);
    const frames = [], events = [];
    let prev = null;
    while (c.remaining > 0) {
      const type = c.u8v();
      const len = c.u32();
      const end = c.p + len;
      if (type === RECORD_KEYFRAME || type === RECORD_DELTA) {
        const f = readFrame(c, type === RECORD_KEYFRAME ? null : prev);
        frames.push(f);
        prev = f;
      } else if (type === RECORD_EVENTS) {
        const count = c.u16();
        for (let i = 0; i < count; i++) {
          const t = c.f32(), kind = c.u8v(), plen = c.u8v();
          events.push(decodeEvent(t, kind, c.bytes(plen).slice()));
        }
      }
      c.p = end;
    }
    events.sort((a, b) => a.time - b.time);
    return { frames, events, rawLength: raw.length };
  }

  return { NO_TEAM, EVENT, open, decodeSegment, gunzip };
});
