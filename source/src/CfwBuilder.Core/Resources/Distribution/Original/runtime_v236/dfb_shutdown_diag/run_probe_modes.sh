#!/bin/sh
# Supplemental probe modes (post-matrix) — independent lifecycles, POSIX shell.
# Developer: Lockness01 — not part of the V222 six-mode sign-off matrix.

set -u

BIN="${1:-/usr/bin/dfb_shutdown_diag}"
OUT="${2:-}"

if [ -z "$OUT" ]; then
    echo "run_probe_modes.sh: output directory required" >&2
    exit 2
fi

SCRIPT_DIR="${0%/*}"
if [ "$SCRIPT_DIR" = "$0" ]; then
    SCRIPT_DIR="."
fi
# shellcheck source=/dev/null
. "$SCRIPT_DIR/dfb_diag_posix.sh" 2>/dev/null || true

# dfbargs_probe replaces DFBARGS and would drop the firmware module path.
PROBES="init_no_surface init_normal_only offscreen_surface init_cycle_3"

mkdir -p "$OUT"
FAILURES=0

echo "dfb_shutdown_diag probe run"
echo "Probes: $PROBES"
echo "Output: $OUT"

for mode in $PROBES; do
    log="$OUT/mode_${mode}.log"
    echo "Running probe: $mode"
    (
        echo "=== dfb_shutdown_diag probe ==="
        echo "mode=$mode"
        echo "started=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
        export LD_LIBRARY_PATH="${LD_LIBRARY_PATH:-/usr/local/cfw_graphics/lib}"
        if [ -z "${DFBARGS:-}" ]; then
            DFBARGS="module-dir=/usr/local/cfw_graphics/modules"
            export DFBARGS
        fi
        "$BIN" "$mode"
        ec=$?
        echo "child_exit=$ec"
        echo "finished=$(dfb_diag_timestamp 2>/dev/null || echo unknown)"
        exit "$ec"
    ) >"$log" 2>&1 || FAILURES=$((FAILURES + 1))
done

GEN="${DFB_DIAG_REPORT_GEN:-$SCRIPT_DIR/generate_combined_report.sh}"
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

echo "Probe batch complete (mode_failures=$FAILURES report_exit=$GEN_RC)"

if [ "$FAILURES" -gt 0 ]; then
    exit 1
fi
if [ "$GEN_RC" -ne 0 ]; then
    echo "WARN: report generator failed but all probes completed"
fi
exit 0