#!/usr/bin/env bash
# Compila Vexillum per Windows x64 come singolo eseguibile autonomo (non richiede .NET installato) e crea lo zip.
# Uso: ./build-windows.sh            (da Linux, macOS o Windows con bash; serve il .NET SDK 8)
set -euo pipefail
cd "$(dirname "$0")/Vexillum.Desktop"
OUT="../dist/win-x64"
rm -rf "$OUT"
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false \
  -o "$OUT"
cd ../dist
# Multigiocatore: cloudflared (Cloudflare, licenza Apache-2.0) accanto al gioco, per creare il link pubblico.
# Se non c'è rete lo zip esce senza e il gioco spiega come aggiungerlo.
CF="cloudflared-windows-amd64.exe"
if [ ! -f "$CF" ]; then curl -sSL --max-time 180 -o "$CF" "https://github.com/cloudflare/cloudflared/releases/latest/download/$CF" || rm -f "$CF"; fi
if [ -f "$CF" ] && [ "$(wc -c < "$CF")" -gt 10000000 ]; then cp "$CF" win-x64/cloudflared.exe; else echo "ATTENZIONE: cloudflared non scaricato, zip senza tunnel"; rm -f "$CF"; fi
rm -f Vexillum-win-x64.zip
if command -v zip >/dev/null 2>&1; then (cd win-x64 && zip -qr ../Vexillum-win-x64.zip .); else python3 -c "import shutil; shutil.make_archive('Vexillum-win-x64','zip','win-x64')"; fi
echo "Pronto: $(pwd)/win-x64/Vexillum.exe  e  $(pwd)/Vexillum-win-x64.zip"
