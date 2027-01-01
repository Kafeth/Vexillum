"""Icone del riquadro delle unità: ritratti delle unità e del lavoratore dai modelli di gioco dettagliati (humans.py),
e comandi del reggimento e dell'addestramento (tieni, fermati, unisci, formazioni, raggruppa, annulla, svuota, auto, raduno).

Uso:  python unit_icons.py <cartella_uscita> [filtro ...]

Ritratti: inquadratura stretta di tre quarti (fanti dalle ginocchia in su, cavalieri e macchine interi), su un fondo
a vignetta colorato per ruolo (fanteria, tiratori, cavalleria, assedio, esploratore, lavoratore), così a 40 pixel
si distinguono il ruolo dal colore e l'unità dalla sagoma.
Comandi: simboli in rilievo su fondo trasparente, grandi e chiari, nello stesso stile (contorno scuro Freestyle).
"""
import math
import os
import sys
import random

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
import numpy as np
import lib
from lib import *  # noqa
import make_icons as mi
import humans

PI = math.pi
OUT_PX = 128

# ───────────── Fondi per ruolo (sRGB 0..255: centro, bordo) ─────────────

ROLE = {
    "fanteria": ((214, 168, 122), (92, 58, 40)),
    "tiratori": ((176, 196, 120), (58, 76, 36)),
    "cavalleria": ((236, 200, 120), (112, 72, 28)),
    "assedio": ((182, 178, 190), (62, 60, 74)),
    "esploratore": ((150, 206, 200), (34, 84, 86)),
    "lavoratore": ((226, 206, 150), (104, 84, 50)),
    "speciale": ((196, 150, 214), (58, 28, 80)),
}

# nome, funzione, ruolo, inquadratura
#   ("busto", zmin, zmax, dx): fanti, solo la parte di figura tra zmin e zmax (m), spostata di dx sull'orizzontale
#   ("intero", margine): tutto il modello
PORTRAITS = [
    ("unit_FanteriaPesante", humans.g_fanteria_pesante, "fanteria", ("busto", 0.55, 2.3, 0.0)),
    ("unit_FanteriaLeggera", humans.g_fanteria_leggera, "fanteria", ("busto", 0.55, 2.3, 0.0)),
    ("unit_Picchieri", humans.g_picchieri, "fanteria", ("busto", 0.55, 2.3, 0.0)),
    ("unit_Speciale", humans.g_speciale, "speciale", ("busto", 0.55, 2.4, 0.0)),
    ("unit_Arcieri", humans.g_arcieri, "tiratori", ("busto", 0.55, 2.3, 0.0)),
    ("unit_Balestrieri", humans.g_balestrieri, "tiratori", ("busto", 0.55, 2.3, 0.0)),
    ("unit_CavalleriaPesante", humans.g_cavalleria_pesante, "cavalleria", ("cav",)),
    ("unit_CavalleriaLeggera", humans.g_cavalleria_leggera, "cavalleria", ("cav",)),
    ("unit_ArcieriACavallo", humans.g_arcieri_a_cavallo, "tiratori", ("cav",)),
    ("unit_SpecialeCav", humans.g_speciale_cav, "speciale", ("cav",)),
    ("unit_Esploratore", humans.g_esploratore, "esploratore", ("cav",)),
    ("unit_Ariete", humans.g_ariete, "assedio", ("intero", 1.0)),
    ("unit_Mangano", humans.g_mangano, "assedio", ("intero", 1.0)),
    ("unit_Balista", humans.g_balista, "assedio", ("intero", 1.0)),
    ("worker", lambda: humans.g_lavoratore(0), "lavoratore", ("busto", 0.55, 2.3, 0.0)),
]

def pose(arms):
    """Mette in posa le braccia di una figura di humans.py: {lato: (spalla, gomito)} in gradi, positivo = in avanti.
    Il braccio ruota attorno alla spalla (asse X), l'avambraccio prima attorno al gomito e poi con il braccio."""
    from mathutils import Matrix
    bpy.context.view_layer.update()

    def rot_about(piv, ang):
        p = Vector(piv)
        return Matrix.Translation(p) @ Matrix.Rotation(math.radians(ang), 4, "X") @ Matrix.Translation(-p)

    for side, (sh, el) in arms.items():
        up_t, fo_t = humans.UPPER[side], humans.FORE[side]
        for o in list(bpy.data.objects):
            t = int(o.get("part", 0))
            if t not in (up_t, fo_t):
                continue
            if "pivot_w" in o:
                piv, piv2 = Vector(o["pivot_w"]), Vector(o["pivot2_w"])
            else:
                piv, piv2 = o.matrix_world @ Vector(o["pivot"]), o.matrix_world @ Vector(o.get("pivot2", o["pivot"]))
            m = rot_about(piv, -sh)
            if t == fo_t:
                m = m @ rot_about(piv2, -el)
            o.matrix_world = m @ o.matrix_world


# Pose dei ritratti
POSES = {
    "unit_FanteriaPesante": {"R": (-35, -75)},   # spada alzata dietro la testa, pronta al fendente
    "unit_FanteriaLeggera": {"R": (-35, -75)},
    "unit_Speciale": {"R": (-35, -75)},
    "unit_Picchieri": {"R": (25, 0)},
    "unit_Arcieri": {"L": (85, 0), "R": (85, 95)},
    "unit_Balestrieri": {"R": (80, 0), "L": (60, 40)},
    "worker": {"R": (-40, -80)},
}

# Direzione di vista (dalla figura verso la camera): davanti, un po' di lato e dall'alto
VIEW = Vector((0.55, 1.0, 0.32)).normalized()
VIEW_CAV = Vector((1.0, 0.75, 0.38)).normalized()  # cavalli più di fianco: si vedono testa, collo e cavaliere
VIEW_SIEGE = Vector((0.85, 1.0, 0.55)).normalized()


def _camera_axes(d):
    look = -d
    right = look.cross(Vector((0, 0, 1))).normalized()
    up = right.cross(look).normalized()
    return look, right, up


def _points(objs=None):
    objs = objs or [o for o in bpy.data.objects if o.type == "MESH"]
    pts = []
    for o in objs:
        mw = o.matrix_world
        pts.extend(mw @ v.co for v in o.data.vertices)
    return pts


def _render(path, d, cx, cy, size, flip=True):
    sc = bpy.context.scene
    look, right, up = _camera_axes(d)
    pts = _points()
    cz = max(p.dot(d) for p in pts)
    cam = sc.camera
    cam.location = right * cx + up * cy + d * (cz + 30)
    cam.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
    cam.data.ortho_scale = size
    cam.data.clip_start = 1
    cam.data.clip_end = 300
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    a = a[::-1]  # dall'alto in basso
    if flip:
        a = a[:, ::-1]
    return a


def view_for(spec, name=None):
    if name in ("unit_Picchieri", "unit_Arcieri"):
        return VIEW_CAV  # di fianco: la picca abbassata si vede per intero
    return VIEW_CAV if spec[0] == "cav" else VIEW_SIEGE if spec[0] == "intero" else VIEW


def frame_portrait(spec, name=None):
    """Centro (sugli assi della camera) e lato del riquadro."""
    _, right, up = _camera_axes(view_for(spec, name))
    pts = _points()
    kind = spec[0]
    if kind == "busto":
        _, zmin, zmax, dx = spec
        core = [p for p in pts if zmin <= p.z <= zmax and abs(p.x) < 0.75 and abs(p.y) < 0.75]
        xs = [p.dot(right) for p in core]; ys = [p.dot(up) for p in core]
        h = max(ys) - min(ys)
        cx = (min(xs) + max(xs)) / 2 + dx
        cy = (min(ys) + max(ys)) / 2
        return cx, cy - h * 0.02, h * 1.04
    if kind == "cav":
        # cavallo e cavaliere senza la lancia: il riquadro sta sul corpo, le armi lunghe escono dal bordo
        core = [p for p in pts if abs(p.x) < 1.0 and -1.6 < p.y < 2.6 and p.z < 4.3]
        xs = [p.dot(right) for p in core]; ys = [p.dot(up) for p in core]
        ext = max(max(xs) - min(xs), max(ys) - min(ys))
        return (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, ext * 1.0
    margin = spec[1]
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    ext = max(max(xs) - min(xs), max(ys) - min(ys))
    return (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, ext * margin


def backdrop(role, n):
    """Fondo a vignetta: chiaro al centro in alto, scuro agli angoli; bordo interno sottile più scuro."""
    c0, c1 = ROLE[role]
    c0 = np.array(c0, np.float32) / 255; c1 = np.array(c1, np.float32) / 255
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32) / (n - 1)
    r = np.sqrt((xx - 0.5) ** 2 + ((yy - 0.38) * 1.1) ** 2) / 0.72
    t = np.clip(r, 0, 1) ** 1.4
    img = c0[None, None, :] * (1 - t[..., None]) + c1[None, None, :] * t[..., None]
    out = np.ones((n, n, 4), np.float32)
    out[..., :3] = img
    return out


def composite(fg, role):
    n = fg.shape[0]
    bg = backdrop(role, n)
    # ombra morbida sotto la figura (alfa sfocato e spostato), poi la figura
    a = fg[..., 3]
    sh = a.copy()
    for _ in range(3):
        sh = (np.roll(sh, 1, 0) + np.roll(sh, -1, 0) + np.roll(sh, 1, 1) + np.roll(sh, -1, 1) + sh * 2) / 6
    sh = np.roll(np.roll(sh, n // 60 + 1, 0), n // 80 + 1, 1) * 0.45
    out = bg.copy()
    out[..., :3] *= (1 - sh[..., None])
    out[..., :3] = fg[..., :3] * a[..., None] + out[..., :3] * (1 - a[..., None])
    # cornice: un pixel scuro e uno chiaro all'interno
    k = max(1, n // 64)
    dark = np.array([0.1, 0.08, 0.07], np.float32)
    out[:k, :, :3] = dark; out[-k:, :, :3] = dark; out[:, :k, :3] = dark; out[:, -k:, :3] = dark
    lt = np.array(ROLE[role][0], np.float32) / 255 * 1.1
    out[k:2 * k, k:-k, :3] = np.clip(out[k:2 * k, k:-k, :3] * 0.5 + lt * 0.5, 0, 1)
    return out


def save_png(a, path, px=OUT_PX):
    a8 = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    try:
        from PIL import Image
    except ImportError:
        # Python di Blender senza Pillow: salva i pixel grezzi, li converte finish_png.py con il Python di sistema
        np.save(path + ".npy", a8)
        return
    im = Image.fromarray(a8, "RGBA")
    if im.size[0] != px:
        im = im.resize((px, px), Image.LANCZOS)
    im.save(path)


def portrait(name, fn, role, spec, out):
    lib.reset()
    setup_scene(res=256, samples=48)
    bpy.context.scene.cycles.use_denoising = True
    bpy.context.scene.render.line_thickness = 1.8
    random.seed(1)
    fn()
    if name in POSES:
        pose(POSES[name])
    cx, cy, size = frame_portrait(spec, name)
    tmp = os.path.join(out, "_tmp_" + name + ".png")
    fg = _render(tmp, view_for(spec, name), cx, cy, size)
    os.remove(tmp)
    save_png(composite(fg, role), os.path.join(out, name + ".png"))


# ───────────── Comandi ─────────────

def token(x, y, col=BLUE, s=1.0, z=0.0):
    """Pedina vista dall'alto: disco del colore di squadra col bordo chiaro e un punto (l'elmo) al centro."""
    cyl((x, y, z + 0.12 * s), 0.43 * s, 0.24 * s, GOLD, 24, bevel=0.03, rough=0.4, metal=0.4)
    cyl((x, y, z + 0.16 * s), 0.36 * s, 0.26 * s, col, 24, bevel=0.02)
    sphere((x, y, z + 0.3 * s), 0.16 * s, STEEL, (1, 1, 0.7), 0.35, 0.7)


def chevron(x, y, s=1.0, col=GOLD, z=0.0):
    """Freccia a V che indica il fronte (+Y)."""
    pts = [(0, 0.55 * s), (0.7 * s, -0.15 * s), (0.42 * s, -0.38 * s), (0, 0.06 * s), (-0.42 * s, -0.38 * s), (-0.7 * s, -0.15 * s)]
    _flat(pts, 0.18 * s, col, (x, y, z))


def _flat(pts, depth, col, c):
    """Poligono steso a terra (piano XY), estruso in altezza."""
    return poly(pts, depth, col, 0.02, "XY", c)


def c_fmt(kind):
    pos = []
    if kind == "linea":
        pos = [(-1.8 + i * 0.9, y) for i in range(5) for y in (-0.45, 0.45)]
    elif kind == "colonna":
        pos = [(x, -1.6 + j * 0.9) for j in range(4) for x in (-0.45, 0.45)]
    elif kind == "quadrato":
        for i in range(4):
            for j in range(4):
                if i in (0, 3) or j in (0, 3):
                    pos.append((-1.35 + i * 0.9, -1.35 + j * 0.9))
    elif kind == "cuneo":
        for row in range(4):
            for k in range(row + 1):
                pos.append((-0.45 * row + k * 0.9, 1.0 - row * 0.85))
    else:
        rnd = random.Random(7)
        pos = [(-1.7 + (i % 4) * 1.15 + rnd.uniform(-0.25, 0.25), -1.3 + (i // 4) * 1.2 + rnd.uniform(-0.25, 0.25)) for i in range(11)]
    for x, y in pos:
        token(x, y, BLUE, 1.0)
    # fronte: freccia d'oro davanti allo schieramento
    ymax = max(p[1] for p in pos)
    chevron(0, ymax + 1.05, 1.0)


def c_hold():
    """Tieni la posizione: scudo a mandorla piantato a terra con la lancia dietro e un cerchio di terreno."""
    cyl((0, 0, -1.25), 1.25, 0.12, (0.42, 0.36, 0.26), 40, rough=1)
    beam((0.55, 0.0, -1.2), (0.55, 0.0, 1.9), 0.11, WOOD)
    cone((0.55, 0.0, 2.05), 0.12, 0.42, STEEL, 12, metal=0.8, rough=0.3)
    mi.kite_shield((0, 0.25, 0.05), 1.25, BLUE)


def c_stop():
    """Fermati: palma del guanto alzata su un ottagono rosso."""
    cyl((0, 0, 0), 1.2, 0.24, (0.55, 0.06, 0.05), 8, rot=(PI / 2, 0, PI / 8), bevel=0.05)
    cyl((0, 0.06, 0), 1.03, 0.26, (0.86, 0.16, 0.12), 8, rot=(PI / 2, 0, PI / 8))
    # guanto (mano aperta) bianco
    with Rec() as r:
        box((0, 0, -0.2), (0.78, 0.2, 0.7), WHITE, 0.08)
        for i, h in enumerate((0.55, 0.68, 0.64, 0.5)):
            box((-0.3 + i * 0.2, 0, 0.18 + h / 2), (0.16, 0.18, h), WHITE, 0.07)
        beam((0.38, 0, -0.35), (0.62, 0, 0.12), 0.18, WHITE)
        box((0, 0, -0.72), (0.6, 0.18, 0.36), (0.82, 0.84, 0.88), 0.05)
    group(r.get(), (0, 0.3, 0.05))


def c_merge():
    """Unisci: due gruppetti di pedine che confluiscono in uno con due frecce."""
    for gx in (-1.55, 1.55):
        for k in range(3):
            token(gx + (k - 1) * 0.0, -0.75 + k * 0.75, BLUE, 0.85)
    _flat([(-1.0, 0.18), (-0.25, 0.18), (-0.25, 0.42), (0.18, 0.0), (-0.25, -0.42), (-0.25, -0.18), (-1.0, -0.18)], 0.2, GOLD, (-0.05, 0, 0.1))
    _flat([(1.0, 0.18), (0.25, 0.18), (0.25, 0.42), (-0.18, 0.0), (0.25, -0.42), (0.25, -0.18), (1.0, -0.18)], 0.2, GOLD, (0.05, 0, 0.1))


def c_group():
    """Raggruppa le reclute: stendardo di squadra piantato in mezzo a un cerchio di pedine."""
    for i in range(7):
        a = i * 2 * PI / 7 + 0.2
        token(math.cos(a) * 1.3, math.sin(a) * 1.3, BLUE, 0.8)
    cyl((0, 0, 0.05), 0.35, 0.1, DSTONE, 16)
    beam((0, 0, 0.0), (0, 0, 2.6), 0.08, WOOD)
    sphere((0, 0, 2.65), 0.1, GOLD, metal=0.6, rough=0.4)
    _banner((0, 0, 2.5))


def _banner(top, col=BLUE, w=1.0, h=1.0):
    pts = [(0, 0), (w, 0), (w, -h), (w * 0.5, -h * 1.3), (0, -h)]
    o = poly(pts, 0.05, col, 0.0, "XZ", top)
    box((top[0] + w * 0.5, top[1] + 0.05, top[2] - h * 0.5), (0.1, 0.02, h * 0.55), GOLD, 0)
    box((top[0] + w * 0.5, top[1] + 0.05, top[2] - h * 0.4), (w * 0.45, 0.02, 0.1), GOLD, 0)
    return o


def _soldier_small(x=0.0, z=0.0, s=1.0):
    """Mezzobusto di soldato stilizzato (elmo e spalle) per le icone della coda."""
    with Rec() as r:
        sphere((0, 0, 0.0), 0.62, BLUE, (1.25, 0.8, 0.75))
        sphere((0, 0, 0.72), 0.36, SKIN)
        sphere((0, 0, 0.84), 0.38, STEEL, (1, 1, 0.85), 0.3, 0.8)
        cyl((0, 0, 0.76), 0.42, 0.06, DSTEEL, 20, metal=0.8)
        box((0, 0.34, 0.68), (0.07, 0.05, 0.3), DSTEEL, 0.005, metal=0.8)
    group(r.get(), (x, 0, z), (0, 0, 0), s)
    return r.get()


def c_undo():
    """Annulla 1: un soldato con la freccia che torna indietro."""
    _soldier_small(0.35, -0.45, 1.15)
    with Rec() as r:
        mi.arc_arrow(1.05, 15, 215, 0.34, GOLD, 0.6)
    group(r.get(), (-0.2, 0.6, 0.35))


def c_clear():
    """Svuota la coda: tre soldati barrati da una croce rossa."""
    _soldier_small(-0.95, -0.2, 0.8)
    _soldier_small(0.95, -0.2, 0.8)
    _soldier_small(0.0, -0.35, 0.95)
    for a in (1, -1):
        beam((-1.55 * a, 0.9, 1.3), (1.55 * a, 0.9, -1.3), 0.32, (0.86, 0.16, 0.12))


def c_auto():
    """Autoproduzione: due frecce in cerchio attorno a un soldato."""
    _soldier_small(0.0, -0.3, 0.9)
    with Rec() as r:
        mi.arc_arrow(1.35, 25, 155, 0.3, GREEN, 0.5)
        mi.arc_arrow(1.35, 205, 335, 0.3, GREEN, 0.5)
    group(r.get(), (0, 0.7, 0.1))


def c_rally():
    """Punto di raduno: stendardo di squadra su un cumulo di pietre."""
    cone((0, 0, 0.2), 0.9, 0.55, DSTONE, 12, rough=1)
    beam((0, 0, 0.3), (0, 0, 3.1), 0.09, WOOD)
    sphere((0, 0, 3.15), 0.11, GOLD, metal=0.6, rough=0.4)
    _banner((0, 0, 3.0), BLUE, 1.5, 1.3)


def c_rallyoff():
    cone((0, 0, 0.2), 0.9, 0.55, DSTONE, 12, rough=1)
    beam((0, 0, 0.3), (0, 0, 3.1), 0.09, WOOD)
    _banner((0, 0, 3.0), (0.5, 0.52, 0.58), 1.5, 1.3)
    beam((-1.2, 0.7, 0.3), (1.9, 0.7, 3.2), 0.3, (0.86, 0.16, 0.12))
    beam((1.9, 0.7, 0.3), (-1.2, 0.7, 3.2), 0.3, (0.86, 0.16, 0.12))


TOP = Vector((0.0, -0.55, 1.0)).normalized()     # formazioni: dall'alto, fronte (+Y) verso l'alto dell'icona
FRONT = Vector((0.22, 1.0, 0.30)).normalized()

COMMANDS = [
    ("hold", c_hold, FRONT, 1.08), ("stop", c_stop, FRONT, 1.08), ("merge", c_merge, TOP, 1.08),
    ("group", c_group, Vector((0.3, 1.0, 0.8)).normalized(), 1.06), ("undo", c_undo, FRONT, 1.08), ("clear", c_clear, FRONT, 1.08),
    ("auto", c_auto, FRONT, 1.08), ("rally", c_rally, FRONT, 1.06), ("rallyoff", c_rallyoff, FRONT, 1.06),
]
for k in ("linea", "colonna", "quadrato", "cuneo", "sparso"):
    COMMANDS.append(("fmt_" + k, (lambda k=k: c_fmt(k)), TOP, 1.08))


def command(name, fn, d, margin, out):
    lib.reset()
    setup_scene(res=256, samples=40)
    bpy.context.scene.cycles.use_denoising = True
    bpy.context.scene.render.line_thickness = 2.2
    random.seed(1)
    fn()
    _, right, up = _camera_axes(d)
    pts = _points()
    xs = [p.dot(right) for p in pts]; ys = [p.dot(up) for p in pts]
    ext = max(max(xs) - min(xs), max(ys) - min(ys))
    tmp = os.path.join(out, "_tmp_" + name + ".png")
    flip = d.y > 0.5  # vista di fronte: come lib.frame_and_render
    a = _render(tmp, d, (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, ext * margin, flip)
    os.remove(tmp)
    save_png(a, os.path.join(out, name + ".png"))


def main():
    out = sys.argv[1]
    flt = sys.argv[2:]
    os.makedirs(out, exist_ok=True)
    for name, fn, role, spec in PORTRAITS:
        if flt and not any(f in name for f in flt):
            continue
        portrait(name, fn, role, spec, out)
        print("ok", name, flush=True)
    for name, fn, d, margin in COMMANDS:
        if flt and not any(f in name for f in flt):
            continue
        command(name, fn, d, margin, out)
        print("ok", name, flush=True)


if __name__ == "__main__":
    main()
