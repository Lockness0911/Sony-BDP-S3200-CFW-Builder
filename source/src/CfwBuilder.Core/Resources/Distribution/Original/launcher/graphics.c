#include "graphics.h"
#include "font.h"
#include <string.h>
#include <stdio.h>
#include <dirent.h>

static DFBResult HB_FillGlyphRow(
    IDirectFBSurface *surface,
    int x,
    int row_y,
    int scale,
    uint8_t row_bits)
{
    int col = 0;
    DFBResult result;

    while (col < 5) {
        while (col < 5 && !(row_bits & (1u << (4 - col))))
            col++;

        if (col >= 5)
            break;

        {
            int start_col = col;

            while (col < 5 && (row_bits & (1u << (4 - col))))
                col++;

            result = surface->FillRectangle(
                surface,
                x + start_col * scale,
                row_y,
                (col - start_col) * scale,
                scale
            );

            if (result != DFB_OK)
                return result;
        }
    }

    return DFB_OK;
}

DFBResult HB_DrawText(
    IDirectFBSurface *surface,
    int x,
    int y,
    int scale,
    const char *text)
{
    int row;
    DFBResult result;

    if (!surface || !text || scale <= 0)
        return DFB_INVARG;

    while (*text) {
        const uint8_t *glyph = HB_GetGlyph(*text);

        for (row = 0; row < 7; row++) {
            result = HB_FillGlyphRow(
                surface,
                x,
                y + row * scale,
                scale,
                glyph[row]);

            if (result != DFB_OK)
                return result;
        }

        x += 6 * scale;
        text++;
    }

    return DFB_OK;
}

#define HB_GRAPHICS_STEP(label, call) do { \
    printf("Homebrew graphics: before %s\n", (label)); \
    fflush(stdout); \
    result = (call); \
    printf("Homebrew graphics: after %s: %d\n", \
           (label), (int)result); \
    fflush(stdout); \
    if (result != DFB_OK) \
        goto fail; \
} while (0)

DFBResult HB_GraphicsInit(
    HBGraphics *g,
    int *argc,
    char ***argv)
{
    DFBSurfaceDescription desc = {0};
    DFBResult result;

    if (!g)
        return DFB_INVARG;

    memset(g, 0, sizeof(*g));

    HB_GRAPHICS_STEP("DirectFBInit",
        DirectFBInit(argc, argv));

    HB_GRAPHICS_STEP("DirectFBCreate",
        DirectFBCreate(&g->dfb));

    HB_GRAPHICS_STEP("SetCooperativeLevel DFSCL_FULLSCREEN",
        g->dfb->SetCooperativeLevel(
            g->dfb, DFSCL_FULLSCREEN));

    desc.flags = DSDESC_CAPS;
    desc.caps = DSCAPS_PRIMARY;

    HB_GRAPHICS_STEP("CreateSurface DSCAPS_PRIMARY",
        g->dfb->CreateSurface(
            g->dfb, &desc, &g->primary));

    HB_GRAPHICS_STEP("GetSize",
        g->primary->GetSize(
            g->primary, &g->width, &g->height));

    printf("Homebrew graphics: surface %dx%d\n",
           g->width, g->height);
    fflush(stdout);

    return DFB_OK;

fail:
    HB_GraphicsCleanup(g, NULL);
    return result;
}

#undef HB_GRAPHICS_STEP

static int HB_CountOpenFds(void)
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

static void HB_LogProcessResources(const char *when)
{
    FILE *fp;
    char line[128];
    int open_fds;

    printf("Homebrew: resource snapshot (%s)\n", when);
    fflush(stdout);

    fp = fopen("/proc/self/status", "r");

    if (!fp)
        return;

    while (fgets(line, sizeof(line), fp)) {
        if (strncmp(line, "VmRSS:", 6) == 0 ||
            strncmp(line, "VmHWM:", 6) == 0) {
            fputs(line, stdout);
        } else if (strncmp(line, "FDSize:", 7) == 0) {
            printf("Homebrew: descriptor table capacity (FDSize): %s",
                   line + 7);
        }
    }

    fclose(fp);

    open_fds = HB_CountOpenFds();

    if (open_fds >= 0)
        printf("Homebrew: open file descriptors (/proc/self/fd): %d\n",
               open_fds);

    fflush(stdout);
}

static void HB_ReleaseDiag(
    const char *resource,
    DirectResult code,
    int *cleanup_errors)
{
    printf("Homebrew graphics cleanup: %s release: %d\n",
           resource, (int)code);
    fflush(stdout);

    if (code != DR_OK && cleanup_errors)
        (*cleanup_errors)++;
}

DFBResult HB_GraphicsCleanup(HBGraphics *g, int *cleanup_errors)
{
    DFBResult result = DFB_OK;

    if (!g)
        return DFB_INVARG;

    HB_LogProcessResources("before DirectFB release");

    if (g->primary) {
        HB_ReleaseDiag(
            "primary surface",
            g->primary->Release(g->primary),
            cleanup_errors);

        g->primary = NULL;
    }

    if (g->dfb) {
        (void)g->dfb->SetCooperativeLevel(g->dfb, DFSCL_NORMAL);

        HB_ReleaseDiag(
            "DirectFB core",
            g->dfb->Release(g->dfb),
            cleanup_errors);

        g->dfb = NULL;
    }

    HB_LogProcessResources("after DirectFB release");

    g->width = 0;
    g->height = 0;

    if (cleanup_errors && *cleanup_errors > 0)
        result = DFB_FAILURE;

    return result;
}

#include "apps.h"
#include "hb_release_identity.h"

#define HB_TRY(call) do {             \
    DFBResult r = (call);             \
    if (r != DFB_OK) return r;        \
} while (0)

#ifndef HB_RENDER_TRACE
#define HB_RENDER_TRACE 0
#endif

#define HB_RENDER_STEP(label, call) do { \
    if (HB_RENDER_TRACE) { \
        printf("Homebrew render: %s\n", (label)); \
        fflush(stdout); \
    } \
    HB_TRY(call); \
    if (HB_RENDER_TRACE) { \
        printf("Homebrew render: %s OK\n", (label)); \
        fflush(stdout); \
    } \
} while (0)

/*
 * Hardware-validated path (V211 Hello_DirectFB) exercises FillRectangle
 * only. Selection outline uses 1-pixel FillRectangle edges instead of
 * DrawRectangle until outline drawing is confirmed on device.
 */
static DFBResult HB_DrawSelectionOutline(
    IDirectFBSurface *s,
    int x,
    int y,
    int w,
    int h)
{
    HB_TRY(s->FillRectangle(s, x, y, w, 1));
    HB_TRY(s->FillRectangle(s, x, y + h - 1, w, 1));
    HB_TRY(s->FillRectangle(s, x, y, 1, h));
    HB_TRY(s->FillRectangle(s, x + w - 1, y, 1, h));

    return DFB_OK;
}

DFBResult HB_DrawMenu(HBGraphics *g, int selected)
{
    IDirectFBSurface *s;
    int i, y;
    char cfw_label[24];
    char firmware_label[32];
    char version_label[16];

    if (!g || !g->primary)
        return DFB_INVARG;

    if (selected < 0 || selected >= HB_APP_COUNT)
        return DFB_INVARG;

    if (g->width < 1280 || g->height < 720)
        return DFB_UNSUPPORTED;

    snprintf(cfw_label, sizeof(cfw_label), "%s", HB_ReleaseCfwLabel());
    snprintf(firmware_label, sizeof(firmware_label), "%s", HB_ReleaseFirmware());
    snprintf(version_label, sizeof(version_label), "%s", HB_ReleaseVersion());

    s = g->primary;

    HB_RENDER_STEP("menu Clear",
        s->Clear(s, 16, 21, 31, 255));

    HB_RENDER_STEP("menu header accent",
        s->SetColor(s, 85, 159, 229, 255));

    HB_RENDER_STEP("menu header accent bar",
        s->FillRectangle(s, 60, 46, 10, 64));

    HB_RENDER_STEP("menu title color",
        s->SetColor(s, 255, 255, 255, 255));

    HB_RENDER_STEP("menu title text",
        HB_DrawText(s, 90, 46, 5, "HOMEBREW LAUNCHER"));

    HB_RENDER_STEP("menu subtitle color",
        s->SetColor(s, 158, 175, 197, 255));

    HB_RENDER_STEP("menu subtitle text",
        HB_DrawText(s, 92, 94, 2, "SONY BDP-S3200"));

    HB_RENDER_STEP("menu badge text",
        HB_DrawText(s, 1100, 52, 3, cfw_label));

    HB_RENDER_STEP("menu top rule color",
        s->SetColor(s, 52, 66, 86, 255));

    HB_RENDER_STEP("menu top rule",
        s->FillRectangle(s, 60, 132, 1160, 2));

    for (i = 0; i < HB_APP_COUNT; i++) {
        char step[48];

        y = 148 + i * 80;

        snprintf(step, sizeof(step), "menu row %d background", i);

        if (i == selected) {
            HB_RENDER_STEP(step,
                s->SetColor(s, 35, 71, 107, 255));
        } else {
            HB_RENDER_STEP(step,
                s->SetColor(s, 28, 38, 53, 255));
        }

        snprintf(step, sizeof(step), "menu row %d fill", i);
        HB_RENDER_STEP(step,
            s->FillRectangle(s, 60, y, 1160, 70));

        if (i == selected) {
            snprintf(step, sizeof(step),
                "menu row %d selection bar", i);
            HB_RENDER_STEP(step,
                s->SetColor(s, 118, 184, 255, 255));

            HB_RENDER_STEP(step,
                s->FillRectangle(s, 60, y, 8, 70));

            snprintf(step, sizeof(step),
                "menu row %d selection outline", i);
            HB_RENDER_STEP(step,
                HB_DrawSelectionOutline(
                    s, 60, y, 1160, 70));
        }

        snprintf(step, sizeof(step), "menu row %d name color", i);
        HB_RENDER_STEP(step,
            s->SetColor(s, 255, 255, 255, 255));

        snprintf(step, sizeof(step), "menu row %d name", i);
        HB_RENDER_STEP(step,
            HB_DrawText(s, 94, y + 10, 3, hb_apps[i].name));

        snprintf(step, sizeof(step),
            "menu row %d description color", i);
        HB_RENDER_STEP(step,
            s->SetColor(s, 170, 187, 208, 255));

        snprintf(step, sizeof(step), "menu row %d description", i);
        HB_RENDER_STEP(step,
            HB_DrawText(
                s, 94, y + 40, 2,
                hb_apps[i].description));
    }

    HB_RENDER_STEP("menu bottom rule color",
        s->SetColor(s, 52, 66, 86, 255));

    HB_RENDER_STEP("menu bottom rule",
        s->FillRectangle(s, 60, 640, 1160, 2));

    HB_RENDER_STEP("menu footer hint color",
        s->SetColor(s, 170, 187, 208, 255));

    HB_RENDER_STEP("menu footer navigate",
        HB_DrawText(
            s, 60, 658, 2,
            "UP DOWN: NAVIGATE - OK: SELECT"));

    HB_RENDER_STEP("menu footer developer",
        HB_DrawText(s, 1100, 658, 2, HB_DEVELOPER));

    HB_RENDER_STEP("menu footer firmware",
        HB_DrawText(s, 60, 688, 2, firmware_label));

    HB_RENDER_STEP("menu footer version",
        HB_DrawText(s, 1140, 688, 2, version_label));

    HB_RENDER_STEP("menu Flip",
        s->Flip(s, NULL, DSFLIP_NONE));

    return DFB_OK;
}

#undef HB_TRY
#undef HB_RENDER_STEP