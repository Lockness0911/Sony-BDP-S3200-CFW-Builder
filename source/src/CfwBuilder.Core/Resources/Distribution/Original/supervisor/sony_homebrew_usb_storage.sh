#!/bin/sh
# Shared USB discovery + data tree — CFW V10 / Homebrew 0.4.14 (HB054)
# Developer: Lockness01

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

SONY_USB_MOUNT=""
SONY_USB_WRITABLE=0
SONY_USB_DATA=""
SONY_USB_SAVES_DOOM=""
SONY_USB_LOGS=""

HB_USB_STATE_MOUNT="/dev/shm/sony_usb_mount"
HB_USB_STATE_WRITABLE="/dev/shm/sony_usb_writable"
HB_USB_STATE_SAVES="/dev/shm/sony_usb_saves_doom"

# POSIX path helpers (Sony rootfs has no dirname(1) in /bin or /usr/bin)
sony_path_dirname()
{
    case "$1" in
        */*) printf '%s\n' "${1%/*}" ;;
        *) printf '%s\n' "." ;;
    esac
}

sony_path_basename()
{
    case "$1" in
        */*) printf '%s\n' "${1##*/}" ;;
        *) printf '%s\n' "$1" ;;
    esac
}

sony_usb_is_device()
{
    case "$1" in
        /dev/sd*) return 0 ;;
        *) return 1 ;;
    esac
}

sony_usb_is_mountpoint()
{
    case "$1" in
        /mnt/sd*) return 0 ;;
        *) return 1 ;;
    esac
}

sony_usb_mount_present()
{
    MP="$1"
    grep -q " $MP " /proc/mounts 2>/dev/null
}

sony_usb_probe_write()
{
    TARGET="$1"
    PROBE="$TARGET/.sony_usb_probe"

    [ -n "$TARGET" ] || return 1
    sony_usb_mount_present "$TARGET" || return 1

    if echo ok > "$PROBE" 2>/dev/null; then
        rm -f "$PROBE"
        return 0
    fi
    return 1
}

sony_usb_chmod_tree()
{
    DIR="$1"
    [ -d "$DIR" ] || return 1
    chmod u+rwx "$DIR" 2>/dev/null
    return 0
}

sony_usb_ensure_dir()
{
    DIR="$1"

    [ -n "$DIR" ] || return 1

    if [ -e "$DIR" ] && [ ! -d "$DIR" ]; then
        echo "USB: not a directory: $DIR"
        return 1
    fi

    if ! mkdir -p "$DIR" 2>/dev/null; then
        sony_usb_chmod_tree "$(sony_path_dirname "$DIR")"
        mkdir -p "$DIR" 2>/dev/null || return 1
    fi

    if sony_usb_probe_write "$DIR"; then
        return 0
    fi

    sony_usb_chmod_tree "$DIR"
    sony_usb_chmod_tree "$(sony_path_dirname "$DIR")"

    if echo ok > "$DIR/.sony_write_test" 2>/dev/null; then
        rm -f "$DIR/.sony_write_test"
        return 0
    fi

    return 1
}

# Find first writable USB mount under /mnt/sd*
sony_usb_refresh()
{
    SONY_USB_MOUNT=""
    SONY_USB_WRITABLE=0
    SONY_USB_DATA=""
    SONY_USB_SAVES_DOOM=""
    SONY_USB_LOGS=""

    while read -r device target fstype options rest
    do
        sony_usb_is_device "$device" || continue
        sony_usb_is_mountpoint "$target" || continue
        if echo "$options" | grep -qE '(^|,)ro(,|$)'; then
            continue
        fi
        if sony_usb_probe_write "$target"; then
            SONY_USB_MOUNT="$target"
            SONY_USB_WRITABLE=1
            break
        fi
    done < /proc/mounts

    if [ -z "$SONY_USB_MOUNT" ]; then
        printf '\n' > "$HB_USB_STATE_MOUNT" 2>/dev/null || : > "$HB_USB_STATE_MOUNT" 2>/dev/null
        echo 0 > "$HB_USB_STATE_WRITABLE" 2>/dev/null
        : > "$HB_USB_STATE_SAVES" 2>/dev/null
        return 1
    fi

    SONY_USB_DATA="$SONY_USB_MOUNT/SONY_HOMEBREW"
    SONY_USB_SAVES_DOOM="$SONY_USB_DATA/Saves/DOOM"
    SONY_USB_LOGS="$SONY_USB_DATA/Logs"

    printf '%s\n' "$SONY_USB_MOUNT" > "$HB_USB_STATE_MOUNT"
    echo 1 > "$HB_USB_STATE_WRITABLE"
    printf '%s\n' "$SONY_USB_SAVES_DOOM" > "$HB_USB_STATE_SAVES"

    return 0
}

SEQ_FILE_SHM=/dev/shm/sony_hb_log_serial
SEQ_FILE_USB_REL="Logs/.session_serial"

sony_hb_next_session_id()
{
    USB_SEQ=0
    SHM_SEQ=0

    if [ -f "$SEQ_FILE_SHM" ]; then
        read -r SHM_SEQ < "$SEQ_FILE_SHM" 2>/dev/null || SHM_SEQ=0
    fi

    if sony_usb_refresh; then
        if [ -f "$SONY_USB_DATA/$SEQ_FILE_USB_REL" ]; then
            read -r USB_SEQ < "$SONY_USB_DATA/$SEQ_FILE_USB_REL" 2>/dev/null || USB_SEQ=0
        fi
    fi

    NEXT=$((SHM_SEQ > USB_SEQ ? SHM_SEQ : USB_SEQ))
    NEXT=$((NEXT + 1))

    echo "$NEXT" > "$SEQ_FILE_SHM"

    if sony_usb_refresh && sony_usb_ensure_dir "$SONY_USB_LOGS"; then
        echo "$NEXT" > "$SONY_USB_DATA/$SEQ_FILE_USB_REL" 2>/dev/null
        sync
    fi

    echo "$NEXT"
}

# USB data layout under SONY_HOMEBREW/:
#   Games/    — reserved for future side-loaded game assets (WAD packs, etc.)
#   Saves/DOOM/ — persistent saves (canonical active/ + legacy SAVE_* migration)
#   Settings/ — reserved for per-stick homebrew preferences (not used in 0.4.x)
#   Logs/     — session logs mirrored from /dev/shm when writable
# USB data layout under SONY_HOMEBREW/:
#   Games/    — reserved for future side-loaded game assets
#   Saves/DOOM/ — canonical active/.savegame/ plus legacy SAVE_* (preserved)
#   Settings/ — reserved for per-stick preferences (unused in 0.4.x)
#   Logs/     — session logs mirrored from /dev/shm when writable
sony_usb_prepare_data_tree()
{
    if ! sony_usb_refresh; then
        echo "USB: mount unavailable (no writable /mnt/sd* volume)"
        return 1
    fi

    echo "USB: writable storage at $SONY_USB_MOUNT"

    for sub in Games Saves Saves/DOOM Settings Logs; do
        DIR="$SONY_USB_DATA/$sub"
        if ! sony_usb_ensure_dir "$DIR"; then
            echo "USB: cannot prepare $DIR"
            return 1
        fi
    done

    printf '%s\n' "$SONY_USB_SAVES_DOOM" > "$HB_USB_STATE_SAVES"
    return 0
}