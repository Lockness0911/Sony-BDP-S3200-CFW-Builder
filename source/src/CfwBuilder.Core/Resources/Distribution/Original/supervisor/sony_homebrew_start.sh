#!/bin/sh

# Sony Homebrew Runtime Entry. Release identity is read from hb_runtime_identity.sh.
# Developer: Lockness01

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

SUPERVISOR=/usr/bin/sony_homebrew_session.sh
LAUNCHER=/usr/bin/sony_homebrew
GAME=/usr/bin/sony_doom_launcher.sh
LOCK=/dev/shm/sony_homebrew.lock
USB_LOG_HELPER=/usr/bin/sony_homebrew_usb_log.sh
USB_STORAGE=/usr/bin/sony_homebrew_usb_storage.sh
HEALTH_FILE=/dev/shm/sony_session.health

HB_HEALTH_STALL_SEC="${HB_HEALTH_STALL_SEC:-120}"
HB_HEALTH_POLL_SEC="${HB_HEALTH_POLL_SEC:-10}"
HB_RAM_LOG_MAX="${HB_RAM_LOG_MAX:-524288}"

if [ -r /usr/bin/hb_runtime_identity.sh ]; then
    . /usr/bin/hb_runtime_identity.sh
fi
. /usr/bin/hb_session_time.sh

health_mtime()
{
    if [ ! -f "$HEALTH_FILE" ]; then
        echo 0
        return
    fi
    stat -c %Y "$HEALTH_FILE" 2>/dev/null || echo 0
}

touch_health()
{
    date +%s > "$HEALTH_FILE" 2>/dev/null
}

pid_running()
{
    if command -v pidof >/dev/null 2>&1; then
        pidof "$1" >/dev/null 2>&1
        return $?
    fi
    killall -0 "$1" 2>/dev/null
}

trim_ram_log()
{
    if [ ! -f "$LOG" ]; then
        return
    fi
    SIZE=$(wc -c < "$LOG" 2>/dev/null || echo 0)
    if [ "$SIZE" -gt "$HB_RAM_LOG_MAX" ] 2>/dev/null; then
        SKIP=$((SIZE - HB_RAM_LOG_MAX))
        dd if="$LOG" of="$LOG.trim" bs=1 skip="$SKIP" 2>/dev/null
        mv "$LOG.trim" "$LOG" 2>/dev/null
        echo "log: RAM buffer trimmed to ${HB_RAM_LOG_MAX} bytes" >> "$LOG"
    fi
}

flush_usb_log()
{
    if [ -z "$USB_LOG_PATH" ] || [ ! -f "$LOG" ]; then
        return 1
    fi
    if [ ! -x "$USB_STORAGE" ]; then
        return 1
    fi
    # shellcheck disable=SC1090
    . "$USB_STORAGE"
    sony_usb_refresh || return 1
    sony_usb_ensure_dir "$SONY_USB_LOGS" || return 1
    cp "$LOG" "$USB_LOG_PATH" 2>/dev/null || return 1
    sync
    return 0
}

terminate_gracefully()
{
    TARGET="$1"
    REASON="$2"

    echo "health: $REASON — SIGTERM $TARGET" >> "$LOG"
    trim_ram_log
    flush_usb_log

    if command -v pidof >/dev/null 2>&1; then
        for pid in $(pidof "$TARGET" 2>/dev/null); do
            kill -TERM "$pid" 2>/dev/null
        done
    else
        killall -TERM "$TARGET" 2>/dev/null
    fi

    sleep 3

    if pid_running "$TARGET"; then
        echo "health: $TARGET still stalled — SIGKILL" >> "$LOG"
        flush_usb_log
        killall -KILL "$TARGET" 2>/dev/null
    fi
}

umask 077

if [ ! -x "$SUPERVISOR" ] ||
   [ ! -x "$LAUNCHER" ] ||
   [ ! -x "$GAME" ]; then
    echo "ERROR: Homebrew runtime incomplete"
    exit 1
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
    echo "ERROR: RAM-backed storage unavailable"
    exit 1
fi

if ! mkdir "$LOCK" 2>/dev/null; then
    echo "ERROR: Homebrew session already active"
    exit 1
fi

trap 'trim_ram_log; flush_usb_log; rmdir "$LOCK" 2>/dev/null' 0

HB_SESSION_ID="001"
USB_LOG_PATH=""

# shellcheck disable=SC1090
. "$USB_STORAGE"
sony_usb_prepare_data_tree 2>/dev/null
HB_SESSION_ID=$(sony_hb_next_session_id)

if sony_usb_refresh && sony_usb_ensure_dir "$SONY_USB_LOGS"; then
    USB_LOG_PATH="$SONY_USB_LOGS/SONY_HOMEBREW_$(printf '%03d' "$HB_SESSION_ID").log"
fi

LOG="/dev/shm/sony_hb_session_$(printf '%03d' "$HB_SESSION_ID").log"

hb_session_uptime_mark_start

{
    echo "================================"
    echo "Sony Homebrew Runtime ${HB_RUNTIME_TAG:-unavailable}"
    echo "Developer: Lockness01"
    echo "Launcher version: ${HB_VERSION:-unavailable}"
    echo "Firmware target: ${HB_FIRMWARE:-unavailable}"
    echo "Build identifier: ${HB_BUILD:-unavailable}"
    echo "Session id: $HB_SESSION_ID"
    echo "Session log (RAM): $LOG"
    echo "Session log (USB): ${USB_LOG_PATH:-unavailable}"
    echo "Health monitor: stall ${HB_HEALTH_STALL_SEC}s (no idle/session cap)"
    echo "Health file: $HEALTH_FILE"
    hb_log_timestamp
    echo "================================"
    echo "PASS: Session lock acquired"
} >> "$LOG" 2>&1

flush_usb_log
touch_health

(
    LOG_FLUSHER_SEC=15
    while :; do
        sleep "$LOG_FLUSHER_SEC"
        trim_ram_log
        flush_usb_log
    done
) &
FLUSH_PID=$!

(
    while :; do
        sleep "$HB_HEALTH_POLL_SEC"
        NOW=$(date +%s 2>/dev/null || echo 0)
        LAST=$(health_mtime)
        AGE=$((NOW - LAST))

        if [ "$HB_HEALTH_STALL_SEC" -le 0 ]; then
            continue
        fi

        if pid_running sony_homebrew; then
            if [ "$LAST" -gt 0 ] &&
               [ "$AGE" -ge "$HB_HEALTH_STALL_SEC" ]; then
                terminate_gracefully sony_homebrew \
                    "launcher heartbeat stale ${AGE}s"
            fi
            continue
        fi

        if pid_running doom_sony; then
            if [ "$LAST" -gt 0 ] &&
               [ "$AGE" -ge "$HB_HEALTH_STALL_SEC" ]; then
                terminate_gracefully doom_sony \
                    "DOOM heartbeat stale ${AGE}s"
            fi
            continue
        fi
    done
) &
HEALTH_PID=$!

"$SUPERVISOR" "$LAUNCHER" "$GAME" >> "$LOG" 2>&1
RESULT=$?

kill "$FLUSH_PID" "$HEALTH_PID" 2>/dev/null
wait "$FLUSH_PID" "$HEALTH_PID" 2>/dev/null

{
    echo "Homebrew session exit code: $RESULT"
    echo "Application exit code: $RESULT"
    hb_log_timestamp
} >> "$LOG" 2>&1

trim_ram_log
flush_usb_log

if [ -f /tmp/hb_usb.log ]; then
    echo "=== browser preamble (/tmp/hb_usb.log) ===" >> "$LOG"
    cat /tmp/hb_usb.log >> "$LOG" 2>/dev/null
    flush_usb_log
fi

exit "$RESULT"