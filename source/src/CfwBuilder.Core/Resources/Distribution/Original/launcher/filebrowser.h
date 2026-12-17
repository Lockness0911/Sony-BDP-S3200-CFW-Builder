#ifndef SONY_HOMEBREW_FILEBROWSER_H
#define SONY_HOMEBREW_FILEBROWSER_H

#include "graphics.h"
#include "filemanager.h"

#define HB_FB_VISIBLE_ROWS 10

DFBResult HB_DrawFileBrowser(
    HBGraphics *g,
    const HBFileList *list,
    const char *location
);

void HB_FileBrowserMove(
    HBFileList *list,
    int direction
);

#endif
