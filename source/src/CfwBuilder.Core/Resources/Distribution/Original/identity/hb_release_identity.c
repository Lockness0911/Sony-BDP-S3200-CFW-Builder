#include "hb_release_identity.h"

#include <stdio.h>
#include <string.h>

#define HB_IDENTITY_PATH "/usr/bin/hb_runtime_identity.sh"

static char hb_firmware[32];
static char hb_version[16];
static char hb_build[16];
static char hb_cfw[24];
static int hb_loaded;
static const char hb_unavailable[] = "unavailable";

static int copy_value(const char *line, const char *key, char *dest, size_t dest_len)
{
    size_t key_len;
    const char *value;
    size_t n = 0;

    key_len = strlen(key);
    if (strncmp(line, key, key_len) != 0 || line[key_len] != '=')
        return 0;
    value = line + key_len + 1;
    if (*value == '"')
        value++;
    while (*value && *value != '"' && *value != '\n' && *value != '\r' && n + 1 < dest_len) {
        dest[n++] = *value++;
    }
    dest[n] = '\0';
    return n > 0;
}

int HB_LoadReleaseIdentity(void)
{
    FILE *fp;
    char line[160];

    hb_firmware[0] = '\0';
    hb_version[0] = '\0';
    hb_build[0] = '\0';
    hb_cfw[0] = '\0';
    hb_loaded = 0;
    /* Read-only. This file is part of the SquashFS root and is never rewritten here. */
    fp = fopen(HB_IDENTITY_PATH, "r");
    if (!fp)
        return -1;
    while (fgets(line, sizeof(line), fp)) {
        copy_value(line, "HB_FIRMWARE", hb_firmware, sizeof(hb_firmware));
        copy_value(line, "HB_VERSION", hb_version, sizeof(hb_version));
        copy_value(line, "HB_BUILD", hb_build, sizeof(hb_build));
        copy_value(line, "HB_CFW_LABEL", hb_cfw, sizeof(hb_cfw));
    }
    fclose(fp);
    if (!hb_firmware[0] || !hb_version[0] || !hb_build[0] || !hb_cfw[0])
        return -1;
    hb_loaded = 1;
    return 0;
}

const char *HB_ReleaseFirmware(void)
{
    return hb_loaded ? hb_firmware : hb_unavailable;
}

const char *HB_ReleaseVersion(void)
{
    return hb_loaded ? hb_version : hb_unavailable;
}

const char *HB_ReleaseBuild(void)
{
    return hb_loaded ? hb_build : hb_unavailable;
}

const char *HB_ReleaseCfwLabel(void)
{
    return hb_loaded ? hb_cfw : hb_unavailable;
}
