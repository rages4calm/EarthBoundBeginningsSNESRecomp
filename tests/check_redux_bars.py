"""Play the Redux scenes with black bars that src/redux_bars.c puts right, and others with bars that Redux does right itself.

    python -B tests/check_redux_bars.py [scene ...] [--exe folder] [--pictures]

Each scene is played with the fix and without. With it, the bars must grow from nothing, go away before the end, and never
show for a moment only. Without it, the first four must go wrong as they do on the ROM. Needs work/wide.srm, a save of your own
made in the game, and a build made with tools/build.sh --edition redux.
"""
import argparse
import concurrent.futures
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.argv += ["--edition", "redux"]
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import HIDDEN, LOW_PRIORITY, ROM, TARGET  # noqa: E402

RUNS = ROOT / "runs/redux-bars"
FULL, STUBS = [0x59] * 14, [0x4D] * 10


def save(x, y, items=(), money=200, flags=(), clear=(), level=None, party=(1,), hurt=None):
    """The save with the leader at x, y, these goods (or for each person: goods) and event flags, and the checksum put right."""
    d = bytearray((ROOT / "work/wide.srm").read_bytes())
    b, game = d[:0x550], 0x20
    people, events = game + 473, game + 473 + 570
    word = lambda at, v: b.__setitem__(slice(at, at + 2), (v & 0xFFFF).to_bytes(2, "little"))
    word(game + 130, x), word(game + 134, y), word(game + 138, 0)
    b[game + 60:game + 64] = money.to_bytes(4, "little")
    if tuple(party) != (1,):
        n, six = len(party), lambda who: bytes(list(who) + [0] * (6 - len(party)))
        b[game + 122:game + 128] = b[game + 150:game + 156] = six(party)
        b[game + 156:game + 162] = six(p - 1 for p in party)
        b[game + 174] = b[game + 175] = n
    for p in party:
        at, own = people + 95 * (p - 1), items[p] if isinstance(items, dict) else items
        b[at + 35:at + 49] = bytes(own[i] if i < len(own) else 0 for i in range(14))
        b[at + 49:at + 53] = bytes(4)
        if level:
            b[at + 5] = level
        for k in (10, 69, 71):
            word(at + k, 200)
    if hurt:
        for k in (69, 71):
            word(people + 95 * (hurt - 1) + k, 30)
    for n in flags:
        b[events + (n - 1) // 8] |= 1 << (n - 1) % 8
    for n in clear:
        b[events + (n - 1) // 8] &= ~(1 << (n - 1) % 8)
    total, mixed = 0, 0
    for i in range(0x20, 0x54E, 2):
        total += b[i] + b[i + 1]
        mixed ^= b[i] | b[i + 1] << 8
    word(0x1C, total), word(0x1E, mixed)
    at = 0
    for _ in range(2):                                          # the save and its spare copy
        at = d.find(b"HAL Laboratory, inc.", at)
        d[at:at + 0x54E] = b[:0x54E]
        at += 0x550
    return bytes(d)


def more(n):
    return ["wait 56", "press a 4"] * n


def talk(face, hold, presses, *after):
    return [f"press {face} {hold}", f"wait {16 - hold if hold < 10 else 4}", "press a 4", *more(presses), *after]


LEAVE = ("wait 60", "press down 50", "wait 60")
NO = ["wait 56", "press right 4", "wait 10", "press a 4"]
HOUSE = dict(party=(1, 2, 4), clear=(935, 923))
# name: (how Redux itself goes wrong: "twice" is a second close right behind the first, 13 frames more; the save, the buttons)
SCENES = {
    "bird-free": ("twice", save(8043, 9040, FULL), talk("up", 4, 4) + NO + more(4) + ["wait 100"]),
    **{f"room-for-{n}": ("flash", save(5344, 9264, {p: FULL[:13] if p <= n else FULL for p in range(1, 5)}, 900, clear=(887, 921), flags=(861,), party=range(1, n + 2)),
                         talk("up", 4, 14, "wait 160")) for n in (1, 2, 3)},
    # Redux before 2026-12-29 went wrong in these
    "bird": (None, save(8043, 9040, FULL), talk("up", 4, 7, *LEAVE)),
    "ticket": (None, save(5344, 9264, FULL, 900, clear=(887, 921), flags=(861,)), talk("up", 4, 11, *LEAVE)),
    "ticket-two": (None, save(5344, 9264, FULL, 900, clear=(887, 921), flags=(861,), party=(1, 2)), talk("up", 4, 11, *LEAVE)),
    "hotel": (None, save(7088, 88, (), 3, clear=(879,)), talk("up", 4, 4, *LEAVE)),
    "survey": (None, save(5970, 5630, (), 50, flags=(851,)), talk("up", 4, 8, "wait 100")),
    "survey-full": (None, save(5970, 5630, FULL, 50, flags=(851,)), talk("up", 4, 5, "wait 100")),
    "mouthwash": (None, save(7605, 6106, FULL, 900, flags=(878,)), talk("right", 20, 5, "wait 100")),
    "stubs": (None, save(5344, 9290, STUBS, 900, clear=(887, 921, 895), flags=(861,)), ["press up 30", "wait 10", "press x 4", *more(8), "wait 100"]),
    "stubs-tank": (None, save(5344, 9290, STUBS, 900, clear=(887, 895), flags=(861, 921)), ["press up 30", "wait 10", "press x 4", *more(6), "wait 100"]),
    "dragon": (None, save(6784, 1272, (), 50, flags=(2,), clear=(187, 813), level=10), talk("up", 20, 2, "wait 100")),
    "house": (None, save(7656, 744, (), 50, hurt=1, **HOUSE), ["press left 60", *more(18), "wait 50", "press a 4", "wait 58"]),
    # the ways beside them
    "ticket-room": (None, save(5344, 9264, (), 900, clear=(887, 921), flags=(861,)), talk("up", 4, 14, "wait 100")),
    "hotel-no": (None, save(7088, 88, (), 3, clear=(879,)), talk("up", 4, 2) + NO + more(4) + ["wait 100"]),
    "stub-one": (None, save(5344, 9290, STUBS[:1], 900, clear=(887, 921, 895), flags=(861,)), ["press up 30", "wait 10", "press x 4", *more(5), "wait 100"]),
    "dragon-first": (None, save(6784, 1272, (), 50, clear=(2, 187, 813), level=10), talk("up", 20, 3, "wait 100")),
    "house-well": (None, save(7656, 744, (), 50, **HOUSE), ["press left 60", *more(5), "wait 60"]),
}
START = ["wait 400", "press start 4", *["wait 26", "press a 4"] * 12, "wait 216"]


def play(exe, folder, sram, buttons, fix, pictures=False):
    """The bars on every frame where they changed: (frame, on)."""
    shutil.rmtree(folder, ignore_errors=True)
    for name in ("saves-redux", "dumps", "pictures"):
        (folder / name).mkdir(parents=True)
    (folder / "saves-redux/save.srm").write_bytes(sram)
    (folder / "config.ini").write_text(f"[Graphics]\nOutputMethod = SDL-Software\n[Scrolling]\nSmooth = 0\nNoSlowdown = 0\n[Redux]\nFixBars = {fix}\n")
    steps = START + buttons
    (folder / "buttons.txt").write_text("\n".join([*steps, "wait 9999"]) + "\n")
    end = sum(int(s.split()[-1]) + s.startswith("press") for s in steps)
    env = os.environ | HIDDEN | {"SNESRECOMP_WRAM_TRACE_FILE": str(folder / "ram.jsonl"), "SNESRECOMP_DUMP_DIR": str(folder / "dumps")}
    if pictures:
        env |= {"SNESRECOMP_FRAME_BMP_DIR": str(folder / "pictures"), "SNESRECOMP_FRAME_BMP_START": "980", "SNESRECOMP_FRAME_BMP_STEP": "4"}
    with open(folder / "log.txt", "wb") as log:
        code = subprocess.run([str(exe), "--rom", str(ROM), "--data-dir", str(folder), "--no-launcher", "--unpaced", "--script", str(folder / "buttons.txt"),
                               "--exit-at-frame", str(end)], cwd=folder, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log,
                              creationflags=LOW_PRIORITY, timeout=300).returncode
    on, out = 0, []
    for line in open(folder / "ram.jsonl"):
        if '"0x0001f"' in line:
            e = json.loads(line)
            now = int(e["val"], 16) >> 2 & 1
            if now != on and e["f"] >= 980:
                out.append((e["f"], now))
            on = now
    return code, out, end


def verdict(changes):
    """stay: still on at the end. flash: on for less than the 26 frames it takes to open and close them."""
    if changes and changes[-1][1]:
        return "stay"
    starts, stops = [f for f, on in changes if on], [f for f, on in changes if not on]
    return "flash" if any(b - a < 26 for a, b in zip(starts, stops)) else None


def main():
    p = argparse.ArgumentParser()
    p.add_argument("scenes", nargs="*")
    p.add_argument("--exe", default="work/build-redux")
    p.add_argument("--pictures", action="store_true")
    o = p.parse_args()
    exe = (ROOT / o.exe / TARGET).with_suffix(".exe" if os.name == "nt" else "")
    jobs = [(name, fix) for name in o.scenes or SCENES for fix in (1, 0)]

    def run(job):
        name, fix = job
        return play(exe, RUNS / f"{name}-{fix}", *SCENES[name][1:], fix, o.pictures)

    bad, closed = 0, {}
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        for (name, fix), (code, changes, end) in zip(jobs, pool.map(run, jobs)):
            got, want = verdict(changes), None if fix else SCENES[name][0]
            if fix:
                closed[name] = changes[-1:]
            elif not got and changes and closed[name] and changes[-1][0] - closed[name][0][0] == 13:
                got = "twice"
            good = code == 0 and got == want and (changes or name == "mouthwash")
            bad += not good
            print("ok  " if good else "BAD ", f"{name:13} fix {'on ' if fix else 'off'} exit {code} bars", *[f"{'on' if on else 'off'}@{f}" for f, on in changes],
                  f"end@{end}", got or "right", flush=True)
    if bad:
        raise SystemExit(f"{bad} wrong")
    print("all right")


if __name__ == "__main__":
    main()
