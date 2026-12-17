#!/bin/sh
# Public build for the graphics libraries distributed with Lockness01 CFW Builder.
# Reads this directory plus CC and SYSROOT. Does not read a private development tree.
set -eu

ROOT=$(CDPATH= cd -- "$(dirname "$0")" && pwd)
WORK=${WORK:-"$ROOT/work"}

if [ -z "${CC:-}" ]; then
  echo "Set CC to arm-linux-gnueabi-gcc." >&2
  exit 1
fi
if [ -z "${SYSROOT:-}" ]; then
  echo "Set SYSROOT to a glibc 2.12.2 header and library tree you supply." >&2
  exit 1
fi

CFLAGS="-O3 -ffast-math -pipe -fPIC -fexceptions -fno-stack-protector -D_TIME_BITS=32 -D_FILE_OFFSET_BITS=64 -march=armv6kz -marm -mfloat-abi=soft --sysroot=${SYSROOT}"
LDFLAGS="-Wl,--dynamic-linker=/lib/ld-linux.so.3 -Wl,-rpath,//lib --sysroot=${SYSROOT}"

overlay_directfb() {
  dest=$1
  rm -rf "$dest"
  mkdir -p "$dest"
  cp -a "$ROOT/DirectFB-1.2.7/." "$dest/"
  cp -a "$ROOT/modifications/src/." "$dest/src/"
}

overlay_directfb "$WORK/directfb-core"
(
  cd "$WORK/directfb-core"
  sh ./configure --host=arm-linux-gnueabi \
    CC="$CC" CFLAGS="$CFLAGS" LDFLAGS="$LDFLAGS" \
    --enable-shared --disable-static \
    --enable-mtk=no --enable-jpeg=no --enable-png=no \
    --with-gfxdrivers=none --with-inputdrivers=none --enable-fbdev=no
  make -C lib
  make -C src
)

overlay_directfb "$WORK/directfb-input"
(
  cd "$WORK/directfb-input"
  sh ./configure --host=arm-linux-gnueabi \
    CC="$CC" CFLAGS="$CFLAGS" LDFLAGS="$LDFLAGS" \
    --enable-shared --disable-static \
    --enable-mtk=no --enable-jpeg=no --enable-png=no \
    --with-gfxdrivers=none --with-inputdrivers=lirc,ps2mouse --enable-fbdev=no
  make -C inputdrivers/lirc
  make -C inputdrivers/ps2mouse
)

rm -rf "$WORK/sawman"
mkdir -p "$WORK/sawman"
cp -a "$ROOT/sawman-1.4.0/." "$WORK/sawman/"
(
  cd "$WORK/sawman"
  sh ./configure --host=arm-linux-gnueabi \
    CC="$CC" CFLAGS="$CFLAGS" LDFLAGS="$LDFLAGS" \
    --enable-shared --disable-static
  make
)

echo "libdirectfb_keyboard.so is not built here. keyboard.c includes mtk/mt85.h, and that MediaTek header is not redistributed. See EXCLUSIONS.txt."
echo "Userspace libraries are under $WORK."
echo "The linux-fusion kernel module is separate. The kernel tree is not included."
echo "make -C \"$ROOT/linux-fusion-8.2.0\" KERNEL_SOURCE=<player-kernel> KERNEL_BUILD=<player-kernel> KERNEL_VERSION=2.6.35"
