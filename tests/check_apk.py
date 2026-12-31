"""Refuse an Android app that misses a file, holds one that must not ship, or is signed with the wrong key.

    python -B tests/check_apk.py dist/earthbound-beginnings-<VERSION>-android-arm64[-debug].apk

The Android counterpart of tests/check_release.py. It reads the app; nothing here starts it, and no phone or emulator is used.
With EBBR_KEYSTORE, EBBR_KEY_ALIAS and EBBR_KEYSTORE_PASS_FILE set (tools/package_android.py) the app must be signed with that
key. Without them it must be this PC's debug key, and the file name must say so. EBBR_ROM and EBBR_REDUX_ROM name the owner's
ROMs when they are not in this folder.
"""
import hashlib
import os
import re
import struct
import subprocess
import sys
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "tests")]
from check_player_build import TRACES  # noqa: E402
from check_release import from_rom, private  # noqa: E402
from package_android import JDK, KEYSTORE, LIBRARIES, NAME, ROMS, SDK, VERSION, data_files, llvm, newest, packed_name  # noqa: E402

PACKAGE = "org.earthboundbeginnings.port"
OLDEST = 26                                                             # Android 8.0
# The runtime of .NET and what draws the launcher. Anything else in lib/ is a surprise.
RUNTIME = re.compile(r"lib(assemblies\.arm64-v8a\.blob|monodroid|monosgen-2\.0|mono-component-[\w.-]+|xamarin-app|System\.[\w.]+|SkiaSharp|HarfBuzzSharp|arc\.bin|_Microsoft[\w.]+|c\+\+_shared|rt|androidx[\w.]+|datastore_shared_counter)\.so")
# Android's own parts of an app, and what the AndroidX and Kotlin libraries bring along.
OTHER = re.compile(r"AndroidManifest\.xml|classes\d*\.dex|resources\.arsc|res/[\w.-]+(/[\w.-]+)*\.(xml|png|webp|9\.png|ttf|otf)|META-INF/[\w.$-]+(/[\w.$-]+)*"
                   r"|kotlin/[\w./-]+\.kotlin_builtins|[\w.-]+\.(properties|bin|proto)|assets/dexopt/[\w.]+"
                   r"|R\.txt|classes\.jar|proguard\.txt|\w+Main/default/(manifest|linkdata/(module|(root_package|package_[\w.]+)/\d+_\w*\.knm))")
# A notice, not the program: the toolkit's controller code has a part of recomp-ui's, whose licence asks for it. Windows has it too.
NOTICE = "assets/game/licenses/recomp-input-core-recomp-ui-MIT.txt"
FORBIDDEN = re.compile(r"(?i)\.(sfc|smc|swc|fig|ips|bps|ups|srm|sav|state|spc|pcm|keystore|jks|token|lua|pdb)$|(^|/)(config|keybinds|input)\.ini$|rom(-redux)?\.cfg|recomp.?ui")


def run(*command, **more):
    return subprocess.run([str(c) for c in command], capture_output=True, check=True, **more).stdout


def unpack(data, size):
    """One LZ4 block; it ends when the size is reached."""
    out, at = bytearray(), 0
    while len(out) < size:
        token = data[at]; at += 1
        count = token >> 4
        if count == 15:
            while True:
                more = data[at]; at += 1; count += more
                if more != 255:
                    break
        out += data[at:at + count]; at += count
        if len(out) >= size:
            break
        back = data[at] | data[at + 1] << 8; at += 2
        count = (token & 15) + 4
        if count == 19:
            while True:
                more = data[at]; at += 1; count += more
                if more != 255:
                    break
        start = len(out) - back
        out += out[start:start + count] if back >= count else (bytes(out[start:]) * (count // back + 1))[:count]
    assert len(out) == size
    return bytes(out)


def assemblies(store):
    """The .NET parts inside libassemblies.arm64-v8a.blob.so: each is packed as XALZ, a number, the size, then LZ4. Else plain."""
    found = [m.start() for m in re.finditer(b"XALZ", store)]
    if not found:
        return [store]
    parts = []
    for start, end in zip(found, found[1:] + [None]):
        _, size = struct.unpack_from("<II", store, start + 4)
        parts.append(unpack(store[start + 12:end], size))
    return parts


def main():
    apk = Path(sys.argv[1]).resolve()
    tools, java = newest(SDK / "build-tools"), JDK / "bin/java"
    out = ROOT / "runs" / f"check-apk-{time.strftime('%Y%m%d-%H%M%S')}"
    out.mkdir(parents=True)
    checks = []
    with zipfile.ZipFile(apk) as z:
        files = {i.filename: z.read(i) for i in z.infolist() if not i.is_dir()}
    # What is in it.
    data = {f"assets/game/{packed_name(name)}": source.read_bytes() for name, source in data_files()}
    libraries = {f"lib/arm64-v8a/{name}" for name in LIBRARIES}
    missing = (set(data) | libraries | {"AndroidManifest.xml", "classes.dex", "META-INF/androidx.core_core.version", "kotlin/kotlin.kotlin_builtins"}) - set(files)
    known = set(data) | libraries
    extra = [f for f in files if f not in known and not OTHER.fullmatch(f) and not (f.startswith("lib/arm64-v8a/") and RUNTIME.fullmatch(f.split("/")[-1]))]
    checks.append((not missing and not extra, f"{len(files)} files, all expected {sorted(missing)[:5]} {extra[:8]}"))
    checks.append((all(files.get(f) == d for f, d in data.items()), "the data files and licences are this folder's own"))
    bad = [f for f in files if FORBIDDEN.search(f) and f != NOTICE]
    checks.append((not bad, f"no ROM, patch, save, settings, key or recomp-ui file {bad}"))
    # Every file as bytes, the .NET parts unpacked.
    parts = {f: d for f, d in files.items()}
    store = next((f for f in files if "libassemblies" in f), None)
    managed = assemblies(files[store]) if store else []
    parts |= {f"{store}#{i}": d for i, d in enumerate(managed)}
    checks.append((any(b"EbbrPort.Launcher.Android" in d for d in managed), f"{len(managed)} .NET parts could be read"))
    found = {f: private(d) for f, d in parts.items() if not f.startswith("assets/game/licenses/")}
    checks.append((not any(found.values()), f"no private paths or names {[(f, v) for f, v in found.items() if v][:5]}"))
    checks.append((not [f for f, d in parts.items() if any(t in d for t in TRACES)], "no marking keys"))
    games = {f: files[f] for f in libraries & set(files)}
    checks.append((not any(w in d for d in [*games.values(), *managed] for w in (b"recomp_ui", b"ImGui", b"SNESRECOMP_LUA_PORT")), "no recomp-ui, no Lua"))
    same = []
    for i, (f, d) in enumerate((f, d) for f, d in parts.items() if f in games or "#" in f and b"Ebbr" in d or not f.startswith(("lib/", "META-INF/", "assets/game/licenses/")) and len(d) > 4096):
        (out / f"part{i}").write_bytes(d)
        same += [(f, *x) for rom in ROMS for x in from_rom(out / f"part{i}", rom)]
    checks.append((not same, f"no data copied from either ROM {same[:5]}"))
    checks.append((len(games) == 2 and all(b"\0" + VERSION.encode() + b"\0" in d for d in games.values()), f"both games say {VERSION}"))
    # What it tells Android.
    said = run(tools / "aapt2", "dump", "badging", apk).decode("utf-8", "replace").replace("\r\n", "\n")
    number = sum(int(n) * m for n, m in zip(VERSION.split("."), (10000, 100, 1)))
    checks.append((f"package: name='{PACKAGE}' versionCode='{number}' versionName='{VERSION}'" in said, said.splitlines()[0]))
    checks.append((bool(re.search(rf"^(minSdkVersion|sdkVersion):'{OLDEST}'$", said, re.M)), f"for Android 8.0 and newer; made for {re.findall(r'targetSdkVersion:.(\d+)', said)}"))
    asks = re.findall(r"^uses-permission[\w-]*: name='([^']+)'", said, re.M)
    # AndroidX adds a permission only this app itself can hold; Android shows it to nobody.
    checks.append((not [a for a in asks if a != f"{PACKAGE}.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"], f"asks for no permission {asks}"))
    checks.append(("application-debuggable" not in said, "it cannot be debugged"))
    manifest = run(tools / "aapt2", "dump", "xmltree", apk, "--file", "AndroidManifest.xml").decode("utf-8", "replace")
    checks.append((all(w in manifest for w in (f'"{PACKAGE}.GameActivity"', f'"{PACKAGE}.ReduxActivity"', '":game"', '":redux"')), "each edition has a process of its own"))
    dex = b"".join(d for f, d in files.items() if f.endswith(".dex"))
    checks.append((all(f"Lorg/{w};".encode() in dex for w in ("earthboundbeginnings/port/GameActivity", "earthboundbeginnings/port/ReduxActivity", "earthboundbeginnings/port/TouchOverlay", "libsdl/app/SDLActivity")), "the game's Java is in it"))
    # Memory pages of 16 KB (Android 15 and newer phones): in the archive and inside each library.
    aligned = subprocess.run([str(tools / "zipalign"), "-c", "-P", "16", "4", str(apk)], capture_output=True).returncode == 0
    small = []
    for f, d in files.items():
        if f.endswith(".so"):
            (out / "library.so").write_bytes(d)
            loads = re.findall(r"^\s*LOAD\s.*\s(0x[0-9a-f]+)\s*$", run(llvm("readelf"), "-lW", out / "library.so").decode(), re.M)
            if not loads or min(int(a, 16) for a in loads) < 0x4000:
                small.append(f)
    checks.append((aligned and not small, f"16 KB pages {'' if aligned else 'archive not aligned'} {small}"))
    # Who signed it.
    signed = run(java, "-jar", tools / "lib/apksigner.jar", "verify", "--print-certs", "--min-sdk-version", OLDEST, apk).decode("utf-8", "replace")
    signers = re.findall(r"certificate SHA-256 digest: ([0-9a-f]{64})", signed)
    debug = "CN=Android Debug" in signed
    if KEYSTORE:
        secret = Path(os.environ["EBBR_KEYSTORE_PASS_FILE"]).resolve()
        der = run(JDK / "bin/keytool", "-exportcert", "-keystore", KEYSTORE, "-alias", os.environ["EBBR_KEY_ALIAS"], "-storepass:file", secret)
        checks.append((set(signers) == {hashlib.sha256(der).hexdigest()} and not debug, f"signed with the release key {signers[:1]}"))
    else:
        checks.append((debug and bool(signers) and apk.name.endswith("-debug.apk"), "signed with the debug key, and its name says so: not for players"))
    checks.append((apk.name == NAME and apk.with_name(apk.name + ".sha256").read_text() == f"{hashlib.sha256(apk.read_bytes()).hexdigest()}  {apk.name}\n", f"{apk.name} and its .sha256 are right"))
    for ok, what in checks:
        print("PASS " if ok else "FAIL ", what)
    print(out)
    return 0 if all(ok for ok, _ in checks) else 1


if __name__ == "__main__":
    sys.exit(main())
