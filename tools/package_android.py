"""Make the Android download for players from work/build-android and work/build-redux-android. Local only.

    tools/build_android.sh && python -B tools/package_android.py

    dist/earthbound-beginnings-<VERSION>-android-arm64.apk          signed with the release key, when these are set:
        EBBR_KEYSTORE              the keystore file
        EBBR_KEY_ALIAS             the key's name in it
        EBBR_KEYSTORE_PASS_FILE    a file with the password on two lines, the same twice (apksigner reads one line per password)
    dist/earthbound-beginnings-<VERSION>-android-arm64-debug.apk    without them, signed with this PC's debug key: for tests only

Android only updates an app signed with the same key, so players must never get the debug file. Only the files named here go
in, never a ROM, a patch or anyone's settings. tests/check_apk.py then refuses the app if anything is missing or does not
belong. EBBR_ROM and EBBR_REDUX_ROM name the owner's ROMs for the tests when they are not in this folder. Needs the Android
SDK (ANDROID_HOME) and NDK, a JDK (JAVA_HOME, else Android Studio's own) and the .NET 10 SDK with the android workload.
Nothing is uploaded: publishing needs the owner's yes first (docs/RELEASE.md).
"""
import hashlib
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from edition import ROOT  # noqa: E402
from package_linux import newest  # noqa: E402
from package_release import licences as shared_licences  # noqa: E402

VERSION = (ROOT / "VERSION").read_text().strip()
APP = ROOT / "launcher/android"
LIBRARIES = {"libebbr.so": "build-android", "libebbr-redux.so": "build-redux-android"}
SHADERS = ROOT / "snesrecomp/runner/assets/shaders"
SDK = Path(os.environ.get("ANDROID_HOME") or Path(os.environ.get("LOCALAPPDATA", Path.home())) / "Android/Sdk")
NDK = Path(os.environ.get("ANDROID_NDK_HOME") or newest(SDK / "ndk"))
JDK = Path(os.environ.get("JAVA_HOME") or Path(os.environ.get("ProgramFiles", "/opt")) / "Android/Android Studio/jbr")
ROMS = [Path(os.environ.get("EBBR_ROM") or ROOT / "EarthBound Beginnings (USA).sfc"),
        Path(os.environ.get("EBBR_REDUX_ROM") or ROOT / "EarthBound Beginnings Redux (USA).sfc")]
KEYSTORE = os.environ.get("EBBR_KEYSTORE")
NAME = f"earthbound-beginnings-{VERSION}-android-arm64" + ("" if KEYSTORE else "-debug") + ".apk"


def llvm(tool):
    return str(next((NDK / "toolchains/llvm/prebuilt").glob(f"*/bin/llvm-{tool}*")))


def packed_name(path):
    """Android's packer leaves out names that begin with _; launcher/android/MainActivity.cs takes the u off again."""
    return "/".join("u" + part if part.startswith("_") else part for part in path.split("/"))


def licences():
    for name, source in shared_licences():
        if not name.startswith(("llvm-mingw", "SDL3")):               # the Windows compiler's runtime, and SDL3 from its build folder
            yield name, source
    yield "SDL3-LICENSE.txt", ROOT / "work/build-android/_deps/sdl3-src/LICENSE.txt"
    yield "android-ndk-NOTICE.txt", next((NDK / "toolchains/llvm/prebuilt").glob("*/NOTICE"))
    yield "AndroidX-Kotlin-LICENSE.txt", ROOT / "snesrecomp/third_party/psxrecomp_color_lut/LICENSE-APACHE-2.0.txt"
    for f in sorted([*(ROOT / "packaging/licenses").iterdir(), *(APP / "licenses").iterdir()]):
        yield f.name, f
    packs = Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget/packages"))
    for p in ("SkiaSharp", "HarfBuzzSharp"):
        for f in ("LICENSE", "THIRD-PARTY-NOTICES"):
            yield f"{p}-{f}.txt", newest(packs / f"{p.lower()}.nativeassets.android") / f"{f}.txt"
    dotnet = Path(shutil.which("dotnet")).resolve().parent / "packs"
    for name, pack in (("dotnet", "Microsoft.NETCore.App.Runtime.Mono.android-arm64"), ("dotnet-android", "Microsoft.Android.Runtime.Mono.*.android-arm64")):
        for f in ("LICENSE", "THIRD-PARTY-NOTICES"):
            yield f"{name}-{f}.txt", newest(sorted(dotnet.glob(pack))[-1]) / f"{f}.TXT"


def data_files():
    """What the app lays out in its own folder at the first start of a version: name there, source."""
    for f in sorted(SHADERS.rglob("*")):
        if f.is_file():
            yield f"assets/shaders/{f.relative_to(SHADERS).as_posix()}", f
    for f in ("README.md", "LICENSE", "THIRD-PARTY.md"):
        yield f, ROOT / f
    for f in ("CONTROLS.md", "ANDROID.md"):
        yield f"docs/{f}", ROOT / "docs" / f
    for name, source in licences():
        yield f"licenses/{name}", source


def main():
    os.environ |= {"AVALONIA_TELEMETRY_OPTOUT": "1", "MSBUILDDISABLENODEREUSE": "1", "DOTNET_CLI_USE_MSBUILD_SERVER": "0"}
    for library, build in LIBRARIES.items():
        folder = ROOT / "work" / build
        cache = (folder / "CMakeCache.txt").read_text(encoding="utf-8", errors="replace")
        if not re.search(r"^SNESRECOMP_BUILD_PROFILE:\w+=release$", cache, re.M) or re.search(r"^(EBBR_PLAYTEST|SNESRECOMP_ENABLE_LUA):\w+=(ON|1|TRUE)$", cache, re.M):
            sys.exit(f"{folder} is not a build for players: run tools/build_android.sh")
        if b"\0" + VERSION.encode() + b"\0" not in (folder / library).read_bytes():
            sys.exit(f"{folder / library} is not version {VERSION}: run tools/build_android.sh")
    if not all(rom.is_file() for rom in ROMS):
        sys.exit("set EBBR_ROM and EBBR_REDUX_ROM to your own files, for the tests (they are only read)")
    # The launcher as a phone player uses it, down to choosing the ROM.
    subprocess.run(["dotnet", "run", "-c", "Release"], cwd=ROOT / "launcher/tests/phone", check=True, env=os.environ | {"EBBR_ROM": str(ROMS[0]), "EBBR_REDUX_ROM": str(ROMS[1])})

    native, package = APP / "native/arm64-v8a", APP / "package"
    for old in (APP / "native", package, APP / "bin", APP / "obj"):      # from nothing: a second build over the first leaves out files
        shutil.rmtree(old, ignore_errors=True)
    native.mkdir(parents=True)
    for library, build in LIBRARIES.items():
        subprocess.run([llvm("strip"), "--strip-unneeded", "-o", str(native / library), str(ROOT / "work" / build / library)], check=True)
    for name, source in data_files():
        target = package / packed_name(name)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, target)

    sign = []
    if KEYSTORE:
        secret = "file:" + str(Path(os.environ["EBBR_KEYSTORE_PASS_FILE"]).resolve())
        sign = ["-p:AndroidKeyStore=true", f"-p:AndroidSigningKeyStore={Path(KEYSTORE).resolve()}", f"-p:AndroidSigningKeyAlias={os.environ['EBBR_KEY_ALIAS']}",
                f"-p:AndroidSigningStorePass={secret}", f"-p:AndroidSigningKeyPass={secret}"]
    subprocess.run(["dotnet", "publish", "EbbrPort.Launcher.Android.csproj", "-c", "Release", "-r", "android-arm64", "--nologo", "-v", "minimal", "-m:4",
                    f"-p:AndroidSdkDirectory={SDK}", f"-p:JavaSdkDirectory={JDK}", *sign], cwd=APP, check=True)
    built = next((APP / "bin/Release/net10.0-android/android-arm64/publish").glob("*-Signed.apk"))
    target = ROOT / "dist" / NAME
    target.parent.mkdir(exist_ok=True)
    shutil.copyfile(built, target)
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    target.with_name(target.name + ".sha256").write_text(f"{digest}  {target.name}\n", newline="\n")
    print(f"{target}\n{target.stat().st_size / 1e6:.1f} MB  {digest}")
    return subprocess.run([sys.executable, "-B", str(ROOT / "tests/check_apk.py"), str(target)]).returncode


if __name__ == "__main__":
    sys.exit(main())
