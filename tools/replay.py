"""Play a recorded session again on both builds and compare them, hidden.

    python -B tools/replay.py "../EarthBound Beginnings Playtest/diagnostics" [SESSION] [--every 600]

SESSION is the number in session-<number>.txt; without it, the newest one. A session is one stretch from power-on and
one more after every state load or reset. Each stretch must give the same game state in the native and the reference
build, and the same work RAM the owner's own game had (hashes-<number>.txt). A session played with "No slowdown" on is only
held against the owner's own game: the reference build has the console's timing.
"""
import argparse
import os
import re
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from compare_builds import ROOT, run  # noqa: E402


def fnv(data):
    h = 2166136261
    for b in data:
        h = (h ^ b) * 16777619 & 0xFFFFFFFF
    return h


def stretches(folder, session):
    """[(first frame, last frame, inputs, state, {frame: hash})], in the order they were played."""
    log = (folder / f"session-{session}.txt").read_text(errors="replace")
    jumps = [(int(a), int(b), sav, seg) for a, b, sav, seg in re.findall(r"^(\d+) RESUME from (\d+) (\S+) (\S+)$", log, re.M)]
    rows = [(int(r[0]), int(r[1], 16)) for r in (l.split() for l in (folder / f"hashes-{session}.txt").read_text().splitlines())
            if len(r) == 5 and r[0].isdigit()]
    out, begin = [], (0, folder / f"inputs-{session}.txt", None)
    for at, before, sav, seg in jumps + [(None, None, None, None)]:
        mine = {}
        while rows and (at is None or rows[0][0] <= before) and (not mine or rows[0][0] > max(mine)):
            f, h = rows.pop(0)
            mine[f] = h
        out.append((begin[0], before if at is not None else max(mine, default=begin[0]), begin[1], begin[2], mine))
        if at is not None:
            begin = (at, folder / seg, folder / sav)
    return out


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("folder", type=Path)
    p.add_argument("session", nargs="?")
    p.add_argument("--every", type=int, default=600, help="a multiple of 60")
    p.add_argument("--timeout", type=int, default=600)
    a = p.parse_args()
    session = a.session or max((f.stem[8:] for f in a.folder.glob("session-*.txt")), key=int)
    srm = a.folder / f"start-{session}.srm"
    bad = 0
    fast = "\n# without slowdown: 1\n" in (a.folder / f"session-{session}.txt").read_text(errors="replace")
    if fast:
        os.environ["EBBR_REPLAY_NO_SLOWDOWN"] = "1"                  # play it on the timing it was made with
    for n, (first, last, inputs, state, hashes) in enumerate(stretches(a.folder, session), 1):
        frames = last - first
        print(f"\n== stretch {n}: frames {first} to {last}{f', from {state.name}' if state else ''}")
        if frames <= 2 * a.every:
            print("too short to check, skipped")
            continue
        out = ROOT / "runs" / f"replay-{session}-{n}-{time.strftime('%H%M%S')}"
        differs = run(out, inputs, frames, a.every, a.timeout, srm if not state and srm.exists() else None,
                   state.resolve() if state else None, first)
        if differs and fast:
            print("played without slowdown, so the reference build, on the console's timing, may differ")
        bad |= differs and not fast
        checked = wrong = 0
        for f in sorted((out / "native/dumps").glob("f*.wram.bin")):
            want = hashes.get(first + int(f.name[1:7]))
            if want is None:
                continue
            checked += 1
            if fnv(f.read_bytes()) != want:
                wrong += 1
                if wrong == 1:
                    print(f"differs from the session as it was played at frame {first + int(f.name[1:7])}")
        print(f"against the session as it was played: {checked} compared, {wrong} different")
        bad |= wrong > 0 or not checked
    print("\nREPLAY:", "FAILED" if bad else "same as played" + ("" if fast else ", and the same on both builds"))
    return int(bool(bad))


if __name__ == "__main__":
    sys.exit(main())
