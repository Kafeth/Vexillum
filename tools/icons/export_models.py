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
import game_buildings as gb
import humans
import nature
import props

# Dettaglio basso: ogni soldato del gioco è una piccola mesh, ce ne sono centinaia a schermo.
lib.SEG, lib.RING, lib.MAXV, lib.BEVEL = 8, 5, 8, False
mi.GAME = True

# Semiampiezza dei vecchi modelli (unità Blender): la scala nel gioco si calcola su questa, così gli oggetti di contorno
# dei nuovi edifici non rimpiccioliscono la costruzione.
HALF = {
    "Municipio": 3.0, "Fattoria": 3.3, "Segheria": 3.0, "Miniera": 3.5, "Torre": 1.9, "Castello": 3.95, "Fabbro": 3.0,
    "Caserma": 3.2, "Granaio": 3.576, "TiroConArco": 3.2, "Scuderia": 3.2, "LaboratorioAssedio": 3.2, "Universita": 3.3,
}

NOMINAL = {  # raggio nominale degli edifici nel gioco (WorldView.NominalRadius)
    "Municipio": 14.3, "Castello": 13.5, "Torre": 4.4, "Muro": 3.2, "Fattoria": 3.6, "Segheria": 4.0, "Miniera": 4.6,
    "Fabbro": 5.2, "Caserma": 6.5, "Granaio": 6.0, "TiroConArco": 6.0, "Scuderia": 7.0, "LaboratorioAssedio": 6.8, "Universita": 8.0,
}


# Occlusione ambientale a raggi (bake_ao) al posto della vecchia sfumatura per altezza (bake). VXM_AO=0 per il vecchio modo.
AO = os.environ.get("VXM_AO", "1") != "0"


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
    for tc, lum in gb.TEAM_SHADES.items():
        if near(col, tc):
            return (lum, 0, lum, 250)
    # i colori sono già pensati come sRGB per la vista del gioco (la sua illuminazione è più forte di quella di Blender)
    return (int(round(col[0] * 255)), int(round(col[1] * 255)), int(round(col[2] * 255)), 255)


def collect(jitter=0.0):
    """Triangoli di tutta la scena, in coordinate Blender: lista di (pos[3], nor[3], rgba[4]) per vertice.
    jitter: variazione casuale di luminosità per oggetto (ogni concio, tegola o asse ha un tono suo)."""
    verts = []
    dg = bpy.context.evaluated_depsgraph_get()
    rj = random.Random(7)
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
        if jitter > 0:
            k = 1.0 + (rj.random() - 0.5) * 2 * jitter
            cols = [jit(c, k) for c in cols]
        normals = me.corner_normals
        tag = int(o.get("part", 0))
        piv = tuple(mw @ Vector(o["pivot"])) if tag else (0.0, 0.0, 0.0)
        piv2 = tuple(mw @ Vector(o.get("pivot2", o["pivot"]))) if tag else (0.0, 0.0, 0.0)
        if tag and "pivot_w" in o:
            piv, piv2 = tuple(o["pivot_w"]), tuple(o["pivot2_w"])
        for p in me.polygons:
            li = list(p.loop_indices)
            col = cols[min(p.material_index, len(cols) - 1)]
            for k in range(1, len(li) - 1):
                for l in (li[0], li[k], li[k + 1]):
                    v = mw @ me.vertices[me.loops[l].vertex_index].co
                    n = (nm @ normals[l].vector).normalized()
                    verts.append(((v.x, v.y, v.z), (n.x, n.y, n.z), col))
                    PARTS.append((tag, piv, piv2))
        oe.to_mesh_clear()
    return verts


# Parte animata e perno (coordinate Blender) di ogni vertice dell'ultimo collect(), nello stesso ordine.
PARTS = []


def jit(c, k):
    """Schiarisce o scurisce un colore; per il colore di squadra (alfa 250) cambia la luminosità in R."""
    if c[3] == 250:
        v = max(0, min(255, int(round(c[0] * k))))
        return (v, 0, v, 250)
    return tuple(max(0, min(255, int(round(x * k)))) for x in c[:3]) + (c[3],)


def bake(verts, ao_height=0.9):
    """Ombreggiatura cotta nei colori: occlusione verso terra (le basi dei muri più scure) e sottosquadri
    (facce rivolte in basso, sotto gronde e cornicioni). Coordinate Blender, prima della scala."""
    z0 = min(v[0][2] for v in verts)
    out = []
    for (p, n, c) in verts:
        t = max(0.0, min(1.0, (p[2] - z0) / ao_height))
        k = 0.74 + 0.26 * (t * t * (3 - 2 * t))
        if n[2] < -0.5:
            k *= 0.8
        out.append((p, n, jit(c, k)))
    return out


def _hemisphere(n_rays, seed=3):
    """Direzioni fisse con distribuzione coseno sull'emisfero +Z (spirale di Fibonacci, niente rumore)."""
    out = []
    ga = math.pi * (3 - math.sqrt(5))
    for i in range(n_rays):
        r = math.sqrt((i + 0.5) / n_rays)
        a = i * ga + seed
        out.append(Vector((r * math.cos(a), r * math.sin(a), math.sqrt(max(0.0, 1 - r * r)))))
    return out


def bake_ao(verts, rays=28, dist=2.2, strength=0.75, ground=True):
    """Occlusione ambientale vera, cotta nei colori dei vertici: per ogni vertice di ogni triangolo si lanciano
    raggi sull'emisfero della normale contro tutta la scena (e contro il terreno sotto il modello).
    Cornicioni, gronde, rientranze, angoli tra muro e tetto e piedi dei muri si scuriscono; le parti esposte no.
    Coordinate Blender, prima della scala. dist: lunghezza dei raggi in unità Blender (gli edifici sono larghi ~6)."""
    from mathutils.bvhtree import BVHTree
    pts = [Vector(v[0]) for v in verts]
    tris = [(i, i + 1, i + 2) for i in range(0, len(verts), 3)]
    tree = BVHTree.FromPolygons(pts, tris, all_triangles=True, epsilon=0.0)
    z0 = min(p.z for p in pts)
    dirs = _hemisphere(rays)
    cache = {}
    out = []
    for t in range(0, len(verts), 3):
        a, b, c = pts[t], pts[t + 1], pts[t + 2]
        cen = (a + b + c) / 3
        fn = (b - a).cross(c - a)
        if fn.length < 1e-12:
            for k in range(3):
                out.append(verts[t + k])
            continue
        fn.normalize()
        # base ortonormale attorno alla normale della faccia
        up = Vector((0, 0, 1)) if abs(fn.z) < 0.9 else Vector((1, 0, 0))
        tx = up.cross(fn).normalized()
        ty = fn.cross(tx)
        for k in range(3):
            p0 = pts[t + k]
            key = (round(p0.x, 3), round(p0.y, 3), round(p0.z, 3), round(fn.x, 2), round(fn.y, 2), round(fn.z, 2))
            occ = cache.get(key)
            if occ is None:
                o = p0.lerp(cen, 0.12) + fn * 0.01
                hit = 0.0
                for d in dirs:
                    w = tx * d.x + ty * d.y + fn * d.z
                    loc, _, _, h = tree.ray_cast(o, w, dist)
                    if loc is not None:
                        hit += 1.0 - 0.5 * (h / dist)  # gli ostacoli vicini pesano di più
                    elif ground and w.z < -0.05 and (o.z - z0) / -w.z < dist:
                        hit += 0.7  # il terreno attorno all'edificio
                occ = hit / len(dirs)
                cache[key] = occ
            # sulle facce rivolte in alto (lastricati, falde) l'ombra è più leggera: le fughe non diventano nere
            k_ = 1.0 - strength * occ * (0.55 if fn.z > 0.7 else 1.0)
            p, n, col = verts[t + k]
            out.append((p, n, jit(col, k_)))
    return out


def write_vxm(path, verts, scale, anchors=(), parts=None, zmin0=False):
    """scale: tripla (sx, sy, sz) applicata in assi Blender prima della rotazione verso gli assi del gioco.
    anchors: punti di aggancio delle animazioni (tipo, posizione Blender, dimensione), scritti in coda come
    "ANC1", int32 numero, poi per ognuno: 1 byte tipo, 3 float posizione (assi del gioco), 1 float dimensione.
    I lettori vecchi si fermano dopo i vertici e li ignorano."""
    sx, sy, sz = scale
    zmin = 0.0 if zmin0 else min(v[0][2] for v in verts) * sz
    out = bytearray(b"VXM1" + struct.pack("<i", len(verts)))
    for (p, n, c) in verts:
        x, y, z = p[0] * sx, p[1] * sy, p[2] * sz - zmin
        # normali con scala non uniforme: dividere per la scala
        nx, ny, nz = n[0] / sx, n[1] / sy, n[2] / sz
        l = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
        nx, ny, nz = nx / l, ny / l, nz / l
        out += struct.pack("<6f4B", -x, z, y, -nx, nz, ny, c[0], c[1], c[2], c[3])
    if anchors:
        out += b"ANC1" + struct.pack("<i", len(anchors))
        for (kind, p, size) in anchors:
            x, y, z = p[0] * sx, p[1] * sy, p[2] * sz - zmin
            out += struct.pack("<B4f", kind, -x, z, y, size * sx)
    if parts and len(parts) == len(verts) and any(pt[0] for pt in parts):
        # "PRT2", int32 numero di vertici, poi per ognuno: 1 byte parte animata, 3 float perno, 3 float secondo perno
        # (ginocchio o gomito per stinchi e avambracci), in assi del gioco
        out += b"PRT2" + struct.pack("<i", len(parts))
        for (t, p, q) in parts:
            x, y, z = p[0] * sx, p[1] * sy, p[2] * sz - zmin
            x2, y2, z2 = q[0] * sx, q[1] * sy, q[2] * sz - zmin
            out += struct.pack("<B6f", t, -x, z, y, -x2, z2, y2)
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


def _blades(rnd, n, r, h, cols):
    for i in range(n):
        a = rnd.random() * 2 * math.pi
        d = math.sqrt(rnd.random()) * r
        hh = h * (0.6 + 0.6 * rnd.random())
        lean = (rnd.random() - 0.5) * 0.7
        cone((math.cos(a) * d, math.sin(a) * d, hh / 2), 0.07 + 0.04 * rnd.random(), hh, cols[i % len(cols)], 3,
             rot=(lean, (rnd.random() - 0.5) * 0.7, 0))


def d_grass(seed):
    """Ciuffo d'erba per arricchire il prato (decorazione sparsa sul terreno)."""
    rnd = random.Random(seed * 17 + 3)
    _blades(rnd, 9, 0.45, 0.8, [(0.30, 0.52, 0.20), (0.36, 0.60, 0.22), (0.42, 0.58, 0.24), (0.26, 0.46, 0.18)])


def d_flowers(seed):
    rnd = random.Random(seed * 29 + 5)
    _blades(rnd, 7, 0.4, 0.6, [(0.32, 0.55, 0.22), (0.38, 0.6, 0.24)])
    col = [(0.92, 0.82, 0.26), (0.95, 0.95, 0.92), (0.82, 0.30, 0.30), (0.66, 0.50, 0.86)][seed % 4]
    for i in range(5):
        a = rnd.random() * 2 * math.pi
        d = math.sqrt(rnd.random()) * 0.45
        sphere((math.cos(a) * d, math.sin(a) * d, 0.55 + 0.25 * rnd.random()), 0.09, col)


def d_rock(seed):
    rnd = random.Random(seed * 41 + 11)
    for i in range(1 + seed % 3):
        a = rnd.random() * 2 * math.pi
        d = 0.0 if i == 0 else 0.5 + 0.3 * rnd.random()
        s = (1.0 if i == 0 else 0.55) * (0.8 + 0.4 * rnd.random())
        g = 0.42 + 0.12 * rnd.random()
        cyl((math.cos(a) * d, math.sin(a) * d, 0.22 * s), 0.55 * s, 0.5 * s, (g, g * 0.97, g * 0.92), 6, r2=0.3 * s, smooth=False,
            rot=(0, 0, rnd.random() * math.pi))
    _blades(rnd, 4, 0.7, 0.45, [(0.30, 0.50, 0.20)])


def d_bush(seed):
    rnd = random.Random(seed * 53 + 7)
    for i in range(4):
        a = rnd.random() * 2 * math.pi
        d = 0.0 if i == 0 else 0.45
        s = 0.75 if i == 0 else 0.55
        sphere((math.cos(a) * d, math.sin(a) * d, 0.45 + 0.1 * rnd.random()), s, [gb.LEAF, gb.LEAF_L, (0.2, 0.40, 0.17)][i % 3], (1, 1, 0.8))
    if seed % 2:
        for i in range(4):
            a = rnd.random() * 2 * math.pi
            sphere((math.cos(a) * 0.6, math.sin(a) * 0.6, 0.6 + 0.3 * rnd.random()), 0.08, (0.8, 0.15, 0.2))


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
    SPECS.append(("unit_" + k, humans.UNITS[k], ("k", 1.3)))
SPECS += [
    ("unit_CavalleriaPesante", humans.g_cavalleria_pesante, ("k", 1.6)),
    ("unit_CavalleriaLeggera", humans.g_cavalleria_leggera, ("k", 1.5)),
    ("unit_ArcieriACavallo", humans.g_arcieri_a_cavallo, ("k", 1.5)),
    ("unit_SpecialeCav", humans.g_speciale_cav, ("k", 1.65)),
    ("unit_Esploratore", humans.g_esploratore, ("k", 1.5)),
    ("unit_Ariete", humans.g_ariete, ("k", 1.45)),
    ("unit_Mangano", humans.g_mangano, ("k", 1.25)),
    ("unit_Balista", humans.g_balista, ("k", 1.2)),
]
for k, f in gb.BUILDINGS.items():
    SPECS.append(("bld_" + k, f, ("bld", k)))
for i in range(4):
    SPECS.append(("forest_%d" % i, (lambda i=i: nature.forest(i)), ("k", 1.0)))
    SPECS.append(("ore_%d" % i, (lambda i=i: nature.ore(i)), ("k", 1.0)))
for i in range(3):
    SPECS.append(("worker_%d" % i, (lambda i=i: humans.g_lavoratore(i)), ("k", 1.3)))
SPECS.append(("banner", w_banner, ("k", 1.0)))
# oggetti di scena: impalcatura dei cantieri e proiettili (centrati sull'origine)
SPECS += [("prop_scaffold", props.scaffold, ("k", 1.0)), ("fx_arrow", props.arrow, ("k", 1.0)), ("fx_stone", props.stone, ("k", 1.0))]
# decorazioni del terreno (sparse dal gioco sul prato, sui pendii e vicino all'acqua)
for i in range(3):
    SPECS.append(("decor_grass_%d" % i, (lambda i=i: d_grass(i)), ("k", 1.0)))
    SPECS.append(("decor_rock_%d" % i, (lambda i=i: nature.rock(i)), ("k", 1.0)))
for i in range(4):
    SPECS.append(("decor_flowers_%d" % i, (lambda i=i: d_flowers(i)), ("k", 1.0)))
for i in range(2):
    SPECS.append(("decor_bush_%d" % i, (lambda i=i: nature.bush(i)), ("k", 1.0)))


def main():
    out = sys.argv[1]
    flt = sys.argv[2:]
    os.makedirs(out, exist_ok=True)
    total = 0
    for name, fn, mode in SPECS:
        if flt and not any(f in name for f in flt):
            continue
        lib.reset()
        gb.reset_anchors()
        random.seed(1)
        fn()
        if name.startswith("unit_") or name.startswith("worker_"):
            print("  teste staccate:", humans.split_heads(), flush=True)
        isb = mode[0] == "bld"
        PARTS.clear()
        v = collect(0.07 if isb else 0.0)
        if AO:
            # raggi lunghi circa un terzo del modello (al massimo 2,2): un soldato non si ombreggia come un castello
            x0, x1, y0, y1, z0, z1 = bbox(v)
            v = bake_ao(v, dist=min(2.2, 0.35 * max(x1 - x0, y1 - y0, z1 - z0)))
        elif isb:
            v = bake(v)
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
                half = HALF.get(kind) or max(abs(x0), abs(x1), abs(y0), abs(y1))
                s = NOMINAL[kind] * 0.92 / half
                sc = (s, s, s)
        # unità e lavoratori stanno con i piedi (z = 0 in Blender) a terra anche se scudi o armi scendono più in basso:
        # le animazioni posano i piedi calcolando dall'anca a z = 1
        ground = name.startswith("unit_") or name.startswith("worker_")
        write_vxm(os.path.join(out, name + ".vxm"), v, sc, list(gb.ANCHORS), list(PARTS), zmin0=ground or name.startswith("fx_") or name.startswith("prop_"))
        total += len(v) // 3
        print("ok %-26s %5d triangoli  scala %.2f  ingombro x %.2f..%.2f y %.2f..%.2f  agganci %d"
              % (name, len(v) // 3, sc[0], x0, x1, y0, y1, len(gb.ANCHORS)), flush=True)
    print("totale triangoli:", total)


if __name__ == "__main__":
    main()
