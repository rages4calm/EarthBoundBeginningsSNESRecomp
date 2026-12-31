"""What packaging/linux/AppRun does, with small scripts in place of the programs. Needs only a shell (on Windows: Git's).

    python -B tests/check_apprun.py
"""
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SHELL = "sh"
if os.name == "nt":                                                     # not System32's bash.exe, which is WSL
    SHELL = str(next(p / "usr/bin/sh.exe" for p in Path(shutil.which("git")).resolve().parents if (p / "usr/bin/sh.exe").is_file()))
LAUNCHER, EBBR, REDUX = "EarthBound Beginnings Launcher", "EarthBoundBeginningsSNESRecomp", "EarthBoundBeginningsReduxSNESRecomp"
checks = []


def image(folder, version):
    (folder / "game/assets").mkdir(parents=True)
    shutil.copyfile(ROOT / "packaging/linux/AppRun", folder / "AppRun")
    for name in (LAUNCHER, EBBR, REDUX):
        (folder / "game" / name).write_text(f'#!/bin/sh\necho "{version}|$0|$*|$APPIMAGE$APPDIR"\n', newline="\n")
    (folder / "game/VERSION").write_text(version + "\n", newline="\n")
    (folder / "game/assets/own.txt").write_text(version)
    return folder


def posix(path):
    path = Path(path).as_posix()
    return f"/{path[0].lower()}{path[2:]}" if path[1:2] == ":" else path


def run(folder, home, *args, **more):
    env = {k: v for k, v in os.environ.items() if not k.startswith(("RECOMPLAUNCHER", "XDG_", "APP"))}
    env |= {"HOME": posix(home), "APPIMAGE": "/x/game.AppImage", "APPDIR": posix(folder)} | more
    said = subprocess.run([SHELL, str(folder / "AppRun"), *args], capture_output=True, text=True, env=env, stdin=subprocess.DEVNULL, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    return said.stdout.strip().split("|") if said.returncode == 0 else [said.stderr]


def check(ok, what):
    checks.append(bool(ok))
    print("PASS " if ok else "FAIL ", what)


def main():
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp).resolve()
        old, new = image(tmp / "old image", "0.9.9"), image(tmp / "new image", "0.10.0")
        home = tmp / "my home"
        data = home / ".local/share/earthbound-beginnings-recomp"
        said = run(old, home)
        check(said[0] == "0.9.9" and said[1].endswith(f"/.local/share/earthbound-beginnings-recomp/{LAUNCHER}") and said[3] == "", f"the first start puts the game in the player's data folder and opens the launcher there {said}")
        (data / "saves").mkdir()
        (data / "saves/save.srm").write_text("mine")
        (data / "config.ini").write_text("mine")
        (data / "assets/mine.txt").write_text("mine")
        check(run(new, home)[0] == "0.10.0" and (data / "VERSION").read_text() == "0.10.0\n" and (data / "assets/own.txt").read_text() == "0.10.0", "a newer AppImage replaces the program")
        check(all((data / f).read_text() == "mine" for f in ("saves/save.srm", "config.ini", "assets/mine.txt")), "and leaves the player's files")
        check(run(old, home)[0] == "0.10.0", "an older AppImage opens the newer game that is there")
        said = run(new, home, "--redux", "--rom", "a.sfc")
        check(said[1].endswith("/" + REDUX) and said[2] == "--rom a.sfc", f"--redux starts Redux with what follows {said}")
        check(run(new, home, "--ebbr")[1].endswith("/" + EBBR), "--ebbr starts EBBR 1.2")
        check(run(new, home, "--play")[1:3][1] == "--play", "anything else goes to the launcher")
        # What the launcher's updater makes beside it.
        shutil.copytree(data, data.with_name(data.name + " v0.11.0"))
        (data.with_name(data.name + " v0.11.0") / "VERSION").write_text("0.11.0\n", newline="\n")
        check("recomp v0.11.0/" in run(new, home)[1], "a version the updater put beside it is the one that opens")
        other = tmp / "xdg"
        check(run(new, home, XDG_DATA_HOME=posix(other))[1].startswith(posix(other)), "XDG_DATA_HOME is followed")
        # RecompLauncher.
        fresh, theirs = tmp / "fresh home", tmp / "rl data"
        told = dict(RECOMPLAUNCHER="1", RECOMPLAUNCHER_DATA=posix(theirs))
        before = sorted(p.relative_to(new).as_posix() for p in new.rglob("*"))
        said = run(new, fresh, "--rom", "a b.sfc", **told)
        check(said[1].endswith("/new image/game/" + LAUNCHER) and said[3] == "" and said[2] == "--rom a b.sfc", f"RecompLauncher: the launcher from the unpacked folder, with the ROM {said}")
        said = run(new, fresh, "--ebbr", "--rom", "a.sfc", **told)
        check(said[1].endswith("/game/" + EBBR) and said[2] == f"--data-dir {posix(theirs)} --rom a.sfc", "and a game is told the data folder")
        check(not fresh.exists() and before == sorted(p.relative_to(new).as_posix() for p in new.rglob("*")), "nothing is written to the home folder or beside the program")
    return 0 if all(checks) else 1


if __name__ == "__main__":
    sys.exit(main())
