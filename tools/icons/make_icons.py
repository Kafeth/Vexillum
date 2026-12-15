"""Genera tutte le icone di Vexillum con Blender (modulo `bpy`).

Uso:  python make_icons.py <cartella_uscita> [filtro ...]
Senza filtro rende tutto; con filtro (sottostringhe del nome) solo le icone corrispondenti.
Nomi file: unit_<Classe>.png, bld_<Edificio>.png, build_eco.png, build_mil.png, hold.png, fmt_linea.png, trade_f_l.png, up_0.png, tech_<categoria>.png ...
"""
import math
import os
import sys
import random

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from lib import *  # noqa
import lib
import bpy
import bld_icons as bi
from mathutils import Vector

PI = math.pi
TEAM = BLUE
GAME = False  # esportazione per il gioco: busti nel colore di squadra
CREST = (0.82, 0.22, 0.18)


# ───────────── Parti comuni ─────────────

def kite_shield(c=(0, 0, 0), s=1.0, col=TEAM, emblem=True, rot=(0, 0, 0)):
    with Rec() as r:
        pts = [(-0.62 * s, 0.95 * s), (0.62 * s, 0.95 * s), (0.62 * s, 0.25 * s), (0, -0.98 * s), (-0.62 * s, 0.25 * s)]
        poly(pts, 0.16 * s, STEEL, 0.02, "XZ", (0, 0, 0), 0.35, 0.8)
        inner = [(-0.5 * s, 0.82 * s), (0.5 * s, 0.82 * s), (0.5 * s, 0.28 * s), (0, -0.78 * s), (-0.5 * s, 0.28 * s)]
        poly(inner, 0.18 * s, col, 0.015, "XZ", (0, 0.04 * s, 0), 0.5)
        if emblem:
            box((0, 0.15 * s, 0.35 * s), (0.12 * s, 0.1 * s, 0.9 * s), GOLD, 0.01)
            box((0, 0.15 * s, 0.5 * s), (0.62 * s, 0.1 * s, 0.12 * s), GOLD, 0.01)
    group(r.get(), c, rot)
    return r.get()


def round_shield(c, rad, col, rot=(PI / 2, 0, 0)):
    with Rec() as r:
        cyl((0, 0, 0), rad, 0.12, STEEL, 28, rot=(0, 0, 0), rough=0.35, metal=0.8)
        cyl((0, 0, 0.04), rad * 0.85, 0.12, col, 28)
        sphere((0, 0, 0.12), rad * 0.22, STEEL, (1, 1, 0.6), 0.35, 0.8)
    group(r.get(), c, rot)
    return r.get()


def sword(c=(0, 0, 0), s=1.0, rot=(0, 0, 0)):
    with Rec() as r:
        poly([(-0.09 * s, 0), (0.09 * s, 0), (0.09 * s, 1.5 * s), (0, 1.75 * s), (-0.09 * s, 1.5 * s)], 0.05 * s, STEEL, 0.01, "XZ", (0, 0, 0), 0.25, 0.9)
        box((0, 0, -0.04 * s), (0.62 * s, 0.14 * s, 0.1 * s), GOLD, 0.02, rough=0.4, metal=0.5)
        cyl((0, 0, -0.32 * s), 0.055 * s, 0.55 * s, LEATHER, 10)
        sphere((0, 0, -0.62 * s), 0.1 * s, GOLD, rough=0.4, metal=0.5)
    group(r.get(), c, rot)
    return r.get()


def bow(c=(0, 0, 0), s=1.0, rot=(0, 0, 0), col=WOOD, arrow=False):
    with Rec() as r:
        n = 10
        pts = []
        for i in range(n + 1):
            t = -1 + 2 * i / n
            pts.append((0.55 * s * (1 - t * t) * 0.9, 0, 1.0 * s * t))
        for a, b in zip(pts, pts[1:]):
            beam(a, b, 0.11 * s, col)
        beam(pts[0], pts[-1], 0.03 * s, WHITE)
        if arrow:
            beam((0.0, -0.9 * s, 0), (0.0, 1.0 * s, 0), 0.05 * s, DWOOD)
            cone((0, 1.15 * s, 0), 0.09 * s, 0.3 * s, STEEL, 12, rot=(-PI / 2, 0, 0))
            box((0, -0.8 * s, 0.07 * s), (0.02 * s, 0.4 * s, 0.14 * s), RED, 0)
    group(r.get(), c, rot)
    return r.get()


def person(x=0, y=0, z0=0, body=TEAM, legs=DWOOD, skin=SKIN, scale=1.0, leg_h=0.75, torso_col=None, torso_h=0.8, head=True, legcol=None):
    """Omino stilizzato che guarda +Y. Restituisce (oggetti, quota_testa)."""
    tc = BLUE if GAME else (torso_col or body)
    with Rec() as r:
        lc = legcol or legs
        for sx in (-0.18, 0.18):
            # gambe animate nel gioco solo per chi va a piedi
            with part((1 if sx < 0 else 2) if (GAME and z0 == 0) else 0, (sx, 0, leg_h)):
                cyl((sx, 0, leg_h / 2), 0.15, leg_h, lc, 12)
        zt = leg_h + torso_h / 2
        cyl((0, 0, zt), 0.36, torso_h, tc, 18)
        sphere((0, 0, leg_h + torso_h), 0.36, tc, (1, 1, 0.35))
        for sx in (-0.38, 0.38):
            beam((sx * 1.0, 0, leg_h + torso_h - 0.08), (sx * 1.3, 0.08, leg_h + 0.12), 0.22, tc)
            sphere((sx * 1.3, 0.08, leg_h + 0.06), 0.13, skin)
        if head:
            sphere((0, 0, leg_h + torso_h + 0.34), 0.32, skin)
    group(r.get(), (x, y, z0), (0, 0, 0), scale)
    return r.get(), (z0 + (leg_h + torso_h + 0.3) * scale)


def helmet(c, col=STEEL, plume=None, nasal=True, s=1.0):
    with Rec() as r:
        sphere((0, 0, 0), 0.37 * s, col, (1, 1, 1.05), 0.3, 0.85)
        cyl((0, 0, -0.09 * s), 0.39 * s, 0.06 * s, DSTEEL, 20, rough=0.3, metal=0.8)
        if nasal:
            box((0, 0.35 * s, -0.1 * s), (0.07 * s, 0.05 * s, 0.34 * s), DSTEEL, 0.005, rough=0.3, metal=0.8)
        if plume:
            sphere((0, -0.05 * s, 0.42 * s), 0.17 * s, plume, (0.55, 1.5, 0.9))
    group(r.get(), c)
    return r.get()


def horse(col=(0.55, 0.36, 0.22), armor=False, mane=DWOOD, barding=None):
    with Rec() as r:
        sphere((0, 0, 1.25), 0.6, col, (0.7, 1.25, 0.66), 0.7)
        sphere((0, 0.75, 1.4), 0.45, col, (0.62, 0.8, 0.7), 0.7)
        for sx in (-0.26, 0.26):
            for sy in (-0.7, 0.72):
                # zampe a coppie diagonali (trotto): anteriore sinistra con posteriore destra e viceversa
                with part((4 if (sx < 0) == (sy > 0) else 5) if GAME else 0, (sx, sy, 1.0)):
                    cyl((sx, sy, 0.5), 0.14, 1.0, col, 10)
                    cyl((sx, sy, 0.05), 0.16, 0.14, DARK, 10)
        beam((0, 1.0, 1.5), (0, 1.55, 2.25), 0.5, col)
        sphere((0, 1.72, 2.3), 0.3, col, (0.8, 1.6, 0.9))
        box((0, 1.65, 2.5), (0.04, 0.5, 0.18), mane, 0.01)
        beam((0, -1.0, 1.55), (0, -1.45, 0.75), 0.14, mane)
        if barding:
            box((0, 0, 1.65), (0.9, 1.5, 0.12), barding, 0.04)
            box((0.0, 0.92, 1.75), (0.8, 0.5, 0.3), barding, 0.05)
    return r.get()


# ───────────── Unità ─────────────

def weapon(pivot):
    """Arma animata nel gioco (affondo o fendente attorno alla spalla)."""
    return part(3 if GAME else 0, pivot)


def u_fanteria_pesante():
    person(body=STEEL, legs=DSTEEL, torso_col=STEEL)
    helmet((0, 0, 1.93), STEEL, CREST)
    kite_shield((0.62, 0.32, 1.25), 0.9, TEAM, rot=(0, 0, 0.35))
    with weapon((-0.4, 0, 1.45)):
        sword((-0.55, 0.2, 1.05), 1.0, rot=(0.25, 0, 0))


def u_picchieri():
    person(body=LEATHER, torso_col=(0.55, 0.42, 0.3), legs=DWOOD)
    helmet((0, 0, 1.93), DSTEEL, None, False)
    with weapon((0.45, 0, 1.45)):
        beam((0.55, -0.9, 0.1), (0.7, 1.0, 3.6), 0.09, WOOD)
        cone((0.7, 1.05, 3.7), 0.12, 0.5, STEEL, 12, rot=(-0.21, 0, 0), rough=0.3, metal=0.8)
    round_shield((-0.5, 0.35, 1.3), 0.45, TEAM, rot=(PI / 2 - 0.3, 0, 0))


def u_arcieri():
    person(body=GREEN, torso_col=(0.22, 0.5, 0.28), legs=DWOOD)
    sphere((0, -0.02, 1.9), 0.38, (0.18, 0.42, 0.22), (1, 1.05, 1.0))
    cone((0, -0.2, 2.2), 0.26, 0.5, (0.18, 0.42, 0.22), 12, rot=(0.9, 0, 0))
    with weapon((0.4, 0, 1.45)):
        bow((0.75, 0.35, 1.35), 1.0, rot=(0, 0, -0.25), arrow=True)
    cyl((-0.15, -0.35, 1.3), 0.13, 0.9, LEATHER, 10, rot=(0.2, 0.0, 0.45))
    for i in range(3):
        beam((-0.15 + i * 0.05, -0.35, 1.7), (-0.35 + i * 0.07, -0.42, 2.1), 0.04, RED)


def u_balestrieri():
    person(body=LEATHER, torso_col=(0.4, 0.32, 0.45), legs=DWOOD)
    helmet((0, 0, 1.93), DSTEEL, None, True)
    # balestra tenuta davanti
    with weapon((0, 0.1, 1.45)):
        box((0.0, 0.55, 1.4), (0.14, 1.1, 0.14), WOOD, 0.03)
        beam((-0.6, 0.95, 1.4), (0.6, 0.95, 1.4), 0.1, DWOOD)
        beam((-0.6, 0.95, 1.4), (0.0, 0.5, 1.4), 0.03, WHITE)
        beam((0.6, 0.95, 1.4), (0.0, 0.5, 1.4), 0.03, WHITE)
        beam((0, 0.15, 1.46), (0, 1.3, 1.46), 0.05, STEEL)
        cone((0, 1.4, 1.46), 0.07, 0.25, STEEL, 10, rot=(-PI / 2, 0, 0))
    box((-0.55, -0.3, 1.2), (0.3, 0.2, 0.5), DWOOD, 0.04)


def u_fanteria_leggera():
    person(body=RED, torso_col=(0.62, 0.45, 0.3), legs=DWOOD, legcol=(0.35, 0.3, 0.28))
    sphere((0, 0, 1.92), 0.37, BLUE if GAME else RED, (1, 1, 0.78))
    round_shield((0.6, 0.35, 1.3), 0.5, TEAM, rot=(PI / 2 - 0.2, 0, 0.3))
    with weapon((-0.4, 0, 1.45)):
        sword((-0.55, 0.3, 1.1), 0.75, rot=(0.7, 0, 0.1))


def u_cavalleria_pesante():
    horse((0.78, 0.76, 0.72), barding=TEAM)
    z = 1.75
    person(0, -0.1, z, body=STEEL, legs=DSTEEL, torso_col=STEEL, leg_h=0.45, torso_h=0.8)
    helmet((0, -0.1, z + 1.62), STEEL, CREST)
    kite_shield((0.62, 0.15, z + 0.9), 0.65, TEAM, rot=(0, 0, 0.2))
    with weapon((-0.4, -0.1, z + 1.15)):
        beam((-0.55, -1.3, z + 0.5), (-0.4, 2.6, z + 1.0), 0.09, WOOD)
        cone((-0.4, 2.7, z + 1.04), 0.13, 0.5, STEEL, 12, rot=(-PI / 2 + 0.12, 0, 0), rough=0.3, metal=0.8)
    poly([(0, 0), (0, -0.5), (0.7, -0.25)], 0.03, TEAM, 0.0, "XY", (-0.4, 2.35, z + 1.0)) if False else None


def u_cavalleria_leggera():
    horse((0.62, 0.45, 0.3))
    z = 1.75
    person(0, -0.1, z, body=RED, legs=DWOOD, torso_col=(0.6, 0.45, 0.3), leg_h=0.45, torso_h=0.8)
    sphere((0, -0.1, z + 1.62), 0.37, BLUE if GAME else RED, (1, 1, 0.78))
    with weapon((-0.4, -0.1, z + 1.15)):
        beam((-0.5, -0.6, z + 0.6), (-0.1, 1.2, z + 1.9), 0.06, WOOD)
        cone((-0.08, 1.28, z + 2.05), 0.09, 0.4, STEEL, 12, rot=(-0.4, 0, 0), rough=0.3, metal=0.8)
    round_shield((0.6, 0.0, z + 0.85), 0.42, TEAM, rot=(PI / 2 - 0.1, 0, 0.3))


def u_arcieri_a_cavallo():
    horse((0.5, 0.36, 0.26))
    z = 1.75
    person(0, -0.1, z, body=GREEN, legs=DWOOD, torso_col=(0.22, 0.5, 0.28), leg_h=0.45, torso_h=0.8)
    sphere((0, -0.12, z + 1.62), 0.38, (0.18, 0.42, 0.22), (1, 1.05, 1.0))
    with weapon((0.4, -0.1, z + 1.15)):
        bow((0.8, 0.5, z + 0.95), 0.95, rot=(0, 0, -0.2), arrow=True)


def u_speciale():
    # campione: armatura dorata, stendardo grande
    person(body=GOLD, legs=DSTEEL, torso_col=GOLD, legcol=DSTEEL)
    helmet((0, 0, 1.93), GOLD, TEAM)
    kite_shield((0.62, 0.32, 1.25), 0.9, RED, rot=(0, 0, 0.35))
    beam((-0.6, 0.0, 0.1), (-0.6, 0.0, 3.3), 0.08, WOOD)
    poly([(0, 0), (1.0, 0.0), (1.0, -0.9), (0.5, -1.2), (0, -0.9)], 0.04, TEAM, 0.0, "XZ", (-0.55, 0, 3.25))
    with weapon((-0.45, 0, 1.45)):
        sword((-0.9, 0.2, 1.0), 0.8, rot=(0.3, 0, -0.3))


def u_speciale_cav():
    horse((0.93, 0.91, 0.88), barding=GOLD)
    z = 1.75
    person(0, -0.1, z, body=GOLD, legs=DSTEEL, torso_col=GOLD, leg_h=0.45, torso_h=0.8, legcol=DSTEEL)
    helmet((0, -0.1, z + 1.62), GOLD, TEAM)
    kite_shield((0.62, 0.15, z + 0.9), 0.65, TEAM, rot=(0, 0, 0.2))
    with weapon((-0.4, -0.1, z + 1.15)):
        beam((-0.55, -1.3, z + 0.5), (-0.4, 2.6, z + 1.0), 0.09, WOOD)
        cone((-0.4, 2.7, z + 1.04), 0.13, 0.5, STEEL, 12, rot=(-PI / 2 + 0.12, 0, 0), rough=0.3, metal=0.8)


def u_ariete():
    cyl((0.85, 0.9, 0.42), 0.42, 0.18, DWOOD, 18, rot=(0, PI / 2, 0))
    cyl((-0.85, 0.9, 0.42), 0.42, 0.18, DWOOD, 18, rot=(0, PI / 2, 0))
    cyl((0.85, -0.9, 0.42), 0.42, 0.18, DWOOD, 18, rot=(0, PI / 2, 0))
    cyl((-0.85, -0.9, 0.42), 0.42, 0.18, DWOOD, 18, rot=(0, PI / 2, 0))
    box((0, 0, 0.6), (1.7, 3.0, 0.2), WOOD, 0.03)
    for sx in (-0.75, 0.75):
        for sy in (-1.3, 1.3):
            box((sx, sy, 1.35), (0.15, 0.15, 1.5), WOOD, 0.02)
    prism_gable((0, 0, 2.05), 1.7, 3.2, 0.75, BLUE if GAME else (0.55, 0.28, 0.2), over=0.15)
    cyl((0, 0.2, 1.1), 0.27, 4.1, DWOOD, 16, rot=(PI / 2, 0, 0))
    sphere((0, 2.3, 1.1), 0.34, DSTEEL, (1, 1.3, 1), 0.35, 0.85)
    cone((0, 2.55, 1.1), 0.26, 0.5, STEEL, 14, rot=(-PI / 2, 0, 0), rough=0.35, metal=0.8)
    beam((0, -0.4, 1.9), (0, -0.4, 1.05), 0.05, LEATHER)
    beam((0, 1.0, 1.9), (0, 1.0, 1.05), 0.05, LEATHER)
    poly([(0, 0), (0.6, 0), (0.6, -0.5), (0.3, -0.7), (0, -0.5)], 0.04, TEAM, 0, "XZ", (-0.3, 1.62, 2.6)) if False else None


def u_mangano():
    box((0, 0, 0.2), (2.0, 3.4, 0.28), DWOOD, 0.04)
    for sx in (-0.85, 0.85):
        beam((sx, -0.7, 0.25), (sx * 0.12, 0, 2.7), 0.2, WOOD)
        beam((sx, 0.7, 0.25), (sx * 0.12, 0, 2.7), 0.2, WOOD)
    beam((-0.9, 0, 2.7), (0.9, 0, 2.7), 0.2, DWOOD)
    beam((0, -1.9, 0.95), (0, 1.7, 3.9), 0.2, WOOD)
    box((0, -1.9, 0.75), (0.95, 0.85, 0.95), BLUE if GAME else DSTEEL, 0.05, rough=0.4, metal=0.5)
    beam((0, 1.7, 3.9), (0, 2.4, 1.9), 0.05, LEATHER)
    sphere((0, 2.4, 1.75), 0.3, STONE, rough=0.9)
    for sx in (-1.0, 1.0):
        cyl((sx, 1.2, 0.35), 0.35, 0.16, DWOOD, 16, rot=(0, PI / 2, 0))
        cyl((sx, -1.2, 0.35), 0.35, 0.16, DWOOD, 16, rot=(0, PI / 2, 0))


def u_balista():
    for sx in (-0.9, 0.9):
        cyl((sx, -0.7, 0.4), 0.4, 0.16, DWOOD, 16, rot=(0, PI / 2, 0))
        cyl((sx, 0.7, 0.4), 0.4, 0.16, DWOOD, 16, rot=(0, PI / 2, 0))
    box((0, 0, 0.55), (1.5, 2.2, 0.2), WOOD, 0.03)
    beam((0, -0.2, 0.6), (0, 0.2, 1.3), 0.25, DWOOD)
    box((0, 0.2, 1.3), (0.28, 2.6, 0.26), WOOD, 0.04)
    beam((0.0, 1.2, 1.35), (1.7, 0.7, 1.45), 0.2, DWOOD)
    beam((0.0, 1.2, 1.35), (-1.7, 0.7, 1.45), 0.2, DWOOD)
    beam((1.7, 0.7, 1.45), (0, -0.7, 1.45), 0.05, WHITE)
    beam((-1.7, 0.7, 1.45), (0, -0.7, 1.45), 0.05, WHITE)
    beam((0, -0.7, 1.58), (0, 2.1, 1.58), 0.1, DWOOD)
    cone((0, 2.35, 1.58), 0.14, 0.55, STEEL, 12, rot=(-PI / 2, 0, 0), rough=0.3, metal=0.8)
    box((0, -0.7, 1.58), (0.03, 0.3, 0.3), BLUE if GAME else RED, 0)
    if GAME:
        box((0, -0.2, 0.9), (1.5, 1.4, 0.25), BLUE, 0.03)


UNITS = {
    "FanteriaPesante": u_fanteria_pesante, "Picchieri": u_picchieri, "Arcieri": u_arcieri,
    "CavalleriaPesante": u_cavalleria_pesante, "Speciale": u_speciale, "Ariete": u_ariete,
    "Mangano": u_mangano, "Balista": u_balista, "FanteriaLeggera": u_fanteria_leggera,
    "Balestrieri": u_balestrieri, "CavalleriaLeggera": u_cavalleria_leggera, "ArcieriACavallo": u_arcieri_a_cavallo,
}


# ───────────── Edifici ─────────────

def house(c, w, l, h, wall, roof, roofh, over=0.25):
    box((c[0], c[1], c[2] + h / 2), (w, l, h), wall, 0.04, rough=0.85)
    prism_gable((c[0], c[1], c[2] + h), w, l, roofh, roof, over=over)


def flagpole(c, h, col=TEAM, w=1.2):
    beam((c[0], c[1], c[2]), (c[0], c[1], c[2] + h), 0.1, DWOOD)
    poly([(0, 0), (w, -0.05), (w * 0.85, -0.35 * w), (w, -0.7 * w), (0, -0.65 * w)], 0.05, col, 0.0, "XZ", (c[0], c[1], c[2] + h)) if False else None
    poly([(0, 0), (w, 0.1), (w * 0.85, -0.35 * w), (w, -0.7 * w), (0, -0.6 * w)], 0.05, col, 0.0, "XZ", (c[0], c[1], c[2] + h))


def crenels(c, w, l, z, col=STONE, n=5):
    """Merli lungo il perimetro di un rettangolo."""
    for i in range(n):
        t = -0.5 + (i + 0.5) / n
        for sy in (-1, 1):
            box((c[0] + t * w, c[1] + sy * l / 2, z), (w / n * 0.55, 0.28, 0.4), col, 0.02)
        for sx in (-1, 1):
            box((c[0] + sx * w / 2, c[1] + t * l, z), (0.28, l / n * 0.55, 0.4), col, 0.02)


def tower_body(c, w, h, col=STONE, cap=None):
    box((c[0], c[1], c[2] + h / 2), (w, w, h), col, 0.05, rough=0.9)
    box((c[0], c[1], c[2] + h + 0.1), (w * 1.25, w * 1.25, 0.25), DSTONE, 0.03)
    crenels((c[0], c[1]), w * 1.25, w * 1.25, c[2] + h + 0.45, DSTONE, 3)
    box((c[0], c[1] + w / 2 + 0.01, c[2] + h * 0.25), (w * 0.3, 0.06, h * 0.32), DARK, 0.0)
    box((c[0], c[1] + w / 2 + 0.01, c[2] + h * 0.7), (w * 0.12, 0.06, h * 0.18), DARK, 0.0)


def b_municipio():
    box((0, 0, 0.18), (6.0, 5.0, 0.36), DSTONE, 0.05)
    box((0, 0, 1.5), (4.8, 3.6, 2.3), PLASTER, 0.05, rough=0.85)
    prism_gable((0, 0, 2.65), 4.8, 3.6, 1.4, BLUE_D if GAME else (0.62, 0.22, 0.18), over=0.35)
    tower_body((-1.4, -1.6, 0.36), 1.6, 4.0)
    cone((-1.4, -1.6, 5.55), 1.25, 1.7, TEAM, 20)
    flagpole((-1.4, -1.6, 7.0), 1.4, TEAM, 1.3)
    box((0.5, 1.82, 1.0), (1.2, 0.12, 1.7), DWOOD, 0.05)
    cyl((0.5, 1.86, 1.85), 0.6, 0.12, DWOOD, 20, rot=(PI / 2, 0, 0))
    for sx in (-1.4, 2.0):
        box((sx, 1.83, 1.7), (0.6, 0.1, 0.8), (0.2, 0.25, 0.4), 0.03)
    shield_x = 0.5
    kite_shield((shield_x, 2.0, 3.0), 0.35, TEAM)


def b_fattoria():
    box((0, 0, 0.08), (6.0, 6.0, 0.16), (0.42, 0.3, 0.16), 0.02, rough=1)
    for i in range(6):
        box((-2.4 + i * 0.96, 0.2, 0.2), (0.6, 5.0, 0.1), (0.9, 0.78, 0.3), 0.04, rough=1)
    house((1.0, -2.0, 0.16), 2.4, 2.0, 1.2, PLASTER, THATCH, 1.0, 0.3)
    box((1.0, -0.97, 0.9), (0.55, 0.06, 0.9), DWOOD, 0.02)
    for i, (x, y) in enumerate([(-1.8, -2.1), (-2.5, -1.5), (-1.3, -1.4)]):
        cyl((x, y, 0.55), 0.55, 0.8, THATCH, 18, r2=0.5, rough=1)
        cyl((x, y, 1.0), 0.5, 0.06, (0.55, 0.45, 0.2), 18, rough=1)


def b_segheria():
    box((0, 0, 0.1), (6.0, 6.0, 0.2), (0.38, 0.3, 0.2), 0.02, rough=1)
    box((-0.6, -0.8, 0.9), (3.4, 2.6, 1.6), WOOD, 0.04, rough=0.9)
    prism_gable((-0.6, -0.8, 1.7), 3.4, 2.6, 1.2, DWOOD, over=0.3)
    box((-0.6, 0.55, 0.7), (1.2, 0.1, 1.3), DARK, 0)
    for k in range(3):
        for j in range(3 - k):
            cyl((1.6 + (j - (2 - k) / 2) * 0.62, 1.3, 0.32 + k * 0.53), 0.3, 2.6, (0.55, 0.37, 0.2), 14, rot=(PI / 2, 0, 0.0), rough=0.9)
    cyl((-0.6, 0.75, 1.2), 0.75, 0.07, STEEL, 28, rot=(PI / 2, 0, 0), rough=0.3, metal=0.9)
    cyl((-0.6, 0.78, 1.2), 0.15, 0.1, DSTEEL, 12, rot=(PI / 2, 0, 0))
    cyl((2.3, -2.0, 0.9), 0.25, 1.8, (0.45, 0.3, 0.16), 12, rot=(0.1, 0.2, 0))


def b_miniera():
    cone((0, -0.3, 1.5), 3.2, 3.0, (0.45, 0.38, 0.32), 9, rough=1)
    cone((-1.6, 0.4, 0.8), 1.5, 1.6, (0.55, 0.47, 0.4), 8, rough=1)
    cone((1.7, 0.0, 0.7), 1.3, 1.4, (0.52, 0.44, 0.37), 7, rough=1)
    box((0, 1.65, 0.85), (1.5, 0.35, 1.7), DARK, 0.0)
    box((-0.95, 1.8, 0.95), (0.25, 0.3, 1.8), DWOOD, 0.03)
    box((0.95, 1.8, 0.95), (0.25, 0.3, 1.8), DWOOD, 0.03)
    box((0, 1.8, 1.85), (2.4, 0.3, 0.25), DWOOD, 0.03)
    for p in [(1.6, 1.7, 0.2), (2.0, 1.4, 0.15), (1.3, 2.1, 0.15), (-2.0, 1.9, 0.2), (-1.5, 2.2, 0.15)]:
        sphere(p, 0.28, GOLD, (1, 1, 0.8), 0.3, 0.8)
    box((2.3, 2.3, 0.65), (0.9, 1.2, 0.5), DWOOD, 0.03)
    for sy in (-0.4, 0.4):
        cyl((2.3 + 0.55, 2.3 + sy, 0.3), 0.28, 0.1, DARK, 12, rot=(0, PI / 2, 0))
        cyl((2.3 - 0.55, 2.3 + sy, 0.3), 0.28, 0.1, DARK, 12, rot=(0, PI / 2, 0))
    sphere((2.3, 2.3, 1.0), 0.4, GOLD, (1.2, 1.2, 0.7), 0.3, 0.8)


def b_torre():
    cyl((0, 0, 0.3), 1.9, 0.6, DSTONE, 8, bevel=0.03)
    tower_body((0, 0, 0.6), 2.4, 5.4, STONE)
    for sx in (-1, 1):
        for sy in (-1, 1):
            pass
    flagpole((0, 0, 6.6), 1.6, TEAM, 1.0)


def b_castello():
    box((0, 0, 0.2), (7.2, 7.2, 0.4), DSTONE, 0.05)
    box((0, 0, 1.4), (4.4, 4.4, 2.4), STONE, 0.05, rough=0.9)
    box((0, 0, 3.0), (5.0, 5.0, 0.35), DSTONE, 0.03)
    crenels((0, 0), 5.0, 5.0, 3.4, DSTONE, 5)
    tower_body((0, 0, 3.2), 2.2, 2.4, STONE)
    for sx in (-2.7, 2.7):
        for sy in (-2.7, 2.7):
            cyl((sx, sy, 2.0), 1.0, 3.2, STONE, 14, rough=0.9, bevel=0.0)
            cyl((sx, sy, 3.75), 1.25, 0.3, DSTONE, 14)
            cone((sx, sy, 4.7), 1.2, 1.6, TEAM, 14)
    box((0, -2.22, 1.1), (1.3, 0.2, 1.8), DWOOD, 0.05)
    flagpole((0, 0, 5.9), 1.6, TEAM, 1.2)


def b_muro():
    box((0, 0, 0.9), (7.0, 1.6, 1.8), STONE, 0.05, rough=0.95)
    box((0, 0, 1.95), (7.2, 1.9, 0.25), DSTONE, 0.03)
    for i in range(6):
        box((-3.0 + i * 1.2, -0.7, 2.3), (0.7, 0.4, 0.5), DSTONE, 0.03)
        box((-3.0 + i * 1.2, 0.7, 2.3), (0.7, 0.4, 0.5), DSTONE, 0.03)
    for i in range(7):
        box((-3.0 + i, 0.82, 1.0), (0.04, 0.04, 1.6), DSTONE, 0)
    box((0, 0.82, 0.85), (1.3, 0.1, 1.5), DWOOD, 0.04)


def b_fabbro():
    box((0, 0, 0.1), (6.0, 6.0, 0.2), (0.4, 0.34, 0.26), 0.02, rough=1)
    house((-0.4, -0.5, 0.2), 3.6, 3.0, 1.9, STONE, (0.34, 0.26, 0.24), 1.3, 0.3)
    box((1.0, -1.0, 3.0), (0.7, 0.7, 2.2), DSTONE, 0.04)
    cone((1.0, -1.0, 4.35), 0.45, 0.3, DARK, 10)
    box((-0.4, 1.02, 1.0), (1.4, 0.1, 1.5), DARK, 0)
    # incudine
    box((1.9, 2.1, 0.5), (0.9, 0.7, 0.6), DWOOD, 0.05)
    box((1.9, 2.1, 1.0), (1.1, 0.5, 0.35), DSTEEL, 0.05, rough=0.35, metal=0.9)
    cone((2.65, 2.1, 1.0), 0.22, 0.45, DSTEEL, 8, rot=(0, -PI / 2, 0), rough=0.35, metal=0.9)
    box((1.9, 2.1, 1.3), (0.5, 0.4, 0.25), DSTEEL, 0.04, rough=0.35, metal=0.9)
    sphere((-2.0, 2.2, 0.3), 0.3, (0.9, 0.35, 0.1), (1, 1, 0.7))


def b_caserma():
    box((0, 0, 0.1), (6.4, 5.6, 0.2), DSTONE, 0.03)
    house((0, -0.2, 0.2), 5.2, 3.4, 1.9, PLASTER, BLUE_D if GAME else (0.62, 0.22, 0.18), 1.4, 0.35)
    box((0, 1.53, 1.0), (1.2, 0.1, 1.6), DWOOD, 0.05)
    flagpole((-2.3, 1.6, 0.2), 3.6, TEAM, 1.0)
    for i in range(3):
        beam((1.9 + i * 0.28, 2.4, 0.3), (2.0 + i * 0.28, 2.3, 2.3), 0.07, WOOD)
        cone((2.0 + i * 0.28, 2.3, 2.45), 0.09, 0.3, STEEL, 8, rough=0.3, metal=0.8)
    round_shield((-0.9, 1.57, 1.8), 0.4, TEAM, rot=(PI / 2, 0, 0))
    round_shield((0.9, 1.57, 1.8), 0.4, RED, rot=(PI / 2, 0, 0))


def b_granaio():
    box((0, 0, 0.1), (6.0, 6.0, 0.2), (0.4, 0.3, 0.2), 0.02, rough=1)
    house((0, 0, 0.2), 4.4, 4.6, 2.4, (0.62, 0.34, 0.2), (0.42, 0.18, 0.14), 1.9, 0.35)
    box((0, 2.32, 1.35), (1.8, 0.1, 2.1), DWOOD, 0.04)
    box((0, 2.35, 1.35), (0.06, 0.08, 2.1), (0.2, 0.12, 0.06), 0)
    for p in [(2.7, 2.1, 0.55), (3.1, 1.4, 0.5), (2.5, 1.5, 0.5)]:
        sphere(p, 0.5, (0.85, 0.75, 0.5), (1, 1, 1.15), 0.95)
    for p in [(-2.7, 2.3, 0.4), (-2.9, 1.6, 0.4)]:
        cyl(p, 0.35, 0.8, THATCH, 14, r2=0.3, rough=1)


def b_tiro_con_arco():
    box((0, 0, 0.1), (6.4, 6.0, 0.2), (0.36, 0.42, 0.24), 0.02, rough=1)
    house((-1.2, -1.2, 0.2), 3.4, 2.4, 1.6, WOOD, (0.28, 0.4, 0.22), 1.2, 0.3)
    box((-1.2, 0.02, 0.9), (1.0, 0.1, 1.3), DARK, 0)
    # bersaglio
    for i, (r, c) in enumerate([(1.0, WHITE), (0.78, DARK), (0.56, BLUE), (0.34, RED), (0.14, GOLD)]):
        cyl((2.0, 2.2, 1.7 + 0.0), r, 0.1 + i * 0.03, c, 28, rot=(PI / 2 - 0.15, 0, 0))
    beam((1.4, 2.1, 0.0), (2.0, 2.2, 1.0), 0.14, DWOOD)
    beam((2.6, 2.1, 0.0), (2.0, 2.2, 1.0), 0.14, DWOOD)
    beam((2.0, 2.3, 1.7), (1.9, 1.0, 1.9), 0.04, DWOOD)  # frecce nel bersaglio
    cone((1.85, 0.8, 1.92), 0.06, 0.3, STEEL, 8, rot=(PI / 2, 0, 0))
    bow((-3.0, 1.8, 1.3), 0.9, rot=(0, 0, 0.3), arrow=False)


def b_scuderia():
    box((0, 0, 0.1), (6.4, 6.0, 0.2), (0.4, 0.34, 0.2), 0.02, rough=1)
    house((0, -0.8, 0.2), 5.2, 3.6, 1.7, (0.72, 0.52, 0.34), (0.5, 0.26, 0.2), 1.5, 0.35)
    box((0, 1.03, 0.9), (2.4, 0.1, 1.5), DARK, 0)
    box((-1.2, 1.1, 0.9), (0.1, 0.12, 1.5), DWOOD, 0)
    box((1.2, 1.1, 0.9), (0.1, 0.12, 1.5), DWOOD, 0)
    # recinto + testa di cavallo
    for i in range(5):
        beam((-2.4 + i * 1.2, 2.5, 0.0), (-2.4 + i * 1.2, 2.5, 1.2), 0.12, DWOOD)
    beam((-2.4, 2.5, 0.5), (2.4, 2.5, 0.5), 0.1, WOOD)
    beam((-2.4, 2.5, 1.0), (2.4, 2.5, 1.0), 0.1, WOOD)
    sphere((0.0, 2.2, 1.55), 0.3, (0.55, 0.36, 0.22), (0.8, 1.4, 1.0))
    beam((0.0, 2.0, 1.2), (0.0, 2.25, 1.8), 0.28, (0.55, 0.36, 0.22))


def b_laboratorio():
    box((0, 0, 0.1), (6.4, 6.0, 0.2), (0.4, 0.34, 0.24), 0.02, rough=1)
    house((-0.6, -0.8, 0.2), 4.4, 3.2, 1.8, WOOD, DWOOD, 1.2, 0.3)
    box((-0.6, 0.82, 0.9), (1.8, 0.1, 1.5), DARK, 0)
    # ingranaggio e ariete in miniatura
    with Rec() as r:
        cyl((0, 0, 0), 0.9, 0.2, DSTEEL, 24, rot=(PI / 2, 0, 0), rough=0.35, metal=0.9)
        for i in range(8):
            a = i * PI / 4
            box((math.cos(a) * 1.0, 0, math.sin(a) * 1.0), (0.3, 0.2, 0.3), DSTEEL, 0.02, rot=(0, -a, 0), rough=0.35, metal=0.9)
        cyl((0, 0.05, 0), 0.25, 0.3, DARK, 14, rot=(PI / 2, 0, 0))
    group(r.get(), (2.2, 2.5, 1.3), (0, 0, 0), 0.8)
    cyl((2.0, -0.2, 1.0), 0.18, 3.0, DWOOD, 12, rot=(PI / 2, 0, 0))
    cone((2.0, 1.4, 1.0), 0.2, 0.4, STEEL, 10, rot=(-PI / 2, 0, 0))
    for sy in (-1.0, 0.6):
        beam((1.7, sy, 0), (1.9, sy, 1.9), 0.1, WOOD)
        beam((2.3, sy, 0), (2.1, sy, 1.9), 0.1, WOOD)


def b_universita():
    box((0, 0, 0.18), (6.6, 5.4, 0.36), DSTONE, 0.04)
    box((0, 0, 1.6), (5.2, 3.8, 2.5), PLASTER, 0.04, rough=0.85)
    prism_gable((0, 0, 2.85), 5.4, 3.9, 1.1, (0.28, 0.32, 0.55), over=0.3)
    for i in range(5):
        cyl((-2.2 + i * 1.1, 2.05, 1.6), 0.22, 2.4, WHITE, 14, bevel=0.0, rough=0.5)
    box((0, 2.05, 2.95), (5.4, 0.5, 0.2), WHITE, 0.03)
    sphere((0, -0.4, 3.9), 1.1, (0.3, 0.42, 0.78), (1, 1, 0.85), 0.35, 0.3)
    cyl((0, -0.4, 4.9), 0.07, 0.8, GOLD, 8)
    sphere((0, -0.4, 5.35), 0.14, GOLD)
    box((0, 1.93, 1.0), (1.0, 0.1, 1.6), DWOOD, 0.04)


BUILDINGS = {
    "Municipio": b_municipio, "Fattoria": b_fattoria, "Segheria": b_segheria, "Miniera": b_miniera,
    "Torre": b_torre, "Castello": b_castello, "Muro": b_muro, "Fabbro": b_fabbro, "Caserma": b_caserma,
    "Granaio": b_granaio, "TiroConArco": b_tiro_con_arco, "Scuderia": b_scuderia,
    "LaboratorioAssedio": b_laboratorio, "Universita": b_universita,
}


# ───────────── Simboli ─────────────

def arrow_flat(x0, x1, z, th=0.5, head=0.9, col=WHITE, depth=0.2):
    d = 1 if x1 > x0 else -1
    xs = x1 - d * head
    poly([(x0, z - th / 2), (xs, z - th / 2), (xs, z - head * 0.75), (x1, z), (xs, z + head * 0.75), (xs, z + th / 2), (x0, z + th / 2)], depth, col, 0.03, "XZ")


def arc_arrow(radius=1.0, a0=20, a1=300, th=0.34, col=GOLD, head=0.55, depth=0.2):
    n = 18
    outer, inner = [], []
    for i in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        outer.append((math.cos(a) * (radius + th / 2), math.sin(a) * (radius + th / 2)))
        inner.append((math.cos(a) * (radius - th / 2), math.sin(a) * (radius - th / 2)))
    poly(outer + inner[::-1], depth, col, 0.03, "XZ")
    pts = [((o[0] + i[0]) / 2, (o[1] + i[1]) / 2) for o, i in zip(outer, inner)]
    ae = math.radians(a1)
    tx, tz = -math.sin(ae), math.cos(ae)
    nx, nz = math.cos(ae), math.sin(ae)
    ex, ez = pts[-1]
    poly([(ex + nx * head, ez + nz * head), (ex - nx * head, ez - nz * head), (ex + tx * head * 1.4, ez + tz * head * 1.4)], depth, col, 0.02, "XZ")


def pawn(x, y, col=TEAM, s=1.0):
    cone((x, y, 0.45 * s), 0.34 * s, 0.9 * s, col, 14)
    sphere((x, y, 1.0 * s), 0.24 * s, SKIN)


def s_hold():
    kite_shield((0, 0, 0), 1.3, TEAM)
    cyl((0, 0.22, -0.2), 0.14, 1.0, GOLD, 12, rot=(0, 0, 0)) if False else None


def s_stop():
    cyl((0, 0, 0), 1.05, 0.28, (0.7, 0.1, 0.08), 8, rot=(PI / 2, 0, PI / 8), bevel=0.04)
    cyl((0, 0.05, 0), 0.9, 0.3, (0.82, 0.16, 0.12), 8, rot=(PI / 2, 0, PI / 8))
    box((0, 0.3, 0), (1.15, 0.12, 0.28), WHITE, 0.04)


def s_merge():
    arrow_flat(-1.6, -0.25, 0.0, 0.42, 0.7, (0.55, 0.78, 1.0))
    arrow_flat(1.6, 0.25, 0.0, 0.42, 0.7, (0.55, 0.78, 1.0))
    sphere((0, 0, 0), 0.32, WHITE)


def s_fmt(kind):
    pos = []
    if kind == "linea":
        pos = [(-1.8 + i * 0.9, y) for i in range(5) for y in (-0.5, 0.5)]
    elif kind == "colonna":
        pos = [(x, -1.8 + j * 0.9) for j in range(5) for x in (-0.5, 0.5)]
    elif kind == "quadrato":
        for i in range(4):
            for j in range(4):
                if i in (0, 3) or j in (0, 3):
                    pos.append((-1.35 + i * 0.9, -1.35 + j * 0.9))
    elif kind == "cuneo":
        for row in range(4):
            for k in range(row + 1):
                pos.append((-0.5 * row + k * 1.0, -1.4 + row * 0.9))
        pos = [(x, -y) for x, y in pos]
    else:
        rnd = random.Random(5)
        pos = [(-1.6 + (i % 4) * 1.1 + rnd.uniform(-0.3, 0.3), -1.4 + (i // 4) * 1.1 + rnd.uniform(-0.3, 0.3)) for i in range(11)]
    for x, y in pos:
        pawn(x, y, TEAM, 0.95)


def s_group():
    for i in range(5):
        a = i * 2 * PI / 5 + 0.3
        pawn(math.cos(a) * 1.0, math.sin(a) * 1.0, TEAM, 0.95)
    cyl((0, 0, 0.03), 1.75, 0.06, GOLD, 40, rough=0.4, metal=0.5)
    cyl((0, 0, 0.05), 1.45, 0.06, (0.18, 0.2, 0.26), 40)


def s_undo():
    arc_arrow(1.0, 20, 250, 0.34, GOLD, 0.6)


def s_clear():
    cyl((0, 0, 0), 0.8, 1.7, STEEL, 20, r2=0.62, bevel=0.0, rough=0.4, metal=0.7)
    cyl((0, 0, 1.0), 0.95, 0.18, DSTEEL, 22, rough=0.4, metal=0.7)
    box((0, 0, 1.25), (0.5, 0.2, 0.18), DSTEEL, 0.04)
    for sx in (-0.38, 0, 0.38):
        box((sx, 0.55, -0.05), (0.1, 0.1, 1.2), DSTEEL, 0.02)


def s_auto():
    arc_arrow(0.95, 20, 160, 0.3, GREEN, 0.5)
    arc_arrow(0.95, 200, 340, 0.3, GREEN, 0.5)


def s_tier():
    poly([(0, 1.5), (1.4, 0.0), (0.55, 0.0), (0.55, -1.2), (-0.55, -1.2), (-0.55, 0.0), (-1.4, 0.0)], 0.3, GOLD, 0.05, "XZ", rough=0.35, metal=0.7)


def s_upg():
    for dz in (0.55, -0.35):
        poly([(0, 0.75 + dz), (1.2, -0.25 + dz), (0.78, -0.55 + dz), (0, 0.1 + dz), (-0.78, -0.55 + dz), (-1.2, -0.25 + dz)], 0.24, GREEN, 0.04, "XZ")


def s_rally():
    cone((0, 0, 0.2), 0.8, 0.5, DSTONE, 12, rough=1)
    flagpole((0, 0, 0.3), 2.6, TEAM, 1.7)


def s_rallyoff():
    cone((0, 0, 0.2), 0.8, 0.5, DSTONE, 12, rough=1)
    flagpole((0, 0, 0.3), 2.6, (0.5, 0.52, 0.58), 1.7)
    beam((-1.3, 0.5, 0.2), (1.3, 0.5, 2.8), 0.28, (0.9, 0.2, 0.18))
    beam((1.3, 0.5, 0.2), (-1.3, 0.5, 2.8), 0.28, (0.9, 0.2, 0.18))


def s_demolish():
    with Rec() as r:
        beam((0, 0, -1.0), (0, 0, 1.0), 0.22, WOOD)
        box((0, 0, 1.2), (1.5, 0.7, 0.75), DSTEEL, 0.07, rough=0.35, metal=0.9)
        box((0.0, 0.0, 1.2), (0.3, 0.74, 0.8), STEEL, 0.03, rough=0.3, metal=0.9)
    group(r.get(), (0, 0, 0), (0, -0.7, 0))
    for p in [(-1.4, 0.3, -1.2), (1.4, 0.3, -1.0), (0.0, 0.4, -1.5)]:
        box(p, (0.35, 0.3, 0.3), DSTONE, 0.04, rot=(0.3, 0.4, 0.2))


def res_wheat():
    """Covone di grano legato con lo spago: fascio di steli che si apre in basso e in alto, spighe grandi a ventaglio."""
    straw, straw_d, ear, ear_d = (0.90, 0.74, 0.36), (0.78, 0.60, 0.26), (0.96, 0.80, 0.38), (0.86, 0.64, 0.24)
    with Rec() as r:
        cyl((0, 0, -0.75), 0.5, 0.9, straw_d, 16, r2=0.28, rough=0.9)
        cyl((0, 0, 0.2), 0.28, 0.75, straw, 16, r2=0.42, rough=0.9)
        n = 7
        for i in range(n):
            a = i * 2 * PI / n + 0.2
            dx, dy = math.cos(a), math.sin(a)
            lean = 0.45 + 0.1 * (i % 3)
            base = (dx * 0.3, dy * 0.3, 0.5)
            tip = (dx * (0.3 + lean), dy * (0.3 + lean), 1.35 - 0.1 * (i % 2))
            beam(base, tip, 0.11, straw, 6, rough=0.9)
            ax = (tip[0] - base[0], tip[1] - base[1], tip[2] - base[2])
            l = math.sqrt(sum(v * v for v in ax)); ax = tuple(v / l for v in ax)
            c = (tip[0] + ax[0] * 0.32, tip[1] + ax[1] * 0.32, tip[2] + ax[2] * 0.32)
            o = sphere((0, 0, 0), 0.22, ear if i % 2 else ear_d, (0.75, 0.75, 1.9), 0.7)
            group([o], c, tuple(Vector((0, 0, 1)).rotation_difference(Vector(ax)).to_euler()))
        sphere((0, 0, 1.45), 0.22, ear, (0.75, 0.75, 1.9), 0.7)
        cyl((0, 0, -0.08), 0.27, 0.16, (0.55, 0.36, 0.18), 20, rough=0.9)
    return r.get()


def res_logs():
    """Catasta di tre tronchi: corteccia bruna, testate chiare con il midollo scuro."""
    bark, bark_d = (0.24, 0.12, 0.05), (0.19, 0.10, 0.04)
    heart, pith = (0.90, 0.72, 0.46), (0.70, 0.50, 0.28)
    with Rec() as r:
        for (x, z, rad, ln, col) in ((-0.46, 0.0, 0.44, 2.0, bark), (0.46, 0.0, 0.44, 2.1, bark_d), (0.0, 0.78, 0.44, 1.9, bark)):
            cyl((x, 0, z + 0.44), rad, ln, col, 14, rot=(PI / 2, 0, 0), rough=0.95)
            for sgn in (-1, 1):
                y = sgn * ln / 2
                cyl((x, y, z + 0.44), rad * 0.84, 0.05, heart, 18, rot=(PI / 2, 0, 0), rough=0.9)
                cyl((x, y + sgn * 0.02, z + 0.44), rad * 0.22, 0.05, pith, 12, rot=(PI / 2, 0, 0), rough=0.9)
    return r.get()


def _coin(c, rot=(0, 0, 0), scale=1.0):
    with Rec() as r:
        cyl((0, 0, 0), 0.6, 0.14, (0.86, 0.64, 0.16), 32, rough=0.28, metal=1.0)
        cyl((0, 0, 0.02), 0.5, 0.14, (0.98, 0.80, 0.30), 32, rough=0.22, metal=1.0)
        box((0, 0, 0.09), (0.12, 0.42, 0.03), (0.86, 0.64, 0.16), 0.0, rough=0.3, metal=1.0)
        box((0, 0.06, 0.09), (0.34, 0.1, 0.03), (0.86, 0.64, 0.16), 0.0, rough=0.3, metal=1.0)
    group(r.get(), c, rot, scale)
    return r.get()


def res_gold():
    """Pila di monete d'oro con il bordo rilevato, una moneta appoggiata in piedi e due sparse."""
    with Rec() as r:
        for i in range(11):
            _coin((-0.42 + 0.04 * math.sin(i * 1.7), -0.2 + 0.03 * math.cos(i * 2.3), 0.07 + i * 0.15), (0, 0, i * 0.4))
        for i in range(7):
            _coin((0.5 + 0.04 * math.sin(i * 2.1), -0.35, 0.07 + i * 0.15), (0, 0, i * 0.5))
        _coin((0.05, 0.6, 0.78), (-(PI / 2 - 0.15), 0, 0.1), 1.3)  # moneta in piedi davanti, con il volto ben visibile
    return r.get()


def res_icon(k):
    objs = RES[k]()
    group(objs, (0, 0, 0), (0, 0, 0), 1.0)


RES = {"f": res_wheat, "l": res_logs, "o": res_gold}


def s_trade(a, b):
    for key, x in ((a, -1.5), (b, 1.5)):
        objs = RES[key]()
        group(objs, (x, 0, 0.4), (0, 0, 0), {"f": 1.25, "l": 0.95, "o": 1.0}[key])
    arrow_flat(-1.0, 1.0, -0.55, 0.3, 0.55, WHITE, 0.16)


def s_up(n):
    if n == 0:
        sword((0, 0, -0.8), 1.35, rot=(0, 0.6, 0))
        return
    if n == 1:
        bow((0, 0, 0), 1.45, rot=(0, 0, 0), arrow=True)
        return
    kite_shield((0, 0, 0.0), 1.15, TEAM)
    if n == 2:
        group(_sword_obj(), (0.7, 0.35, -0.7), (0, 0.5, 0), 0.9)
    elif n == 3:
        group(_horseshoe_obj(), (0.0, 0.3, 0.2), (0, 0, 0), 0.55)
    else:
        bow((0.0, 0.3, 0.1), 0.85, rot=(0, 0, 0), arrow=True)


def _sword_obj():
    return sword((0, 0, 0), 1.0)


def _horseshoe_obj():
    with Rec() as r:
        n = 20
        outer, inner = [], []
        for i in range(n + 1):
            a = math.radians(-50 + 280 * i / n) - PI / 2
            outer.append((math.cos(a) * 1.05, math.sin(a) * 1.05))
            inner.append((math.cos(a) * 0.62, math.sin(a) * 0.62))
        poly(outer + inner[::-1], 0.26, (0.78, 0.8, 0.86), 0.04, "XZ", (0, 0, 0), 0.3, 0.9)
        for i in range(2, n - 1, 3):
            a = math.radians(-50 + 280 * i / n) - PI / 2
            sphere((math.cos(a) * 0.835, 0.14, math.sin(a) * 0.835), 0.07, DARK)
    return r.get()


def t_tower():
    tower_body((0, 0, 0), 1.6, 2.4, STONE)
    flagpole((0, 0, 3.0), 1.2, TEAM, 0.9)


def t_gear():
    cyl((0, 0, 0), 0.9, 0.35, DSTEEL, 28, rot=(PI / 2, 0, 0), rough=0.3, metal=0.9)
    for i in range(10):
        a = i * 2 * PI / 10
        box((math.cos(a) * 1.0, 0, math.sin(a) * 1.0), (0.38, 0.35, 0.38), DSTEEL, 0.03, rot=(0, -a, 0), rough=0.3, metal=0.9)
    cyl((0, 0.05, 0), 0.38, 0.4, DARK, 18, rot=(PI / 2, 0, 0))


def t_flask():
    sphere((0, 0, 0), 0.97, (0.25, 0.78, 0.4), (1, 1, 1), 0.15)
    cyl((0, 0, 1.0), 0.3, 0.9, (0.62, 0.8, 0.95), 16, rough=0.1)
    cyl((0, 0, 1.5), 0.4, 0.16, (0.62, 0.8, 0.95), 16)
    cyl((0, 0, 1.72), 0.24, 0.34, WOOD, 12)
    for p in [(0.35, 0.8, 0.3), (-0.35, 0.78, -0.3), (0.05, 0.9, -0.55)]:
        sphere(p, 0.13, (0.75, 1.0, 0.8))


def t_wheat():
    objs = res_wheat()
    group(objs, (0, 0, -0.2), (0, 0, 0), 1.4)


def t_sword():
    sword((0, 0, -1.0), 1.5, rot=(0, 0.6, 0))


def t_bow():
    bow((0, 0, 0), 1.5, arrow=True)


def t_horseshoe():
    _horseshoe_obj()


def t_march():
    for i in range(3):
        x = -1.2 + i * 1.0
        poly([(x, 1.0), (x + 0.8, 0.0), (x, -1.0), (x - 0.38, -1.0), (x + 0.42, 0.0), (x - 0.38, 1.0)], 0.22, GOLD, 0.03, "XZ", rough=0.4, metal=0.5)


def t_flag():
    # carroccio: carro con stendardo
    box((0, 0, 0.55), (2.4, 1.5, 0.3), WOOD, 0.04)
    for sx in (-1.0, 1.0):
        cyl((sx, 0.0, 0.4), 0.45, 0.14, DWOOD, 18, rot=(0, PI / 2, 0))
    beam((0, 0, 0.6), (0, 0, 3.4), 0.12, DWOOD)
    poly([(0, 0), (1.5, 0.1), (1.25, -0.6), (1.5, -1.2), (0, -1.1)], 0.05, RED, 0.0, "XZ", (0, 0, 3.4))
    sphere((0, 0, 3.5), 0.14, GOLD)


def t_coin():
    objs = res_gold()
    group(objs, (0, 0, -0.5), (0, 0, 0), 1.6)


def t_cross():
    cyl((0, -0.05, 0), 1.45, 0.14, WHITE, 28, rot=(PI / 2, 0, 0))
    a, b = 0.42, 1.05
    poly([(-a, b), (a, b), (a, a), (b, a), (b, -a), (a, -a), (a, -b), (-a, -b), (-a, -a), (-b, -a), (-b, a), (-a, a)], 0.24, (0.85, 0.15, 0.13), 0.05, "XZ", (0, 0.1, 0))


def t_scroll():
    box((0, 0, 0), (2.0, 0.06, 2.4), (0.93, 0.87, 0.7), 0.01, rough=0.9)
    for sz in (1.2, -1.2):
        cyl((0, 0, sz), 0.26, 2.3, (0.85, 0.74, 0.5), 18, rot=(0, PI / 2, 0), rough=0.9)
        cyl((1.18, 0, sz), 0.32, 0.12, WOOD, 14, rot=(0, PI / 2, 0))
        cyl((-1.18, 0, sz), 0.32, 0.12, WOOD, 14, rot=(0, PI / 2, 0))
    for i in range(4):
        box((0, 0.05, 0.6 - i * 0.4), (1.4, 0.03, 0.08), (0.35, 0.28, 0.2), 0)
    sphere((0.7, 0.1, -0.7), 0.22, RED, (1, 0.5, 1))


# ───────────── Catalogo ─────────────

ICONS = []  # (nome, funzione, vista, margine)
for k, f in UNITS.items():
    ICONS.append(("unit_" + k, f, "iso", 1.12))
# Edifici e pulsanti "Costruisci": disegni dedicati in bld_icons.py (sagoma propria + oggetto della funzione in primo piano),
# inquadrati stretti perché riempiano il riquadro. Le vecchie funzioni b_* qui sopra restano solo come riferimento.
for k, f in bi.BUILDINGS.items():
    ICONS.append(("bld_" + k, f, "tight", 1.04))
for k, f in bi.BUILD_MENU.items():
    ICONS.append((k, f, "tight_front", 1.04))
ICONS += [
    ("hold", s_hold, "front", 1.15), ("stop", s_stop, "front", 1.15), ("merge", s_merge, "front", 1.15),
    ("group", s_group, "iso", 1.12), ("undo", s_undo, "front", 1.15), ("clear", s_clear, "front", 1.15),
    ("auto", s_auto, "front", 1.15), ("tier", s_tier, "front", 1.15), ("upg", s_upg, "front", 1.15),
    ("rally", s_rally, "front", 1.12), ("rallyoff", s_rallyoff, "front", 1.12), ("demolish", s_demolish, "front", 1.15),
]
for k in ("linea", "colonna", "quadrato", "cuneo", "sparso"):
    ICONS.append(("fmt_" + k, (lambda k=k: s_fmt(k)), "iso", 1.12))
for k in "flo":
    ICONS.append(("res_" + k, (lambda k=k: res_icon(k)), "front", 1.02))
for a, b in (("f", "l"), ("l", "o"), ("o", "f")):
    ICONS.append(("trade_%s_%s" % (a, b), (lambda a=a, b=b: s_trade(a, b)), "front", 1.12))
for n in range(5):
    ICONS.append(("up_%d" % n, (lambda n=n: s_up(n)), "front", 1.15))
for k, f in (("tower", t_tower), ("gear", t_gear), ("flask", t_flask), ("wheat", t_wheat), ("sword", t_sword), ("bow", t_bow),
             ("horseshoe", t_horseshoe), ("march", t_march), ("flag", t_flag), ("coin", t_coin), ("cross", t_cross), ("scroll", t_scroll)):
    ICONS.append(("tech_" + k, f, "front", 1.15))


def main():
    out = sys.argv[1]
    flt = sys.argv[2:]
    os.makedirs(out, exist_ok=True)
    for name, fn, view, margin in ICONS:
        if flt and not any(f in name for f in flt):
            continue
        lib.reset()
        setup_scene(res=160, samples=40)
        random.seed(1)
        if view.startswith("tight"):
            bpy.context.scene.cycles.samples = 64
            bpy.context.scene.cycles.use_denoising = True
        fn()
        if view == "tight":
            bi.frame_tight(os.path.join(out, name + ".png"), margin)
        elif view == "tight_front":
            bi.frame_tight(os.path.join(out, name + ".png"), margin, (0.22, 1.0, 0.30))
        else:
            frame_and_render(os.path.join(out, name + ".png"), view, margin)
        print("ok", name, flush=True)


if __name__ == "__main__":
    main()
