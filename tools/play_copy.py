"""Make or update "EarthBound Beginnings Playtest", the owner's own copy with the marking keys on. Never for anyone else.

    tools/build.sh --play && tools/build.sh --edition redux --play && python -B tools/play_copy.py

The folder is beside this repository, never in it, and a desktop shortcut of the same name opens its launcher. Saves,
settings and marks (diagnostics/) are never touched; the last exe stays as .bak. Close the game and the launcher first.
"""
import hashlib
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import ROM  # noqa: E402
from package_release import GAMES  # noqa: E402

NAME = "EarthBound Beginnings Playtest"
FROM, TO = {g: ROOT / "work" / b.replace("release", "play") / g for g, b in GAMES.items()}, ROOT.parent / NAME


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


def shortcut():
    """Made only when it is missing, so one the owner changed stays as it is."""
    exe = TO / "EarthBound Beginnings Launcher.exe"
    script = ("$s = New-Object -ComObject WScript.Shell; $f = Join-Path ([Environment]::GetFolderPath('Desktop')) ($env:PLAY_NAME + '.lnk'); "
              "if (-not (Test-Path -LiteralPath $f)) { $l = $s.CreateShortcut($f); $l.TargetPath = $env:PLAY_EXE; "
              "$l.WorkingDirectory = Split-Path $env:PLAY_EXE; $l.IconLocation = $env:PLAY_EXE + ',0'; $l.Save(); 'shortcut made: ' + $f }")
    subprocess.run(["powershell", "-NoProfile", "-Command", script], env=os.environ | {"PLAY_NAME": NAME, "PLAY_EXE": str(exe)}, check=True)


def main():
    exes = [f for f in FROM.values() if f.exists()]
    if len(exes) != len(FROM):
        raise SystemExit("a build is missing: tools/build.sh --play, for each edition")
    TO.mkdir(exist_ok=True)
    for f in exes + [exes[0].with_name("SDL3.dll")]:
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
    if not (TO / "rom-redux.cfg").exists():
        (TO / "rom-redux.cfg").write_text(str(ROOT / "EarthBound Beginnings Redux (USA).sfc"))
    shutil.copytree(ROOT / "snesrecomp/runner/assets/shaders", TO / "assets/shaders", dirs_exist_ok=True)
    launcher()
    if os.name == "nt":
        shortcut()
    print("ready:", TO)


if __name__ == "__main__":
    main()
