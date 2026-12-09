"""Libreria di modellazione per le icone di Vexillum (Blender come modulo Python, `bpy`).
Convenzioni: Z in alto, X a destra, le figure guardano +Y; la telecamera sta davanti (da +Y) e un po' a destra e in alto."""
import math
import bpy
import bmesh
from mathutils import Vector, Euler

_mats = {}
# Livello di dettaglio: per le icone alto, per i modelli di gioco basso (poligoni contati, niente smussi).
SEG, RING, MAXV, BEVEL = 24, 14, 64, True
BLUE = (0.16, 0.36, 0.86)
BLUE_D = (0.09, 0.2, 0.55)
RED = (0.82, 0.22, 0.18)
SKIN = (0.93, 0.72, 0.56)
STEEL = (0.72, 0.75, 0.80)
DSTEEL = (0.42, 0.45, 0.52)
WOOD = (0.50, 0.33, 0.18)
DWOOD = (0.30, 0.19, 0.10)
LEATHER = (0.38, 0.26, 0.16)
STONE = (0.62, 0.6, 0.56)
DSTONE = (0.45, 0.43, 0.4)
PLASTER = (0.88, 0.82, 0.66)
THATCH = (0.80, 0.66, 0.30)
GOLD = (0.98, 0.76, 0.18)
GREEN = (0.30, 0.72, 0.36)
WHITE = (0.95, 0.95, 0.95)
DARK = (0.08, 0.07, 0.08)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _mats.clear()


def mat(col, rough=0.55, metal=0.0):
    key = (tuple(round(c, 3) for c in col), rough, metal)
    if key in _mats:
        return _mats[key]
    m = bpy.data.materials.new("m%d" % len(_mats))
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (col[0], col[1], col[2], 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    _mats[key] = m
    return m


# Parti animate dei modelli di gioco: gli oggetti creati dentro `with part(tag, perno):` si muovono insieme nel gioco
# (1/2 gamba sinistra/destra, 3 arma, 4/5 coppie di zampe del cavallo), ruotando attorno al perno (coordinate di creazione).
TAG = 0
PIVOT = None
PIVOT2 = None
WORLD = False


class part:
    def __init__(self, tag, pivot, pivot2=None, world=False):
        # world=True: i perni restano fissi nelle coordinate finali anche se l'oggetto viene poi spostato da group()
        self.t, self.p, self.p2, self.w = tag, pivot, pivot2, world

    def __enter__(self):
        global TAG, PIVOT, PIVOT2, WORLD
        self.old = (TAG, PIVOT, PIVOT2, WORLD)
        TAG, PIVOT, PIVOT2, WORLD = self.t, self.p, self.p2, self.w
        return self

    def __exit__(self, *a):
        global TAG, PIVOT, PIVOT2, WORLD
        TAG, PIVOT, PIVOT2, WORLD = self.old


def _fin(o, col, bevel=0.0, smooth=True, rough=0.55, metal=0.0):
    if TAG:
        # il perno si salva nelle coordinate locali dell'oggetto, così segue i successivi group()
        bpy.context.view_layer.update()
        o["part"] = TAG
        o["pivot"] = list(o.matrix_world.inverted() @ Vector(PIVOT))
        o["pivot2"] = list(o.matrix_world.inverted() @ Vector(PIVOT2 if PIVOT2 is not None else PIVOT))
        if WORLD:
            o["pivot_w"] = list(PIVOT)
            o["pivot2_w"] = list(PIVOT2 if PIVOT2 is not None else PIVOT)
    o.data.materials.append(mat(col, rough, metal))
    if smooth:
        for p in o.data.polygons:
            p.use_smooth = True
    if bevel > 0 and BEVEL:
        md = o.modifiers.new("b", "BEVEL")
        md.width = bevel
        md.segments = 2
        md.limit_method = "ANGLE"
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.ops.object.modifier_apply(modifier="b")
        o.select_set(False)
    return o


def box(c, s, col, bevel=0.03, rot=(0, 0, 0), rough=0.6, metal=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=c, rotation=rot)
    o = bpy.context.active_object
    o.scale = s
    bpy.ops.object.transform_apply(scale=True)
    return _fin(o, col, bevel, False, rough, metal)


def cyl(c, r, h, col, verts=24, rot=(0, 0, 0), r2=None, bevel=0.0, rough=0.55, metal=0.0, smooth=True):
    verts = min(verts, MAXV)
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=c, rotation=rot)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=h, location=c, rotation=rot)
    return _fin(bpy.context.active_object, col, bevel, smooth, rough, metal)


def cone(c, r, h, col, verts=24, rot=(0, 0, 0), rough=0.55, metal=0.0):
    return cyl(c, r, h, col, verts, rot, r2=0.0, rough=rough, metal=metal)


def sphere(c, r, col, scale=(1, 1, 1), rough=0.5, metal=0.0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=SEG, ring_count=RING, radius=r, location=c)
    o = bpy.context.active_object
    o.scale = scale
    bpy.ops.object.transform_apply(scale=True)
    return _fin(o, col, 0, True, rough, metal)


def beam(a, b, th, col, verts=10, rough=0.6, metal=0.0):
    a = Vector(a); b = Vector(b)
    d = b - a
    mid = (a + b) / 2
    verts = min(verts, MAXV)
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=th / 2, depth=d.length, location=mid)
    o = bpy.context.active_object
    o.rotation_euler = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_euler()
    return _fin(o, col, 0, True, rough, metal)


def poly(points, depth, col, bevel=0.02, plane="XZ", c=(0, 0, 0), rough=0.5, metal=0.0):
    """Sagoma piatta estrusa. plane XZ: il piatto guarda la telecamera (spessore lungo Y); XY: giace a terra."""
    me = bpy.data.meshes.new("poly")
    if plane == "XZ":
        verts = [(x, 0, z) for x, z in points]
    else:
        verts = [(x, y, 0) for x, y in points]
    me.from_pydata(verts, [], [list(range(len(verts)))])
    me.update()
    o = bpy.data.objects.new("poly", me)
    bpy.context.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    md = o.modifiers.new("s", "SOLIDIFY")
    md.thickness = depth
    md.offset = 0
    bpy.ops.object.modifier_apply(modifier="s")
    o.location = c
    return _fin(o, col, bevel, False, rough, metal)


def prism_gable(c, w, l, h, col, over=0.0, bevel=0.02):
    """Tetto a due falde: cresta lungo Y, base a z=c.z."""
    me = bpy.data.meshes.new("g")
    hw, hl = w / 2 + over, l / 2 + over
    v = [(-hw, -hl, 0), (hw, -hl, 0), (hw, hl, 0), (-hw, hl, 0), (0, -hl, h), (0, hl, h)]
    f = [(0, 1, 2, 3), (0, 4, 1), (3, 2, 5), (0, 3, 5, 4), (1, 4, 5, 2)]
    me.from_pydata(v, [], f)
    me.update()
    o = bpy.data.objects.new("g", me)
    bpy.context.collection.objects.link(o)
    o.location = c
    bpy.context.view_layer.objects.active = o
    md = o.modifiers.new("s", "SOLIDIFY"); md.thickness = 0.12; md.offset = 1
    bpy.ops.object.modifier_apply(modifier="s")
    return _fin(o, col, bevel, False, 0.7)


def group(objs, loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0):
    """Sposta/ruota/scala un insieme di oggetti attorno all'origine."""
    from mathutils import Matrix
    m = Matrix.Translation(loc) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Scale(scale, 4)
    for o in objs:
        o.matrix_world = m @ o.matrix_world
    return objs


class Rec:
    """Registra gli oggetti creati dentro un blocco, per poterli spostare insieme."""
    def __enter__(self):
        self.before = set(bpy.data.objects)
        return self

    def __exit__(self, *a):
        self.objs = [o for o in bpy.data.objects if o not in self.before]

    def get(self):
        return self.objs


# ───────────── Scena, luci, rendering ─────────────

def setup_scene(res=192, samples=48):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.render.resolution_x = res
    sc.render.resolution_y = res
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes["Background"]
    bg.inputs["Color"].default_value = (0.72, 0.78, 0.9, 1)
    bg.inputs["Strength"].default_value = 0.55
    # Luci: sole da alto a sinistra, riempimento morbido da destra
    sun = bpy.data.lights.new("sun", "SUN"); sun.energy = 2.6; sun.angle = math.radians(18)
    so = bpy.data.objects.new("sun", sun); bpy.context.collection.objects.link(so)
    so.rotation_euler = (math.radians(52), math.radians(8), math.radians(-135))
    fill = bpy.data.lights.new("fill", "AREA"); fill.energy = 140; fill.size = 12
    fo = bpy.data.objects.new("fill", fill); bpy.context.collection.objects.link(fo)
    fo.location = (9, 7, 3); fo.rotation_euler = (math.radians(75), 0, math.radians(125))
    cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"
    co = bpy.data.objects.new("cam", cam); bpy.context.collection.objects.link(co)
    sc.camera = co
    # Contorno scuro (Freestyle), utile per leggere le sagome a 40 pixel
    sc.render.use_freestyle = True
    sc.render.line_thickness_mode = "ABSOLUTE"
    sc.render.line_thickness = 1.4
    vl = bpy.context.view_layer
    vl.use_freestyle = True
    fs = vl.freestyle_settings
    ls = fs.linesets.new("outline")
    ls.linestyle = bpy.data.linestyles.new("ls")
    ls.select_silhouette = True; ls.select_border = True; ls.select_crease = True
    ls.linestyle.color = (0.05, 0.05, 0.08)
    ls.linestyle.thickness = 1.6
    return sc


def frame_and_render(path, view="iso", margin=1.12):
    sc = bpy.context.scene
    objs = [o for o in bpy.data.objects if o.type == "MESH"]
    mn = Vector((1e9, 1e9, 1e9)); mx = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        for corner in o.bound_box:
            p = o.matrix_world @ Vector(corner)
            for i in range(3):
                mn[i] = min(mn[i], p[i]); mx[i] = max(mx[i], p[i])
    ctr = (mn + mx) / 2
    cam = sc.camera
    if view == "front":
        d = Vector((0.22, 1.0, 0.30))
    else:
        d = Vector((0.62, 0.78, 0.66))
    d.normalize()
    cam.location = ctr + d * 60
    look = (ctr - cam.location).normalized()
    cam.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
    # Dimensione ortografica: proiezione dei vertici sugli assi della camera
    right = look.cross(Vector((0, 0, 1))).normalized()
    up = right.cross(look).normalized()
    ext = 0.0
    for o in objs:
        for corner in o.bound_box:
            p = o.matrix_world @ Vector(corner) - ctr
            ext = max(ext, abs(p.dot(right)), abs(p.dot(up)))
    cam.data.ortho_scale = ext * 2 * margin
    cam.data.clip_start = 1; cam.data.clip_end = 300
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    # Specchio orizzontale: con la camera davanti, +X comparirebbe a sinistra
    import numpy as np
    img = bpy.data.images.load(path)
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[:, ::-1, :].copy()
    img.pixels[:] = a.ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def clear_objects():
    for o in list(bpy.data.objects):
        if o.type == "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)
