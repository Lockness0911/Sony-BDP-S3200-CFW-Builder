#!/bin/bash
# Isolated clean DOOM build. Does not read or write Current/Build_Complete.
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
PROJECT="$HERE"
while [ ! -d "$PROJECT/Source_Code" ] && [ "$PROJECT" != "/" ]; do
    PROJECT="$(dirname "$PROJECT")"
done
if [ ! -d "$PROJECT/Source_Code" ]; then
    echo "ERROR: project root not found from $HERE" >&2
    exit 1
fi
SONY_CFW_ROOT="${SONY_CFW_ROOT:-$HOME/Sony_CFW}"
ROOT_FS="${SONY_CFW_ROOT}/rootfs_0181_original"
DFB="${SONY_CFW_ROOT}/source/directfb/DirectFB/DirectFB/DirectFB-1.2.7"
BUILD_DFB="${SONY_CFW_ROOT}/directfb_build"
RC="$HERE"
PORT="${DOOM_PORT:-$HERE}"
DG="${DOOM_ENGINE:-$PROJECT/Development/Native_Apps/DOOM/doomgeneric/doomgeneric}"
WORK="${DOOM_WORK:-$RC/build/doom/obj}"
REL="${DOOM_REL:-$RC/build/doom}"
REF="${PORT}/Release/doom_sony_v236_stripped"
EXPECT="16bc6c6c5cadc71e421de61743c628a95e66618386ed08c6d0cb8d8c581ea2b1"

CC=arm-linux-gnueabi-gcc
LD=arm-linux-gnueabi-ld
STRIP=arm-linux-gnueabi-strip

rm -rf "$WORK" "$REL"
mkdir -p "$WORK" "$REL"

echo "=== toolchain ==="
"$CC" --version | head -1
"$LD" --version | head -1
echo "port=$PORT"
echo "engine=$DG"
echo "sysroot=$ROOT_FS"

ARCH=( -march=armv6kz -marm -mfloat-abi=soft )
ABI=( -D_TIME_BITS=32 -D_FILE_OFFSET_BITS=64 )
# __FILE__ becomes a portable source name. Player path strings are left alone.
MAP=(
    -ffile-prefix-map="$DG/"=doomgeneric/
    -ffile-prefix-map="$PORT/"=sony_doom/
    -ffile-prefix-map="$DFB/"=DirectFB-1.2.7/
    -ffile-prefix-map="$BUILD_DFB/"=directfb-build/
)
ENGINE=(
    "${ARCH[@]}" -O2 -fno-pie -fno-stack-protector
    "${MAP[@]}"
    -DNORMALUNIX -DLINUX -D_DEFAULT_SOURCE -DSNDSERV
    -DSONY_AUTO_SAVE_NAMES -DSONY_USB_IMMEDIATE_SAVE
    -DSONY_REMOTE_QUIT -DSONY_AUDIO_DIAG
    "${ABI[@]}"
    -I"$DG" -I"$PORT"
)
PLATFORM=(
    "${ARCH[@]}" -O2 -fno-pie -fno-stack-protector
    "${MAP[@]}"
    -DNORMALUNIX -DLINUX -D_DEFAULT_SOURCE -DSNDSERV
    "${ABI[@]}"
    -I"$BUILD_DFB/include" -I"$BUILD_DFB/lib" -I"$BUILD_DFB"
    -I"$DFB/include" -I"$DFB/lib" -I"$DG" -I"$PORT"
    -DDG_TEST_LIMIT_MS=0U
)

# Translation units that correspond to the preserved link set.
# Alternate backends in the engine tree are not part of that set.
ENGINE_C=(
    am_map.c d_event.c d_items.c d_iwad.c d_loop.c d_mode.c d_net.c
    doomdef.c doomgeneric.c doomstat.c dstrings.c
    dummy.c
    f_finale.c f_wipe.c
    hu_lib.c hu_stuff.c
    i_cdmus.c i_endoom.c i_input.c i_joystick.c i_scale.c i_timer.c i_video.c
    info.c
    m_argv.c m_bbox.c m_cheat.c m_config.c m_controls.c m_fixed.c m_misc.c m_random.c
    memio.c
    p_ceilng.c p_doors.c p_enemy.c p_floor.c p_inter.c p_lights.c p_map.c
    p_maputl.c p_mobj.c p_plats.c p_pspr.c p_saveg.c p_setup.c p_sight.c
    p_spec.c p_switch.c p_telept.c p_tick.c p_user.c
    r_bsp.c r_data.c r_draw.c r_main.c r_plane.c r_segs.c r_sky.c r_things.c
    s_sound.c sha1.c sounds.c st_lib.c st_stuff.c statdump.c tables.c
    v_video.c
    w_checksum.c w_file.c w_file_stdc.c w_main.c w_wad.c wi_stuff.c z_zone.c
    d_main.c g_game.c i_sound.c m_menu.c
)

echo "=== compile engine ==="
for src in "${ENGINE_C[@]}"; do
    "$CC" "${ENGINE[@]}" -c "$DG/$src" -o "$WORK/${src%.c}.o"
done
"$CC" "${ENGINE[@]}" -DSONY_DOOM_QUIT_TRACE -c "$DG/i_system.c" -o "$WORK/i_system.o"
echo "=== compile port ==="
"$CC" "${ENGINE[@]}" -c "$PORT/sony_doom_port.c" -o "$WORK/sony_doom_port.o"
"$CC" "${PLATFORM[@]}" -c "$PORT/doomgeneric_sony.c" -o "$WORK/doomgeneric_sony.o"
"$CC" "${ARCH[@]}" -c "$PORT/start.S" -o "$WORK/start.o"

mapfile -t OBJS < <(ls "$WORK"/*.o | grep -v '/start.o$' | sort)
OBJS=( "$WORK/start.o" "${OBJS[@]}" )
echo "object_count=${#OBJS[@]}"

echo "=== link ==="
"$LD" \
    -m armelf_linux_eabi \
    --hash-style=sysv \
    --dynamic-linker=/lib/ld-linux.so.3 \
    -rpath-link "$ROOT_FS/lib" \
    -L"$ROOT_FS/lib" \
    -o "$REL/doom_sony_v236" \
    "${OBJS[@]}" \
    -l:libdirectfb-1.2.so.0.7.0 \
    -l:libpthread.so.0 \
    -l:libdl.so.2 \
    -l:librt.so.1 \
    -l:libm.so.6 \
    -l:libc.so.6 \
    -l:ld-linux.so.3 \
    -l:libgcc_s.so.1

"$STRIP" -o "$REL/doom_sony_v236_stripped" "$REL/doom_sony_v236"
echo "=== result ==="
sha256sum "$REL/doom_sony_v236" "$REL/doom_sony_v236_stripped"
stat -c '%n %s' "$REL/doom_sony_v236" "$REL/doom_sony_v236_stripped"
GOT=$(sha256sum "$REL/doom_sony_v236_stripped" | awk '{print $1}')
if [[ "$GOT" == "$EXPECT" ]]; then
    echo "MATCH reference $EXPECT"
else
    echo "DIFFER reference $EXPECT"
    echo "got $GOT"
fi
echo "=== elf ==="
arm-linux-gnueabi-readelf -h "$REL/doom_sony_v236_stripped" | grep -E 'Class|Machine|Flags|Type|Entry'
arm-linux-gnueabi-readelf -A "$REL/doom_sony_v236_stripped" | head -20
echo "--- NEEDED ---"
arm-linux-gnueabi-readelf -d "$REL/doom_sony_v236_stripped" | grep NEEDED
echo "--- GLIBC ---"
arm-linux-gnueabi-objdump -T "$REL/doom_sony_v236_stripped" | grep -o 'GLIBC_[0-9.]*' | sort -u
if strings -a "$REL/doom_sony_v236_stripped" | grep -E '/home/|/mnt/c/' >/dev/null; then
    echo "ERROR: private path remains in DOOM" >&2
    strings -a "$REL/doom_sony_v236_stripped" | grep -E '/home/|/mnt/c/' | head
    exit 1
fi
if [ "${V236_INSTALL_CANDIDATE:-}" = 1 ]; then
    mkdir -p "$RC/components/bin"
    cp -a "$REL/doom_sony_v236_stripped" "$RC/components/bin/doom_sony"
fi
echo "CLEAN_DOOM_DONE"
