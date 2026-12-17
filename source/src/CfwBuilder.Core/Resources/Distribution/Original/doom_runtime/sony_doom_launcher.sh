#!/bin/sh

# Sony BDP-S3200 Native DOOM launcher. Release identity is read from hb_runtime_identity.sh.
# Developer: Lockness01

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

APP=/usr/bin/doom_sony
WAD=/usr/share/homebrew/doom/doom1.wad
WORK=/dev/shm/sony_doom_work
LOCK=/dev/shm/sony_doom.lock
HEALTH_FILE=/dev/shm/sony_session.health
USB_SYNC=/usr/bin/sony_doom_usb_sync.sh
USB_SLOT_FILE=/dev/shm/sony_doom_usb_slot
SAVE_MODE_FILE=/dev/shm/sony_doom_save_mode
FP_FILE=/dev/shm/sony_doom_import_fp
CONFIG_FP_FILE=/dev/shm/sony_doom_config_fp
DIRTY_FILE=/dev/shm/sony_doom_save_dirty
EXPORT_FAIL_FILE=/dev/shm/sony_doom_usb_export_failed
FP_SCRIPT=/usr/bin/sony_doom_save_fingerprint.sh
CANONICAL_SLOT=active

. /usr/bin/sony_doom_save_paths.sh
. /usr/bin/sony_doom_audio_probe.sh
. /usr/bin/sony_homebrew_usb_storage.sh

if [ -r /usr/bin/hb_runtime_identity.sh ]; then
    . /usr/bin/hb_runtime_identity.sh
fi

umask 077

touch_health()
{
    date +%s > "$HEALTH_FILE" 2>/dev/null
}

echo "Sony BDP-S3200 Native DOOM"
echo "Developer: Lockness01"
echo "${HB_CFW_LABEL:-unavailable} launcher ${HB_VERSION:-unavailable} (${HB_FIRMWARE:-unavailable} / ${HB_BUILD:-unavailable})"

if [ ! -x "$APP" ]; then
    echo "ERROR: DOOM executable unavailable"
    exit 20
fi

if [ ! -r "$WAD" ]; then
    echo "ERROR: Embedded WAD unavailable"
    exit 20
fi

RAM_BACKED=0

while read device target fstype options rest
do
    if [ "$target" = "/dev/shm" ]; then
        case "$fstype" in
            tmpfs|ramfs)
                RAM_BACKED=1
                ;;
        esac
    fi
done < /proc/mounts

if [ "$RAM_BACKED" != "1" ]; then
    echo "ERROR: /dev/shm is not RAM-backed"
    exit 20
fi

if ! mkdir "$LOCK" 2>/dev/null; then
    echo "ERROR: DOOM session already active"
    exit 1
fi

trap 'rmdir "$LOCK"' 0

mkdir -p "$WORK" || exit 20
cd "$WORK" || exit 20

HOME="$WORK"
TMPDIR="$WORK"
export HOME TMPDIR

USB_SAVE_SLOT=""
USB_SAVE_MODE="ram"
USB_MIN_FREE_KB="${SONY_DOOM_USB_MIN_KB:-512}"

usb_free_kb()
{
    if [ -z "$SONY_USB_MOUNT" ]; then
        return
    fi
    df -k "$SONY_USB_MOUNT" 2>/dev/null | awk 'NR==2 {print $4}'
}

usb_slot_save_subdir()
{
    SRC="$1"
    found_dsg=0

    if [ -z "$SRC" ]; then
        return 1
    fi

    if [ -d "$SRC/$SONY_SAVEGAME_DIR" ]; then
        for f in "$SRC/$SONY_SAVEGAME_DIR"/*.dsg "$SRC/$SONY_SAVEGAME_DIR"/*.DSG; do
            if [ -f "$f" ]; then
                echo "$SONY_SAVEGAME_DIR"
                return 0
            fi
        done
    fi

    if [ -d "$SRC/$LEGACY_SAVEGAME_DIR" ]; then
        for f in "$SRC/$LEGACY_SAVEGAME_DIR"/*.dsg "$SRC/$LEGACY_SAVEGAME_DIR"/*.DSG; do
            if [ -f "$f" ]; then
                echo "$LEGACY_SAVEGAME_DIR"
                return 0
            fi
        done
    fi

    return 1
}

usb_verify_slot()
{
    SRC="$1"
    MAN="$SRC/.sony_save_manifest"
    SAVE_SUB=""

    SAVE_SUB=$(usb_slot_save_subdir "$SRC") || return 1

    if [ ! -f "$MAN" ]; then
        echo "USB: legacy save (no manifest) — basic check OK"
        return 0
    fi

    while read -r rel
    do
        case "$rel" in
            ''|'#'*) continue ;;
        esac
        case "$rel" in
            ./*) rel=${rel#./} ;;
        esac
        if [ ! -f "$SRC/$rel" ]; then
            echo "USB: manifest missing file: $rel"
            return 1
        fi
    done < "$MAN"

    echo "USB: save integrity verified"
    return 0
}

usb_fp_store_all()
{
    DIR="$1"
    if [ ! -x "$FP_SCRIPT" ]; then
        : > "$FP_FILE"
        : > "$CONFIG_FP_FILE"
        return 1
    fi
    "$FP_SCRIPT" save-store "$DIR" "$FP_FILE"
    "$FP_SCRIPT" config-store "$DIR" "$CONFIG_FP_FILE"
}

usb_import_save()
{
    SLOT="$1"
    SRC="$SONY_USB_SAVES_DOOM/$SLOT"

    if [ -z "$SLOT" ] || [ ! -d "$SRC" ]; then
        return 1
    fi

    if ! usb_verify_slot "$SRC"; then
        echo "USB: integrity check failed for $SLOT"
        return 1
    fi

    echo "USB: loading save slot $SLOT"
    rm -rf "$WORK/$SONY_SAVEGAME_DIR" "$WORK/$LEGACY_SAVEGAME_DIR" \
        "$WORK/default.cfg" "$WORK/doom.cfg"
    cp -a "$SRC/." "$WORK/" 2>/dev/null || return 1

    if ! usb_verify_slot "$WORK"; then
        echo "USB: restored data failed verification"
        rm -rf "$WORK/$SONY_SAVEGAME_DIR" "$WORK/$LEGACY_SAVEGAME_DIR" \
            "$WORK/default.cfg" "$WORK/doom.cfg"
        return 1
    fi

    usb_fp_store_all "$WORK"
    return 0
}

usb_exit_export_policy()
{
    SAVE_REASON=""
    CFG_REASON=""
    DO_EXPORT=0

    if [ -f "$DIRTY_FILE" ]; then
        SAVE_REASON=dirty
        DO_EXPORT=1
    elif [ -f "$EXPORT_FAIL_FILE" ]; then
        SAVE_REASON=retry
        DO_EXPORT=1
    else
        "$FP_SCRIPT" save-cmp "$WORK" "$FP_FILE"
        FP_RC=$?
        if [ "$FP_RC" -eq 2 ]; then
            SAVE_REASON=fp_unavailable
            DO_EXPORT=1
        elif [ "$FP_RC" -ne 0 ]; then
            SAVE_REASON=fingerprint
            DO_EXPORT=1
        fi
    fi

    "$FP_SCRIPT" config-cmp "$WORK" "$CONFIG_FP_FILE"
    CFG_RC=$?
    if [ "$CFG_RC" -eq 2 ]; then
        CFG_REASON=config_unavailable
        DO_EXPORT=1
    elif [ "$CFG_RC" -ne 0 ]; then
        CFG_REASON=config
        DO_EXPORT=1
    fi

    if [ "$DO_EXPORT" != "1" ]; then
        echo "USB: no changes requiring export"
        return 0
    fi

    case "$SAVE_REASON" in
        dirty)
            echo "USB: exit export (dirty save state)"
            ;;
        retry)
            echo "USB: exit export (previous export failure)"
            ;;
        fingerprint)
            echo "USB: exit export (save fingerprint changed)"
            ;;
        fp_unavailable)
            echo "USB: exit export (save fingerprint unavailable)"
            ;;
    esac

    if [ -n "$CFG_REASON" ]; then
        if [ "$CFG_REASON" = config_unavailable ]; then
            if [ -z "$SAVE_REASON" ]; then
                echo "USB: exit export (configuration fingerprint unavailable)"
            else
                echo "USB: exit export includes configuration fingerprint unavailable"
            fi
        elif [ -z "$SAVE_REASON" ]; then
            echo "USB: exit export (configuration changes)"
        else
            echo "USB: exit export includes configuration changes"
        fi
    fi

    if ! usb_slot_save_subdir "$WORK" >/dev/null 2>&1; then
        echo "USB: export skipped — no engine slot .dsg in work tree"
        return 1
    fi

    if ! "$USB_SYNC" "$WORK" "$SONY_USB_SAVES_DOOM/$USB_SAVE_SLOT"; then
        echo "USB: final export failed"
        touch "$EXPORT_FAIL_FILE" 2>/dev/null
        return 1
    fi

    usb_fp_store_all "$WORK"
    rm -f "$DIRTY_FILE" "$EXPORT_FAIL_FILE"
    return 0
}

usb_legacy_unique_slot()
{
    count=0
    only=""

    for entry in "$SONY_USB_SAVES_DOOM"/SAVE_*; do
        [ -d "$entry" ] || continue
        base=${entry##*/}
        if ! usb_verify_slot "$entry" >/dev/null 2>&1; then
            continue
        fi
        count=$((count + 1))
        only="$base"
        if [ "$count" -gt 1 ]; then
            echo "USB: multiple legacy SAVE_* slots — all preserved; set SONY_DOOM_LOAD_SLOT or consolidate to active manually" >&2
            return 1
        fi
    done

    if [ "$count" -eq 1 ]; then
        echo "$only"
        return 0
    fi

    return 1
}

usb_ensure_canonical()
{
    ACTIVE="$SONY_USB_SAVES_DOOM/$CANONICAL_SLOT"
    MIGRATE_WORK="$WORK/.migrate_stage"

    if [ -d "$ACTIVE" ] && usb_verify_slot "$ACTIVE"; then
        echo "USB: canonical save present — legacy SAVE_* untouched"
        return 0
    fi

    LEGACY=$(usb_legacy_unique_slot) || {
        echo "USB: no automatic legacy migration"
        return 0
    }

    echo "USB: migrating sole legacy $LEGACY -> $CANONICAL_SLOT (original folder preserved)"
    rm -rf "$MIGRATE_WORK"
    mkdir -p "$MIGRATE_WORK" || return 1
    cp -a "$SONY_USB_SAVES_DOOM/$LEGACY/." "$MIGRATE_WORK/" 2>/dev/null || {
        rm -rf "$MIGRATE_WORK"
        return 1
    }

    if ! usb_verify_slot "$MIGRATE_WORK"; then
        rm -rf "$MIGRATE_WORK"
        echo "USB: migration source failed verification"
        return 1
    fi

    if [ ! -x "$USB_SYNC" ]; then
        rm -rf "$MIGRATE_WORK"
        echo "USB: migration skipped — sync helper missing"
        return 1
    fi

    if ! "$USB_SYNC" "$MIGRATE_WORK" "$ACTIVE"; then
        rm -rf "$MIGRATE_WORK"
        echo "USB: migration export failed"
        return 1
    fi

    rm -rf "$MIGRATE_WORK"
    echo "USB: canonical save at $CANONICAL_SLOT"
    return 0
}

rm -f "$DIRTY_FILE" "$EXPORT_FAIL_FILE"

if sony_usb_prepare_data_tree; then
    FREE_KB=$(usb_free_kb)
    if [ -n "$FREE_KB" ] && [ "$FREE_KB" -lt "$USB_MIN_FREE_KB" ] 2>/dev/null; then
        echo "USB: low free space (${FREE_KB}KB) — RAM-only saves"
        USB_SAVE_MODE="ram"
    else
        USB_SAVE_MODE="rw"
        echo "USB: saves at $SONY_USB_SAVES_DOOM"
        if [ "${SONY_DOOM_NEW_GAME:-0}" = "1" ]; then
            echo "USB: new game — skipping save import"
            : > "$FP_FILE"
            : > "$CONFIG_FP_FILE"
        elif [ -n "${SONY_DOOM_LOAD_SLOT:-}" ]; then
            usb_import_save "$SONY_DOOM_LOAD_SLOT" || \
                echo "USB: load failed — starting fresh"
        else
            usb_ensure_canonical
            if [ -d "$SONY_USB_SAVES_DOOM/$CANONICAL_SLOT" ]; then
                usb_import_save "$CANONICAL_SLOT" || \
                    echo "USB: active load failed — starting fresh"
            else
                echo "USB: no prior saves"
                : > "$FP_FILE"
                : > "$CONFIG_FP_FILE"
            fi
        fi
        USB_SAVE_SLOT="$CANONICAL_SLOT"
        printf '%s\n' "$SONY_USB_SAVES_DOOM/$USB_SAVE_SLOT" > "$USB_SLOT_FILE"
    fi
else
    echo "USB: unavailable — RAM-only saves"
    USB_SAVE_MODE="ram"
    : > "$USB_SLOT_FILE"
fi

printf '%s\n' "$USB_SAVE_MODE" > "$SAVE_MODE_FILE"

DOOM_ARGS="-iwad $WAD -config $WORK/default.cfg -extraconfig $WORK/doom.cfg -nogui"

AUDIO_PROFILE="${SONY_DOOM_AUDIO:-}"

if [ -z "$AUDIO_PROFILE" ]; then
    if [ "${SONY_DOOM_TRY_AUDIO:-0}" = "1" ]; then
        AUDIO_PROFILE="full"
    elif [ "${SONY_DOOM_MUSIC:-0}" = "1" ] && [ "${SONY_DOOM_SFX:-0}" = "1" ]; then
        AUDIO_PROFILE="full"
    elif [ "${SONY_DOOM_SFX:-0}" = "1" ]; then
        AUDIO_PROFILE="sfx"
    elif [ "${SONY_DOOM_MUSIC:-0}" = "1" ]; then
        AUDIO_PROFILE="music"
    else
        AUDIO_PROFILE="silent"
    fi
fi

case "$AUDIO_PROFILE" in
    full)
        echo "Audio: full (SFX+music) — hardware validation required"
        ;;
    sfx)
        echo "Audio: SFX only (music muted)"
        DOOM_ARGS="$DOOM_ARGS -nomusic"
        ;;
    music)
        echo "Audio: music only (SFX muted)"
        DOOM_ARGS="$DOOM_ARGS -nosound"
        ;;
    silent|*)
        echo "Audio: silent (default; set SONY_DOOM_SFX=1 and/or SONY_DOOM_MUSIC=1 to test)"
        DOOM_ARGS="$DOOM_ARGS -nosound -nomusic"
        ;;
esac

if [ -n "${SONY_DOOM_HWTEST_SEC:-}" ]; then
  echo "DOOM: hardware test limit ${SONY_DOOM_HWTEST_SEC}s"
  export SONY_DOOM_HWTEST_SEC
fi

echo "Executable: $APP"
echo "Working directory: $WORK"
echo "Save mode: $USB_SAVE_MODE"
if [ "$USB_SAVE_MODE" = "rw" ]; then
    echo "USB canonical slot: $USB_SAVE_SLOT"
fi
if [ "${SONY_DOOM_AUDIO_DIAG:-0}" = "1" ]; then
    echo "SONY_AUDIO: full inventory requested (SONY_DOOM_AUDIO_DIAG=1)"
    sony_doom_log_audio_inventory
else
    sony_doom_log_audio_summary
fi

echo "Starting native DOOM"
echo "Engine save directory: $WORK/$SONY_SAVEGAME_DIR/"
touch_health

# shellcheck disable=SC2086
"$APP" $DOOM_ARGS
RESULT=$?

touch_health

if [ "$USB_SAVE_MODE" = "rw" ] && [ -n "$USB_SAVE_SLOT" ] && [ -x "$USB_SYNC" ] && [ -x "$FP_SCRIPT" ]; then
    usb_exit_export_policy
fi

if [ "$RESULT" -eq 20 ]; then
    echo "ERROR: reserved exit code from DOOM"
    RESULT=1
fi

echo "DOOM application exit code: $RESULT"
exit "$RESULT"