/* What this port adds around the unchanged game: settings only. Nothing here reads or writes the running game's state. */
#include "port.h"

#include <stdlib.h>
#include <string.h>
#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#endif

#include "config.h"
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

/* Whatever a config.ini says, the picture and the game stay the original's. */
void PortAfterConfig(void)
{
    g_config.no_sprite_limits = false;   /* the console drops sprites past its limits, and so does this port */
    g_config.mode7.enabled = false;      /* the engine's own default redraws Mode 7 scenes in high resolution */
    g_config.shader = NULL;
    g_config.color_filter[0] = 0;
    g_config.linear_filtering = false;
    g_config.blur_borders = false;
    g_config.frame_blend = false;
    g_config.widescreen = false;
    g_config.retroachievements = false;
    g_config.run_ahead = 0;
    g_config.rewind_enabled = false;
    snes_rewind_set_defaults(0, g_config.rewind_depth, g_config.rewind_interval);
    /* "auto" means OpenGL here, as it did in 0.1.0, which also saved that word in players' config.ini. */
    if ((!g_config.renderer[0] && g_config.output_method == kOutputMethod_SDL) || !strcmp(g_config.renderer, "auto")) {
        g_config.renderer[0] = 0;
        g_config.output_method = kOutputMethod_OpenGL;
    }
    LockTo60Hz();
}
