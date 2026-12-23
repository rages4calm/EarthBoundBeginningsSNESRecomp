"""The owner's marking keys (src/playtest.c) in work/build-play: complete when switched on, nothing when not. Hidden.

    python -B tests/check_marks.py

Then it plays the recorded session again with tools/replay.py, with a save state loaded in the middle.
"""
import os
import struct
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import HIDDEN, LOW_PRIORITY, ROM  # noqa: E402

EXE = (ROOT / "work/build-play/EarthBoundBeginningsSNESRecomp").with_suffix(".exe" if os.name == "nt" else "")
OUT = ROOT / "runs" / f"check-marks-{time.strftime('%Y%m%d-%H%M%S')}"
SCRIPT = ["wait 7600", "key b 3", "wait 30", "key n 3", "wait 30", "key , 3", "wait 300", "savestate 9", "wait 900",
          "loadstate 9", "wait 1500", "key b 3", "wait 60", "quit"]


def start(name, on):
    d = OUT / name
    (d / "diagnostics" if on else d).mkdir(parents=True)
    if on:
        (d / "diagnostics/on.txt").write_text("on\n")
    (d / "script.txt").write_text("\n".join(SCRIPT) + "\n")
    (d / "test.ini").write_text("[Graphics]\nOutputMethod = SDL-Software\n")
    log = open(d / "log.txt", "wb")
    env = {k: v for k, v in os.environ.items() if k != "EBBR_DIAG_DIR"} | HIDDEN | {"EBBR_DIAG_NOTE": "a test note"}
    return d, subprocess.Popen([str(EXE), "--rom", str(ROM), "--data-dir", str(d), "--config", str(d / "test.ini"), "--no-launcher",
                                "--unpaced", "--input-script", str(ROOT / "tests/inputs/first-battle.txt"), "--script", str(d / "script.txt")],
                               cwd=d, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY)


def main():
    (on, p1), (off, p2) = start("on", True), start("off", False)
    codes = p1.wait(timeout=300), p2.wait(timeout=300)
    d, checks = on / "diagnostics", []
    marks = sorted(d.glob("mark-*.sav"))
    log = "".join(f.read_text() for f in d.glob("session-*.txt"))
    checks.append((codes == (0, 0), f"both end by themselves {codes}"))
    checks.append((not (off / "diagnostics").exists() and not list(off.rglob("mark-*")), "not switched on: the keys leave nothing"))
    checks.append((len(marks) == 2 and all(m.stat().st_size > 200000 for m in marks), f"{len(marks)} marks with their save states"))
    checks.append(("#1\n" in log and "#2\n" in log and " PLACE " in log and " RESUME " in log and "# build " in log,
                   "session log: build, places, both marks, the loaded state"))
    for m in marks:
        raw = m.with_suffix(".bmp").read_bytes() if m.with_suffix(".bmp").exists() else b""
        clip = list(m.with_name(m.stem + "-motion").glob("*.png"))
        checks.append((len(raw) > 100000 and len(set(raw[54:])) > 8 and len(clip) == 90,
                       f"{m.stem}: picture {struct.unpack('<ii', raw[18:26]) if raw else None}, {len(clip)} pictures before it"))
    prompt = "".join(f.read_text() for f in d.glob("mark-*-prompt.md"))
    checks.append(("a test note" in prompt and bool(marks) and marks[0].name in prompt, "the text for the agent has the note and the files"))
    for ok, what in checks:
        print("PASS " if ok else "FAIL ", what)
    print(log[-900:])
    replay = subprocess.run([sys.executable, "-B", str(ROOT / "tools/replay.py"), str(d)]).returncode if marks else 1
    print(OUT)
    return 0 if all(ok for ok, _ in checks) and replay == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
