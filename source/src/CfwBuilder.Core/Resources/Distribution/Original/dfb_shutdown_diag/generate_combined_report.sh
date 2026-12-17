#!/bin/sh
# Parse mode_*.log files and write COMBINED_REPORT.md (BDP-S3200 POSIX).
# Developer: Lockness01 — no dirname, tail, cut, or date required.

set -u

DIR="${1:-.}"

if [ ! -d "$DIR" ]; then
    echo "Usage: $0 <log_directory>" >&2
    exit 1
fi

SCRIPT_DIR="${0%/*}"
if [ "$SCRIPT_DIR" = "$0" ]; then
    SCRIPT_DIR="."
fi
# shellcheck source=/dev/null
. "$SCRIPT_DIR/dfb_diag_posix.sh" 2>/dev/null || true

REPORT="$DIR/COMBINED_REPORT.md"

pool_line() {
    f="$1"
    name="$2"
    if grep -q "still objects in '${name}'" "$f" 2>/dev/null; then
        echo "YES"
    else
        echo "no"
    fi
}

exit_from_log() {
    f="$1"
    exit_code="?"
    if [ ! -f "$f" ]; then
        echo "$exit_code"
        return
    fi
    while IFS= read -r line; do
        case "$line" in
            child_exit=*)
                rest="${line#child_exit=}"
                exit_code="$rest"
                ;;
            DIAG:*exit_code=*)
                rest="${line#*exit_code=}"
                exit_code="${rest%% *}"
                ;;
        esac
    done < "$f"
    echo "$exit_code"
}

mode_from_filename() {
    base="${1##*/}"
    mode="${base#mode_}"
    mode="${mode%.log}"
    echo "$mode"
}

{
    echo "# dfb_shutdown_diag — combined report"
    echo ""
    echo "**Developer:** Lockness01"
    echo "**Generated:** $(dfb_diag_timestamp 2>/dev/null || echo 'timestamp unavailable')"
    echo "**Log directory:** \`$DIR\`"
    echo ""
    echo "## Pool warning summary"
    echo ""
    echo "| Mode | Exit | Layer Region Pool | Layer Context Pool | Surface Pool | Fusion/Object D_DEBUG |"
    echo "|------|------|-------------------|--------------------|--------------|----------------------|"

    for f in "$DIR"/mode_*.log; do
        [ -f "$f" ] || continue
        mode=$(mode_from_filename "$f")
        exit_code=$(exit_from_log "$f")
        lr=$(pool_line "$f" "Layer Region Pool")
        lc=$(pool_line "$f" "Layer Context Pool")
        sp=$(pool_line "$f" "Surface Pool")
        if command -v dfb_fusion_object_debug_class >/dev/null 2>&1; then
            fog=$(dfb_fusion_object_debug_class "$f")
        else
            fog="unknown"
        fi
        echo "| \`$mode\` | $exit_code | $lr | $lc | $sp | $fog |"
    done

    echo ""
    echo "## Comparison notes"
    echo ""
    echo "- V222 hardware matrix: if all modes show three pool \`YES\` columns, teardown-order variants do not eliminate warnings."
    echo "- \`dfbargs_probe\`: sets \`DFBARGS=debug=Fusion/Object\`; **config_echo_only** is not library zombie enumeration."
    echo "- **library_debug** requires DirectFB \`D_DEBUG_AT(Fusion/Object)\` lines (e.g. pool destroy / zombie traces); release libs may emit none even when debug is requested."
    echo "- Warnings are not suppressed; table records captured log text only."
    echo ""
    echo "## Per-mode API excerpt"
    echo ""

    for f in "$DIR"/mode_*.log; do
        [ -f "$f" ] || continue
        mode=$(mode_from_filename "$f")
        echo "### \`$mode\`"
        echo ""
        echo "\`\`\`"
        grep '^DIAG: API ' "$f" 2>/dev/null || echo "(no API lines)"
        echo "\`\`\`"
        echo ""
        echo "Resource lines:"
        echo ""
        echo "\`\`\`"
        grep '^DIAG: resource snapshot\|^DIAG: open file descriptors\|^VmRSS:\|^VmHWM:' "$f" 2>/dev/null || true
        echo "\`\`\`"
        echo ""
    done

    echo "## Integrity"
    echo ""
    if [ -f "$DIR/LOG_SHA256SUMS.txt" ]; then
        echo "### Log checksums"
        echo ""
        echo "\`\`\`"
        cat "$DIR/LOG_SHA256SUMS.txt"
        echo "\`\`\`"
        echo ""
    fi
    if [ -f "$DIR/SHA256SUMS.txt" ]; then
        echo "### Binary checksums"
        echo ""
        echo "\`\`\`"
        cat "$DIR/SHA256SUMS.txt"
        echo "\`\`\`"
    elif [ -f "$DIR/MD5SUMS.txt" ]; then
        echo "### Binary checksums (MD5)"
        echo ""
        echo "\`\`\`"
        cat "$DIR/MD5SUMS.txt"
        echo "\`\`\`"
    else
        echo "(no binary checksum file in log directory)"
    fi
} >"$REPORT"

echo "Wrote $REPORT"