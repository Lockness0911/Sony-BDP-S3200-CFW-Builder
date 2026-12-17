#!/bin/sh
# Authoritative DOOM save/config fingerprints — engine slots only (HB054)
# Developer: Lockness01

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

case "$0" in
    */*) _SONY_BINDIR=${0%/*} ;;
    *) _SONY_BINDIR=/usr/bin ;;
esac
# shellcheck disable=SC1090
. "$_SONY_BINDIR/sony_doom_save_paths.sh"

SONY_SAVE_FP_FILE="${SONY_SAVE_FP_FILE:-/dev/shm/sony_doom_import_fp}"
SONY_CONFIG_FP_FILE="${SONY_CONFIG_FP_FILE:-/dev/shm/sony_doom_config_fp}"

sony_doom_fp_digest()
{
    FILE="$1"
    BYTES=$(wc -c < "$FILE" 2>/dev/null | tr -d ' ')
    if command -v cksum >/dev/null 2>&1; then
        CRC=$(cksum < "$FILE" 2>/dev/null | awk '{print $1}')
        echo "${BYTES}:${CRC}"
        return 0
    fi

    CRC=$(awk '
    BEGIN { s = 0 }
    {
        for (i = 1; i <= length($0); i++) {
            c = substr($0, i, 1)
            s = (s * 31 + index("@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~ ", c)) % 2147483647
        }
        s = (s * 31 + 10) % 2147483647
    }
    END { print s }
    ' "$FILE" 2>/dev/null)
    echo "${BYTES}:${CRC}"
}

sony_doom_active_save_subdir()
{
    SRC="$1"

    if [ -z "$SRC" ]; then
        return 1
    fi

    if [ -d "$SRC/$SONY_SAVEGAME_DIR" ]; then
        n=0
        while [ "$n" -le 7 ]; do
            for base in "doomsav$n.dsg" "doomsav$n.DSG"; do
                if [ -f "$SRC/$SONY_SAVEGAME_DIR/$base" ]; then
                    echo "$SONY_SAVEGAME_DIR"
                    return 0
                fi
            done
            n=$((n + 1))
        done
    fi

    if [ -d "$SRC/$LEGACY_SAVEGAME_DIR" ]; then
        n=0
        while [ "$n" -le 7 ]; do
            for base in "doomsav$n.dsg" "doomsav$n.DSG"; do
                if [ -f "$SRC/$LEGACY_SAVEGAME_DIR/$base" ]; then
                    echo "$LEGACY_SAVEGAME_DIR"
                    return 0
                fi
            done
            n=$((n + 1))
        done
    fi

    return 1
}

sony_doom_save_fp_emit()
{
    DIR="$1"
    SUB=""
    n=0

    SUB=$(sony_doom_active_save_subdir "$DIR") || return 0

    while [ "$n" -le 7 ]; do
        for base in "doomsav$n.dsg" "doomsav$n.DSG"; do
            FILE="$DIR/$SUB/$base"
            [ -f "$FILE" ] || continue
            DIG=$(sony_doom_fp_digest "$FILE")
            echo "$SUB/$base:$DIG"
        done
        n=$((n + 1))
    done
}

sony_doom_save_fp_store()
{
    DIR="$1"
    OUT="${2:-$SONY_SAVE_FP_FILE}"

    sony_doom_save_fp_emit "$DIR" > "$OUT" 2>/dev/null || : > "$OUT"
}

sony_doom_save_slot_files_present()
{
    DIR="$1"
    SUB=""
    n=0

    SUB=$(sony_doom_active_save_subdir "$DIR") || return 1

    while [ "$n" -le 7 ]; do
        for base in "doomsav$n.dsg" "doomsav$n.DSG"; do
            [ -f "$DIR/$SUB/$base" ] && return 0
        done
        n=$((n + 1))
    done

    return 1
}

sony_doom_save_fp_compare()
{
    DIR="$1"
    STORED="${2:-$SONY_SAVE_FP_FILE}"
    TMP="${3:-$DIR/.sony_save_fp_check}"

    if ! sony_doom_save_fp_emit "$DIR" > "$TMP" 2>/dev/null; then
        : > "$TMP"
    fi

    if sony_doom_save_slot_files_present "$DIR"; then
        if [ ! -s "$TMP" ]; then
            return 2
        fi
    fi

    if [ ! -s "$STORED" ]; then
        if [ ! -s "$TMP" ]; then
            return 0
        fi
        return 1
    fi
    if [ ! -s "$TMP" ]; then
        return 1
    fi
    if [ "$(cat "$STORED")" = "$(cat "$TMP")" ]; then
        return 0
    fi
    return 1
}

sony_doom_config_fp_emit()
{
    DIR="$1"

    for CFG in default.cfg doom.cfg; do
        FILE="$DIR/$CFG"
        [ -f "$FILE" ] || continue
        DIG=$(sony_doom_fp_digest "$FILE")
        echo "$CFG:$DIG"
    done
}

sony_doom_config_fp_store()
{
    DIR="$1"
    OUT="${2:-$SONY_CONFIG_FP_FILE}"

    sony_doom_config_fp_emit "$DIR" > "$OUT" 2>/dev/null || : > "$OUT"
}

sony_doom_config_fp_compare()
{
    DIR="$1"
    STORED="${2:-$SONY_CONFIG_FP_FILE}"
    TMP="${3:-$DIR/.sony_config_fp_check}"

    if ! sony_doom_config_fp_emit "$DIR" > "$TMP" 2>/dev/null; then
        : > "$TMP"
    fi

    if [ -f "$DIR/default.cfg" ] || [ -f "$DIR/doom.cfg" ]; then
        if [ ! -s "$TMP" ]; then
            return 2
        fi
    fi

    if [ ! -s "$STORED" ]; then
        if [ ! -s "$TMP" ]; then
            return 0
        fi
        return 1
    fi
    if [ ! -s "$TMP" ]; then
        return 1
    fi
    if [ "$(cat "$STORED")" = "$(cat "$TMP")" ]; then
        return 0
    fi
    return 1
}

CMD="${1:-}"
shift || :

case "$CMD" in
    save-emit)
        [ -n "${1:-}" ] || exit 2
        sony_doom_save_fp_emit "$1"
        ;;
    save-store)
        [ -n "${1:-}" ] || exit 2
        sony_doom_save_fp_store "$1" "${2:-}"
        ;;
    save-cmp)
        [ -n "${1:-}" ] || exit 2
        sony_doom_save_fp_compare "$1" "${2:-}" "${3:-}"
        ;;
    config-emit)
        [ -n "${1:-}" ] || exit 2
        sony_doom_config_fp_emit "$1"
        ;;
    config-store)
        [ -n "${1:-}" ] || exit 2
        sony_doom_config_fp_store "$1" "${2:-}"
        ;;
    config-cmp)
        [ -n "${1:-}" ] || exit 2
        sony_doom_config_fp_compare "$1" "${2:-}" "${3:-}"
        ;;
    *)
        echo "usage: $0 save-emit|save-store|save-cmp|config-emit|config-store|config-cmp DIR [FILE]" >&2
        exit 2
        ;;
esac