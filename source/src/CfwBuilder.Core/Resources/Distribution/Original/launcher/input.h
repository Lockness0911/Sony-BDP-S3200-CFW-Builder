#ifndef SONY_HOMEBREW_INPUT_H
#define SONY_HOMEBREW_INPUT_H

#include <directfb.h>

typedef enum {
    HB_INPUT_NONE = 0,
    HB_INPUT_UP,
    HB_INPUT_DOWN,
    HB_INPUT_LEFT,
    HB_INPUT_RIGHT,
    HB_INPUT_SELECT,
    HB_INPUT_BACK
} HBInput;

HBInput HB_MapInput(DFBInputDeviceKeySymbol symbol);

#endif
