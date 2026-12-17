#!/usr/bin/env bash
# Build dfb_resource_stress for BDP-S3200 (ARMv6 soft-float). Lockness01
set -euo pipefail

cd "$(dirname "$0")"

SONY_CFW_ROOT="${SONY_CFW_ROOT:-$HOME/Sony_CFW}"
DFB="${DFB:-$SONY_CFW_ROOT/source/directfb/DirectFB/DirectFB/DirectFB-1.2.7}"
BUILD="${BUILD:-$SONY_CFW_ROOT/directfb_build}"
ROOT="${SONY_CFW_ROOT}/rootfs_0181_original"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

CC="${CROSS_COMPILE:-arm-linux-gnueabi-}gcc"
LD="${CROSS_COMPILE:-arm-linux-gnueabi-}ld"
STRIP="${CROSS_COMPILE:-arm-linux-gnueabi-}strip"

command -v "$CC" >/dev/null || { echo "missing $CC"; exit 127; }

CFLAGS=(
    -march=armv6kz -marm -mfloat-abi=soft
    -D_TIME_BITS=32 -D_FILE_OFFSET_BITS=64
    -O2 -fno-pie -fno-stack-protector -Wall -Wextra
    -I"$BUILD/include" -I"$BUILD/lib" -I"$BUILD"
    -I"$DFB/include" -I"$DFB/lib" -I"$DFB/src"
    -ffile-prefix-map="$SCRIPT_DIR/"=dfb_resource_stress/
    -ffile-prefix-map="$DFB/"=DirectFB-1.2.7/
    -ffile-prefix-map="$BUILD/"=directfb-build/
)

"$CC" "${CFLAGS[@]}" -c main.c -o main.o
"$CC" "${CFLAGS[@]}" -c start.S -o start.o

"$LD" -m armelf_linux_eabi --hash-style=sysv \
    --dynamic-linker=/lib/ld-linux.so.3 \
    -rpath-link "$ROOT/lib" -rpath-link "$ROOT/usr/lib" \
    -L"$ROOT/lib" -L"$ROOT/usr/lib" \
    -o dfb_resource_stress start.o main.o \
    -l:libdirectfb-1.2.so.0.7.0 \
    -l:libdirect-1.2.so.0 \
    -l:libfusion-1.2.so.0 \
    -l:libpthread.so.0 -l:libdl.so.2 -l:librt.so.1 -l:libm.so.6 \
    -l:libc.so.6 -l:ld-linux.so.3 -l:libgcc_s.so.1 -l:libz.so.1

mkdir -p Release
cp dfb_resource_stress Release/dfb_resource_stress
"$STRIP" -o Release/dfb_resource_stress_stripped Release/dfb_resource_stress

echo "Using ROOT=$ROOT"
file dfb_resource_stress
sha256sum dfb_resource_stress Release/dfb_resource_stress_stripped
echo "BUILD SUCCESSFUL"