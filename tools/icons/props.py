"""Oggetti di scena modellati in Blender: impalcatura dei cantieri e proiettili (freccia, sasso del trabucco).
Assi Blender: fronte +Y, alto +Z. I proiettili sono centrati sull'origine (il gioco li orienta e li sposta)."""
import math
import random
from lib import *  # noqa
import humans as hu
from humans import shade
PI = math.pi

ROPE = (0.70, 0.60, 0.42)


def scaffold():
    """Impalcatura in un cubo unitario (x, y da -1 a 1, z da 0 a 1): il gioco la allunga in altezza con il cantiere,
    quindi gli elementi orizzontali sono sottili e i pali, le diagonali e le scale si allungano con naturalezza."""
    rnd = random.Random(3)
    P = (0.42, 0.30, 0.17)
    for x in (-1, 1):                                                       # pali d'angolo e intermedi, un po' storti
        for y in (-1, 0, 1):
            if y == 0 and x == 1:
                continue
            dx, dy = rnd.uniform(-0.02, 0.02), rnd.uniform(-0.02, 0.02)
            hu.beam((x, y, 0), (x + dx, y + dy, 1.02), 0.085, shade(P, 0.9 + 0.2 * rnd.random()), 6)
    for y in (-1, 1):
        hu.beam((0, y, 0), (0, y, 1.02), 0.08, P, 6)
    for i in range(1, 5):                                                   # correnti e piani di tavole
        z = i * 0.23
        for y in (-1, 1):
            hu.timber((-1.02, y, z), (1.02, y, z), 0.05, 0.012, P, 0)
        for x in (-1, 1):
            hu.timber((x, -1.02, z), (x, 1.02, z), 0.05, 0.012, P, 0)
        if i % 2 == 0:
            for k in range(6):
                x = -0.95 + k * 0.19
                box((x, 0.88, z + 0.008), (0.17, 0.26, 0.006), shade(WOOD, 0.85 + 0.3 * rnd.random()), 0)
                box((0.88, -0.95 + k * 0.38, z + 0.008), (0.26, 0.34, 0.006), shade(WOOD, 0.85 + 0.3 * rnd.random()), 0)
        for x in (-1, 1):                                                   # legature di corda
            for y in (-1, 1):
                box((x, y, z), (0.11, 0.11, 0.018), ROPE, 0)
    for y in (-1, 1):                                                       # croci di Sant'Andrea
        hu.beam((-1, y, 0.02), (1, y, 0.5), 0.04, shade(P, 0.85), 5)
        hu.beam((1, y, 0.5), (-1, y, 0.98), 0.04, shade(P, 0.85), 5)
    hu.beam((-1, -1, 0.02), (-1, 1, 0.5), 0.04, shade(P, 0.85), 5)
    for k in range(2):                                                      # scala a pioli appoggiata
        hu.beam((1.15 + 0.18 * k, -0.25, 0), (1.03 + 0.18 * k, -0.25, 0.7), 0.035, WOOD, 5)
    for i in range(12):
        z = 0.04 + i * 0.055
        hu.beam((1.14 - z * 0.17, -0.25, z), (1.32 - z * 0.17, -0.25, z), 0.02, WOOD, 4)
    # attrezzi a terra: mucchio di tavole, secchio di calce, carrucola
    for k in range(4):
        box((-0.35, 1.25, 0.012 + 0.025 * k), (0.9, 0.16, 0.022), shade(WOOD, 0.9 + 0.08 * k), 0, rot=(0, 0, 0.04 * k))
    cyl((0.5, 1.2, 0.03), 0.08, 0.06, shade(WOOD, 0.9), 8)
    box((0.5, 1.2, 0.062), (0.12, 0.12, 0.004), PLASTER, 0)
    hu.timber((-1, -1, 1.02), (-1, -1.35, 1.02), 0.05, 0.02, P, 0)
    cyl((-1, -1.33, 0.99), 0.04, 0.02, DWOOD, 8, rot=(PI / 2, 0, 0))
    hu.beam((-1, -1.36, 0.98), (-1, -1.36, 0.1), 0.012, ROPE, 4)
    box((-1, -1.36, 0.08), (0.14, 0.14, 0.03), STONE, 0)


def arrow():
    """Freccia lunga 3,8 lungo +Y: asta di frassino, punta a foglia con gorbia, legature, tre penne, cocca."""
    half = 1.9
    shaft = (0.80, 0.68, 0.50)
    hu.beam((0, -half, 0), (0, half, 0), 0.19, shaft, 8)
    cyl((0, half + 0.05, 0), 0.115, 0.26, DSTEEL, 8, rot=(PI / 2, 0, 0), r2=0.1, metal=0.7)       # gorbia
    blade = [((0, half + 0.18, 0), 0.08), ((0, half + 0.36, 0), 0.2), ((0, half + 0.62, 0), 0.13), ((0, half + 0.9, 0), 0.02)]
    hu.blob([(c, r, (1, 1, 0.38)) for c, r in hu.tube(blade, 0.04)], STEEL, res=0.03, rough=0.3, ratio=0.5)
    box((0, half + 0.5, 0), (0.025, 0.55, 0.06), (0.86, 0.88, 0.9), 0, rough=0.25, metal=0.9)   # costola della lama
    for y in (-half + 0.2, -half + 1.22):
        cyl((0, y, 0), 0.115, 0.09, (0.24, 0.16, 0.11), 8, rot=(PI / 2, 0, 0))
    for k in range(3):                                                      # penne a trapezio
        a = k * 2 * PI / 3 + PI / 2
        col = RED if k == 0 else (0.93, 0.92, 0.88)
        d = (math.cos(a), math.sin(a))
        pts = [(0.09, -half + 0.3), (0.09, -half + 1.18), (0.3, -half + 0.86), (0.46, -half + 0.32)]
        import bpy
        me = bpy.data.meshes.new("penna")
        vs = [(d[0] * r, y, d[1] * r) for r, y in pts]
        me.from_pydata(vs, [], [(0, 1, 2, 3)])
        o = bpy.data.objects.new("penna", me)
        bpy.context.collection.objects.link(o)
        md = o.modifiers.new("s", "SOLIDIFY"); md.thickness = 0.02
        bpy.context.view_layer.objects.active = o; o.select_set(True)
        bpy.ops.object.modifier_apply(modifier="s"); o.select_set(False)
        import lib
        lib._fin(o, col, 0, False, 0.9)
    cyl((0, -half - 0.08, 0), 0.11, 0.16, (0.24, 0.16, 0.11), 8, rot=(PI / 2, 0, 0))            # cocca
    box((0, -half - 0.16, 0), (0.05, 0.06, 0.24), DARK, 0)


def stone():
    """Sasso del trabucco, raggio circa 1,3: roccia sbozzata irregolare con scaglie."""
    rnd = random.Random(5)
    balls = [((0, 0, 0), 1.05)]
    for k in range(9):
        a, b = rnd.uniform(0, 2 * PI), rnd.uniform(-1.1, 1.1)
        d = (math.cos(a) * math.cos(b), math.sin(a) * math.cos(b), math.sin(b))
        balls.append((tuple(0.55 * x for x in d), rnd.uniform(0.55, 0.75)))
    hu.blob(balls, (0.5, 0.48, 0.44), res=0.12, rough=0.95, ratio=0.18)
