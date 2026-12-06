"""Esporta i modelli di gioco (unità, edifici, alberi, giacimenti, stendardo) da Blender nel formato .vxm del gioco.

Uso:  python export_models.py <cartella_uscita> [filtro ...]

Formato .vxm (little-endian): "VXM1", int32 numero di vertici, poi per ogni vertice (triangoli non indicizzati)
  3 float posizione, 3 float normale, 4 byte colore RGBA.
Assi del gioco: Y in alto, fronte +Z (da Blender: x' = -x, y' = z, z' = y: è una rotazione, la chiralità resta).
Colore di squadra: i materiali BLUE/BLUE_D dei modelli diventano alfa = 250 con R = luminosità (255 / 140);
il gioco li sostituisce con il colore della squadra.
"""
import math
import os
import random
import struct
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
import lib
from lib import *  # noqa
import make_icons as mi

# Dettaglio basso: ogni soldato del gioco è una piccola mesh, ce ne sono centinaia a schermo.
lib.SEG, lib.RING, lib.MAXV, lib.BEVEL = 8, 5, 8, False
mi.GAME = True

NOMINAL = {  # raggio nominale degli edifici nel gioco (WorldView.NominalRadius)
    "Municipio": 14.3, "Castello": 13.5, "Torre": 4.4, "Muro": 3.2, "Fattoria": 3.6, "Segheria": 4.0, "Miniera": 4.6,
    "Fabbro": 5.2, "Caserma": 6.5, "Granaio": 6.0, "TiroConArco": 6.0, "Scuderia": 7.0, "LaboratorioAssedio": 6.8, "Universita": 8.0,
}


def srgb(c):
    return 12.92 * c if c <= 0.0031308 else 1.055 * (c ** (1 / 2.4)) - 0.055


def near(a, b, tol=0.004):
    return all(abs(x - y) < tol for x, y in zip(a, b))


def slot_color(mat):
    """(r, g, b, a) in byte per un materiale."""
    if mat is None:
        return (200, 200, 200, 255)
    b = mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value
    col = (b[0], b[1], b[2])
    if near(col, BLUE):
        return (255, 0, 255, 250)
    if near(col, BLUE_D):
        return (140, 0, 140, 250)
    # i colori sono già pensati come sRGB per la vista del gioco (la sua illuminazione è più forte di quella di Blender)
    return (int(round(col[0] * 255)), int(round(col[1] * 255)), int(round(col[2] * 255)), 255)


def collect():
    """Triangoli di tutta la scena, in coordinate Blender: lista di (pos[3], nor[3], rgba[4]) per vertice."""
    verts = []
    dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if o.type != "MESH":
            continue
        oe = o.evaluated_get(dg)
        me = oe.to_mesh()
        mw = o.matrix_world
        nm = mw.to_3x3().inverted_safe().transposed()
        cols = [slot_color(s.material) for s in o.material_slots]
        if not cols:
            cols = [(200, 200, 200, 255)]
        normals = me.corner_normals
        for p in me.polygons:
            li = list(p.loop_indices)
            col = cols[min(p.material_index, len(cols) - 1)]
            for k in range(1, len(li) - 1):
                for l in (li[0], li[k], li[k + 1]):
                    v = mw @ me.vertices[me.loops[l].vertex_index].co
                    n = (nm @ normals[l].vector).normalized()
                    verts.append(((v.x, v.y, v.z), (n.x, n.y, n.z), col))
        oe.to_mesh_clear()
    return verts


def write_vxm(path, verts, scale):
    """scale: tripla (sx, sy, sz) applicata in assi Blender prima della rotazione verso gli assi del gioco."""
    sx, sy, sz = scale
    zmin = min(v[0][2] for v in verts) * sz
    out = bytearray(b"VXM1" + struct.pack("<i", len(verts)))
    for (p, n, c) in verts:
        x, y, z = p[0] * sx, p[1] * sy, p[2] * sz - zmin
        # normali con scala non uniforme: dividere per la scala
        nx, ny, nz = n[0] / sx, n[1] / sy, n[2] / sz
        l = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
        nx, ny, nz = nx / l, ny / l, nz / l
        out += struct.pack("<6f4B", -x, z, y, -nx, nz, ny, c[0], c[1], c[2], c[3])
    with open(path, "wb") as f:
        f.write(out)


def bbox(verts):
    xs = [v[0][0] for v in verts]; ys = [v[0][1] for v in verts]; zs = [v[0][2] for v in verts]
    return (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs))


# ───────────── Modelli speciali del mondo ─────────────

def w_forest(seed):
    rnd = random.Random(seed * 131 + 7)
    for i in range(9):
        a = rnd.random() * 2 * math.pi
        r = math.sqrt(rnd.random()) * 9.5
        s = 0.9 + rnd.random() * 0.7
        x, y = math.cos(a) * r, math.sin(a) * r
        cyl((x, y, 0.8 * s), 0.35 * s, 1.6 * s, DWOOD, 6)
        for k, (rad, h) in enumerate(((1.9, 2.6), (1.5, 2.4), (1.0, 2.0))):
            col = (0.16 + 0.03 * ((i + k) % 3), 0.45 + 0.04 * (k), 0.2)
            cone((x, y, (1.6 + k * 1.5) * s + h * s * 0.5 - 0.3), rad * s, h * s, col, 8)


def w_ore(seed):
    rnd = random.Random(seed * 977 + 13)
    for i in range(7):
        a = rnd.random() * 2 * math.pi
        r = math.sqrt(rnd.random()) * 7.0
        s = 0.9 + rnd.random() * 1.2
        gold = i % 3 != 0
        x, y = math.cos(a) * r, math.sin(a) * r
        cyl((x, y, 0.9 * s), 1.3 * s, 1.8 * s, GOLD if gold else DSTONE, 7, r2=0.55 * s, smooth=False)
        cone((x, y, 1.8 * s + 0.5 * s), 0.55 * s, 1.0 * s, (1.0, 0.88, 0.4) if gold else STONE, 5)


def w_banner():
    cyl((0, 0, 4.5), 0.12, 9.0, DWOOD, 6)
    poly([(0, 0), (3.4, -0.1), (3.0, -1.3), (3.4, -2.6), (0, -2.6)], 0.08, BLUE, 0.0, "XZ", (0, 0, 8.6))
    sphere((0, 0, 9.2), 0.3, GOLD)


# ───────────── Catalogo ─────────────
# (nome file, funzione, modo di scala)
#   "man":      altezza del soldato = 2,4 m
#   ("k", f):   fattore fisso
#   "bld":      il raggio nominale dell'edificio
SPECS = []
for k in ("FanteriaPesante", "Picchieri", "Arcieri", "Balestrieri", "FanteriaLeggera", "Speciale"):
    SPECS.append(("unit_" + k, mi.UNITS[k], ("k", 1.3)))
SPECS += [
    ("unit_CavalleriaPesante", mi.u_cavalleria_pesante, ("k", 1.6)),
    ("unit_CavalleriaLeggera", mi.u_cavalleria_leggera, ("k", 1.5)),
    ("unit_ArcieriACavallo", mi.u_arcieri_a_cavallo, ("k", 1.5)),
    ("unit_SpecialeCav", mi.u_speciale_cav, ("k", 1.65)),
    ("unit_Ariete", mi.u_ariete, ("k", 1.45)),
    ("unit_Mangano", mi.u_mangano, ("k", 1.25)),
    ("unit_Balista", mi.u_balista, ("k", 1.2)),
]
for k, f in mi.BUILDINGS.items():
    SPECS.append(("bld_" + k, f, ("bld", k)))
for i in range(4):
    SPECS.append(("forest_%d" % i, (lambda i=i: w_forest(i)), ("k", 1.0)))
    SPECS.append(("ore_%d" % i, (lambda i=i: w_ore(i)), ("k", 1.0)))
SPECS.append(("banner", w_banner, ("k", 1.0)))


def main():
    out = sys.argv[1]
    flt = sys.argv[2:]
    os.makedirs(out, exist_ok=True)
    total = 0
    for name, fn, mode in SPECS:
        if flt and not any(f in name for f in flt):
            continue
        lib.reset()
        random.seed(1)
        fn()
        v = collect()
        x0, x1, y0, y1, z0, z1 = bbox(v)
        if mode == "man":
            s = 2.4 / (z1 - z0)
            sc = (s, s, s)
        elif mode[0] == "k":
            sc = (mode[1],) * 3
        else:
            kind = mode[1]
            if kind == "Muro":
                sc = (5.6 / (x1 - x0), 3.0 / (y1 - y0), 6.0 / (z1 - z0))
            else:
                half = max(abs(x0), abs(x1), abs(y0), abs(y1))
                s = NOMINAL[kind] * 0.92 / half
                sc = (s, s, s)
        write_vxm(os.path.join(out, name + ".vxm"), v, sc)
        total += len(v) // 3
        print("ok %-26s %5d triangoli  scala %.2f" % (name, len(v) // 3, sc[0]), flush=True)
    print("totale triangoli:", total)


if __name__ == "__main__":
    main()
