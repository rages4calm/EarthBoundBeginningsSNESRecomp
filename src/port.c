/* What this port adds around the unchanged game: settings only. Nothing here reads or writes the running game's state. */
#include "port.h"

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
