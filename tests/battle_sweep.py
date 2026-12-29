"""Fight chosen enemy groups on both builds and compare them. Hidden; it changes memory only in its own test runs.

    python -B tests/battle_sweep.py 5 40 120        these groups
    python -B tests/battle_sweep.py --spread 24     24 groups spread over all of them

--edition redux fights in Redux. It plays tests/inputs/first-battle.txt to just before the first battle, saves there, and from that state swaps the enemies
as the battle starts. The buttons are a plain A mash, so fights are won or lost as they come. With --capture the
native build also records which code was still interpreted (tools/entries.py reads that).
"""
import argparse
import contextlib
import io
import os
import re
import subprocess
import sys
import time
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "tools"))
from compare_builds import BUILDS, EXES, HIDDEN, LOW_PRIORITY, ROM, check  # noqa: E402
from edition import INPUTS, NAME, ROOT, SUFFIX, offset  # noqa: E402

GROUPS, LAST = 0x10C60D, 483                     # pointers to the enemy lists, 8 bytes a group
GROUP, COUNT = 0x4A8C, 0x9F8A                    # the enemy ids follow the count
FIGHTERS = 0x9FAC + 8 * 78                       # the first enemy in the fight; its id comes first
BEFORE = {"ebbr": 12400, "redux": 15450}[NAME]    # frame of the state; the battle starts within the next 600
OUT = ROOT / "runs" / f"battles{SUFFIX}-{time.strftime('%Y%m%d-%H%M%S')}"


def enemies(rom, group):
    at = int.from_bytes(rom[GROUPS + group * 8:][:3], "little")
    at = offset(at, len(rom))
    ids = []
    while rom[at] != 0xFF and len(ids) < 16:
        ids += [int.from_bytes(rom[at + 1:at + 3], "little")] * rom[at]
        at += 3
    return ids


def for_reference(state, folder):
    """A copy of the port's save state with the toolkit's plain name tag: the reference does not know the ROM version in Redux's
    (src/game_rtl.c). The tag is 32 bytes at 16, and a checksum closes the file."""
    d = bytearray(state.read_bytes())
    d[16:48] = bytes(d[16:48]).split(b"\0")[0].split(b" ")[0].ljust(32, b"\0")
    d[-4:] = zlib.crc32(d[:-4]).to_bytes(4, "little")
    (folder / "start.sav").write_bytes(d)
    return folder / "start.sav"


def play(name, folder, script, inputs, frames, state=None, env=None):
    folder.mkdir(parents=True)
    if state and name == "reference":
        state = for_reference(state, folder)
    (folder / "dumps").mkdir()
    (folder / "test.ini").write_text("[Graphics]\nOutputMethod = SDL-Software\n")
    (folder / "dumps.txt").write_text("\n".join(script) + "\n")
    (folder / "inputs.txt").write_text("\n".join(inputs) + "\n")
    exe = (ROOT / EXES[name]).with_suffix(".exe" if os.name == "nt" else "")
    log = open(folder / "log.txt", "wb")
    return subprocess.Popen([str(exe), "--rom", str(ROM), "--config", str(folder / "test.ini"), "--data-dir", str(folder), "--no-launcher", "--unpaced",
                             "--input-script", str(folder / "inputs.txt"), "--script", str(folder / "dumps.txt"), "--exit-at-frame", str(frames)]
                            + (["--load-state", str(state)] if state else []),
                            cwd=folder, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY,
                            env=os.environ | HIDDEN | BUILDS[name] | {"SNESRECOMP_DUMP_DIR": str(folder / "dumps"),
                                                                      "SNESRECOMP_STATE_TRACE": str(folder / "trace.csv")} | (env or {}))


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("groups", type=int, nargs="*")
    p.add_argument("--spread", type=int)
    p.add_argument("--offset", type=int, default=0, help="shifts --spread to other groups")
    p.add_argument("--frames", type=int, default=2400)
    p.add_argument("--capture", action="store_true")
    a = p.parse_args()
    rom = ROM.read_bytes()
    lists = {}
    for g in range(LAST + 1):
        if any(enemies(rom, g)):
            lists.setdefault(tuple(enemies(rom, g)), g)                # one group for each different set of enemies
    lists = list(lists.values())
    groups = a.groups or [lists[(a.offset + i * len(lists) // a.spread) % len(lists)] for i in range(a.spread)]
    print(f"{len(groups)} of {len(lists)} different groups")
    first = INPUTS.read_text().splitlines()
    assert play("native", OUT / "start", [f"wait {BEFORE}", "savestate 9", "wait 30", "quit"], first, BEFORE + 100).wait(timeout=120) == 0
    state = OUT / f"start/saves{SUFFIX}/save9.sav"
    before = [f"{int(r.split()[0]) - BEFORE} {r.split()[1]}" for r in first if r[:1].isdigit() and BEFORE < int(r.split()[0]) < BEFORE + 700]
    mash = [f"{f + k} {b}" for f in range(710, a.frames, 16) for k, b in ((0, "A"), (5, "-"))]
    waiting, running, bad = list(groups), {}, []
    while waiting or running:
        while waiting and len(running) < 2:                       # two fights at a time, two builds each
            g = waiting.pop(0)
            ids = enemies(rom, g)
            word = lambda v: v.to_bytes(2, "little").hex()
            script = [f"until16 {GROUP:x} == 1 900", f"poke {GROUP:x} {word(g)}", f"poke {COUNT:x} {word(len(ids))}{''.join(map(word, ids))}"]
            for m in range(300, 1501, 300):                       # three frames in a row, as in compare_builds.py
                script += [f"wait {298 if m > 300 else 300}"] + [x for k in range(3) for x in (f"dump f{m + k:06d}", "wait 1")][:-1]
            folder = OUT / f"group{g:03d}"
            running[g] = {b: play(b, folder / b, script, before + mash, a.frames, state,
                                  {"SNESRECOMP_TIER2_CAPTURE": "1", "SNESRECOMP_TIER2_MANIFEST": str(folder / "cap.json"),
                                   "SNESRECOMP_TIER2_JOURNAL": str(folder / "cap.jsonl")} if a.capture and b == "native" else None) for b in BUILDS}
        for g, procs in list(running.items()):
            if all(q.poll() is not None for q in procs.values()):
                del running[g]
                with contextlib.redirect_stdout(io.StringIO()) as said:
                    code = check(OUT / f"group{g:03d}", any(q.returncode for q in procs.values()))
                seen = [d.read_bytes()[FIGHTERS:FIGHTERS + 2] for d in (OUT / f"group{g:03d}/native/dumps").glob("*.wram.bin")]
                if not any(int.from_bytes(x, "little") in enemies(rom, g) for x in seen):
                    code = 1
                    print(f"          group {g:3}: the enemy never appeared, so this proves nothing")
                percent = re.search(r'"processor":"S-CPU".*?"native_percent":([\d.]+)', (OUT / f"group{g:03d}/native/log.txt").read_text(errors="replace"))
                print(f"{'same     ' if code == 0 else 'DIFFERENT'} group {g:3}  enemies {enemies(rom, g)}  compiled {percent[1] if percent else '?'}%", flush=True)
                if code:
                    bad.append(g)
                    print("   " + "\n   ".join(said.getvalue().strip().splitlines()[-10:]))
        time.sleep(0.05)
    print(f"{len(groups)} fights, {len(bad)} different {bad or ''}\n{OUT}")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
