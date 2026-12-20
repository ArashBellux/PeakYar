#!/usr/bin/env bash
# Builds PeakYar.exe from source. Works on Linux, or on Windows inside WSL.
#
#   sudo apt install mono-mcs mono-runtime curl unzip python3-pip
#   pip install fonttools uharfbuzz shapely pillow
#   ./build.sh "/path/to/PEAK/PEAK_Data/Managed"
#
# The game's own files are only read, to compile against them. They are never copied into PeakYar
# and are not part of this repository. Use an untouched game folder (press RESTORE GAME first).
set -euo pipefail
GAME="${1:?Usage: ./build.sh /path/to/PEAK/PEAK_Data/Managed}"
GAME="$(cd "$GAME" && pwd)"
ROOT="$(cd "$(dirname "$0")" && pwd)"; OUT="$ROOT/build"; mkdir -p "$OUT/pkg"; cd "$OUT"

get() { # name version
  [ -d "pkg/$1" ] && return
  curl -fsSL "https://api.nuget.org/v3-flatcontainer/$1/$2/$1.$2.nupkg" -o "pkg/$1.zip"
  unzip -qo "pkg/$1.zip" -d "pkg/$1"
}
get mono.cecil 0.11.6
get microsoft.netframework.referenceassemblies.net48 1.0.3

cp "$ROOT"/src/*.cs "$ROOT"/tools/*.py "$ROOT"/assets/flag.png "$ROOT"/assets/qr.txt "$ROOT"/assets/fonts/*.ttf .
cp pkg/mono.cecil/lib/net40/Mono.Cecil.dll .
python3 gen_text.py     # lettering for the window
python3 gen_atlas.py    # lettering for the panel inside the game

refs=(); for d in "$GAME"/*.dll; do case "$d" in */PeakYar.Mod.dll) ;; *) refs+=("-r:$d") ;; esac; done
mcs -langversion:5 -nowarn:1701,1702 -target:library -nostdlib -noconfig -optimize+ \
    -out:PeakYar.Mod.dll -resource:atlas.bin "${refs[@]}" Mod.cs Panel.cs

F=pkg/microsoft.netframework.referenceassemblies.net48/build/.NETFramework/v4.8
mcs -langversion:5 -target:winexe -platform:anycpu -nostdlib -noconfig -optimize+ -out:PeakYar.exe \
    -resource:Mono.Cecil.dll -resource:PeakYar.Mod.dll -resource:flag.png -resource:text.bin -resource:qr.txt \
    -r:Mono.Cecil.dll -r:$F/mscorlib.dll -r:$F/System.dll -r:$F/System.Core.dll -r:$F/System.Drawing.dll -r:$F/System.Windows.Forms.dll \
    App.cs Patcher.cs
echo; echo "Done: $OUT/PeakYar.exe"; sha256sum PeakYar.exe
