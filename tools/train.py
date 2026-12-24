"""Play the instrumented build (tools/build.sh --train) through known parts of the game and save which code is busy to
work/ebbr.profdata (work/ebbr-redux.profdata). The release build is then optimized for it: the same program, laid out
better. The file stays on this PC.

It plays the opening and first battle, 20 fights spread over all of them, and the owner's recorded sessions if there are any.
"""
import os
import re
import shutil
import subprocess
import sys
import time

from edition import INPUTS, NAME, ROOT, SUFFIX

os.environ["EBBR_BUILD"] = f"work/build{SUFFIX}-train"
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "tests")]
from battle_sweep import BEFORE, COUNT, GROUP, LAST, enemies, play  # noqa: E402
from compare_builds import ROM  # noqa: E402

OUT = ROOT / "runs" / f"train{SUFFIX}-{time.strftime('%Y%m%d-%H%M%S')}"


def finish(jobs, at_once=3):
    running = []
    while jobs or running:
        while jobs and len(running) < at_once:
            running.append(jobs.pop(0)())
        for q in [q for q in running if q.poll() is not None]:
            assert q.returncode == 0, q.args
            running.remove(q)
        time.sleep(0.05)


def main():
    raw = ROOT / f"work/build{SUFFIX}-train/pgo-raw"
    shutil.rmtree(raw, ignore_errors=True)
    rom = ROM.read_bytes()
    first = INPUTS.read_text().splitlines()
    assert play("native", OUT / "start", [f"wait {BEFORE}", "savestate 9", "wait 30", "quit"], first, BEFORE + 100).wait() == 0
    before = [f"{int(r.split()[0]) - BEFORE} {r.split()[1]}" for r in first if r[:1].isdigit() and BEFORE < int(r.split()[0]) < BEFORE + 700]
    mash = [f"{f + k} {b}" for f in range(710, 2400, 16) for k, b in ((0, "A"), (5, "-"))]
    word = lambda v: v.to_bytes(2, "little").hex()
    different = list({tuple(enemies(rom, g)): g for g in range(LAST + 1) if any(enemies(rom, g))}.values())
    jobs = [lambda: play("native", OUT / "first", ["wait 1"], first, 21500)]
    for g in different[4::len(different) // 20]:
        ids = enemies(rom, g)
        script = [f"until16 {GROUP:x} == 1 900", f"poke {GROUP:x} {word(g)}", f"poke {COUNT:x} {word(len(ids))}{''.join(map(word, ids))}"]
        jobs.append(lambda g=g, script=script: play("native", OUT / f"group{g}", script, before + mash, 2400, OUT / f"start/saves{SUFFIX}/save9.sav"))
    owner = ROOT.parent / "EarthBound Beginnings Playtest/diagnostics"
    for f in (owner.glob("inputs-*.txt") if NAME == "ebbr" else ()):
        rows = f.read_text().splitlines()
        last = max(int(m[1]) for r in rows if (m := re.match(r"(\d+)\s", r)))
        jobs.append(lambda f=f, rows=rows, last=last: play("native", OUT / f.stem, ["wait 1"], rows, last + 60))
    finish(jobs)
    subprocess.run(["llvm-profdata", "merge", "-o", str(ROOT / f"work/ebbr{SUFFIX}.profdata"), *map(str, raw.glob("*.profraw"))], check=True)
    print(f"work/ebbr{SUFFIX}.profdata written from {len(list(OUT.iterdir()))} runs")


if __name__ == "__main__":
    main()
