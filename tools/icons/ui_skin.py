"""Pelle dell'interfaccia resa in Blender: cornici a 9 sezioni (pannello, pulsante nei tre stati, casella delle icone,
barra in alto), in legno scuro venato con cantonali di ferro chiodati e un filo d'oro all'interno.

Uso:  blender -b --factory-startup --python run.py -- ui_skin.py <cartella_uscita>

Ogni immagine si disegna con DrawTextureNPatch: i bordi (BORDER px) restano fissi, il centro si allunga. Il fondo dei
pannelli è scuro e uniforme, perché il testo resti leggibile; la venatura e i ferri stanno sui bordi.
"""
import math
import os
import sys

import bpy

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
PX = 100.0  # pixel per unità di Blender

# (nome, larghezza px, altezza px, bordo px, stile)
SKINS = [
    ("panel", 192, 192, 24, "panel"),
    ("topbar", 256, 48, 16, "bar"),
    ("button", 160, 48, 12, "btn"),
    ("button_hover", 160, 48, 12, "btn_hover"),
    ("button_off", 160, 48, 12, "btn_off"),
    ("slot", 72, 72, 11, "slot"),
    ("slot_hover", 72, 72, 11, "slot_hover"),
    ("slot_active", 72, 72, 11, "slot_active"),
]


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def wood(name, base=(0.15, 0.065, 0.022), dark=(0.045, 0.018, 0.006), scale=2.2, rough=0.55, bump=0.35):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (0.6, 9.0, 1.0)
    wave = nt.nodes.new("ShaderNodeTexWave")
    wave.inputs["Scale"].default_value = scale
    wave.inputs["Distortion"].default_value = 2.5
    wave.inputs["Detail"].default_value = 3.0
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 40.0
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.inputs[6].default_value = (*dark, 1)
    mix.inputs[7].default_value = (*base, 1)
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = bump
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], wave.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], noise.inputs["Vector"])
    math_n = nt.nodes.new("ShaderNodeMath"); math_n.operation = "MULTIPLY_ADD"
    math_n.inputs[1].default_value = 0.25
    nt.links.new(noise.outputs["Fac"], math_n.inputs[0])
    nt.links.new(wave.outputs["Fac"], math_n.inputs[2])
    nt.links.new(math_n.outputs[0], mix.inputs["Factor"])
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    nt.links.new(wave.outputs["Fac"], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = rough
    return m


def flat(name, col, rough=0.6, metal=0.0, bump=0.0, nscale=60.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if rough >= 1.0:
        b.inputs["Specular IOR Level"].default_value = 0.0
    if bump:
        n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = nscale
        bp = nt.nodes.new("ShaderNodeBump"); bp.inputs["Strength"].default_value = bump
        nt.links.new(n.outputs["Fac"], bp.inputs["Height"])
        nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    return m


def box(c, s, m, bevel=0.0, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=c, rotation=rot)
    o = bpy.context.active_object
    o.scale = s
    bpy.ops.object.transform_apply(scale=True)
    if bevel:
        md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = 3
    o.data.materials.append(m)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def stud(c, r, m):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=r, location=c, segments=16, ring_count=8)
    o = bpy.context.active_object
    o.scale = (1, 1, 0.55)
    o.data.materials.append(m)
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def frame(w, h, bw, depth, m, bevel):
    """Quattro listelli (i lunghi sopra i corti, giunti a 45° simulati da una fuga)."""
    box((0, h / 2 - bw / 2, depth / 2), (w, bw, depth), m, bevel)
    box((0, -h / 2 + bw / 2, depth / 2), (w, bw, depth), m, bevel)
    box((-w / 2 + bw / 2, 0, depth / 2), (bw, h - 2 * bw + 0.002, depth * 0.96), m, bevel)
    box((w / 2 - bw / 2, 0, depth / 2), (bw, h - 2 * bw + 0.002, depth * 0.96), m, bevel)


def build(style, w, h, bpx):
    W, H, B = w / PX, h / PX, bpx / PX
    gold = flat("oro", (0.85, 0.62, 0.22), 0.3, 1.0)
    iron = flat("ferro", (0.16, 0.16, 0.17), 0.45, 1.0, 0.15)
    ironl = flat("ferro_chiaro", (0.32, 0.31, 0.3), 0.35, 1.0)
    if style in ("panel", "bar"):
        back = flat("fondo", (0.012, 0.010, 0.009), 1.0, 0.0, 0.04, 90.0)       # cuoio scuro
        box((0, 0, 0.0), (W, H, 0.02), back)
        fw = B * 0.62
        frame(W, H, fw, 0.09, wood("legno"), 0.015)
        # filo d'oro dentro la cornice
        g = B * 0.07
        frame(W - 2 * fw - 0.01, H - 2 * fw - 0.01, g, 0.03, gold, 0.004)
        # cantonali di ferro a squadra con borchie
        c = B * 0.98
        for sx in (-1, 1):
            for sy in (-1, 1):
                x, y = sx * (W / 2 - c / 2 + 0.005), sy * (H / 2 - c / 2 + 0.005)
                if style == "bar":
                    stud((sx * (W / 2 - fw * 0.5), sy * (H / 2 - fw * 0.5), 0.11), B * 0.11, ironl)
                    continue
                box((x, sy * (H / 2 - fw * 0.45), 0.1), (c, fw * 0.8, 0.025), iron, 0.006)
                box((sx * (W / 2 - fw * 0.45), y, 0.1), (fw * 0.8, c, 0.025), iron, 0.006)
                stud((sx * (W / 2 - fw * 0.45), sy * (H / 2 - fw * 0.45), 0.118), B * 0.1, ironl)
                stud((sx * (W / 2 - c + fw * 0.35), sy * (H / 2 - fw * 0.45), 0.115), B * 0.065, ironl)
                stud((sx * (W / 2 - fw * 0.45), sy * (H / 2 - c + fw * 0.35), 0.115), B * 0.065, ironl)
    elif style.startswith("btn"):
        if style == "btn_off":
            m = wood("legno_off", (0.075, 0.07, 0.065), (0.045, 0.042, 0.04), bump=0.15)
            trim = flat("bordo_off", (0.12, 0.11, 0.1), 0.6, 0.6)
        elif style == "btn_hover":
            m = wood("legno_hover", (0.34, 0.16, 0.06), (0.14, 0.06, 0.02))
            trim = gold
        else:
            m = wood("legno_btn", (0.2, 0.09, 0.03), (0.07, 0.03, 0.01))
            trim = flat("ottone", (0.55, 0.42, 0.2), 0.35, 1.0)
        box((0, 0, 0.0), (W, H, 0.02), flat("ombra", (0.02, 0.016, 0.014), 0.9))
        box((0, 0, 0.04), (W - 0.03, H - 0.03, 0.08), m, B * 0.35)                   # tavoletta smussata
        frame(W - 0.02, H - 0.02, B * 0.16, 0.1, trim, 0.004)
        for sx in (-1, 1):
            for sy in (-1, 1):
                stud((sx * (W / 2 - B * 0.42), sy * (H / 2 - B * 0.42), 0.105), B * 0.1, trim)
    else:  # caselle delle icone: incassate
        m = wood("legno_slot")
        rim = gold if style == "slot_active" else (flat("ottone", (0.62, 0.48, 0.24), 0.35, 1.0) if style == "slot_hover" else iron)
        box((0, 0, 0.0), (W, H, 0.02), flat("fondo_slot", (0.016, 0.014, 0.012), 1.0, 0.0, 0.04))
        frame(W, H, B * 0.62, 0.08, m, 0.01)
        frame(W - 2 * B * 0.62 + 0.005, H - 2 * B * 0.62 + 0.005, B * 0.14, 0.04, rim, 0.003)
        for sx in (-1, 1):
            for sy in (-1, 1):
                stud((sx * (W / 2 - B * 0.31), sy * (H / 2 - B * 0.31), 0.085), B * 0.11, rim if style != "slot" else ironl)


def render(name, w, h):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 48
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.film_transparent = True
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w"); sc.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.5, 0.5, 0.55, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.3
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = max(w, h) / PX
    co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); sc.camera = co
    co.location = (0, 0, 5)
    ld = bpy.data.lights.new("sole", "SUN"); ld.energy = 2.6; ld.angle = 0.2
    lo = bpy.data.objects.new("sole", ld); sc.collection.objects.link(lo)
    lo.rotation_euler = (math.radians(38), math.radians(-28), 0)   # luce da in alto a sinistra
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("ok", name, w, h, flush=True)


for name, w, h, bpx, style in SKINS:
    if len(sys.argv) > 2 and not any(f in name for f in sys.argv[2:]):
        continue
    reset()
    build(style, w, h, bpx)
    render(name, w, h)
