#!/bin/sh

# Sony Homebrew Application Supervisor
# Developer: Lockness01
# Version: read from /usr/bin/hb_runtime_identity.sh

if [ "$#" -ne 2 ]; then
    echo "Usage: $0 LAUNCHER GAME"
    exit 1
fi

LAUNCHER="$1"
GAME="$2"

if [ ! -x "$LAUNCHER" ] || [ ! -x "$GAME" ]; then
    echo "Application executable missing"
    exit 1
fi

printf 'Sony Homebrew Application Supervisor\n'
printf 'Developer: Lockness01\n'

dfb_diag_return()
{
    DIAG_RESULT="$1"
    printf 'Diagnostic exit code: %s\n' "$DIAG_RESULT"
    case "$DIAG_RESULT" in
        0)
            echo "Diagnostic completed — returning to Homebrew"
            ;;
        20)
            echo "Diagnostic preparation failed — returning to Homebrew"
            ;;
        1)
            echo "Diagnostic execution failure — returning to Homebrew"
            ;;
        2)
            echo "Diagnostic report/checksum failure — returning to Homebrew"
            ;;
        *)
            echo "Diagnostic unexpected exit — returning to Homebrew"
            ;;
    esac
}

stress_run()
{
    CYCLES="$1"
    STRESS=/usr/bin/sony_dfb_resource_stress_launcher.sh
    if [ ! -x "$STRESS" ]; then
        echo "Resource stress launcher missing"
        exit 1
    fi
    "$STRESS" "$CYCLES"
    dfb_diag_return $?
}

while :; do

    echo "Starting homebrew launcher"
    CFW_GFX=/usr/local/cfw_graphics
    if [ ! -f "$CFW_GFX/lib/libdirectfb-1.2.so.0" ] \
        || [ ! -f "$CFW_GFX/modules/systems/libdirectfb_mtk.so" ] \
        || [ ! -f "$CFW_GFX/modules/gfxdrivers/libdirectfb_mt85.so" ]; then
        echo "Homebrew graphics runtime missing"
        exit 1
    fi
    # This prefix applies only to this command. Sony applications do not inherit it.
    LD_LIBRARY_PATH="$CFW_GFX/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" \
    DFBARGS="module-dir=$CFW_GFX/modules" \
        "$LAUNCHER"
    RESULT=$?

    printf 'Launcher exit code: %s\n' "$RESULT"

    case "$RESULT" in
        0)
            echo "Home requested"
            exit 0
            ;;

        10)
            echo "Starting native DOOM"
            # Same firmware graphics as the menu. The launcher keeps saves, audio, and cleanup.
            LD_LIBRARY_PATH="$CFW_GFX/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" \
            DFBARGS="module-dir=$CFW_GFX/modules" \
                "$GAME"
            GAME_RESULT=$?

            printf 'Game exit code: %s\n' "$GAME_RESULT"

            case "$GAME_RESULT" in
                0|20)
                    echo "Game finished - returning to Homebrew"
                    ;;
                139)
                    echo "Game segmentation fault - ending session"
                    exit 1
                    ;;
                *)
                    echo "Game runtime failure - ending session"
                    exit 1
                    ;;
            esac
            ;;

        11)
            echo "Original disc interface requested"
            exit 11
            ;;

        12)
            echo "Starting DirectFB shutdown matrix"
            DFB_DIAG=/usr/bin/sony_dfb_shutdown_diag_launcher.sh
            [ -x "$DFB_DIAG" ] || exit 1
            "$DFB_DIAG" matrix
            dfb_diag_return $?
            ;;

        13)
            echo "Starting DirectFB init and resource probes"
            DFB_DIAG=/usr/bin/sony_dfb_shutdown_diag_launcher.sh
            [ -x "$DFB_DIAG" ] || exit 1
            "$DFB_DIAG" probe
            dfb_diag_return $?
            ;;

        14)
            echo "Starting DFB resource stress (10 cycles)"
            stress_run 10
            ;;

        15)
            echo "Starting DFB resource stress (25 cycles)"
            stress_run 25
            ;;

        16)
            echo "Starting DFB resource stress (50 cycles)"
            stress_run 50
            ;;

        *)
            echo "Launcher failed - ending session"
            exit 1
            ;;
    esac
done