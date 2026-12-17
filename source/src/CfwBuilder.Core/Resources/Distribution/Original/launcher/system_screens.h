#ifndef SONY_HOMEBREW_SYSTEM_SCREENS_H
#define SONY_HOMEBREW_SYSTEM_SCREENS_H

#include "graphics.h"

DFBResult HB_DrawSettings(HBGraphics *g);

DFBResult HB_DrawUtilitiesHub(
    HBGraphics *g,
    int selected_entry
);

DFBResult HB_DrawUtilitiesRemote(
    HBGraphics *g,
    unsigned int last_key,
    unsigned int key_count
);

DFBResult HB_DrawDiagnosticsMenu(
    HBGraphics *g,
    int selected_entry
);

DFBResult HB_DrawStressMenu(
    HBGraphics *g,
    int selected_entry
);


DFBResult HB_DrawBrowserError(
    HBGraphics *g,
    int error
);

#endif