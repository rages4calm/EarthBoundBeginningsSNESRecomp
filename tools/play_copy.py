"""Make or update play/, the owner's own copy of the game with the marking keys on. Never for anyone else.

    tools/build.sh --play && python -B tools/play_copy.py

The launcher is built too and put beside the game. play/ is git-ignored. Its saves, settings and marks (play/diagnostics) are never touched; the last exe stays as .bak.
"""
import hashlib
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import ROM  # noqa: E402

FROM, TO = ROOT / "work/build-play", ROOT / "play"


def launcher():
    out = ROOT / "work/launcher"
    subprocess.run(["dotnet", "publish", "EbbrPort.Launcher.csproj", "-c", "Release", "-r", "win-x64", "--self-contained", "false",
                    "-p:PublishSingleFile=true", "-p:DebugType=none", "-o", str(out), "--nologo", "-v", "q", "-m:2"],
                   cwd=ROOT / "launcher", check=True)
    exe = out / "EarthBound Beginnings Launcher.exe"
    try:
        shutil.copy2(exe, TO / exe.name)
    except PermissionError:
        raise SystemExit("the game was updated, but the launcher is open: close it and run this again")


def main():
    exes = [f for f in FROM.glob("EarthBoundBeginningsSNESRecomp*") if f.suffix in (".exe", "")]
    if not exes:
        raise SystemExit("no build: tools/build.sh --play")
    TO.mkdir(exist_ok=True)
    for f in exes + list(FROM.glob("*.dll")):
        to = TO / f.name
        if to.exists():
            try:
                to.open("r+b").close()
            except PermissionError:
                raise SystemExit("the game is open; nothing was changed")
            shutil.copy2(to, TO / (f.name + ".bak"))
        shutil.copy2(f, to)
        if hashlib.sha256(f.read_bytes()).digest() != hashlib.sha256(to.read_bytes()).digest():
            raise SystemExit(f"{f.name} was not copied")
    (TO / "diagnostics").mkdir(exist_ok=True)
    (TO / "diagnostics/on.txt").write_text("The marking keys are on while this file is here: B mark, N note, comma copy.\n")
    if not (TO / "rom.cfg").exists():
        (TO / "rom.cfg").write_text(str(ROM))
    launcher()
    print("ready:", TO / exes[0].name)


if __name__ == "__main__":
    main()
