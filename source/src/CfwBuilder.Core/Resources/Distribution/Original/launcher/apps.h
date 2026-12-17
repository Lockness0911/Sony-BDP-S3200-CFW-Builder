#ifndef SONY_HOMEBREW_APPS_H
#define SONY_HOMEBREW_APPS_H

#define HB_NAME "Sony Homebrew Launcher"
#define HB_DEVELOPER "Lockness01"

#define HB_DIAG_ITEM_COUNT 3
#define HB_STRESS_ITEM_COUNT 3

typedef enum {
    HB_APP_DISC = 0,
    HB_APP_FILES,
    HB_APP_GAMES,
    HB_APP_UTILITIES,
    HB_APP_SETTINGS,
    HB_APP_EXIT,
    HB_APP_COUNT
} HBApplication;

typedef struct {
    HBApplication id;
    const char *name;
    const char *description;
} HBMenuEntry;

static const HBMenuEntry hb_apps[] = {
    {
        HB_APP_DISC,
        "DISC PLAYER",
        "Exit homebrew for Blu-ray playback"
    },
    {
        HB_APP_FILES,
        "FILE MANAGER",
        "Browse USB storage"
    },
    {
        HB_APP_GAMES,
        "GAMES",
        "Play native DOOM"
    },
    {
        HB_APP_UTILITIES,
        "UTILITIES",
        "Diagnostics and remote test"
    },
    {
        HB_APP_SETTINGS,
        "SETTINGS",
        "System information"
    },
    {
        HB_APP_EXIT,
        "SONY HOME",
        "Exit homebrew to stock browser"
    }
};

#endif