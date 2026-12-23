# Launcher

The Companion Launcher, in `launcher/`. It has only what is needed to play.

| Page | State |
|---|---|
| Play, Game | Takes the player's patched EBBR 1.2 file, checked by SHA-256. A wrong file is explained: the patch itself, the unpatched ROM, another version |
| Display, Sound | Fullscreen, window size, whole-number scaling, vertical sync, sound on or off, volume. Shared with the game's `config.ini` |
| Saves | Backed up before each session, and restorable |
| Credits | Every name on EBBR's site, with buttons to the site and its credits page |
| Controller and keyboard setup | Not made yet. The game's own defaults and `config.ini` work |
| Updates | Not made yet |
| Patching the ROM in the launcher | Not made. The owner decides first. EBBR's site patches in the browser |

**Credits.** `launcher/EbbrCredits.cs` holds the names, checked line for line against the saved pages of
<https://ebbr.neocities.org>. "Testers" is left out because the site itself hides that section. Check the list again
for every new EBBR version.

**The Credits page is not in the shared Companion Launcher.** Its Windows version builds pages only from settings. The
page was added in a private copy of 0.17.1; the packages in `launcher/packages` (0.18.0-credits.1) come from it, and
`launcher/packages/credits-page.patch` is the whole change. Once the shared launcher has it, use its packages instead
and delete that folder.

    cd launcher && dotnet build -c Release
    cd launcher/tests && dotnet run -c Release       hidden, opens no browser
    python -B tools/play_copy.py                     also puts the launcher beside the owner's copy

The tests can also use `EBBR_ROM`, `EBBR_CLEAN_ROM`, `EBBR_SITE` (saved site pages) and `EBBR_SHOTS` (pictures of the pages).
