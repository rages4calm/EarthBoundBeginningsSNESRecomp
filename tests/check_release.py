"""Refuse a release zip that misses a file, holds one that must not ship, or does not start. Hidden, under a minute.

    python -B tests/check_release.py dist/earthbound-beginnings-<VERSION>-windows-x64.zip

It unpacks the zip into an empty folder and checks that copy: the exact list of files, private paths and names, the
marking keys, recomp-ui, data copied from the ROM, the version, and that the game plays from it with the owner's ROM.
"""
import getpass
import os
import re
import subprocess
import sys
import time
import zipfile
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "tests")]
from check_player_build import traces  # noqa: E402
from compare_builds import HIDDEN, LOW_PRIORITY, ROM  # noqa: E402

GAME, LAUNCHER = "EarthBoundBeginningsSNESRecomp.exe", "EarthBound Beginnings Launcher.exe"
TOP = {GAME, LAUNCHER, "README.md", "LICENSE", "THIRD-PARTY.md", "docs/CONTROLS.md"}
VERSION = (ROOT / "VERSION").read_text().strip()


def private(data):
    user, found = getpass.getuser().encode(), set()
    for text in (data, data.replace(b"\0", b"")):                      # 8-bit and UTF-16 text
        found.update(re.findall(rb"(?i)(?:[a-z]:[\\/]+|/[a-z]/)users[\\/]+[\w.-]+", text))
        if len(user) > 3 and re.search(rb"(?i)(?<![a-z])" + re.escape(user) + rb"(?![a-z])", text):
            found.add(user)
    return found


def from_rom(path):
    """Stretches of 32 or more bytes that are also in the ROM. Counting tables and padding are in every program."""
    rom, data = np.fromfile(ROM, np.uint8), np.fromfile(path, np.uint8)
    keys = np.unique(np.lib.stride_tricks.sliding_window_view(rom, 8).copy().view("<u8"))
    hit = np.isin(data[: len(data) // 8 * 8].view("<u8"), keys)
    edge = np.flatnonzero(np.diff(np.r_[0, hit.astype(np.int8), 0]))
    raw, found = rom.tobytes(), []
    for start, end in zip(edge[::2], edge[1::2]):
        part = data[start * 8:end * 8].tobytes()
        if end - start < 4 or len(set(part)) < 12:
            continue
        for at in range(0, len(part) - 31, 8):
            piece = part[at:at + 32]
            steps = {(b - a) & 255 for a, b in zip(piece[::2], piece[2::2])}
            if len(set(piece)) >= 12 and len(steps) > 2 and piece in raw:
                found.append((start * 8 + at, piece[:16].hex()))
    return found


def main():
    target = Path(sys.argv[1]).resolve()
    out = ROOT / "runs" / f"check-release-{time.strftime('%Y%m%d-%H%M%S')}"
    with zipfile.ZipFile(target) as z:
        names = z.namelist()
        assert not any(n.startswith("/") or ".." in n for n in names)
        z.extractall(out)
    folder = out / target.stem
    checks = []
    files = {f.relative_to(folder).as_posix() for f in folder.rglob("*") if f.is_file()}
    extra = {f for f in files - TOP if not re.fullmatch(r"licenses/[\w.-]+\.(txt|md)", f)}
    checks.append((TOP <= files and not extra and len(names) == len(files), f"{len(files)} files, all expected {sorted(TOP - files)} {sorted(extra)}"))
    found = {f: private((folder / f).read_bytes()) for f in files}
    checks.append((not any(found.values()), f"no private paths or names {[(f, v) for f, v in found.items() if v]}"))
    checks.append((not traces(folder), f"no marking keys {traces(folder)}"))
    game = (folder / GAME).read_bytes()
    checks.append((b"recomp_ui" not in game and b"ImGui" not in game and b"Dear ImGui" not in game, "no recomp-ui"))
    same = from_rom(folder / GAME) + from_rom(folder / LAUNCHER)
    checks.append((not same, f"no data copied from the ROM {same[:5]}"))
    readme = " ".join((folder / "README.md").read_text(encoding="utf-8").split())
    checks.append((all(w in readme for w in ("EBBR team's work", "unofficial", "ebbr.neocities.org/credits", "AI assistance", "never to the EBBR team", "No features will ever")),
                   "the README says whose work it is"))
    said = subprocess.run([str(folder / LAUNCHER), "--recomplauncher-prepare"], capture_output=True, text=True, timeout=60,
                          env=os.environ | {"COMPANION_DATA_ROOT": str(out / "launcher-data")}, stdin=subprocess.DEVNULL)
    checks.append((said.returncode in (0, 1, 2) and bool(said.stdout + said.stderr), f"the launcher starts (exit {said.returncode})"))
    run = subprocess.run([str(folder / GAME), "--rom", str(ROM), "--no-launcher", "--unpaced", "--exit-at-frame", "3000",
                          "--input-script", str(ROOT / "tests/inputs/first-battle.txt")], cwd=folder, env=os.environ | HIDDEN, stdin=subprocess.DEVNULL, capture_output=True, text=True,
                         timeout=120, creationflags=LOW_PRIORITY)
    log = run.stdout + run.stderr
    checks.append((run.returncode == 0 and VERSION in log, f"the game plays from the download and says {VERSION} (exit {run.returncode})"))
    percent = re.search(r'"processor":"S-CPU".*?"native_percent":([\d.]+)', log)
    checks.append((bool(percent) and float(percent[1]) > 90, f"it runs compiled code ({percent[1] if percent else '?'}%)"))
    for ok, what in checks:
        print("PASS " if ok else "FAIL ", what)
    print(out)
    return 0 if all(ok for ok, _ in checks) else 1


if __name__ == "__main__":
    sys.exit(main())
