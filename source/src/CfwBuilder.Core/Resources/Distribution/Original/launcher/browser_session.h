#ifndef SONY_HOMEBREW_BROWSER_SESSION_H
#define SONY_HOMEBREW_BROWSER_SESSION_H

#include "filemanager.h"

typedef struct {
    HBFileList list;
    char path[HB_FM_PATH_MAX];
    int active;
} HBBrowserSession;

int HB_BrowserOpen(HBBrowserSession *session);
int HB_BrowserEnter(HBBrowserSession *session);
int HB_BrowserBack(HBBrowserSession *session);

void HB_BrowserClose(HBBrowserSession *session);

#endif
