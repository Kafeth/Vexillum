#!/usr/bin/env bash
# Compila Vexillum per il browser (WebAssembly) in dist/web: index.html, main.js e _framework/.
# Serve il .NET SDK 10 con il workload wasm-tools:  dotnet workload install wasm-tools
# Prova locale:  python3 -m http.server -d dist/web 8080  e apri http://localhost:8080
set -euo pipefail
cd "$(dirname "$0")/Vexillum.Web"
# raylib.a (Raylib-cs) è compilato con un emscripten più recente di quello del workload: il suo wasm-opt
# rifiuta alcune funzioni wasm che raylib usa: un piccolo filtro toglie le opzioni sconosciute e le abilita tutte.
for B in "${DOTNET_ROOT:-$HOME/.dotnet}"/packs/Microsoft.NET.Runtime.Emscripten.*.Sdk.*/*/tools/bin /usr/lib/dotnet/packs/Microsoft.NET.Runtime.Emscripten.*.Sdk.*/*/tools/bin; do
  [ -x "$B/wasm-opt" ] || continue
  [ -f "$B/wasm-opt.real" ] || mv "$B/wasm-opt" "$B/wasm-opt.real"
  cat > "$B/wasm-opt" <<W
#!/usr/bin/env bash
args=()
for a in "\$@"; do case "\$a" in --enable-bulk-memory-opt|--enable-call-indirect-overlong) ;; *) args+=("\$a");; esac; done
exec "$B/wasm-opt.real" "\${args[@]}" --all-features
W
  chmod +x "$B/wasm-opt"
done
OUT="../dist/web"
rm -rf "$OUT"; mkdir -p "$(dirname "$OUT")"
dotnet publish -c Release "$@"
cp -r bin/Release/net10.0/browser-wasm/AppBundle "$OUT"
rm -f "$OUT"/_framework/*.map "$OUT"/_framework/*.symbols "$OUT"/package.json "$OUT"/.stamp
# Alcuni hosting (es. le pagine di claude.ai) riservano i nomi che iniziano con "_": la cartella diventa "framework"
mv "$OUT/_framework" "$OUT/framework"
python3 ../make-offline.py
echo "Pronto: $(cd "$OUT" && pwd)  ($(du -sh "$OUT" | cut -f1))"
