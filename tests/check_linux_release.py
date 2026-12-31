"""Refuse Linux downloads that miss a file, hold one that must not ship, or ask a player's system for what it may not have.

    LINUX_KIT=<folder> python -B tests/check_linux_release.py dist/earthbound-beginnings-<VERSION>-linux-x64.zip dist/<the>.AppImage

The Linux counterpart of tests/check_release.py, for a PC that cannot run the programs: it reads them. That they start is
tested on GitHub's Linux machines after a release (.github/workflows/linux.yml). EBBR_ROM and EBBR_REDUX_ROM name the owner's
ROMs when they are not in this folder. LINUX_KIT has squashfs-tools-ng*/bin/rdsquashfs, which opens the AppImage.
"""
import hashlib
import json
import os
import re
import subprocess
import sys
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "tests")]
from check_player_build import TRACES  # noqa: E402
from check_release import SHADERS, from_rom, private  # noqa: E402
from package_linux import GAMES, LAUNCHER, NAME, RUNTIME_SHA256, VERSION, is_program  # noqa: E402

ROMS = [Path(os.environ.get("EBBR_ROM") or ROOT / "EarthBound Beginnings (USA).sfc"),
        Path(os.environ.get("EBBR_REDUX_ROM") or ROOT / "EarthBound Beginnings Redux (USA).sfc")]
LIBRARIES = ["libSDL3.so.0", "libSkiaSharp.so", "libHarfBuzzSharp.so"]
TOP = {*GAMES, LAUNCHER, *LIBRARIES, *(f"assets/shaders/{f.relative_to(SHADERS).as_posix()}" for f in SHADERS.rglob("*") if f.is_file()),
       "README.md", "LICENSE", "THIRD-PARTY.md", "VERSION", "recomplauncher.json", "docs/CONTROLS.md", "docs/LINUX.md"}
LICENCES = {f"licenses/{n}" for n in (
    "snesrecomp-LICENSE.md", "snesrecomp-THIRD_PARTY_ATTRIBUTION.md", "rcheevos-LICENSE.txt", "zlib-LICENSE.txt", "SDL3-LICENSE.txt", "CompanionLauncher-LICENSE.txt",
    "Avalonia-LICENSE.txt", "Inter-OFL.txt", "SkiaSharp-LICENSE.txt", "SkiaSharp-THIRD-PARTY-NOTICES.txt", "HarfBuzzSharp-LICENSE.txt",
    "HarfBuzzSharp-THIRD-PARTY-NOTICES.txt", "dotnet-LICENSE.txt", "dotnet-THIRD-PARTY-NOTICES.txt")}
# On every desktop system. SDL and Avalonia look for the rest (X11, Wayland, sound) while they run.
SYSTEM = {"libc.so.6", "libm.so.6", "libdl.so.2", "libpthread.so.0", "librt.so.1", "ld-linux-x86-64.so.2", "libGL.so.1", "libfontconfig.so.1", "libgcc_s.so.1", "libstdc++.so.6"}
GLIBC = (2, 31)                                                         # Ubuntu 20.04 and Debian 11, both of 2020


def elf(path):
    said = subprocess.run(["llvm-readelf", "-hldV", "--wide", str(path)], capture_output=True, text=True, check=True).stdout
    versions = [tuple(map(int, v.split("."))) for v in re.findall(r"\bGLIBC_([\d.]+)", said)]
    return dict(x64="X86-64" in said, needs=set(re.findall(r"\(NEEDED\).*?\[(.+?)\]", said)), glibc=max(versions, default=(0,)),
                path=re.findall(r"\((?:RPATH|RUNPATH)\).*?\[(.+?)\]", said), loader=re.findall(r"interpreter: (\S+?)\]", said))


def main():
    archive, image = (Path(a).resolve() for a in sys.argv[1:3])
    kit = Path(os.environ.get("LINUX_KIT") or sys.exit("set LINUX_KIT (see the top of this file)"))
    out = ROOT / "runs" / f"check-linux-release-{time.strftime('%Y%m%d-%H%M%S')}"
    checks = []
    with zipfile.ZipFile(archive) as z:
        names = z.namelist()
        assert not any(n.startswith("/") or ".." in n for n in names)
        z.extractall(out)
        modes = {i.filename.split("/", 1)[1]: i.external_attr >> 16 for i in z.infolist()}
        unix = all(i.create_system == 3 for i in z.infolist())
    folder = out / NAME
    files = {f.relative_to(folder).as_posix() for f in folder.rglob("*") if f.is_file()}
    extra = {f for f in files - TOP if not re.fullmatch(r"licenses/[\w.-]+\.(txt|md)", f)}
    checks.append((TOP <= files and not extra and len(names) == len(files), f"{len(files)} files, all expected {sorted(TOP - files)} {sorted(extra)}"))
    checks.append((LICENCES <= files, f"the licences are there {sorted(LICENCES - files)}"))
    programs = {f for f in files if is_program(folder / f)}
    checks.append((unix and programs >= {*GAMES, LAUNCHER} and modes == {f: 0o100755 if f in programs else 0o100644 for f in files}, "programs can be started after unpacking, other files are plain"))
    found = {f: private((folder / f).read_bytes()) for f in files}
    checks.append((not any(found.values()), f"no private paths or names {[(f, v) for f, v in found.items() if v]}"))
    data = {f: (folder / f).read_bytes() for f in programs}
    marks = [(f, t) for f, d in data.items() for t in TRACES if t in d]
    checks.append((not marks, f"no marking keys {marks}"))
    checks.append((not any(w in d for d in data.values() for w in (b"recomp_ui", b"ImGui", b"SNESRECOMP_LUA_PORT")), "no recomp-ui, no Lua"))
    same = [x for rom in ROMS for f in (*GAMES, LAUNCHER) for x in from_rom(folder / f, rom)]
    checks.append((not same, f"no data copied from either ROM {same[:5]}"))
    checks.append((all(b"\0" + VERSION.encode() + b"\0" in data[g] for g in GAMES) and (folder / "VERSION").read_text() == VERSION + "\n", f"both games say {VERSION}"))
    for f in (*GAMES, LAUNCHER, *LIBRARIES):
        e = elf(folder / f)
        strange = e["needs"] - SYSTEM
        good = e["x64"] and not strange and not e["path"] and e["glibc"] <= GLIBC and (f in LIBRARIES or e["loader"] == ["/lib64/ld-linux-x86-64.so.2"])
        checks.append((good, f"{f}: glibc {'.'.join(map(str, e['glibc']))}, needs {' '.join(sorted(e['needs']))} {e['path'] or ''}"))
    # The end of cmake/linux_x64_toolchain.cmake: with a developer's name, SDL would open no window on a player's system.
    wrong = [(f, n) for f in (*GAMES, "libSDL3.so.0") for n in ("X11", "pulse", "asound", "wayland-client") if f"lib{n}.so\0".encode() in data[f]]
    right = all(f"lib{n}\0".encode() in data[f] for f in (*GAMES, "libSDL3.so.0") for n in ("X11.so.6", "pulse.so.0", "asound.so.2", "wayland-client.so.0"))
    checks.append((right and not wrong, f"SDL asks for the libraries players have {wrong}"))
    readme = " ".join((folder / "README.md").read_text(encoding="utf-8").split())
    checks.append((all(w in readme for w in ("EBBR team's work", "unofficial", "ebbr.neocities.org/credits", "ShadowOne333")), "the README says whose work it is"))

    # The AppImage: the pinned runtime, then the same files.
    whole = image.read_bytes()
    size = (kit / "runtime-x86_64").stat().st_size
    checks.append((hashlib.sha256(whole[:size]).hexdigest() == RUNTIME_SHA256, "the AppImage starts with the pinned runtime"))
    packed = out / "image.squashfs"
    packed.write_bytes(whole[size:])
    tool = str(next(kit.glob("squashfs-tools-ng*/bin/rdsquashfs*")))
    unpacked = out / "image"
    unpacked.mkdir()
    subprocess.run([tool, "-q", "-u", "/", "-p", str(unpacked), str(packed)], check=True, capture_output=True)
    inside = {f.relative_to(unpacked).as_posix(): f for f in unpacked.rglob("*") if f.is_file()}
    own = {"AppRun", "earthbound-beginnings.desktop", "earthbound-beginnings.png", ".DirIcon", "recomplauncher.json"}
    checks.append((set(inside) == own | {f"game/{f}" for f in files}, f"it holds the zip's files and its own five {sorted(set(inside) ^ (own | {f'game/{f}' for f in files}))}"))
    checks.append((all(inside[f"game/{f}"].read_bytes() == (folder / f).read_bytes() for f in files), "byte for byte the same"))
    listing = subprocess.run([tool, "-d", str(packed)], check=True, capture_output=True, text=True).stdout
    can = {name.strip('"').lstrip("/") for name, mode in re.findall(r'^file ("[^"]+"|\S+) (?:0?)(\d{3}) ', listing, re.M) if mode == "755"}
    checks.append((can == {"AppRun", *(f"game/{f}" for f in programs)}, f"its programs can be started {sorted(can ^ {'AppRun', *(f'game/{f}' for f in programs)})}"))
    checks.append((b"\r" not in inside["AppRun"].read_bytes() and not any(private(inside[f].read_bytes()) for f in own), "its own files are clean"))
    told = json.loads((folder / "recomplauncher.json").read_text(encoding="utf-8"))
    start = told["start"]["program"]
    checks.append((told["system"]["linux"]["glibc"] == ".".join(map(str, GLIBC)), f"recomplauncher.json asks for glibc {'.'.join(map(str, GLIBC))}"))
    checks.append((LAUNCHER in start and image.name.replace(f"-{VERSION}", "") in start, "recomplauncher.json names the launcher and the AppImage"))
    for f in (archive, image):
        checks.append((f.with_name(f.name + ".sha256").read_text() == f"{hashlib.sha256(f.read_bytes()).hexdigest()}  {f.name}\n", f"{f.name}.sha256 is right"))
    for ok, what in checks:
        print("PASS " if ok else "FAIL ", what)
    print(out)
    return 0 if all(ok for ok, _ in checks) else 1


if __name__ == "__main__":
    sys.exit(main())
