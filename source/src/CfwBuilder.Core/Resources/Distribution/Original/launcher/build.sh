#!/usr/bin/env bash
# Sony Homebrew launcher ARM build. The program reads hb_runtime_identity.sh.
# Developer: Lockness01
set -euo pipefail

cd "$(dirname "$0")"

HERE="$(cd "$(dirname "$0")" && pwd)"
SONY_CFW_ROOT="${SONY_CFW_ROOT:-$HOME/Sony_CFW}"
DFB="$SONY_CFW_ROOT/source/directfb/DirectFB/DirectFB/DirectFB-1.2.7"
BUILD_DFB="$SONY_CFW_ROOT/directfb_build"
ROOT="$SONY_CFW_ROOT/rootfs_0181_original"
PROJECT="$HERE"
while [ ! -d "$PROJECT/Source_Code" ] && [ "$PROJECT" != "/" ]; do
    PROJECT="$(dirname "$PROJECT")"
done
if [ ! -d "$PROJECT/Source_Code" ]; then
    echo "ERROR: project root not found from $HERE" >&2
    exit 1
fi
REF043="$PROJECT/Development/Native_Apps/Homebrew_Launcher/Release/sony_homebrew_v0.4.3_stripped"
HELLO="$PROJECT/Development/Native_Apps/Hello_DirectFB/hello_directfb"

CC=arm-linux-gnueabi-gcc
LD=arm-linux-gnueabi-ld
STRIP=arm-linux-gnueabi-strip

ARCH_FLAGS=(
    -march=armv6kz
    -marm
    -mfloat-abi=soft
)

SONY_ABI_FLAGS=(
    -D_TIME_BITS=32
    -D_FILE_OFFSET_BITS=64
)

CFLAGS_BASE=(
    "${ARCH_FLAGS[@]}"
    -O2
    -fno-pie
    -fno-stack-protector
    -DHB_SONY_LEGACY
    "${SONY_ABI_FLAGS[@]}"
    -Wall
    -Wextra
    -I"$BUILD_DFB/include"
    -I"$BUILD_DFB/lib"
    -I"$BUILD_DFB"
    -I"$DFB/include"
    -I"$DFB/lib"
    -I"$DFB/src"
    -ISource
    -ffile-prefix-map="$HERE/"=homebrew/
    -ffile-prefix-map="$DFB/"=DirectFB-1.2.7/
    -ffile-prefix-map="$BUILD_DFB/"=directfb-build/
)

CFLAGS_ABI=(
    "${ARCH_FLAGS[@]}"
    -O2
    -fno-pie
    -fno-stack-protector
    -DHB_SONY_LEGACY
    "${SONY_ABI_FLAGS[@]}"
)

SOURCES=(
    main.c
    graphics.c
    input.c
    filemanager.c
    filebrowser.c
    browser_session.c
    storage.c
    system_screens.c
)

mkdir -p Build Release Validation
rm -f Build/*.o Build/sony_homebrew_069

echo "=== Legacy ABI verification (compile-only) ==="
"$CC" "${CFLAGS_ABI[@]}" -c Source/compat_abi_check.c \
    -o Build/compat_abi_check.o
echo "ABI assertions: PASS"

OBJECTS=()
for src in "${SOURCES[@]}"; do
    obj="Build/${src%.c}.o"
    "$CC" "${CFLAGS_BASE[@]}" -c "Source/$src" -o "$obj"
    OBJECTS+=("$obj")
done

"$CC" "${ARCH_FLAGS[@]}" -c start.S -o Build/start.o
OBJECTS+=(Build/start.o)

"$LD" \
    -m armelf_linux_eabi \
    --hash-style=sysv \
    --dynamic-linker=/lib/ld-linux.so.3 \
    -rpath-link "$ROOT/lib" \
    -rpath-link "$ROOT/usr/lib" \
    -L"$ROOT/lib" \
    -L"$ROOT/usr/lib" \
    -o Build/sony_homebrew_069 \
    "${OBJECTS[@]}" \
    -l:libdirectfb-1.2.so.0.7.0 \
    -l:libdirect-1.2.so.0 \
    -l:libfusion-1.2.so.0 \
    -l:libpthread.so.0 \
    -l:libdl.so.2 \
    -l:librt.so.1 \
    -l:libm.so.6 \
    -l:libc.so.6 \
    -l:ld-linux.so.3 \
    -l:libgcc_s.so.1 \
    -l:libz.so.1

cp Build/sony_homebrew_069 Release/sony_homebrew_069
"$STRIP" -o Release/sony_homebrew_069_stripped Release/sony_homebrew_069

echo "=== Graphics trial binary (default Sony link; USB LD_LIBRARY_PATH at runtime) ==="
"$CC" "${CFLAGS_BASE[@]}" -c gfx_trial/dfb_gfx_trial.c -o Build/dfb_gfx_trial.o
"$LD" \
    -m armelf_linux_eabi \
    --hash-style=sysv \
    --dynamic-linker=/lib/ld-linux.so.3 \
    -rpath-link "$ROOT/lib" \
    -rpath-link "$ROOT/usr/lib" \
    -L"$ROOT/lib" \
    -L"$ROOT/usr/lib" \
    -o Build/dfb_gfx_trial \
    Build/dfb_gfx_trial.o \
    Build/start.o \
    -l:libdirectfb-1.2.so.0.7.0 \
    -l:libdirect-1.2.so.0 \
    -l:libfusion-1.2.so.0 \
    -l:libpthread.so.0 \
    -l:libdl.so.2 \
    -l:librt.so.1 \
    -l:libm.so.6 \
    -l:libc.so.6 \
    -l:ld-linux.so.3 \
    -l:libgcc_s.so.1 \
    -l:libz.so.1
"$STRIP" -o Release/dfb_gfx_trial_stripped Build/dfb_gfx_trial

echo "=== SHA-256 utility. BusyBox is not replaced. ==="
"$CC" "${ARCH_FLAGS[@]}" -O2 -fno-pie -fno-stack-protector -Wall -Wextra \
    "${SONY_ABI_FLAGS[@]}" \
    -c tools/sha256sum.c -o Build/sha256sum.o
"$LD" \
    -m armelf_linux_eabi \
    --hash-style=sysv \
    --dynamic-linker=/lib/ld-linux.so.3 \
    -L"$ROOT/lib" \
    -o Build/sha256sum \
    Build/sha256sum.o \
    Build/start.o \
    -l:libc.so.6 \
    -l:ld-linux.so.3 \
    -l:libgcc_s.so.1
"$STRIP" -o Release/sha256sum_stripped Build/sha256sum
glibc=$(arm-linux-gnueabi-objdump -T Release/sha256sum_stripped | grep -o 'GLIBC_[0-9.]*' | sort -u)
extra=$(printf '%s\n' "$glibc" | grep -v -E '^(GLIBC_2\.4|GLIBC_2\.7)$' || true)
if [ -n "$extra" ]; then
    echo "FAIL: sha256sum needs $extra" >&2
    exit 1
fi
echo "$glibc"


{
    echo "Sony Homebrew launcher built. Release identity is read at runtime."
    echo "Developer: Lockness01"
    echo "Build: $(date -u +%Y-%m-%dT%H:%M:%SZ)"
    file Build/sony_homebrew_069
    ls -l Build/sony_homebrew_069 Release/sony_homebrew_069_stripped
    arm-linux-gnueabi-readelf -h Build/sony_homebrew_069
    arm-linux-gnueabi-readelf -A Build/sony_homebrew_069
    echo "--- NEEDED ---"
    arm-linux-gnueabi-readelf -d Build/sony_homebrew_069 | grep NEEDED || true
    echo "--- GLIBC versions ---"
    arm-linux-gnueabi-objdump -T Build/sony_homebrew_069 | grep GLIBC_ | sed 's/.*GLIBC_/GLIBC_/' | sort -u || true
    echo "--- Entry symbol ---"
    arm-linux-gnueabi-readelf -h Build/sony_homebrew_069 | grep Entry
    arm-linux-gnueabi-nm Build/sony_homebrew_069 | grep ' _start' || true
    echo "--- Compare NEEDED (Hello_DirectFB) ---"
    arm-linux-gnueabi-readelf -d "$HELLO" | grep NEEDED || true
    echo "--- Compare NEEDED (0.4.3 stripped) ---"
    arm-linux-gnueabi-readelf -d "$REF043" | grep NEEDED || true
    echo "--- Rootfs libraries ---"
    for lib in libdirectfb-1.2.so.0 libdirect-1.2.so.0 libfusion-1.2.so.0 \
        libpthread.so.0 libdl.so.2 librt.so.1 libm.so.6 libc.so.6 \
        ld-linux.so.3 libgcc_s.so.1 libz.so.1; do
        if [ -e "$ROOT/lib/$lib" ] || [ -e "$ROOT/usr/lib/$lib" ]; then
            echo "OK $lib"
        else
            echo "MISSING $lib"
        fi
    done
    sha256sum Build/sony_homebrew_069 Release/sony_homebrew_069_stripped \
        Release/dfb_gfx_trial_stripped Release/sha256sum_stripped
} | tee Validation/build_069.log

echo "BUILD SUCCESSFUL"