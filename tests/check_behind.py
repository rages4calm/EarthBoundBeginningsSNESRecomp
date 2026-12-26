"""Walk about in places full of furniture and trees, hidden, and look for thin lines of the party on what stands in front
of it: a streak less than one game pixel high, at least four wide, with the same picture above it and below it.

    python -B tests/check_behind.py [--edition redux] [--places 12]     needs work/wide.srm, a save of yours (a copy)
"""
import argparse
import concurrent.futures
import functools
import os
import random
import subprocess
import sys
import time
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools")); sys.path.insert(0, str(ROOT / "tests"))
from check_widescreen import doors, start_at  # noqa: E402
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM, SAVES  # noqa: E402

COUCH = ["7195,3896 down", "7185,3896 down", "7195,3904 down+left", "7160,3904 right"]     # where it was found
FIRST, COUNT, K = 1560, 120, 4


def streaks(picture):
    """The longest streak around the leader, in game pixels."""
    h, w = picture.shape[0] // K, picture.shape[1] // K
    p = picture[88 * K:124 * K, (w // 2 - 24) * K:(w // 2 + 24) * K].astype(np.int32)
    p = p[..., 0] << 16 | p[..., 1] << 8 | p[..., 2]
    best = 0
    for high in range(1, K):
        above, below = p[:-high - 1], p[high + 1:]
        inside = np.all([p[1 + i:len(p) - high + i] != above for i in range(high)], axis=0)
        thin = inside & (above == below)
        for row in thin[thin.sum(1) > best]:
            edges = np.flatnonzero(np.diff(np.concatenate(([0], row, [0]))))
            best = max(best, int((edges[1::2] - edges[::2]).max()))
    return best / K


def walk(out, job):
    at, _, way = job.partition(" ")
    d = out / job.replace(",", "-").replace(" ", "-")
    (d / SAVES["native"]).mkdir(parents=True)
    (d / "shots").mkdir()
    (d / SAVES["native"] / "save.srm").write_bytes(start_at((ROOT / "work/wide.srm").read_bytes(), *map(int, at.split(","))))
    (d / "config.ini").write_text("[Graphics]\nOutputMethod = SDL-Software\n[Scrolling]\nSmooth = 1\n")
    pick, steps = random.Random(at), [f"press {way} 60"] if way else []
    while len(steps) < 12:
        steps.append(f"press {pick.choice(['up', 'down', 'left', 'right', 'up+left', 'up+right', 'down+left', 'down+right'])} {pick.randint(8, 40)}")
    (d / "script.txt").write_text("\n".join(["wait 400", "press start 4"] + ["wait 26", "press a 4"] * 22 + ["wait 460"] + steps + ["wait 9999"]) + "\n")
    count = 60 if way else COUNT
    env = os.environ | HIDDEN | {"SNESRECOMP_SCREENSHOT_DIR": str(d / "shots"), "SNESRECOMP_SCREENSHOT_FROM": str(FIRST), "SNESRECOMP_SCREENSHOT_TO": str(FIRST + count - 1)}
    with open(d / "log.txt", "wb") as log:
        code = subprocess.run([str((ROOT / EXES["native"]).with_suffix(".exe" if os.name == "nt" else "")), "--rom", str(ROM), "--data-dir", str(d), "--no-launcher", "--unpaced",
                               "--script", str(d / "script.txt"), "--exit-at-frame", str(FIRST + count + 3)],
                              cwd=d, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY).returncode
    found, seen = [], 0
    for f in sorted((d / "shots").glob("*.ppm")):
        p = np.asarray(Image.open(f))
        if p.shape[0] == 224 * K:
            seen += 1
            if (long := streaks(p)) >= 4:
                found.append((f.name, long))
                continue
        f.unlink()                          # only pictures with a streak are kept
    return job, code, seen, found


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--places", type=int, default=12)
    a.add_argument("--edition")             # read by tools/edition.py
    o = a.parse_args()
    out, bad = ROOT / "runs" / f"behind-{time.strftime('%Y%m%d-%H%M%S')}-{os.getpid()}", 0
    with concurrent.futures.ProcessPoolExecutor(4) as pool:
        for job, code, seen, found in pool.map(functools.partial(walk, out), COUCH + doors(ROM.read_bytes())[:o.places]):
            wrong = code != 0 or seen < 20 or bool(found)
            bad |= wrong
            print(f"{'BAD ' if wrong else 'ok  '} {job:20} {seen} pictures  exit {code}  streaks {found[:3]}{' ...' if len(found) > 3 else ''}", flush=True)
    print(out)
    return bad


if __name__ == "__main__":
    sys.exit(main())
