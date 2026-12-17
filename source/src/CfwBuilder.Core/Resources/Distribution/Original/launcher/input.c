#include "input.h"

HBInput HB_MapInput(DFBInputDeviceKeySymbol symbol)
{
    switch (symbol) {
        case DIKS_CURSOR_UP:
            return HB_INPUT_UP;

        case DIKS_CURSOR_DOWN:
            return HB_INPUT_DOWN;

        case DIKS_CURSOR_LEFT:
            return HB_INPUT_LEFT;

        case DIKS_CURSOR_RIGHT:
            return HB_INPUT_RIGHT;

        case DIKS_SELECT:
        case DIKS_OK:
        case DIKS_ENTER:
            return HB_INPUT_SELECT;

        case DIKS_BACK:
        case DIKS_ESCAPE:
            return HB_INPUT_BACK;

        default:
            return HB_INPUT_NONE;
    }
}
