/* Widescreen for the overworld and battles (docs/WIDESCREEN.md).
 *
 * The picture is drawn wider than 256 columns. What the sides show comes from the game's own map:
 *
 *   map      one world of 256x320 blocks, each 4x4 tiles of 8 px. Tile() reads it the way the game's own loaders do
 *            ($C0:0AC5 ff., $C0:A156), and turns blocks into tiles with the table the game has unpacked at $7F:8000.
 *   proof    on every drawn frame snes/ws_guard.h compares each visible cell with video memory. A picture that is not
 *            the map (menus, title, town map) is refused and stays 256 wide.
 *   rooms    many rooms share the map with empty cells between them. The sides show only what is connected to the room
 *            in the original picture (snes/ws_region.h).
 *   objects  the game makes people and enemies just outside its 256-px screen, and drops them 64 px past it. While
 *            widescreen is on, hooks move those edges out by the width of the sides.
 *   battles  the backgrounds are 256-px pictures that repeat. They go on repeating; text and effects stay in the middle.
 *
 * Off (the default) runs none of this: no hook is armed and nothing is drawn wider. Every ROM place used here has the
 * same bytes at the same address in EBBR 1.2 and in Redux, so this file serves both. */
#include "widescreen.h"

#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "beam_frame_driver.h"
#include "common_rtl.h"
#include "config.h"
#include "display_aspect.h"
#include "host_main.h"
#include "snes/cart.h"
#include "snes/ppu.h"
#include "snes/snes.h"
#include "snes/ws_guard.h"
#include "snes/ws_region.h"
#include "snes/ws_shadow.h"
#include "widescreen_mod.h"

extern Snes *g_snes;

static uint16_t W(uint32_t a) { return (uint16_t)(g_ram[a] | g_ram[a + 1] << 8); }
static int S(uint32_t a) { return (int16_t)W(a); }

/* Work RAM, the same in both editions. */
enum {
    kRam_OamEnd = 0x0005,        /* end of the sprite list being built: $0700 or $0A00 */
    kRam_Bg1X = 0x0031, kRam_Bg1Y = 0x0033, kRam_Bg2X = 0x0035, kRam_Bg2Y = 0x0037,
    kRam_EntityScript = 0x0A62,  /* 30 objects, 2 bytes each; FFFF: free */
    kRam_ScreenX = 0x0B16, kRam_ScreenY = 0x0B52,   /* per object: where on the screen */
    kRam_EntityX = 0x0B8E, kRam_EntityY = 0x0BCA,
    kRam_CurrentEntity = 0x1A42,
    kRam_AnchorX = 0x009B, kRam_AnchorY = 0x009D, kRam_PieceY = 0x009F,   /* of the sprite being put in the list */
    kRam_PsiFrames = 0x1B9E,     /* not 0: a psychic effect is playing */
    kRam_PathState = 0x2C5E,     /* per object: FFFF wants a path to the leader, 1 has none */
    kRam_MapTiles = 0x436E,      /* number of the tile set that is loaded */
    kRam_MapLeft = 0x4374,       /* leftmost tile column on screen, for the loaders */
    kRam_SpriteTiles = 0x4A00,   /* 88 places for object graphics; 0: free */
    kRam_CheckedX = 0x5DAC, kRam_CheckedY = 0x5DAE,   /* the place a collision test is about */
    kRam_LeaderX = 0x9877,
    kRam_Tiles = 0x18000,        /* $7F:8000: 16 tilemap words per block */
    kRam_BlockSolid = 0x1F800,   /* $7F:F800: per block, where its 16 collision bytes are in bank D8 */
};
enum { kBlocksWide = 256, kBlocksHigh = 320, kObserveLine = 1 };

/* ---- settings ---- */

enum { kSet_Enabled, kSet_Shape, kSetCount = kWideBindingCount };
static const char *const kOnOff[2] = {"0", "1"};
static const char *const kShapes[4] = {"fit", "16:9", "21:9", "32:9"};   /* order of SnesWidescreenAspect */
static const struct { const char *key, *const *words; int count; } kSet[kSetCount] = {{"Enabled", kOnOff, 2}, {"Shape", kShapes, 4}};
static int s_set[kSetCount] = {0, SNES_WIDESCREEN_FIT};

static int Parse(void *data, const char *value)
{
    const int k = (int)((int *)data - s_set);
    for (int i = 0; i < kSet[k].count; i++)
        if (!strcmp(kSet[k].words[i], value)) { s_set[k] = i; return 1; }
    return 0;
}

static int Format(const void *data, char *out, size_t cap)
{
    const int k = (int)((const int *)data - s_set);
    return snprintf(out, cap, "%s", kSet[k].words[s_set[k]]) < (int)cap;
}

void WideBindings(SnesConfigBinding *out)
{
    for (int i = 0; i < kSetCount; i++)
        out[i] = (SnesConfigBinding){.section = "Widescreen", .key = kSet[i].key, .type = SNES_CONFIG_INT,
                                     .data = &s_set[i], .parse = Parse, .format = Format};
}

void WideAfterConfig(void)
{
    g_config.widescreen = s_set[kSet_Enabled] != 0;
}

static void ModGet(void *context, SnesWidescreenSettings *out)
{
    (void)context;
    out->enabled = s_set[kSet_Enabled];
    out->aspect = s_set[kSet_Shape];
    out->hud_anchored = 0;
}

static int ModApply(void *context, const SnesWidescreenSettings *settings)
{
    (void)context;
    s_set[kSet_Enabled] = settings->enabled != 0;
    if (settings->aspect >= 0 && settings->aspect < 4) s_set[kSet_Shape] = settings->aspect;
    g_config.widescreen = s_set[kSet_Enabled] != 0;
    return 1;
}

static int ModSave(void *context)
{
    (void)context;
    int ok = 1;
    for (int k = 0; k < kSetCount; k++) ok &= snesrecomp_desktop_config_set("Widescreen", kSet[k].key, kSet[k].words[s_set[k]]) > 0;
    return ok;
}

static const char *ModError(void *context) { (void)context; return "The widescreen setting could not be saved"; }

const struct SnesWidescreenMod *WideMod(void)
{
    static const SnesWidescreenMod mod = {
        .package_id = "ebbr", .feature_id = "widescreen",
        .get = ModGet, .apply = ModApply, .save = ModSave, .last_error = ModError,
    };
    return &mod;
}

void WidePrepareFrame(int drawable_w, int drawable_h, int *frame_w, int *frame_h)
{
    static const double kRatio[4] = {0, 16.0 / 9.0, 21.0 / 9.0, 32.0 / 9.0};
    *frame_h = 224;
    *frame_w = 256;
    if (!s_set[kSet_Enabled]) return;
    double ratio = kRatio[s_set[kSet_Shape]];
    if (s_set[kSet_Shape] == SNES_WIDESCREEN_FIT) ratio = drawable_w > 0 && drawable_h > 0 ? (double)drawable_w / drawable_h : 4.0 / 3.0;
    if (ratio > 32.0 / 9.0) ratio = 32.0 / 9.0;
    if (ratio < 4.0 / 3.0) ratio = 4.0 / 3.0;
    const SnesDisplayAspect aspect = SnesDisplayAspect_Clamp(g_config.display_aspect);
    int across, down, whole = 0;
    SnesDisplayAspect_GetPixelAspect(aspect, &across, &down);
    if (s_set[kSet_Shape] == SNES_WIDESCREEN_FIT && g_config.integer_scaling) {
        /* Whole-number scaling makes the picture smaller than the window: show more at the sides instead of black. */
        whole = drawable_h / 224;
        while (whole > 1 && (int64_t)256 * across * whole > (int64_t)drawable_w * down) whole--;
        if (whole && ratio > 4.0 / 3.0) ratio = (double)drawable_w / (whole * 224);
        if (ratio > 32.0 / 9.0) ratio = 32.0 / 9.0;
    }
    *frame_w = SnesDisplayAspect_ComputeAdaptiveFrame(256, 224, kPpuMaxFrameWidth, ratio, aspect).width;
    for (; whole && *frame_w > 256; *frame_w -= 2) {      /* a pixel too wide, and it would drop to the next smaller scale */
        SnesDisplayViewport v;
        SnesDisplayAspect_ComputeViewport(*frame_w, 224, drawable_w, drawable_h, aspect, false, false, &v);
        SnesDisplayAspect_ApplyIntegerScaling(*frame_w, 224, aspect, &v);
        if (v.height >= whole * 224) break;
    }
}

/* ---- the map ---- */

static uint8_t Rom(uint32_t a) { return cart_read(g_snes->cart, (uint8_t)(a >> 16), (uint16_t)a); }
static uint32_t RomWord(uint32_t a) { return Rom(a) | (uint32_t)Rom(a + 1) << 8; }

static uint16_t s_block[kBlocksHigh][kBlocksWide];   /* the whole world, read once */
static uint8_t s_set_of[kBlocksHigh / 4][kBlocksWide / 8];   /* which tile set each sector is made of */
static int s_world;                                  /* 1: read, -1: this ROM keeps its map elsewhere */

/* Row by, column bx: the low eight bits are in one of eight tables, the high two packed four to a byte in a ninth or
 * tenth. The table addresses are the operands of the game's own code. */
static int World(void)
{
    if (s_world) return s_world > 0;
    s_world = -1;
    if (Rom(0xC0A18D) != 0xA9 || Rom(0xC0A192) != 0xA2 || Rom(0xC0A19C) != 0xA2 || Rom(0xC0A1DA) != 0xBF || Rom(0xC008F7) != 0xBF) return 0;
    const uint32_t high = Rom(0xC0A18E) << 16, high_even = high | RomWord(0xC0A193), high_odd = high | RomWord(0xC0A19D);
    const uint32_t tables = RomWord(0xC0A1DB) | (uint32_t)Rom(0xC0A1DD) << 16, sets = RomWord(0xC008F8) | (uint32_t)Rom(0xC008FA) << 16;
    for (int by = 0; by < kBlocksHigh; by++) {
        const uint32_t at = tables + 4u * (by & 7), low = RomWord(at) | (uint32_t)Rom(at + 2) << 16;
        for (int bx = 0; bx < kBlocksWide; bx++) {
            const uint32_t place = (uint32_t)(by >> 3) << 8 | (uint32_t)bx;
            const int packed = Rom((by & 4 ? high_odd : high_even) + place) >> (by & 3) * 2 & 3;
            s_block[by][bx] = (uint16_t)(packed << 8 | Rom(low + place));
        }
    }
    for (int sy = 0; sy < kBlocksHigh / 4; sy++)
        for (int sx = 0; sx < kBlocksWide / 8; sx++) s_set_of[sy][sx] = Rom(sets + (uint32_t)(sy * 32 + sx)) >> 3;
    s_world = 1;
    return 1;
}

/* Block at a tile, as the loaders fill it in: 0 past the world's edge and where another tile set would be needed. */
static unsigned BlockAt(int tx, int ty)
{
    const int bx = tx >> 2, by = ty >> 2;
    if (bx < 0 || by < 0 || bx >= kBlocksWide || by >= kBlocksHigh || s_set_of[by >> 2][bx >> 3] != W(kRam_MapTiles)) return 0;
    return s_block[by][bx];
}

/* The word the game writes to video memory for BG1 or BG2: the upper layer holds only the first 384 tiles. */
static uint16_t Tile(int layer, int tx, int ty)
{
    const uint16_t e = W(kRam_Tiles + 2 * (BlockAt(tx, ty) * 16 + (unsigned)(ty & 3) * 4 + (unsigned)(tx & 3)));
    return !layer ? e : (e & 0x3FF) < 384 ? e | 0x2000 : 0;
}

/* The toolkit keeps 1024 rows of tiles and the world has 1280, so rows are counted from a base that depends on where
 * the camera is. Columns get 64 more, which keeps a little past the west edge positive. */
enum { kColumns = 64 };
static struct { int x, y, rows; } s_cam[2];   /* px in the world, and that base in tiles */

static int Blank(const Ppu *ppu, int bx, int by);

/* ---- rooms ---- */

static struct { WsRegion *region; uint32_t scene; int have; int8_t blank[1024]; } s_rooms;   /* blank: 1, 0, -1 not asked yet */

/* A block that shows nothing: every pixel of both layers is see-through or one dark colour. */
static int Dark(const Ppu *ppu, unsigned colour)
{
    const unsigned c = ppu->cgram[colour & 255];
    return (c & 31) + (c >> 5 & 31) + (c >> 10 & 31) <= 6;
}

static int BlockBlank(const Ppu *ppu, unsigned block)
{
    for (int i = 0; i < 16; i++) {
        const uint16_t e = W(kRam_Tiles + 2 * (block * 16 + (unsigned)i));
        const unsigned at = PPU_bgTileAdr(ppu, 0) + (e & 0x3FF) * 16u, palette = (e >> 10 & 7) * 16u;
        for (unsigned y = 0; y < 8; y++) {
            const unsigned a = ppu->vram[(at + y) & 0x7FFF], b = ppu->vram[(at + y + 8) & 0x7FFF];
            for (unsigned x = 0; x < 8; x++) {
                const unsigned c = (a >> x & 1) | (a >> (x + 8) & 1) << 1 | (b >> x & 1) << 2 | (b >> (x + 8) & 1) << 3;
                if (!Dark(ppu, c ? palette + c : 0)) return 0;
            }
        }
    }
    return 1;
}

static int Blank(const Ppu *ppu, int bx, int by)
{
    const unsigned block = BlockAt(bx * 4, by * 4) & 1023;
    if (s_rooms.blank[block] < 0) s_rooms.blank[block] = (int8_t)BlockBlank(ppu, block);
    return s_rooms.blank[block];
}

static bool Filled(void *context, int bx, int by) { return !Blank(context, bx, by); }

static void RoomsUpdate(const Ppu *ppu, uint32_t scene)
{
    if (!s_rooms.region && !(s_rooms.region = WsRegionCreate(kBlocksWide, kBlocksHigh))) return;
    /* What is black is asked once per visit, at full brightness: a palette on its way in from black says nothing. */
    if (!s_rooms.have || s_rooms.scene != scene || (ppu->inidisp & 15) != 15) memset(s_rooms.blank, -1, sizeof s_rooms.blank);
    s_rooms.scene = scene;
    WsRegionUpdate(s_rooms.region, scene, s_cam[0].x >> 5, s_cam[0].y >> 5, (s_cam[0].x + 255) >> 5, (s_cam[0].y + 223) >> 5,
                   Filled, (void *)(uintptr_t)ppu);
    s_rooms.have = 1;
}

/* Something that belongs to another room than the one in the original picture. */
static int OtherRoom(int bx, int by)
{
    return s_rooms.have && bx >= 0 && by >= 0 && bx < kBlocksWide && by < kBlocksHigh && !WsRegionHas(s_rooms.region, bx, by)
        && !Blank(g_ppu, bx, by);
}

static WsShadowSource Provide(void *context, uint32_t tile_x, uint32_t tile_y, uint16_t *entry)
{
    const int layer = (int)(intptr_t)context, tx = (int)tile_x - kColumns, ty = (int)tile_y - s_cam[layer].rows;
    *entry = Tile(layer, tx, ty);
    if (!OtherRoom(tx >> 2, ty >> 2)) return kWsShadowExact;
    const uint16_t e = W(kRam_Tiles + 2 * ((unsigned)(ty & 3) * 4 + (unsigned)(tx & 3)));   /* block 0, what the game puts there itself */
    *entry = !layer ? e : (e & 0x3FF) < 384 ? e | 0x2000 : 0;
    return kWsShadowMarginOverride;
}

/* The camera of this picture. Work RAM can already be the next frame's, and an earthquake moves only the scroll, but a
 * world column always sits in tilemap column "x modulo 64" and a row in "y modulo 32", so the scroll says the rest. */
static void Camera(const Ppu *ppu, int layer)
{
    const int x = S(layer ? kRam_Bg2X : kRam_Bg1X), y = S(layer ? kRam_Bg2Y : kRam_Bg1Y);
    s_cam[layer].x = x + (((ppu->hScroll[layer] - x + 256) & 511) - 256);
    s_cam[layer].y = y + (((ppu->vScroll[layer] - y + 128) & 255) - 128);
    s_cam[layer].rows = s_cam[layer].y >> 3 > 760 ? -512 : 64;
}

/* ---- objects ---- */

static int s_hooks;       /* armed */
static int s_keep;        /* see WideKeepPieces */
static int s_side;        /* px the sides are wide while widescreen is on, else 0 */
static int s_npc_pass;    /* see WideNpcColumn */

/* A sprite's X has nine bits: too few once the sides are wide. The game works out sixteen before it keeps nine, so they
 * are noted there and matched to the sprites a picture shows. */
typedef struct { uint8_t n, lo[128], y[128], party[128]; int16_t x[128]; } Build;
static Build s_builds[8];
static unsigned s_build;
static struct { int now, before; } s_pieces;   /* sprites of the original width */

static int SideTiles(void) { return (s_side + 7) >> 3; }

/* The sprite belongs to someone of the party (objects 24 to 29): a shadow, ripple or mushroom goes where its owner does. */
static int OfParty(void)
{
    for (unsigned i = 48; i < 60; i += 2) {
        const uint16_t down = (uint16_t)(W(kRam_AnchorY) - W(kRam_ScreenY + i));
        if (W(kRam_EntityScript + i) != 0xFFFF && W(kRam_AnchorX) == W(kRam_ScreenX + i) && (down == 0 || down == 8 || down == 16)) return 1;
    }
    return 0;
}

/* $C0:8D44, X: where the sprite goes in the list, A: its X. The game drops a piece past x = 255 here. One that a side
 * shows is kept, by saying it is left of the screen: the nine bits are the same. */
uint32 WidePiece(CpuState *cpu, uint32 pc24)
{
    (void)pc24;
    const unsigned slot = (cpu->X - (W(kRam_OamEnd) - 512u)) >> 2;
    if (slot > 127) return 0;
    if (!slot) {
        s_build = (s_build + 1) & 7;
        s_builds[s_build].n = 0;
        s_pieces.before = s_pieces.now;
        s_pieces.now = 0;
    }
    const int x = (int16_t)cpu->A;
    Build *b = &s_builds[s_build];
    b->lo[slot] = (uint8_t)x;
    b->x[slot] = (int16_t)x;
    b->y[slot] = g_ram[kRam_PieceY];
    b->party[slot] = (uint8_t)OfParty();
    b->n = (uint8_t)(slot + 1);
    if (x >= -256 && x < 256) { s_pieces.now++; return 0; }
    const int left = s_pieces.before - s_pieces.now;   /* the console shows 128: those of the original picture come first */
    if (x >= 256 && x < 256 + s_side && (int)slot + (left > 0 ? left : 0) < 126) cpu->A |= 0xFF00;
    else b->n = (uint8_t)slot;                         /* dropped: the next piece gets this place, if there is one */
    return 0;
}

static const Build *BuildShown(const uint16_t *oam)
{
    for (unsigned k = 0; k < 8; k++) {
        const Build *b = &s_builds[(s_build - k) & 7];
        unsigned i = 0;
        while (i < b->n && oam[2 * i] == (b->lo[i] | b->y[i] << 8)) i++;
        if (b->n && i == b->n) return b;
    }
    return NULL;
}

/* Which sprites of a shown picture are the party's. */
int WideParty(const uint16_t *oam, uint8_t party[128])
{
    const Build *b = BuildShown(oam);
    if (!b) return 0;
    memcpy(party, b->party, b->n);
    return 1;
}

static void SpriteSides(int field)
{
    uint8_t rh[16] = {0}, lh[16] = {0};
    const Build *b = BuildShown(g_ppu->oam);
    for (unsigned s = 0; s < 128; s++) {
        const int x = (g_ppu->oam[2 * s] & 0xFF) | (g_ppu->highOam[s >> 2] >> ((s & 3) * 2) & 1) << 8;
        int t = b && s < b->n ? b->x[s] : x < 256 ? x : x - 512;
        const int half = g_ppu->highOam[s >> 2] >> ((s & 3) * 2 + 1) & 1 ? 8 : 4;   /* its middle decides which room it is in */
        if (field && (t < -16 || t > 255) && OtherRoom((s_cam[0].x + t + half) >> 5, (s_cam[0].y + (g_ppu->oam[2 * s] >> 8) + half) >> 5))
            t = (t & 511) - 1024;
        PpuWsSetOamFullX(g_ppu, s, (int16_t)t);
        if (t >= 128) rh[s >> 3] |= (uint8_t)(1u << (s & 7));
        else if (t > -512) lh[s >> 3] |= (uint8_t)(1u << (s & 7));
    }
    PpuWsEnableOamFullX(g_ppu, true);
    PpuWsSetOamRightHints(g_ppu, rh);
    PpuWsSetOamLeftHints(g_ppu, lh);
    g_ppu->wsOamMotionGraceOn = 0;
}

static uint32 To(uint32 pc24, unsigned pc) { return (pc24 & 0xFF0000u) | pc; }
static int Within(int x, int side) { return x >= -64 - side && x < 320 + side; }

/* $C0:DB49, A: an object's X on screen. Drawn from 64 px left of the screen to 64 px right of it. The four lists it
 * goes into hold 32 entries each; one that only a side shows leaves the last eight free. */
uint32 WideDrawn(CpuState *cpu, uint32 pc24)
{
    const int x = (int16_t)cpu->A;
    if (Within(x, 0) || !Within(x, s_side)) return 0;
    if (W(0x2504) >= 48 || W(0x2606) >= 48 || W(0x2708) >= 48 || W(0x280A) >= 48) return 0;
    return To(pc24, 0xDB53);
}

/* $C0:C6F3, A: the same, for "is this object still near the leader". When it is not, the game removes it. */
uint32 WideNear(CpuState *cpu, uint32 pc24) { return Within((int16_t)cpu->A, s_side) ? To(pc24, 0xC6FD) : 0; }

/* Room for more: 23 objects besides the party, 88 places for their graphics. What only a side shows must not take the
 * last of either from what the original game would make. */
static int RoomToSpare(void)
{
    int objects = 0, places = 0;
    for (unsigned i = 0; i < 23; i++) objects += W(kRam_EntityScript + 2 * i) == 0xFFFF;
    for (unsigned i = 0; i < 88; i++) places += !g_ram[kRam_SpriteTiles + i];
    return objects >= 8 && places >= 24;
}

/* $C0:2391, $1A: X on screen of a person about to be made. The game makes them up to 64 px outside the screen. */
uint32 WideNpcLimit(CpuState *cpu, uint32 pc24)
{
    const int x = S(cpu->D + 0x1A);
    return !Within(x, 0) && Within(x, s_side) && RoomToSpare() ? To(pc24, 0x23BD) : 0;
}

/* $C0:2581: a row of the map, from the column in $04, is searched for people; $C0:25BF, A = $04 again: 36 columns. */
uint32 WideNpcRowStart(CpuState *cpu, uint32 pc24)
{
    (void)pc24;
    const uint32_t at = cpu->D + 4;
    const uint16_t column = (uint16_t)(W(at) - SideTiles());
    g_ram[at] = (uint8_t)column;
    g_ram[at + 1] = (uint8_t)(column >> 8);
    return 0;
}
uint32 WideNpcRowEnd(CpuState *cpu, uint32 pc24) { (void)pc24; cpu->A = (uint16_t)(cpu->A + 2 * SideTiles()); return 0; }

/* $C0:15F4 and $C0:1647, A: the column about to be searched for people, just past the right or left edge. The column
 * past the side's edge is searched first, and then the original one: whoever the original game would make is made. */
uint32 WideNpcColumn(CpuState *cpu, uint32 pc24)
{
    if (s_npc_pass == 2) return 0;
    s_npc_pass = 1;
    cpu->A = (uint16_t)(cpu->A + ((pc24 & 0xFFFF) == 0x15F4 ? SideTiles() : -SideTiles()));
    return 0;
}
uint32 WideNpcColumnDone(CpuState *cpu, uint32 pc24)
{
    (void)cpu;
    s_npc_pass = s_npc_pass == 1 ? 2 : 0;
    return !s_npc_pass ? 0 : To(pc24, (pc24 & 0xFFFF) == 0x15F8 ? 0x15EA : 0x163E);
}

/* $C0:2A6B, A: first column of a row that may get enemies, in cells of 8x8 tiles; $C0:2B44, A: that cell, 5 to do. */
static int s_enemy_cells;
uint32 WideEnemyRow(CpuState *cpu, uint32 pc24)
{
    (void)pc24;
    const int side = RoomToSpare() ? SideTiles() : 0;
    cpu->A = (uint16_t)(cpu->A - side);
    s_enemy_cells = (2 * side + 7) >> 3;
    return 0;
}
uint32 WideEnemyRowEnd(CpuState *cpu, uint32 pc24) { (void)pc24; cpu->A = (uint16_t)(cpu->A + s_enemy_cells); return 0; }

/* $C0:2B55, A: the column of cells just past the right or left edge. */
uint32 WideEnemyColumn(CpuState *cpu, uint32 pc24)
{
    (void)pc24;
    if (RoomToSpare()) cpu->A = (uint16_t)(cpu->A + ((int16_t)(cpu->A - W(kRam_MapLeft)) > 0 ? SideTiles() : -SideTiles()));
    return 0;
}

/* The game keeps what is solid for 64 columns: 16 left of the screen to 41 right of its left edge for certain. Past
 * those its table holds the wrong place. The nearest place to `x`, `y` (px) with this index is the one meant. Returns
 * -1 when the game's own table is right. */
static int Solid(unsigned index, int x, int y)
{
    const int near_x = x >> 3, near_y = y >> 3, left = S(kRam_MapLeft);
    const int tx = near_x + ((((int)(index & 63) - near_x) + 32) & 63) - 32;
    const int ty = near_y + ((((int)(index >> 6 & 63) - near_y) + 32) & 63) - 32;
    if ((tx >= left - 16 && tx <= left + 41) || !World()) return -1;
    return Rom(0xD80000u + (W(kRam_BlockSolid + 2 * BlockAt(tx, ty)) + (unsigned)(ty & 3) * 4 + (unsigned)(tx & 3)));
}

/* LDA $E000,X in the tests that objects make; the 16-bit A is masked to its low byte by the next instruction. */
uint32 WideCollision(CpuState *cpu, uint32 pc24)
{
    const int solid = Solid(cpu->X, W(kRam_CheckedX), W(kRam_CheckedY));
    if (solid < 0) return 0;
    cpu->A = (uint16_t)solid;
    return To(pc24, (pc24 & 0xFFFF) + 3);
}

/* $C0:D035, AND $E000,X with eight bits: how far an object can walk. */
uint32 WideCollisionAhead(CpuState *cpu, uint32 pc24)
{
    const unsigned i = W(kRam_CurrentEntity) * 2u;
    const int solid = i < 60 ? Solid(cpu->X, W(kRam_EntityX + i), W(kRam_EntityY + i)) : -1;
    if (solid < 0) return 0;
    cpu->A = (uint16_t)((cpu->A & 0xFF00) | (cpu->A & solid & 0xFF));
    return To(pc24, 0xD038);
}

/* $C0:BAEB, $24: an object (times 2) that may ask for a way to the leader before a battle, $34: the search's area. It
 * is 56 tiles wide round the leader, and the original game has nobody outside. Such a one gets the game's own "no way". */
uint32 WidePathStart(CpuState *cpu, uint32 pc24)
{
    (void)pc24;
    const unsigned i = W(cpu->D + 0x24);
    if (i >= 60 || W(W(cpu->D + 0x34) + 0x78u) != 56 || W(kRam_PathState + i) != 0xFFFF) return 0;
    const int dx = (int16_t)(W(kRam_EntityX + i) - W(kRam_LeaderX));
    if (dx < -208 || dx > 208) { g_ram[kRam_PathState + i] = 1; g_ram[kRam_PathState + i + 1] = 0; }
    return 0;
}

static void Hooks(int side)
{
    static const uint16_t kPlaces[] = {
        0x8D44, 0xDB49, 0xC6F3, 0x2391, 0x2581, 0x25BF, 0x15F4, 0x15F8, 0x1647, 0x164B, 0x2A6B, 0x2B44, 0x2B55, 0xBAEB, 0xD035,
        0x553C, 0x5573, 0x55E2, 0x561A, 0x5670, 0x56A7, 0x5714, 0x574A,
    };
    s_side = side;
    if (!side == !s_hooks) return;
    s_hooks = side != 0;
    s_npc_pass = 0;
    for (unsigned i = 1; i < sizeof kPlaces / sizeof *kPlaces; i++) snes_mod_hook_arm(0xC00000u | kPlaces[i], s_hooks);
    snes_mod_hook_arm(0xC00000u | kPlaces[0], s_hooks || s_keep);
}

/* smooth.c wants WideParty in the original width too. The hook only notes things there. */
void WideKeepPieces(int on)
{
    if (s_keep == on) return;
    s_keep = on;
    snes_mod_hook_arm(0xC08D44, s_hooks || s_keep);
}

/* ---- the picture ---- */

static WsGuard *s_guard[2];
static struct { const char *show, *why; int side, misses[2]; } s_pic;

static void Open(const Ppu *ppu, int field, uint8_t closed)
{
    const int side = ppu->extraLeftRight;
    PpuSetExtraSideSpace(g_ppu, side, side, 0);
    PpuSetWidescreenLayerClamp(g_ppu, closed);
    SpriteSides(field);
    s_pic.side = side;
}

/* All 256 colours are the same: a flash, or the white between a defeat and the next map. */
static int OneColour(const Ppu *ppu)
{
    for (int i = 1; i < 256; i++) if (ppu->cgram[i] != ppu->cgram[0]) return 0;
    return 1;
}

static void Field(const Ppu *ppu, unsigned on)
{
    s_pic.show = "native";
    if (!World()) { s_pic.why = "no map in this ROM"; return; }
    /* A settled map has no cell that differs. After a defeat the game puts the next map together in full light, behind
     * white, and what is left of the last one must not be taken for something it drew into this one. */
    for (int i = 0; i < 2; i++) if (!s_guard[i] && !(s_guard[i] = WsGuardCreate(&(WsGuardConfig){1, 4, 1, false}))) return;
    Camera(ppu, 0);
    Camera(ppu, 1);
    const uint32_t scene = W(kRam_MapTiles) | (uint32_t)(s_cam[0].rows & 0xFFF) << 16;
    RoomsUpdate(ppu, scene);
    for (int layer = 0; layer < 2; layer++) {
        WsGuardStats st;
        const bool ok = WsGuardCheck(s_guard[layer], ppu, layer, (uint32_t)(s_cam[layer].x + kColumns * 8),
                                     (uint32_t)(s_cam[layer].y + s_cam[layer].rows * 8), scene, Provide, (void *)(intptr_t)layer);
        WsGuardGetStats(s_guard[layer], &st);
        s_pic.misses[layer] = st.misses;
        if (ok || !st.misses || !(on >> layer & 1)) continue;
        s_pic.why = "picture differs from the map";
        if (OneColour(ppu)) { s_pic.why = "one colour"; Open(ppu, 0, 0x0F); }
        return;
    }
    for (int layer = 0; layer < 2; layer++) {
        WsShadowSetWorld(layer, (uint32_t)(s_cam[layer].x + kColumns * 8), (uint32_t)(s_cam[layer].y + s_cam[layer].rows * 8));
        WsShadowSetScroll(layer, ppu->hScroll[layer], ppu->vScroll[layer]);
        WsShadowSetWorldProvider(layer, WsGuardProvide, s_guard[layer], false);
        WsShadowSetBlankTile(layer, -1);
    }
    WsShadowFrame(g_ppu);
    s_pic.show = "field";
    Open(ppu, 1, 0x0C);   /* BG3 is text */
}

/* Battles and the moving backgrounds behind the file and naming screens. The tilemap tells what a layer is: $7C text,
 * $5C and $0C background, $58 a second background or, in the four-colour mode and while one plays, a psychic effect. */
static void Battle(const Ppu *ppu, int mode)
{
    s_pic.show = "battle";
    if (g_ram[kRam_PsiFrames]) s_pic.why = "effect";
    if (mode == 0) {
        Open(ppu, 0, 0x03);
        PpuSetWidescreenBg3Widen(g_ppu, 1);
    } else {
        Open(ppu, 0, (uint8_t)(0x0C | (g_ram[kRam_PsiFrames] ? 1 : 0)));
    }
}

static void Policy(const Ppu *ppu)
{
    const unsigned on = ppu->screenEnabled[0] | ppu->screenEnabled[1], mode = ppu->bgmode & 7;
    const uint8_t *map = ppu->bgXsc;
    s_pic.show = "native";
    if ((ppu->inidisp & 0x80) || !(ppu->inidisp & 15)) s_pic.why = "black";
    else if (mode == 1 && map[0] == 0x39 && map[1] == 0x59) Field(ppu, on);
    else if (mode == 1 && map[0] == 0x58 && map[1] == 0x5C) Battle(ppu, 1);
    else if (mode == 0 && map[0] == 0x7C && map[2] == 0x5C) Battle(ppu, 0);
    else s_pic.why = "not a map or a battle";
}

/* The driver calls this after it has drawn a line. Once the first line decides to widen, it is drawn again. */
static void Observe(const Ppu *ppu, unsigned line, void *context)
{
    (void)context;
    if (line != kObserveLine) return;
    Policy(ppu);
    if (s_pic.side) ppu_renderRasterLine(g_ppu, (int)line);
}

/* For tests/check_widescreen.py. EBBR_WS_LOG=1: one line whenever what is shown changes. EBBR_WS_SHOTS=N: every Nth
 * picture as shown/FRAME.ppm. */
static void Shot(int width)
{
    static int step = -1;
    if (step < 0) { const char *e = getenv("EBBR_WS_SHOTS"); step = e ? atoi(e) : 0; }
    if (step <= 0 || snes_frame_counter % step) return;
    char name[64];
    snprintf(name, sizeof name, "shown/%06d.ppm", snes_frame_counter);
    FILE *f = fopen(name, "wb");
    if (!f) return;
    fprintf(stderr, "[shot] %d camera %d %d %s\n", snes_frame_counter, s_cam[0].x, s_cam[0].y, s_pic.show);
    fprintf(f, "P6\n%d 224\n255\n", width);
    for (int y = 0; y < 224; y++)
        for (int x = 0; x < width; x++) {
            const uint32_t c = ((const uint32_t *)&g_ppu->renderBuffer[(size_t)y * g_ppu->renderPitch])[x];
            const uint8_t rgb[3] = {(uint8_t)(c >> 16), (uint8_t)(c >> 8), (uint8_t)c};
            fwrite(rgb, 1, 3, f);
        }
    fclose(f);
}

static void Log(void)
{
    static int wanted = -1;
    static char last[96];
    char text[96];
    if (wanted < 0) { const char *e = getenv("EBBR_WS_LOG"); wanted = e && *e == '1'; }
    if (!wanted) return;
    snprintf(text, sizeof text, "%s %d%s%s", s_pic.show, s_pic.side, *s_pic.why ? " " : "", s_pic.why);
    const int big = s_pic.misses[0] > 40 || s_pic.misses[1] > 40;
    if (!strcmp(text, last) && !big) return;
    strcpy(last, text);
    fprintf(stderr, "[wide] frame %d: %s, camera %d,%d, cells that differ %d %d\n", snes_frame_counter, text, s_cam[0].x, s_cam[0].y,
            s_pic.misses[0], s_pic.misses[1]);
}

void WideDrawPpuFrame(void)
{
    if (!g_ppu || !s_set[kSet_Enabled] || !g_ppu->extraLeftRight) {
        Hooks(0);
        snes_beam_frame_driver_draw_ppu_frame();
        return;
    }
    Hooks(g_ppu->extraLeftRight);
    /* Frames nobody sees say nothing about the picture. */
    if (!PpuPixelsRequested() || !g_ppu->renderBuffer) { snes_beam_frame_driver_draw_ppu_frame(); return; }
    memset(&s_pic, 0, sizeof s_pic);
    s_pic.why = "";
    WsShadowReset();
    PpuSetExtraSideSpace(g_ppu, 0, 0, 0);
    PpuSetWidescreenBg3Widen(g_ppu, 0);
    PpuWsSetOamRightHints(g_ppu, NULL);
    PpuWsSetOamLeftHints(g_ppu, NULL);
    PpuWsEnableOamFullX(g_ppu, false);
    const size_t budget = g_ppu->extraLeftRight;
    for (int y = 0; y < 224; y++) {
        uint32_t *row = (uint32_t *)&g_ppu->renderBuffer[(size_t)y * g_ppu->renderPitch];
        memset(row, 0, sizeof *row * budget);
        memset(row + budget + 256, 0, sizeof *row * budget);
    }
    snes_beam_frame_driver_draw_ppu_frame_observed(Observe, NULL);
    Log();
    Shot(256 + 2 * (int)budget);
}
