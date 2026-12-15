"""Icone degli edifici e dei due pulsanti "Costruisci" (menu costruzione del lavoratore).

Ogni edificio ha una sagoma propria e un oggetto grande in primo piano che ne dice la funzione, leggibile anche a 32 pixel:
  economici = basamento d'erba e tetti di paglia o legno; militari = basamento di ciottoli, tetti d'ardesia e stendardi.
Uso: da make_icons.py (BUILDINGS, BUILD_MENU); inquadratura stretta con frame_tight().
"""
import math
import bpy
from mathutils import Vector
from lib import *  # noqa
import lib

PI = math.pi
TEAM = BLUE
CROSS = (0.82, 0.22, 0.18)

GRASS = (0.30, 0.50, 0.20)
GRASS_D = (0.22, 0.40, 0.16)
EARTH = (0.46, 0.34, 0.20)
COBBLE = (0.40, 0.39, 0.37)
SLATE = (0.20, 0.23, 0.32)
TILE = (0.70, 0.28, 0.18)
SHINGLE = (0.46, 0.31, 0.19)
THATCH_L = (0.86, 0.70, 0.32)
WHEAT = (0.95, 0.78, 0.28)
HAY = (0.88, 0.74, 0.36)
TIMBER = (0.34, 0.21, 0.11)
IRON = (0.36, 0.37, 0.42)


def glow(col, strength=6.0):
    """Materiale luminoso (brace, fuoco)."""
    key = ("glow", tuple(col), strength)
    if key in lib._mats:
        return lib._mats[key]
    m = bpy.data.materials.new("glow%d" % len(lib._mats))
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (col[0], col[1], col[2], 1)
    b.inputs["Emission Color"].default_value = (col[0], col[1], col[2], 1)
    b.inputs["Emission Strength"].default_value = strength
    lib._mats[key] = m
    return m


def glowing(o, col, strength=6.0):
    o.data.materials.clear()
    o.data.materials.append(glow(col, strength))
    return o


# ───────────── Parti comuni ─────────────

def base_eco(w=5.6, l=5.6):
    box((0, 0, 0.12), (w, l, 0.24), EARTH, 0.06, rough=1)
    box((0, 0, 0.26), (w - 0.3, l - 0.3, 0.06), GRASS, 0.02, rough=1)


def base_mil(w=5.6, l=5.6):
    box((0, 0, 0.14), (w, l, 0.28), (0.36, 0.34, 0.32), 0.06, rough=1)
    box((0, 0, 0.3), (w - 0.3, l - 0.3, 0.06), COBBLE, 0.02, rough=1)


Z0 = 0.33  # quota del piano dei basamenti


def house(c, w, l, h, wall, roof, roofh, over=0.3, beams=False):
    box((c[0], c[1], c[2] + h / 2), (w, l, h), wall, 0.04, rough=0.85)
    prism_gable((c[0], c[1], c[2] + h), w, l, roofh, roof, over=over)
    if beams:  # graticcio sul fronte (+Y) e sul fianco (+X)
        for i in range(3):
            x = c[0] - w / 2 + 0.08 + i * (w - 0.16) / 2
            box((x, c[1] + l / 2 + 0.02, c[2] + h / 2), (0.14, 0.06, h), TIMBER, 0)
        box((c[0], c[1] + l / 2 + 0.02, c[2] + h - 0.07), (w, 0.06, 0.14), TIMBER, 0)
        for i in range(3):
            y = c[1] - l / 2 + 0.08 + i * (l - 0.16) / 2
            box((c[0] + w / 2 + 0.02, y, c[2] + h / 2), (0.06, 0.14, h), TIMBER, 0)
        box((c[0] + w / 2 + 0.02, c[1], c[2] + h - 0.07), (0.06, l, 0.14), TIMBER, 0)


def banner(c, h=3.2, col=TEAM, w=0.9, l=1.5):
    """Asta con stendardo appeso (verticale), ben visibile."""
    beam((c[0], c[1], c[2]), (c[0], c[1], c[2] + h), 0.12, TIMBER)
    sphere((c[0], c[1], c[2] + h + 0.08), 0.12, GOLD, rough=0.4, metal=0.5)
    box((c[0] + w / 2 + 0.06, c[1], c[2] + h - 0.12), (w + 0.2, 0.08, 0.08), TIMBER, 0)
    poly([(0, 0), (w, 0), (w, -l), (w / 2, -l + 0.3), (0, -l)], 0.05, col, 0.0, "XZ", (c[0] + 0.1, c[1], c[2] + h - 0.18))
    box((c[0] + 0.1 + w / 2, c[1] + 0.05, c[2] + h - 0.75), (0.16, 0.03, 0.6), GOLD, 0)
    box((c[0] + 0.1 + w / 2, c[1] + 0.05, c[2] + h - 0.62), (0.5, 0.03, 0.14), GOLD, 0)


def flag(c, h, col=TEAM, w=1.3):
    beam((c[0], c[1], c[2]), (c[0], c[1], c[2] + h), 0.1, TIMBER)
    poly([(0, 0), (w, 0.08), (w * 0.82, -0.32 * w), (w, -0.66 * w), (0, -0.58 * w)], 0.05, col, 0.0, "XZ", (c[0], c[1], c[2] + h))


def crenels(c, w, l, z, col=DSTONE, n=5, s=0.3):
    for i in range(n):
        t = -0.5 + (i + 0.5) / n
        for sy in (-1, 1):
            box((c[0] + t * w, c[1] + sy * l / 2, z), (w / n * 0.55, s, 0.42), col, 0.02)
        for sx in (-1, 1):
            box((c[0] + sx * w / 2, c[1] + t * l, z), (s, l / n * 0.55, 0.42), col, 0.02)


def tower_body(c, w, h, col=STONE, cap=DSTONE):
    box((c[0], c[1], c[2] + h / 2), (w, w, h), col, 0.05, rough=0.9)
    box((c[0], c[1], c[2] + h + 0.12), (w * 1.22, w * 1.22, 0.26), cap, 0.03)
    crenels((c[0], c[1]), w * 1.22, w * 1.22, c[2] + h + 0.46, cap, 3)
    box((c[0], c[1] + w / 2 + 0.01, c[2] + h * 0.25), (w * 0.3, 0.06, h * 0.32), DARK, 0.0)
    box((c[0], c[1] + w / 2 + 0.01, c[2] + h * 0.72), (w * 0.12, 0.06, h * 0.18), DARK, 0.0)
    box((c[0] + w / 2 + 0.01, c[1], c[2] + h * 0.72), (0.06, w * 0.12, h * 0.18), DARK, 0.0)


def door(x, y, z, w, h, col=DWOOD):
    box((x, y, z + h / 2), (w, 0.1, h), col, 0.02)
    cyl((x, y, z + h), w / 2, 0.1, col, 16, rot=(PI / 2, 0, 0))


def kite_shield(c, s, col=TEAM, rot=(0, 0, 0), emblem=GOLD):
    with Rec() as r:
        pts = [(-0.62 * s, 0.95 * s), (0.62 * s, 0.95 * s), (0.62 * s, 0.25 * s), (0, -0.98 * s), (-0.62 * s, 0.25 * s)]
        poly(pts, 0.16 * s, STEEL, 0.02, "XZ", (0, 0, 0), 0.35, 0.8)
        inner = [(-0.5 * s, 0.82 * s), (0.5 * s, 0.82 * s), (0.5 * s, 0.28 * s), (0, -0.78 * s), (-0.5 * s, 0.28 * s)]
        poly(inner, 0.18 * s, col, 0.015, "XZ", (0, 0.04 * s, 0), 0.5)
        if emblem:
            box((0, 0.15 * s, 0.32 * s), (0.13 * s, 0.1 * s, 0.95 * s), emblem, 0.01)
            box((0, 0.15 * s, 0.5 * s), (0.66 * s, 0.1 * s, 0.13 * s), emblem, 0.01)
    group(r.get(), c, rot)


def sword(c, s=1.0, rot=(0, 0, 0)):
    with Rec() as r:
        poly([(-0.1 * s, 0), (0.1 * s, 0), (0.1 * s, 1.5 * s), (0, 1.78 * s), (-0.1 * s, 1.5 * s)], 0.06 * s, STEEL, 0.01, "XZ", (0, 0, 0), 0.25, 0.9)
        box((0, 0, -0.04 * s), (0.66 * s, 0.14 * s, 0.12 * s), GOLD, 0.02, rough=0.4, metal=0.5)
        cyl((0, 0, -0.32 * s), 0.06 * s, 0.55 * s, LEATHER, 10)
        sphere((0, 0, -0.62 * s), 0.11 * s, GOLD, rough=0.4, metal=0.5)
    group(r.get(), c, rot)


def hammer(c, s=1.0, rot=(0, 0, 0)):
    with Rec() as r:
        cyl((0, 0, 0), 0.09 * s, 1.9 * s, WOOD, 10)
        box((0, 0, 0.95 * s), (0.75 * s, 0.34 * s, 0.34 * s), IRON, 0.03, rough=0.35, metal=0.85)
        box((-0.45 * s, 0, 0.95 * s), (0.18 * s, 0.4 * s, 0.4 * s), IRON, 0.02, rough=0.35, metal=0.85)
    group(r.get(), c, rot)


def horse(col=(0.52, 0.32, 0.18), mane=(0.16, 0.1, 0.06)):
    """Cavallo di profilo (guarda +Y): zampe sottili e lunghe, collo alto, testa inclinata in basso."""
    with Rec() as r:
        sphere((0, 0, 1.4), 0.6, col, (0.66, 1.55, 0.62), 0.7)
        for sx in (-0.17, 0.17):
            for sy in (-0.72, 0.7):
                cyl((sx, sy, 0.62), 0.085, 1.15, col, 10, r2=0.06)
                cyl((sx, sy, 0.05), 0.1, 0.12, DARK, 10)
        beam((0, 0.66, 1.5), (0, 1.12, 2.42), 0.36, col)
        sphere((0, 1.14, 2.44), 0.2, col)
        beam((0, 1.16, 2.5), (0, 1.78, 2.06), 0.24, col)
        sphere((0, 1.8, 2.05), 0.14, (0.3, 0.2, 0.12))
        for sx in (-0.08, 0.08):
            cone((sx, 1.06, 2.7), 0.06, 0.22, col, 8)
        beam((0, 0.55, 1.78), (0, 1.02, 2.62), 0.1, mane)
        beam((0, -0.9, 1.6), (0, -1.2, 0.85), 0.16, mane)
        box((0, -0.05, 1.68), (0.9, 0.75, 0.32), TEAM, 0.06)  # gualdrappa
        box((0, -0.05, 1.86), (0.42, 0.5, 0.1), LEATHER, 0.03)  # sella
    return r.get()


def horse_head(col=(0.80, 0.78, 0.74), mane=(0.22, 0.2, 0.2)):
    """Testa e collo di cavallo di profilo (guarda +Y), come quella che sporge dalla mezza porta di una stalla."""
    with Rec() as r:
        beam((0, -0.1, 0.0), (0, 0.3, 1.15), 0.66, col)
        beam((0, 0.28, 1.1), (0, 0.48, 1.55), 0.52, col)
        sphere((0, 0.52, 1.5), 0.34, col, (0.9, 1.1, 1.0))
        sphere((0, 0.78, 1.3), 0.3, col, (0.85, 1.0, 1.05))
        beam((0, 0.6, 1.55), (0, 1.36, 1.02), 0.34, col)
        sphere((0, 1.38, 0.98), 0.22, col, (0.95, 1.15, 0.9))
        sphere((0, 1.5, 0.9), 0.15, (0.35, 0.32, 0.32), (1.2, 1, 0.8))
        for sx in (-0.13, 0.13):
            cone((sx, 0.42, 1.95), 0.08, 0.34, col, 8, rot=(-0.25, 0, 0))
            sphere((sx * 1.45, 0.78, 1.5), 0.065, DARK)
        for k in range(6):
            t = k / 5
            box((0, -0.28 + 0.62 * t, 0.15 + 1.6 * t), (0.14, 0.3, 0.34), mane, 0.03, rot=(-0.4, 0, 0))
        # briglia del colore di squadra
        beam((0, 1.05, 1.42), (0, 1.25, 0.82), 0.04, TEAM) if False else None
        cyl((0, 1.18, 1.12), 0.26, 0.09, TEAM, 16, rot=(0.95, 0, 0))
        cyl((0, 0.62, 1.48), 0.36, 0.08, TEAM, 16, rot=(-0.3, 0, 0))
    return r.get()


def log(c, r, l, rot):
    cyl(c, r, l, (0.55, 0.37, 0.2), 14, rot=rot, rough=0.9)
    # tagli chiari alle estremità (anelli del legno)
    d = Vector((0, 0, 1)); d.rotate(Euler(rot))
    for s in (-1, 1):
        p = Vector(c) + d * (l / 2 + 0.005) * s
        cyl(tuple(p), r * 0.86, 0.02, (0.86, 0.68, 0.42), 14, rot=rot, rough=0.9)


def saw_blade(c, rad, rot=(PI / 2, 0, 0)):
    with Rec() as r:
        cyl((0, 0, 0), rad, 0.08, STEEL, 40, rough=0.25, metal=0.95)
        n = 18
        for i in range(n):
            a = 2 * PI * i / n
            poly([(0, 0), (0.28 * rad, 0), (0, 0.24 * rad)], 0.08, STEEL, 0.0, "XY",
                 (math.cos(a) * rad * 0.96, math.sin(a) * rad * 0.96, -0.04), 0.25, 0.95)
            bpy.context.active_object.rotation_euler = (0, 0, a + PI / 2)
        cyl((0, 0, 0.02), rad * 0.22, 0.14, DSTEEL, 16)
    group(r.get(), c, rot)


# ───────────── Edifici economici ─────────────

def b_municipio():
    box((0, 0, 0.2), (7.0, 6.2, 0.4), DSTONE, 0.05)
    box((0, 0, 0.44), (6.6, 5.8, 0.1), COBBLE, 0.02, rough=1)
    house((0.2, 0.2, 0.48), 5.2, 3.6, 2.4, PLASTER, TILE, 1.5, 0.35, beams=True)
    # torre campanaria con guglia del colore di squadra
    tower_body((-1.6, -1.0, 0.48), 1.8, 5.0, STONE)
    box((-1.6, -1.0 + 0.91, 4.1), (0.6, 0.06, 0.8), DARK, 0)
    cone((-1.6, -1.0, 7.35), 1.25, 2.1, TEAM, 4, rot=(0, 0, PI / 4))
    flag((-1.6, -1.0, 8.4), 1.3, TEAM, 1.5)
    door(0.9, 2.04, 0.48, 1.2, 1.4)
    for sx in (-0.6, 2.2):
        box((sx, 2.03, 1.9), (0.6, 0.06, 0.7), (0.98, 0.82, 0.42), 0.0)
    kite_shield((0.9, 2.15, 3.15), 0.42, TEAM)


def b_fattoria():
    base_eco()
    # campo di grano a solchi, con spighe alte
    for i in range(5):
        x = -2.5 + i * 1.0
        box((x, 0.6, 0.38), (0.75, 4.6, 0.12), EARTH, 0.02, rough=1)
        box((x, 0.6, 0.72), (0.62, 4.4, 0.55), WHEAT, 0.12, rough=0.9)
        for k in range(6):
            sphere((x + 0.15 * ((k % 2) * 2 - 1), -1.4 + k * 0.82, 1.05), 0.16, (0.98, 0.84, 0.36), (1, 1, 1.6), 0.9)
    house((1.5, -2.1, Z0), 2.6, 1.8, 1.2, PLASTER, THATCH_L, 1.1, 0.3)
    box((1.5, -1.15, 0.9), (0.55, 0.06, 0.9), DWOOD, 0.02)
    # covone e forcone
    cyl((-1.9, -2.2, 1.0), 0.65, 1.3, HAY, 16, r2=0.25, rough=1)


def b_granaio():
    base_eco()
    # due silos rotondi con tetto conico di paglia: sagoma unica fra gli edifici
    for (x, y, r, h) in ((-1.2, -0.6, 1.45, 3.4), (1.5, -1.2, 1.1, 2.6)):
        cyl((x, y, Z0 + h / 2), r, h, (0.64, 0.42, 0.24), 28, rough=0.9)
        for k in range(3):
            cyl((x, y, Z0 + 0.5 + k * h / 3), r + 0.04, 0.12, TIMBER, 28)
        cone((x, y, Z0 + h + 0.8), r + 0.45, 1.6, THATCH_L, 28, rough=1)
    box((-1.2, 0.87, Z0 + 0.8), (0.8, 0.12, 1.5), DWOOD, 0.02)
    # sacchi di grano e covone in primo piano
    for p in [(0.9, 1.6), (1.6, 1.9), (1.25, 1.1), (1.3, 1.6)]:
        z = Z0 + 0.42 if p != (1.3, 1.6) else Z0 + 1.05
        sphere((p[0], p[1], z), 0.48, (0.86, 0.76, 0.52), (1, 1, 1.15), 0.95)
        cyl((p[0], p[1], z + 0.5), 0.14, 0.22, (0.86, 0.76, 0.52), 10)
    with Rec() as r:
        for k in range(9):
            a = 2 * PI * k / 9
            beam((math.cos(a) * 0.12, math.sin(a) * 0.12, 0), (math.cos(a) * 0.45, math.sin(a) * 0.45, 1.6), 0.08, (0.8, 0.64, 0.24))
            sphere((math.cos(a) * 0.5, math.sin(a) * 0.5, 1.8), 0.14, WHEAT, (1, 1, 2.0))
        cyl((0, 0, 0.75), 0.24, 0.16, TIMBER, 12)
    group(r.get(), (-2.2, 1.9, Z0))


def b_segheria():
    base_eco()
    # tettoia aperta su pali
    for x in (-2.4, 0.4):
        for y in (-2.2, 0.0):
            beam((x, y, Z0), (x, y, 2.3), 0.24, TIMBER)
    prism_gable((-1.0, -1.1, 2.3), 3.4, 2.8, 1.1, SHINGLE, over=0.3)
    box((-1.0, -1.1, Z0 + 0.45), (2.4, 0.9, 0.9), TIMBER, 0.03)
    # banco con grande lama circolare, davanti alla tettoia
    box((-1.1, 1.0, Z0 + 0.5), (2.2, 0.8, 0.14), WOOD, 0.02)
    for sx in (-2.0, -0.2):
        box((sx, 1.0, Z0 + 0.22), (0.16, 0.7, 0.44), TIMBER, 0)
    saw_blade((-1.1, 1.2, Z0 + 1.55), 1.5, (PI / 2, 0, -0.67))
    # catasta di tronchi in primo piano
    for k in range(3):
        for j in range(3 - k):
            log((1.75 + (j - (2 - k) / 2) * 0.96, 1.0, Z0 + 0.47 + k * 0.82), 0.47, 4.0, (PI / 2, 0, 0))



def b_miniera():
    base_eco()
    # montagna rocciosa
    ROCK = (0.40, 0.36, 0.32); ROCK_L = (0.50, 0.46, 0.41)
    sphere((0.0, -1.3, Z0 + 0.6), 2.9, ROCK, (1.0, 0.75, 1.05), 1.0)
    sphere((-1.9, -0.5, Z0 + 0.3), 1.6, ROCK_L, (1, 0.9, 0.9), 1.0)
    sphere((2.0, -0.8, Z0 + 0.2), 1.5, ROCK_L, (1, 0.9, 0.85), 1.0)
    sphere((0.6, -1.8, Z0 + 2.9), 1.3, ROCK_L, (1, 1, 0.9), 1.0)
    for p, r in [((-2.6, 1.0, Z0 + 0.2), 0.45), ((2.6, 0.9, Z0 + 0.15), 0.38), ((1.6, 1.4, Z0 + 0.1), 0.3)]:
        sphere(p, r, ROCK_L, (1, 0.9, 0.7), 1.0)
    for p in [(1.2, 0.2, 2.2), (-1.4, 0.4, 1.4), (2.3, -0.2, 1.2), (-0.6, -0.2, 3.0), (0.8, -0.8, 3.6)]:
        sphere(p, 0.2, GOLD, (1, 1, 0.8), 0.25, 0.9)
    # ingresso puntellato
    box((0.0, 1.3, Z0 + 0.95), (1.7, 0.6, 1.9), DARK, 0.0)
    for sx in (-1.0, 1.0):
        box((sx, 1.62, Z0 + 1.05), (0.3, 0.34, 2.1), TIMBER, 0.03)
    box((0, 1.62, Z0 + 2.2), (2.6, 0.38, 0.32), TIMBER, 0.03)
    # binari e carrello pieno d'oro in primo piano
    for sx in (-0.35, 0.35):
        box((sx + 0.2, 2.4, Z0 + 0.04), (0.08, 1.8, 0.06), IRON, 0)
    with Rec() as r:
        box((0, 0, 0.62), (1.3, 1.5, 0.7), DWOOD, 0.04)
        box((0, 0, 0.62), (1.36, 1.56, 0.12), IRON, 0.02)
        for sx in (-0.7, 0.7):
            for sy in (-0.45, 0.45):
                cyl((sx, sy, 0.24), 0.24, 0.1, IRON, 14, rot=(0, PI / 2, 0))
        for p in [(-0.3, -0.3), (0.25, -0.35), (-0.25, 0.3), (0.3, 0.3), (0, 0)]:
            sphere((p[0], p[1], 1.08 + (0.12 if p == (0, 0) else 0)), 0.34, GOLD, (1, 1, 0.8), 0.25, 0.9)
    group(r.get(), (0.2, 2.5, Z0))
    # piccone appoggiato
    with Rec() as r:
        cyl((0, 0, 0.8), 0.07, 1.6, WOOD, 8)
        box((0, 0, 1.6), (1.3, 0.12, 0.16), IRON, 0.02, rough=0.35, metal=0.85)
        cone((0.7, 0, 1.6), 0.09, 0.3, IRON, 8, rot=(0, PI / 2, 0))
        cone((-0.7, 0, 1.6), 0.09, 0.3, IRON, 8, rot=(0, -PI / 2, 0))
    group(r.get(), (-1.9, 1.9, Z0), (0.25, 0, 0.3))


def b_universita():
    box((0, 0, 0.2), (7.0, 5.8, 0.4), DSTONE, 0.04)
    for k in range(3):
        box((0, 2.5 + k * 0.25, 0.1 + k * 0.1), (3.0, 0.5, 0.2 + k * 0.2), STONE, 0.02)
    box((0, 0, 1.7), (5.4, 3.8, 2.6), PLASTER, 0.04, rough=0.85)
    prism_gable((0, 0, 3.0), 5.6, 3.9, 0.9, (0.26, 0.30, 0.52), over=0.25)
    for i in range(6):
        cyl((-2.25 + i * 0.9, 2.1, 1.7), 0.2, 2.6, WHITE, 16, rough=0.5)
    box((0, 2.1, 3.1), (5.4, 0.55, 0.24), WHITE, 0.03)
    poly([(-2.7, 0), (2.7, 0), (0, 0.95)], 0.3, WHITE, 0.02, "XZ", (0, 2.2, 3.2))
    cyl((0, -0.4, 4.1), 1.15, 0.6, PLASTER, 28)
    sphere((0, -0.4, 4.4), 1.15, (0.30, 0.44, 0.82), (1, 1, 0.9), 0.35, 0.3)
    cyl((0, -0.4, 5.6), 0.06, 0.6, GOLD, 8)
    sphere((0, -0.4, 5.95), 0.16, GOLD, rough=0.3, metal=0.8)
    door(0, 1.93, 0.4, 1.0, 1.3)
    # libro aperto sul gradino (sapere)
    with Rec() as r:
        for s in (-1, 1):
            box((s * 0.42, 0, 0.06), (0.8, 1.0, 0.1), (0.55, 0.14, 0.12), 0.02, rot=(0, s * 0.18, 0))
            box((s * 0.4, 0, 0.16), (0.72, 0.92, 0.08), (0.97, 0.94, 0.85), 0.01, rot=(0, s * 0.18, 0))
    group(r.get(), (2.4, 3.0, 0.45), (0.5, 0, 0), 1.3)


# ───────────── Edifici militari ─────────────

def b_caserma():
    base_mil()
    # sala lunga in pietra con tetto d'ardesia
    house((-0.3, -1.0, Z0), 5.4, 3.0, 2.0, STONE, SLATE, 1.4, 0.35)
    for i in range(4):
        box((-2.4 + i * 1.4, 0.52, Z0 + 1.35), (0.22, 0.06, 0.6), DARK, 0)
    door(-0.3, 0.52, Z0, 1.1, 1.2)
    banner((-2.8, 0.9, Z0), 3.6, TEAM)
    banner((2.2, 0.9, Z0), 3.6, TEAM)
    # rastrelliera con lance di lato, e in primo piano grande scudo con spade incrociate
    for i in range(4):
        beam((2.3, -0.6 + i * 0.32, Z0), (2.2, -0.55 + i * 0.32, Z0 + 2.4), 0.08, WOOD)
        cone((2.2, -0.55 + i * 0.32, Z0 + 2.55), 0.1, 0.32, STEEL, 8, rough=0.3, metal=0.85)
    box((2.28, -0.1, Z0 + 0.7), (0.1, 1.5, 0.1), TIMBER, 0)
    with Rec() as r:
        sword((0, 0.25, -0.5), 1.5, (0, 0.7, 0))
        sword((0, 0.25, -0.5), 1.5, (0, -0.7, 0))
        kite_shield((0, 0.4, 0.15), 1.15, TEAM, emblem=GOLD)
    group(r.get(), (0.6, 2.6, Z0 + 2.1), (0, 0, -0.67), 1.55)


def b_tiro_con_arco():
    base_mil()
    # tettoia di tiro bassa
    for x in (-2.6, -0.4):
        for y in (-2.4, -1.0):
            beam((x, y, Z0), (x, y, 1.9), 0.2, TIMBER)
    prism_gable((-1.5, -1.7, 1.9), 2.6, 1.8, 0.9, SLATE, over=0.3)
    # grande bersaglio a cerchi in primo piano
    with Rec() as r:
        for i, (rad, c) in enumerate([(1.35, WHITE), (1.08, (0.12, 0.12, 0.14)), (0.8, BLUE), (0.52, RED), (0.24, GOLD)]):
            cyl((0, 0.06 * i, 0), rad, 0.14, c, 36, rot=(PI / 2, 0, 0), rough=0.8)
        cyl((0, -0.12, 0), 1.42, 0.2, HAY, 36, rot=(PI / 2, 0, 0), rough=1)
        for (x, z) in ((0.15, 0.1), (-0.5, 0.4), (0.4, -0.55)):
            beam((x, 0.3, z), (x - 0.15, 1.6, z + 0.25), 0.06, DWOOD)
            box((x - 0.17, 1.6, z + 0.27), (0.04, 0.3, 0.18), WHITE, 0)
    group(r.get(), (1.0, 1.6, Z0 + 2.3), (-0.2, 0, -0.5), 1.45)
    beam((0.2, 1.1, Z0), (1.0, 1.6, Z0 + 1.5), 0.2, DWOOD)
    beam((1.8, 1.5, Z0), (1.0, 1.6, Z0 + 1.5), 0.2, DWOOD)
    # arco con freccia incoccata
    with Rec() as r:
        n = 12
        pts = []
        for i in range(n + 1):
            t = -1 + 2 * i / n
            pts.append((0.6 * (1 - t * t), 0, 1.3 * t))
        for a, b in zip(pts, pts[1:]):
            beam(a, b, 0.13, WOOD)
        beam(pts[0], pts[-1], 0.03, WHITE)
        beam((0.0, 0, 0), (1.3, 0, 0), 0.06, DWOOD)
        cone((1.45, 0, 0), 0.1, 0.3, STEEL, 10, rot=(0, PI / 2, 0))
    group(r.get(), (-1.9, 2.3, Z0 + 1.9), (0, 0.25, -0.67), 1.35)


def b_scuderia():
    base_mil()
    house((-0.2, -1.1, Z0), 5.2, 2.8, 1.9, (0.50, 0.33, 0.19), SLATE, 1.3, 0.35, beams=True)
    for x in (-1.7, 1.3):
        box((x, 0.32, Z0 + 0.8), (1.1, 0.06, 1.6), DARK, 0)
        box((x, 0.35, Z0 + 0.4), (1.1, 0.06, 0.8), WOOD, 0.01)
    box((-0.2, 0.32, Z0 + 0.8), (1.3, 0.06, 1.6), DARK, 0)
    box((-0.2, 0.42, Z0 + 0.42), (1.3, 0.14, 0.84), WOOD, 0.02)  # mezza porta
    banner((2.6, 0.6, Z0), 3.4, TEAM)
    # testa di cavallo che sporge dalla stalla, grande e di profilo
    group(horse_head(), (-0.2, 0.35, Z0 + 0.25), (0, 0, 0.9), 2.2)
    # ferro di cavallo appeso sopra la porta
    with Rec() as r:
        for k in range(9):
            a = PI * (-0.15 + 1.3 * k / 8)
            box((math.cos(a) * 0.32, 0, math.sin(a) * 0.32), (0.12, 0.08, 0.12), STEEL, 0.01, rough=0.3, metal=0.8)
    group(r.get(), (-0.2, 0.4, Z0 + 2.15), (PI, 0, 0))
    # abbeveratoio e recinto
    box((1.6, 2.2, Z0 + 0.3), (1.4, 0.6, 0.6), WOOD, 0.03)
    box((1.6, 2.2, Z0 + 0.58), (1.2, 0.42, 0.06), (0.25, 0.45, 0.68), 0, rough=0.2)
    for y in (0.4, 1.5, 2.6):
        beam((-2.9, y, Z0), (-2.9, y, Z0 + 1.1), 0.14, TIMBER)
    beam((-2.9, 0.4, Z0 + 0.9), (-2.9, 2.6, Z0 + 0.9), 0.1, WOOD)
    beam((-2.9, 0.4, Z0 + 0.5), (-2.9, 2.6, Z0 + 0.5), 0.1, WOOD)


def b_fabbro():
    base_mil()
    house((-0.8, -1.0, Z0), 3.6, 3.0, 1.9, STONE, SLATE, 1.2, 0.3)
    # camino grande con fumo
    box((0.9, -1.6, Z0 + 2.2), (0.9, 0.9, 4.4), DSTONE, 0.04)
    for k, (dx, r) in enumerate(((0.0, 0.32), (0.2, 0.42), (0.05, 0.5))):
        sphere((0.9 + dx, -1.6 - k * 0.1, Z0 + 4.8 + k * 0.6), r, (0.55, 0.55, 0.58), (1, 1, 0.8), 1.0)
    # forgia accesa sotto la tettoia
    box((-0.8, 0.52, Z0 + 0.75), (1.6, 0.08, 1.5), DARK, 0)
    box((1.2, 0.6, Z0 + 0.45), (1.2, 1.0, 0.9), DSTONE, 0.04)
    glowing(box((1.2, 0.6, Z0 + 0.92), (0.9, 0.7, 0.12), (1.0, 0.45, 0.1)), (1.0, 0.42, 0.08), 9.0)
    # incudine grande e martello in primo piano
    with Rec() as r:
        box((0, 0, 0.42), (0.9, 0.9, 0.84), TIMBER, 0.04)
        box((0, 0, 0.98), (0.6, 0.48, 0.3), IRON, 0.03, rough=0.3, metal=0.9)
        box((0, 0, 1.3), (1.5, 0.62, 0.38), IRON, 0.04, rough=0.3, metal=0.9)
        cone((1.0, 0, 1.36), 0.27, 0.62, IRON, 10, rot=(0, PI / 2, 0), rough=0.3, metal=0.9)
        box((-0.86, 0, 1.33), (0.26, 0.52, 0.32), IRON, 0.03, rough=0.3, metal=0.9)
        glowing(box((0.15, 0.0, 1.53), (0.7, 0.16, 0.08), (1.0, 0.55, 0.15), 0.02), (1.0, 0.5, 0.12), 6.0)
    group(r.get(), (-0.3, 2.2, Z0), (0, 0, -0.2), 1.75)
    hammer((1.6, 2.0, Z0 + 0.95), 1.3, (0.0, -0.45, -0.67))


def b_laboratorio():
    base_mil()
    house((-1.5, -1.6, Z0), 3.0, 2.4, 1.6, (0.62, 0.46, 0.30), SLATE, 1.1, 0.3, beams=True)
    door(-1.5, -0.38, Z0, 1.4, 1.1)
    # trabucco: cavalletto ad A, braccio lungo, contrappeso
    with Rec() as r:
        for sx in (-0.55, 0.55):
            beam((sx, -1.2, 0), (sx, 0, 2.6), 0.2, WOOD)
            beam((sx, 1.2, 0), (sx, 0, 2.6), 0.2, WOOD)
            box((sx, 0, 0.12), (0.2, 2.8, 0.24), TIMBER, 0.02)
        beam((-0.7, 0, 2.6), (0.7, 0, 2.6), 0.16, IRON)
        beam((0, -2.6, 4.1), (0, 1.2, 1.9), 0.2, TIMBER)  # braccio
        box((0, 1.25, 1.35), (0.9, 0.9, 0.9), (0.34, 0.33, 0.32), 0.04)  # contrappeso
        beam((0, -2.6, 4.1), (0, -2.4, 3.0), 0.04, (0.8, 0.75, 0.6))  # fionda
        sphere((0, -2.35, 2.85), 0.26, DSTONE)
        for sy in (-1.0, 1.0):
            for sx in (-0.75, 0.75):
                cyl((sx, sy, 0.38), 0.36, 0.14, TIMBER, 16, rot=(0, PI / 2, 0))
    group(r.get(), (0.9, 1.2, Z0), (0, 0, 0.9), 1.65)
    # palle di pietra e travi
    for p in [(-2.6, 1.6), (-2.0, 2.0), (-2.4, 2.4)]:
        sphere((p[0], p[1], Z0 + 0.3), 0.3, DSTONE, rough=1)
    log((-0.8, 2.3, Z0 + 0.22), 0.2, 2.2, (0, PI / 2, 0.2))
    log((-0.8, 2.7, Z0 + 0.22), 0.2, 2.2, (0, PI / 2, 0.2))


def b_torre():
    base_mil(4.6, 4.6)
    tower_body((0, 0, Z0), 2.4, 5.6, STONE)
    banner((-1.1, 1.4, Z0 + 3.2), 1.0, TEAM, 0.7, 1.2) if False else None
    flag((0, 0, Z0 + 6.4), 1.8, TEAM, 1.2)


def b_castello():
    box((0, 0, 0.2), (7.4, 7.4, 0.4), DSTONE, 0.05)
    box((0, 0, 1.5), (4.6, 4.6, 2.6), STONE, 0.05, rough=0.9)
    box((0, 0, 3.0), (5.0, 5.0, 0.35), DSTONE, 0.03)
    crenels((0, 0), 5.0, 5.0, 3.4, DSTONE, 5)
    tower_body((0, 0, 3.2), 2.2, 2.6, STONE)
    for sx in (-2.7, 2.7):
        for sy in (-2.7, 2.7):
            cyl((sx, sy, 2.1), 1.0, 3.4, STONE, 18, rough=0.9)
            cyl((sx, sy, 3.9), 1.25, 0.3, DSTONE, 18)
            cone((sx, sy, 4.85), 1.2, 1.6, TEAM, 18)
    door(0, 2.32, 0.4, 1.3, 1.4)
    flag((0, 0, 6.2), 1.8, TEAM, 1.3)


def b_muro():
    box((0, 0, 0.9), (7.0, 1.6, 1.8), STONE, 0.05, rough=0.95)
    box((0, 0, 1.95), (7.2, 1.9, 0.25), DSTONE, 0.03)
    for i in range(6):
        box((-3.0 + i * 1.2, -0.7, 2.3), (0.7, 0.4, 0.5), DSTONE, 0.03)
        box((-3.0 + i * 1.2, 0.7, 2.3), (0.7, 0.4, 0.5), DSTONE, 0.03)
    for i in range(7):
        box((-3.0 + i, 0.82, 1.0), (0.04, 0.04, 1.6), DSTONE, 0)
    for j in range(2):
        box((0, 0.82, 0.55 + j * 0.6), (7.0, 0.04, 0.04), DSTONE, 0)
    door(0, 0.82, 0.0, 1.3, 1.2)


BUILDINGS = {
    "Municipio": b_municipio, "Fattoria": b_fattoria, "Segheria": b_segheria, "Miniera": b_miniera,
    "Torre": b_torre, "Castello": b_castello, "Muro": b_muro, "Fabbro": b_fabbro, "Caserma": b_caserma,
    "Granaio": b_granaio, "TiroConArco": b_tiro_con_arco, "Scuderia": b_scuderia,
    "LaboratorioAssedio": b_laboratorio, "Universita": b_universita,
}


# ───────────── Pulsanti "Costruisci" ─────────────

def s_build_eco():
    """Costruisci edifici economici: martello davanti a una casetta col tetto di paglia e a una spiga."""
    with Rec() as r:
        house((0, 0, 0), 2.2, 1.6, 1.3, PLASTER, THATCH_L, 1.2, 0.25, beams=True)
        box((0.3, 0.82, 0.5), (0.5, 0.06, 1.0), DWOOD, 0.02)
        box((-0.6, 0.82, 0.8), (0.4, 0.06, 0.4), (0.98, 0.82, 0.42), 0)
    group(r.get(), (-0.55, -0.6, -1.25), (0, 0, -0.5), 1.05)
    with Rec() as r:
        beam((0, 0, -0.9), (0, 0, 0.6), 0.08, (0.8, 0.64, 0.24))
        for k in range(5):
            for s in (-1, 1):
                sphere((s * 0.13, 0, 0.0 + k * 0.22), 0.12, WHEAT, (1, 0.8, 1.7))
        sphere((0, 0, 1.15), 0.1, WHEAT, (1, 0.8, 2.0))
    group(r.get(), (-1.6, 0.3, -0.2), (0, 0.3, 0), 1.0)
    hammer((0.5, 0.4, -0.4), 1.25, (0, -0.75, 0))


def s_build_mil():
    """Costruisci edifici militari: martello davanti a uno scudo con spada."""
    kite_shield((-0.3, -0.5, 0.2), 1.15, TEAM)
    sword((-0.3, -0.2, -0.3), 1.1, (0, 0.75, 0))
    hammer((0.5, 0.4, -0.45), 1.25, (0, -0.75, 0))


BUILD_MENU = {"build_eco": s_build_eco, "build_mil": s_build_mil}


# ───────────── Inquadratura ─────────────

def frame_tight(path, margin=1.04, d=(0.62, 0.78, 0.66)):
    """Come lib.frame_and_render (iso) ma misura i vertici veri e centra la sagoma proiettata: l'edificio riempie il riquadro."""
    sc = bpy.context.scene
    d = Vector(d).normalized()
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    pts = []
    for o in objs:
        mw = o.matrix_world
        pts.extend(mw @ v.co for v in o.data.vertices)
    look = -d
    right = look.cross(Vector((0, 0, 1))).normalized()
    up = right.cross(look).normalized()
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]; zs = [p.dot(d) for p in pts]
    cx = (min(xs) + max(xs)) / 2; cy = (min(ys) + max(ys)) / 2; cz = max(zs)
    ext = max(max(xs) - min(xs), max(ys) - min(ys)) / 2
    cam = sc.camera
    cam.location = right * cx + up * cy + d * (cz + 30)
    cam.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
    cam.data.ortho_scale = ext * 2 * margin
    cam.data.clip_start = 1; cam.data.clip_end = 300
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    import numpy as np
    img = bpy.data.images.load(path)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[:, ::-1, :].copy()
    img.pixels[:] = a.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
