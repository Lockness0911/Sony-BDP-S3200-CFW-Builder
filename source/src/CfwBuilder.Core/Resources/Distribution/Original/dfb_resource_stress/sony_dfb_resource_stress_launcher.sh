#!/bin/sh
# V225 — DirectFB resource stress launcher (10 / 25 / 50 cycles).
# Developer: Lockness01 — supervisor exit 14 / 15 / 16

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

if [ -r /usr/bin/hb_runtime_identity.sh ]; then
    . /usr/bin/hb_runtime_identity.sh
fi

APP=/usr/bin/dfb_resource_stress
LOCK=/dev/shm/sony_dfb_stress.lock
LOG_RAM=/dev/shm/sony_dfb_stress_batch.log
POSIX_LIB=/usr/share/dfb_resource_stress/dfb_diag_posix.sh
GEN=/usr/share/dfb_resource_stress/generate_stress_combined_report.sh
IDENTITY_PATCH=/usr/share/dfb_resource_stress/dfb_stress_report_identity.sh

CYCLES="${1:-10}"
case "$CYCLES" in
    10|init_cycle_10) MODE=init_cycle_10; CYCLES=10 ;;
    25|init_cycle_25) MODE=init_cycle_25; CYCLES=25 ;;
    50|init_cycle_50) MODE=init_cycle_50; CYCLES=50 ;;
    *)
        echo "ERROR: cycles must be 10, 25, or 50"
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
            for f in stress_mode.log cycle_metrics.csv STRESS_SUMMARY.md batch_session.log COMBINED_REPORT.md; do
                [ -f "$f" ] && sha256sum "$f"
            done
        ) > "$OUT/LOG_SHA256SUMS.txt" 2>/dev/null || true
    elif command -v md5sum >/dev/null 2>&1; then
        (
            cd "$OUT" || exit 0
            for f in stress_mode.log cycle_metrics.csv STRESS_SUMMARY.md batch_session.log COMBINED_REPORT.md; do
                [ -f "$f" ] && md5sum "$f"
            done
        ) > "$OUT/LOG_MD5SUMS.txt" 2>/dev/null || true
    fi
}

echo "${HB_STRESS_BANNER:-unavailable}"
echo "Mode: $MODE"

if [ ! -x "$APP" ]; then
    echo "ERROR: dfb_resource_stress not installed"
    exit 20
fi

if ! mkdir "$LOCK" 2>/dev/null; then
    echo "ERROR: stress session already active"
    exit 1
fi

trap 'rmdir "$LOCK" 2>/dev/null' 0

if command -v pidof >/dev/null 2>&1; then
    if pidof sony_homebrew >/dev/null 2>&1; then
        echo "ERROR: Homebrew still running"
        exit 1
    fi
    if pidof doom_sony >/dev/null 2>&1 || pidof dfb_shutdown_diag >/dev/null 2>&1; then
        echo "ERROR: another graphics diagnostic still running"
        exit 1
    fi
fi

sony_usb_prepare_data_tree || exit 20

SEQ_FILE="$SONY_USB_DATA/Logs/.dfb_resource_stress_serial"
NEXT=1
if [ -f "$SEQ_FILE" ]; then
    read -r PREV < "$SEQ_FILE" 2>/dev/null || PREV=0
    NEXT=$((PREV + 1))
fi

while :; do
    CAND="$SONY_USB_LOGS/dfb_resource_stress_$(printf '%03d' "$NEXT")"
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

: >"$LOG_RAM"
{
    echo "================================"
    echo "dfb_resource_stress batch"
    echo "Developer: Lockness01"
    echo "Firmware target: ${HB_FIRMWARE:-unavailable}"
    echo "Mode: $MODE"
    echo "Log directory: $OUT"
    echo "started=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
    echo "================================"
} | tee "$LOG_RAM"

export LD_LIBRARY_PATH="${LD_LIBRARY_PATH:-/usr/local/lib}"

if command -v sha256sum >/dev/null 2>&1; then
    sha256sum "$APP" > "$OUT/SHA256SUMS.txt" 2>/dev/null || true
fi

(
    cd "$OUT" || exit 1
    "$APP" "$MODE"
) >> "$LOG_RAM" 2>&1
BATCH_RC=$?

cp "$LOG_RAM" "$OUT/stress_mode.log" 2>/dev/null || true

{
    echo "================================"
    echo "batch_exit=$BATCH_RC"
    echo "finished=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
} | tee -a "$LOG_RAM"

cp "$LOG_RAM" "$OUT/batch_session.log" 2>/dev/null || true

if [ -x "$IDENTITY_PATCH" ]; then
    "$IDENTITY_PATCH" "$OUT" >> "$LOG_RAM" 2>&1 || true
fi

REPORT_OK=1
if [ -x "$GEN" ]; then
    "$GEN" "$OUT" >> "$LOG_RAM" 2>&1 || true
fi
if [ -f "$OUT/COMBINED_REPORT.md" ]; then
    REPORT_OK=0
fi

dfb_write_log_checksums
sync

if command -v dfb_verify_log_manifest >/dev/null 2>&1; then
    dfb_verify_log_manifest "$OUT" >> "$LOG_RAM" 2>&1 || VERIFY_RC=$?
fi
VERIFY_RC=${VERIFY_RC:-0}

sync

echo "Stress logs: $OUT"

if [ "$BATCH_RC" -eq 0 ] && [ "$REPORT_OK" -ne 0 ]; then
    echo "ERROR: report generation failure"
    exit 2
fi
if [ "$VERIFY_RC" -ne 0 ]; then
    echo "ERROR: log manifest verification failure"
    exit 2
fi
if [ "$BATCH_RC" -ne 0 ]; then
    echo "ERROR: stress execution failure"
    exit 1
fi
exit 0