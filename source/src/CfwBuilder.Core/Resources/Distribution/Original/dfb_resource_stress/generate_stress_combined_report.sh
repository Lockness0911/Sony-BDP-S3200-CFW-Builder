#!/bin/sh
# V224 — stress batch combined report (POSIX).
set -u

DIR="${1:-.}"
SCRIPT_DIR="${0%/*}"
if [ "$SCRIPT_DIR" = "$0" ]; then
    SCRIPT_DIR="."
fi
# shellcheck source=/dev/null
. "$SCRIPT_DIR/dfb_diag_posix.sh" 2>/dev/null || \
. "/usr/share/dfb_resource_stress/dfb_diag_posix.sh" 2>/dev/null || true

REPORT="$DIR/COMBINED_REPORT.md"

{
    echo "# dfb_resource_stress — combined report"
    echo ""
    echo "**Developer:** Lockness01"
    echo "**Generated:** $(dfb_diag_timestamp 2>/dev/null || echo unknown)"
    echo "**Log directory:** \`$DIR\`"
    echo ""
    if [ -f "$DIR/STRESS_SUMMARY.md" ]; then
        echo "## Summary (from binary)"
        echo ""
        cat "$DIR/STRESS_SUMMARY.md"
        echo ""
    fi
    if [ -f "$DIR/cycle_metrics.csv" ]; then
        echo "## cycle_metrics.csv (first/last rows)"
        echo ""
        echo "\`\`\`"
        head -n 2 "$DIR/cycle_metrics.csv" 2>/dev/null
        echo "..."
        tail -n 1 "$DIR/cycle_metrics.csv" 2>/dev/null
        echo "\`\`\`"
        echo ""
    fi
    echo "## Integrity"
    echo ""
    if [ -f "$DIR/LOG_SHA256SUMS.txt" ]; then
        echo "\`\`\`"
        cat "$DIR/LOG_SHA256SUMS.txt"
        echo "\`\`\`"
    elif [ -f "$DIR/LOG_MD5SUMS.txt" ]; then
        echo "\`\`\`"
        cat "$DIR/LOG_MD5SUMS.txt"
        echo "\`\`\`"
    fi
} >"$REPORT"

echo "Wrote $REPORT"