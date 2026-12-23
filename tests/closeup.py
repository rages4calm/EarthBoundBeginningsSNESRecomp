"""Every frame of one fight, compiled against interpreted, in the same program. Hidden, under a minute.

    python -B tests/closeup.py GROUP FROM TO        after tests/battle_sweep.py GROUP; frames count from the start of the fight

Shows whether a difference the sweep found is a frame caught mid-work or a timing drift, and how long it lasts.
SNESRECOMP_LLE_BOUNCE=0 runs the same program interpreted, so both sides have the same toolkit. The stack is left out.
"""
import re
import shutil
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import battle_sweep as sweep  # noqa: E402

PARTS = ("wram.bin", "vram.bin", "cgram.bin", "oam.bin", "sram.bin", "fb.bgrx")


def main():
    group, first, last = map(int, sys.argv[1:4])
    found = sorted(sweep.ROOT.glob(f"runs/battles-*/group{group:03d}/native/dumps.txt"))
    if not found:
        raise SystemExit(f"run tests/battle_sweep.py {group} first")
    fight = found[-1].parent
    script = found[-1].read_text().splitlines()[:3] + [f"wait {first}"]
    script += [x for m in range(first, last) for x in (f"dump f{m:06d}", "wait 1")][:-1]
    out = sweep.ROOT / "runs" / f"closeup-{group}-{time.strftime('%Y%m%d-%H%M%S')}"
    sides = {"compiled": None, "interpreted": {"SNESRECOMP_LLE_BOUNCE": "0"}}
    inputs = (fight / "inputs.txt").read_text().splitlines()
    runs = [sweep.play("native", out / n, script, inputs, last + 700, fight.parent.parent / "start/saves/save9.sav", env) for n, env in sides.items()]
    if [r.wait(timeout=240) for r in runs] != [0, 0]:
        raise SystemExit(f"a run failed: {out}")
    for n in sides:
        percent = re.search(r'"processor":"S-CPU".*?"native_percent":([\d.]+)', (out / n / "log.txt").read_text(errors="replace"))
        print(f"{n}: {percent[1] if percent else '?'}% compiled")
    different = 0
    for m in range(first, last):
        said = []
        for part in PARTS:
            x, y = ((out / n / "dumps" / f"f{m:06d}.{part}").read_bytes() for n in sides)
            at = [i for i in range(len(x)) if x[i] != y[i] and not (part == "wram.bin" and 0x1C00 <= i < 0x2000)] if x != y else []
            if at:
                said.append(f"{part} {len(at)}: " + " ".join(f"{i:05X}:{x[i]:02X}/{y[i]:02X}" for i in at[:4]))
        if said:
            different += 1
            print(f"frame {m}  " + " | ".join(said))
    print(f"{different} of {last - first} frames differ")
    shutil.rmtree(out)
    return 1 if different else 0


if __name__ == "__main__":
    sys.exit(main())
