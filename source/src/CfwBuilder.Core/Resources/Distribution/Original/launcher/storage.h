#ifndef SONY_HOMEBREW_STORAGE_H
#define SONY_HOMEBREW_STORAGE_H

#include <stddef.h>
#include <stdio.h>

#define HB_USB_MOUNT_MAX   256
#define HB_USB_PATH_MAX    512
#define HB_USB_DATA_SUFFIX "/SONY_HOMEBREW"

/* Application health heartbeat (event loop / frame tick), not user input. */
#define HB_SESSION_HEALTH_FILE "/dev/shm/sony_session.health"

/* Shared runtime state (also used by shell helpers). */
#define HB_USB_STATE_MOUNT    "/dev/shm/sony_usb_mount"
#define HB_USB_STATE_WRITABLE "/dev/shm/sony_usb_writable"

/* Drop cached mount (e.g. after USB disconnect). */
void HB_USBInvalidate(void);

/* Refresh mount table; 0 = USB data root usable, negative errno-style. */
int HB_USBRefresh(void);

/* Non-zero only when /proc/mounts shows a writable USB volume. */
int HB_USBAvailable(void);

const char *HB_USBMountPath(void);

int HB_USBBuildDataPath(char *out, size_t outsz);
int HB_USBBuildSubPath(char *out, size_t outsz, const char *rel);

int HB_USBDataRootReady(void);

void HB_NotifyHealth(void);

#define HB_NotifyActivity HB_NotifyHealth

#endif