/* Takes the "stutter step" out of walking, in all eight directions.
 *
 * EarthBound walks 1.375 pixels a frame (0.972 each way on a diagonal), but the console scrolls by whole pixels, so the map
 * moves 1, 1, 2, 1, 2 ... EBBR and Redux are built on that game and have the same step. The game does keep the leader's
 * position to 1/65536 of a pixel; only the picture drops the fraction. This draws the map, and everybody on it, moved by
 * that fraction, on a grid of 1/4 pixel. The party is drawn where the game puts it, as it stands still on the screen.
 * EarthBound Companion does the same.
 *
 * Only the picture that is shown changes. Speeds, collisions, saves and the game's own drawing stay the game's.
 *
 * The second setting is about the other stutter: in a busy place the console does not finish every frame in time, and the
 * map stands still for one (56 of 326 frames in one town). While the leader walks, such a frame gets the time it needs
 * (snesrecomp/docs/NATIVE_PACE.md). Battles, menus and scenes keep the console's timing. */
#include "smooth.h"

#include <math.h>
#include <stdbool.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "beam_frame_driver.h"
#include "common_rtl.h"
#include "config.h"
#include "host_main.h"
#include "snes_motion.h"
#include "snes_settings_menu.h"
#include "widescreen.h"

enum {
    kScale = 4,
    kRam_Ready = 0x002C,     /* which of two scroll buffers the next vblank shows; 0 while the game is still working */
    kRam_LeaderXPart = 0x9875, kRam_LeaderX = 0x9877, kRam_LeaderYPart = 0x9879, kRam_LeaderY = 0x987B,
    kCentreX = 128, kCentreY = 112,
};

static bool s_on = true, s_no_slowdown = true;

static uint16_t W(uint32_t a) { return (uint16_t)(g_ram[a] | g_ram[a + 1] << 8); }

/* Where the leader was at the end of the last few game steps, newest first. A picture shows the step before the newest. */
typedef struct { uint16_t x, y, part_x, part_y; } Place;
static Place s_places[4];
static uint8_t s_ready;
static int s_stepped;     /* the newest place is of this very frame, so the picture cannot show it yet */

/* A leader who moved a step in the last few frames is walking. A jump is a door or another map. */
enum { kWalkingFor = 8 };
static int s_walking, s_fresh = 1;

void SmoothStateLoaded(void) { s_fresh = 1; }

/* Whether this session plays without slowdown: recorded buttons, for one, normally do not. */
int SmoothNoSlowdown(void)
{
    snes_beam_frame_driver_set_native_pace(s_no_slowdown);
    const int on = snes_beam_frame_driver_native_pace_active();
    snes_beam_frame_driver_set_native_pace(false);
    return on;
}

static void Slowdown(void)
{
    static uint16_t x, y;
    static int asked;
    /* Recorded buttons play on the console's timing, unless the recording was made without slowdown (tools/replay.py). */
    if (!asked++ && getenv("EBBR_REPLAY_NO_SLOWDOWN")) snes_beam_frame_driver_set_native_pace_replay(false);
    const uint16_t now_x = W(kRam_LeaderX), now_y = W(kRam_LeaderY);
    const int dx = abs((int16_t)(now_x - x)), dy = abs((int16_t)(now_y - y));
    x = now_x;
    y = now_y;
    if (s_fresh || dx > 8 || dy > 8) s_walking = 0;
    else if (dx || dy) s_walking = kWalkingFor;
    else if (s_walking) s_walking--;
    s_fresh = 0;
    snes_beam_frame_driver_set_native_pace(s_no_slowdown && s_walking);
}

void SmoothAfterRun(void)
{
    Slowdown();
    const uint8_t ready = g_ram[kRam_Ready];
    s_stepped = ready && ready != s_ready;
    s_ready = ready;
    if (!s_stepped) return;
    memmove(s_places + 1, s_places, sizeof s_places - sizeof *s_places);
    s_places[0] = (Place){W(kRam_LeaderX), W(kRam_LeaderY), W(kRam_LeaderXPart), W(kRam_LeaderYPart)};
}

typedef struct { uint8_t on, party[128]; float x, y; } Shown;
_Static_assert(sizeof(Shown) <= kSmoothBytes, "kSmoothBytes");

static int Centred(const Place *p, const SnesRenderRegisters *r)
{
    return ((p->x - kCentreX - r->hScroll[0]) & 1023) == 0 && ((p->y - kCentreY - r->vScroll[0]) & 1023) == 0;
}

/* tests/check_smooth.py */
static void Log(const SnesMotionRecord *r, const Shown *s, int which)
{
    static int wanted = -1;
    if (wanted < 0) { const char *e = getenv("EBBR_SMOOTH_LOG"); wanted = e && *e == '1'; }
    if (!wanted) return;
    int party = 0;
    for (int i = 0; i < 128; i++) party += s->party[i];
    fprintf(stderr, "[smooth] %u: scroll %d,%d step %d place %d part %.4f,%.4f party %d\n", r->frame, r->regs[100].hScroll[0], r->regs[100].vScroll[0],
            s_stepped, which, s->x, s->y, party);
}

void SmoothCapture(SnesMotionRecord *r)
{
    Shown *s = r->game;
    const SnesRenderRegisters *g = &r->regs[100];
    if (!s || r->refused || (g->bgmode & 7) != 1 || g->bgXsc[0] != 0x39 || g->bgXsc[1] != 0x59) return;   /* the map, as in widescreen.c */
    int which = -1;
    for (int i = 0; i < 4 && which < 0; i++) {
        const int k = !s_stepped ? i : i == 0 ? 1 : i == 1 ? 0 : i;
        if (Centred(&s_places[k], g)) which = k;
    }
    if (which >= 0 && WideParty(r->oam[100], s->party)) {
        s->x = s_places[which].part_x / 65536.0f;
        s->y = s_places[which].part_y / 65536.0f;
        s->on = 1;
    }
    Log(r, s, which);
}

/* The picture's column x, moved by the fraction, comes from whole column x + 0 or x + 1 in each of the 4 x 4 phases. */
static int StepX(const Shown *s, const SnesMotionPhase *p) { return (int)floor(p->fx + 0.5 / kScale + s->x); }
static int StepY(const Shown *s, const SnesMotionPhase *p) { return (int)floor(p->fy + 0.5 / kScale + s->y); }

static void Line(void *context, const SnesMotionRecord *r, const SnesMotionPhase *p, unsigned y, SnesRenderRegisters *g)
{
    (void)r; (void)y;
    if ((g->bgmode & 7) != 1) return;
    for (int layer = 0; layer < 2; layer++) {        /* the third layer is text */
        g->hScroll[layer] = (uint16_t)(g->hScroll[layer] + StepX(context, p));
        g->vScroll[layer] = (uint16_t)(g->vScroll[layer] + StepY(context, p));
    }
}

static void Sprites(void *context, const SnesMotionRecord *r, const SnesMotionPhase *p, unsigned first_y, uint16_t oam[256], uint8_t high[32])
{
    (void)r; (void)first_y;
    const Shown *s = context;
    const int dx = StepX(s, p), dy = StepY(s, p);
    for (unsigned i = 0; i < 128; i++) {
        const int y = oam[2 * i] >> 8, bit = (i & 3) * 2;
        if (s->party[i] || y == 0xE0 || y == 0xF0) continue;      /* E0, F0: parked below the screen */
        const int x = ((oam[2 * i] & 0xFF) | (high[i >> 2] >> bit & 1) << 8) - dx;
        oam[2 * i] = (uint16_t)((x & 0xFF) | ((y - dy) & 0xFF) << 8);
        high[i >> 2] = (uint8_t)((high[i >> 2] & ~(1 << bit)) | (x >> 8 & 1) << bit);
    }
}

int SmoothRecord(void)
{
    WideKeepPieces(s_on);
    return s_on;
}

int SmoothScale(int w, int h) { (void)w; (void)h; return s_on ? kScale : 1; }

int SmoothDraw(uint8_t *dst, size_t pitch, const uint8_t *field, int w, int h, int k, double alpha)
{
    (void)field; (void)alpha;
    const SnesMotionRecord *r = SnesMotionLatest();
    if (!r || r->refused || !r->game || k != kScale || r->width != w || r->height != h) return 0;
    const Shown *s = r->game;
    if (!s->on || (s->x == 0 && s->y == 0)) return 0;
    const SnesMotionTransform move = {Line, Sprites, NULL};
    return SnesMotionRender(r, (unsigned)k, &move, (void *)s, dst, pitch, NULL);
}

/* ---- the setting ---- */

void SmoothBindings(SnesConfigBinding *out)
{
    out[0] = (SnesConfigBinding){.section = "Scrolling", .key = "Smooth", .type = SNES_CONFIG_BOOL, .data = &s_on};
    out[1] = (SnesConfigBinding){.section = "Scrolling", .key = "NoSlowdown", .type = SNES_CONFIG_BOOL, .data = &s_no_slowdown};
}

static int Get(void *ud) { (void)ud; return s_on; }
static void Set(void *ud, int on)
{
    (void)ud;
    s_on = on != 0;
    snesrecomp_desktop_config_set("Scrolling", "Smooth", s_on ? "1" : "0");
}
static int GetSlow(void *ud) { (void)ud; return s_no_slowdown; }
static void SetSlow(void *ud, int on)
{
    (void)ud;
    s_no_slowdown = on != 0;
    snesrecomp_desktop_config_set("Scrolling", "NoSlowdown", s_no_slowdown ? "1" : "0");
}
static int Dimmed(void *ud) { (void)ud; return g_config.shader && g_config.shader[0]; }

void SmoothAddSetting(void)
{
    static const SnesSettingItem kRow = {
        .kind = kSnesSetting_Toggle, .label = "SMOOTH WALKING", .get = Get, .set = Set, .dimmed = Dimmed,
        .help = "Takes out the original game's uneven scroll while you walk. Walking speed stays the same. Not with a shader."};
    snes_settings_menu_add(&kRow);
    static const SnesSettingItem kSlow = {
        .kind = kSnesSetting_Toggle, .label = "NO SLOWDOWN", .get = GetSlow, .set = SetSlow,
        .help = "Takes out the original game's slowdown while you walk in busy places. Battles and scenes keep their timing."};
    snes_settings_menu_add(&kSlow);
}
