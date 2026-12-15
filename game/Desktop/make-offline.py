#!/usr/bin/env python3
"""Crea dist/Vexillum-offline.html: la build web (dist/web, da build-web.sh) in un solo file HTML
che si apre con doppio clic, senza server. I file del gioco sono dentro la pagina, compressi (gzip + base64),
e il caricatore di .NET li riceve come blob."""
import base64, gzip, os, sys

root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "dist")
web = os.path.join(root, "web")
mime = {".js": "text/javascript", ".wasm": "application/wasm", ".json": "application/json", ".ttf": "font/ttf"}
blocks, names = [], []
for dirpath, _, files in os.walk(os.path.join(web, "framework")):
    for f in sorted(files):
        data = open(os.path.join(dirpath, f), "rb").read()
        if f == "dotnet.native.js":
            old = b'new URL("dotnet.native.wasm",import.meta.url)'
            assert data.count(old) == 1
            data = data.replace(old, b'new URL("dotnet.native.wasm","http://vexillum.offline/framework/")')
        if f == "dotnet.js":
            # caricato da un blob, dotnet.js non ricaverebbe una cartella valida dal proprio indirizzo:
            # gliene diamo una fittizia, tanto ogni file passa dal caricatore di main.js
            old = b"const t=/*! webpackIgnore: true */import.meta.url,"
            assert data.count(old) == 1
            data = data.replace(old, b'const t="http://vexillum.offline/framework/dotnet.js",')
        b64 = base64.b64encode(gzip.compress(data, 9)).decode()
        i = len(names)
        names.append((f, mime.get(os.path.splitext(f)[1], "application/octet-stream")))
        blocks.append(f'<script type="application/octet-stream" id="vx{i}">{b64}</script>')
main = open(os.path.join(web, "main.js"), encoding="utf-8").read()
main_b64 = base64.b64encode(main.encode()).decode()
boot = """<script type="module">
{
const names = %s;
const status = document.getElementById('status'), bar = document.getElementById('bar');
const files = {};
for (let i = 0; i < names.length; i++) {
  status.textContent = 'Preparazione dei file del gioco ' + (i + 1) + ' / ' + names.length;
  bar.style.width = Math.round((i + 1) * 100 / names.length) + '%%';
  const el = document.getElementById('vx' + i);
  const bin = Uint8Array.from(atob(el.textContent), c => c.charCodeAt(0));
  el.remove();
  const raw = await new Response(new Blob([bin]).stream().pipeThrough(new DecompressionStream('gzip'))).arrayBuffer();
  files[names[i][0]] = URL.createObjectURL(new Blob([raw], { type: names[i][1] }));
}
window.VEXILLUM_FILES = files;
const main = URL.createObjectURL(new Blob([Uint8Array.from(atob('%s'), c => c.charCodeAt(0))], { type: 'text/javascript' }));
await import(main);
}
</script>""" % ([n for n in names].__repr__().replace("(", "[").replace(")", "]").replace("'", '"'), main_b64)
html = open(os.path.join(web, "index.html"), encoding="utf-8").read()
tag = '<script type="module" src="./main.js"></script>'
assert tag in html
html = html.replace(tag, "\n".join(blocks) + "\n" + boot)
out = os.path.join(root, "Vexillum-offline.html")
open(out, "w", encoding="utf-8").write(html)
print("Pronto:", out, "(%.1f MB)" % (os.path.getsize(out) / 1e6))
