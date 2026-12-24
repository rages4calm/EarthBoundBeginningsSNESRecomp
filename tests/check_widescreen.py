"""Play a recorded stretch in widescreen, hidden, and hold it against the original picture (docs/WIDESCREEN.md).

    python -B tests/check_widescreen.py [--shape 16:9|21:9|32:9] [--inputs FILE] [--state FILE | --srm FILE] [--frames N]
                                        [--every N] [--edition redux]
                                        [--fight GROUP] [--after FRAME]
    python -B tests/check_widescreen.py --at 2000,1000 --by 2,0 [--at ...]    start a save there and glide by so many px a frame

--at needs work/wide.srm, a save of yours (a copy; it is not changed). Several places run at the same time, four at most.

  middle   every line's middle 256 columns are the same as when that line is drawn 256 wide (the engine's own check)
  sides    a tile shown at a side is the tile the game itself puts there when it scrolls in (the engine's own check)
  shown    how many frames were a map, a battle or left 256 wide, and why
Pictures land in the run folder: shown/ and one sheet.png.
"""
import argparse
import concurrent.futures
import os
import re
import struct
import subprocess
import sys
import time
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM, SAVES  # noqa: E402


def png(path, w, h, rgb):
    raw = b"".join(b"\0" + rgb[y * w * 3:(y + 1) * w * 3] for y in range(h))
    part = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + part(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + part(b"IDAT", zlib.compress(raw, 6)) + part(b"IEND", b""))


def rgb(path):
    kind, w, h, _, data = path.read_bytes().split(maxsplit=4)
    assert kind == b"P6" and int(h) == 224, path
    return int(w), data[-int(w) * 224 * 3:]


def start_at(srm, x, y):
    """The save with the hero somewhere else. Its checksum covers 0x52E bytes: a sum of bytes and an XOR of words."""
    d = bytearray(srm)
    block = d[:0x550]
    block[0x20 + 130:0x20 + 132], block[0x20 + 134:0x20 + 136] = x.to_bytes(2, "little"), y.to_bytes(2, "little")
    data, folded = block[0x20:0x54E], 0
    for i in range(0, len(data), 2):
        folded ^= data[i] | data[i + 1] << 8
    block[0x1C:0x20] = (sum(data) & 0xFFFF).to_bytes(2, "little") + folded.to_bytes(2, "little")
    at = 0
    for _ in range(2):                              # the save and its copy
        at = d.find(b"HAL Laboratory, inc.", at)
        if at < 0:
            break
        d[at:at + 0x54E] = block[:0x54E]
        at += 0x550
    return bytes(d)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--shape", default="16:9")
    a.add_argument("--inputs", type=Path, default=ROOT / "tests/inputs/first-battle.txt")
    a.add_argument("--state", type=Path)
    a.add_argument("--frames", type=int, default=21500)
    a.add_argument("--every", type=int, help="a picture every so many frames (850, with --at 80)")
    a.add_argument("--at", action="append", default=[])
    a.add_argument("--spread", type=int, help="so many places all over the world, one line for each")
    a.add_argument("--by", default="0,0")
    a.add_argument("--steps", type=int, default=240)
    a.add_argument("--fight", type=int, help="swap the enemies of the first battle for this group, and mash A")
    a.add_argument("--psi", default="", help="with --fight: the hero uses these battle actions, 420 frames each, such as 10,14")
    a.add_argument("--mash", action="store_true", help="press A all the time once the battle has started")
    a.add_argument("--after", type=int, default=0, help="no pictures before this frame")
    a.add_argument("--edition")   # read by tools/edition.py
    a.add_argument("--env", action="append", default=[])
    o = a.parse_args()
    d = ROOT / "runs" / f"wide-{o.shape.replace(':', 'x')}-{time.strftime('%Y%m%d-%H%M%S')}"
    if o.spread:
        rom, places = ROM.read_bytes(), []
        for i in range(32 * 80):                                    # sectors, 256x128 px, in an order that jumps about
            x, y = (i * 1117 % 2560) % 32, (i * 1117 % 2560) // 32
            blocks = [rom[0x160000 + (y >> 1 << 8) + x * 8 + k] for k in range(8)]
            if len(set(blocks)) > 4:                                # something is there
                places.append(f"{x * 256 + 128},{y * 128 + 64}")
        o.at = places[:o.spread]
    if not o.at:
        return run(d, o)
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        codes = list(pool.map(lambda at: run(d / at.replace(",", "-"), o, tuple(map(int, at.split(",")))), o.at))
    shots = [rgb(f)[:2] for at in o.at for f in sorted((d / at.replace(",", "-") / "shown").glob("*.ppm"))]
    sheet(d / "sheet.png", shots)
    print(d / "sheet.png")
    return max(codes)


def sheet(path, shots):
    if not shots:
        return
    w, across = shots[0][0], max(1, 1700 // shots[0][0])
    shots, rows = [s for s in shots if s[0] == w], []
    for i in range(0, len(shots), across):
        line = shots[i:i + across] + [(w, bytes(w * 224 * 3))] * (across - len(shots[i:i + across]))
        rows += [b"".join(s[1][y * w * 3:(y + 1) * w * 3] for s in line) for y in range(224)]
    png(path, w * across, len(rows), b"".join(rows))


def run(d, o, at=None):
    (d / "shown").mkdir(parents=True)
    (d / "config.ini").write_text(f"[Graphics]\nOutputMethod = SDL-Software\n[Widescreen]\nEnabled = 1\nShape = {o.shape}\n[Rewind]\nEnabled = 0\n")
    if at:
        (d / SAVES["native"]).mkdir()
        (d / SAVES["native"] / "save.srm").write_bytes(start_at((ROOT / "work/wide.srm").read_bytes(), *at))
        dx, dy = map(int, o.by.split(","))
        script, frames = ["wait 400", "press start 4"] + ["wait 26", "press a 4"] * 22 + ["wait 400"], 1900 + o.steps
        if dx or dy:
            script += ["poke 9e33 1800", "poke 98a5 0200"]      # the camera follows object 24, the hero
        for i in range(1, o.steps + 1 if dx or dy else 1):
            word = lambda v: (v & 0xFFFF).to_bytes(2, "little").hex()
            script += [f"poke {a:x} {word(v)}" for a, v in ((0xBBE, at[0] + dx * i), (0xBFA, at[1] + dy * i))] + ["wait 1"]
        script += ["wait 20", "quit"]
    else:
        script, frames = ["wait 1"], o.frames
        if o.fight is not None:
            from battle_sweep import COUNT, GROUP, enemies
            ids = enemies(ROM.read_bytes(), o.fight)
            script = [f"until16 {GROUP:x} == 1 14000", f"poke {GROUP:x} {o.fight.to_bytes(2, 'little').hex()}",
                      f"poke {COUNT:x} {b''.join(v.to_bytes(2, 'little') for v in [len(ids), *ids]).hex()}"]
            hero, enemy, full = 0x9FAC, 0x9FAC + 8 * 78, "e703" * 6      # HP and PP that never run out
            for n, action in enumerate(map(int, filter(None, o.psi.split(",")))):
                if not n:
                    script += ["wait 60", f"forcepoke {hero + 17:x} {full}", f"forcepoke {enemy + 17:x} {full}", f"forcepoke {hero + 42:x} ff00"]
                script += [f"forcepoke {hero + 4:x} {action.to_bytes(2, 'little').hex()}",
                           f"forcepoke {hero + 8:x} {action - 9:02x}", "wait 420"]            # which power: numbered like the actions
    (d / "script.txt").write_text("\n".join(script) + "\n")
    played = o.inputs
    if o.mash:
        played = d / "inputs.txt"
        rows = [r for r in o.inputs.read_text().splitlines() if r[:1].isdigit() and int(r.split()[0]) < 12900]
        played.write_text("\n".join(rows + [f"{f + k} {b}" for f in range(12900, o.frames, 12) for k, b in ((0, "A"), (4, "-"))]) + "\n")
    exe = (ROOT / EXES["native"]).with_suffix(".exe" if os.name == "nt" else "")
    args = [str(exe), "--rom", str(ROM), "--data-dir", str(d), "--no-launcher", "--unpaced", "--script", str(d / "script.txt"),
            "--exit-at-frame", str(frames)] + ([] if at or o.inputs.name == "none" else ["--input-script", str(played)])
    args += ["--load-state", str(o.state)] if o.state else []
    env = os.environ | HIDDEN | {"SNESRECOMP_WS_CENTER": "1", "SNESRECOMP_WS_AUDIT": "1", "EBBR_WS_LOG": "1",
                         "EBBR_WS_SHOTS": str(o.every or (80 if at else 850))}
    env |= dict(e.split("=", 1) for e in o.env)
    with open(d / "log.txt", "wb") as log:
        code = subprocess.run(args, cwd=d, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY).returncode
    log = (d / "log.txt").read_text(errors="replace")
    for f in (d / "shown").glob("*.ppm"):
        if int(f.stem) < max(1450 if at else 0, o.after):       # 1450: the save has loaded
            f.unlink()
    shots = [rgb(f) for f in sorted((d / "shown").glob("*.ppm"))]
    if not at:
        sheet(d / "sheet.png", shots)
    wide = [x for x in log.splitlines() if x.startswith("[wide]")]
    ends = [x for x in log.splitlines() if re.match(r"\[ws_(center|audit)\]", x)]
    if o.spread:
        late = [x for x in wide if int(x.split()[2][:-1]) > 1450]
        judged = [re.search(r"([1-9]\d*) judged, (\d+) mismatched", x) for x in ends]
        middle = [int(m[1]) for x in ends if (m := re.search(r"wide lines, (\d+) differ", x))]
        print(f"exit {code}  {d.name:>10}  judged {sum(int(m[1]) for m in judged if m):5}  wrong {sum(int(m[2]) for m in judged if m)}"
              f"  middle {middle}  refused {sum('differs from' in x for x in late)}  battles {sum(': battle' in x for x in late)}", flush=True)
        return code
    print(f"exit {code}, pictures {len(shots)}, {d}")
    print("\n".join(wide[-12:]))
    print("\n".join(ends[-8:]))
    return code


if __name__ == "__main__":
    sys.exit(main())
