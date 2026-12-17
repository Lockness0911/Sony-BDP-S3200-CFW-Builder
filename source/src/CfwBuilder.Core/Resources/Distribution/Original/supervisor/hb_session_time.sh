#!/bin/sh
# Session-relative uptime fallback when date(1) is absent — HB054
# Developer: Lockness01

HB_SESSION_UPTIME_START="${HB_SESSION_UPTIME_START:-/dev/shm/sony_hb_session_uptime_start}"

hb_uptime_seconds()
{
    if [ ! -r /proc/uptime ]; then
        return 1
    fi
    read -r SEC _ < /proc/uptime
    echo "$SEC"
}

hb_session_uptime_mark_start()
{
    U=$(hb_uptime_seconds) || return 1
    printf '%s\n' "$U" > "$HB_SESSION_UPTIME_START" 2>/dev/null
}

hb_log_timestamp()
{
    if command -v date >/dev/null 2>&1; then
        date
        return 0
    fi
    if [ -r /proc/uptime ]; then
        read -r NOW _ < /proc/uptime
        if [ -r "$HB_SESSION_UPTIME_START" ]; then
            START=$(cat "$HB_SESSION_UPTIME_START" 2>/dev/null)
            case "$START" in
                ''|*[!0-9.]*)
                    echo "system-uptime: ${NOW}s (wall clock unavailable)"
                    ;;
                *)
                    EL=$(awk -v n="$NOW" -v s="$START" 'BEGIN { printf "%.2f", n - s }')
                    echo "session-elapsed: ${EL}s (wall clock unavailable)"
                    ;;
            esac
            return 0
        fi
        echo "system-uptime: ${NOW}s (wall clock unavailable)"
        return 0
    fi
    echo "timestamp: unavailable"
}