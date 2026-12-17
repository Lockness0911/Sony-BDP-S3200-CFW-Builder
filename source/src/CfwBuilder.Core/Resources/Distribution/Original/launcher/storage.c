#include "storage.h"
#include "compat.h"

#include <errno.h>
#include <stdio.h>
#include <string.h>
#include <sys/stat.h>
#include <time.h>
#include <unistd.h>

static char hb_usb_mount[HB_USB_MOUNT_MAX];
static int hb_usb_writable;

static int HB_IsUsbDevice(const char *device)
{
    if (!device)
        return 0;

    return strncmp(device, "/dev/sd", 7) == 0;
}

static int HB_IsUsbMountpoint(const char *mountpoint)
{
    if (!mountpoint)
        return 0;

    if (strncmp(mountpoint, "/mnt/sd", 7) != 0)
        return 0;

    return mountpoint[7] != '\0';
}

static int HB_MountLooksPresent(const char *mountpoint)
{
    FILE *fp;
    char line[2048];
    char device[128];
    char mp[256];
    char fstype[64];

    fp = fopen("/proc/mounts", "r");

    if (!fp)
        return 0;

    while (fgets(line, sizeof(line), fp)) {

        if (sscanf(line, "%127s %255s %63s",
                   device, mp, fstype) != 3)
            continue;

        if (!HB_IsUsbDevice(device))
            continue;

        if (strcmp(mp, mountpoint) == 0) {
            fclose(fp);
            return 1;
        }
    }

    fclose(fp);
    return 0;
}

static int HB_TryWriteProbe(const char *mountpoint)
{
    char probe[HB_USB_PATH_MAX];
    FILE *fp;
    int n;

    if (!mountpoint || !mountpoint[0])
        return 0;

    if (!HB_MountLooksPresent(mountpoint))
        return 0;

    n = snprintf(
        probe, sizeof(probe),
        "%s/.sony_usb_probe",
        mountpoint);

    if (n < 0 || n >= (int)sizeof(probe))
        return 0;

    fp = fopen(probe, "w");

    if (!fp)
        return 0;

    fprintf(fp, "ok\n");
    fclose(fp);
    unlink(probe);

    return 1;
}

static void HB_PublishState(void)
{
    FILE *fp;

    fp = fopen(HB_USB_STATE_MOUNT, "w");

    if (fp) {
        fprintf(fp, "%s\n", hb_usb_mount);
        fclose(fp);
    }

    fp = fopen(HB_USB_STATE_WRITABLE, "w");

    if (fp) {
        fprintf(fp, "%d\n", hb_usb_writable);
        fclose(fp);
    }
}

static void HB_ClearState(void)
{
    hb_usb_mount[0] = '\0';
    hb_usb_writable = 0;
    HB_PublishState();
}

void HB_USBInvalidate(void)
{
    HB_ClearState();
}

int HB_USBRefresh(void)
{
    FILE *fp;
    char line[2048];
    char device[128];
    char mountpoint[256];
    char fstype[64];
    char best[HB_USB_MOUNT_MAX];
    int found;

    best[0] = '\0';
    found = 0;

    fp = fopen("/proc/mounts", "r");

    if (!fp) {
        HB_ClearState();
        return -errno;
    }

    while (fgets(line, sizeof(line), fp)) {

        if (sscanf(line, "%127s %255s %63s",
                   device, mountpoint, fstype) != 3)
            continue;

        if (!HB_IsUsbDevice(device))
            continue;

        if (!HB_IsUsbMountpoint(mountpoint))
            continue;

        if (strstr(line, " ro,") != NULL ||
            strstr(line, " ro ") != NULL)
            continue;

        if (!HB_TryWriteProbe(mountpoint))
            continue;

        strcpy(best, mountpoint);
        found = 1;
        break;
    }

    fclose(fp);

    if (!found) {
        HB_ClearState();
        return -ENODEV;
    }

    strcpy(hb_usb_mount, best);
    hb_usb_writable = 1;
    HB_PublishState();

    return 0;
}

const char *HB_USBMountPath(void)
{
    if (!hb_usb_mount[0])
        return NULL;

    if (!HB_MountLooksPresent(hb_usb_mount)) {
        HB_ClearState();
        return NULL;
    }

    return hb_usb_mount;
}

int HB_USBAvailable(void)
{
    int ok;

    if (!hb_usb_mount[0] || !hb_usb_writable)
        return 0;

    if (!HB_MountLooksPresent(hb_usb_mount)) {
        HB_USBRefresh();
        return 0;
    }

    ok = HB_TryWriteProbe(hb_usb_mount);

    if (!ok) {
        HB_ClearState();
        (void)HB_USBRefresh();
        return 0;
    }

    return 1;
}

int HB_USBBuildDataPath(char *out, size_t outsz)
{
    const char *mount;
    int n;

    mount = HB_USBMountPath();

    if (!mount)
        return -ENODEV;

    n = snprintf(
        out, outsz,
        "%s%s",
        mount,
        HB_USB_DATA_SUFFIX);

    if (n < 0 || (size_t)n >= outsz)
        return -ENAMETOOLONG;

    return 0;
}

int HB_USBBuildSubPath(char *out, size_t outsz, const char *rel)
{
    char data[HB_USB_PATH_MAX];
    int n;

    if (HB_USBBuildDataPath(data, sizeof(data)) != 0)
        return -ENODEV;

    if (!rel || !rel[0])
        return -EINVAL;

    while (rel[0] == '/')
        rel++;

    n = snprintf(out, outsz, "%s/%s", data, rel);

    if (n < 0 || (size_t)n >= outsz)
        return -ENAMETOOLONG;

    return 0;
}

static int HB_MkdirIfMissing(const char *path)
{
    if (mkdir(path, 0755) == 0)
        return 0;

    if (errno == EEXIST) {
        struct stat st;

        if (HB_Lstat(path, &st) == 0 && S_ISDIR(st.st_mode))
            return 0;

        return -ENOTDIR;
    }

    return -errno;
}

static int HB_EnsureDirChain(const char *path)
{
    char buf[HB_USB_PATH_MAX];
    char *slash;
    int rc;

    if (strlen(path) >= sizeof(buf))
        return -ENAMETOOLONG;

    strcpy(buf, path);

    for (slash = buf + 1; *slash; slash++) {
        if (*slash != '/')
            continue;

        *slash = '\0';
        rc = HB_MkdirIfMissing(buf);

        if (rc != 0 && rc != -EEXIST)
            return rc;

        *slash = '/';
    }

    return HB_MkdirIfMissing(buf);
}

int HB_USBDataRootReady(void)
{
    static const char *rels[] = {
        "Games",
        "Saves",
        "Saves/DOOM",
        "Settings",
        "Logs",
        NULL
    };
    char path[HB_USB_PATH_MAX];
    int i;
    int rc;

    rc = HB_USBRefresh();

    if (rc != 0)
        return rc;

    if (!HB_USBAvailable())
        return -ENODEV;

    for (i = 0; rels[i]; i++) {
        rc = HB_USBBuildSubPath(path, sizeof(path), rels[i]);

        if (rc != 0)
            return rc;

        rc = HB_EnsureDirChain(path);

        if (rc != 0)
            return rc;

        if (!HB_TryWriteProbe(path) &&
            !HB_TryWriteProbe(HB_USBMountPath()))
            return -EROFS;
    }

    return 0;
}

void HB_NotifyHealth(void)
{
    static time_t last_write;
    FILE *fp;
    time_t now;

    now = time(NULL);

    if (last_write != 0 && now <= last_write)
        return;

    last_write = now;

    fp = fopen(HB_SESSION_HEALTH_FILE, "w");

    if (!fp)
        return;

    fprintf(fp, "%ld\n", (long)now);
    fclose(fp);
}