# Formato replay Vexillum (`.vxr`), versione 2

Il replay è una sequenza di **istantanee** della partita (non di comandi): si può riprodurre senza il motore di gioco. Scrittore di riferimento: `game/Assets/Vexillum/Core/Replay/ReplayWriter.cs`. Lettori: `ReplayReader.cs` (C#) e `replay-viewer/src/replay.js` (JavaScript). I test incrociati sono in `tools/VexillumTool`.

## Convenzioni

- Tutti gli interi e i float sono **little-endian**. `f32` = IEEE 754 a 32 bit.
- `varuint` = intero senza segno LEB128 (7 bit per byte, bit alto = continua).
- `varint` = intero con segno codificato zigzag (`(n << 1) ^ (n >> 31)`) e poi `varuint`.
- **Coordinate**: `i16` in unità di `coordScale` metri (0,1 m nella v1), origine al centro della mappa, `x` verso est, `z` verso nord. Campo utile ±3276,7 m.
- **Angoli**: `u8`, 0..255 = 0..2π; 0 = verso +z, crescente in senso orario visto dall'alto (`atan2(x, z)`).
- **Valori normalizzati**: `u8` 0..255 = 0..massimo (vita: 0..vita massima della classe; avanzamento cattura: 0..1).
- `0xFF` come squadra = nessuna squadra (neutrale, nessuno, pareggio).

## Struttura del file

```
"VXRP"            4 byte, magic
u16 version       = 1
u16 flags         = 0 (riservato)
u32 headerLength
headerJson        UTF-8, headerLength byte
blocchi...        fino a fine file
```

Ogni blocco: `tag` (4 byte ASCII) + `u32 length` + `length` byte di contenuto. I tag sconosciuti si saltano.

| Tag | Contenuto |
|---|---|
| `SEGM` | `f32 startTime`, `f32 endTime`, `u32 frameCount`, `u32 uncompressedLength`, poi i dati del segmento compressi **gzip** (RFC 1952) |
| `RSLT` | JSON UTF-8 con il risultato: `{"winner": 0, "duration": 812.5, "reason": "..."}` (`winner` = -1 se pareggio) |

Lo scrittore chiude un segmento ogni `segmentSeconds` (10 s) e lo scrive subito: se la partita si interrompe, il file è leggibile fino all'ultimo segmento completo e manca solo `RSLT`. Un lettore che trova un blocco incompleto in coda lo ignora e segnala il replay come troncato.

## Intestazione JSON

```json
{
  "format": "vexillum-replay", "formatVersion": 3,
  "game": "Vexillum", "gameVersion": "0.1.0",
  "recordedAt": "2026-12-03T12:00:00Z",
  "mode": "partita | battaglia",
  "coordScale": 0.1, "sampleInterval": 0.5, "segmentSeconds": 10,
  "unitClasses": ["fanteria pesante", "picchieri", "arcieri", "cavalleria pesante", "speciale", "ariete", "mangano", "balista", "fanteria leggera", "balestrieri", "cavalleria leggera", "arcieri a cavallo"],
  "regimentModes": ["fermo", "marcia", "combattimento"],
  "buildingKinds": ["Municipio", "Fattoria", "Segheria", "Miniera"],
  "map": {
    "id": "valle-del-falco", "name": "Valle del Falco", "size": 1400, "grid": 200, "mountainHeight": 45,
    "heights": "<base64 di grid×grid valori i16 little-endian in decimetri, righe da z crescente, colonne da x crescente>",
    "deposits": [ { "kind": "legno", "x": -610.0, "z": 110.0 } ],
    "starts": [ { "team": 0, "x": -540.0, "z": 0.0 }, { "team": 1, "x": 540.0, "z": 0.0 } ]
  },
  "teams": [ { "id": 0, "name": "Giocatore", "civ": "grifone", "color": "#3f7be0", "ai": false } ],
  "civs": [ { "id": "grifone", "name": "Ordine del Grifone", "specialty": "Cavalleria", "units": [
      { "name": "Scudieri", "class": "fanteria", "archetype": "fanteria", "tier": 1, "soldiers": 200 },
      { "name": "Cavalieri corazzati", "class": "speciale", "archetype": "cavalleria", "tier": 4, "soldiers": 60 } ] } ]
}
```

`units` ha 12 voci per civiltà, nell'ordine di `unitClasses`. La quinta (`speciale`) è l'unità speciale (tier 4): `archetype` dice quale classe base usa per comportamento e aspetto.

La mappa è un campo di altezze: il punto (x, z) cade nella cella `ix = floor((x + size/2) / cell)`, `iz = floor((z + size/2) / cell)` con `cell = size / grid`. Sono **impraticabili** le celle con altezza ≥ `mountainHeight` o pendenza ≥ 0,75 (differenze centrali). I giacimenti sono punti fissi; gli edifici compaiono nei frame.

### Frame (keyframe e delta)

```
f32 time
u16 buildingCount
  per edificio: u16 id, u8 team, u8 kind (0 Municipio, 1 fattoria, 2 segheria, 3 miniera, 4 torre, 5 castello, 6 muro, 7 fabbro, 8 caserma, 9 granaio, 10 tiro con l'arco, 11 scuderia, 12 laboratorio d'assedio, 13 università),
                i16 x, i16 z, u8 hp (0–255 = 0–massimo), u8 flags (bit0 = in costruzione, bit1–2 = livello dell'estrattore meno 1, bit3 = miglioramento o ricerca in corso)
u8  teamCount
  per squadra:  f32 food, f32 wood, f32 gold,
                u8 flags (bit0 = eliminata, bit1–3 = tier del municipio 1–4, bit4 = evoluzione in corso)
u16 regimentCount
  per reggimento: u16 id, u8 team, u8 unitClass, u8 mode, u16 soldiers, u16 maxSoldiers,
                  i16 x, i16 z (baricentro), u8 facing, i16 targetX, i16 targetZ
u32 soldierCount
  soldati in ordine di id crescente (vedi sotto)
```

Soldati nel **keyframe**:

```
varuint idDelta      (id - id precedente; per il primo soldato, id - 0)
i16 x, i16 z
u16 regiment
u8  health
```

Soldati nel **delta frame**:

```
varuint (idDelta << 1) | isNew
se isNew = 1:  i16 x, i16 z, u16 regiment, u8 health        (soldato nuovo o cambiato di reggimento)
se isNew = 0:  varint dx, varint dz, u8 health               (differenza delle coordinate quantizzate rispetto al frame precedente)
```

Un soldato presente nel frame precedente e assente nel corrente è morto (o rimosso). Le differenze sono calcolate sulle coordinate già quantizzate, quindi la ricostruzione è esatta.

### Eventi

```
u16 count
per evento: f32 time, u8 kind, u8 payloadLength, payload
```

| kind | Evento | Payload |
|---|---|---|
| 1 | Edificio completato | `u16 building`, `u8 team`, `u8 kind` |
| 2 | Reggimento reclutato | `u16 regiment`, `u8 team`, `u8 unitClass`, `u16 soldiers` |
| 3 | Reggimento distrutto | `u16 regiment`, `u8 team` |
| 4, 5 | *riservati* (erano rotta e riorganizzazione, rimossi con il morale nella versione 2) | — |
| 6 | Salva di frecce | `u16 regiment`, `i16 targetX`, `i16 targetZ`, `u16 arrows` |
| 7 | Fine partita | `u8 winner` |
| 8 | Messaggio | testo UTF-8 |
| 9 | Municipio evoluto | `u8 team`, `u8 tier` |
| 10 | *riservato* (era «fattoria completata») | — |
| 12 | Estrattore migliorato | `u16 building`, `u8 team`, `u8 level` |
| 13 | Potenziamento del fabbro completato | `u8 team`, `u8 line` (0 mischia, 1 tiro, 2 armatura fanteria, 3 armatura cavalleria, 4 armatura tiratori), `u8 level` |
| 11 | Edificio distrutto | `u16 building`, `u8 team`, `u8 kind`, `u8 destroyerTeam` |

`unitClass` (record e evento 2) vale 0–11: 0 fanteria pesante, 1 picchieri, 2 arcieri, 3 cavalleria pesante, 4 unità speciale della civiltà, 5 ariete, 6 mangano, 7 balista, 8 fanteria leggera, 9 balestrieri, 10 cavalleria leggera, 11 arcieri a cavallo. I valori 5–11 di `unitClass` e 4–7 di edificio sono estensioni compatibili: la versione del formato resta 3.

Gli eventi di un segmento possono avere un tempo leggermente precedente a `startTime` (sono stati raccolti prima del primo frame del segmento). Il lettore li ordina per tempo.

## Dimensioni attese

Replay di esempio (`tools/VexillumTool sample`): 240 s, ~7.500 soldati, campionamento 2 Hz → 2,1 MB (11,5 MB prima della compressione). Ordine di grandezza per 20 minuti con 20.000 soldati: 25–35 MB (stima per proporzione, da misurare sul gioco vero).

## Evoluzione

- Campi nuovi si aggiungono **solo** con un nuovo `version`, oppure in nuovi tipi di record o di blocco (che i lettori vecchi saltano).
- Possibili estensioni: codifica dei soldati relativa allo slot di formazione (molto più compatta), frecce come proiettili, statistiche per reggimento, indice dei segmenti in coda.

## Cronologia delle versioni

- **3**: sistema libero. Le regioni spariscono: nei frame al loro posto c'è l'elenco degli edifici; l'intestazione descrive il terreno (altezze, giacimenti, basi); evento 1 = edificio completato, evento 10 riservato, nuovo evento 11 = edificio distrutto. I lettori rifiutano le versioni diverse dalla 3.
- **2**: tolti il morale (campo `morale` dei reggimenti), la modalità `rotta`, gli eventi 4 e 5 e il bit «collegata» dei flag di regione (i flag delle fattorie scalano di un bit). 
- **1**: prima versione (non rilasciata).
