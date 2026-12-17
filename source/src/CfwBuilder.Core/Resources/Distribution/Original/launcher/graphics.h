#ifndef SONY_HOMEBREW_GRAPHICS_H
#define SONY_HOMEBREW_GRAPHICS_H

#include <directfb.h>

typedef struct {
    IDirectFB *dfb;
    IDirectFBSurface *primary;
    int width;
    int height;
} HBGraphics;

DFBResult HB_GraphicsInit(
    HBGraphics *g,
    int *argc,
    char ***argv
);

DFBResult HB_GraphicsCleanup(HBGraphics *g, int *cleanup_errors);

DFBResult HB_DrawText(
    IDirectFBSurface *surface,
    int x,
    int y,
    int scale,
    const char *text
);

DFBResult HB_DrawMenu(
    HBGraphics *g,
    int selected
);

#endif