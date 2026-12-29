/* Redux only: the black bars above and below a scene, put right in two places where Redux closes them twice, so that they show
 * again for a moment at the end of the talk. docs/REDUX.md lists the places.
 *
 * Redux's texts are little programs in the ROM, which open and close the bars. In both places a text closes them and then goes
 * back to one that closes them too. The fix sends the first there to a copy of the same text without its close, in an empty
 * part of the cartridge. Only the copy of the ROM in memory changes. The new texts are always there, and nothing reads them
 * while the setting is off; the setting moves the jumps. So a save state made in one of these scenes loads with either setting.
 *
 * The addresses are those of the Redux of 2026-12-29. Take this out when Redux closes the bars once itself. */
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

enum { kRoom = 0x5FE000, kRoomSize = 0x400 };    /* zeroes near the end of the cartridge */

/* A text up to where it closes the bars, and the jumps to it from talks that close them as well. */
static const struct { uint32_t text, close, jumps[3]; } kFixes[] = {
    {0xF7687E, 0xF768AE, {0xF7685A}},                        /* pet shop: the bird for nothing, with full bags */
    {0xF75E47, 0xF75F13, {0xF75DFD, 0xF75E12, 0xF75E2B}},    /* pilot: room for one, two or three of the ticket stubs, not for all */
};
enum { kFixCount = sizeof kFixes / sizeof *kFixes, kJumps = 3 };

static bool s_on = true, s_ready;
static uint32_t s_new[kFixCount];

static uint8_t *At(uint32_t address) { return cart_getRomPtr(g_snes->cart, (uint8_t)(address >> 16), (uint16_t)address); }
static void PutPointer(uint8_t *at, uint32_t to) { for (int i = 0; i < 4; i++) at[i] = (uint8_t)(to >> 8 * i); }
static uint32_t Pointer(const uint8_t *at) { return at[0] | at[1] << 8 | at[2] << 16 | (uint32_t)at[3] << 24; }

static const uint8_t kCloseBars[6] = {0x1A, 0x0C, 0x55, 0x41, 0xF9, 0x00};
enum { kEnd = 0x02 };

/* The ROM is known by its checksum. This is for the day it is another one. */
static bool AsExpected(void)
{
    if (!g_snes || !g_snes->cart || !g_snes->cart->rom || g_snes->cart->romImageSize != 0x600000) return false;
    for (int i = 0; i < kFixCount; i++) {
        if (memcmp(At(kFixes[i].close), kCloseBars, 6) || At(kFixes[i].close)[6] != kEnd) return false;
        for (int j = 0; j < kJumps && kFixes[i].jumps[j]; j++) if (Pointer(At(kFixes[i].jumps[j])) != kFixes[i].text) return false;
    }
    for (int i = 0; i < kRoomSize; i++) if (At(kRoom)[i]) return false;
    return true;
}

static void Apply(void)
{
    for (int i = 0; i < kFixCount && s_ready; i++)
        for (int j = 0; j < kJumps && kFixes[i].jumps[j]; j++) PutPointer(At(kFixes[i].jumps[j]), s_on ? s_new[i] : kFixes[i].text);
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
        .help = "In two scenes Redux flashes its black bars at the end. This takes the flash out."};
    if (!AsExpected()) {
        fprintf(stderr, "[redux] the scenes with black bars are not as expected; they stay as they are\n");
        return;
    }
    uint32_t here = kRoom;
    for (int i = 0; i < kFixCount; i++) {
        const uint32_t size = kFixes[i].close - kFixes[i].text;
        memcpy(At(here), At(kFixes[i].text), size);
        At(here)[size] = kEnd;
        s_new[i] = here;
        here += size + 1;
    }
    s_ready = true;
    Apply();
    snes_settings_menu_add(&kHeader);
    snes_settings_menu_add(&kRow);
}
