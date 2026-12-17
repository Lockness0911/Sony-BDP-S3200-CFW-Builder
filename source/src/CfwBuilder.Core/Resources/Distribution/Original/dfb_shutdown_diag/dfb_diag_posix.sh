#!/bin/sh
# POSIX helpers for BDP-S3200 diagnostic shell scripts (no dirname/tail/cut/date).
# Developer: Lockness01

# Wall-clock or kernel uptime stamp for logs.
dfb_diag_timestamp()
{
    if command -v date >/dev/null 2>&1; then
        date 2>/dev/null && return 0
    fi
    if [ -r /proc/uptime ]; then
        read -r sec _ < /proc/uptime
        printf 'uptime=%ss (wall clock unavailable)\n' "$sec"
        return 0
    fi
    printf 'timestamp unavailable\n'
}

# Seconds from /proc/uptime or empty.
dfb_diag_uptime_sec()
{
    if [ ! -r /proc/uptime ]; then
        return 1
    fi
    read -r sec _ < /proc/uptime
    printf '%s\n' "$sec"
}

# Elapsed seconds since mark file (shell arithmetic, fractional uptime).
dfb_diag_elapsed_since_file()
{
    mark="$1"
    if [ ! -r /proc/uptime ] || [ ! -r "$mark" ]; then
        return 1
    fi
    read -r now _ < /proc/uptime
    read -r start < "$mark" 2>/dev/null || return 1
    # shell supports fractional via awk if present
    if command -v awk >/dev/null 2>&1; then
        awk -v n="$now" -v s="$start" 'BEGIN { printf "%.3f", n - s }'
        return 0
    fi
  # integer fallback
    now_i=${now%%.*}
    start_i=${start%%.*}
    echo $((now_i - start_i))
}

# Classify Fusion/Object D_DEBUG output vs diagnostic config echoes.
# Prints: no | config_echo_only | library_debug
dfb_fusion_object_debug_class()
{
    f="$1"
    lib=0
    cfg=0

    if [ ! -f "$f" ]; then
        echo "no"
        return
    fi

    while IFS= read -r line; do
        case "$line" in
            DIAG:*|DFBARGS:*|commandline\ read:*)
                case "$line" in
                    *Fusion/Object*|*debug=Fusion/Object*)
                        cfg=1
                        ;;
                esac
                continue
                ;;
        esac
        case "$line" in
            *\ Fusion/Object:*|*Fusion/Object:\ *)
                lib=1
                ;;
            *'-> zombie'*)
                lib=1
                ;;
        esac
    done < "$f"

    if [ "$lib" -eq 1 ]; then
        echo "library_debug"
    elif [ "$cfg" -eq 1 ]; then
        echo "config_echo_only"
    else
        echo "no"
    fi
}

# Verify every line in LOG_*SUMS.txt after all files are final (POSIX).
dfb_verify_log_manifest()
{
    dir="$1"
    manifest=""
    fail=0

    if [ -f "$dir/LOG_SHA256SUMS.txt" ]; then
        manifest="$dir/LOG_SHA256SUMS.txt"
    elif [ -f "$dir/LOG_MD5SUMS.txt" ]; then
        manifest="$dir/LOG_MD5SUMS.txt"
    else
        echo "VERIFY: no log checksum manifest in $dir"
        return 1
    fi

    (
        cd "$dir" || exit 1
        if command -v sha256sum >/dev/null 2>&1 && [ -f LOG_SHA256SUMS.txt ]; then
            sha256sum -c LOG_SHA256SUMS.txt >/dev/null 2>&1 || exit 1
        elif command -v md5sum >/dev/null 2>&1 && [ -f LOG_MD5SUMS.txt ]; then
            md5sum -c LOG_MD5SUMS.txt >/dev/null 2>&1 || exit 1
        else
            exit 1
        fi
    ) && echo "VERIFY: manifest OK ($manifest)" || {
        echo "VERIFY: manifest FAILED ($manifest)"
        return 1
    }
}