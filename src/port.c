/* What this port adds around the unchanged game. Nothing here reads or writes the running game's state, except that
 * the save memory is copied to disk after the game has written it. */
#include "port.h"

#include <stdint.h>
#include <stdio.h>
#include <string.h>

#include "common_rtl.h"
#include "config.h"
#include "snes_osd.h"
#include "snes_rewind.h"

/* Written once, when the player has no config.ini. Turbo, Rewind and the renderer switch have no key. */
const char kPortDefaultConfig[] =
    "[General]\n"
    "Autosave = 0\n"
    "DisableFrameDelay = 0\n"
    "\n"
    "[Graphics]\n"
    "WindowSize = Auto\n"
    "# 0 = window, 1 = fullscreen\n"
    "Fullscreen = 0\n"
    "WindowScale = 3\n"
    "NewRenderer = 1\n"
    "IgnoreAspectRatio = 0\n"
    "\n"
    "[Sound]\n"
    "EnableAudio = 1\n"
    "Volume = 100\n"
    "AudioFreq = 32040\n"
    "AudioChannels = 2\n"
    "AudioSamples = 512\n"
    "\n"
    "[KeyMap]\n"
    "KeyMapVersion = 2\n"
    "Fullscreen = Alt+Return\n"
    "Reset = Ctrl+r\n"
    "Pause = Shift+p\n"
    "PauseDimmed = p\n"
    "WindowBigger = Ctrl+Up\n"
    "WindowSmaller = Ctrl+Down\n"
    "VolumeUp = Keypad +\n"
    "VolumeDown = Keypad -\n"
    "SaveStateMenu = F7\n"
    "Load =      F1,     F2,     F3,     F4\n"
    "Save = Shift+F1,Shift+F2,Shift+F3,Shift+F4\n"
    "Turbo = None\n"
    "Rewind = None\n"
    "ToggleRenderer = None\n"
    "ToggleWidescreen = None\n"
    "DisplayPerf = None\n"
    "\n"
    "[GamepadMap]\n"
    "EnableGamepad1 = true\n"
    "EnableGamepad2 = true\n"
    "# Up, Down, Left, Right, Select, Start, A, B, X, Y, L, R\n"
    "Controls =   DpadUp, DpadDown, DpadLeft, DpadRight, Back, Start, B, A, Y, X, Lb, Rb\n"
    "ControlsP2 = DpadUp, DpadDown, DpadLeft, DpadRight, Back, Start, B, A, Y, X, Lb, Rb\n";

/* Whatever a config.ini says, the picture and the game stay the original's. */
void PortAfterConfig(void)
{
    g_config.no_sprite_limits = false;   /* the console drops sprites past its limits, and so does this port */
    g_config.frame_blend = false;
    g_config.widescreen = false;
    g_config.retroachievements = false;
    g_config.rewind_enabled = false;
    snes_rewind_set_defaults(0, g_config.rewind_depth, g_config.rewind_interval);
}

/* The host writes the battery save only on a clean exit. Write it once the game has finished changing it: a save goes
 * out half a second after its last byte, so a crash or a power cut cannot take it. RtlTryWriteSram writes a new file,
 * keeps the old one as .bak, then swaps. */
enum { kSettleFrames = 30, kSramMax = 0x2000 };
static uint8_t s_seen[kSramMax];    /* the save memory one frame ago */
static uint8_t s_saved[kSramMax];   /* as last written, read or loaded */
static size_t s_size;               /* 0: not started */
static int s_still;                 /* frames since the last change */

static void Baseline(void)
{
    s_size = g_sram && g_sram_size > 0 && g_sram_size <= kSramMax ? (size_t)g_sram_size : 0;
    memcpy(s_seen, g_sram, s_size);
    memcpy(s_saved, g_sram, s_size);
    s_still = 0;
}

void PortOnMachineReady(void) { Baseline(); }

/* A save state brings its own save memory. It goes to disk with the next save the game makes, or on exit. */
void PortOnStateLoaded(int source) { (void)source; Baseline(); }

void PortAfterFrame(void)
{
    if (!s_size || RtlSpeculativeFrame()) return;
    if (memcmp(s_seen, g_sram, s_size) != 0) {
        memcpy(s_seen, g_sram, s_size);
        s_still = 0;
        return;
    }
    if (s_still < kSettleFrames) s_still++;
    if (s_still != kSettleFrames || memcmp(s_saved, g_sram, s_size) == 0) return;
    if (RtlTryWriteSram()) {
        memcpy(s_saved, g_sram, s_size);
    } else {
        snes_osd_push("The save could not be written to disk. Trying again.", 6000);
        s_still = -600;   /* about ten seconds */
    }
}
