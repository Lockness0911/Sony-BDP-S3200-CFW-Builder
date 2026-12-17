#include "filebrowser.h"

#include <stdio.h>
#include <string.h>

#define HB_TRY(call) do {          \
    DFBResult r = (call);          \
    if (r != DFB_OK) return r;     \
} while (0)

DFBResult HB_DrawFileBrowser(
    HBGraphics *g,
    const HBFileList *list,
    const char *location)
{
    IDirectFBSurface *s;
    int row, index, y;
    char name[64];
    char size[32];
    char status[96];

    if (!g || !g->primary || !list || !location)
        return DFB_INVARG;

    if (g->width < 1280 || g->height < 720)
        return DFB_UNSUPPORTED;

    s = g->primary;

    HB_TRY(s->Clear(s, 16, 21, 31, 255));

    HB_TRY(s->SetColor(s, 85, 159, 229, 255));
    HB_TRY(s->FillRectangle(s, 60, 46, 10, 64));

    HB_TRY(s->SetColor(s, 255, 255, 255, 255));
    HB_TRY(HB_DrawText(
        s, 90, 46, 5, "FILE MANAGER"));

    HB_TRY(s->SetColor(s, 158, 175, 197, 255));
    HB_TRY(HB_DrawText(
        s, 92, 98, 2, "READ ONLY"));

    snprintf(name, sizeof(name), "%.60s", location);

    HB_TRY(HB_DrawText(
        s, 60, 136, 2, name));

    HB_TRY(s->SetColor(s, 52, 66, 86, 255));
    HB_TRY(s->FillRectangle(s, 60, 164, 1160, 2));

    HB_TRY(s->SetColor(s, 158, 175, 197, 255));
    HB_TRY(HB_DrawText(s, 92, 178, 2, "NAME"));
    HB_TRY(HB_DrawText(s, 1030, 178, 2, "SIZE"));

    for (row = 0; row < HB_FB_VISIBLE_ROWS; row++) {

        index = list->scroll + row;

        if (index < 0 || index >= (int)list->count)
            break;

        y = 204 + row * 40;

        if (index == list->selected) {
            HB_TRY(s->SetColor(
                s, 35, 71, 107, 255));
        } else {
            HB_TRY(s->SetColor(
                s, 28, 38, 53, 255));
        }

        HB_TRY(s->FillRectangle(
            s, 60, y, 1160, 36));

        snprintf(
            name, sizeof(name),
            "%.48s",
            list->entries[index].name
        );

        HB_TRY(s->SetColor(
            s, 255, 255, 255, 255));

        HB_TRY(HB_DrawText(
            s, 92, y + 10, 2, name));

        if (list->entries[index].type ==
            HB_FM_DIRECTORY) {

            snprintf(size, sizeof(size), "DIR");

        } else {
            HB_FormatFileSize(
                list->entries[index].size,
                size,
                sizeof(size)
            );
        }

        HB_TRY(s->SetColor(
            s, 170, 187, 208, 255));

        HB_TRY(HB_DrawText(
            s, 1030, y + 10, 2, size));
    }

    if (list->count == 0) {
        HB_TRY(s->SetColor(
            s, 170, 187, 208, 255));

        HB_TRY(HB_DrawText(
            s, 92, 260, 3, "EMPTY DIRECTORY"));
    }

    snprintf(
        status, sizeof(status),
        "%u ITEMS - SELECTED %u OF %u%s",
        (unsigned int)list->count,
        list->count ? (unsigned int)
            (list->selected + 1) : 0,
        (unsigned int)list->count,
        list->truncated ? " - LIMITED" : ""
    );

    HB_TRY(s->SetColor(s, 52, 66, 86, 255));
    HB_TRY(s->FillRectangle(s, 60, 620, 1160, 2));

    HB_TRY(s->SetColor(s, 170, 187, 208, 255));

    HB_TRY(HB_DrawText(
        s, 60, 638, 2, status));

    HB_TRY(HB_DrawText(
        s, 60, 670, 2,
        "UP DOWN: NAVIGATE - OK: OPEN - RETURN: BACK"));

    return s->Flip(s, NULL, DSFLIP_NONE);
}

#undef HB_TRY

void HB_FileBrowserMove(
    HBFileList *list,
    int direction)
{
    if (!list || list->count == 0)
        return;

    if (direction < 0) {
        if (list->selected > 0)
            list->selected--;

    } else if (direction > 0) {
        if (list->selected < (int)list->count - 1)
            list->selected++;
    }

    if (list->selected < list->scroll)
        list->scroll = list->selected;

    if (list->selected >=
        list->scroll + HB_FB_VISIBLE_ROWS) {

        list->scroll =
            list->selected - HB_FB_VISIBLE_ROWS + 1;
    }
}
