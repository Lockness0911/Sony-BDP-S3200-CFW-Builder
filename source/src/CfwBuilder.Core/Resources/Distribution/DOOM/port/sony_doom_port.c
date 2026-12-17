/*
 * Copyright (C) 2026 Lockness01
 *
 * Port changes for the Sony BDP-S3200, 2026.
 * Engine copyright notices remain in the engine sources.
 *
 * This program is free software; you can redistribute it and/or
 * modify it under the terms of the GNU General Public License
 * as published by the Free Software Foundation; either version 2
 * of the License, or (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 */

/* Sony BDP-S3200 DOOM port hooks. */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <errno.h>
#include <sys/wait.h>
#include <dirent.h>

#include "doomkeys.h"
#include "doomtype.h"
#include "m_controls.h"

void M_StartMessage(char *string, void *routine, boolean input);

#include "sony_doom_port.h"

#define SONY_DOOM_WORK            "/dev/shm/sony_doom_work"
#define SONY_USB_SLOT_FILE        "/dev/shm/sony_doom_usb_slot"
#define SONY_SAVE_MODE_FILE       "/dev/shm/sony_doom_save_mode"
#define SONY_USB_SYNC             "/usr/bin/sony_doom_usb_sync.sh"
#define SONY_DIRTY_FILE           "/dev/shm/sony_doom_save_dirty"
#define SONY_EXPORT_FAIL_FILE     "/dev/shm/sony_doom_usb_export_failed"
#define SONY_FP_SCRIPT            "/usr/bin/sony_doom_save_fingerprint.sh"

static void Sony_SaveLog(const char *msg)
{
    printf("SONY_SAVE: %s\n", msg);
    fflush(stdout);
}

static void Sony_MarkSaveDirty(void)
{
    FILE *fp;

    fp = fopen(SONY_DIRTY_FILE, "w");

    if (!fp)
        return;

    fprintf(fp, "1\n");
    fclose(fp);
}

static void Sony_ClearSaveDirty(void)
{
    unlink(SONY_DIRTY_FILE);
}

static void Sony_MarkExportFailed(void)
{
    FILE *fp;

    fp = fopen(SONY_EXPORT_FAIL_FILE, "w");

    if (!fp)
        return;

    fprintf(fp, "1\n");
    fclose(fp);
}

static void Sony_ClearExportFailed(void)
{
    unlink(SONY_EXPORT_FAIL_FILE);
}

static void Sony_SaveLogErr(const char *msg)
{
    fprintf(stderr, "SONY_SAVE: %s (errno=%d %s)\n",
            msg, errno, strerror(errno));
    fflush(stderr);
}

static int Sony_ReadUsbSlot(char *buf, size_t len)
{
    FILE *fp;

    fp = fopen(SONY_USB_SLOT_FILE, "r");

    if (!fp)
        return 0;

    if (!fgets(buf, (int)len, fp)) {
        fclose(fp);
        return 0;
    }

    fclose(fp);

    len = strlen(buf);

    while (len > 0 && (buf[len - 1] == '\n' || buf[len - 1] == '\r')) {
        buf[len - 1] = '\0';
        len--;
    }

    return buf[0] != '\0';
}

static int Sony_SaveModeUsb(void)
{
    FILE *fp;
    char mode[16];

    fp = fopen(SONY_SAVE_MODE_FILE, "r");

    if (!fp)
        return 0;

    if (!fgets(mode, sizeof(mode), fp)) {
        fclose(fp);
        return 0;
    }

    fclose(fp);

    return strncmp(mode, "rw", 2) == 0;
}

static int Sony_NameIsEngineSlotDsg(const char *name)
{
    size_t len;

    if (!name)
        return 0;

    len = strlen(name);

    if (len < 11)
        return 0;

    if (strncasecmp(name, "doomsav", 7) != 0)
        return 0;

    if (name[7] < '0' || name[7] > '7')
        return 0;

    if (strcasecmp(name + 8, ".dsg") != 0)
        return 0;

    return 1;
}

static int Sony_DirHasEngineSlotDsg(const char *dir)
{
    DIR *d;
    struct dirent *entry;

    d = opendir(dir);

    if (!d) {
        Sony_SaveLogErr("opendir failed");
        return 0;
    }

    while ((entry = readdir(d)) != NULL) {
        if (Sony_NameIsEngineSlotDsg(entry->d_name)) {
            closedir(d);
            return 1;
        }
    }

    closedir(d);
    return 0;
}

static void Sony_LogRamSaveCheck(const char *work)
{
    char path[640];
    int count = 0;
    DIR *d;
    struct dirent *entry;

    snprintf(path, sizeof(path), "%s/%s", work, SONY_SAVEGAME_SUBDIR);
    Sony_SaveLog("checking engine RAM save directory");
    printf("SONY_SAVE: path=%s\n", path);
    fflush(stdout);

    d = opendir(path);

    if (d) {
        while ((entry = readdir(d)) != NULL) {
            if (!Sony_NameIsEngineSlotDsg(entry->d_name))
                continue;
            printf("SONY_SAVE: slot file %s/%s\n", path, entry->d_name);
            fflush(stdout);
            count++;
        }
        closedir(d);
    }

    if (count == 0) {
        snprintf(path, sizeof(path), "%s/savegame", work);
        d = opendir(path);
        if (d) {
            while ((entry = readdir(d)) != NULL) {
                if (!Sony_NameIsEngineSlotDsg(entry->d_name))
                    continue;
                printf("SONY_SAVE: slot file %s/%s\n", path, entry->d_name);
                fflush(stdout);
                count++;
            }
            closedir(d);
        }
    }

    if (count == 0)
        Sony_SaveLog("no engine slot .dsg in RAM work tree");
}

static int Sony_FingerprintStoreAll(void)
{
    char cmd[512];
    int status;

    snprintf(cmd, sizeof(cmd),
             "%s save-store %s",
             SONY_FP_SCRIPT, SONY_DOOM_WORK);
    status = system(cmd);

    if (status == -1 || !WIFEXITED(status) || WEXITSTATUS(status) != 0) {
        Sony_SaveLogErr("save fingerprint store failed");
        return 0;
    }

    snprintf(cmd, sizeof(cmd),
             "%s config-store %s",
             SONY_FP_SCRIPT, SONY_DOOM_WORK);
    status = system(cmd);

    if (status == -1 || !WIFEXITED(status) || WEXITSTATUS(status) != 0) {
        Sony_SaveLogErr("config fingerprint store failed");
        return 0;
    }

    return 1;
}

static int Sony_VerifyUsbSlotQuiet(const char *slot_path)
{
    char save_dir[640];

    snprintf(save_dir, sizeof(save_dir),
             "%s/%s", slot_path, SONY_SAVEGAME_SUBDIR);

    if (Sony_DirHasEngineSlotDsg(save_dir))
        return 1;

    snprintf(save_dir, sizeof(save_dir), "%s/savegame", slot_path);
    return Sony_DirHasEngineSlotDsg(save_dir);
}

static int Sony_RunUsbSync(const char *work, const char *dest)
{
    char cmd[1024];
    int status;

    snprintf(
        cmd, sizeof(cmd),
        "%s %s %s",
        SONY_USB_SYNC,
        work,
        dest);

    printf("SONY_SAVE: sync %s\n", cmd);
    fflush(stdout);

    status = system(cmd);

    if (status == -1) {
        Sony_SaveLogErr("system(sync) failed");
        return -1;
    }

    if (!WIFEXITED(status) || WEXITSTATUS(status) != 0) {
        fprintf(stderr, "SONY_SAVE: sync exit status 0x%x\n", status);
        fflush(stderr);
        return -1;
    }

    sync();

    if (!Sony_VerifyUsbSlotQuiet(dest)) {
        Sony_SaveLogErr("USB slot missing engine save after sync");
        return -1;
    }

    Sony_SaveLog("USB slot save verified");
    return 0;
}

void Sony_MenuKeysInit(void)
{
    key_menu_confirm = KEY_ENTER;
    key_menu_abort = KEY_ESCAPE;
}

void Sony_DoomAfterSaveGame(void)
{
    char slot_path[512];
    char local_save[640];
    int ok;

    snprintf(
        local_save, sizeof(local_save),
        "%s/%s", SONY_DOOM_WORK, SONY_SAVEGAME_SUBDIR);

    Sony_SaveLog("after G_DoSaveGame — verify RAM save");
    Sony_LogRamSaveCheck(SONY_DOOM_WORK);

    if (!Sony_DirHasEngineSlotDsg(local_save)) {
        snprintf(local_save, sizeof(local_save),
                 "%s/savegame", SONY_DOOM_WORK);
        if (!Sony_DirHasEngineSlotDsg(local_save)) {
            M_StartMessage(
                "SAVE FAILED\nNO SAVE FILE IN RAM",
                NULL, false);
            return;
        }
    }

    if (!Sony_SaveModeUsb()) {
        M_StartMessage(
            "SAVED (RAM ONLY)\nUSB STORAGE UNAVAILABLE",
            NULL, false);
        return;
    }

    if (!Sony_ReadUsbSlot(slot_path, sizeof(slot_path))) {
        M_StartMessage(
            "SAVED (RAM ONLY)\nUSB SLOT NOT READY",
            NULL, false);
        return;
    }

    ok = Sony_RunUsbSync(SONY_DOOM_WORK, slot_path);

    if (ok == 0) {
        if (Sony_FingerprintStoreAll()) {
            Sony_ClearSaveDirty();
            Sony_ClearExportFailed();
            Sony_SaveLog(
                "in-game USB export complete — exit save export not required");
        } else {
            Sony_MarkSaveDirty();
            Sony_MarkExportFailed();
            Sony_SaveLog(
                "USB sync OK but fingerprint store failed — exit will retry");
        }
        M_StartMessage(
            "GAME SAVED TO USB",
            NULL, false);
    } else {
        Sony_MarkSaveDirty();
        Sony_MarkExportFailed();
        M_StartMessage(
            "SAVED IN RAM\nUSB WRITE FAILED",
            NULL, false);
    }
}