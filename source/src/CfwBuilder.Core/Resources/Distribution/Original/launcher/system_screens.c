#include "system_screens.h"
#include "apps.h"
#include "storage.h"
#include "hb_release_identity.h"

#include <stdio.h>
#include <errno.h>

#define HB_TRY(call) do {          \
    DFBResult r = (call);          \
    if (r != DFB_OK) return r;     \
} while (0)

static DFBResult HB_DrawScreenBase(
    HBGraphics *g,
    const char *heading,
    const char *footer)
{
    IDirectFBSurface *s;

    if (!g || !g->primary)
        return DFB_INVARG;

    if (g->width < 1280 || g->height < 720)
        return DFB_UNSUPPORTED;

    s = g->primary;

    HB_TRY(s->Clear(s, 16, 21, 31, 255));

    HB_TRY(s->SetColor(s, 85, 159, 229, 255));
    HB_TRY(s->FillRectangle(s, 60, 46, 10, 64));

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));
    HB_TRY(HB_DrawText(s, 90, 46, 5, heading));

    HB_TRY(s->SetColor(s, 158, 175, 197, 255));
    HB_TRY(HB_DrawText(
        s, 92, 98, 2, "SONY BDP-S3200"));

    HB_TRY(s->SetColor(s, 52, 66, 86, 255));
    HB_TRY(s->FillRectangle(s, 60, 132, 1160, 2));
    HB_TRY(s->FillRectangle(s, 60, 640, 1160, 2));

    HB_TRY(s->SetColor(s, 170, 187, 208, 255));
    HB_TRY(HB_DrawText(s, 60, 670, 2, footer));

    return DFB_OK;
}

static DFBResult HB_DrawMenuLine(
    IDirectFBSurface *s,
    int y,
    int selected,
    const char *label,
    const char *hint)
{
    if (selected) {
        HB_TRY(s->SetColor(s, 37, 77, 120, 255));
        HB_TRY(s->FillRectangle(s, 80, y - 8, 1080, 52));
        HB_TRY(s->SetColor(s, 255, 255, 255, 255));
        HB_TRY(HB_DrawText(s, 100, y, 3, label));
        HB_TRY(s->SetColor(s, 200, 218, 238, 255));
        HB_TRY(HB_DrawText(s, 100, y + 36, 2, hint));
    } else {
        HB_TRY(s->SetColor(s, 255, 255, 255, 255));
        HB_TRY(HB_DrawText(s, 100, y, 3, label));
        HB_TRY(s->SetColor(s, 140, 158, 178, 255));
        HB_TRY(HB_DrawText(s, 100, y + 36, 2, hint));
    }
    return DFB_OK;
}

DFBResult HB_DrawSettings(HBGraphics *g)
{
    IDirectFBSurface *s;
    char display[64];
    char software[48];
    char homebrew[48];
    char cfw[32];

    HB_TRY(HB_DrawScreenBase(
        g, "SETTINGS", "RETURN: MAIN MENU"));

    s = g->primary;

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));

    HB_TRY(HB_DrawText(
        s, 90, 166, 3, "SYSTEM INFORMATION"));

    HB_TRY(HB_DrawText(
        s, 90, 224, 2, "MODEL: SONY BDP-S3200"));

    snprintf(software, sizeof(software), "SOFTWARE: %s", HB_ReleaseFirmware());
    snprintf(homebrew, sizeof(homebrew), "HOMEBREW: %s %s", HB_ReleaseVersion(), HB_ReleaseBuild());
    snprintf(cfw, sizeof(cfw), "CFW: %s", HB_ReleaseCfwLabel());

    HB_TRY(HB_DrawText(s, 90, 264, 2, software));
    HB_TRY(HB_DrawText(s, 90, 304, 2, homebrew));
    HB_TRY(HB_DrawText(s, 90, 344, 2, cfw));

    HB_TRY(HB_DrawText(
        s, 90, 384, 2, "CPU TARGET: ARMV6KZ"));

    HB_TRY(HB_DrawText(
        s, 90, 424, 2, "GRAPHICS TARGET: DIRECTFB 1.2.7"));

    snprintf(
        display, sizeof(display),
        "DISPLAY: %d X %d", g->width, g->height);

    HB_TRY(HB_DrawText(s, 90, 464, 2, display));

    HB_TRY(HB_DrawText(
        s, 90, 504, 2,
        HB_USBAvailable()
            ? "USB: CONNECTED"
            : "USB: NOT CONNECTED"));

    HB_TRY(HB_DrawText(
        s, 90, 544, 2, "DEVELOPER: " HB_DEVELOPER));

    return s->Flip(s, NULL, DSFLIP_NONE);
}

DFBResult HB_DrawUtilitiesHub(
    HBGraphics *g,
    int selected_entry)
{
    IDirectFBSurface *s;

    HB_TRY(HB_DrawScreenBase(
        g, "UTILITIES",
        "RETURN: MAIN MENU   UP/DOWN: MOVE   SELECT: OPEN"));

    s = g->primary;

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));
    HB_TRY(HB_DrawText(s, 90, 154, 3, "CHOOSE UTILITY"));

    HB_TRY(HB_DrawMenuLine(
        s, 220, selected_entry == 0,
        "REMOTE CONTROLLER TEST",
        "DISPLAY REMOTE KEY CODES"));

    HB_TRY(HB_DrawMenuLine(
        s, 330, selected_entry == 1,
        "DIAGNOSTICS",
        "DIRECTFB AND FUTURE SYSTEM TESTS"));

    return s->Flip(s, NULL, DSFLIP_NONE);
}

DFBResult HB_DrawUtilitiesRemote(
    HBGraphics *g,
    unsigned int last_key,
    unsigned int key_count)
{
    IDirectFBSurface *s;
    char status[64];

    HB_TRY(HB_DrawScreenBase(
        g, "REMOTE TEST", "RETURN: UTILITIES MENU"));

    s = g->primary;

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));

    HB_TRY(HB_DrawText(
        s, 90, 166, 3, "REMOTE CONTROLLER TEST"));

    HB_TRY(HB_DrawText(
        s, 90, 230, 2, "PRESS A REMOTE BUTTON"));

    snprintf(
        status, sizeof(status),
        "LAST KEY: 0X%08X", last_key);

    HB_TRY(HB_DrawText(s, 90, 300, 3, status));

    snprintf(
        status, sizeof(status),
        "KEY EVENTS: %u", key_count);

    HB_TRY(HB_DrawText(s, 90, 360, 3, status));

    HB_TRY(s->SetColor(s, 170, 187, 208, 255));
    HB_TRY(HB_DrawText(
        s, 90, 460, 2,
        "PRESS REMOTE KEYS TO VERIFY INPUT"));

    return s->Flip(s, NULL, DSFLIP_NONE);
}

DFBResult HB_DrawDiagnosticsMenu(
    HBGraphics *g,
    int selected_entry)
{
    IDirectFBSurface *s;
    static const char *labels[HB_DIAG_ITEM_COUNT] = {
        "SHUTDOWN CHECKS",
        "STARTUP CHECKS",
        "RESOURCE STRESS"
    };
    static const char *hints[HB_DIAG_ITEM_COUNT] = {
        "FIVE CHECKS. SCREEN MAY GO DARK.",
        "FOUR CHECKS. SCREEN MAY GO DARK.",
        "10, 25, OR 50 CYCLES. SCREEN MAY GO DARK."
    };
    int i;
    int y = 190;

    if (selected_entry < 0)
        selected_entry = 0;
    if (selected_entry >= HB_DIAG_ITEM_COUNT)
        selected_entry = HB_DIAG_ITEM_COUNT - 1;

    HB_TRY(HB_DrawScreenBase(
        g, "DIAGNOSTICS",
        "RETURN: UTILITIES   UP/DOWN: MOVE   SELECT: RUN"));

    s = g->primary;

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));
    HB_TRY(HB_DrawText(
        s, 90, 154, 3, "A BLACK SCREEN DURING A TEST CAN BE NORMAL"));

    for (i = 0; i < HB_DIAG_ITEM_COUNT; i++) {
        HB_TRY(HB_DrawMenuLine(
            s, y, selected_entry == i,
            labels[i], hints[i]));
        y += 64;
    }

    return s->Flip(s, NULL, DSFLIP_NONE);
}

DFBResult HB_DrawStressMenu(
    HBGraphics *g,
    int selected_entry)
{
    IDirectFBSurface *s;
    static const char *labels[HB_STRESS_ITEM_COUNT] = {
        "STRESS - 10 CYCLES",
        "STRESS - 25 CYCLES",
        "STRESS - 50 CYCLES"
    };
    static const char *hints[HB_STRESS_ITEM_COUNT] = {
        "SCREEN MAY GO DARK, THEN RETURNS",
        "SCREEN MAY GO DARK, THEN RETURNS",
        "SCREEN MAY GO DARK, THEN RETURNS"
    };
    int i;
    int y = 220;

    if (selected_entry < 0)
        selected_entry = 0;
    if (selected_entry >= HB_STRESS_ITEM_COUNT)
        selected_entry = HB_STRESS_ITEM_COUNT - 1;

    HB_TRY(HB_DrawScreenBase(
        g, "RESOURCE STRESS",
        "RETURN: DIAGNOSTICS   SELECT: RUN"));

    s = g->primary;
    HB_TRY(s->SetColor(s, 255, 255, 255, 255));
    HB_TRY(HB_DrawText(
        s, 90, 170, 3, "SELECT CYCLE COUNT"));

    for (i = 0; i < HB_STRESS_ITEM_COUNT; i++) {
        HB_TRY(HB_DrawMenuLine(
            s, y, selected_entry == i,
            labels[i], hints[i]));
        y += 100;
    }

    return s->Flip(s, NULL, DSFLIP_NONE);
}

DFBResult HB_DrawBrowserError(
    HBGraphics *g,
    int error)
{
    IDirectFBSurface *s;
    const char *heading;
    const char *message;
    char code[64];

    switch (error) {
        case -ENODEV:
            heading = "NO USB STORAGE DETECTED";
            message = "CONNECT A USB STORAGE DEVICE";
            break;

        case -EACCES:
            heading = "ACCESS UNAVAILABLE";
            message = "THE DIRECTORY CANNOT BE OPENED";
            break;

        case -ENOENT:
            heading = "DIRECTORY NOT FOUND";
            message = "THE STORAGE CONTENT MAY HAVE CHANGED";
            break;

        case -ENAMETOOLONG:
            heading = "PATH TOO LONG";
            message = "THE DIRECTORY PATH IS NOT SUPPORTED";
            break;

        default:
            heading = "USB STORAGE ERROR";
            message = "CHECK THE DEVICE AND TRY AGAIN";
            break;
    }

    HB_TRY(HB_DrawScreenBase(
        g, "FILE MANAGER", "RETURN: MAIN MENU"));

    s = g->primary;

    HB_TRY(s->SetColor(s, 230, 175, 85, 255));
    HB_TRY(HB_DrawText(s, 90, 220, 3, heading));

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));
    HB_TRY(HB_DrawText(s, 90, 300, 2, message));

    snprintf(code, sizeof(code),
             "ERROR CODE: %d", error);

    HB_TRY(s->SetColor(s, 158, 175, 197, 255));
    HB_TRY(HB_DrawText(s, 90, 355, 2, code));

    HB_TRY(s->SetColor(s, 37, 77, 120, 255));
    HB_TRY(s->FillRectangle(s, 90, 440, 360, 60));

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));
    HB_TRY(HB_DrawText(
        s, 110, 458, 3, "SELECT: RETRY"));

    return s->Flip(s, NULL, DSFLIP_NONE);
}

#undef HB_TRY