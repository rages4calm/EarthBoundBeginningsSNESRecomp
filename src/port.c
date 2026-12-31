/* What this port adds around the unchanged game: settings, rewind, fast-forward and shaders. Every one starts off (a key
 * does nothing until it is pressed), and nothing here reads or writes the running game's state. Widescreen: widescreen.c */
#include "port.h"

#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#endif

#include "config.h"
#include "host_main.h"
#include "snes_osd.h"
#include "snes_rewind.h"
#include "snes_savestate_menu.h"
#include "snes_settings_menu.h"
#include "smooth.h"
#include "widescreen.h"

/* Written once, when the player has no config.ini. */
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
    "SettingsMenu = Escape\n"
    "# Fast-forward, while held\n"
    "Turbo = Tab\n"
    "# Only when [Rewind] Enabled = 1\n"
    "Rewind = F8\n"
    "Screenshot = PrintScreen\n"
    "ToggleRenderer = None\n"
    "ToggleWidescreen = None\n"
    "DisplayPerf = None\n"
    "\n"
    "[Rewind]\n"
    "Enabled = 0\n"
    "Depth = 60\n"
    "Interval = 6\n"
    "\n"
    "[Widescreen]\n"
    "Enabled = 0\n"
    "Shape = fit\n"
    "\n"
    "[Scrolling]\n"
    "Smooth = 1\n"
    "NoSlowdown = 1\n"
    "\n"
    "[GamepadMap]\n"
    "EnableGamepad1 = true\n"
    "EnableGamepad2 = true\n"
    "# Up, Down, Left, Right, Select, Start, A, B, X, Y, L, R\n"
    "Controls =   DpadUp, DpadDown, DpadLeft, DpadRight, Back, Start, B, A, Y, X, Lb, Rb\n"
    "ControlsP2 = DpadUp, DpadDown, DpadLeft, DpadRight, Back, Start, B, A, Y, X, Lb, Rb\n";

/* On a 60 Hz screen each frame stays for exactly one refresh, which is steadier than the engine's timer. The game runs the
 * same frames either way. On other screens the lock cannot help and the timer stays. A FramePacing line in config.ini, or
 * vertical sync switched off in the launcher, comes first. Set through the environment: a value put in g_config would be
 * written into the player's config.ini. */
static void LockTo60Hz(void)
{
#ifdef _WIN32
    DEVMODEW screen = { .dmSize = sizeof(screen) };
    const char *set = getenv("SNESRECOMP_FRAME_PACING");
    if ((!set || !*set) && g_config.frame_pacing == kSnesFramePacing_Auto && g_config.vsync == kSnesVSync_On &&
        EnumDisplaySettingsW(NULL, ENUM_CURRENT_SETTINGS, &screen) &&
        (screen.dmDisplayFrequency == 59 || screen.dmDisplayFrequency == 60))
        _putenv_s("SNESRECOMP_FRAME_PACING", "lock");
#endif
}

/* Rewind is off in a config.ini without a [Rewind] section; the engine's own default is on. Up to 0.1.1 the first start wrote
 * "Turbo = None" and "Rewind = None" into such a file, because this port had neither. It gets the keys once; a None written
 * later is the player's own. */
static void ReadOldFile(void)
{
    static const char *const kLines[][2] = {{"\nTurbo = None", "\nTurbo = Tab "}, {"\nRewind = None", "\nRewind = F8  "}};
    const char *path = snesrecomp_desktop_config_path();
    char text[32768] = "";
    FILE *f = fopen(path, "rb");
    size_t n = 0;
    if (f) { n = fread(text, 1, sizeof text - 1, f); fclose(f); }
    if (strstr(text, "[Rewind]")) return;
    g_config.rewind_enabled = false;
    if (n == sizeof text - 1) return;
    int changed = 0;
    for (int i = 0; i < 2; i++) {
        char *at = strstr(text, kLines[i][0]);
        if (!at) continue;
        memcpy(at, kLines[i][1], strlen(kLines[i][1]));   /* the same length */
        changed = 1;
    }
    if (!changed || !(f = fopen(path, "r+b"))) return;
    fwrite(text, 1, n, f);
    fclose(f);
    snesrecomp_desktop_config_set("Rewind", "Enabled", "0");
    ConfigReloadKeyMap(path);
}

/* The console's picture and rules, whatever a config.ini says. What the player may choose is left as it is. */
void PortAfterConfig(void)
{
    g_config.no_sprite_limits = false;   /* the console drops sprites past its limits, and so does this port */
    g_config.mode7.enabled = false;      /* the engine's own default redraws Mode 7 scenes in high resolution */
    g_config.color_filter[0] = 0;
    g_config.linear_filtering = false;
    g_config.blur_borders = false;
    g_config.frame_blend = false;
    g_config.retroachievements = false;
    g_config.run_ahead = 0;
    ReadOldFile();
#ifndef __ANDROID__   /* there SDL draws, and the toolkit switches to OpenGL ES itself for a shader */
    /* "auto" means OpenGL here, as it did in 0.1.0, which also saved that word in players' config.ini. */
    if ((!g_config.renderer[0] && g_config.output_method == kOutputMethod_SDL) || !strcmp(g_config.renderer, "auto")) {
        g_config.renderer[0] = 0;
        g_config.output_method = kOutputMethod_OpenGL;
    }
#endif
    LockTo60Hz();
    WideAfterConfig();
}

/* ---- rows in the in-game settings (Esc, or Select + L). The launcher writes the same keys. ---- */

static int Number(const char *section, const char *key, int fallback)
{
    char text[32];
    return snesrecomp_desktop_config_get(section, key, text, sizeof text) && text[0] ? atoi(text) : fallback;
}

static void Put(const char *section, const char *key, int value)
{
    char text[16];
    snprintf(text, sizeof text, "%d", value);
    if (snesrecomp_desktop_config_set(section, key, text) < 0) snes_osd_push("Setting could not be saved", 4000);
}

static const int kDepths[] = {60, 120, 240};   /* one picture every 6 frames */
static const char *const kDepthNames[] = {"6 SECONDS", "12 SECONDS", "24 SECONDS"};
static const int kSpeeds[] = {0, 2, 3, 4, 6, 8};
static const char *const kSpeedNames[] = {"NO LIMIT", "2X", "3X", "4X", "6X", "8X"};
enum { kDepthCount = 3, kSpeedCount = 6 };

#ifdef __ANDROID__
#define TURBO_HELP "How fast the game runs with the fast-forward button on the screen."
#define REWIND_HELP "Step back a few seconds: Rewind in the menu behind the three dots. Uses more memory."
#else
#define TURBO_HELP "How fast the game runs while you hold the fast-forward key: Tab, unless you changed it."
#define REWIND_HELP "Step back a few seconds with the rewind key (F8, unless you changed it) or Select + right stick. Uses more memory."
#endif

static int RewindGet(void *ud) { (void)ud; return g_config.rewind_enabled; }

/* The history is started afresh. */
static void RewindApply(void)
{
    snes_rewind_set_defaults(g_config.rewind_enabled, g_config.rewind_depth, g_config.rewind_interval);
    snes_rewind_shutdown();
    snes_rewind_configure();
}

static void RewindSet(void *ud, int on) { (void)ud; Put("Rewind", "Enabled", on != 0); RewindApply(); }
static int RewindOff(void *ud) { return !RewindGet(ud); }
static int DepthGet(void *ud) { (void)ud; const int d = Number("Rewind", "Depth", 60); return d >= 240 ? 2 : d >= 120; }

static void DepthSet(void *ud, int i)
{
    (void)ud;
    if (i < 0 || i >= kDepthCount) return;
    Put("Rewind", "Depth", kDepths[i]);
    RewindApply();
}

static int SpeedGet(void *ud)
{
    (void)ud;
    int best = 0;
    for (int i = 1; i < kSpeedCount; i++) if (snesrecomp_desktop_turbo_speed() >= kSpeeds[i]) best = i;
    return best;
}

static void SpeedSet(void *ud, int i) { (void)ud; if (i >= 0 && i < kSpeedCount) Put("General", "TurboSpeed", kSpeeds[i]); }

void PortOnMachineReady(void)
{
    /* One wrong press in the save-state menu must not cost anyone their progress. F1 to F4 and Shift+F1 to F4 never ask. */
    snes_savestate_menu_set_confirm(1);
    static const SnesSettingItem kRows[] = {
        {.kind = kSnesSetting_Header, .label = "SPEED AND REWIND"},
        {.kind = kSnesSetting_Choice, .label = "FAST-FORWARD SPEED", .get = SpeedGet, .set = SpeedSet, .choices = kSpeedNames, .count = kSpeedCount,
         .help = TURBO_HELP},
        {.kind = kSnesSetting_Toggle, .label = "REWIND", .get = RewindGet, .set = RewindSet,
         .help = REWIND_HELP},
        {.kind = kSnesSetting_Choice, .label = "REWIND LENGTH", .indent = 1, .get = DepthGet, .set = DepthSet, .choices = kDepthNames, .count = kDepthCount,
         .dimmed = RewindOff, .help = "How far back you can go. Longer uses more memory."},
        {.kind = kSnesSetting_Header, .label = "WALKING"},
    };
    for (unsigned i = 0; i < sizeof kRows / sizeof *kRows; i++) snes_settings_menu_add(&kRows[i]);
    SmoothAddSetting();
}
