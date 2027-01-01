# Linux and Steam Deck

EBBR 1.2, Mother Remake Redux and the launcher, as on Windows. You need your own patched game file, exactly as on Windows. Nothing of
the game is included.

**It is new, and nobody has played it on a real Linux PC or a Steam Deck yet.** It was made on Windows. What was checked and
what was not is at the end of this page. Please [say what you find](https://github.com/rages4calm/EarthBoundBeginningsSNESRecomp/issues), good or bad.

It is for 64-bit PCs with a distribution from about 2020 or newer. Take one of the two files; both hold the same:

- **`earthbound-beginnings-VERSION-linux-x86_64.AppImage`**, one file. Mark it executable (file manager, *Properties*, or
  `chmod +x`) and open it. If it says that FUSE is missing, start it with `--appimage-extract-and-run` behind its name.
- **`earthbound-beginnings-VERSION-linux-x64.zip`**, a folder. Unzip it anywhere you can write to and open
  **EarthBound Beginnings Launcher**.

Nothing has to be installed first: .NET, SDL and everything else is inside.

## Where your saves are

| You use | Saves, settings, screenshots |
|---|---|
| The AppImage | `~/.local/share/earthbound-beginnings-recomp` |
| The zip | the unzipped folder itself, as on Windows |
| RecompLauncher | the folder RecompLauncher keeps for the game |

`saves` holds EBBR 1.2's saves and `saves-redux` those of Mother Remake Redux. The launcher's own choices and its backups of your saves are in
`~/.local/share/CompanionGames/earthbound-beginnings-ebbr` (in RecompLauncher: in its folder too). If your system sets
`XDG_DATA_HOME`, that folder is used in place of `~/.local/share`.

The first time, the AppImage puts the game into the folder above. A newer AppImage updates that folder and keeps your files.
Deleting the AppImage does not delete them.

**Updates.** The launcher looks for new versions and installs them, as on Windows: into a new folder beside the old one, with
your saves and settings copied along. The AppImage then opens the newest of those folders.

**Moving from Windows.** Copy `saves`, `saves-redux`, `config.ini` and `keybinds.ini` from the Windows folder into the folder above.

## Steam Deck

In Desktop Mode, add the AppImage or the launcher to Steam as a non-Steam game. To start a game without the launcher, set the
launch options to `--ebbr --rom "/path/to/your file.sfc"` or `--redux --rom "/path/to/your file.sfc"` (AppImage only).

## What is different from Windows

- The launcher is drawn by another toolkit, so it looks slightly different. It has the same pages. The list with
  the two editions is at the top of each page.
- On a fullscreen 59.94 Hz screen the Windows game can lock to the screen; on Linux it always follows the game's own clock.

## What was checked

On Windows, without running the Linux programs: that both files hold exactly what they should and nothing private, that the
programs ask only for libraries a desktop system has (glibc 2.31 or newer), that the AppImage's start script keeps your
files, and every launcher page on the toolkit it uses on Linux.

**Not checked:** playing on Linux, sound, controllers, speed, Wayland, the Steam Deck.

`.github/workflows/linux.yml` starts a released version on Debian, Ubuntu, Fedora, Arch and openSUSE, on machines without a screen and
without a ROM. It is started by hand after a release. In 0.3.7 the launcher and both games opened on all of them.

## Building it

The generated C has to be there first ([README](../README.md)), and the profile from `tools/build.sh --train`. Then:

    LINUX_KIT=<folder> tools/build_linux.sh                 both editions, into work/build-linux and work/build-redux-linux
    LINUX_KIT=<folder> python -B tools/package_linux.py     both files, into dist, and checks them

The top of each script says what `LINUX_KIT` holds. Tests: `python -B tests/check_apprun.py`, and `dotnet run -c Release` in
`launcher/tests/desktop`.
