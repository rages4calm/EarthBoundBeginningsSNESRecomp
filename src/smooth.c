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

/* The window is rarely a multiple of the picture, and with TV-shaped pixels it never is one sideways. Taking the nearest
 * pixel then makes a column of the map 4 or 5 screen pixels wide, another width each frame it moves: it shimmers. Blending
 * where two of the 4 x 4 finer pixels meet keeps every width the same, and softens an edge by about one screen pixel. A
 * shader does its own scaling. */
static void Blend(void)
{
    const int on = s_on && !(g_config.shader && g_config.shader[0]);
    if (snesrecomp_desktop_smoothing() != on) snesrecomp_desktop_set_smoothing(on, 0);
}

void SmoothAfterRun(void)
{
    Slowdown();
    Blend();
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

/* ---- the party behind things ----
 *
 * What stands in front of the party is so by the tile: the back of a couch covers the party's lower half, the seat does
 * not, and the game stops the party where that cannot be seen. Moved by a part of a pixel, the last row of the party
 * looked out below the last covering tile, as a thin line across the couch. So:
 *   - where a covering tile ends at its lower edge, the row after it still covers;
 *   - where a layer has a pixel both before and after the move, the whole-pixel picture decides who is in front.
 * Any other edge is the outline of the thing, and moves with it. The party's upper half is in front of everything. */

typedef struct { int x0, y0, x1, y1, front; } Box;
enum { kMostBoxes = 32 };

/* Row y, column x of the screen moved by dx, dy: 0 for nothing there, 1 for a pixel, 3 for one of a tile in front. */
static int Pixel(const SnesMotionRecord *r, int layer, int x, int y, int dx, int dy)
{
    const SnesRenderRegisters *g = &r->regs[y];
    const uint16_t *vram = r->vram[y];
    const int big = g->bgmode >> (4 + layer) & 1, bits = 3 + big;
    const unsigned px = (unsigned)(x + dx + g->hScroll[layer]), py = (unsigned)(y + 1 + dy + g->vScroll[layer]);
    const unsigned tx = px >> bits, ty = py >> bits, wide = g->bgXsc[layer] & 1, high = g->bgXsc[layer] >> 1 & 1;
    unsigned at = (g->bgXsc[layer] & 0xFCu) << 8;
    at += (ty & 31) << 5 | (tx & 31);
    if (wide && tx & 32) at += 0x400;
    if (high && ty & 32) at += wide ? 0x800 : 0x400;
    const uint16_t tile = vram[at & 0x7FFF];
    const unsigned size = 8u << big;
    unsigned cx = px & (size - 1), cy = py & (size - 1);
    if (tile & 0x4000) cx = size - 1 - cx;
    if (tile & 0x8000) cy = size - 1 - cy;
    const unsigned name = (tile & 0x3FF) + (cx >> 3) + (cy >> 3) * 16;
    const unsigned data = ((unsigned)(g->bgTileAdr >> 4 * layer & 15) << 12) + (name & 0x3FF) * 16 + (cy & 7);
    if (!((vram[data & 0x7FFF] | vram[(data + 8) & 0x7FFF]) >> (7 - (cx & 7)) & 0x101)) return 0;
    return 1 | (tile >> 12 & 2);
}

/* Who is in front at x, y, for a half that things can cover: as the moved picture has it, as the whole-pixel picture has
 * it, or the thing. */
enum { kMoved, kWhole, kThing };
static int Front(const SnesMotionRecord *r, int x, int y, int dx, int dy)
{
    if (!dx && !dy) return kMoved;
    int answer = kMoved;
    for (int layer = 0; layer < 2; layer++) {
        const int to = Pixel(r, layer, x, y, dx, dy);
        if (dy && !to && (y + 1 + r->regs[y].vScroll[layer] & 7) == 7 && Pixel(r, layer, x, y, dx, 0) == 3) return kThing;
        if (to) {
            const int from = Pixel(r, layer, x, y, 0, 0);
            if (from && from != to) answer = kWhole;
        }
    }
    return answer;
}

static int PartyBoxes(const SnesMotionRecord *r, const Shown *s, Box out[kMostBoxes])
{
    static const uint8_t kWide[8][2] = {{8, 16}, {8, 32}, {8, 64}, {16, 32}, {16, 64}, {32, 64}, {16, 32}, {16, 32}};
    static const uint8_t kHigh[8][2] = {{8, 16}, {8, 32}, {8, 64}, {16, 32}, {16, 64}, {32, 64}, {32, 64}, {32, 32}};
    const uint16_t *oam = r->oam[100];
    const uint8_t *high = r->high_oam[100];
    const int size = r->regs[100].obsel >> 5;
    int n = 0;
    for (int i = 0; i < 128 && n < kMostBoxes; i++) {
        const int y = oam[2 * i] >> 8, more = high[i >> 2] >> (i & 3) * 2, large = more >> 1 & 1;
        if (!s->party[i] || y >= 224) continue;
        const int x = (oam[2 * i] & 0xFF) - (more & 1) * 256;
        const Box b = {.front = (oam[2 * i + 1] >> 12 & 3) == 3, .x0 = x < 0 ? 0 : x, .y0 = y, .x1 = x + kWide[size][large] > 256 ? 256 : x + kWide[size][large],
                       .y1 = y + kHigh[size][large] > 224 ? 224 : y + kHigh[size][large]};
        if (b.x0 < b.x1) out[n++] = b;
    }
    return n;
}

static void Nobody(const Shown *s, uint16_t oam[256])
{
    for (int i = 0; i < 128; i++) if (s->party[i]) oam[2 * i] = (uint16_t)((oam[2 * i] & 0xFF) | 0xE000);
}
static void WithoutParty(void *context, const SnesMotionRecord *r, const SnesMotionPhase *p, unsigned first_y, uint16_t oam[256], uint8_t high[32])
{
    (void)r; (void)p; (void)first_y; (void)high;
    Nobody(context, oam);
}
static void SpritesWithoutParty(void *context, const SnesMotionRecord *r, const SnesMotionPhase *p, unsigned first_y, uint16_t oam[256], uint8_t high[32])
{
    Sprites(context, r, p, first_y, oam, high);
    Nobody(context, oam);
}

static void Behind(const SnesMotionRecord *r, const Shown *s, uint8_t *dst, size_t pitch)
{
    static uint32_t *room;
    static size_t held;
    Box box[kMostBoxes];
    const int n = PartyBoxes(r, s, box);
    const int across = s->x >= 0.5f / kScale, down = s->y >= 0.5f / kScale;
    int any = 0;
    for (int i = 0; i < n && !any; i++)
        for (int y = box[i].y0; y < box[i].y1 && !box[i].front && !any; y++)
            for (int x = box[i].x0; x < box[i].x1 && !any; x++)
                any = (across && Front(r, x, y, 1, 0)) || (down && Front(r, x, y, 0, 1)) || (across && down && Front(r, x, y, 1, 1));
    if (!any) return;
    const int w = r->width, h = r->height;
    const size_t whole = (size_t)w * h, need = whole * (2 + kScale * kScale);
    if (need > held) {
        uint32_t *more = realloc(room, need * sizeof *more);
        if (!more) return;
        room = more;
        held = need;
    }
    uint32_t *with = room, *without = room + whole, *map = room + 2 * whole;
    const SnesMotionTransform still = {NULL, NULL, NULL}, empty = {NULL, WithoutParty, NULL}, moved = {Line, SpritesWithoutParty, NULL};
    if (!SnesMotionRender(r, 1, &still, (void *)s, (uint8_t *)with, (size_t)w * 4, NULL) ||
        !SnesMotionRender(r, 1, &empty, (void *)s, (uint8_t *)without, (size_t)w * 4, NULL) ||
        !SnesMotionRender(r, kScale, &moved, (void *)s, (uint8_t *)map, (size_t)w * kScale * 4, NULL)) return;
    const int left = r->frame_left;
    for (int i = 0; i < n; i++)
        for (int y = box[i].y0; y < box[i].y1 && !box[i].front; y++)
            for (int x = box[i].x0; x < box[i].x1; x++) {
                int upper = 0;                       /* somebody's upper half is here too */
                for (int j = 0; j < n; j++) upper |= box[j].front && x >= box[j].x0 && x < box[j].x1 && y >= box[j].y0 && y < box[j].y1;
                const size_t at = (size_t)y * w + left + x;
                int front[2][2] = {{kMoved, across ? Front(r, x, y, 1, 0) : kMoved},
                                   {down ? Front(r, x, y, 0, 1) : kMoved, across && down ? Front(r, x, y, 1, 1) : kMoved}};
                for (int part = 0; part < kScale * kScale; part++) {
                    const SnesMotionPhase p = {.k = kScale, .fx = (part % kScale) / (double)kScale, .fy = (part / kScale) / (double)kScale};
                    const int who = front[StepY(s, &p)][StepX(s, &p)];
                    if (who == kMoved) continue;
                    const size_t X = (size_t)(left + x) * kScale + part % kScale, Y = (size_t)y * kScale + part / kScale;
                    const int party = with[at] != without[at] && (who == kWhole || upper);
                    ((uint32_t *)(dst + Y * pitch))[X] = party ? with[at] : map[Y * w * kScale + X];
                }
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
    if (!SnesMotionRender(r, (unsigned)k, &move, (void *)s, dst, pitch, NULL)) return 0;
    Behind(r, s, dst, pitch);
    return 1;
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
