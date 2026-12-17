#!/bin/sh
# Run each dfb_shutdown_diag matrix mode as an independent process (POSIX).
# Developer: Lockness01 — V222 hardware diagnostic milestone

set -u

BIN="${1:-/usr/bin/dfb_shutdown_diag}"
OUT="${2:-}"

if [ -z "$OUT" ]; then
    echo "run_all_modes.sh: output directory required" >&2
    exit 2
fi

if [ ! -x "$BIN" ]; then
    echo "run_all_modes.sh: binary not executable: $BIN" >&2
    exit 20
fi

SCRIPT_DIR="${0%/*}"
if [ "$SCRIPT_DIR" = "$0" ]; then
    SCRIPT_DIR="."
fi
# shellcheck source=/dev/null
. "$SCRIPT_DIR/dfb_diag_posix.sh" 2>/dev/null || true

mkdir -p "$OUT"

# dfbargs_probe replaces DFBARGS and would drop the firmware module path.
MODES="baseline hb054 wait_idle flip_sync normal_first"

echo "dfb_shutdown_diag batch run"
echo "Binary: $BIN"
echo "Output: $OUT"
echo "Modes: $MODES"
echo "================================"

FAILURES=0
MARK="$OUT/.batch_uptime_mark"
if command -v dfb_diag_uptime_sec >/dev/null 2>&1; then
    dfb_diag_uptime_sec > "$MARK" 2>/dev/null || :
elif [ -r /proc/uptime ]; then
    read -r sec _ < /proc/uptime
    printf '%s\n' "$sec" > "$MARK"
fi

for mode in $MODES; do
    log="$OUT/mode_${mode}.log"
    echo "Running mode: $mode -> $log"
    (
        echo "=== dfb_shutdown_diag batch ==="
        echo "mode=$mode"
        echo "started=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
        echo "================================"
        export LD_LIBRARY_PATH="${LD_LIBRARY_PATH:-/usr/local/cfw_graphics/lib}"
        if [ -z "${DFBARGS:-}" ]; then
            DFBARGS="module-dir=/usr/local/cfw_graphics/modules"
            export DFBARGS
        fi
        "$BIN" "$mode"
        ec=$?
        echo "================================"
        echo "child_exit=$ec"
        echo "finished=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
        exit "$ec"
    ) >"$log" 2>&1 || FAILURES=$((FAILURES + 1))
done

GEN="${DFB_DIAG_REPORT_GEN:-/usr/share/dfb_shutdown_diag/generate_combined_report.sh}"
if [ ! -x "$GEN" ] && [ -x "$SCRIPT_DIR/generate_combined_report.sh" ]; then
    GEN="$SCRIPT_DIR/generate_combined_report.sh"
fi
GEN_RC=0
if [ -x "$GEN" ]; then
    "$GEN" "$OUT" || GEN_RC=$?
else
    echo "WARN: generate_combined_report.sh not found"
    GEN_RC=1
fi

echo "Batch complete. Logs in $OUT (mode_failures=$FAILURES report_exit=$GEN_RC)"

if [ "$FAILURES" -gt 0 ]; then
    exit 1
fi
if [ "$GEN_RC" -ne 0 ]; then
    echo "WARN: report generator failed but all modes completed"
fi
exit 0