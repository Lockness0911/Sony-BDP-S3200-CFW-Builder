/*
 * dfb_shutdown_diag — DirectFB shutdown diagnostic
 * Developer: Lockness01
 * Not part of Homebrew/DOOM; USB or manual deploy only.
 */

#include <directfb.h>
#include <dirent.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include "hb_release_identity.h"

typedef enum {
    MODE_UNKNOWN = 0,
    MODE_BASELINE,
    MODE_HB054,
    MODE_WAIT_IDLE,
    MODE_FLIP_SYNC,
    MODE_NORMAL_FIRST,
    MODE_DFBARGS_PROBE,
    MODE_INIT_NO_SURFACE,
    MODE_INIT_NORMAL_ONLY,
    MODE_OFFSCREEN_SURFACE,
    MODE_INIT_CYCLE_3
} DiagMode;

typedef struct {
    DiagMode mode;
    const char *mode_name;
    int flip_flags;
    int use_dfbargs_debug;
} ModeConfig;

static const char *g_mode_name = "unknown";

static ModeConfig
parse_mode(int argc, char **argv)
{
    ModeConfig cfg = { MODE_UNKNOWN, "unknown", 0, 0 };

    if (argc < 2 || !argv[1]) {
        return cfg;
    }

    if (!strcmp(argv[1], "baseline")) {
        cfg.mode = MODE_BASELINE;
        cfg.mode_name = "baseline";
    } else if (!strcmp(argv[1], "hb054")) {
        cfg.mode = MODE_HB054;
        cfg.mode_name = "hb054";
    } else if (!strcmp(argv[1], "wait_idle")) {
        cfg.mode = MODE_WAIT_IDLE;
        cfg.mode_name = "wait_idle";
    } else if (!strcmp(argv[1], "flip_sync")) {
        cfg.mode = MODE_FLIP_SYNC;
        cfg.mode_name = "flip_sync";
        cfg.flip_flags = DSFLIP_WAITFORSYNC;
    } else if (!strcmp(argv[1], "normal_first")) {
        cfg.mode = MODE_NORMAL_FIRST;
        cfg.mode_name = "normal_first";
    } else if (!strcmp(argv[1], "dfbargs_probe")) {
        cfg.mode = MODE_DFBARGS_PROBE;
        cfg.mode_name = "dfbargs_probe";
        cfg.use_dfbargs_debug = 1;
    } else if (!strcmp(argv[1], "init_no_surface")) {
        cfg.mode = MODE_INIT_NO_SURFACE;
        cfg.mode_name = "init_no_surface";
    } else if (!strcmp(argv[1], "init_normal_only")) {
        cfg.mode = MODE_INIT_NORMAL_ONLY;
        cfg.mode_name = "init_normal_only";
    } else if (!strcmp(argv[1], "offscreen_surface")) {
        cfg.mode = MODE_OFFSCREEN_SURFACE;
        cfg.mode_name = "offscreen_surface";
    } else if (!strcmp(argv[1], "init_cycle_3")) {
        cfg.mode = MODE_INIT_CYCLE_3;
        cfg.mode_name = "init_cycle_3";
    }

    return cfg;
}

static void
log_banner(const ModeConfig *cfg)
{
    const char *dfbargs = getenv("DFBARGS");

    printf("================================\n");
    printf("dfb_shutdown_diag\n");
    printf("Developer: Lockness01\n");
    printf("Firmware target: %s\n",
           HB_LoadReleaseIdentity() == 0 ? HB_ReleaseFirmware() : "unavailable");
    printf("MODE: %s\n", cfg->mode_name);
    printf("PID: %d\n", (int)getpid());
    if (dfbargs && dfbargs[0])
        printf("DFBARGS: %s\n", dfbargs);
    else
        printf("DFBARGS: (unset)\n");
    printf("================================\n");
    fflush(stdout);
}

static int
count_open_fds(void)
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

static void
log_resources(const char *phase)
{
    FILE *fp;
    char line[128];
    int fds;

    printf("DIAG: resource snapshot (%s)\n", phase);
    fflush(stdout);

    fp = fopen("/proc/self/status", "r");
    if (fp) {
        while (fgets(line, sizeof(line), fp)) {
            if (!strncmp(line, "VmRSS:", 6) ||
                !strncmp(line, "VmHWM:", 6)) {
                fputs(line, stdout);
            } else if (!strncmp(line, "FDSize:", 7)) {
                printf("DIAG: descriptor table capacity (FDSize):%s",
                       line + 7);
            }
        }
        fclose(fp);
    }

    fds = count_open_fds();
    if (fds >= 0)
        printf("DIAG: open file descriptors (/proc/self/fd): %d\n", fds);

    fflush(stdout);
}

static void
log_refs(const char *phase,
         IDirectFB *dfb,
         IDirectFBSurface *surface)
{
    printf("DIAG: app-owned refs (%s)\n", phase);
    printf("DIAG:   IDirectFB *dfb = %p\n", (void *)dfb);
    printf("DIAG:   IDirectFBSurface *surface = %p\n", (void *)surface);
    fflush(stdout);
}

static int
log_api_dfb(const char *label, DFBResult result)
{
    printf("DIAG: API %s -> %d\n", label, (int)result);
    fflush(stdout);
    return result == DFB_OK;
}

static int
log_api_dr(const char *label, DirectResult result)
{
    printf("DIAG: API %s -> %d\n", label, (int)result);
    fflush(stdout);
    return result == DR_OK;
}

static int
run_init_only(IDirectFB **dfb)
{
    DFBResult r;

    log_resources("before DirectFBInit");
    log_refs("before DirectFBInit", NULL, NULL);

    r = DirectFBInit(NULL, NULL);
    if (!log_api_dfb("DirectFBInit", r))
        return 0;

    r = DirectFBCreate(dfb);
    if (!log_api_dfb("DirectFBCreate", r))
        return 0;
    log_refs("after DirectFBCreate", *dfb, NULL);
    log_resources("after DirectFBCreate (no surface)");
    return 1;
}

static int
run_normal_only(IDirectFB **dfb)
{
    DFBResult r;

    if (!run_init_only(dfb))
        return 0;

    r = (*dfb)->SetCooperativeLevel(*dfb, DFSCL_NORMAL);
    if (!log_api_dfb("SetCooperativeLevel(DFSCL_NORMAL)", r))
        return 0;
    log_resources("after DFSCL_NORMAL (no surface)");
    return 1;
}

static int
run_offscreen_setup(IDirectFB **dfb,
                    IDirectFBSurface **surface,
                    int *width,
                    int *height)
{
    DFBSurfaceDescription desc = {0};
    DFBResult r;

    if (!run_init_only(dfb))
        return 0;

    r = (*dfb)->SetCooperativeLevel(*dfb, DFSCL_FULLSCREEN);
    if (!log_api_dfb("SetCooperativeLevel(DFSCL_FULLSCREEN)", r))
        return 0;

    desc.flags = (DSDESC_WIDTH | DSDESC_HEIGHT | DSDESC_PIXELFORMAT);
    desc.caps = 0;
    desc.width = 64;
    desc.height = 64;
    desc.pixelformat = DSPF_RGB32;

    r = (*dfb)->CreateSurface(*dfb, &desc, surface);
    if (!log_api_dfb("CreateSurface(offscreen 64x64 RGB32)", r))
        return 0;
    log_refs("after offscreen CreateSurface", *dfb, *surface);

    r = (*surface)->GetSize(*surface, width, height);
    log_api_dfb("GetSize", r);
    printf("DIAG: offscreen dimensions %d x %d\n", *width, *height);
    fflush(stdout);
    log_resources("after offscreen surface active");
    return 1;
}

static int
run_graphics_setup(IDirectFB **dfb,
                   IDirectFBSurface **surface,
                   int *width,
                   int *height,
                   int flip_flags)
{
    DFBSurfaceDescription desc = {0};
    DFBResult r;

    log_resources("before DirectFBInit");
    log_refs("before DirectFBInit", NULL, NULL);

    r = DirectFBInit(NULL, NULL);
    if (!log_api_dfb("DirectFBInit", r))
        return 0;

    r = DirectFBCreate(dfb);
    if (!log_api_dfb("DirectFBCreate", r))
        return 0;
    log_refs("after DirectFBCreate", *dfb, NULL);

    r = (*dfb)->SetCooperativeLevel(*dfb, DFSCL_FULLSCREEN);
    if (!log_api_dfb("SetCooperativeLevel(DFSCL_FULLSCREEN)", r))
        return 0;

    desc.flags = DSDESC_CAPS;
    desc.caps = DSCAPS_PRIMARY;

    r = (*dfb)->CreateSurface(*dfb, &desc, surface);
    if (!log_api_dfb("CreateSurface(DSCAPS_PRIMARY)", r))
        return 0;
    log_refs("after CreateSurface", *dfb, *surface);

    r = (*surface)->GetSize(*surface, width, height);
    if (!log_api_dfb("GetSize", r))
        return 0;

    printf("DIAG: surface dimensions %d x %d\n", *width, *height);
    fflush(stdout);

    r = (*surface)->Clear(*surface, 0, 0, 0, 255);
    if (!log_api_dfb("Clear", r))
        return 0;

    r = (*surface)->SetColor(*surface, 0, 255, 0, 255);
    if (!log_api_dfb("SetColor", r))
        return 0;

    r = (*surface)->FillRectangle(*surface,
        *width / 10, *height / 10,
        *width / 3, *height / 3);
    if (!log_api_dfb("FillRectangle", r))
        return 0;

    printf("DIAG: Flip flags 0x%08x\n", flip_flags);
    fflush(stdout);

    r = (*surface)->Flip(*surface, NULL, flip_flags);
    if (!log_api_dfb("Flip", r))
        return 0;

    log_resources("after Flip (pre-teardown)");
    return 1;
}

static void
teardown_baseline(IDirectFB *dfb, IDirectFBSurface *surface)
{
    DirectResult dr;

    printf("DIAG: teardown sequence: baseline (surface -> dfb)\n");
    fflush(stdout);

    log_refs("teardown start", dfb, surface);
    log_resources("teardown start");

    if (surface) {
        dr = surface->Release(surface);
        log_api_dr("primary surface Release", dr);
        surface = NULL;
        log_refs("after surface Release", dfb, NULL);
    }

    if (dfb) {
        dr = dfb->Release(dfb);
        log_api_dr("IDirectFB Release", dr);
        log_refs("after IDirectFB Release", NULL, NULL);
    }

    log_resources("teardown complete");
}

static void
teardown_hb054(IDirectFB *dfb, IDirectFBSurface *surface)
{
    DFBResult r;
    DirectResult dr;

    printf("DIAG: teardown sequence: hb054 (surface -> NORMAL -> dfb)\n");
    fflush(stdout);

    log_refs("teardown start", dfb, surface);
    log_resources("teardown start");

    if (surface) {
        dr = surface->Release(surface);
        log_api_dr("primary surface Release", dr);
        surface = NULL;
        log_refs("after surface Release", dfb, NULL);
    }

    if (dfb) {
        r = dfb->SetCooperativeLevel(dfb, DFSCL_NORMAL);
        log_api_dfb("SetCooperativeLevel(DFSCL_NORMAL)", r);

        dr = dfb->Release(dfb);
        log_api_dr("IDirectFB Release", dr);
        log_refs("after IDirectFB Release", NULL, NULL);
    }

    log_resources("teardown complete");
}

static void
teardown_wait_idle(IDirectFB *dfb, IDirectFBSurface *surface)
{
    DFBResult r;

    printf("DIAG: teardown sequence: wait_idle (WaitIdle, WaitForSync, hb054)\n");
    fflush(stdout);

    if (dfb) {
        r = dfb->WaitIdle(dfb);
        log_api_dfb("WaitIdle", r);
        r = dfb->WaitForSync(dfb);
        log_api_dfb("WaitForSync", r);
    }

    teardown_hb054(dfb, surface);
}

static void
teardown_normal_first(IDirectFB *dfb, IDirectFBSurface *surface)
{
    DFBResult r;
    DirectResult dr;

    printf("DIAG: teardown sequence: normal_first (NORMAL -> WaitIdle -> surface -> dfb)\n");
    fflush(stdout);

    log_refs("teardown start", dfb, surface);
    log_resources("teardown start");

    if (dfb) {
        r = dfb->SetCooperativeLevel(dfb, DFSCL_NORMAL);
        log_api_dfb("SetCooperativeLevel(DFSCL_NORMAL)", r);

        r = dfb->WaitIdle(dfb);
        log_api_dfb("WaitIdle", r);
        r = dfb->WaitForSync(dfb);
        log_api_dfb("WaitForSync", r);
    }

    if (surface) {
        dr = surface->Release(surface);
        log_api_dr("primary surface Release", dr);
        surface = NULL;
        log_refs("after surface Release", dfb, NULL);
    }

    if (dfb) {
        dr = dfb->Release(dfb);
        log_api_dr("IDirectFB Release", dr);
        log_refs("after IDirectFB Release", NULL, NULL);
    }

    log_resources("teardown complete");
}

static void
run_teardown(DiagMode mode, IDirectFB *dfb, IDirectFBSurface *surface)
{
    switch (mode) {
    case MODE_FLIP_SYNC:
    case MODE_HB054:
        teardown_hb054(dfb, surface);
        break;
    case MODE_WAIT_IDLE:
        teardown_wait_idle(dfb, surface);
        break;
    case MODE_NORMAL_FIRST:
        teardown_normal_first(dfb, surface);
        break;
    default:
        teardown_baseline(dfb, surface);
        break;
    }
}

static void
print_usage(const char *prog)
{
    printf("Usage: %s <mode>\n", prog);
    printf("Modes (one independent lifecycle per invocation):\n");
    printf("  baseline       — surface Release, IDirectFB Release (Hello order)\n");
    printf("  hb054          — surface, DFSCL_NORMAL, IDirectFB Release\n");
    printf("  wait_idle      — WaitIdle + WaitForSync, then hb054\n");
    printf("  flip_sync      — Flip uses DSFLIP_WAITFORSYNC, teardown hb054\n");
    printf("  normal_first   — NORMAL, WaitIdle/Sync, surface, dfb\n");
    printf("  dfbargs_probe  — DFBARGS=debug=Fusion/Object, baseline teardown\n");
    printf("Probe modes (supplemental):\n");
    printf("  init_no_surface    — Create/Release IDirectFB only\n");
    printf("  init_normal_only   — DFSCL_NORMAL, no surface\n");
    printf("  offscreen_surface  — 64x64 offscreen, not primary\n");
    printf("  init_cycle_3       — three init/teardown cycles with metrics\n");
    fflush(stdout);
}

static int
run_init_cycle_3(void)
{
    int cycle;

    for (cycle = 1; cycle <= 3; cycle++) {
        IDirectFB *dfb = NULL;
        IDirectFBSurface *surface = NULL;
        int width = 0;
        int height = 0;

        printf("DIAG: init_cycle %d / 3\n", cycle);
        fflush(stdout);

        if (!run_graphics_setup(&dfb, &surface, &width, &height, 0)) {
            printf("DIAG: init_cycle %d setup failed\n", cycle);
            fflush(stdout);
            return 0;
        }
        teardown_baseline(dfb, surface);
        dfb = NULL;
        surface = NULL;
        log_resources("after cycle teardown");
    }
    return 1;
}

int
main(int argc, char **argv)
{
    ModeConfig cfg;
    IDirectFB *dfb = NULL;
    IDirectFBSurface *surface = NULL;
    int width = 0;
    int height = 0;
    int ok = 0;
    int exit_code = 1;

    cfg = parse_mode(argc, argv);
    g_mode_name = cfg.mode_name;

    if (cfg.mode == MODE_UNKNOWN) {
        print_usage(argv[0] ? argv[0] : "dfb_shutdown_diag");
        return 2;
    }

    if (cfg.use_dfbargs_debug) {
        if (setenv("DFBARGS", "debug=Fusion/Object", 1) != 0) {
            printf("DIAG: setenv(DFBARGS) failed\n");
            fflush(stdout);
            return 3;
        }
        printf("DIAG: dfbargs_probe enabled DFBARGS=debug=Fusion/Object\n");
        fflush(stdout);
    }

    log_banner(&cfg);

    if (cfg.mode == MODE_INIT_NO_SURFACE) {
        if (!run_init_only(&dfb))
            goto done;
        printf("DIAG: init_no_surface — IDirectFB Release only\n");
        fflush(stdout);
        if (dfb) {
            DirectResult dr = dfb->Release(dfb);
            log_api_dr("IDirectFB Release", dr);
            dfb = NULL;
        }
        log_resources("teardown complete");
        ok = 1;
        exit_code = 0;
        goto done;
    }

    if (cfg.mode == MODE_INIT_NORMAL_ONLY) {
        if (!run_normal_only(&dfb))
            goto done;
        printf("DIAG: init_normal_only — IDirectFB Release only\n");
        fflush(stdout);
        if (dfb) {
            DirectResult dr = dfb->Release(dfb);
            log_api_dr("IDirectFB Release", dr);
            dfb = NULL;
        }
        log_resources("teardown complete");
        ok = 1;
        exit_code = 0;
        goto done;
    }

    if (cfg.mode == MODE_OFFSCREEN_SURFACE) {
        if (!run_offscreen_setup(&dfb, &surface, &width, &height))
            goto done;
        teardown_baseline(dfb, surface);
        dfb = NULL;
        surface = NULL;
        ok = 1;
        exit_code = 0;
        goto done;
    }

    if (cfg.mode == MODE_INIT_CYCLE_3) {
        if (!run_init_cycle_3())
            goto done;
        ok = 1;
        exit_code = 0;
        goto done;
    }

    if (!run_graphics_setup(&dfb, &surface, &width, &height, cfg.flip_flags))
        goto done;

    printf("DIAG: graphics setup complete — entering teardown\n");
    fflush(stdout);

    if (cfg.mode == MODE_BASELINE || cfg.mode == MODE_DFBARGS_PROBE)
        teardown_baseline(dfb, surface);
    else
        run_teardown(cfg.mode, dfb, surface);

    dfb = NULL;
    surface = NULL;
    ok = 1;
    exit_code = 0;

done:
    printf("DIAG: MODE=%s exit_code=%d setup_ok=%d\n",
           g_mode_name, exit_code, ok);
    printf("DIAG: end — inspect stderr/stdout for Fusion pool warnings\n");
    fflush(stdout);

    return exit_code;
}