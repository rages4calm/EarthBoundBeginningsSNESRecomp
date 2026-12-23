/* EarthBound Beginnings remake (EBBR) 1.2, unofficial native port: names the game to the shared desktop host.
 * The host (snesrecomp/runner/src/desktop) owns the window, sound, controllers, save states and crash reports. */
#include "host_main.h"
#include "game_rtl.h"
#include "port.h"
#include "snesrecomp_rom_identity.h"  /* generated from rom_identity.txt */

#define SDL_MAIN_HANDLED 1
#include "desktop/sdl_compat.h"
#include "playtest.h"

#ifndef SNES_GAME_VERSION
#define SNES_GAME_VERSION "dev"
#endif

static void AfterRunFrame(const SnesDesktopHostFrameStats *stats)
{
    (void)stats;
    PortAfterFrame();
}

static void MachineReady(void)
{
    PortOnMachineReady();
#ifdef EBBR_PLAYTEST
    EbbrPlaytestStart();
#endif
}

static const SnesDesktopHostGame kGameHost = {
    .display_name        = "EarthBound Beginnings remake (EBBR) 1.2",
    .window_title        = "EarthBound Beginnings remake (EBBR) 1.2 - unofficial port",
    .region              = SNESRECOMP_ROM_REGION,
    .rom_file            = SNESRECOMP_ROM_FILE,
    .expected_sha256_hex = SNESRECOMP_ROM_EXPECTED_SHA256,
    .expected_crc32_hex  = SNESRECOMP_ROM_EXPECTED_CRC32,
    .game_id             = NULL,   /* no mods, ever */
    .build_version       = SNES_GAME_VERSION,
    .game_info           = &kGameInfo,
    .num_players         = 1,
    .sram_path           = "saves/save.srm",
    .default_config_ini  = kPortDefaultConfig,
    .after_config        = PortAfterConfig,
    .on_machine_ready    = MachineReady,
    .after_run_frame     = AfterRunFrame,
    .on_state_loaded     = PortOnStateLoaded,
#ifdef EBBR_PLAYTEST
    .before_run_frame    = EbbrPlaytestBeforeFrame,
    .handle_event        = EbbrPlaytestEvent,
#endif
};

#undef main
int main(int argc, char **argv)
{
    return snesrecomp_desktop_main(&kGameHost, argc, argv);
}
