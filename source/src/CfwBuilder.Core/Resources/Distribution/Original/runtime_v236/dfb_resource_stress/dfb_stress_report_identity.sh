#!/bin/sh
# Reconcile STRESS_SUMMARY.md identity with the running firmware.
# Developer: Lockness01
set -u

DIR="${1:-.}"
SUM="$DIR/STRESS_SUMMARY.md"

if [ ! -f "$SUM" ]; then
    exit 0
fi

if [ -r /usr/bin/hb_runtime_identity.sh ]; then
    # shellcheck source=/dev/null
    . /usr/bin/hb_runtime_identity.sh
fi

RUNTIME_FW="${HB_FIRMWARE:-unavailable}"
RUNTIME_HB="${HB_BUILD:-unavailable}"
STRESS_APP_NAME="dfb_resource_stress"

TMP="${SUM}.identity_tmp"
awk -v rf="$RUNTIME_FW" -v rh="$RUNTIME_HB" -v sa="$STRESS_APP_NAME" '
BEGIN { done=0 }
/^\*\*Firmware target:\*\*/ {
    if (!done) {
        print "**Firmware target:** " rf
        print "**Homebrew session build:** " rh
        print "**Stress application:** " sa
        done=1
    }
    next
}
{ print }
' "$SUM" >"$TMP" && mv "$TMP" "$SUM"