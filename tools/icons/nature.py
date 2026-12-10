"""Vegetazione e rocce dall'aspetto naturale per i modelli di gioco (tools/icons/export_models.py).

Forme irregolari invece di solidi perfetti: chiome fatte di più masse deformate, abeti a palchi frastagliati con il tronco
che si vede, cespugli bassi e disuguali, rocce spigolose con venature d'oro. Colori spenti e vari, come in natura.
"""
import math
import random

import bpy
from mathutils import Vector
import lib
from lib import *  # noqa

BARK = (0.27, 0.20, 0.14)
BARK_D = (0.20, 0.15, 0.11)
PINE = [(0.11, 0.24, 0.13), (0.13, 0.28, 0.15), (0.10, 0.21, 0.12)]
LEAVES = [(0.21, 0.34, 0.13), (0.25, 0.39, 0.15), (0.18, 0.30, 0.12), (0.29, 0.40, 0.16)]
BUSH = [(0.20, 0.32, 0.13), (0.25, 0.36, 0.15), (0.29, 0.38, 0.17), (0.22, 0.30, 0.12)]
ROCK = [(0.34, 0.32, 0.30), (0.29, 0.28, 0.27), (0.38, 0.36, 0.33)]
GOLD_ORE = (0.95, 0.74, 0.22)


def lump(c, r, col, rnd, scale=(1, 1, 1), jitter=0.28, sub=2, smooth=True, rot=None):
    """Sfera irregolare: icosfera con i vertici spostati a caso lungo il raggio."""
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=c)
    o = bpy.context.active_object
    o.scale = scale
    if rot is not None:
        o.rotation_euler = rot
    for v in o.data.vertices:
        k = 1.0 + (rnd.random() - 0.5) * 2 * jitter
        v.co = v.co * k
    return lib._fin(o, col, smooth=smooth)


def jagged_cone(c, r, h, col, rnd, n=9, droop=0.25):
    """Palco di abete: cono con il bordo frastagliato e le punte dei rami un po' cadenti."""
    me = bpy.data.meshes.new("pine")
    verts = [Vector((0, 0, h))]
    for i in range(n):
        a = 2 * math.pi * i / n + rnd.random() * 0.3
        rr = r * (0.8 + 0.4 * rnd.random())
        verts.append(Vector((math.cos(a) * rr, math.sin(a) * rr, -droop * rnd.random() * r)))
        a2 = a + math.pi / n
        rr2 = r * 0.62
        verts.append(Vector((math.cos(a2) * rr2, math.sin(a2) * rr2, 0.12 * r)))
    m = 2 * n
    faces = [(0, 1 + i, 1 + (i + 1) % m) for i in range(m)]
    faces.append(tuple(1 + i for i in reversed(range(m))))
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    o = bpy.data.objects.new("pine", me)
    bpy.context.collection.objects.link(o)
    o.location = c
    bpy.context.view_layer.objects.active = o
    return lib._fin(o, col, smooth=False)


def pine(x, y, s, rnd):
    h = (7.5 + 2.5 * rnd.random()) * s
    beam((x, y, 0), (x, y, h * 0.55), 0.32 * s, BARK, 7)
    tiers = 5
    for k in range(tiers):
        t = k / (tiers - 1)
        z = h * (0.18 + 0.66 * t)
        r = (2.2 - 1.6 * t) * s * (0.9 + 0.2 * rnd.random())
        jagged_cone((x + (rnd.random() - 0.5) * 0.2, y + (rnd.random() - 0.5) * 0.2, z), r, r * 1.25, rnd.choice(PINE), rnd)
    cone((x, y, h * 0.92), 0.35 * s, 1.4 * s, PINE[0], 6)


def broadleaf(x, y, s, rnd):
    h = (3.4 + 1.2 * rnd.random()) * s
    beam((x, y, 0), (x + 0.2 * s, y, h), 0.42 * s, BARK, 7)
    for i in range(3):
        a = rnd.random() * 2 * math.pi
        beam((x + 0.1 * s, y, h * 0.7), (x + math.cos(a) * 1.4 * s, y + math.sin(a) * 1.4 * s, h + 0.9 * s), 0.18 * s, BARK_D, 5)
    n = 5 + rnd.randrange(3)
    for i in range(n):
        a = rnd.random() * 2 * math.pi
        d = (0.4 + rnd.random() * 1.4) * s
        z = h + (0.8 + rnd.random() * 1.8) * s
        r = (1.3 + rnd.random() * 0.8) * s
        lump((x + math.cos(a) * d, y + math.sin(a) * d, z), r, rnd.choice(LEAVES), rnd, (1, 1, 0.82))
    lump((x, y, h + 2.6 * s), 1.4 * s, LEAVES[3], rnd, (1, 1, 0.8))


def forest(seed):
    """Bosco (giacimento di legno): abeti e latifoglie mescolati, con qualche cespuglio e un tronco caduto."""
    rnd = random.Random(seed * 131 + 7)
    for i in range(10):
        a = rnd.random() * 2 * math.pi
        r = math.sqrt(rnd.random()) * 9.5
        s = 0.8 + rnd.random() * 0.45
        x, y = math.cos(a) * r, math.sin(a) * r
        if (i + seed) % 3 == 0:
            broadleaf(x, y, s, rnd)
        else:
            pine(x, y, s, rnd)
    for i in range(4):
        a = rnd.random() * 2 * math.pi
        r = 4 + rnd.random() * 7
        bush_at(math.cos(a) * r, math.sin(a) * r, 0.9, rnd)
    a = rnd.random() * 2 * math.pi
    beam((math.cos(a) * 5, math.sin(a) * 5, 0.3), (math.cos(a) * 5 + 3.0, math.sin(a) * 5 + 1.2, 0.3), 0.5, BARK_D, 7)


def bush_at(x, y, s, rnd):
    for i in range(3 + rnd.randrange(3)):
        a = rnd.random() * 2 * math.pi
        d = 0.0 if i == 0 else (0.35 + 0.3 * rnd.random()) * s
        r = (0.55 - 0.08 * i + 0.15 * rnd.random()) * s
        lump((x + math.cos(a) * d, y + math.sin(a) * d, r * 0.55), r, rnd.choice(BUSH), rnd, (1, 1, 0.7), 0.3, 1)


def bush(seed):
    rnd = random.Random(seed * 53 + 7)
    bush_at(0, 0, 1.0, rnd)


def rock_at(x, y, s, rnd, col=None, z=0.25):
    return lump((x, y, z * s), s, col or rnd.choice(ROCK), rnd, (1.0, 0.85, 0.6), 0.2, 2, smooth=False,
                rot=(rnd.random() * 0.4, rnd.random() * 0.4, rnd.random() * 3.0))


def rock(seed):
    rnd = random.Random(seed * 31 + 11)
    # sasso semisepolto nell'erba
    rock_at(0, 0, 0.4 + 0.15 * rnd.random(), rnd, z=0.0)
    if seed % 2:
        rock_at(0.5, 0.25, 0.22, rnd, z=0.0)


def ore(seed):
    """Giacimento d'oro: affioramento di rocce grigie con vene e pepite d'oro ben visibili, più qualche masso di pietra."""
    rnd = random.Random(seed * 977 + 13)
    for i in range(8):
        a = rnd.random() * 2 * math.pi
        r = math.sqrt(rnd.random()) * 7.0
        s = 1.0 + rnd.random() * 1.3
        x, y = math.cos(a) * r, math.sin(a) * r
        rock_at(x, y, s, rnd)
        if i % 4 != 3:
            # vene d'oro sulla roccia e pepite ai piedi
            for k in range(5):
                b = rnd.random() * 2 * math.pi
                lump((x + math.cos(b) * s * 0.55, y + math.sin(b) * s * 0.45, 0.25 * s + s * 0.35 * rnd.random()),
                     0.32 * s, GOLD_ORE, rnd, (1.4, 0.8, 0.7), 0.25, 1, smooth=False)
            # filone sulla cima: cristalli d'oro che si vedono dall'alto
            for k in range(3):
                b = rnd.random() * 2 * math.pi
                cone((x + math.cos(b) * 0.3 * s, y + math.sin(b) * 0.3 * s, 0.25 * s + 0.65 * s), 0.42 * s, 1.1 * s, GOLD_ORE, 5,
                     rot=((rnd.random() - 0.5) * 0.8, (rnd.random() - 0.5) * 0.8, 0), rough=0.3, metal=0.6)
    for i in range(6):
        a = rnd.random() * 2 * math.pi
        r = 2 + rnd.random() * 6
        lump((math.cos(a) * r, math.sin(a) * r, 0.1), 0.18, GOLD_ORE if i % 2 else ROCK[1], rnd, (1, 1, 0.7), 0.25, 1, smooth=False)
