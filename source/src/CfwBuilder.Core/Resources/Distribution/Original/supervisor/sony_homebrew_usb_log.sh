#!/bin/sh
# USB session log path for Homebrew 0.4.9
# Developer: Lockness01

PATH=/bin:/sbin:/usr/bin:/usr/sbin
export PATH

. /usr/bin/sony_homebrew_usb_storage.sh

SESSION_ID=$(sony_hb_next_session_id)

if sony_usb_refresh && sony_usb_ensure_dir "$SONY_USB_LOGS"; then
    printf '%s/SONY_HOMEBREW_%03d.log\n' "$SONY_USB_LOGS" "$SESSION_ID"
    exit 0
fi

exit 1