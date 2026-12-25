"""Walk in all eight directions, hidden, and measure in the pictures that go to the screen how far the ground moves
each frame. Even = every step is the walking speed; the console's own picture moves 1, 1, 2, 1, 2 ... On a frame the game
does not finish in time the ground stands still and then moves twice as far. That is the game's own slowdown, counted as late.
The middle of the hero must be the same picture with the setting on and off: the party does not shake.

    python -B tests/check_smooth.py [--edition redux] [--at 1400,9226] [--wide 16:9] [--run]

Needs work/wide.srm, a save of yours (a copy; it is not changed). Every direction runs with the setting on and off, four at a time.
"""
import argparse
import concurrent.futures
import os
import re
import subprocess
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools")); sys.path.insert(0, str(ROOT / "tests"))
from check_widescreen import start_at  # noqa: E402
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM, SAVES  # noqa: E402

WAYS = ["up", "up+right", "right", "down+right", "down", "down+left", "left", "up+left"]
STEP = {"up": (0, -1), "down": (0, 1), "left": (-1, 0), "right": (1, 0)}
FIRST, COUNT = 1560, 40


def walk(d, way, smooth, o):
    d = d / f"{way.replace('+', '-')}-{'on' if smooth else 'off'}"
    (d / SAVES["native"]).mkdir(parents=True)
    (d / "shots").mkdir()
    (d / SAVES["native"] / "save.srm").write_bytes(start_at((ROOT / "work/wide.srm").read_bytes(), *map(int, o.at.split(","))))
    (d / "config.ini").write_text(f"[Graphics]\nOutputMethod = SDL-Software\n[Widescreen]\nEnabled = {int(bool(o.wide))}\nShape = {o.wide or 'fit'}\n[Scrolling]\nSmooth = {int(smooth)}\nNoSlowdown = {int(smooth and not o.slowdown)}\n")
    held = way + ("+y" if o.run else "")
    (d / "script.txt").write_text("\n".join(["wait 400", "press start 4"] + ["wait 26", "press a 4"] * 22 + ["wait 460", f"press {held} 200", "wait 2000"]) + "\n")
    env = os.environ | HIDDEN | {"EBBR_SMOOTH_LOG": "1", "SNESRECOMP_SCREENSHOT_DIR": str(d / "shots"), "SNESRECOMP_SCREENSHOT_FROM": str(FIRST), "SNESRECOMP_SCREENSHOT_TO": str(FIRST + COUNT)}
    with open(d / "log.txt", "wb") as log:
        code = subprocess.run([str((ROOT / EXES["native"]).with_suffix(".exe" if os.name == "nt" else "")), "--rom", str(ROM), "--data-dir", str(d), "--no-launcher", "--unpaced",
                               "--script", str(d / "script.txt"), "--exit-at-frame", str(FIRST + COUNT + 5)],
                              cwd=d, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY).returncode
    pictures = [np.asarray(Image.open(f).convert("L"), dtype=np.int16) for f in sorted((d / "shots").glob("*.ppm"))]
    k = pictures[0].shape[0] // 224 if pictures else 1
    h, w = 224 * k, pictures[0].shape[1] if pictures else 0
    dx, dy = (sum(STEP[p][a] for p in way.split("+")) for a in (0, 1))
    left, top = w // 2 - 128 * k, 0
    # The ground, without the hero in the middle.
    moved = []
    for a, b in zip(pictures, pictures[1:]):
        best = None
        for n in range(0, 4 * k + 1):
            x, y = dx * n, dy * n
            m = 5 * k
            cut = lambda p, x, y: p[top + m + y:h - m + y, left + m + x:left + 256 * k - m + x]
            e = np.abs(cut(b, 0, 0) - cut(a, x, y))
            e[84 * k:128 * k, 96 * k:150 * k] = 0
            s = float(e.mean())
            if best is None or s < best[0]:
                best = (s, n / k)
        moved.append(best[1])
    hero = [p[100 * k:108 * k, w // 2 - 3 * k:w // 2 + 3 * k].repeat(4 // k, 0).repeat(4 // k, 1) for p in pictures]
    return d.name, code, k, moved, hero, (d / "log.txt").read_text(errors="replace")


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--at", default="1400,9226")
    a.add_argument("--wide", default="")
    a.add_argument("--run", action="store_true", help="hold Y as well, which runs in Redux")
    a.add_argument("--slowdown", action="store_true", help="keep the game's own slowdown")
    a.add_argument("--ways", default=",".join(WAYS))
    a.add_argument("--edition")   # read by tools/edition.py
    o = a.parse_args()
    out, bad, heroes = ROOT / "runs" / f"smooth-{time.strftime('%Y%m%d-%H%M%S')}-{os.getpid()}", 0, None
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        for name, code, k, moved, hero, log in pool.map(lambda j: walk(out, *j, o), [(w, s) for w in o.ways.split(",") for s in (True, False)]):
            while moved and not moved[-1]:                          # walked into something
                moved.pop()
            moved, late = moved[:-1], 0
            while 0 in moved[:-1]:
                del moved[moved.index(0):moved.index(0) + 2]
                late += 1
            steps = sorted(set(moved))
            even = len(moved) >= 12 and steps[-1] - steps[0] <= 0.25 and steps[0] > 0
            smooth = name.endswith("-on")
            still = smooth or late or all(np.array_equal(a, b) for a, b in zip(heroes[:24], hero))   # later the scenery can pass in front
            heroes = hero
            # A diagonal step differs from a pixel only once in 36 frames, so there the old picture can look even too.
            wrong = code != 0 or len(moved) < 12 or not still or (not even if smooth else even and "-" not in name[:-4])
            bad |= wrong
            lost = len(re.findall(r"^\[smooth\] (?:%s): .*place -1" % "|".join(map(str, range(FIRST, FIRST + COUNT))), log, re.M))
            print(f"{'BAD ' if wrong else 'ok  '} {name:16} {k}x  steps {' '.join(f'{v:g}' for v in moved[:16])}  average {np.mean(moved or [0]):.3f} over {len(moved)}  late {late}  unplaced {lost}{'' if still else '  HERO DIFFERS'}", flush=True)
    print(out)
    return bad


if __name__ == "__main__":
    sys.exit(main())
