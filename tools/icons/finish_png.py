"""Converte i .png.npy lasciati da Blender senza Pillow in PNG (ridotti con Lanczos). Uso: python finish_png.py <cartella> [px]"""
import glob, os, sys
import numpy as np
from PIL import Image
d = sys.argv[1]
px = int(sys.argv[2]) if len(sys.argv) > 2 else 128
for f in glob.glob(os.path.join(d, "*.png.npy")):
    im = Image.fromarray(np.load(f), "RGBA")
    if im.size[0] != px:
        im = im.resize((px, px), Image.LANCZOS)
    im.save(f[:-4]); os.remove(f)
    print("ok", os.path.basename(f[:-4]))
