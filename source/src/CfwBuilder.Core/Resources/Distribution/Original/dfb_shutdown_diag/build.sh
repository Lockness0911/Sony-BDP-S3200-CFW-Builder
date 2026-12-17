#!/usr/bin/env bash
# Build dfb_shutdown_diag for BDP-S3200 (ARMv6 soft-float).
# Developer: Lockness01

set -euo pipefail

cd "$(dirname "$0")"

SONY_CFW_ROOT="${SONY_CFW_ROOT:-$HOME/Sony_CFW}"
DFB="${DFB:-$SONY_CFW_ROOT/source/directfb/DirectFB/DirectFB/DirectFB-1.2.7}"
BUILD="${BUILD:-$SONY_CFW_ROOT/directfb_build}"
ROOT="${SONY_CFW_ROOT}/rootfs_0181_original"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

if [[ ! -e "$ROOT/lib/libc.so.6" && ! -e "$ROOT/lib/libc.so" ]]; then
    echo "ERROR: invalid ROOT (missing libc): $ROOT" >&2
    exit 1
fi

CC="${CROSS_COMPILE:-arm-linux-gnueabi-}gcc"
LD="${CROSS_COMPILE:-arm-linux-gnueabi-}ld"

if ! command -v "$CC" >/dev/null 2>&1; then
    echo "ERROR: cross compiler not found: $CC" >&2
    echo "Install arm-linux-gnueabi-gcc or set CROSS_COMPILE." >&2
    exit 127
fi

CFLAGS=(
    -march=armv6kz
    -marm
    -mfloat-abi=soft
    -O2
    -fno-pie
    -fno-stack-protector
    -Wall
    -Wextra
    -I"$BUILD/include"
    -I"$BUILD/lib"
    -I"$BUILD"
    -I"$DFB/include"
    -I"$DFB/lib"
    -I"$DFB/src"
    -ffile-prefix-map="$SCRIPT_DIR/"=dfb_shutdown_diag/
    -ffile-prefix-map="$DFB/"=DirectFB-1.2.7/
    -ffile-prefix-map="$BUILD/"=directfb-build/
)

"$CC" "${CFLAGS[@]}" -c main.c -o main.o
"$CC" "${CFLAGS[@]}" -c start.S -o start.o

"$LD" \
    -m armelf_linux_eabi \
    --dynamic-linker=/lib/ld-linux.so.3 \
    --hash-style=sysv \
    -rpath-link "$ROOT/lib" \
    -rpath-link "$ROOT/usr/lib" \
    -L"$ROOT/lib" \
    -L"$ROOT/usr/lib" \
    -o dfb_shutdown_diag \
    start.o main.o \
    -l:libdirectfb-1.2.so.0.7.0 \
    -l:libdirect-1.2.so.0 \
    -l:libfusion-1.2.so.0 \
    -l:libpthread.so.0 \
    -l:libdl.so.2 \
    -l:libc.so.6 \
    -l:ld-linux.so.3 \
    -l:libgcc_s.so.1 \
    -l:libz.so.1

echo "Using ROOT=$ROOT"

mkdir -p Release
cp -f dfb_shutdown_diag Release/dfb_shutdown_diag
arm-linux-gnueabi-strip -o Release/dfb_shutdown_diag_stripped dfb_shutdown_diag

file dfb_shutdown_diag
sha256sum dfb_shutdown_diag Release/dfb_shutdown_diag_stripped | tee Release/SHA256SUMS.txt

echo "BUILD SUCCESSFUL"
echo "Artifacts:"
echo "  $(pwd)/dfb_shutdown_diag"
echo "  $(pwd)/Release/dfb_shutdown_diag_stripped"