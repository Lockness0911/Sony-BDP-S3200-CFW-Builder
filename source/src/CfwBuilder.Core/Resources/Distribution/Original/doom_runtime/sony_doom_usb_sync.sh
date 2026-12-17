#!/bin/sh
# Atomic DOOM workdir → USB session slot export
# Developer: Lockness01 — POSIX utilities only (no dirname/sort/find/tail)

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

WORK="$1"
DEST="$2"

. /usr/bin/sony_doom_save_paths.sh

if [ -z "$WORK" ] || [ -z "$DEST" ]; then
    echo "usage: $0 WORKDIR USB_SLOT_DIR"
    exit 1
fi

if [ ! -d "$WORK" ]; then
    echo "USB: work directory missing"
    exit 1
fi

. /usr/bin/sony_homebrew_usb_storage.sh

if ! sony_usb_prepare_data_tree; then
    echo "USB: sync skipped — storage unavailable"
    exit 1
fi

PARENT=$(sony_path_dirname "$DEST")
BASE=$(sony_path_basename "$DEST")
STAGE="$PARENT/.${BASE}.staging.$$"

rm -rf "$STAGE"
mkdir -p "$STAGE" || exit 1

if ! cp -a "$WORK/." "$STAGE/" 2>/dev/null; then
    rm -rf "$STAGE"
    echo "USB: export copy failed"
    exit 1
fi

usb_stage_has_dsg()
{
    for f in "$STAGE/$SONY_SAVEGAME_DIR"/*.dsg "$STAGE/$SONY_SAVEGAME_DIR"/*.DSG; do
        if [ -f "$f" ]; then
            return 0
        fi
    done
    for f in "$STAGE/$LEGACY_SAVEGAME_DIR"/*.dsg "$STAGE/$LEGACY_SAVEGAME_DIR"/*.DSG; do
        if [ -f "$f" ]; then
            return 0
        fi
    done
    return 1
}

usb_stage_save_subdir()
{
    if [ -d "$STAGE/$SONY_SAVEGAME_DIR" ]; then
        for f in "$STAGE/$SONY_SAVEGAME_DIR"/*.dsg "$STAGE/$SONY_SAVEGAME_DIR"/*.DSG; do
            if [ -f "$f" ]; then
                echo "$SONY_SAVEGAME_DIR"
                return 0
            fi
        done
    fi
    if [ -d "$STAGE/$LEGACY_SAVEGAME_DIR" ]; then
        for f in "$STAGE/$LEGACY_SAVEGAME_DIR"/*.dsg "$STAGE/$LEGACY_SAVEGAME_DIR"/*.DSG; do
            if [ -f "$f" ]; then
                echo "$LEGACY_SAVEGAME_DIR"
                return 0
            fi
        done
    fi
    return 1
}

if ! usb_stage_has_dsg; then
    rm -rf "$STAGE"
    echo "USB: no .dsg in work export (.savegame/) — refusing empty slot"
    exit 1
fi

SAVE_SUB=$(usb_stage_save_subdir) || {
    rm -rf "$STAGE"
    echo "USB: save subdir resolution failed"
    exit 1
}

MAN="$STAGE/.sony_save_manifest"
{
    echo "# sony_save_manifest v1"
    for f in "$STAGE/$SAVE_SUB"/*.dsg "$STAGE/$SAVE_SUB"/*.DSG; do
        [ -f "$f" ] || continue
        echo "$SAVE_SUB/$(sony_path_basename "$f")"
    done
} > "$MAN" || {
    rm -rf "$STAGE"
    echo "USB: manifest write failed"
    exit 1
}

PREV="$DEST"
BACKUP=""

if [ -d "$PREV" ]; then
    BACKUP="$PARENT/.${BASE}.prev.$$"
    rm -rf "$BACKUP"
    mv "$PREV" "$BACKUP" 2>/dev/null
fi

if ! mv "$STAGE" "$DEST" 2>/dev/null; then
    rm -rf "$STAGE"
    if [ -n "$BACKUP" ] && [ -d "$BACKUP" ]; then
        rm -rf "$PREV"
        mv "$BACKUP" "$PREV" 2>/dev/null
        echo "USB: export rename failed — prior slot restored"
    else
        echo "USB: export rename failed"
    fi
    exit 1
fi

found=0
for f in "$DEST/$SONY_SAVEGAME_DIR"/*.dsg "$DEST/$SONY_SAVEGAME_DIR"/*.DSG \
         "$DEST/$LEGACY_SAVEGAME_DIR"/*.dsg "$DEST/$LEGACY_SAVEGAME_DIR"/*.DSG; do
    if [ -f "$f" ]; then
        found=1
        break
    fi
done

if [ "$found" != "1" ]; then
    echo "USB: destination verification failed"
    exit 1
fi

if [ -n "$BACKUP" ]; then
    rm -rf "$BACKUP" 2>/dev/null
fi
sync
echo "USB: exported slot $(sony_path_basename "$DEST")"
exit 0