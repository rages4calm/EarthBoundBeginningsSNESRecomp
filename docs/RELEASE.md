# Release

    tools/build.sh --edition redux --no-regen --train --release    the same for Redux, into work/build-redux-release
    tools/build.sh --no-regen --train --release    full optimization, no marking keys, into work/build-release
                                                   (--train only after a regen or the first time; docs/PERFORMANCE.md)
    python -B tools/package_release.py         makes dist/*.zip and checks it

For Linux (`docs/LINUX.md`):

    LINUX_KIT=<folder> tools/build_linux.sh                    both editions, with the same profiles
    LINUX_KIT=<folder> python -B tools/package_linux.py        makes the .zip and the .AppImage, each with a .sha256, and checks them
    gh workflow run linux.yml -f tag=vVERSION                  after publishing: starts them on six distributions, without a ROM

For Android (`docs/ANDROID.md`):

    tools/build_android.sh                         both editions, as libraries for 64-bit ARM
    python -B tools/package_android.py             makes the .apk with a .sha256 and checks it; its first lines say how to give it the
                                                   release key. A file named -debug.apk is never for players

This stays on this PC. **Publishing it anywhere needs the owner's yes for that release.**

## What the Windows download contains

| File | What it is |
|---|---|
| `EarthBoundBeginningsSNESRecomp.exe` | The game program. **It is compiled from EBBR 1.2's code and Nintendo's EarthBound code**, plus the toolkit |
| `EarthBound Beginnings Launcher.exe` | The Companion Launcher, with the names from EBBR's credits page |
| `EarthBoundBeginningsReduxSNESRecomp.exe` | The same for ShadowOne333's Redux |
| `SDL3.dll` | The launcher reads controllers with it |
| `assets/shaders/` | The optional screen shaders, with their licences |
| `docs/CONTROLS.md` | Controls and hotkeys |
| `README.md`, `LICENSE`, `THIRD-PARTY.md`, `licenses/` | Whose work it is, how to play, and the licences |

The launcher holds `ebbr-1.2.layout`: addresses, lengths and checksums, used to put a newer EBBR 1.2 file back in the order the port was built for.
It does not contain a ROM, the patch, graphics, text, music, maps, saves, the marking keys, recomp-ui or anything private.
`tests/check_release.py` looks for each of these. It also searches the program for data copied from the ROM; plain
number and alphabet tables that any program has are allowed. `tests/check_linux_release.py` does the same for Linux, whose exact
list of files is at its top, and `tests/check_apk.py` for Android, together with who signed the app.
