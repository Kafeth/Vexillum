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
rm -f Vexillum-win-x64.zip
if command -v zip >/dev/null 2>&1; then (cd win-x64 && zip -qr ../Vexillum-win-x64.zip .); else python3 -c "import shutil; shutil.make_archive('Vexillum-win-x64','zip','win-x64')"; fi
echo "Pronto: $(pwd)/win-x64/Vexillum.exe  e  $(pwd)/Vexillum-win-x64.zip"
