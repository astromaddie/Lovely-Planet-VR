#!/bin/sh
# Run with a disposable output directory. No Unity or Windows SDK required.
set -eu
src=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$1"
cd "$1"
base=https://raw.githubusercontent.com/ValveSoftware/openvr/ae46a8dd0172580648c8922658a100439115d3eb
fetch() {
    test -f "$1" || curl -fsSL "$base/$2" -o "$1"
    echo "$3  $1" | sha256sum -c -
}
fetch openvr_capi.h headers/openvr_capi.h c80f5733e2381afb4012eb1625c603930388c9cc6030b8fe161ad044c35637c7
fetch openvr_api.dll bin/win32/openvr_api.dll 6fed734924b4b38faa6417a6c711e3a78d1b162b1fd3042b7d9908ec8d41d2b5
imports() {
    name=$1
    shift
    printf 'LIBRARY %s.dll\nEXPORTS\n' "$name" > "$name.def"
    printf '%s\n' "$@" >> "$name.def"
    llvm-dlltool -k -m i386 -d "$name.def" -l "$name.lib"
}
flags=
if [ "${2:-}" = --smoke ]; then
    flags=-DLP_TEST
    imports kernel32 GetModuleHandleExA@12 QueryPerformanceCounter@4 QueryPerformanceFrequency@4 GetSystemTimeAsFileTime@4
else
    imports kernel32 GetModuleHandleExA@12
fi
imports openvr_api VR_InitInternal VR_GetGenericInterface VR_ShutdownInternal
imports msvcrt _fullpath clock memset memcpy sqrt fopen fclose fprintf fwrite remove strcmp _fltused
clang $flags -target i686-pc-windows-msvc -ffreestanding -fno-stack-protector -std=c11 -I. -O2 -Wall -Werror -c "$src/bridge.c" -o bridge.obj
lld-link /timestamp:0 /dll /noentry /nodefaultlib /machine:x86 /out:LPBridge.dll \
    bridge.obj kernel32.lib msvcrt.lib openvr_api.lib
