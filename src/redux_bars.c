/* Redux only: the black bars above and below a scene, put right in eight places where Redux leaves them on the screen
 * after a talk, or shows them for a moment at the end of one that never had them. docs/REDUX.md lists the places.
 *
 * Redux's texts are little programs in the ROM, which open and close the bars. Each fix sends one jump in such a text to a few
 * new instructions in an empty part of the cartridge. Only the copy of the ROM in memory changes. The new instructions are
 * always there, and nothing reads them while the setting is off; the setting moves the jumps. So a save state made in one of
 * these scenes loads with either setting. Texts and choices stay Redux's own.
 *
 * Take this out when Redux closes them itself: the check below then finds other jumps and changes nothing. */
#include "redux_bars.h"

#include <stdbool.h>
#include <stdio.h>
#include <string.h>

#include "common_cpu_infra.h"
#include "config.h"
#include "host_main.h"
#include "snes/cart.h"
#include "snes/snes.h"
#include "snes_settings_menu.h"

enum {
    kRoom = 0x5FE000, kRoomSize = 0x400,         /* zeroes from $43:8FB4 to the end of the cartridge */
    kHeal = 0xF6A972, kHealEnd = 0xF6AB0C,       /* the woman who heals you in the house */
    kHealOpen = 0xF6AA16, kHealClose = 0xF6AB05,
    kFull = 0xF64651, kFullClose = 0xF6467B,     /* "too much junk" */
};

typedef enum {
    kOpenFirst,      /* open the bars, then go on as before */
    kCloseAfter,     /* the same text, then close the bars */
    kNoBars,         /* the same text, without the close at its end */
    kInsideScene,    /* the same scene, without its own bars: the scene around it has them */
} Kind;

static const struct { uint32_t jump, to; Kind kind; } kFixes[] = {
    {0xF766DD, 0xF7686B, kCloseAfter},           /* pet shop: the bird, with full bags */
    {0xF75B4B, 0xF75D61, kCloseAfter},           /* pilot: a ticket with full bags, for one to four people */
    {0xF75B8A, 0xF75D61, kCloseAfter},
    {0xF75BBC, 0xF75D61, kCloseAfter},
    {0xF75BE1, 0xF75D61, kCloseAfter},
    {0xF69782, 0xF69866, kCloseAfter},           /* the $6 hotel, without the money */
    {0xF4C52D, 0xF4C6C4, kOpenFirst},            /* survey: coming back for the phone card */
    {0xF64828, kFull, kNoBars},                  /* mouthwash, with full bags: the rest of that talk has no bars */
    {0xF7583D, 0xF75923, kOpenFirst},            /* pilot: a stub used on him, with ten in the bags */
    {0xF927BF, 0xF92806, kOpenFirst},            /* dragon: from the second talk on */
    {0xF6AB13, kHeal, kInsideScene},             /* the house, with Teddy */
};
enum { kFixCount = sizeof kFixes / sizeof *kFixes };

static bool s_on = true, s_ready;
static uint32_t s_new[kFixCount];

static uint8_t *At(uint32_t address) { return cart_getRomPtr(g_snes->cart, (uint8_t)(address >> 16), (uint16_t)address); }
static void PutPointer(uint8_t *at, uint32_t to) { for (int i = 0; i < 4; i++) at[i] = (uint8_t)(to >> 8 * i); }
static uint32_t Pointer(const uint8_t *at) { return at[0] | at[1] << 8 | at[2] << 16 | (uint32_t)at[3] << 24; }

/* The text instructions used here. */
enum { kEnd = 0x02, kCall = 0x08, kJump = 0x0A };
static const uint8_t kOpenBars[6] = {0x1A, 0x0C, 0xF7, 0xFE, 0xF4, 0x00}, kCloseBars[6] = {0x1A, 0x0C, 0x59, 0xFF, 0xF4, 0x00};
static int Go(uint8_t *out, int how, uint32_t to) { out[0] = (uint8_t)how; PutPointer(out + 1, to); return 5; }

/* The new instructions for one fix, to stand at address `here`. */
static int Write(uint8_t *out, uint32_t here, int fix)
{
    const uint32_t to = kFixes[fix].to;
    int n = 0;
    switch (kFixes[fix].kind) {
    case kOpenFirst:
        memcpy(out, kOpenBars, 6);
        return 6 + Go(out + 6, kJump, to);
    case kCloseAfter:
        n = Go(out, kCall, to);
        memcpy(out + n, kCloseBars, 6);
        n += 6;
        break;
    case kNoBars:
        n = kFullClose - kFull;
        memcpy(out, At(to), (size_t)n);
        break;
    case kInsideScene:
        n = kHealEnd - kHeal;
        memcpy(out, At(to), (size_t)n);
        for (int i = 0; i + 4 <= n; i++) {       /* its jumps within itself */
            const uint32_t p = Pointer(out + i);
            if (p >= kHeal && p < kHealEnd) PutPointer(out + i, p - kHeal + here);
        }
        Go(out + (kHealOpen - kHeal), kJump, here + (kHealOpen - kHeal) + 6);
        Go(out + (kHealClose - kHeal), kJump, here + (kHealClose - kHeal) + 6);
        return n;                                /* it has its own end */
    }
    out[n] = kEnd;
    return n + 1;
}

/* The ROM is known by its checksum. This is for the day it is another one. */
static bool AsExpected(void)
{
    if (!g_snes || !g_snes->cart || !g_snes->cart->rom || g_snes->cart->romImageSize != 0x600000) return false;
    for (int i = 0; i < kFixCount; i++) if (Pointer(At(kFixes[i].jump)) != kFixes[i].to) return false;
    for (int i = 0; i < kRoomSize; i++) if (At(kRoom)[i]) return false;
    return !memcmp(At(kHealOpen), kOpenBars, 6) && !memcmp(At(kHealClose), kCloseBars, 6) && !memcmp(At(kFullClose), kCloseBars, 6);
}

static void Apply(void)
{
    for (int i = 0; i < kFixCount && s_ready; i++) PutPointer(At(kFixes[i].jump), s_on ? s_new[i] : kFixes[i].to);
}

static int Get(void *ud) { (void)ud; return s_on; }
static void Set(void *ud, int on)
{
    (void)ud;
    s_on = on != 0;
    snesrecomp_desktop_config_set("Redux", "FixBars", s_on ? "1" : "0");
    Apply();
}

void ReduxBarsBinding(SnesConfigBinding *out)
{
    *out = (SnesConfigBinding){.section = "Redux", .key = "FixBars", .type = SNES_CONFIG_BOOL, .data = &s_on};
}

void ReduxBarsStart(void)
{
    static const SnesSettingItem kHeader = {.kind = kSnesSetting_Header, .label = "REDUX"};
    static const SnesSettingItem kRow = {
        .kind = kSnesSetting_Toggle, .label = "FIX BLACK BARS", .get = Get, .set = Set,
        .help = "In eight scenes Redux leaves its black bars on the screen or flashes them at the end. This puts them right."};
    if (!AsExpected()) {
        fprintf(stderr, "[redux] the scenes with black bars are not as expected; they stay as they are\n");
        return;
    }
    uint32_t here = kRoom;
    for (int i = 0; i < kFixCount; i++) {
        s_new[i] = here;
        here += (uint32_t)Write(At(here), here, i);
    }
    s_ready = true;
    Apply();
    snes_settings_menu_add(&kHeader);
    snes_settings_menu_add(&kRow);
}
