"""Make the download for players from work/build-release and work/build-redux-release: dist/earthbound-beginnings-<VERSION>-windows-x64.zip. Local only.

    tools/build.sh --no-regen --release && tools/build.sh --edition redux --no-regen --release && python -B tools/package_release.py

Only the files named here go in. tests/check_release.py then refuses the zip if anything is missing or does not belong.
Nothing is uploaded: publishing needs the owner's yes first (docs/RELEASE.md).
"""
import hashlib
import re
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from edition import ROOT  # noqa: E402

VERSION = (ROOT / "VERSION").read_text().strip()
NAME = f"earthbound-beginnings-{VERSION}-windows-x64"
LAUNCHER = "EarthBound Beginnings Launcher.exe"
GAMES = {"EarthBoundBeginningsSNESRecomp.exe": "build-release", "EarthBoundBeginningsReduxSNESRecomp.exe": "build-redux-release"}
KIT = ROOT.parent / "CompanionLauncher"


def licences():
    sr, cores = ROOT / "snesrecomp", ROOT / "snesrecomp/external/shared-cores"
    chain = Path(shutil.which("clang")).resolve().parent.parent
    yield "snesrecomp-LICENSE.md", sr / "LICENSE"
    yield "snesrecomp-THIRD_PARTY_ATTRIBUTION.md", sr / "THIRD_PARTY_ATTRIBUTION.md"
    yield "rcheevos-LICENSE.txt", sr / "third_party/rcheevos/LICENSE"
    for f in ("APACHE-2.0", "MIT", "POLYFORM-NONCOMMERCIAL-1.0.0"):
        yield f"screen-colours-{f}.txt", sr / f"third_party/psxrecomp_color_lut/LICENSE-{f}.txt"
    for core in ("audio", "diagnostics", "input", "mod", "persistence", "presentation"):
        folder = cores / f"recomp-{core}-core"
        for f in [folder / "LICENSE", folder / "LICENSE-SCOPE.md", *sorted((folder / "LICENSES").iterdir())]:
            yield f"recomp-{core}-core-{f.name}" + ("" if f.suffix in (".txt", ".md") else ".txt"), f
    yield "zlib-LICENSE.txt", cores / "recomp-persistence-core/third_party/zlib/LICENSE"
    yield "SDL3-LICENSE.txt", ROOT / "work/build-release/_deps/sdl3-src/LICENSE.txt"
    yield "llvm-mingw-LICENSE.txt", chain / "LICENSE.TXT"
    yield "CompanionLauncher-LICENSE.txt", KIT / "LICENSE"


def launcher(stage):
    out = ROOT / "work/launcher-release"
    subprocess.run(["dotnet", "publish", "EbbrPort.Launcher.csproj", "-c", "Release", "-r", "win-x64", "--self-contained", "false",
                    "-p:PublishSingleFile=true", "-p:DebugType=none", f"-p:PathMap={ROOT}=/src", "-o", str(out), "--nologo", "-v", "q", "-m:2"],
                   cwd=ROOT / "launcher", check=True)
    # The shared launcher's parts name their builder's .pdb files by full path. Only debuggers read that name.
    data = (out / LAUNCHER).read_bytes()
    clean = re.sub(rb"[A-Za-z]:[\\/][^\0]{1,400}?[\\/]([^\\/\0]+\.pdb)\0", lambda m: m[1].ljust(len(m[0]), b"\0"), data)
    assert len(clean) == len(data)
    (stage / LAUNCHER).write_bytes(clean)


def main():
    stage = ROOT / "dist" / NAME
    shutil.rmtree(stage, ignore_errors=True)
    (stage / "licenses").mkdir(parents=True)
    for game, build in GAMES.items():
        shutil.copyfile(ROOT / "work" / build / game, stage / game)
    shutil.copyfile(ROOT / "work/build-release/SDL3.dll", stage / "SDL3.dll")      # the launcher reads controllers with it
    shutil.copytree(ROOT / "snesrecomp/runner/assets/shaders", stage / "assets/shaders")
    launcher(stage)
    for f in ("README.md", "LICENSE", "THIRD-PARTY.md", "recomplauncher.json"):
        shutil.copyfile(ROOT / f, stage / f)
    (stage / "docs").mkdir()
    shutil.copyfile(ROOT / "docs/CONTROLS.md", stage / "docs/CONTROLS.md")
    for name, source in licences():
        shutil.copyfile(source, stage / "licenses" / name)
    target = stage.with_name(NAME + ".zip")
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for f in sorted(stage.rglob("*")):
            if f.is_file():
                z.write(f, f"{NAME}/{f.relative_to(stage).as_posix()}")
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    target.with_name(target.name + ".sha256").write_text(f"{digest}  {target.name}\n", newline="\n")
    print(f"{target}\n{target.stat().st_size / 1e6:.1f} MB  {digest}")
    return subprocess.run([sys.executable, "-B", str(ROOT / "tests/check_release.py"), str(target)]).returncode


if __name__ == "__main__":
    sys.exit(main())
