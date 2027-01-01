"""Edifici del gioco in alta definizione (solo per i modelli .vxm del gioco, le icone restano in make_icons.py).

Ogni edificio ha: basamento lavorato, muri con pietre d'angolo o graticcio di travi, finestre con cornici e scuri,
porte con stipiti e gradini, tetti a tegole o scandole con trave di colmo, comignoli, e un cortile pieno di oggetti
(botti, casse, sacchi, steccati, carretti, cataste di legna, fieno, lanterne, cespugli, vasi di fiori).

Le parti animate non sono nella mesh: il modello registra dei punti di aggancio (ANCHORS) che l'esportazione scrive in coda
al .vxm e che il gioco usa per fumo, bandiere al vento, torce, fucina, pale del mulino, lama della sega e sfera armillare.

Convenzioni come in lib.py: Z in alto, fronte verso +Y. L'ingombro di ogni edificio resta quello dei vecchi modelli
(export_models.HALF), perché la scala nel gioco si calcola su quello.
"""
import math
import random
from lib import *  # noqa
import lib

PI = math.pi

# ───────────── Tavolozza ─────────────
BLUE_M = (0.125, 0.28, 0.705)       # colore di squadra intermedio (luminosità 200)
BLUE_L = (0.20, 0.44, 0.95)         # colore di squadra chiaro (luminosità 255, come BLUE ma distinto per il materiale)
TEAM_SHADES = {BLUE: 255, BLUE_D: 140, BLUE_M: 200}

TILE = (0.66, 0.27, 0.18)
TILE_D = (0.54, 0.21, 0.15)
SLATE = (0.33, 0.35, 0.42)
SLATE_D = (0.26, 0.28, 0.34)
SHINGLE = (0.46, 0.33, 0.22)
SHINGLE_D = (0.37, 0.26, 0.17)
THATCH_D = (0.66, 0.53, 0.24)
COBBLE = (0.56, 0.53, 0.49)
COBBLE_D = (0.47, 0.45, 0.42)
DIRT = (0.44, 0.34, 0.22)
DIRT_D = (0.36, 0.28, 0.18)
GRASS = (0.34, 0.52, 0.24)
GRASS_D = (0.25, 0.42, 0.19)
LEAF = (0.22, 0.46, 0.2)
LEAF_L = (0.32, 0.56, 0.24)
GLASS = (0.16, 0.2, 0.3)
LIT = (0.98, 0.78, 0.42)
STONE_L = (0.70, 0.68, 0.63)
TIMBER = (0.36, 0.23, 0.13)
IRON = (0.24, 0.24, 0.27)
HAY = (0.86, 0.72, 0.34)
SACK = (0.80, 0.72, 0.54)
RED_F = (0.82, 0.22, 0.2)
YEL_F = (0.96, 0.82, 0.26)
WHT_F = (0.95, 0.93, 0.88)
WATER = (0.22, 0.42, 0.62)

# ───────────── Punti di aggancio delle animazioni ─────────────
SMOKE, SMOKE_DARK, FLAG, TORCH, SAW, SAILS, FORGE, ARMILLARY, WATERWHEEL = range(9)
ANCHORS = []


def anchor(kind, p, size=1.0):
    ANCHORS.append((kind, (p[0], p[1], p[2]), size))


def reset_anchors():
    ANCHORS.clear()


def shade(c, k):
    return (min(1, c[0] * k), min(1, c[1] * k), min(1, c[2] * k))


# ───────────── Elementi architettonici ─────────────

class H:
    """Un corpo di fabbrica rettangolare: centro (x, y), base z0, larghezza w (X), profondità l (Y), altezza h."""
    def __init__(self, x, y, z0, w, l, h):
        self.x, self.y, self.z0, self.w, self.l, self.h = x, y, z0, w, l, h


def face(hs, side, u, z, a, b, d, col, out=0.0, rot_extra=0.0):
    """Scatola appoggiata alla faccia `side` ('f' +Y, 'b' -Y, 'r' +X, 'l' -X): u = scostamento lungo la faccia,
    z = quota del centro, a = larghezza lungo la faccia, b = altezza, d = sporgenza."""
    if side == "f":
        return box((hs.x + u, hs.y + hs.l / 2 + d / 2 + out, z), (a, d, b), col, 0)
    if side == "b":
        return box((hs.x - u, hs.y - hs.l / 2 - d / 2 - out, z), (a, d, b), col, 0)
    if side == "r":
        return box((hs.x + hs.w / 2 + d / 2 + out, hs.y - u, z), (d, a, b), col, 0)
    return box((hs.x - hs.w / 2 - d / 2 - out, hs.y + u, z), (d, a, b), col, 0)


def face_len(hs, side):
    return hs.w if side in ("f", "b") else hs.l


def window(hs, side, u, z, a=0.42, b=0.55, lit=False, shutters=True, frame=TIMBER):
    face(hs, side, u, z, a, b, 0.04, LIT if lit else GLASS)
    face(hs, side, u, z + b / 2 + 0.04, a + 0.16, 0.08, 0.1, frame)            # architrave
    face(hs, side, u, z - b / 2 - 0.04, a + 0.2, 0.07, 0.14, shade(frame, 1.15))  # davanzale
    face(hs, side, u, z, 0.04, b, 0.07, frame)                                # montante
    if shutters:
        sc = (0.30, 0.42, 0.26) if (int(u * 10) % 2 == 0) else (0.42, 0.24, 0.18)
        face(hs, side, u - a / 2 - a * 0.28, z, a * 0.5, b, 0.05, sc)
        face(hs, side, u + a / 2 + a * 0.28, z, a * 0.5, b, 0.05, sc)


def arch_window(hs, side, u, z, a=0.36, b=0.7, col=STONE_L):
    """Finestra ad arco (monofora) in pietra."""
    face(hs, side, u, z, a, b, 0.04, GLASS)
    face(hs, side, u, z + b / 2 + 0.05, a + 0.14, 0.12, 0.1, col)
    face(hs, side, u, z - b / 2 - 0.04, a + 0.16, 0.08, 0.12, col)
    face(hs, side, u - a / 2 - 0.05, z, 0.08, b, 0.08, col)
    face(hs, side, u + a / 2 + 0.05, z, 0.08, b, 0.08, col)


def door(hs, side, u, a=0.8, b=1.25, col=DWOOD, frame=STONE_L, step=True, z=None):
    z0 = hs.z0 if z is None else z
    face(hs, side, u, z0 + b / 2, a, b, 0.05, col)
    for k in range(3):   # assi verticali
        face(hs, side, u - a / 3 + k * a / 3, z0 + b / 2, 0.03, b, 0.07, shade(col, 0.7))
    face(hs, side, u, z0 + b * 0.3, a, 0.06, 0.08, IRON)          # cerniere
    face(hs, side, u, z0 + b * 0.75, a, 0.06, 0.08, IRON)
    face(hs, side, u, z0 + b + 0.08, a + 0.3, 0.16, 0.12, frame)  # architrave
    face(hs, side, u - a / 2 - 0.08, z0 + b / 2, 0.14, b, 0.1, frame)
    face(hs, side, u + a / 2 + 0.08, z0 + b / 2, 0.14, b, 0.1, frame)
    if step:
        face(hs, side, u, z0 - 0.03, a + 0.4, 0.1, 0.35, COBBLE)


def quoins(hs, col=STONE_L, n=None):
    """Pietre d'angolo sfalsate sui quattro spigoli."""
    n = n or max(4, int(hs.h / 0.3))
    sz = hs.h / n
    rnd = random.Random(int(hs.w * 53 + hs.h * 7))
    for i in range(n):
        z = hs.z0 + (i + 0.5) * sz
        big = 0.32 if i % 2 == 0 else 0.2
        for sx in (-1, 1):
            for sy in (-1, 1):
                cx, cy = hs.x + sx * hs.w / 2, hs.y + sy * hs.l / 2
                c = shade(col, 0.84 + rnd.random() * 0.18)   # ogni concio ha il suo tono
                box((cx - sx * (big / 2 - 0.04), cy + sy * 0.03, z), (big, 0.07, sz * 0.88), c, 0)
                box((cx + sx * 0.03, cy - sy * (0.26 - big / 2 + 0.04), z), (0.07, 0.52 - big, sz * 0.88), c, 0)


def stone_courses(hs, col, sides="fblr", rows=None, rnd=None):
    """Conci sporgenti sparsi sui muri, per spezzare le superfici lisce."""
    rnd = rnd or random.Random(int(hs.w * 100 + hs.l * 10))
    rows = rows or max(2, int(hs.h / 0.45))
    for s in sides:
        L = face_len(hs, s)
        for r in range(rows):
            z = hs.z0 + (r + 0.5) * hs.h / rows
            for k in range(max(1, int(L / 1.3))):
                if rnd.random() < 0.45:
                    u = (rnd.random() - 0.5) * (L - 0.7)
                    face(hs, s, u, z, 0.3 + rnd.random() * 0.35, hs.h / rows * 0.7, 0.03, shade(col, 0.9 + rnd.random() * 0.2))


def ashlar(hs, col, sides="fblr", bh=0.3, bw=0.62, skip=None, rnd=None):
    """Paramento in conci squadrati a corsi sfalsati che copre tutta la faccia, con tono diverso per ogni concio.
    skip(side, u, z) -> True lascia il posto libero (porte, finestre)."""
    rnd = rnd or random.Random(int(hs.w * 71 + hs.h * 17 + hs.l))
    rows = max(2, int(round(hs.h / bh)))
    rh = hs.h / rows
    for s in sides:
        L = face_len(hs, s)
        for r in range(rows):
            z = hs.z0 + (r + 0.5) * rh
            u = -L / 2
            if r % 2:
                u += bw * 0.5   # mezzo concio in testa ai corsi dispari
                face(hs, s, -L / 2 + bw * 0.25, z, bw * 0.5 - 0.04, rh - 0.045, 0.025, shade(col, 0.86 + rnd.random() * 0.2))
            while u < L / 2 - 0.05:
                w = min(bw * (0.75 + rnd.random() * 0.5), L / 2 - u)
                cu = u + w / 2
                if not (skip and skip(s, cu, z)):
                    face(hs, s, cu, z, w - 0.045, rh - 0.045, 0.025, shade(col, 0.86 + rnd.random() * 0.2))
                u += w


def timber_frame(hs, col=TIMBER, sides="fblr", braces=True, posts=2.0):
    """Graticcio di travi: montanti, trave di base, trave a metà e in cima, saette diagonali."""
    for s in sides:
        L = face_len(hs, s)
        n = max(2, int(round(L / posts)))
        for i in range(n + 1):
            u = -L / 2 + i * L / n
            face(hs, s, u, hs.z0 + hs.h / 2, 0.14, hs.h, 0.07, col)
        for zz in (hs.z0 + 0.07, hs.z0 + hs.h * 0.52, hs.z0 + hs.h - 0.07):
            face(hs, s, 0, zz, L + 0.04, 0.13, 0.08, col)
        if braces:
            for i in range(n):
                u0 = -L / 2 + i * L / n
                u1 = u0 + L / n
                zl, zh = hs.z0 + hs.h * 0.52, hs.z0 + hs.h - 0.07
                ang = math.atan2(zh - zl, u1 - u0)
                lng = math.hypot(zh - zl, u1 - u0)
                um, zm = (u0 + u1) / 2, (zl + zh) / 2
                sgn = 1 if i % 2 == 0 else -1
                if s in ("f", "b"):
                    yy = hs.y + (hs.l / 2 + 0.04) * (1 if s == "f" else -1)
                    xx = hs.x + (um if s == "f" else -um)
                    box((xx, yy, zm), (lng, 0.06, 0.11), col, 0, rot=(0, -ang * sgn * (1 if s == "f" else -1), 0))
                else:
                    xx = hs.x + (hs.w / 2 + 0.04) * (1 if s == "r" else -1)
                    yy = hs.y + (-um if s == "r" else um)
                    box((xx, yy, zm), (0.06, lng, 0.11), col, 0, rot=(ang * sgn, 0, 0))


def roof(c, w, l, h, cols, over=0.3, rows=6, ridge=TIMBER, along="y", wood=None):
    """Tetto a due falde con file di tegole in rilievo alternate e trave di colmo. along: direzione del colmo."""
    if along == "x":
        objs = []
        with Rec() as r:
            roof((0, 0, 0), l, w, h, cols, over, rows, ridge, "y", wood)
        group(r.get(), (c[0], c[1], c[2]), (0, 0, PI / 2))
        return
    prism_gable(c, w, l, h, cols[0], over=over)
    hw = w / 2 + over
    th = math.atan2(h, hw)
    sl = math.hypot(h, hw)
    L = l + 2 * over + 0.06
    thatch = cols[0] == THATCH
    rnd = random.Random(int(w * 97 + l * 31 + h * 13))
    # file fitte di tegole/scandole sovrapposte (passo ~0.32): ogni fila è spezzata in pezzi sfalsati di mezzo passo
    # rispetto alla fila sopra, con tono e inclinazione appena diversi, così la falda non sembra una tavola unica
    rows = max(rows, int(round(sl / (0.42 if thatch else 0.32))))
    seg = 9.0 if thatch else 0.62
    for side in (1, -1):
        nx, nz = side * math.sin(th), math.cos(th)
        for i in range(rows):
            t = (i + 0.5) / rows
            px = c[0] + side * hw * t
            pz = c[2] + h * (1 - t)
            base = cols[i % len(cols)]
            n = max(1, int(round(L / seg)))
            off = (0.5 if i % 2 else 0.0) * L / n
            ys = [c[1] - L / 2] + [c[1] - L / 2 + off + k * L / n for k in range(1 if off else 1, n + (1 if off else 0))] + [c[1] + L / 2]
            ys = sorted(set(y for y in ys if c[1] - L / 2 <= y <= c[1] + L / 2 + 1e-6))
            for y0, y1 in zip(ys, ys[1:]):
                if y1 - y0 < 0.05:
                    continue
                col = shade(base, 0.9 + rnd.random() * 0.2)
                tilt = side * (th + 0.07)
                d = 0.15 + 0.03 * (1 - t)
                box((px + nx * d, (y0 + y1) / 2, pz + nz * d), (sl / rows * 1.12, (y1 - y0) - (0.0 if thatch else 0.035), 0.08 if not thatch else 0.13), col, 0, rot=(0, tilt, 0))
    box((c[0], c[1], c[2] + h + 0.12), (0.22, l + 2 * over + 0.12, 0.2), ridge, 0)
    # tavole di testata sotto le falde (sui due timpani)
    for sy in (1, -1):
        for side in (1, -1):
            box((c[0] + side * hw / 2, c[1] + sy * (l / 2 + over + 0.04), c[2] + h / 2 + 0.05), (sl, 0.07, 0.14), ridge, 0, rot=(0, side * th, 0))
    roof_wood(c, l, h, hw, th, sl, over, wood or ridge)


def roof_wood(c, l, h, hw, th, sl, over, wood):
    """Dettagli in legno del tetto: listelli coprigiunto lungo le falde, tavola di gronda, teste delle travi
    sotto la gronda e corna incrociate sopra i timpani."""
    L = l + 2 * over
    dark = shade(wood, 0.82)
    n = max(2, int(round(L / 1.25)))
    for side in (1, -1):
        nx, nz = side * math.sin(th), math.cos(th)
        # tavole di bordo lungo le due testate della falda (i vecchi listelli sopra le tegole sono tolti: sembravano tavole)
        for y in (c[1] - L / 2 - 0.02, c[1] + L / 2 + 0.02):
            box((c[0] + side * hw / 2 + nx * 0.2, y, c[2] + h / 2 + nz * 0.2), (sl * 0.98, 0.08, 0.14), dark, 0, rot=(0, side * th, 0))
        # tavola di gronda
        box((c[0] + side * (hw + 0.02), c[1], c[2] + 0.06), (0.07, L + 0.04, 0.2), wood, 0, rot=(0, side * th, 0))
        # teste delle travi che sporgono sotto la gronda
        m = max(3, int(round(L / 0.6)))
        for i in range(m):
            y = c[1] - L / 2 + (i + 0.5) * L / m
            box((c[0] + side * (hw - 0.12), y, c[2] - 0.08), (0.42, 0.11, 0.11), dark, 0, rot=(0, side * th, 0))
    # corna incrociate in cima ai due timpani
    for sy in (1, -1):
        y = c[1] + sy * (L / 2 + 0.06)
        for side in (1, -1):
            box((c[0] - side * 0.16, y, c[2] + h + 0.2), (0.75, 0.08, 0.1), wood, 0, rot=(0, side * th, 0))


def chimney(x, y, z0, h, col=STONE, dark=False, w=0.5):
    box((x, y, z0 + h / 2), (w, w, h), col, 0)
    box((x, y, z0 + h + 0.06), (w + 0.16, w + 0.16, 0.14), shade(col, 0.8), 0)
    box((x, y, z0 + h + 0.12), (w * 0.6, w * 0.6, 0.06), DARK, 0)
    anchor(SMOKE_DARK if dark else SMOKE, (x, y, z0 + h + 0.25), w / 0.5)


def pole(x, y, z0, h, team_knob=True):
    """Asta di bandiera: il drappo lo disegna il gioco (animato), qui solo asta, pomolo e aggancio."""
    beam((x, y, z0), (x, y, z0 + h), 0.1, DWOOD)
    sphere((x, y, z0 + h + 0.06), 0.1, GOLD)
    anchor(FLAG, (x, y, z0 + h - 0.05), 1.0)


def plinth(x, y, w, l, h=0.3, col=DSTONE, top=None):
    box((x, y, h / 2), (w, l, h), col, 0)
    box((x, y, h + 0.03), (w - 0.12, l - 0.12, 0.06), top or shade(col, 1.12), 0)


def paving(x, y, w, l, z=0.0, col=COBBLE, rnd=None, density=1.0):
    """Lastricato: lastre di pietra di tono variabile."""
    rnd = rnd or random.Random(int(w * 37 + l * 11))
    # file di lastre di lunghezza variabile, a giunti sfalsati (come un lastricato vero, non una scacchiera)
    ny = max(1, int(l / 0.42))
    rl = l / ny
    for j in range(ny):
        py = y - l / 2 + (j + 0.5) * rl
        u = x - w / 2
        while u < x + w / 2 - 0.05:
            sw = min(0.3 + rnd.random() * 0.55, x + w / 2 - u)
            if rnd.random() <= density:
                box((u + sw / 2, py + (rnd.random() - 0.5) * 0.03, z + 0.02 + rnd.random() * 0.012),
                    (sw - 0.05, rl - 0.05, 0.045), shade(col, 0.86 + rnd.random() * 0.2), 0)
            u += sw


# ───────────── Oggetti di scena ─────────────

def barrel(x, y, z=0.0, s=1.0, lying=False):
    if lying:
        cyl((x, y, z + 0.28 * s), 0.28 * s, 0.7 * s, WOOD, 8, rot=(0, PI / 2, 0))
        for k in (-0.22, 0.22):
            cyl((x + k * s, y, z + 0.28 * s), 0.3 * s, 0.06 * s, IRON, 8, rot=(0, PI / 2, 0))
        return
    cyl((x, y, z + 0.35 * s), 0.27 * s, 0.7 * s, WOOD, 8)
    for k in (0.12, 0.58):
        cyl((x, y, z + k * s), 0.29 * s, 0.06 * s, IRON, 8)
    cyl((x, y, z + 0.71 * s), 0.24 * s, 0.03 * s, DWOOD, 8)


def crate(x, y, z=0.0, s=1.0, a=0.0):
    box((x, y, z + 0.25 * s), (0.5 * s, 0.5 * s, 0.5 * s), WOOD, 0, rot=(0, 0, a))
    box((x, y, z + 0.25 * s), (0.54 * s, 0.54 * s, 0.08 * s), DWOOD, 0, rot=(0, 0, a))
    box((x, y, z + 0.25 * s), (0.08 * s, 0.54 * s, 0.54 * s), DWOOD, 0, rot=(0, 0, a))


def sack(x, y, z=0.0, s=1.0):
    sphere((x, y, z + 0.2 * s), 0.24 * s, SACK, (1, 0.85, 1.0))
    sphere((x, y, z + 0.44 * s), 0.08 * s, shade(SACK, 0.85))


def haybale(x, y, z=0.0, s=1.0, a=0.0):
    box((x, y, z + 0.22 * s), (0.8 * s, 0.5 * s, 0.44 * s), HAY, 0, rot=(0, 0, a))
    box((x, y, z + 0.22 * s), (0.82 * s, 0.06 * s, 0.46 * s), THATCH_D, 0, rot=(0, 0, a))


def woodpile(x, y, z=0.0, n=3, length=1.2, a=0.0, s=1.0):
    with Rec() as r:
        for k in range(n):
            for j in range(n - k):
                cyl(((j - (n - 1 - k) / 2) * 0.26 * s, 0, 0.13 * s + k * 0.22 * s), 0.12 * s, length, (0.55, 0.38, 0.22), 6, rot=(PI / 2, 0, 0))
                cyl(((j - (n - 1 - k) / 2) * 0.26 * s, length / 2 + 0.005, 0.13 * s + k * 0.22 * s), 0.09 * s, 0.01, (0.82, 0.66, 0.44), 6, rot=(PI / 2, 0, 0))
    group(r.get(), (x, y, z), (0, 0, a))


def fence(pts, h=0.7, col=WOOD):
    for (a, b) in zip(pts, pts[1:]):
        d = math.hypot(b[0] - a[0], b[1] - a[1])
        n = max(1, int(d / 0.9))
        for i in range(n + 1):
            t = i / n
            beam((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, 0), (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, h + 0.08), 0.1, DWOOD, 5)
        for zz in (h * 0.45, h * 0.9):
            beam((a[0], a[1], zz), (b[0], b[1], zz), 0.06, col, 4)


def bush(x, y, s=1.0, rnd=None, flowers=None):
    rnd = rnd or random.Random(int(x * 100 + y * 7))
    for k in range(3):
        ox, oy = (rnd.random() - 0.5) * 0.4 * s, (rnd.random() - 0.5) * 0.4 * s
        sphere((x + ox, y + oy, 0.22 * s + k * 0.04), (0.28 + rnd.random() * 0.1) * s, LEAF if k % 2 else LEAF_L, (1, 1, 0.8))
    if flowers:
        for k in range(3):
            sphere((x + (rnd.random() - 0.5) * 0.5 * s, y + (rnd.random() - 0.5) * 0.5 * s, 0.42 * s), 0.07 * s, flowers)


def flowerbox(hs, side, u, z):
    face(hs, side, u, z, 0.6, 0.14, 0.18, DWOOD)
    for k, c in enumerate((RED_F, YEL_F, RED_F)):
        face(hs, side, u - 0.2 + k * 0.2, z + 0.12, 0.13, 0.12, 0.14, c, 0.02)


def lantern_post(x, y, h=1.4):
    beam((x, y, 0), (x, y, h), 0.08, IRON, 5)
    box((x, y, h + 0.1), (0.2, 0.2, 0.22), LIT, 0)
    cone((x, y, h + 0.28), 0.18, 0.16, IRON, 4)


def torch(x, y, z, wall_dir=None):
    """Torcia (fiamma animata dal gioco)."""
    beam((x, y, z - 0.35), (x, y, z), 0.07, DWOOD, 5)
    cyl((x, y, z + 0.02), 0.07, 0.08, IRON, 6)
    anchor(TORCH, (x, y, z + 0.1), 1.0)


def cart(x, y, a=0.0, load=None):
    with Rec() as r:
        box((0, 0, 0.55), (0.9, 1.5, 0.08), WOOD, 0)
        for sx in (-1, 1):
            box((sx * 0.44, 0, 0.72), (0.05, 1.5, 0.3), WOOD, 0)
        for sy in (-1, 1):
            box((0, sy * 0.74, 0.72), (0.9, 0.05, 0.3), WOOD, 0)
        for sx in (-1, 1):
            cyl((sx * 0.52, -0.2, 0.36), 0.36, 0.08, DWOOD, 8, rot=(0, PI / 2, 0))
            cyl((sx * 0.56, -0.2, 0.36), 0.09, 0.06, IRON, 6, rot=(0, PI / 2, 0))
        for sx in (-0.3, 0.3):
            beam((sx, 0.75, 0.55), (sx * 0.6, 1.6, 0.25), 0.07, DWOOD, 5)
        if load == "hay":
            box((0, 0, 0.95), (0.8, 1.4, 0.5), HAY, 0)
        elif load == "logs":
            for k in range(3):
                cyl(((k - 1) * 0.26, 0, 0.75), 0.12, 1.5, (0.55, 0.38, 0.22), 6, rot=(PI / 2, 0, 0))
            cyl((0, 0, 0.95), 0.12, 1.5, (0.55, 0.38, 0.22), 6, rot=(PI / 2, 0, 0))
        elif load == "ore":
            for k in range(4):
                sphere(((k % 2 - 0.5) * 0.3, (k // 2 - 0.5) * 0.5, 0.78), 0.2, GOLD if k % 2 else DSTONE, (1, 1, 0.7))
        elif load == "sacks":
            for k in range(3):
                sphere((0, (k - 1) * 0.42, 0.8), 0.24, SACK, (1, 0.9, 0.8))
    group(r.get(), (x, y, 0), (0, 0, a))


def well(x, y):
    cyl((x, y, 0.35), 0.5, 0.7, STONE, 8, smooth=False)
    cyl((x, y, 0.7), 0.42, 0.04, WATER, 8)
    for sx in (-1, 1):
        beam((x + sx * 0.42, y, 0.6), (x + sx * 0.42, y, 1.45), 0.08, DWOOD, 5)
    beam((x - 0.5, y, 1.4), (x + 0.5, y, 1.4), 0.07, DWOOD, 5)
    prism_gable((x, y, 1.45), 0.5, 1.2, 0.4, SHINGLE, over=0.1)
    cyl((x, y, 1.15), 0.12, 0.2, WOOD, 6)


def trough(x, y, a=0.0):
    with Rec() as r:
        box((0, 0, 0.25), (1.2, 0.45, 0.4), WOOD, 0)
        box((0, 0, 0.43), (1.08, 0.33, 0.04), WATER, 0)
    group(r.get(), (x, y, 0), (0, 0, a))


def wall_banner(hs, side, u, z, b=1.1, a=0.5):
    """Stendardo di squadra appeso al muro, con asta orizzontale e punta a coda di rondine."""
    face(hs, side, u, z + b / 2 + 0.05, a + 0.2, 0.06, 0.12, DWOOD)
    face(hs, side, u, z, a, b, 0.04, BLUE, 0.02)
    face(hs, side, u, z - b * 0.05, a * 0.5, b * 0.35, 0.02, GOLD, 0.06)
    face(hs, side, u - a / 4, z - b / 2 - 0.08, a / 2 * 0.7, 0.16, 0.04, BLUE_M, 0.02)
    face(hs, side, u + a / 4, z - b / 2 - 0.08, a / 2 * 0.7, 0.16, 0.04, BLUE_M, 0.02)


def shield_on(hs, side, u, z, r=0.28, col=BLUE):
    if side == "f":
        c = (hs.x + u, hs.y + hs.l / 2 + 0.05, z); rot = (PI / 2, 0, 0)
    elif side == "b":
        c = (hs.x - u, hs.y - hs.l / 2 - 0.05, z); rot = (PI / 2, 0, 0)
    elif side == "r":
        c = (hs.x + hs.w / 2 + 0.05, hs.y - u, z); rot = (0, PI / 2, 0)
    else:
        c = (hs.x - hs.w / 2 - 0.05, hs.y + u, z); rot = (0, PI / 2, 0)
    cyl(c, r, 0.06, col, 8, rot=rot)
    cyl(c, r * 0.3, 0.1, GOLD, 6, rot=rot)


def merlons(x, y, w, l, z, col=DSTONE, size=0.36, h=0.42, gap=0.62, inset=0.0):
    """Merli su un perimetro rettangolare, con passo regolare."""
    for (ax, ay, bx, by) in ((-1, -1, 1, -1), (1, -1, 1, 1), (1, 1, -1, 1), (-1, 1, -1, -1)):
        x0, y0 = x + ax * (w / 2 - inset), y + ay * (l / 2 - inset)
        x1, y1 = x + bx * (w / 2 - inset), y + by * (l / 2 - inset)
        d = math.hypot(x1 - x0, y1 - y0)
        n = max(2, int(d / gap))
        for i in range(n):
            t = (i + 0.25) / n
            px, py = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
            if abs(x1 - x0) > 1e-6:
                box((px, py, z + h / 2), (size, 0.26, h), col, 0)
            else:
                box((px, py, z + h / 2), (0.26, size, h), col, 0)


def round_merlons(x, y, r, z, n=8, col=DSTONE, h=0.4):
    for i in range(n):
        a = (i + 0.5) * 2 * PI / n
        box((x + math.cos(a) * r, y + math.sin(a) * r, z + h / 2), (0.24, 2 * PI * r / n * 0.5, h), col, 0, rot=(0, 0, a))


def arrow_slits(x, y, r, z, n=4, h=0.55, a0=0.0):
    for i in range(n):
        a = a0 + i * 2 * PI / n
        box((x + math.cos(a) * (r + 0.005), y + math.sin(a) * (r + 0.005), z), (0.06, 0.1, h), DARK, 0, rot=(0, 0, a))


def ground(w, l, col=DIRT, x=0.0, y=0.0, z=0.0):
    box((x, y, z + 0.06), (w, l, 0.12), col, 0)


def grass_tufts(pts, rnd=None):
    rnd = rnd or random.Random(len(pts))
    for (x, y) in pts:
        for k in range(3):
            cone((x + (rnd.random() - 0.5) * 0.2, y + (rnd.random() - 0.5) * 0.2, 0.2), 0.08, 0.32, GRASS if k % 2 else GRASS_D, 4)


# ───────────── Edifici ─────────────

def b_municipio():
    # basamento a gradoni e piazzale lastricato
    plinth(0, 0, 6.0, 5.0, 0.24, DSTONE)
    paving(0, 0.2, 5.7, 4.5, 0.27, COBBLE)
    for k in range(3):
        box((0.5, 2.3 + k * 0.17, 0.08 + (2 - k) * 0.08), (1.6 + 0.2 * (2 - k), 0.2, 0.16 + (2 - k) * 0.16), STONE_L, 0)
    # palazzo: piano terra in pietra, piano nobile a graticcio
    g = H(0.35, 0.1, 0.32, 4.4, 3.4, 1.3)
    box((g.x, g.y, g.z0 + g.h / 2), (g.w, g.l, g.h), STONE, 0)
    quoins(g)
    p = H(0.35, 0.1, g.z0 + g.h, 4.6, 3.6, 1.25)
    box((p.x, p.y, p.z0 + p.h / 2), (p.w, p.l, p.h), PLASTER, 0)
    box((p.x, p.y, p.z0 + 0.04), (p.w + 0.12, p.l + 0.12, 0.1), TIMBER, 0)    # aggetto
    timber_frame(p, TIMBER, "fblr", True, 1.15)
    roof((p.x, p.y, p.z0 + p.h), p.w, p.l, 1.5, (TILE, TILE_D), 0.32, 7, BLUE_D, "x", TIMBER)  # coppi, colmo nel colore di squadra
    # loggia d'ingresso ad archi sul fronte
    for k in range(4):
        u = -1.4 + k * 0.95
        if k in (1, 2):
            continue
        face(g, "f", u, g.z0 + g.h * 0.5, 0.2, g.h, 0.25, STONE_L)
    door(g, "f", 0.0, 0.95, 1.1, DWOOD, STONE_L, False)
    for u in (-1.6, 1.6):
        arch_window(g, "f", u, g.z0 + 0.72, 0.34, 0.6)
    for s in "blr":
        for u in (-1.0, 1.0) if s in "lr" else (-1.4, 0, 1.4):
            arch_window(g, s, u, g.z0 + 0.72, 0.3, 0.55)
    for u in (-1.5, -0.5, 0.5, 1.5):
        window(p, "f", u, p.z0 + 0.62, 0.38, 0.52, lit=(u in (-0.5, 0.5)))
        window(p, "b", u, p.z0 + 0.62, 0.38, 0.52)
    for u in (-0.9, 0.9):
        window(p, "l", u, p.z0 + 0.62, 0.38, 0.52)
        window(p, "r", u, p.z0 + 0.62, 0.38, 0.52)
    flowerbox(p, "f", -1.5, p.z0 + 0.3); flowerbox(p, "f", 1.5, p.z0 + 0.3)
    # balcone con stendardo
    face(p, "f", 0, p.z0 + 0.05, 1.4, 0.1, 0.5, STONE_L)
    for k in range(6):
        face(p, "f", -0.6 + k * 0.24, p.z0 + 0.3, 0.06, 0.4, 0.04, STONE_L, 0.44)
    face(p, "f", 0, p.z0 + 0.5, 1.4, 0.07, 0.08, STONE_L, 0.42)
    wall_banner(p, "f", 0, p.z0 + 0.8, 0.9, 0.45)
    # torre civica con orologio, cella campanaria e guglia
    t = H(-1.95, -1.25, 0.28, 1.6, 1.6, 4.6)
    box((t.x, t.y, t.z0 + t.h / 2), (t.w, t.l, t.h), STONE, 0)
    quoins(t, STONE_L)
    stone_courses(t, STONE, "fr")
    for s in "fr":
        arch_window(t, s, 0, t.z0 + 1.8, 0.24, 0.5)
    # orologio
    cyl((t.x, t.y + t.l / 2 + 0.04, t.z0 + 3.2), 0.48, 0.06, WHT_F, 8, rot=(PI / 2, 0, 0))
    cyl((t.x, t.y + t.l / 2 + 0.06, t.z0 + 3.2), 0.52, 0.04, GOLD, 8, rot=(PI / 2, 0, 0))
    cyl((t.x, t.y + t.l / 2 + 0.09, t.z0 + 3.2), 0.44, 0.04, WHT_F, 8, rot=(PI / 2, 0, 0))
    box((t.x, t.y + t.l / 2 + 0.12, t.z0 + 3.34), (0.05, 0.03, 0.3), DARK, 0)
    box((t.x + 0.1, t.y + t.l / 2 + 0.12, t.z0 + 3.2), (0.22, 0.03, 0.05), DARK, 0)
    cyl((t.x + t.w / 2 + 0.04, t.y, t.z0 + 3.2), 0.46, 0.06, WHT_F, 8, rot=(0, PI / 2, 0))
    cyl((t.x + t.w / 2 + 0.06, t.y, t.z0 + 3.2), 0.5, 0.04, GOLD, 8, rot=(0, PI / 2, 0))
    # cornice e cella campanaria aperta
    zc = t.z0 + t.h
    box((t.x, t.y, zc + 0.08), (t.w + 0.24, t.l + 0.24, 0.16), DSTONE, 0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            box((t.x + sx * 0.66, t.y + sy * 0.66, zc + 0.6), (0.26, 0.26, 0.9), STONE_L, 0)
    sphere((t.x, t.y, zc + 0.72), 0.3, GOLD, (1, 1, 1.1))
    box((t.x, t.y, zc + 1.1), (t.w + 0.2, t.l + 0.2, 0.14), DSTONE, 0)
    cyl((t.x, t.y, zc + 1.95), 1.1, 1.6, SLATE_D, 4, rot=(0, 0, PI / 4), r2=0.04)
    for sx in (-1, 1):
        for sy in (-1, 1):
            cone((t.x + sx * 0.72, t.y + sy * 0.72, zc + 1.45), 0.13, 0.5, BLUE_M, 4)
    pole(t.x, t.y, zc + 2.7, 1.3)
    chimney(1.7, -0.7, p.z0 + 0.9, 1.3, STONE)
    chimney(-0.6, 1.0, p.z0 + 0.9, 1.15, STONE, w=0.4)
    # piazza: pozzo, lampioni, bancarella, panchine, cespugli
    well(2.4, -1.95)
    lantern_post(-0.6, 2.25); lantern_post(1.6, 2.25)
    torch(g.x - 0.62, g.y + g.l / 2 + 0.12, g.z0 + 1.0); torch(g.x + 0.62, g.y + g.l / 2 + 0.12, g.z0 + 1.0)
    for x in (-2.75, 2.75):
        bush(x, 2.2, 0.8, flowers=RED_F if x < 0 else YEL_F)
    barrel(2.6, 0.9, 0.27); barrel(2.75, 0.4, 0.27, 0.9); crate(2.55, -0.25, 0.27, 0.9, 0.3)
    sack(-2.7, 0.9, 0.27); sack(-2.55, 0.5, 0.27, 0.9)


def b_fattoria():
    ground(6.0, 6.0, DIRT)
    # orto a solchi con piantine
    for i in range(6):
        x = -2.55 + i * 0.62
        box((x, 0.7, 0.16), (0.42, 4.2, 0.12), DIRT_D, 0)
        for j in range(7):
            cone((x, -1.2 + j * 0.62, 0.34), 0.13, 0.36, GRASS if (i + j) % 2 else (0.72, 0.68, 0.28), 4)
    # casa colonica in pietra e intonaco con tetto di paglia
    hs = H(1.35, -1.75, 0.12, 2.6, 2.1, 1.25)
    box((hs.x, hs.y, hs.z0 + hs.h / 2), (hs.w, hs.l, hs.h), PLASTER, 0)
    box((hs.x, hs.y, hs.z0 + 0.25), (hs.w + 0.06, hs.l + 0.06, 0.5), STONE, 0)
    timber_frame(hs, TIMBER, "fblr", False, 1.3)
    roof((hs.x, hs.y, hs.z0 + hs.h), hs.w, hs.l, 1.25, (THATCH, THATCH_D), 0.35, 5, THATCH_D, "x")
    door(hs, "f", 0.3, 0.6, 0.95, DWOOD, TIMBER)
    window(hs, "f", -0.6, hs.z0 + 0.8, 0.34, 0.4, lit=True)
    window(hs, "l", 0.3, hs.z0 + 0.8, 0.34, 0.4)
    window(hs, "r", -0.3, hs.z0 + 0.8, 0.34, 0.4)
    flowerbox(hs, "f", -0.6, hs.z0 + 0.52)
    chimney(hs.x + 0.8, hs.y - 0.3, hs.z0 + 1.0, 1.0, STONE, w=0.35)
    # pagliai e fienile aperto
    for (x, y) in [(-1.9, -2.25), (-2.55, -1.55)]:
        cyl((x, y, 0.6), 0.5, 0.95, THATCH, 8, r2=0.42, rough=1)
        cone((x, y, 1.27), 0.5, 0.4, THATCH_D, 8)
    haybale(-1.0, -2.55, 0.1, 1.0); haybale(-1.0, -2.55, 0.54, 0.95, 0.3)
    # steccato, carretto, attrezzi, galline
    fence([(-2.95, -0.9), (-2.95, 2.95), (2.95, 2.95), (2.95, -0.6)], 0.55)
    cart(2.35, 0.2, 0.2, "hay")
    barrel(0.1, -2.6, 0.12); sack(0.5, -2.6, 0.12)
    beam((-0.5, -0.9, 0.12), (-0.2, -0.75, 1.1), 0.05, WOOD, 4)   # rastrello
    box((-0.2, -0.73, 1.12), (0.4, 0.06, 0.05), DWOOD, 0)
    for (x, y) in [(-0.1, 2.5), (0.3, 2.6), (0.6, 2.4)]:
        sphere((x, y, 0.3), 0.14, WHT_F, (1.2, 0.9, 1))
        cone((x + 0.12, y, 0.44), 0.04, 0.1, RED_F, 4)
    # spaventapasseri
    beam((-1.2, 1.4, 0.1), (-1.2, 1.4, 1.6), 0.08, DWOOD, 4)
    beam((-1.65, 1.4, 1.25), (-0.75, 1.4, 1.25), 0.06, DWOOD, 4)
    box((-1.2, 1.4, 1.15), (0.5, 0.2, 0.5), (0.55, 0.32, 0.22), 0)
    sphere((-1.2, 1.4, 1.62), 0.16, SACK)
    cone((-1.2, 1.4, 1.85), 0.26, 0.24, THATCH_D, 6)


def b_segheria():
    ground(6.0, 6.0, DIRT)
    paving(-0.6, -0.8, 4.0, 3.2, 0.12, (0.5, 0.42, 0.32), density=0.7)
    # capannone aperto su pilastri, con tettoia
    hs = H(-0.6, -0.8, 0.14, 3.4, 2.6, 1.7)
    box((hs.x, hs.y - 0.9, hs.z0 + hs.h / 2), (hs.w, 0.8, hs.h), WOOD, 0)            # muro di fondo chiuso
    for k in range(7):
        face(H(hs.x, hs.y - 0.9, hs.z0, hs.w, 0.8, hs.h), "f", -1.5 + k * 0.5, hs.z0 + hs.h / 2, 0.05, hs.h, 0.04, DWOOD)
    for sx in (-1, 0, 1):
        for sy in (-1, 1):
            box((hs.x + sx * 1.6, hs.y + sy * 1.2, hs.z0 + hs.h / 2), (0.2, 0.2, hs.h), TIMBER, 0)
    box((hs.x, hs.y + 1.2, hs.z0 + hs.h - 0.1), (hs.w + 0.1, 0.18, 0.2), TIMBER, 0)
    for sx in (-1, 1):
        box((hs.x + sx * 1.6, hs.y, hs.z0 + hs.h - 0.1), (0.18, hs.l, 0.2), TIMBER, 0)
    roof((hs.x, hs.y, hs.z0 + hs.h), hs.w, hs.l, 1.2, (SHINGLE, SHINGLE_D), 0.3, 6, TIMBER)
    # banco con sega circolare (la lama gira nel gioco) e tronco in lavorazione
    box((hs.x, hs.y + 0.3, 0.55), (2.6, 0.5, 0.12), WOOD, 0)
    for sx in (-1.1, 1.1):
        for sy in (0.12, 0.48):
            box((hs.x + sx, hs.y + sy, 0.32), (0.1, 0.1, 0.4), DWOOD, 0)
    cyl((hs.x - 0.6, hs.y + 0.3, 0.75), 0.2, 1.2, (0.55, 0.38, 0.22), 6, rot=(0, PI / 2, 0))
    cyl((hs.x + 0.3, hs.y + 0.3, 0.68), 0.12, 0.12, IRON, 6, rot=(PI / 2, 0, 0))
    anchor(SAW, (hs.x + 0.3, hs.y + 0.3, 0.68), 0.55)
    # cataste di tronchi e di assi
    for k in range(3):
        for j in range(3 - k):
            cyl((1.55 + (j - (2 - k) / 2) * 0.62, 1.4, 0.42 + k * 0.53), 0.3, 2.6, (0.55, 0.37, 0.2), 8, rot=(PI / 2, 0, 0.0))
            cyl((1.55 + (j - (2 - k) / 2) * 0.62, 1.4 + 1.31, 0.42 + k * 0.53), 0.24, 0.02, (0.84, 0.68, 0.45), 8, rot=(PI / 2, 0, 0.0))
    for k in range(4):
        box((-2.0, 1.6, 0.2 + k * 0.1), (1.6, 0.9, 0.08), (0.78, 0.6, 0.38) if k % 2 else (0.7, 0.52, 0.32), 0, rot=(0, 0, 0.05 * k))
    for sx in (-2.6, -1.4):
        box((sx, 1.6, 0.14), (0.12, 1.0, 0.1), DWOOD, 0)
    # ceppo con ascia, carretto di tronchi, segatura
    cyl((2.4, -2.1, 0.4), 0.35, 0.55, (0.55, 0.37, 0.2), 8)
    cyl((2.4, -2.1, 0.68), 0.3, 0.02, (0.84, 0.68, 0.45), 8)
    beam((2.4, -2.1, 0.68), (2.75, -1.75, 1.1), 0.05, WOOD, 4)
    box((2.4, -2.05, 0.75), (0.08, 0.25, 0.2), STEEL, 0, rot=(0, 0, 0.8))
    cart(2.4, -1.25, 0.0, "logs")
    for (x, y) in [(0.6, 0.9), (1.0, 0.6), (-1.6, 0.6)]:
        sphere((x, y, 0.12), 0.25, (0.86, 0.72, 0.48), (1.3, 1, 0.25))
    barrel(-2.65, 0.45, 0.12, 0.9)
    torch(hs.x + 1.6, hs.y + 1.33, 1.5)


def b_miniera():
    # collina rocciosa a strati, con macchie d'erba
    cone((0, -0.4, 1.5), 3.25, 3.0, (0.47, 0.4, 0.33), 8, rough=1)
    cone((0.2, -0.7, 2.6), 1.6, 1.3, (0.52, 0.45, 0.38), 7, rough=1)
    cone((-1.7, 0.2, 0.85), 1.55, 1.7, (0.55, 0.47, 0.4), 7, rough=1)
    cone((1.8, -0.2, 0.75), 1.4, 1.5, (0.51, 0.43, 0.36), 7, rough=1)
    rnd = random.Random(5)
    for i in range(9):
        a = rnd.random() * 2 * PI
        r = 1.6 + rnd.random() * 1.0
        sphere((math.cos(a) * r, -0.4 + math.sin(a) * r * 0.8, 0.5 + rnd.random() * 0.8), 0.3 + rnd.random() * 0.25,
               (0.42, 0.37, 0.32) if i % 2 else (0.58, 0.52, 0.46), (1.2, 1, 0.7))
    for (x, y, z) in [(-1.2, -2.2, 0.9), (1.3, -2.0, 1.1), (-0.4, -1.6, 2.4), (2.4, -1.0, 0.4)]:
        sphere((x, y, z), 0.45, GRASS_D, (1.2, 1, 0.35))
    # imbocco armato di travi, con lanterne
    box((0, 1.55, 0.85), (1.5, 0.7, 1.7), DARK, 0)
    for sx in (-0.85, 0.85):
        box((sx, 1.85, 0.95), (0.24, 0.26, 1.9), TIMBER, 0)
    box((0, 1.85, 1.95), (2.2, 0.3, 0.26), TIMBER, 0)
    beam((-0.85, 1.85, 1.6), (-0.4, 1.85, 1.95), 0.12, TIMBER, 4)
    beam((0.85, 1.85, 1.6), (0.4, 1.85, 1.95), 0.12, TIMBER, 4)
    prism_gable((0, 2.0, 2.1), 2.4, 0.7, 0.45, SHINGLE, over=0.08)
    torch(-1.12, 2.05, 1.35); torch(1.12, 2.05, 1.35)
    # binari che escono dalla galleria e carrello pieno d'oro
    for sx in (-0.3, 0.3):
        box((sx, 2.5, 0.06), (0.06, 1.9, 0.06), IRON, 0)
    for k in range(5):
        box((0, 1.75 + k * 0.4, 0.03), (0.9, 0.14, 0.05), DWOOD, 0)
    box((0, 2.55, 0.45), (0.8, 0.95, 0.5), DWOOD, 0)
    box((0, 2.55, 0.45), (0.86, 1.0, 0.08), IRON, 0)
    for sy in (2.25, 2.85):
        for sx in (-0.35, 0.35):
            cyl((sx, sy, 0.17), 0.14, 0.07, IRON, 6, rot=(0, PI / 2, 0))
    for p in [(-0.15, 2.4), (0.18, 2.55), (-0.1, 2.75), (0.15, 2.85)]:
        sphere((p[0], p[1], 0.76), 0.2, GOLD, (1, 1, 0.8), 0.3, 0.8)
    # vene d'oro sulla roccia, mucchi di pietrisco e attrezzi
    for p in [(1.6, 1.0, 0.7), (-1.7, 1.0, 0.6), (1.0, -0.2, 2.2), (-1.0, 0.3, 1.8), (2.4, 0.4, 0.4)]:
        sphere(p, 0.24, GOLD, (1.2, 1, 0.6), 0.3, 0.8)
    for (x, y) in [(2.2, 2.2), (-2.2, 2.0)]:
        cone((x, y, 0.3), 0.7, 0.6, (0.5, 0.46, 0.42), 7)
        sphere((x + 0.15, y + 0.1, 0.45), 0.15, GOLD, (1, 1, 0.8))
    beam((-1.6, 2.6, 0.0), (-1.35, 2.75, 1.0), 0.05, WOOD, 4)   # piccone
    box((-1.35, 2.75, 1.0), (0.6, 0.08, 0.08), IRON, 0, rot=(0, 0.3, 0))
    crate(1.45, 2.7, 0.0, 0.8, 0.2); barrel(-2.6, 1.1, 0.0, 0.9)
    lantern_post(1.3, 1.9, 1.2)


def b_torre():
    cyl((0, 0, 0.25), 1.9, 0.5, DSTONE, 8, smooth=False)
    cyl((0, 0, 0.55), 1.7, 0.1, STONE_L, 8, smooth=False)
    # fusto rastremato con anelli di conci
    cyl((0, 0, 3.1), 1.35, 5.0, STONE, 8, r2=1.15, smooth=False)
    for z in (1.4, 2.6, 3.8):
        cyl((0, 0, z), 1.36 - (z - 0.6) * 0.04 + 0.04, 0.12, STONE_L, 8, smooth=False)
    arrow_slits(0, 0, 1.24, 2.0, 4, 0.6, PI / 8)
    arrow_slits(0, 0, 1.18, 3.3, 4, 0.6, PI / 8 + PI / 4)
    # porta sopraelevata con scala di legno
    box((0, 1.33, 1.6), (0.6, 0.12, 0.9), DWOOD, 0)
    box((0, 1.36, 2.1), (0.8, 0.12, 0.14), STONE_L, 0)
    box((0, 1.55, 1.12), (0.9, 0.5, 0.08), WOOD, 0)
    for k in range(4):
        box((0, 1.9 + k * 0.08, 0.95 - k * 0.24), (0.6, 0.25, 0.06), WOOD, 0)
    beam((-0.32, 2.3, 0.0), (-0.32, 1.8, 1.1), 0.06, DWOOD, 4)
    beam((0.32, 2.3, 0.0), (0.32, 1.8, 1.1), 0.06, DWOOD, 4)
    # beccatelli e ballatoio merlato
    for i in range(8):
        a = (i + 0.5) * 2 * PI / 8
        box((math.cos(a) * 1.25, math.sin(a) * 1.25, 5.45), (0.22, 0.22, 0.4), DSTONE, 0, rot=(0, 0, a))
    cyl((0, 0, 5.75), 1.55, 0.3, DSTONE, 8, smooth=False)
    round_merlons(0, 0, 1.45, 5.9, 8, STONE)
    # tetto conico con lucernari e banderuola
    cyl((0, 0, 6.6), 1.05, 1.4, STONE, 8, smooth=False)
    cone((0, 0, 7.75), 1.4, 1.6, SLATE_D, 8)
    cone((0, 0, 7.35), 1.42, 0.8, BLUE_M, 8)
    for a in (0, PI / 2, PI, 3 * PI / 2):
        box((math.cos(a) * 1.0, math.sin(a) * 1.0, 6.6), (0.08, 0.08, 0.4), DARK, 0, rot=(0, 0, a))
    pole(0, 0, 8.5, 1.0)
    torch(0.52, 1.4, 1.75); torch(-0.52, 1.4, 1.75)
    crate(1.4, 1.2, 0.5, 0.6, 0.4); barrel(-1.35, 1.25, 0.5, 0.7)
    for i in range(3):
        sphere((1.0 + i * 0.2, -1.4, 0.65), 0.14, DSTONE)    # palle di pietra


def b_castello():
    plinth(0, 0, 7.4, 7.4, 0.35, DSTONE)
    paving(0, 0, 4.2, 4.2, 0.38, COBBLE, density=0.9)
    # cortine merlate tra le torri, con camminamento
    for (cx, cy, w, l) in ((0, -2.7, 4.2, 0.7), (0, 2.7, 4.2, 0.7), (-2.7, 0, 0.7, 4.2), (2.7, 0, 0.7, 4.2)):
        hs = H(cx, cy, 0.38, w, l, 2.3)
        box((cx, cy, hs.z0 + hs.h / 2), (w, l, hs.h), STONE, 0)
        ashlar(hs, STONE, "fb" if w > l else "lr", 0.29, 0.6)
        box((cx, cy, hs.z0 + hs.h + 0.06), (w + 0.12, l + 0.12, 0.12), DSTONE, 0)
        merlons(cx, cy, w, l, hs.z0 + hs.h + 0.1, DSTONE, 0.26, 0.34, 0.46)
    # mastio al centro, a due livelli
    k = H(0, 0, 0.38, 2.5, 2.5, 3.9)
    box((0, 0, k.z0 + k.h / 2), (k.w, k.l, k.h), STONE_L, 0)
    ashlar(k, STONE_L, "fblr", 0.3, 0.62, skip=lambda s, u, z: (abs(abs(u) - 0.5) < 0.3 and abs(z - (k.z0 + 2.4)) < 0.4) or (abs(u) < 0.3 and abs(z - (k.z0 + 3.3)) < 0.4) or (s == "f" and abs(u) < 0.6 and abs(z - (k.z0 + 1.6)) < 0.7))
    quoins(k, DSTONE)
    for s in "fblr":
        arch_window(k, s, -0.5, k.z0 + 2.4, 0.26, 0.5, DSTONE)
        arch_window(k, s, 0.5, k.z0 + 2.4, 0.26, 0.5, DSTONE)
        arch_window(k, s, 0, k.z0 + 3.3, 0.3, 0.5, DSTONE)
    wall_banner(k, "f", 0, k.z0 + 1.6, 1.0, 0.5)
    box((0, 0, k.z0 + k.h + 0.1), (k.w + 0.3, k.l + 0.3, 0.2), DSTONE, 0)
    merlons(0, 0, k.w + 0.3, k.l + 0.3, k.z0 + k.h + 0.2, DSTONE, 0.26, 0.36, 0.45)
    roof((0, 0, k.z0 + k.h + 0.2), 1.9, 1.9, 1.2, (SLATE, SLATE_D), 0.12, 4, BLUE_D, "y", DSTONE)
    pole(0, 0, k.z0 + k.h + 1.4, 1.5)
    chimney(0.85, -0.85, k.z0 + k.h, 0.8, DSTONE, w=0.36)
    # quattro torri angolari con coni a due toni
    for sx in (-2.75, 2.75):
        for sy in (-2.75, 2.75):
            cyl((sx, sy, 2.1), 1.0, 3.5, STONE, 8, smooth=False)
            for z in (1.0, 2.2):
                cyl((sx, sy, z), 1.04, 0.1, STONE_L, 8, smooth=False)
            # corsi di conci sulle torri: anelli sottili sfalsati a toni diversi
            rr = random.Random(int(sx * 10 + sy))
            for j in range(11):
                z = 0.55 + j * 0.3
                if abs(z - 1.0) < 0.12 or abs(z - 2.2) < 0.12:
                    continue
                cyl((sx, sy, z), 1.015, 0.25, shade(STONE, 0.88 + rr.random() * 0.16), 8, smooth=False, rot=(0, 0, (j % 2) * PI / 8))
            arrow_slits(sx, sy, 0.98, 2.6, 4, 0.55, PI / 4)
            cyl((sx, sy, 3.98), 1.2, 0.26, DSTONE, 8, smooth=False)
            round_merlons(sx, sy, 1.1, 4.1, 8, DSTONE, 0.36)
            cone((sx, sy, 4.95), 0.95, 1.6, SLATE_D, 8)
            cone((sx, sy, 4.45), 0.97, 0.6, BLUE_M, 8)
            sphere((sx, sy, 5.8), 0.1, GOLD)
    # porta con torrette, archivolto e saracinesca
    gate = H(0, -3.05, 0.38, 1.8, 0.4, 2.6)
    box((-0.85, -3.05, 0.38 + 1.4), (0.6, 0.8, 2.8), STONE_L, 0)
    box((0.85, -3.05, 0.38 + 1.4), (0.6, 0.8, 2.8), STONE_L, 0)
    box((0, -3.05, 0.38 + 2.45), (1.2, 0.8, 0.7), STONE_L, 0)
    box((0, -3.3, 0.38 + 0.85), (1.1, 0.12, 1.7), DARK, 0)
    for k2 in range(5):
        box((-0.44 + k2 * 0.22, -3.38, 0.38 + 0.95), (0.05, 0.05, 1.5), IRON, 0)
    for k2 in range(3):
        box((0, -3.38, 0.38 + 0.5 + k2 * 0.5), (1.0, 0.05, 0.05), IRON, 0)
    merlons(0, -3.05, 2.3, 0.8, 0.38 + 2.8, DSTONE, 0.3, 0.38, 0.55)
    shield_on(H(0, -3.05, 0.38, 1.2, 0.8, 2.8), "b", 0, 0.38 + 2.45, 0.3)
    torch(-0.6, -3.5, 1.7); torch(0.6, -3.5, 1.7)
    # cortile: pozzo, botti, rastrelliera
    well(-1.4, 1.5)
    barrel(1.3, 1.5, 0.38); barrel(1.65, 1.35, 0.38, 0.9); crate(1.5, 1.85, 0.38, 0.8)
    sack(-1.6, -1.5, 0.38); haybale(1.4, -1.6, 0.38, 0.8)


def b_muro():
    # cortina in conci a corsi alterni, con zoccolo a scarpa
    box((0, 0, 0.3), (7.0, 1.75, 0.6), DSTONE, 0)
    box((0, 0, 1.15), (7.0, 1.55, 1.1), STONE, 0)
    rnd = random.Random(3)
    for r in range(3):
        z = 0.72 + r * 0.36
        off = 0.3 if r % 2 else 0.0
        for i in range(10):
            x = -3.3 + off + i * 0.7
            if x > 3.4:
                continue
            for sy in (-1, 1):
                box((x, sy * 0.79, z), (0.62, 0.04, 0.3), shade(STONE, 0.9 + rnd.random() * 0.2), 0)
    # contrafforti
    for x in (-2.4, 0.0, 2.4):
        for sy in (-1, 1):
            box((x, sy * 0.92, 0.7), (0.4, 0.3, 1.4), DSTONE, 0)
    # cornice, camminamento e merli con feritoie
    box((0, 0, 1.78), (7.2, 1.9, 0.16), DSTONE, 0)
    box((0, 0, 1.88), (7.0, 1.2, 0.06), (0.5, 0.47, 0.43), 0)
    for i in range(7):
        x = -3.0 + i * 1.0
        for sy in (-1, 1):
            box((x, sy * 0.78, 2.18), (0.62, 0.34, 0.6), STONE, 0)
            box((x, sy * 0.78, 2.5), (0.68, 0.38, 0.06), DSTONE, 0)
            box((x, sy * 0.96, 2.15), (0.06, 0.02, 0.3), DARK, 0)
    # piccole torce lungo il camminamento
    torch(-3.4, 0.0, 2.25)
    torch(3.4, 0.0, 2.25)
    # edera alla base
    for x in (-2.9, -1.2, 1.5, 3.0):
        sphere((x, 0.88, 0.5), 0.3, LEAF, (1.4, 0.3, 1.2))


def b_fabbro():
    ground(6.0, 6.0, (0.4, 0.34, 0.26))
    paving(-0.4, 0.4, 4.2, 4.8, 0.12, COBBLE_D, density=0.75)
    # bottega in pietra con tetto d'ardesia
    hs = H(-0.6, -0.9, 0.14, 3.4, 2.6, 1.85)
    box((hs.x, hs.y, hs.z0 + hs.h / 2), (hs.w, hs.l, hs.h), STONE, 0)
    quoins(hs, STONE_L)
    stone_courses(hs, STONE, "fblr", 4)
    roof((hs.x, hs.y, hs.z0 + hs.h), hs.w, hs.l, 1.25, (SLATE, SLATE_D), 0.3, 6, TIMBER, "x")
    door(hs, "f", -0.9, 0.75, 1.15, DWOOD, TIMBER)
    window(hs, "f", 0.9, hs.z0 + 1.1, 0.42, 0.5, lit=True)
    window(hs, "l", 0.0, hs.z0 + 1.1, 0.42, 0.5, lit=True)
    window(hs, "r", 0.3, hs.z0 + 1.1, 0.42, 0.5)
    # insegna a bandiera con ferro di cavallo
    face(hs, "f", 0.1, hs.z0 + 1.7, 0.08, 0.08, 0.6, IRON)
    face(hs, "f", 0.1, hs.z0 + 1.45, 0.05, 0.45, 0.04, DWOOD, 0.45)
    face(hs, "f", 0.1, hs.z0 + 1.45, 0.08, 0.25, 0.03, STEEL, 0.47)
    # fucina a tettoia sul davanti: focolare (bagliore animato), mantice, camino grosso
    box((1.55, 0.95, 0.5), (1.3, 1.0, 0.75), STONE_L, 0)
    box((1.55, 0.95, 0.9), (1.1, 0.8, 0.06), DARK, 0)
    for k in range(5):
        sphere((1.3 + (k % 3) * 0.22, 0.8 + (k // 3) * 0.3, 0.95), 0.12, (1.0, 0.45, 0.1), (1, 1, 0.5))
    anchor(FORGE, (1.55, 0.95, 1.0), 1.0)
    box((1.55, 0.3, 2.3), (0.9, 0.8, 2.4), DSTONE, 0)
    box((1.55, 0.3, 3.55), (1.1, 1.0, 0.15), STONE_L, 0)
    anchor(SMOKE_DARK, (1.55, 0.3, 3.7), 1.5)
    for sx in (0.95, 2.15):
        beam((sx, 1.6, 0.14), (sx, 1.6, 1.85), 0.12, TIMBER, 4)
    box((1.55, 1.1, 1.95), (1.6, 1.3, 0.08), SHINGLE, 0, rot=(-0.25, 0, 0))
    box((0.6, 1.2, 0.55), (0.55, 0.4, 0.25), LEATHER, 0, rot=(0, 0.25, 0))       # mantice
    beam((0.6, 1.2, 0.7), (0.35, 1.2, 1.1), 0.05, DWOOD, 4)
    # incudine su ceppo, secchio, rastrelliera d'armi, mucchio di carbone
    cyl((1.0, 2.35, 0.35), 0.34, 0.5, (0.5, 0.33, 0.18), 8)
    box((1.0, 2.35, 0.7), (0.75, 0.3, 0.22), DSTEEL, 0, rough=0.35, metal=0.9)
    cone((1.48, 2.35, 0.72), 0.13, 0.32, DSTEEL, 6, rot=(0, -PI / 2, 0))
    box((1.0, 2.35, 0.86), (0.45, 0.32, 0.12), DSTEEL, 0)
    beam((0.85, 2.35, 0.93), (0.6, 2.2, 0.95), 0.05, WOOD, 4)
    box((0.85, 2.35, 0.96), (0.12, 0.2, 0.12), IRON, 0)
    cyl((2.0, 2.4, 0.3), 0.24, 0.4, WOOD, 8); cyl((2.0, 2.4, 0.48), 0.21, 0.03, WATER, 8)
    for k in range(5):
        beam((-2.5 + k * 0.28, 1.95, 0.14), (-2.45 + k * 0.28, 2.05, 1.5), 0.05, WOOD, 4)
        cone((-2.45 + k * 0.28, 2.05, 1.62), 0.06, 0.25, STEEL, 4)
    box((-1.95, 2.0, 0.7), (1.6, 0.08, 0.08), DWOOD, 0)
    cone((-2.4, -2.5, 0.35), 0.6, 0.5, DARK, 7)
    crate(0.4, -2.55, 0.12, 0.9); barrel(-0.3, 2.5, 0.12, 0.9)
    shield_on(hs, "l", 0.9, hs.z0 + 1.2, 0.3)


def b_caserma():
    plinth(0, 0, 6.4, 5.6, 0.18, DSTONE)
    paving(0, 1.75, 6.0, 1.7, 0.2, COBBLE)
    # camerata a L: corpo lungo con piano a graticcio
    hs = H(0, -0.6, 0.2, 5.2, 2.6, 1.2)
    box((hs.x, hs.y, hs.z0 + hs.h / 2), (hs.w, hs.l, hs.h), STONE, 0)
    quoins(hs, STONE_L)
    up = H(0, -0.6, hs.z0 + hs.h, 5.3, 2.7, 1.05)
    box((up.x, up.y, up.z0 + up.h / 2), (up.w, up.l, up.h), PLASTER, 0)
    timber_frame(up, TIMBER, "fblr", True, 1.33)
    roof((up.x, up.y, up.z0 + up.h), up.w, up.l, 1.3, (SHINGLE, SHINGLE_D), 0.32, 6, BLUE_D, "x", TIMBER)
    door(hs, "f", 0, 0.9, 1.0, DWOOD, STONE_L)
    for u in (-1.9, -1.0, 1.0, 1.9):
        arch_window(hs, "f", u, hs.z0 + 0.62, 0.26, 0.48)
    for u in (-2.0, -1.0, 0, 1.0, 2.0):
        window(up, "f", u, up.z0 + 0.55, 0.34, 0.45, lit=(u == 0))
        window(up, "b", u, up.z0 + 0.55, 0.34, 0.45)
    for s in "lr":
        window(up, s, 0, up.z0 + 0.55, 0.34, 0.45)
    shield_on(up, "f", -0.5, up.z0 + 0.55, 0.22)
    shield_on(up, "f", 0.5, up.z0 + 0.55, 0.22, (0.82, 0.22, 0.18))
    chimney(-1.6, -1.2, up.z0 + 0.8, 1.2, STONE)
    chimney(1.6, -1.2, up.z0 + 0.8, 1.2, STONE)
    # torretta di guardia sull'angolo
    cyl((-2.55, 0.85, 1.6), 0.55, 3.0, STONE_L, 8, smooth=False)
    cyl((-2.55, 0.85, 3.15), 0.68, 0.14, DSTONE, 8, smooth=False)
    round_merlons(-2.55, 0.85, 0.6, 3.2, 6, DSTONE, 0.3)
    pole(-2.55, 0.85, 3.2, 1.6)
    # cortile d'addestramento: manichini, rastrelliera di lance, bersaglio di paglia
    for x in (0.4, 1.4):
        beam((x, 2.0, 0.2), (x, 2.0, 1.25), 0.1, DWOOD, 4)
        beam((x - 0.4, 2.0, 1.0), (x + 0.4, 2.0, 1.0), 0.08, DWOOD, 4)
        box((x, 2.0, 0.95), (0.42, 0.28, 0.6), SACK, 0)
        sphere((x, 2.0, 1.4), 0.17, SACK)
    for i in range(5):
        beam((2.1 + i * 0.22, 2.45, 0.2), (2.15 + i * 0.22, 2.35, 2.0), 0.06, WOOD, 4)
        cone((2.15 + i * 0.22, 2.35, 2.12), 0.07, 0.26, STEEL, 4)
    box((2.55, 2.4, 0.75), (1.3, 0.08, 0.08), DWOOD, 0)
    cyl((-1.2, 2.3, 0.75), 0.5, 0.25, HAY, 8, rot=(PI / 2, 0, 0))
    cyl((-1.2, 2.44, 0.75), 0.3, 0.02, (0.82, 0.22, 0.18), 8, rot=(PI / 2, 0, 0))
    cyl((-1.2, 2.45, 0.75), 0.12, 0.02, WHT_F, 6, rot=(PI / 2, 0, 0))
    torch(-0.62, hs.y + hs.l / 2 + 0.12, 1.25); torch(0.62, hs.y + hs.l / 2 + 0.12, 1.25)
    barrel(2.85, -2.5, 0.2, 0.9); crate(2.4, -2.55, 0.2, 0.8, 0.3)


def b_granaio():
    ground(6.0, 6.0, (0.42, 0.32, 0.2))
    # grande fienile in legno rosso, tetto a due falde con abbaino del montacarichi
    hs = H(-0.5, 0, 0.12, 3.6, 4.4, 2.3)
    box((hs.x, hs.y, hs.z0 + hs.h / 2), (hs.w, hs.l, hs.h), (0.62, 0.3, 0.2), 0)
    for s in "fblr":
        L = face_len(hs, s)
        n = int(L / 0.32)
        for i in range(n):
            face(hs, s, -L / 2 + (i + 0.5) * L / n, hs.z0 + hs.h / 2, 0.05, hs.h, 0.03, (0.52, 0.24, 0.16))
    box((hs.x, hs.y, hs.z0 + 0.25), (hs.w + 0.08, hs.l + 0.08, 0.5), STONE, 0)
    for s in "fblr":
        for z in (hs.z0 + 0.55, hs.z0 + hs.h - 0.05):
            face(hs, s, 0, z, face_len(hs, s) + 0.1, 0.12, 0.08, WHT_F)
        L = face_len(hs, s)
        for u in (-L / 2, L / 2):
            face(hs, s, u, hs.z0 + hs.h / 2, 0.12, hs.h, 0.08, WHT_F)
    roof((hs.x, hs.y, hs.z0 + hs.h), hs.w, hs.l, 1.8, (TILE, TILE_D), 0.32, 7, TIMBER)
    # portone a X bianche, sportello del fienile con trave e carrucola
    door(hs, "f", 0, 1.5, 1.6, (0.55, 0.26, 0.17), WHT_F, False)
    face(hs, "f", 0, hs.z0 + 0.8, 1.7, 0.1, 0.1, WHT_F, 0.04, )
    for sgn in (1, -1):
        box((hs.x, hs.y + hs.l / 2 + 0.11, hs.z0 + 0.8), (1.9, 0.04, 0.1), WHT_F, 0, rot=(0, sgn * 0.75, 0))
    face(hs, "f", 0, hs.z0 + hs.h + 0.6, 0.7, 0.7, 0.05, DARK)
    face(hs, "f", 0, hs.z0 + hs.h + 1.25, 0.14, 0.14, 0.9, TIMBER)
    cyl((hs.x, hs.y + hs.l / 2 + 0.85, hs.z0 + hs.h + 1.1), 0.1, 0.1, IRON, 6, rot=(0, PI / 2, 0))
    beam((hs.x, hs.y + hs.l / 2 + 0.85, hs.z0 + hs.h + 1.05), (hs.x, hs.y + hs.l / 2 + 0.85, hs.z0 + 1.2), 0.025, (0.8, 0.72, 0.52), 4)
    box((hs.x, hs.y + hs.l / 2 + 0.85, hs.z0 + 1.05), (0.3, 0.3, 0.3), SACK, 0)
    # mulino a vento accanto (le pale girano nel gioco)
    mx, my = 2.25, -1.4
    cyl((mx, my, 1.4), 0.75, 2.8, PLASTER, 8, r2=0.55, smooth=False)
    cyl((mx, my, 0.25), 0.8, 0.3, STONE, 8, smooth=False)
    cone((mx, my, 3.15), 0.7, 0.75, SHINGLE, 8)
    box((mx, my + 0.62, 0.55), (0.4, 0.08, 0.75), DWOOD, 0)
    box((mx, my + 0.6, 1.8), (0.25, 0.08, 0.3), GLASS, 0)
    box((mx + 0.6, my, 1.5), (0.08, 0.25, 0.3), GLASS, 0)
    # le pale guardano di lato (+X), così girando non entrano nel tetto del fienile
    cyl((mx + 0.6, my, 2.6), 0.08, 0.5, DWOOD, 6, rot=(0, PI / 2, 0))
    anchor(SAILS, (mx + 0.88, my, 2.6), 1.0)
    # sacchi, covoni, botti
    for k, (x, y) in enumerate([(1.6, 1.5), (2.0, 1.75), (1.85, 1.25), (2.4, 1.45)]):
        sack(x, y, 0.12, 1.1)
    sack(1.9, 1.5, 0.52, 1.0)
    for (x, y) in [(-2.75, 2.5), (-2.75, 1.9)]:
        cyl((x, y, 0.5), 0.3, 0.8, THATCH, 8, r2=0.24, rough=1)
    cart(1.95, 2.55, 1.57, "sacks")
    barrel(-2.75, -2.5, 0.12)


def b_tiro_con_arco():
    ground(6.4, 6.0, (0.36, 0.44, 0.24))
    # sentiero di terra battuta fino ai bersagli
    box((0.9, 1.2, 0.13), (1.4, 3.8, 0.04), DIRT, 0, rot=(0, 0, -0.25))
    # loggia di legno con tetto di scandole
    hs = H(-1.3, -1.3, 0.12, 3.2, 2.2, 1.45)
    box((hs.x, hs.y - 0.45, hs.z0 + hs.h / 2), (hs.w, hs.l - 0.9, hs.h), WOOD, 0)
    for k in range(9):
        face(H(hs.x, hs.y - 0.45, hs.z0, hs.w, hs.l - 0.9, hs.h), "f", -1.5 + k * 0.38, hs.z0 + hs.h / 2, 0.05, hs.h, 0.04, DWOOD)
    for sx in (-1, 0, 1):
        box((hs.x + sx * 1.5, hs.y + 1.0, hs.z0 + hs.h / 2), (0.16, 0.16, hs.h), TIMBER, 0)
    box((hs.x, hs.y + 1.0, hs.z0 + hs.h - 0.08), (hs.w, 0.14, 0.16), TIMBER, 0)
    box((hs.x, hs.y + 1.0, hs.z0 + 0.45), (hs.w, 0.1, 0.08), TIMBER, 0)   # parapetto
    roof((hs.x, hs.y, hs.z0 + hs.h), hs.w, hs.l, 1.1, ((0.3, 0.42, 0.24), (0.24, 0.34, 0.2)), 0.3, 5, TIMBER, "x")
    # archi appesi e faretre nella loggia
    for k in range(3):
        u = -0.9 + k * 0.9
        beam((hs.x + u, hs.y - 0.18, hs.z0 + 0.4), (hs.x + u + 0.15, hs.y - 0.18, hs.z0 + 1.0), 0.04, WOOD, 4)
        beam((hs.x + u + 0.15, hs.y - 0.18, hs.z0 + 1.0), (hs.x + u, hs.y - 0.18, hs.z0 + 1.35), 0.04, WOOD, 4)
        beam((hs.x + u, hs.y - 0.16, hs.z0 + 0.4), (hs.x + u, hs.y - 0.16, hs.z0 + 1.35), 0.015, WHT_F, 3)
    for x in (-2.5, -2.2):
        cyl((x, hs.y + 0.7, 0.45), 0.13, 0.7, LEATHER, 6)
        for j in range(3):
            beam((x - 0.04 + j * 0.04, hs.y + 0.7, 0.8), (x - 0.04 + j * 0.04, hs.y + 0.7, 1.0), 0.02, WHT_F, 3)
    wall_banner(H(hs.x, hs.y - 0.45, hs.z0, hs.w, hs.l - 0.9, hs.h), "f", 1.1, hs.z0 + 0.95, 0.7, 0.36)
    pole(hs.x - 1.5, hs.y + 1.0, hs.z0 + hs.h, 1.5)
    # tre bersagli su cavalletto, a distanze diverse, con frecce piantate
    for (tx, ty, s) in ((2.0, 2.3, 1.0), (0.6, 2.55, 0.8), (2.55, 0.9, 0.75)):
        for i, (r, c) in enumerate([(1.0, WHT_F), (0.78, DARK), (0.56, BLUE), (0.34, RED_F), (0.14, GOLD)]):
            cyl((tx, ty, 0.12 + 1.6 * s), r * s, (0.1 + i * 0.03) * s, c, 8, rot=(PI / 2 - 0.15, 0, 0))
        beam((tx - 0.6 * s, ty - 0.1, 0.12), (tx, ty + 0.05, 1.0 * s), 0.1 * s, DWOOD, 4)
        beam((tx + 0.6 * s, ty - 0.1, 0.12), (tx, ty + 0.05, 1.0 * s), 0.1 * s, DWOOD, 4)
        beam((tx, ty + 0.4, 0.12), (tx, ty + 0.05, 1.2 * s), 0.08 * s, DWOOD, 4)
        for (ax, az) in ((0.1, 0.15), (-0.3, -0.1), (0.25, -0.3)):
            beam((tx + ax * s, ty - 0.1, 0.12 + (1.6 + az) * s), (tx + ax * s - 0.05, ty - 0.75, 0.12 + (1.65 + az) * s), 0.03, WOOD, 3)
            cone((tx + ax * s - 0.05, ty - 0.8, 0.12 + (1.65 + az) * s), 0.06, 0.12, WHT_F, 3, rot=(PI / 2, 0, 0))
    # palo di tiro, balle di paglia d'appoggio, steccato
    haybale(-0.2, 1.8, 0.12); haybale(-0.2, 1.8, 0.56, 0.9, 0.1)
    haybale(-2.4, 1.5, 0.12, 1.0, 0.5)
    fence([(-3.1, 0.3), (-3.1, 2.9), (3.1, 2.9)], 0.5)
    barrel(-2.0, 2.5, 0.12, 0.9)
    bush(2.8, -2.6, 0.9); bush(0.9, -2.6, 0.8, flowers=YEL_F)


def b_scuderia():
    ground(6.4, 6.0, (0.42, 0.35, 0.21))
    paving(0, -0.8, 5.6, 3.8, 0.12, (0.5, 0.42, 0.3), density=0.6)
    # stalla lunga a graticcio, tetto di paglia, box con mezze porte
    hs = H(0, -1.0, 0.12, 5.2, 2.8, 1.6)
    box((hs.x, hs.y, hs.z0 + hs.h / 2), (hs.w, hs.l, hs.h), PLASTER, 0)
    box((hs.x, hs.y, hs.z0 + 0.3), (hs.w + 0.06, hs.l + 0.06, 0.6), STONE, 0)
    timber_frame(hs, TIMBER, "fblr", True, 1.3)
    roof((hs.x, hs.y, hs.z0 + hs.h), hs.w, hs.l, 1.4, (THATCH, THATCH_D), 0.38, 6, THATCH_D, "x")
    for k, u in enumerate((-1.9, -0.65, 0.65, 1.9)):
        face(hs, "f", u, hs.z0 + 0.62, 0.8, 1.1, 0.04, DARK)
        face(hs, "f", u, hs.z0 + 0.35, 0.8, 0.55, 0.07, DWOOD)
        face(hs, "f", u, hs.z0 + 0.35, 0.82, 0.06, 0.09, TIMBER)
        # testa di cavallo che si affaccia dal box
        if k in (0, 2, 3):
            coat = [(0.55, 0.36, 0.22), (0.25, 0.18, 0.12), None, (0.82, 0.76, 0.66)][k] or (0.55, 0.36, 0.22)
            hx, hy = hs.x + u, hs.y + hs.l / 2 + 0.25
            beam((hx, hy - 0.2, hs.z0 + 0.7), (hx, hy + 0.05, hs.z0 + 1.05), 0.26, coat, 6)
            box((hx, hy + 0.2, hs.z0 + 1.0), (0.2, 0.45, 0.22), coat, 0, rot=(0.4, 0, 0))
            box((hx, hy - 0.1, hs.z0 + 1.18), (0.06, 0.3, 0.12), shade(coat, 0.5), 0)
            for sx in (-0.07, 0.07):
                cone((hx + sx, hy - 0.05, hs.z0 + 1.2), 0.04, 0.12, coat, 3)
    face(hs, "f", 0, hs.z0 + hs.h + 0.45, 0.6, 0.6, 0.05, DARK)        # sportello del fienile
    face(hs, "f", 0, hs.z0 + hs.h + 0.45, 0.66, 0.06, 0.07, TIMBER)
    shield_on(hs, "b", 0, hs.z0 + 1.0, 0.3)
    wall_banner(hs, "r", 0, hs.z0 + 0.95, 0.9, 0.45)
    # recinto con cavallo al pascolo, abbeveratoio, fieno, selle
    fence([(-3.0, 0.9), (-3.0, 2.9), (3.0, 2.9), (3.0, 0.9)], 0.75)
    with Rec() as r:
        coat = (0.58, 0.4, 0.26)
        box((0, 0, 0.75), (0.45, 1.3, 0.48), coat, 0)
        for sx in (-0.14, 0.14):
            for sy in (-0.48, 0.48):
                box((sx, sy, 0.3), (0.12, 0.12, 0.6), shade(coat, 0.8), 0)
        beam((0, 0.6, 0.9), (0, 0.95, 1.3), 0.24, coat, 6)
        box((0, 1.1, 1.22), (0.2, 0.45, 0.22), coat, 0, rot=(0.6, 0, 0))
        box((0, 0.8, 1.25), (0.06, 0.4, 0.12), DWOOD, 0, rot=(-0.8, 0, 0))
        beam((0, -0.65, 0.95), (0, -0.85, 0.4), 0.1, DWOOD, 4)
        box((0, 0.0, 1.02), (0.5, 0.45, 0.06), BLUE, 0)        # gualdrappa
    group(r.get(), (-1.2, 1.9, 0.12), (0, 0, 1.2))
    trough(1.0, 2.5, 0.0)
    haybale(2.3, 1.5, 0.12, 1.0, 0.4); haybale(2.4, 2.2, 0.12, 1.0, -0.2); haybale(2.35, 1.85, 0.56, 0.9, 0.1)
    box((2.7, -2.6, 0.5), (0.5, 0.25, 0.25), LEATHER, 0)        # sella sul cavalletto
    beam((2.5, -2.6, 0.12), (2.5, -2.6, 0.4), 0.06, DWOOD, 4); beam((2.9, -2.6, 0.12), (2.9, -2.6, 0.4), 0.06, DWOOD, 4)
    barrel(-2.75, -2.65, 0.12, 0.9)
    torch(hs.x - 2.6, hs.y + hs.l / 2 + 0.1, 1.35)


def b_laboratorio():
    ground(6.4, 6.0, (0.4, 0.34, 0.24))
    paving(-0.6, 1.3, 5.0, 2.4, 0.12, (0.5, 0.44, 0.34), density=0.6)
    # officina in pietra e legno con grande portone
    hs = H(-0.6, -1.0, 0.12, 4.4, 2.8, 1.9)
    box((hs.x, hs.y, hs.z0 + hs.h / 2), (hs.w, hs.l, hs.h), WOOD, 0)
    box((hs.x, hs.y, hs.z0 + 0.35), (hs.w + 0.06, hs.l + 0.06, 0.7), STONE, 0)
    for s in "fblr":
        L = face_len(hs, s)
        n = int(L / 0.36)
        for i in range(n):
            face(hs, s, -L / 2 + (i + 0.5) * L / n, hs.z0 + 1.3, 0.04, 1.2, 0.03, DWOOD)
    quoins(H(hs.x, hs.y, hs.z0, hs.w, hs.l, 0.7), STONE_L, 2)
    for u in (-hs.w / 2, hs.w / 2):
        face(hs, "f", u, hs.z0 + hs.h / 2, 0.18, hs.h, 0.1, TIMBER)
    roof((hs.x, hs.y, hs.z0 + hs.h), hs.w, hs.l, 1.3, (SHINGLE, SHINGLE_D), 0.3, 6, TIMBER, "x")
    face(hs, "f", 0, hs.z0 + 0.8, 1.9, 1.6, 0.04, DARK)
    face(hs, "f", -0.75, hs.z0 + 0.8, 0.3, 1.6, 0.07, DWOOD, 0.02)
    face(hs, "f", 0.75, hs.z0 + 0.8, 0.3, 1.6, 0.07, DWOOD, 0.02)
    face(hs, "f", 0, hs.z0 + 1.68, 2.1, 0.16, 0.12, TIMBER)
    for u in (-1.6, 1.6):
        window(hs, "f", u, hs.z0 + 1.2, 0.36, 0.45, lit=(u > 0))
    chimney(hs.x - 1.5, hs.y - 0.6, hs.z0 + 1.6, 1.4, STONE, dark=True)
    # gru di legno con argano e carico appeso
    beam((-2.85, 0.6, 0.12), (-2.85, 0.6, 3.0), 0.16, TIMBER, 4)
    beam((-2.85, 0.6, 2.9), (-1.6, 1.3, 2.9), 0.12, TIMBER, 4)
    beam((-2.85, 0.6, 2.2), (-2.1, 1.02, 2.88), 0.08, TIMBER, 4)
    beam((-1.6, 1.3, 2.88), (-1.6, 1.3, 1.25), 0.025, (0.8, 0.72, 0.52), 4)
    box((-1.6, 1.3, 1.05), (0.45, 0.45, 0.4), DSTONE, 0)
    cyl((-2.85, 0.95, 0.6), 0.25, 0.5, WOOD, 6, rot=(0, PI / 2, 0))
    # ruota in costruzione, ingranaggio, trave d'ariete e catapulta in miniatura sul cortile
    with Rec() as r:
        cyl((0, 0, 0), 0.75, 0.16, DSTEEL, 8, rot=(PI / 2, 0, 0), rough=0.35, metal=0.9)
        for i in range(8):
            a = i * PI / 4
            box((math.cos(a) * 0.82, 0, math.sin(a) * 0.82), (0.24, 0.16, 0.24), DSTEEL, 0, rot=(0, -a, 0))
        cyl((0, 0.05, 0), 0.2, 0.24, DARK, 6, rot=(PI / 2, 0, 0))
    group(r.get(), (2.55, 2.4, 0.95), (0, 0, -0.3), 1.0)
    beam((2.2, 2.45, 0.12), (2.5, 2.4, 0.9), 0.08, DWOOD, 4); beam((2.9, 2.35, 0.12), (2.6, 2.4, 0.9), 0.08, DWOOD, 4)
    cyl((1.0, 1.3, 0.35), 0.22, 2.6, WOOD, 8, rot=(PI / 2, 0, 0.1))
    cone((1.13, 2.65, 0.35), 0.28, 0.45, IRON, 6, rot=(-PI / 2, 0, 0.1))
    for sy in (0.4, 2.0):
        beam((0.8, sy, 0.12), (1.0, sy, 0.5), 0.08, DWOOD, 4); beam((1.25, sy, 0.12), (1.05, sy, 0.5), 0.08, DWOOD, 4)
    with Rec() as r:
        box((0, 0, 0.3), (0.9, 1.5, 0.15), WOOD, 0)
        for sx in (-0.45, 0.45):
            for sy in (-0.5, 0.5):
                cyl((sx, sy, 0.22), 0.2, 0.06, DWOOD, 8, rot=(0, PI / 2, 0))
        beam((-0.3, -0.1, 0.35), (-0.3, 0.2, 1.1), 0.08, DWOOD, 4); beam((0.3, -0.1, 0.35), (0.3, 0.2, 1.1), 0.08, DWOOD, 4)
        beam((0, 0.6, 0.45), (0, -0.7, 1.5), 0.08, WOOD, 4)
        cyl((0, -0.72, 1.52), 0.16, 0.1, DWOOD, 6)
        box((0, 0.7, 0.55), (0.35, 0.35, 0.3), DSTONE, 0)
    group(r.get(), (-0.3, 1.6, 0.12), (0, 0, 0.5))
    # assi, botti di pece, palle di pietra
    for k in range(3):
        box((2.5, -0.4, 0.17 + k * 0.08), (0.9, 2.0, 0.07), (0.72, 0.54, 0.34) if k % 2 else (0.64, 0.46, 0.28), 0)
    barrel(2.7, -1.9, 0.12); barrel(2.25, -2.2, 0.12, 0.9); barrel(2.65, -2.55, 0.12, 0.85, True)
    for (x, y) in [(-2.4, 2.5), (-2.15, 2.65), (-2.3, 2.3)]:
        sphere((x, y, 0.32), 0.2, DSTONE)
    sphere((-2.28, 2.48, 0.62), 0.2, DSTONE)
    torch(hs.x - 1.15, hs.y + hs.l / 2 + 0.12, 1.55); torch(hs.x + 1.15, hs.y + hs.l / 2 + 0.12, 1.55)


def b_universita():
    plinth(0, 0, 6.6, 5.4, 0.3, DSTONE)
    paving(0, 2.2, 6.2, 1.1, 0.33, STONE_L, density=1.0)
    # scalinata
    for k in range(3):
        box((0, 2.3 + k * 0.17, 0.1 + (2 - k) * 0.1), (3.2 + 0.3 * (2 - k), 0.22, 0.2 + (2 - k) * 0.2), STONE_L, 0)
    # corpo principale in pietra chiara con lesene, cornicione e attico
    hs = H(0, -0.15, 0.33, 5.0, 3.5, 2.4)
    box((hs.x, hs.y, hs.z0 + hs.h / 2), (hs.w, hs.l, hs.h), PLASTER, 0)
    box((hs.x, hs.y, hs.z0 + 0.25), (hs.w + 0.08, hs.l + 0.08, 0.5), STONE_L, 0)
    for s in "fblr":
        L = face_len(hs, s)
        n = 5 if s in "fb" else 4
        for i in range(n + 1):
            face(hs, s, -L / 2 + i * L / n, hs.z0 + hs.h / 2, 0.2, hs.h, 0.06, WHT_F)
        for i in range(n):
            u = -L / 2 + (i + 0.5) * L / n
            arch_window(hs, s, u, hs.z0 + 1.05, 0.28, 0.6, WHT_F)
            window(hs, s, u, hs.z0 + 1.95, 0.26, 0.32, lit=(s == "f" and i % 2 == 1), shutters=False, frame=WHT_F)
    box((hs.x, hs.y, hs.z0 + hs.h + 0.08), (hs.w + 0.3, hs.l + 0.3, 0.16), WHT_F, 0)
    box((hs.x, hs.y, hs.z0 + hs.h + 0.3), (hs.w + 0.1, hs.l + 0.1, 0.3), STONE_L, 0)
    roof((hs.x, hs.y, hs.z0 + hs.h + 0.45), hs.w, hs.l, 0.9, (SLATE, SLATE_D), 0.18, 5, WHT_F, "x")
    # pronao con colonne, timpano e stemma
    for i in range(6):
        x = -1.9 + i * 0.76
        cyl((x, 2.05, 0.33 + 1.2), 0.17, 2.4, WHT_F, 8)
        box((x, 2.05, 0.36), (0.42, 0.42, 0.1), STONE_L, 0)
        box((x, 2.05, 2.7), (0.42, 0.42, 0.12), STONE_L, 0)
    box((0, 1.95, 2.85), (4.4, 0.7, 0.2), WHT_F, 0)
    with Rec() as r:
        prism_gable((0, 0, 0), 0.7, 4.5, 0.75, WHT_F, over=0.05)
    group(r.get(), (0, 1.95, 2.95), (0, 0, PI / 2))
    shield_on(H(0, 1.95, 0, 4.4, 0.85, 3.0), "f", 0, 3.2, 0.22)
    door(hs, "f", 0, 0.8, 1.4, DWOOD, WHT_F, False)
    # cupola dell'osservatorio su tamburo, con costoloni dorati, lanterna e sfera armillare (gira nel gioco)
    zt = hs.z0 + hs.h + 1.2
    cyl((0, -0.5, zt + 0.05), 1.05, 0.9, WHT_F, 8, smooth=False)
    for i in range(8):
        a = (i + 0.5) * PI / 4
        box((math.cos(a) * 1.03, -0.5 + math.sin(a) * 1.03, zt + 0.05), (0.08, 0.3, 0.45), GLASS, 0, rot=(0, 0, a))
    cyl((0, -0.5, zt + 0.55), 1.12, 0.12, STONE_L, 8, smooth=False)
    sphere((0, -0.5, zt + 0.6), 1.02, BLUE_M, (1, 1, 0.85))
    for i in range(8):
        a = i * PI / 4
        beam((math.cos(a) * 1.02, -0.5 + math.sin(a) * 1.02, zt + 0.62), (0, -0.5, zt + 1.47), 0.06, GOLD, 3)
    cyl((0, -0.5, zt + 1.6), 0.22, 0.35, WHT_F, 6)
    cone((0, -0.5, zt + 1.88), 0.28, 0.25, BLUE, 6)
    anchor(ARMILLARY, (0, -0.5, zt + 2.35), 1.0)
    cyl((0, -0.5, zt + 2.06), 0.04, 0.15, GOLD, 6)
    chimney(-2.0, -1.2, hs.z0 + hs.h + 0.45, 0.9, STONE_L, w=0.35)
    # giardino: siepi, statue, fontana, lampioni
    for x in (-2.85, 2.85):
        box((x, 0.4, 0.55), (0.35, 3.2, 0.5), LEAF, 0)
        for y in (-0.8, 0.4, 1.6):
            sphere((x, y, 0.9), 0.22, LEAF_L)
    for x in (-2.4, 2.4):
        box((x, 2.4, 0.55), (0.4, 0.4, 0.45), STONE_L, 0)
        cyl((x, 2.4, 1.05), 0.12, 0.6, WHT_F, 6)
        sphere((x, 2.4, 1.45), 0.13, WHT_F)
    lantern_post(-1.85, 2.55, 1.1); lantern_post(1.85, 2.55, 1.1)
    for (x, y) in [(2.3, -1.6), (-2.4, -2.0)]:
        bush(x, y, 0.8, flowers=(0.62, 0.4, 0.85))


BUILDINGS = {
    "Municipio": b_municipio, "Fattoria": b_fattoria, "Segheria": b_segheria, "Miniera": b_miniera,
    "Torre": b_torre, "Castello": b_castello, "Muro": b_muro, "Fabbro": b_fabbro, "Caserma": b_caserma,
    "Granaio": b_granaio, "TiroConArco": b_tiro_con_arco, "Scuderia": b_scuderia,
    "LaboratorioAssedio": b_laboratorio, "Universita": b_universita,
}
