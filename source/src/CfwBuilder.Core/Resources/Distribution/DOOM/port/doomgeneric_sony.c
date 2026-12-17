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

#ifndef DG_INPUT_TRACE
#define DG_INPUT_TRACE 0
#endif

#ifndef DG_TEST_LIMIT_MS
#define DG_TEST_LIMIT_MS 0U
#endif

#include <directfb.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <unistd.h>
#include <time.h>
#include <signal.h>
#include <dirent.h>

#include "doomgeneric.h"
#include "doomkeys.h"
#include "i_system.h"
#include "m_controls.h"
#include "sony_doom_port.h"
#include "hb_release_identity.h"

static IDirectFB *dfb;
static IDirectFBSurface *primary;
static IDirectFBSurface *frame;
static IDirectFBEventBuffer *events;
static DFBRectangle viewport;
static int primary_front_only = 0;
static int dfb_cleanup_done = 0;

#define SESSION_HEALTH_FILE "/dev/shm/sony_session.health"

static volatile sig_atomic_t stop_requested;
static uint32_t test_start;
static int test_timer_active = 0;
static unsigned int test_limit_ms = DG_TEST_LIMIT_MS;

static void DG_NotifyHealth(void)
{
    static time_t last_write;
    time_t now;
    FILE *fp;

    now = time(NULL);

    if (last_write != 0 && now <= last_write)
        return;

    last_write = now;

    fp = fopen(SESSION_HEALTH_FILE, "w");

    if (!fp)
        return;

    fprintf(fp, "%ld\n", (long)now);
    fclose(fp);
}

static void DG_Cleanup(void);
static void DG_EngineCleanup(void);
static void DG_LogProcessResources(const char *when);
static int cleanup_failed = 0;

static int DG_CountOpenFds(void)
{
    DIR *dir;
    struct dirent *ent;
    int count = 0;

    dir = opendir("/proc/self/fd");

    if (!dir)
        return -1;

    while ((ent = readdir(dir)) != NULL) {
        if (ent->d_name[0] == '.')
            continue;
        count++;
    }

    closedir(dir);
    return count;
}

static void DG_LogProcessResources(const char *when)
{
    FILE *fp;
    char line[128];
    int open_fds;

    printf("DOOM: resource snapshot (%s)\n", when);
    fflush(stdout);

    fp = fopen("/proc/self/status", "r");

    if (!fp)
        return;

    while (fgets(line, sizeof(line), fp)) {
        if (strncmp(line, "VmRSS:", 6) == 0 ||
            strncmp(line, "VmHWM:", 6) == 0) {
            fputs(line, stdout);
        } else if (strncmp(line, "FDSize:", 7) == 0) {
            printf("DOOM: descriptor table capacity (FDSize): %s",
                   line + 7);
        }
    }

    fclose(fp);

    open_fds = DG_CountOpenFds();

    if (open_fds >= 0)
        printf("DOOM: open file descriptors (/proc/self/fd): %d\n",
               open_fds);

    fflush(stdout);
}

static void DG_RequestStop(int sig)
{
    (void)sig;
    stop_requested = 1;
}

static void DG_CheckStop(void)
{
    if (stop_requested) {
        printf("DOOM: Stop requested — orderly engine quit\n");
        fflush(stdout);
        I_Quit();
    }

    if (test_timer_active && test_limit_ms &&
        (uint32_t)(DG_GetTicksMs() - test_start)
            >= test_limit_ms) {
        printf("DOOM: Hardware test duration reached — orderly quit\n");
        fflush(stdout);
        I_Quit();
    }
}


static void DG_Cleanup(void)
{
    if (dfb_cleanup_done)
        return;

    if (!events && !frame && !primary && !dfb) {
        printf("DOOM: DirectFB cleanup skipped (nothing allocated)\n");
        fflush(stdout);
        dfb_cleanup_done = 1;
        return;
    }

    DG_LogProcessResources("before DirectFB release");

    printf("DOOM: Releasing DirectFB resources\n");
    fflush(stdout);

    if (events) {
        if (events->Release(events) != DR_OK) {
            cleanup_failed = 1;
            fprintf(stderr,
                    "DOOM: Failed to release events\n");
        }
        events = NULL;
    }

    if (frame) {
        if (frame->Release(frame) != DR_OK) {
            cleanup_failed = 1;
            fprintf(stderr,
                    "DOOM: Failed to release frame\n");
        }
        frame = NULL;
    }

    if (primary) {
        if (primary->Release(primary) != DR_OK) {
            cleanup_failed = 1;
            fprintf(stderr,
                    "DOOM: Failed to release primary\n");
        }
        primary = NULL;
    }

    if (dfb) {
        (void)dfb->SetCooperativeLevel(dfb, DFSCL_NORMAL);
        if (dfb->Release(dfb) != DR_OK) {
            cleanup_failed = 1;
            fprintf(stderr,
                    "DOOM: Failed to release dfb\n");
        }
        dfb = NULL;
    }

    /*
     * DirectFB 1.2.7 (player) has no DirectFBShutdown() export; full core
     * teardown follows IDirectFB::Release. Session log capture uses stdout.
     */
    dfb_cleanup_done = 1;

    if (cleanup_failed)
        printf("DOOM: DirectFB cleanup reported errors\n");
    else
        printf("DOOM: DirectFB cleanup complete\n");
    fflush(stdout);

    DG_LogProcessResources("after DirectFB release");
}


static void DG_EngineCleanup(void)
{
    /* I_Quit() and libc atexit; do not exit() from handlers */
    printf("DOOM: engine cleanup hook running\n");
    fflush(stdout);
    DG_Cleanup();
}

static void check(DFBResult result)
{
    if (result != DFB_OK) {
        DirectFBError("DOOM DirectFB", result);
        DG_Cleanup();
        exit(1);
    }
}

void DG_Init(void)
{
    DFBSurfaceDescription desc = {0};
    int width, height;
    DFBSurfaceCapabilities caps = 0;

    check(DirectFBInit(NULL, NULL));
    check(DirectFBCreate(&dfb));

    check(dfb->SetCooperativeLevel(
        dfb, DFSCL_FULLSCREEN));

    desc.flags = DSDESC_CAPS;
    desc.caps = DSCAPS_PRIMARY;

    check(dfb->CreateSurface(
        dfb, &desc, &primary));

    check(primary->GetSize(primary, &width, &height));

    if (primary->GetCapabilities(primary, &caps) == DFB_OK) {
        primary_front_only = !(caps & DSCAPS_FLIPPING);
        printf("DOOM: Primary capabilities: 0x%08x\n",
               (unsigned int)caps);
        printf("DOOM: Double buffered: %s\n",
               (caps & DSCAPS_DOUBLE) ? "YES" : "NO");
        printf("DOOM: Triple buffered: %s\n",
               (caps & DSCAPS_TRIPLE) ? "YES" : "NO");
    } else {
        printf("DOOM: Unable to query surface capabilities\n");
    }

    fflush(stdout);

    if (width * 3 >= height * 4) {
        viewport.h = height;
        viewport.w = height * 4 / 3;
    } else {
        viewport.w = width;
        viewport.h = width * 3 / 4;
    }

    viewport.x = (width - viewport.w) / 2;
    viewport.y = (height - viewport.h) / 2;

    printf("DOOM: Display %dx%d\n", width, height);
    printf("DOOM: Viewport %dx%d at %d,%d\n",
           viewport.w, viewport.h,
           viewport.x, viewport.y);
    fflush(stdout);


    desc.flags = DSDESC_WIDTH |
                 DSDESC_HEIGHT |
                 DSDESC_PIXELFORMAT;

    desc.width = DOOMGENERIC_RESX;
    desc.height = DOOMGENERIC_RESY;
    desc.pixelformat = DSPF_RGB32;

    check(dfb->CreateSurface(
        dfb, &desc, &frame));

    check(primary->Clear(primary, 0, 0, 0, 255));

    printf("DOOM: Front-only rendering: %s\n",
           primary_front_only ? "YES" : "NO");
    fflush(stdout);

    check(dfb->CreateInputEventBuffer(
        dfb, DICAPS_KEYS, DFB_FALSE, &events));

    I_AtExit(DG_EngineCleanup, true);

    printf("DOOM: cleanup registered (engine I_AtExit)\n");
    fflush(stdout);
}

void DG_DrawFrame(void)
{
    void *pixels;
    int pitch;
    int y;

    DG_CheckStop();

    if (frame->Lock(frame, DSLF_WRITE,
                    &pixels, &pitch) != DFB_OK)
        return;

    for (y = 0; y < DOOMGENERIC_RESY; y++) {
        __builtin_memcpy(
            (char *)pixels + y * pitch,
            DG_ScreenBuffer + y * DOOMGENERIC_RESX,
            DOOMGENERIC_RESX * sizeof(pixel_t));
    }

    check(frame->Unlock(frame));

    if (!primary_front_only)
        check(primary->Clear(primary, 0, 0, 0, 255));

    check(primary->StretchBlit(
        primary, frame, NULL, &viewport));

    check(primary->Flip(primary, NULL, 0));
}

void DG_SleepMs(uint32_t ms)
{
    usleep(ms * 1000);
}

uint32_t DG_GetTicksMs(void)
{
    struct timespec ts;

    clock_gettime(CLOCK_MONOTONIC, &ts);

    return (uint32_t)(
        ts.tv_sec * 1000ULL +
        ts.tv_nsec / 1000000ULL);
}

int DG_GetKey(int *pressed, unsigned char *key)
{
    DFBInputEvent event;

    while (events->GetEvent(
        events, DFB_EVENT(&event)) == DFB_OK) {

        if (event.type != DIET_KEYPRESS &&
            event.type != DIET_KEYRELEASE)
            continue;

        *pressed = event.type == DIET_KEYPRESS;

#if DG_INPUT_TRACE
        printf("DOOM INPUT: type=%d symbol=0x%08x id=0x%08x\n",
               (int)event.type,
               (unsigned int)event.key_symbol,
               (unsigned int)event.key_id);
        fflush(stdout);
#endif


        if (event.key_symbol == DIKS_EXIT ||
            event.key_symbol == DIKS_STOP) {

            if (*pressed) {
                printf("DOOM: Remote exit requested — orderly quit\n");
                fflush(stdout);
                I_Quit();
            }

            continue;
        }

        switch (event.key_symbol) {
        case DIKS_CURSOR_UP:
            *key = KEY_UPARROW; break;
        case DIKS_CURSOR_DOWN:
            *key = KEY_DOWNARROW; break;
        case DIKS_CURSOR_LEFT:
            *key = KEY_LEFTARROW; break;
        case DIKS_CURSOR_RIGHT:
            *key = KEY_RIGHTARROW; break;
        case DIKS_ESCAPE:
            *key = KEY_ESCAPE; break;
        case DIKS_ENTER:
        case DIKS_SELECT:
        case DIKS_OK:
            *key = KEY_ENTER; break;

        case DIKS_BACK:
        case DIKS_MENU:
            *key = KEY_ESCAPE; break;

        case DIKS_RED:
            *key = KEY_FIRE; break;

        case DIKS_GREEN:
            *key = KEY_USE; break;

        case DIKS_YELLOW:
            *key = KEY_RSHIFT; break;

        case DIKS_REWIND:
            *key = KEY_STRAFE_L; break;

        case DIKS_FASTFORWARD:
            *key = KEY_STRAFE_R; break;

        case DIKS_PREVIOUS:
            *key = '['; break;

        case DIKS_NEXT:
            *key = ']'; break;

        case DIKS_PLAYPAUSE:
        case DIKS_PAUSE:
            *key = KEY_PAUSE; break;

        case DIKS_INFO:
            *key = KEY_TAB; break;
        case DIKS_CONTROL:
            *key = KEY_FIRE; break;
        case DIKS_SHIFT:
            *key = KEY_RSHIFT; break;
        case DIKS_SPACE:
            *key = KEY_USE; break;
        default:
            if (event.key_symbol >= 32 &&
                event.key_symbol <= 126)
                *key = event.key_symbol;
            else
                continue;
        }

        return 1;
    }

    return 0;
}

void DG_SetWindowTitle(const char *title)
{
    printf("%s\n", title);
}

int main(int argc, char **argv)
{
    if (HB_LoadReleaseIdentity() != 0)
        printf("DOOM: release identity unavailable\n");

    printf("Sony BDP-S3200 Native DOOM\n");
    printf("Developer: Lockness01\n");
    printf("Homebrew %s  Firmware %s  Build %s\n",
           HB_ReleaseVersion(), HB_ReleaseFirmware(), HB_ReleaseBuild());
    fflush(stdout);

    if (signal(SIGTERM, DG_RequestStop) == SIG_ERR ||
        signal(SIGINT, DG_RequestStop) == SIG_ERR)
        return 1;



    test_limit_ms = DG_TEST_LIMIT_MS;

    if (!test_limit_ms) {
        const char *env_limit = getenv("SONY_DOOM_HWTEST_SEC");

        if (env_limit && *env_limit) {
            unsigned long sec = strtoul(env_limit, NULL, 10);

            if (sec > 0 && sec < 86400UL)
                test_limit_ms = (unsigned int)(sec * 1000UL);
        }
    }

    if (test_limit_ms)
        printf("DOOM: Hardware test limit: %u seconds\n",
               test_limit_ms / 1000U);
    else
        printf("DOOM: No hardware test time limit (production mode)\n");
    fflush(stdout);

    Sony_MenuKeysInit();

    doomgeneric_Create(argc, argv);

    test_start = DG_GetTicksMs();
    test_timer_active = test_limit_ms ? 1 : 0;

    key_prevweapon = '[';
    key_nextweapon = ']';

    printf("DOOM: Weapon cycling configured\n");
    fflush(stdout);

    while (1) {
        DG_CheckStop();
        DG_NotifyHealth();
        doomgeneric_Tick();
    }

    return 0;
}
