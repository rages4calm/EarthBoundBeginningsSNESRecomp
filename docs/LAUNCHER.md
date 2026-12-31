# Launcher

The Companion Launcher, in `launcher/`. It has only what is needed to play, for both editions.

| Page | State |
|---|---|
| Edition | Picked in the list at the top right, on every page: EBBR 1.2 or Redux. The launcher opens on the one used last |
| Play, Game | Takes the player's own patched file for that edition, checked by SHA-256. A wrong file is explained: the other edition, EarthBound without a patch, a 512-byte header, the patch itself, another version |
| Display | Fullscreen, window size, widescreen and its shape, smooth walking, no slowdown, shader, whole-number scaling, vertical sync |
| Sound | On or off, volume |
| Speed and rewind | Fast-forward speed, rewind and its length |
| Keyboard | The key for each SNES button |
| Hotkeys | Every hotkey in `docs/CONTROLS.md`, the four save and four load slots, and screenshot |
| Input | Controller on or off, keyboard on or off, and the button pairs that open the settings and rewind |
| Controller | The button for each SNES button, the stick's deadzone, and extra buttons for fast-forward, rewind, settings, the save-state menu, and saving and loading slot 1 |
| Saves | Backed up before each session, and restorable. Each edition has its own |
| Credits | Every name on EBBR's site, with buttons to the site and its credits page, and ShadowOne333 for Redux |
| Updates | Looks for a new version on GitHub, shows what is new, and installs it after a click. **Check for updates** is on every page |
| Patching the ROM in the launcher | Not made. The owner decides first. EBBR's site patches EBBR 1.2 in the browser |

**Editions.** `launcher/Edition.cs` lists both, each with its program, checksum, `rom.cfg`, save folder and backup folder.
To the shared launcher an edition is a profile. EBBR 1.2 keeps the IDs it had before there were two, so a ROM file chosen
in 0.1.1 is still chosen. The edition used last is in `edition.txt`, beside the launcher's own settings. If one program is
missing, the launcher says so and the other edition still plays.

**Settings.** `launcher/NativeConfig.cs` lists every row and its `config.ini` key. Both editions share that file. Only
changed keys are written; everything else in the file stays. Widescreen, the shader and rewind start off. Smooth walking
and no slowdown start on; smooth walking is greyed out while a shader is chosen. The shader list
is what is in `assets/shaders` beside the game. `launcher/config.default.ini` must equal `kPortDefaultConfig` in
`src/port.c`; a test compares them. A file from 0.1.1 gets the fast-forward and rewind keys with the first change here,
the same way the game itself does it.

**Keys.** They are rows in `launcher/NativeConfig.cs` too: hotkeys go to `[KeyMap]` in `config.ini`, playing keys to
`[player1]` in `keybinds.ini`. Both editions share both files. A key used twice is pointed out on both rows, also across
the two pages, but not refused. The game cannot read `,` or `#` as a hotkey, so those are refused. A second key set by hand
in the file stays, and its row mentions it. Each page has a button that brings its default keys back.

**Controller.** `launcher/GameAdapter.Controller.cs` fills the shared launcher's own page and writes `[GamepadMap]` and the
deadzone. `config.ini` decides: buttons edited there by hand show up in the launcher. Select + R for the save-state menu
is fixed in the game. The page needs an `SDL3.dll` beside the game to see a plugged-in controller. The game has SDL3 built
in, so there is none yet: buttons are picked from the lists instead of pressed.

**Updates.** The shared launcher does the work; `launcher/GameAdapter.cs` only says where the releases are and what the zip
is called (`earthbound-beginnings-VERSION-windows-x64.zip`, from `tools/package_release.py`; a test compares the two).
- It looks once when it starts, which can be switched off on the page. Nothing is downloaded before the player clicks.
- A download whose SHA-256 is not the published one is refused.
- The new version goes in its own folder beside the old one. The old folder stays as it was.
- Every file a release does not ship is copied along: both editions' saves, `config.ini`, `keybinds.ini`, `rom.cfg`,
  screenshots, and anything the player put there. **So a release must never ship a file players change.**
- Programs of the old version stay behind, and the new version's own files are never replaced.
- It waits while the game is open. Shortcuts to the old launcher open the new one.
- The chosen game files stay chosen. One that was in a deleted old folder is found in the new folder.
- 0.2.0 and older have no updater: those players download one more time by hand.

**Credits.** `launcher/EbbrCredits.cs` holds the names, checked line for line against the saved pages of
<https://ebbr.neocities.org>. "Testers" is left out because the site itself hides that section. Check the list again
for every new EBBR version. For Redux only ShadowOne333 is known to us; add no name without a source.

**Linux.** `launcher/desktop/` is the same launcher on the shared launcher's Avalonia window. It compiles every file of
`launcher/` but `Program.cs`. `launcher/HostPlatform.cs` holds what differs: file names, how it asks a question, and how it
sees that the game is open. Its updates take `earthbound-beginnings-VERSION-linux-x64.zip` (`docs/LINUX.md`).

**Android.** `launcher/android/` is the same again, as an app (`docs/ANDROID.md`). `launcher/HostPlatform.Mobile.cs` has what differs there:
no rows for windows and keyboards, and two buttons on the Game page, for the saves in the Files app and a problem report. Each edition
is a library of its own, in a process of its own. Shared launcher 0.20.4 saves a file picked with **Browse** on the Game page when the
page is left; 0.20.5 saves it at once.

The packages of the shared Companion Launcher, 0.20.4, come from the sibling folder `CompanionLauncher/packages`.

    cd launcher && dotnet build -c Release
    cd launcher/tests && dotnet run -c Release       hidden, opens no browser
    cd launcher/tests/desktop && dotnet run -c Release   the Linux launcher's pages, also hidden and also on Windows
    cd launcher/tests/phone && dotnet run -c Release     the Android launcher's pages, also hidden and on a computer
    python -B tools/play_copy.py                     also puts the launcher beside the owner's copy

The tests can also use `EBBR_ROM`, `EBBR_REDUX_ROM`, `EBBR_CLEAN_ROM`, `EBBR_SITE` (saved site pages), `EBBR_SHOTS`
(pictures of the pages) and `EBBR_LIVE_FEED=1` (reads the published releases on GitHub). All other update tests use
made-up releases in a temporary folder, through `EBBR_UPDATE_FEED`. Without them those checks are skipped, and the output says which.
