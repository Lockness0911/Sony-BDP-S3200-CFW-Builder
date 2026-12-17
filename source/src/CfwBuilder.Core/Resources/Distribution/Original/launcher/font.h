#ifndef SONY_HOMEBREW_FONT_H
#define SONY_HOMEBREW_FONT_H

#include <stdint.h>

/* 5x7 bitmap font, rows stored as five-bit values. */

static const uint8_t hb_font_letters[26][7] = {
    {14,17,17,31,17,17,17}, /* A */
    {30,17,17,30,17,17,30}, /* B */
    {14,17,16,16,16,17,14}, /* C */
    {30,17,17,17,17,17,30}, /* D */
    {31,16,16,30,16,16,31}, /* E */
    {31,16,16,30,16,16,16}, /* F */
    {14,17,16,23,17,17,15}, /* G */
    {17,17,17,31,17,17,17}, /* H */
    {14,4,4,4,4,4,14},     /* I */
    {7,2,2,2,18,18,12},    /* J */
    {17,18,20,24,20,18,17}, /* K */
    {16,16,16,16,16,16,31}, /* L */
    {17,27,21,21,17,17,17}, /* M */
    {17,25,21,19,17,17,17}, /* N */
    {14,17,17,17,17,17,14}, /* O */
    {30,17,17,30,16,16,16}, /* P */
    {14,17,17,17,21,18,13}, /* Q */
    {30,17,17,30,20,18,17}, /* R */
    {15,16,16,14,1,1,30},  /* S */
    {31,4,4,4,4,4,4},      /* T */
    {17,17,17,17,17,17,14}, /* U */
    {17,17,17,17,17,10,4},  /* V */
    {17,17,17,21,21,27,17}, /* W */
    {17,17,10,4,10,17,17},  /* X */
    {17,17,10,4,4,4,4},     /* Y */
    {31,1,2,4,8,16,31}      /* Z */
};

static const uint8_t hb_font_digits[10][7] = {
    {14,17,19,21,25,17,14},
    {4,12,4,4,4,4,14},
    {14,17,1,2,4,8,31},
    {30,1,1,14,1,1,30},
    {2,6,10,18,31,2,2},
    {31,16,16,30,1,1,30},
    {14,16,16,30,17,17,14},
    {31,1,2,4,8,8,8},
    {14,17,17,14,17,17,14},
    {14,17,17,15,1,1,14}
};

static const uint8_t hb_font_space[7] =
    {0,0,0,0,0,0,0};

static const uint8_t hb_font_period[7] =
    {0,0,0,0,0,12,12};

static const uint8_t hb_font_dash[7] =
    {0,0,0,31,0,0,0};

static const uint8_t hb_font_colon[7] =
    {0,12,12,0,12,12,0};

static const uint8_t hb_font_unknown[7] =
    {14,17,1,2,4,0,4};

static const uint8_t hb_font_slash[7] =
    {1,1,2,4,8,16,16};

static const uint8_t hb_font_underscore[7] =
    {0,0,0,0,0,0,31};

static const uint8_t hb_font_plus[7] =
    {0,4,4,31,4,4,0};

static const uint8_t hb_font_lparen[7] =
    {6,8,16,16,16,8,6};

static const uint8_t hb_font_rparen[7] =
    {12,2,1,1,1,2,12};

static const uint8_t hb_font_ampersand[7] =
    {12,22,20,14,21,18,14};

static inline const uint8_t *HB_GetGlyph(char c)
{
    if (c >= 'a' && c <= 'z')
        c -= 'a' - 'A';

    if (c >= 'A' && c <= 'Z')
        return hb_font_letters[c - 'A'];

    if (c >= '0' && c <= '9')
        return hb_font_digits[c - '0'];

    switch (c) {
        case ' ': return hb_font_space;
        case '.': return hb_font_period;
        case '-': return hb_font_dash;
        case ':': return hb_font_colon;
        case '/': return hb_font_slash;
        case '_': return hb_font_underscore;
        case '+': return hb_font_plus;
        case '(': return hb_font_lparen;
        case ')': return hb_font_rparen;
        case '&': return hb_font_ampersand;
        default: return hb_font_unknown;
    }
}

#endif
