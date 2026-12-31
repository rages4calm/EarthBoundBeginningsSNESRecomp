/* EarthBound Beginnings remake (EBBR) 1.2, unofficial native port: names the game to the shared desktop host.
 * The host (snesrecomp/runner/src/desktop) owns the window, sound, controllers, save states and crash reports. */
#include "host_main.h"
#include "config.h"
#include "controls_panel.h"
#include "game_rtl.h"
#include "port.h"
#include "smooth.h"
#include "widescreen.h"
#include "snesrecomp_rom_identity.h"  /* generated from rom_identity.txt */

#ifndef __ANDROID__
#define SDL_MAIN_HANDLED 1
#endif
#include "desktop/sdl_compat.h"
#include "playtest.h"
#ifdef __ANDROID__
#include "touch.h"
#endif

#ifndef SNES_GAME_VERSION
#define SNES_GAME_VERSION "dev"
#endif

/* Both editions can stand in one folder: each has its own saves, and Redux its own rom-redux.cfg (redux_paths.c). */
#ifdef EBBR_REDUX
#define EDITION_NAME "EarthBound Beginnings Redux"
#define EDITION_SAVES "saves-redux/save.srm"
#else
#define EDITION_NAME "EarthBound Beginnings remake (EBBR) 1.2"
#define EDITION_SAVES "saves/save.srm"
#endif

static void OnMachineReady(void)
{
    PortOnMachineReady();
#ifdef __ANDROID__
    TouchOnMachineReady();
#endif
#ifdef EBBR_PLAYTEST
    EbbrPlaytestStart();
#endif
}

static const SnesDesktopHostGame kGameHost = {
    .display_name        = EDITION_NAME,
    .window_title        = EDITION_NAME " - unofficial port",
    .region              = SNESRECOMP_ROM_REGION,
    .rom_file            = SNESRECOMP_ROM_FILE,
    .expected_sha256_hex = SNESRECOMP_ROM_EXPECTED_SHA256,
    .expected_crc32_hex  = SNESRECOMP_ROM_EXPECTED_CRC32,
    .game_id             = NULL,   /* no mods, ever */
    .build_version       = SNES_GAME_VERSION,
    .game_info           = &kGameInfo,
    .num_players         = 1,
    .sram_path           = EDITION_SAVES,
    .default_config_ini  = kPortDefaultConfig,
    .after_config        = PortAfterConfig,
    .on_machine_ready    = OnMachineReady,
    .settings_menu       = 1,
    /* The Controls page, without the message at the first starts: the port adds nothing to the game's picture. */
    .controls            = &(const SnesControlsTitle){.no_start_message = 1},
    .rewind_settings     = 1,
    .shader_supported    = 1,
    .native_widescreen   = 1,
    .widescreen_mod      = WideMod,
    .prepare_frame       = WidePrepareFrame,
    .motion_record       = SmoothRecord,
    .motion_game_bytes   = kSmoothBytes,
    .motion_capture      = SmoothCapture,
    .present_scale       = SmoothScale,
    .draw_frame_scaled   = SmoothDraw,
#ifdef EBBR_PLAYTEST
    .before_run_frame    = EbbrPlaytestBeforeFrame,
    .handle_event        = EbbrPlaytestEvent,
#endif
};

#undef main
#ifdef __ANDROID__
#define main SDL_main   /* SDLActivity looks for this name in the library */
#endif
int main(int argc, char **argv)
{
#ifdef __ANDROID__
    TouchOpenLog();
#endif
    static SnesConfigBinding bindings[kWideBindingCount + kSmoothBindingCount];
    WideBindings(bindings);
    SmoothBindings(bindings + kWideBindingCount);
    ConfigSetBindings(bindings, kWideBindingCount + kSmoothBindingCount);
    return snesrecomp_desktop_main(&kGameHost, argc, argv);
}
