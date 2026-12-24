"""How the port runs: start-up time, evenness of the frames, slow frames and processor time. Nothing appears on screen.

    python -B tools/measure.py EXE[=label] ... [--config "Graphics:FramePacing=vrr" ...] [--frames 1500] [--runs 3] [--unpaced]

A real window on an invisible desktop, silent, controllers blocked. Each --config line goes into the settings file of a new
player. --unpaced measures only processor time per frame, on the first battle. Runs take turns, so a busy PC hurts all alike.
"""
import argparse
import csv
import os
import re
import shutil
import statistics as st
import subprocess
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from compare_builds import HIDDEN, LOW_PRIORITY, ROM, ROOT  # noqa: E402
from edition import INPUTS  # noqa: E402


def one(exe, extra, frames, unpaced, folder):
    folder.mkdir(parents=True)
    env = os.environ | {k: v for k, v in HIDDEN.items() if k != "SDL_VIDEODRIVER"} | {"SNESRECOMP_FRAME_TIMING": str(folder / "t.csv")}
    if unpaced:
        env = os.environ | HIDDEN
        extra = ["Graphics:OutputMethod=SDL-Software"] + extra
    args = [str(exe), "--rom", str(ROM), "--data-dir", str(folder), "--no-launcher", "--input-script", str(INPUTS),
            "--exit-at-frame", str(frames)] + (["--unpaced"] if unpaced else [])
    if extra:
        lines = []
        for e in extra:
            section, line = e.split(":", 1)
            lines += [f"[{section}]", line]
        (folder / "mine.ini").write_text("\n".join(lines) + "\n")
        args += ["--config", str(folder / "mine.ini")]
    log = folder / "log.txt"
    if unpaced:
        with open(log, "w") as f:
            subprocess.run(args, cwd=folder, env=env, stdin=subprocess.DEVNULL, stdout=f, stderr=f, creationflags=LOW_PRIORITY, timeout=300)
    else:
        subprocess.run([sys.executable, "-B", str(ROOT / "tools/hidden_desktop.py"), str(folder), str(log), *args], env=env | {"HIDDEN_NORMAL": "1"}, timeout=300)
    text = log.read_text(errors="replace")
    out = {}
    for name, what in (("start", "first frame simulated"), ("window", "window created")):
        m = re.search(rf"\[host \+([\d.]+)s\] {what}", text)
        out[name + " ms"] = float(m[1]) * 1000 if m else None
    m = re.search(r"seconds=([\d.]+) fps=([\d.]+) cpu_seconds=([\d.]+)", text)
    if m:
        out["cpu ms/frame"] = float(m[3]) * 1000 / frames
        out["fps"] = float(m[2])
    if (folder / "t.csv").exists():
        rows = list(csv.DictReader(open(folder / "t.csv")))
        key = next(k for k in rows[0] if "present" in k and "seconds" in k and "alpha" not in k) if rows else None
        stamp = next((k for k in rows[0] if k in ("completed_seconds", "present_seconds", "timestamp_seconds", "seconds")), key)
        rows = rows[200:]
        t = [float(r[stamp]) for r in rows]
        # How far each frame was from its due time after the one before, in ms. The game itself holds a few frames longer.
        due = 1000 / float((re.search(r"refresh lock.*?game at ([\d.]+) Hz", text) or ["", "60.098812"])[1])
        off = [(b - a) * 1000 - due * float(r["guest_periods"]) for a, b, r in zip(t, t[1:], rows)]
        size = sorted(abs(x) for x in off)
        out |= {"uneven sd": st.pstdev(off), "uneven p95": size[int(len(size) * .95)], "uneven p99": size[int(len(size) * .99)], "uneven max": size[-1],
                "over 2 ms": sum(x > 2 for x in size)}
    out["screen"] = (re.search(r"renderer initialized: (.*)", text) or ["", "?"])[1]
    return out


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("exe", nargs="+")
    p.add_argument("--config", action="append", default=[], help="several settings of one case: separate them with ;")
    p.add_argument("--frames", type=int, default=1500)
    p.add_argument("--runs", type=int, default=3)
    p.add_argument("--unpaced", action="store_true")
    a = p.parse_args()
    cases = [(e.split("=")[0], c) for e in a.exe for c in (a.config or [""])]
    base = ROOT / "runs" / f"measure-{time.strftime('%Y%m%d-%H%M%S')}"
    got = {c: [] for c in cases}
    for n in range(a.runs):
        for i, c in enumerate(cases if n % 2 == 0 else cases[::-1]):
            got[c].append(one(Path(c[0]).resolve(), [x for x in c[1].split(";") if x], a.frames, a.unpaced, base / f"{n}-{i}"))
    for c, rows in got.items():
        print(f"\n{Path(c[0]).stem} {c[1] or 'defaults'}   [{rows[0]['screen']}]")
        for k in rows[0]:
            v = [r.get(k) for r in rows]
            if k != "screen" and all(x is not None for x in v):
                print(f"  {k:13} {st.median(v):8.3f}   ({', '.join(f'{x:.3f}' for x in v)})")
    print(base)


if __name__ == "__main__":
    main()
