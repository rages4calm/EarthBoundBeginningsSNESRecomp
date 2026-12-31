/* Android: the game's half of the touch controls. The buttons are launcher/android/java/TouchOverlay.java.
 *
 * In: the overlay sends one word of SNES buttons, which joins the controller and keyboard in the toolkit's android_host.c.
 * Settings, fast-forward, rewind and save states are sent as the key the player's config.ini has for them.
 * Out: one word that says which panel is open and whether a controller is there. Nothing here reads or writes the running game.
 *
 * Android may end an app at any time once it has left the screen, so the cartridge save is written as it leaves. */
#ifdef __ANDROID__
#include "touch.h"

#include <errno.h>
#include <jni.h>
#include <stdatomic.h>
#include <stdio.h>
#include <stdlib.h>
#include <sys/stat.h>
#include <unistd.h>

#include "common_rtl.h"
#include "config.h"
#include "controls_panel.h"
#include "host_main.h"
#include "snes_overlay_panel.h"
#include "snes_rewind.h"
#include "snes_savestate_menu.h"
#include "snes_settings_menu.h"
#include "desktop/android_host.h"
#include "desktop/host_api.h"
#include "desktop/sdl_compat.h"

/* As in TouchLayout.java. */
enum { kPlaying = 0, kPanel = 1, kStates = 2 };
enum { kController = 0x100, kReady = 0x200, kRewindOn = 0x400, kSlotUsed = 0x800 };
enum { kSettings = 0, kTurbo, kRewind, kSaveStates, kBound, kBack = kBound, kCommands };

static const struct { int command; const char *name, *key; } kHotkeys[kBound] = {
    {kKeys_SettingsMenu, "SettingsMenu", "Escape"}, {kKeys_Turbo, "Turbo", "Tab"},
    {kKeys_Rewind, "Rewind", "F8"}, {kKeys_SaveStateMenu, "SaveStateMenu", "F7"},
};
static const SDL_Keymod kMods[] = {SDL_KMOD_NONE, SDL_KMOD_LSHIFT, SDL_KMOD_LCTRL, SDL_KMOD_LALT};

static _Atomic uint32_t s_state;
static _Atomic int s_ran;   /* a frame has run, so the save has been read: before that, writing it would empty the file */
static _Atomic int s_key[kCommands] = {[kBack] = SDLK_ESCAPE}, s_mod[kCommands];

/* What the game prints goes nowhere on Android, so it goes to a file. Only the last run's. */
void TouchOpenLog(void)
{
    const char *folder = getenv("SNESRECOMP_DATA_DIR");
    char path[1024];
    if (!folder || snprintf(path, sizeof path, "%s/logs", folder) >= (int)sizeof path) return;
    if (mkdir(path, 0700) != 0 && errno != EEXIST) return;
    if (snprintf(path, sizeof path, "%s/logs/last-game.log", folder) >= (int)sizeof path) return;
    if (freopen(path, "w", stdout)) dup2(fileno(stdout), fileno(stderr));
}

static int FindKey(int i)
{
    for (size_t m = 0; m < sizeof kMods / sizeof *kMods; m++) {
        for (int k = 1; k < 127; k++)
            if (FindCmdForSdlKey((SDL_Keycode)k, kMods[m]) == kHotkeys[i].command) { atomic_store(&s_mod[i], (int)kMods[m]); return k; }
        for (int scan = 1; scan < 256; scan++) {
            const SDL_Keycode k = (SDL_Keycode)(scan | SDLK_SCANCODE_MASK);
            if (FindCmdForSdlKey(k, kMods[m]) == kHotkeys[i].command) { atomic_store(&s_mod[i], (int)kMods[m]); return (int)k; }
        }
    }
    return 0;
}

/* The Controls page can change a key or take it away. Without a key the button on the screen would be dead, and with it
 * the only way to the settings on a phone, so a missing one gets its default back. */
static void ReadKeys(void)
{
    static int given[kBound];
    for (int i = 0; i < kBound; i++) {
        const int now = atomic_load(&s_key[i]);
        if (now && FindCmdForSdlKey((SDL_Keycode)now, (SDL_Keymod)atomic_load(&s_mod[i])) == kHotkeys[i].command) continue;
        int key = FindKey(i);
        if (!key && !given[i]) {
            given[i] = 1;
            if (snesrecomp_desktop_config_set("KeyMap", kHotkeys[i].name, kHotkeys[i].key) >= 0) {
                ConfigReloadKeyMap(snesrecomp_desktop_config_path());
                key = FindKey(i);
            }
        } else if (key) given[i] = 0;
        atomic_store(&s_key[i], key);
    }
}

static bool OnAppEvent(void *ud, SDL_Event *e)
{
    (void)ud;
    if (e->type == SDL_EVENT_WILL_ENTER_BACKGROUND || e->type == SDL_EVENT_TERMINATING) {
        snesrecomp_android_input(0);
        if (atomic_load(&s_ran)) RtlWriteSram();
        fflush(stdout);
        fflush(stderr);
    }
    return true;
}

void TouchOnMachineReady(void)
{
    ReadKeys();
    SDL_AddEventWatch(OnAppEvent, NULL);
    atomic_store(&s_state, kReady);
}

void TouchAfterFrame(void)
{
    static unsigned frames;
    atomic_store(&s_ran, 1);
    atomic_store(&s_state, kReady | (SDL_HasGamepad() ? kController : 0) | (g_config.rewind_enabled ? kRewindOn : 0));
    if (++frames % 60) return;
    ReadKeys();
    fflush(stdout);
    fflush(stderr);
}

#define JAVA(ret, name) JNIEXPORT ret JNICALL Java_org_earthboundbeginnings_port_GameActivity_##name

JAVA(void, nativeButtons)(JNIEnv *env, jclass cls, jint buttons)
{
    (void)env; (void)cls;
    snesrecomp_android_input((uint32_t)buttons);
}

JAVA(void, nativeCommand)(JNIEnv *env, jclass cls, jint which, jboolean down)
{
    static int held[kCommands], held_mod[kCommands];   /* only Android's own thread comes here */
    (void)env; (void)cls;
    if (which < 0 || which >= kCommands || !g_window) return;
    if (down) { held[which] = atomic_load(&s_key[which]); held_mod[which] = atomic_load(&s_mod[which]); }
    if (!held[which]) return;
    SDL_Event e;
    SDL_zero(e);
    e.type = down ? SDL_EVENT_KEY_DOWN : SDL_EVENT_KEY_UP;
    e.key.timestamp = SDL_GetTicksNS();
    e.key.windowID = SDL_GetWindowID(g_window);
    e.key.key = (SDL_Keycode)held[which];
    e.key.scancode = SDL_GetScancodeFromKey(e.key.key, NULL);
    e.key.mod = (SDL_Keymod)held_mod[which];
    e.key.down = down;
    SDL_PushEvent(&e);
    if (!down) held[which] = 0;
}

/* Whether the save-state menu's chosen slot holds a state: loading it, or saving over it, takes two taps. */
static bool SlotUsed(void)
{
    char path[RTL_SAVE_PATH_MAX];
    struct stat file;
    RtlSaveSlotPath(snes_savestate_menu_selected(), path, sizeof path);
    return path[0] && stat(path, &file) == 0 && file.st_size > 0;
}

/* While a panel is open the game thread stays in the panel's own loop and publishes nothing, so this asks. */
JAVA(jint, nativeState)(JNIEnv *env, jclass cls)
{
    (void)env; (void)cls;
    const uint32_t s = atomic_load(&s_state);
    if (!(s & kReady)) return 0;
    if (snes_savestate_menu_is_open()) return (jint)(s | kStates | (SlotUsed() ? kSlotUsed : 0));
    return (jint)(s | (snes_settings_menu_is_open() || snes_rewind_is_open() ||
        snes_controls_panel_is_open() || snes_overlay_panel_active() >= 0 ? kPanel : kPlaying));
}

/* The game waits while the overlay's own menu is open or buttons are being moved. */
JAVA(void, nativePause)(JNIEnv *env, jclass cls, jboolean paused)
{
    (void)env; (void)cls;
    snesrecomp_android_pause(paused);
}

JAVA(void, nativeStop)(JNIEnv *env, jclass cls)
{
    (void)env; (void)cls;
    snesrecomp_android_quit();
}
#endif
