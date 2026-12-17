#!/bin/sh
# V225 — DirectFB diagnostic launcher (matrix or init/resource probes).
# Developer: Lockness01

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

if [ -r /usr/bin/hb_runtime_identity.sh ]; then
    . /usr/bin/hb_runtime_identity.sh
fi

APP=/usr/bin/dfb_shutdown_diag
RUN_MATRIX=/usr/share/dfb_shutdown_diag/run_all_modes.sh
RUN_PROBE=/usr/share/dfb_shutdown_diag/run_probe_modes.sh
GEN=/usr/share/dfb_shutdown_diag/generate_combined_report.sh
LOCK=/dev/shm/sony_dfb_diag.lock
LOG_RAM=/dev/shm/sony_dfb_diag_batch.log
POSIX_LIB=/usr/share/dfb_shutdown_diag/dfb_diag_posix.sh

BATCH="${1:-probe}"
case "$BATCH" in
    matrix|shutdown|six|all)
        BATCH=matrix
        RUNNER=$RUN_MATRIX
        SEQ_FILE_SUFFIX=dfb_shutdown_matrix_serial
        LOG_PREFIX=dfb_shutdown_matrix_
        BATCH_LABEL="DirectFB shutdown matrix (5 modes, optional)"
        FW_TARGET="${HB_FIRMWARE:-unavailable}"
        ;;
    probe|probes|init)
        BATCH=probe
        RUNNER=$RUN_PROBE
        SEQ_FILE_SUFFIX=dfb_init_probe_serial
        LOG_PREFIX=dfb_init_probe_
        BATCH_LABEL="DirectFB init and resource probes"
        FW_TARGET="${HB_FIRMWARE:-unavailable}"
        ;;
    *)
        echo "ERROR: unknown batch kind: $BATCH (use matrix or probe)"
        exit 20
        ;;
esac

. /usr/bin/sony_homebrew_usb_storage.sh
if [ -r "$POSIX_LIB" ]; then
    # shellcheck source=/dev/null
    . "$POSIX_LIB"
fi

umask 077

dfb_write_log_checksums()
{
    if command -v sha256sum >/dev/null 2>&1; then
        (
            cd "$OUT" || exit 0
            for f in mode_*.log batch_session.log COMBINED_REPORT.md; do
                [ -f "$f" ] && sha256sum "$f"
            done
        ) > "$OUT/LOG_SHA256SUMS.txt.tmp" 2>/dev/null || true
        if [ -s "$OUT/LOG_SHA256SUMS.txt.tmp" ]; then
            mv "$OUT/LOG_SHA256SUMS.txt.tmp" "$OUT/LOG_SHA256SUMS.txt"
        else
            rm -f "$OUT/LOG_SHA256SUMS.txt.tmp"
            echo "sha256sum produced no lines" > "$OUT/LOG_SHA256SUMS.txt"
        fi
    elif command -v md5sum >/dev/null 2>&1; then
        (
            cd "$OUT" || exit 0
            for f in mode_*.log batch_session.log COMBINED_REPORT.md; do
                [ -f "$f" ] && md5sum "$f"
            done
        ) > "$OUT/LOG_MD5SUMS.txt.tmp" 2>/dev/null || true
        if [ -s "$OUT/LOG_MD5SUMS.txt.tmp" ]; then
            mv "$OUT/LOG_MD5SUMS.txt.tmp" "$OUT/LOG_MD5SUMS.txt"
        else
            rm -f "$OUT/LOG_MD5SUMS.txt.tmp"
            echo "md5sum produced no lines" > "$OUT/LOG_MD5SUMS.txt"
        fi
    fi
}

echo "Sony BDP-S3200 DirectFB diagnostic"
echo "Developer: Lockness01"
echo "Batch: $BATCH_LABEL"
echo "Binary: $APP"

if [ ! -x "$APP" ] || [ ! -x "$RUNNER" ]; then
    echo "ERROR: diagnostic runner or binary missing"
    exit 20
fi

if ! mkdir "$LOCK" 2>/dev/null; then
    echo "ERROR: diagnostic session already active"
    exit 1
fi

trap 'rmdir "$LOCK" 2>/dev/null' 0

if command -v pidof >/dev/null 2>&1; then
    if pidof sony_homebrew >/dev/null 2>&1; then
        echo "ERROR: Homebrew still running — graphics not exclusive"
        exit 1
    fi
    if pidof doom_sony >/dev/null 2>&1 || pidof hello_directfb >/dev/null 2>&1; then
        echo "ERROR: another DirectFB client still running"
        exit 1
    fi
fi

CFW_GFX=/usr/local/cfw_graphics
if [ ! -f "$CFW_GFX/lib/libdirectfb-1.2.so.0" ] \
    || [ ! -f "$CFW_GFX/modules/systems/libdirectfb_mtk.so" ] \
    || [ ! -f "$CFW_GFX/modules/gfxdrivers/libdirectfb_mt85.so" ]; then
    echo "ERROR: Homebrew graphics runtime missing"
    exit 20
fi
# This process only. Sony applications are not children of this launcher.
LD_LIBRARY_PATH="$CFW_GFX/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
DFBARGS="module-dir=$CFW_GFX/modules"
export LD_LIBRARY_PATH DFBARGS

if sony_usb_prepare_data_tree; then
    SEQ_FILE="$SONY_USB_DATA/Logs/.$SEQ_FILE_SUFFIX"
    NEXT=1
    if [ -f "$SEQ_FILE" ]; then
        read -r PREV < "$SEQ_FILE" 2>/dev/null || PREV=0
        NEXT=$((PREV + 1))
    fi
    while :; do
        CAND="$SONY_USB_LOGS/${LOG_PREFIX}$(printf '%03d' "$NEXT")"
        if [ -e "$CAND" ]; then
            NEXT=$((NEXT + 1))
            continue
        fi
        OUT="$CAND"
        break
    done
    echo "$NEXT" > "$SEQ_FILE"
    sync
    sony_usb_ensure_dir "$OUT" || exit 20
    echo "USB log export: $OUT"
else
    echo "USB log export unavailable"
    OUT=/dev/shm/dfb_shutdown_diag_local
    rm -rf "$OUT"
    mkdir -p "$OUT" || exit 20
fi

: >"$LOG_RAM"
{
    echo "================================"
    echo "dfb_shutdown_diag hardware batch"
    echo "Developer: Lockness01"
    echo "Batch kind: $BATCH"
    echo "Description: $BATCH_LABEL"
    echo "Firmware target: $FW_TARGET diagnostic"
    echo "Log directory: $OUT"
    echo "graphics=$CFW_GFX"
    echo "DFBARGS=$DFBARGS"
    echo "USB mount: $SONY_USB_MOUNT"
    echo "started=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
    echo "================================"
} | tee "$LOG_RAM"


if command -v sha256sum >/dev/null 2>&1; then
    if sha256sum "$APP" > "$OUT/SHA256SUMS.txt.tmp"; then
        mv "$OUT/SHA256SUMS.txt.tmp" "$OUT/SHA256SUMS.txt"
    else
        rm -f "$OUT/SHA256SUMS.txt.tmp"
        echo "sha256sum failed" > "$OUT/SHA256SUMS.txt"
    fi
elif command -v md5sum >/dev/null 2>&1; then
    md5sum "$APP" > "$OUT/MD5SUMS.txt" 2>/dev/null || true
fi

"$RUNNER" "$APP" "$OUT" >> "$LOG_RAM" 2>&1
BATCH_RC=$?

REPORT_OK=1
if [ -f "$OUT/COMBINED_REPORT.md" ]; then
    REPORT_OK=0
fi

{
    echo "================================"
    echo "batch_exit=$BATCH_RC"
    if [ "$REPORT_OK" -eq 0 ]; then
        echo "report_status=ok (interim runner report)"
    else
        echo "report_status=missing_after_runner"
    fi
    echo "finished=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
    echo "COMBINED_REPORT=$OUT/COMBINED_REPORT.md"
} | tee -a "$LOG_RAM"

cp "$LOG_RAM" "$OUT/batch_session.log" 2>/dev/null || true

if [ -x "$GEN" ]; then
    "$GEN" "$OUT" >> "$LOG_RAM" 2>&1 || REPORT_OK=1
fi
if [ -f "$OUT/COMBINED_REPORT.md" ]; then
    REPORT_OK=0
fi

dfb_write_log_checksums
sync

if command -v dfb_verify_log_manifest >/dev/null 2>&1; then
    dfb_verify_log_manifest "$OUT" || exit 2
fi

echo "Diagnostic logs: $OUT"

if [ "$BATCH_RC" -eq 0 ] && [ "$REPORT_OK" -ne 0 ]; then
    echo "ERROR: mode run succeeded but COMBINED_REPORT.md missing (report generation failure)"
    exit 2
fi

if [ "$BATCH_RC" -ne 0 ]; then
    echo "ERROR: diagnostic mode execution failure (batch_exit=$BATCH_RC)"
    exit 1
fi

exit 0