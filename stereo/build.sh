#!/bin/sh
set -eu
src=$(cd "$(dirname "$0")" && pwd)
: "${MINGW_CC:=i686-w64-mingw32-gcc}"
"$MINGW_CC" -O2 -Wall -Werror -shared -Wl,--kill-at "$src/early.c" -static-libgcc -o "$1/d3d11.dll"
"$MINGW_CC" -O2 -fno-strict-aliasing -std=c11 -Wall -Werror -shared \
    "$src/scene.c" -ldxguid -static-libgcc -o "$1/LPStereo.dll"
