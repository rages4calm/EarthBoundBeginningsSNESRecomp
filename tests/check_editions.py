"""Both editions in one folder, started directly: each keeps its own saves, save states and remembered ROM. Hidden.

    python -B tests/check_editions.py          under a minute; needs work/build and work/build-redux
"""
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))
from compare_builds import HIDDEN, LOW_PRIORITY  # noqa: E402
from edition import EDITIONS, INPUTS, ROOT  # noqa: E402

OUT = ROOT / "runs" / f"check-editions-{time.strftime('%Y%m%d-%H%M%S')}"
ENDING = ".exe" if os.name == "nt" else ""


def play(name, script, frames, rom=None):
    """From the folder itself, with the player's defaults: no --data-dir and no --config."""
    (OUT / "script.txt").write_text("\n".join(script) + "\n")
    args = [str(OUT / (EDITIONS[name]["target"] + ENDING)), "--no-launcher", "--unpaced", "--input-script", str(INPUTS),
            "--script", str(OUT / "script.txt"), "--exit-at-frame", str(frames)] + (["--rom", str(rom)] if rom else [])
    p = subprocess.run(args, cwd=OUT, env=os.environ | HIDDEN, stdin=subprocess.DEVNULL, capture_output=True, text=True,
                       errors="replace", timeout=180, creationflags=LOW_PRIORITY)
    (OUT / f"log-{name}-{'first' if rom else 'again'}.txt").write_text(p.stdout + p.stderr, encoding="utf-8")
    return p.returncode, p.stdout + p.stderr


def files(folder):
    return {f.name: f.read_bytes() for f in (OUT / folder).glob("*") if f.is_file()}


def main():
    OUT.mkdir(parents=True)
    for name, e in EDITIONS.items():
        shutil.copyfile(ROOT / f"work/build{e['suffix']}" / (e["target"] + ENDING), OUT / (e["target"] + ENDING))
        (OUT / (e["target"] + ENDING)).chmod(0o755)
    faults, kept = [], {}
    for name, e in EDITIONS.items():
        code, _ = play(name, ["wait 6000", "savestate 3", "wait 30"], 6100, ROOT / e["rom"])
        mine = files(f"saves{e['suffix']}")
        faults += [f"{name}: {what}" for what, bad in {
            f"exit {code}": code, "no battery save": not any(mine.get("save.srm", b"")), "no save state": "save3.sav" not in mine,
            "ROM not remembered": not (OUT / f"rom{e['suffix']}.cfg").exists()
            or Path((OUT / f"rom{e['suffix']}.cfg").read_text().strip()) != ROOT / e["rom"]}.items() if bad]
        kept[name] = mine
    if files("saves") != kept["ebbr"]:
        faults.append("Redux changed EBBR's saves")
    for name, e in EDITIONS.items():                        # without --rom: each finds its own again
        code, log = play(name, ["wait 60"], 100)
        if code or e["rom"] not in log:
            faults.append(f"{name}: exit {code}, did not start its own ROM again")
    print("FAIL  " + "; ".join(faults) if faults else "PASS  each edition has its own saves, save states and ROM")
    print(OUT)
    return int(bool(faults))


if __name__ == "__main__":
    sys.exit(main())
