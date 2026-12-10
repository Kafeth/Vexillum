"""Anteprima di una mappa esportata con `VexillumTool mapdump <id> [per] <file.bin>`.

Uso: python3 render.py file.bin out.png [px]
Rilievo ombreggiato, acqua blu (scura se profonda), zone impraticabili tratteggiate di rosso scuro,
giacimenti (verde = legno, giallo = oro) e basi (cerchi bianchi).
"""
import struct
import sys

import numpy as np
from PIL import Image, ImageDraw


def load(path):
    with open(path, "rb") as f:
        data = f.read()
    off = 0
    grid, size = struct.unpack_from("<if", data, off); off += 8
    h = np.frombuffer(data, "<f4", grid * grid, off).reshape(grid, grid); off += grid * grid * 4
    blk = np.frombuffer(data, "u1", grid * grid, off).reshape(grid, grid); off += grid * grid
    (nd,) = struct.unpack_from("<i", data, off); off += 4
    deps = []
    for _ in range(nd):
        k, x, z = struct.unpack_from("<Bff", data, off); off += 9
        deps.append((k, x, z))
    (ns,) = struct.unpack_from("<i", data, off); off += 4
    starts = []
    for _ in range(ns):
        x, z = struct.unpack_from("<ff", data, off); off += 8
        starts.append((x, z))
    return grid, size, h, blk, deps, starts


def render(path, out, px=900):
    grid, size, h, blk, deps, starts = load(path)
    cell = size / grid
    gz, gx = np.gradient(h, cell)
    light = np.array([-0.6, 0.55, -0.6]); light = light / np.linalg.norm(light)
    n = np.dstack([-gx, np.ones_like(h), -gz]); n /= np.linalg.norm(n, axis=2, keepdims=True)
    shade = np.clip((n @ light) * 0.75 + 0.35, 0.25, 1.2)
    t = np.clip(h / 60.0, 0, 1)[..., None]
    low = np.array([118, 140, 78]); mid = np.array([150, 140, 96]); high = np.array([170, 164, 160])
    col = np.where(t < 0.3, low + (mid - low) * (t / 0.3), mid + (high - mid) * ((t - 0.3) / 0.7))
    col = col * shade[..., None]
    water = h < -0.3
    deep = h < -1.2
    col[water] = col[water] * 0.35 + np.array([70, 120, 170]) * 0.65
    col[deep] = np.array([40, 75, 125])
    # Impraticabile (non acqua): velo rosso scuro
    rock = (blk > 0) & ~deep
    col[rock] = col[rock] * 0.6 + np.array([120, 40, 40]) * 0.4
    img = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8)[::-1], "RGB").resize((px, px), Image.BILINEAR)
    d = ImageDraw.Draw(img)
    s = px / size

    def P(x, z):
        return ((x + size / 2) * s, (size / 2 - z) * s)

    for k, x, z in deps:
        cx, cy = P(x, z); r = 6
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(60, 200, 60) if k == 0 else (240, 210, 40), outline=(0, 0, 0))
    for i, (x, z) in enumerate(starts):
        cx, cy = P(x, z); r = 13
        d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=(255, 255, 255), width=4)
        d.text((cx - 4, cy - 7), "AB"[i % 2], fill=(255, 255, 255))
    img.save(out)


if __name__ == "__main__":
    render(sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 900)
