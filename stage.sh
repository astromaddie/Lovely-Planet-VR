#!/bin/sh
# Build a separate VR copy from a clean GOG installation.
set -eu
if [ "$#" -ne 2 ] && ! { [ "$#" -eq 3 ] && [ "$3" = --smoke ]; }; then
    echo "Usage: $0 GOG_DIRECTORY NEW_VR_DIRECTORY [--smoke]" >&2
    exit 1
fi
src=$(cd "$(dirname "$0")" && pwd)
game=$(cd "$1" && pwd -P)
d=$game/LovelyPlanet_Data/Managed
dest=$(realpath -m "$2")
case "$dest/" in "$game/"*) echo "Choose a folder outside the game" >&2; exit 1;; esac
if test -e "$dest"; then echo "Destination already exists" >&2; exit 1; fi
: "${CECIL:=/usr/lib/mono/gac/Mono.Cecil/0.11.0.0__0738eb9f132ed756/Mono.Cecil.dll}"
echo "8d0ca050c386abc7ba4746de49c1ecd3062f268a2c4d9b1d803b2d88200b1b3b  $d/Assembly-UnityScript.dll" | sha256sum -c -
work=$(mktemp -d)
trap 'test -d "$work" && rm -r "$work"' EXIT
sh "$src/build.sh" "$work" "${3:-}"
mcs -r:"$CECIL" -out:"$work/Patch.exe" "$src/Patch.cs"
if [ "${3:-}" = --smoke ]; then
    set -- -define:LP_TEST "$src/tests/Smoke.cs"
else
    set --
fi
if [ "${LP_DUAL:-0}" != 1 ]; then
    sh "$src/stereo/build.sh" "$work"
    set -- -define:LP_STEREO "$@"
fi
mcs -noconfig -nostdlib -target:library -r:"$d/mscorlib.dll" -r:"$d/System.dll" \
    -r:"$d/UnityEngine.dll" -r:"$d/Assembly-UnityScript.dll" \
    -r:"$d/Boo.Lang.dll" -r:"$d/UnityScript.Lang.dll" \
    -out:"$work/FrameVR.dll" "$src/FrameVR.cs" "$src/Arms.cs" "$src/Controls.cs" "$src/MenuPointer.cs" "$src/stereo/SinglePass.cs" "$@"
mono "$work/Patch.exe" "$d/Assembly-UnityScript.dll" "$work/FrameVR.dll" "$work/patched.dll"
mkdir "$dest"
cp -R "$game/LovelyPlanet_Data" "$dest/"
cp "$game/LovelyPlanet.exe" "$work/openvr_api.dll" "$dest/"
cp "$work/LPBridge.dll" "$dest/LovelyPlanet_Data/Plugins/"
if test -f "$work/LPStereo.dll"; then
    cp "$work/LPStereo.dll" "$dest/LovelyPlanet_Data/Plugins/"
    cp "$work/d3d11.dll" "$dest/"
fi
cp "$work/FrameVR.dll" "$dest/LovelyPlanet_Data/Managed/"
cp "$work/patched.dll" "$dest/LovelyPlanet_Data/Managed/Assembly-UnityScript.dll"
python3 "$src/preload.py" "$dest/LovelyPlanet_Data"
python3 "$src/bindings.py" "$dest"
head -n 1 "$src/LaunchOptions.txt"
