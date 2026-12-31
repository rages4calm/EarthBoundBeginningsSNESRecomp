"""Make the Linux downloads for players from work/build-linux and work/build-redux-linux. Local only.

    LINUX_KIT=<folder> tools/build_linux.sh && LINUX_KIT=<folder> python -B tools/package_linux.py

    dist/earthbound-beginnings-<VERSION>-linux-x64.zip            a folder; the launcher's updater installs this one
    dist/earthbound-beginnings-<VERSION>-linux-x86_64.AppImage    the same files as one program, for desktops and RecompLauncher

LINUX_KIT also has squashfs-tools-ng*/bin/gensquashfs and runtime-x86_64 (github.com/AppImage/type2-runtime, release 20251108).
It runs on Windows too: which files are programs is written into both archives, not read from the disk. Only the files named
here go in. tests/check_linux_release.py then refuses them if anything is missing or does not belong. Nothing is uploaded:
publishing needs the owner's yes first (docs/RELEASE.md).
"""
import hashlib
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
from edition import ROOT  # noqa: E402
from package_release import licences as shared_licences  # noqa: E402

VERSION = (ROOT / "VERSION").read_text().strip()
NAME = f"earthbound-beginnings-{VERSION}-linux-x64"
IMAGE = f"earthbound-beginnings-{VERSION}-linux-x86_64.AppImage"
LAUNCHER = "EarthBound Beginnings Launcher"
GAMES = {"EarthBoundBeginningsSNESRecomp": "build-linux", "EarthBoundBeginningsReduxSNESRecomp": "build-redux-linux"}
RUNTIME_SHA256 = "2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d"      # type2-runtime release 20251108
PACKAGING = ROOT / "packaging/linux"


def is_program(path):
    head = path.read_bytes()[:4]
    return head == b"\x7fELF" or head[:2] == b"#!"


def newest(folder):
    return max((d for d in folder.iterdir() if d.is_dir()), key=lambda d: [int(n) for n in re.findall(r"\d+", d.name)])


def licences():
    for name, source in shared_licences():
        if not name.startswith(("llvm-mingw", "SDL3")):               # the Windows compiler's runtime, and SDL3 from its build folder
            yield name, source
    yield "SDL3-LICENSE.txt", ROOT / "work/build-linux/_deps/sdl3-src/LICENSE.txt"
    for f in sorted((ROOT / "packaging/licenses").iterdir()):
        yield f.name, f
    packs = Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget/packages"))
    for p in ("SkiaSharp", "HarfBuzzSharp"):
        for f in ("LICENSE", "THIRD-PARTY-NOTICES"):
            yield f"{p}-{f}.txt", newest(packs / f"{p.lower()}.nativeassets.linux") / f"{f}.txt"
    for f in ("LICENSE", "THIRD-PARTY-NOTICES"):
        yield f"dotnet-{f}.txt", newest(packs / "microsoft.netcore.app.runtime.linux-x64") / f"{f}.TXT"


def launcher(stage):
    out = ROOT / "work/launcher-linux"
    shutil.rmtree(out, ignore_errors=True)
    # Avalonia's build package would otherwise start a program that reports the build to its makers.
    subprocess.run(["dotnet", "publish", "EbbrPort.Launcher.Desktop.csproj", "-c", "Release", "-r", "linux-x64", "--self-contained",
                    "-p:PublishSingleFile=true", "-o", str(out), "--nologo", "-v", "q", "-m:2"], cwd=ROOT / "launcher/desktop", check=True,
                   env=os.environ | {"AVALONIA_TELEMETRY_OPTOUT": "1", "MSBUILDDISABLENODEREUSE": "1", "DOTNET_CLI_USE_MSBUILD_SERVER": "0"})
    for f in out.iterdir():
        data = f.read_bytes()
        # As in tools/package_release.py: the shared launcher's parts name their builder's .pdb files by full path.
        clean = re.sub(rb"[A-Za-z]:[\\/][^\0]{1,400}?[\\/]([^\\/\0]+\.pdb)\0", lambda m: m[1].ljust(len(m[0]), b"\0"), data)
        assert len(clean) == len(data)
        (stage / f.name).write_bytes(clean)


def files(root):
    return sorted((f.relative_to(root).as_posix(), f) for f in root.rglob("*") if f.is_file())


def make_zip(stage, target):
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for name, f in files(stage):
            info = zipfile.ZipInfo.from_file(f, f"{NAME}/{name}")
            info.create_system = 3                                      # Unix: the permissions below count
            info.external_attr = (0o100755 if is_program(f) else 0o100644) << 16
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, f.read_bytes(), compresslevel=9)


def make_image(stage, target, kit):
    runtime = (kit / "runtime-x86_64").read_bytes()
    if hashlib.sha256(runtime).hexdigest() != RUNTIME_SHA256:
        sys.exit("the AppImage runtime is not the pinned release")
    tool = next(f for f in kit.glob("squashfs-tools-ng*/bin/gensquashfs*"))
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        icon = Image.open(ROOT / "assets/icon.ico")
        icon.size = (256, 256)
        icon.convert("RGBA").save(tmp / "icon.png")
        entries = [("AppRun", PACKAGING / "AppRun", 0o755), ("earthbound-beginnings.desktop", PACKAGING / "earthbound-beginnings.desktop", 0o644),
                   ("earthbound-beginnings.png", tmp / "icon.png", 0o644), (".DirIcon", tmp / "icon.png", 0o644),
                   ("recomplauncher.json", stage / "recomplauncher.json", 0o644)]
        entries += [(f"game/{name}", f, 0o755 if is_program(f) else 0o644) for name, f in files(stage)]
        folders = sorted({p.as_posix() for name, _, _ in entries for p in Path(name).parents if p.as_posix() != "."})
        listing = "".join(f'dir "/{d}" 0755 0 0\n' for d in folders)
        listing += "".join(f'file "/{name}" {mode:04o} 0 0 {f.resolve().as_posix()}\n' for name, f, mode in entries)
        (tmp / "files.txt").write_text(listing, encoding="utf-8", newline="\n")
        subprocess.run([str(tool), "-q", "-j", "2", "-c", "zstd", "-X", "level=19", "-F", str(tmp / "files.txt"), str(tmp / "image")], check=True)
        target.write_bytes(runtime + (tmp / "image").read_bytes())


def main():
    kit = Path(os.environ.get("LINUX_KIT") or sys.exit("set LINUX_KIT (see the top of this file)"))
    stage = ROOT / "dist" / NAME
    shutil.rmtree(stage, ignore_errors=True)
    (stage / "licenses").mkdir(parents=True)
    for game, build in GAMES.items():
        subprocess.run(["llvm-strip", "--strip-all", "-o", str(stage / game), str(ROOT / "work" / build / game)], check=True)
    shutil.copyfile(ROOT / "work/build-linux/libSDL3.so.0", stage / "libSDL3.so.0")      # the launcher reads controllers with it
    shutil.copytree(ROOT / "snesrecomp/runner/assets/shaders", stage / "assets/shaders")
    launcher(stage)
    for f in ("README.md", "LICENSE", "THIRD-PARTY.md", "recomplauncher.json"):
        shutil.copyfile(ROOT / f, stage / f)
    (stage / "VERSION").write_text(VERSION + "\n", newline="\n")                          # packaging/linux/AppRun compares it
    (stage / "docs").mkdir()
    for f in ("CONTROLS.md", "LINUX.md"):
        shutil.copyfile(ROOT / "docs" / f, stage / "docs" / f)
    for name, source in licences():
        shutil.copyfile(source, stage / "licenses" / name)
    made = [stage.with_name(NAME + ".zip"), stage.with_name(IMAGE)]
    make_zip(stage, made[0])
    make_image(stage, made[1], kit)
    for f in made:
        digest = hashlib.sha256(f.read_bytes()).hexdigest()
        f.with_name(f.name + ".sha256").write_text(f"{digest}  {f.name}\n", newline="\n")
        print(f"{f}\n{f.stat().st_size / 1e6:.1f} MB  {digest}")
    return subprocess.run([sys.executable, "-B", str(ROOT / "tests/check_linux_release.py"), *map(str, made)]).returncode


if __name__ == "__main__":
    sys.exit(main())
