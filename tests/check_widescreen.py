"""Play a recorded stretch in widescreen, hidden, and hold it against the original picture (docs/WIDESCREEN.md).

    python -B tests/check_widescreen.py [--shape 16:9|21:9|32:9] [--inputs FILE] [--state FILE | --srm FILE] [--frames N]
                                        [--every N] [--edition redux]
                                        [--fight GROUP] [--after FRAME]
    python -B tests/check_widescreen.py --house | --rooms 12 | --spread 12    with --tour --twin: rooms and places, all four sides
    python -B tests/check_widescreen.py --at 2000,1000 --by 2,0 [--at ...]    start a save there and glide by so many px a frame

--at needs work/wide.srm, a save of yours (a copy; it is not changed). Several places run at the same time, four at most.

  middle   every line's middle 256 columns are the same as when that line is drawn 256 wide (the engine's own check)
  sides    a tile shown at a side is the tile the game itself puts there when it scrolls in (the engine's own check)
  shown    how many frames were a map, a battle or left 256 wide, and why
  rooms    with --at and --by or --tour: what a side shows is held against the original picture once the camera has got there. "cut": black,
           though the room goes on there. "other": something is shown that is not connected to the room.
  sprites  with --twin: the same moments in 4:3. An object the original shows must be there (enemies come
           by chance, so not they), and be drawn in the same pieces, with
           the same priorities.
--spread takes places outdoors and in, --rooms takes what lies behind the doors of the game, one place for each room.
Pictures land in the run folder: shown/ and one sheet.png.
"""
import argparse
import concurrent.futures
import os
import re
import shutil
import struct
import subprocess
import sys
import time
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM, SAVES  # noqa: E402

QUIET, TWIN_STEP = LOW_PRIORITY | (0x08000000 if os.name == 'nt' else 0), 25     # low priority, no console window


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


def doors(rom):
    """Where the doors of the game lead, one place for each 256x256 px of the map, in an order that jumps about."""
    word, found = lambda a: rom[a] | rom[a + 1] << 8, {}
    for i in range(32 * 40):
        at = (word(0x100000 + 4 * i) | rom[0x100002 + 4 * i] << 16) & 0x3FFFFF
        for k in range(word(at) if at else 0):
            if rom[at + 4 + 5 * k] == 2:
                to = 0xF0000 + word(at + 5 + 5 * k)
                x, y = (word(to + 8) & 0x3FFF) * 8, (word(to + 6) & 0x3FFF) * 8
                if x < 8192 and y < 10240:
                    found.setdefault((x >> 8, y >> 8), f"{x},{y}")
    places = [found[k] for k in sorted(found)]
    return [places[i * 379 % len(places)] for i in range(len(places))]


def world(rom):
    """The game's map: which block is at (bx, by), 256x320 of them, and which tile set belongs there (as World() in src/widescreen.c)."""
    def byte(a):
        return rom[(a & 0x3FFFFF) + (0x400000 if len(rom) > 0x400000 and a >> 16 < 0x40 else 0)]
    word = lambda a: byte(a) | byte(a + 1) << 8
    high = [byte(0xC0A18E) << 16 | word(a) for a in (0xC0A193, 0xC0A19D)]
    table, sets = word(0xC0A1DB) | byte(0xC0A1DD) << 16, word(0xC008F8) | byte(0xC008FA) << 16
    low = [word(table + 4 * k) | byte(table + 4 * k + 2) << 16 for k in range(8)]

    def block(bx, by):
        if not (0 <= bx < 256 and 0 <= by < 320):
            return None
        at = by >> 3 << 8 | bx
        return byte(sets + (by >> 2) * 32 + (bx >> 3)) >> 3, (byte(high[by >> 2 & 1] + at) >> (by & 3) * 2 & 3) << 8 | byte(low[by & 7] + at)
    return block


def dark(pixels):
    return max(pixels) <= 56


def rooms(log, shots, block):
    """Hold the sides against what the middle showed there at another moment. shots: {frame: (width, pixels)}, block: see world()."""
    taken = re.findall(r"\[shot\] (\d+) camera (-?\d+) (-?\d+) (\w+)", log)
    cams = {int(f): (int(x), int(y)) for (f, x, y, show), after in zip(taken, [*taken[1:], taken[-1:] and taken[-1]])
            if show == after[3] == "field"}                     # not the last one before a battle: the map darkens

    def part(f, bx, by, x0, x1):
        """The rows of a map block as far as columns x0 to x1 of picture f show it, and which part of the block that is."""
        w, data = shots[f]
        cx, cy, side = *cams[f], (shots[f][0] - 256) // 2
        l, r, t, b = max(bx * 32 - cx, x0), min(bx * 32 + 32 - cx, x1), max(by * 32 - cy, 0), min(by * 32 + 32 - cy, 224)
        if r - l < 4 or b - t < 4:
            return None
        return (l + cx - bx * 32, r + cx - bx * 32, t + cy - by * 32, b + cy - by * 32), \
            [data[(y * w + l + side) * 3:(y * w + r + side) * 3] for y in range(t, b)]

    frames, seen, cut, other = [f for f in sorted(shots) if f in cams], {}, [], []
    for f in frames:
        cx, cy = cams[f]
        for by in range(cy + 31 >> 5, cy + 224 >> 5):
            for bx in range(cx + 31 >> 5, cx + 256 >> 5):
                rows = part(f, bx, by, 0, 256)[1]
                if (bx, by) not in seen or dark(b"".join(rows)):    # someone can walk through a black one, never the other way round
                    seen[bx, by] = None if dark(b"".join(rows)) else rows
    # Which blocks are black: the same block looks the same everywhere in a tile set.
    looks, parts = {}, {}

    def kind(at, tiles):
        """Where another tile set begins, the game itself shows block 0 of the one that is loaded."""
        what = block(*at)
        return what if what is None or what[0] == tiles else (tiles, 0)

    def tiles_at(f):
        return (block(cams[f][0] + 128 >> 5, cams[f][1] + 112 >> 5) or (0,))[0]

    def reach(start, tiles, unknown):
        """Everything that hangs together with the filled blocks of the middle. Each stretch of the map is worked out once."""
        found = set()
        for first in start:
            if first in found:
                continue
            if (first, tiles, unknown) not in parts:
                stretch, todo = {first}, [first]
                while todo:
                    x, y = todo.pop()
                    for near in ((x + i, y + j) for i in (-1, 0, 1) for j in (-1, 0, 1)):
                        if near not in stretch and (what := kind(near, tiles)) and looks.get(what, unknown):
                            stretch.add(near)
                            todo.append(near)
                parts.update(((at, tiles, unknown), stretch) for at in stretch)
            found |= parts[first, tiles, unknown]
        return found

    for f in frames:
        for by in range(cams[f][1] + 31 >> 5, cams[f][1] + 224 >> 5):
            for bx in range(cams[f][0] + 31 >> 5, cams[f][0] + 256 >> 5):
                what = kind((bx, by), tiles_at(f))
                looks[what] = looks.get(what, True) and bool(seen[bx, by])      # someone may stand on a black one
    for f in frames:
        cx, cy = cams[f]
        side = (shots[f][0] - 256) // 2
        high = range(cy >> 5, cy + 223 + 32 >> 5)
        start = [(bx, by) for by in high for bx in range(cx >> 5, cx + 255 + 32 >> 5) if (p := part(f, bx, by, 0, 256)) and not dark(b"".join(p[1]))]

        tiles = tiles_at(f)
        sure, perhaps = reach(start, tiles, False), reach(start, tiles, True)
        for by in high:
            for bx in (*range(cx - side >> 5, cx + 31 >> 5), *range(cx + 256 >> 5, cx + 256 + side + 31 >> 5)):
                p = part(f, bx, by, -side, 0) if bx * 32 < cx else part(f, bx, by, 256, 256 + side)
                if not p or not block(bx, by):                  # past the end of the map the game shows block 0
                    continue
                (l, r, t, b), rows = p
                black, there = dark(b"".join(rows)), seen.get((bx, by))
                if black and there and (bx, by) in sure and not dark(b"".join(row[l * 3:r * 3] for row in there[t:b])):
                    cut.append((f, bx * 32, by * 32))
                if not black and looks.get(kind((bx, by), tiles)) and (bx, by) not in perhaps:
                    other.append((f, bx * 32, by * 32))
    return cut, other


def sprites(d, plain):
    """The same moments in widescreen (d) and in 4:3 (plain): who is there, and in which pieces they are drawn."""
    moments = same = pictures = 0
    wrong = []
    for a in sorted((d / "dumps").glob("*.wram.bin")):
        name, both = a.name.split(".")[0], []
        for folder in (d, plain):
            get = lambda kind: (folder / "dumps" / f"{name}.{kind}").read_bytes()
            ram, oam = get("wram.bin"), get("oam.bin")
            word = lambda at: ram[at] | ram[at + 1] << 8
            signed = lambda v: v - 65536 if v > 32767 else v
            # who: script, place in the world, place on the screen, hidden behind what
            who = [(word(0xA62 + i), word(0xB8E + i), word(0xBCA + i), signed(word(0xB16 + i)), signed(word(0xB52 + i)), word(0x2BAA + i))
                   for i in range(0, 60, 2) if word(0xA62 + i) != 0xFFFF]
            pieces = sorted((oam[4 * i], oam[4 * i + 1], oam[4 * i + 3] & 0xFE, oam[512 + i // 4] >> i % 4 * 2 & 2)
                            for i in range(128) if not oam[512 + i // 4] >> i % 4 * 2 & 1 and oam[4 * i + 1] < 224)
            number = [word(0x2C9A + i) for i in range(0, 60, 2) if word(0xA62 + i) != 0xFFFF]        # of the person; 0x8000 on: enemies
            both.append((sorted((*w, n) for w, n in zip(who, number) if -48 < w[3] < 304 and -8 < w[4] < 304), pieces, get("fb.bgrx"), number))
        (wide, wide_pieces, wide_picture, numbers), (old, old_pieces, old_picture, _) = both
        moments += 1
        for w in old:
            # Somewhere else is fine: people walk. So is one 64 px or more below the screen: he is made on the way there.
            if w[6] < 0x8000 and w[6] not in numbers and w[4] < 288:
                wrong.append(f"{name}: person {w[6]} at {w[1]},{w[2]} is missing")
        if wide == old:                                  # nobody has taken another step yet
            same += 1
            pictures += wide_picture == old_picture
            if wide_pieces != old_pieces:
                wrong.append(f"{name}: drawn in other pieces")
    return moments, same, pictures, wrong


def main():
    a = argparse.ArgumentParser()
    a.add_argument("--shape", default="16:9")
    a.add_argument("--inputs", type=Path, default=ROOT / "tests/inputs/first-battle.txt")
    a.add_argument("--state", type=Path)
    a.add_argument("--frames", type=int, default=21500)
    a.add_argument("--every", type=int, help="a picture every so many frames (850, with --at 80)")
    a.add_argument("--at", action="append", default=[])
    a.add_argument("--spread", type=int, help="so many places all over the world, one line for each")
    a.add_argument("--rooms", type=int, help="so many rooms behind doors, one line for each")
    a.add_argument("--house", action="store_true", help="the rooms upstairs in the first house, with --tour --twin")
    a.add_argument("--skip", type=int, default=0, help="with --spread and --rooms: leave out the first so many places")
    a.add_argument("--twin", action="store_true", help="with --at and the like: play it in 4:3 too, and compare the sprites")
    a.add_argument("--by", default="0,0")
    a.add_argument("--tour", action="store_true", help="with --at and the like: look round to all four sides instead of --by")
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
        o.at = places[o.skip:o.skip + o.spread]
    if o.house:
        o.at, o.tour, o.twin = ["7960,3430", "8112,3936", "8160,3944"], True, True
    if o.rooms:
        o.at = doors(ROM.read_bytes())[o.skip:o.skip + o.rooms]
    if not o.at:
        return run(d, o)
    with concurrent.futures.ThreadPoolExecutor(4) as pool:
        codes = list(pool.map(lambda at: run(d / at.replace(",", "-"), o, tuple(map(int, at.split(",")))), o.at))
    shots = [rgb(f)[:2] for at in o.at for f in sorted((d / at.replace(",", "-") / "shown").glob("*.ppm"))]
    sheet(d / "sheet.png", shots)
    print(d / "sheet.png")
    print(f"{sum(c == 0 for c in codes)} of {len(codes)} places without a fault")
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


def run(d, o, at=None, wide=1):
    (d / "shown").mkdir(parents=True)
    (d / "config.ini").write_text(f"[Graphics]\nOutputMethod = SDL-Software\n[Widescreen]\nEnabled = {wide}\nShape = {o.shape}\n[Rewind]\nEnabled = 0\n"
                                  "[Scrolling]\nSmooth = 0\nNoSlowdown = 0\n")
    if at:
        (d / SAVES["native"]).mkdir()
        (d / SAVES["native"] / "save.srm").write_bytes(start_at((ROOT / "work/wide.srm").read_bytes(), *at))
        dx, dy = map(int, o.by.split(","))
        path = [(dx * i, dy * i) for i in range(1, o.steps + 1 if dx or dy else 1)]
        if o.tour:                                              # left, right, back, up, down, back
            legs = ((-1, 0, 96), (1, 0, 192), (-1, 0, 96), (0, -1, 64), (0, 1, 128), (0, -1, 64))
            path, x, y = [(0, 0)] * 40, 0, 0
            for lx, ly, far in legs:
                for _ in range(far // 4):
                    x, y = x + lx * 4, y + ly * 4
                    path.append((x, y))
        script, frames = ["wait 400", "press start 4"] + ["wait 26", "press a 4"] * 22 + ["wait 400"], 1900 + 3 * len(path)
        if o.twin:
            (d / "dumps").mkdir()
            for i in range(12):
                script += [f"dump m{i:02}", f"wait {TWIN_STEP}"]
            frames += 12 * (TWIN_STEP + 2)
        if path:
            script += ["poke 9e33 1800", "poke 98a5 0200"]      # the camera follows object 24, the hero
        for dx, dy in path:
            word = lambda v: (v & 0xFFFF).to_bytes(2, "little").hex()
            script += [f"poke {a:x} {word(v)}" for a, v in ((0xBBE, at[0] + dx), (0xBFA, at[1] + dy))] + ["wait 1"]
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
    env = os.environ | HIDDEN | {"SNESRECOMP_WS_CENTER": "1", "SNESRECOMP_WS_AUDIT": "1", "EBBR_WS_LOG": "1", "SNESRECOMP_DUMP_DIR": str(d / "dumps"),
                         "EBBR_WS_SHOTS": str(o.every or (20 if o.tour else 80 if at else 850))}
    env |= dict(e.split("=", 1) for e in o.env)
    with open(d / "log.txt", "wb") as log:
        code = subprocess.run(args, cwd=d, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=QUIET).returncode
    log = (d / "log.txt").read_text(errors="replace")
    for f in (d / "shown").glob("*.ppm"):
        if int(f.stem) < max(1450 if at else 0, o.after):       # 1450: the save has loaded
            f.unlink()
    shots = [rgb(f) for f in sorted((d / "shown").glob("*.ppm"))]
    if not at:
        sheet(d / "sheet.png", shots)
    wide = [x for x in log.splitlines() if x.startswith("[wide]")]
    ends = [x for x in log.splitlines() if re.match(r"\[ws_(center|audit)\]", x)]
    if not wide:
        return code
    faults, extra = [], ""
    if at:
        cut, other = rooms(log, {int(f.stem): rgb(f) for f in (d / "shown").glob("*.ppm")}, world(ROM.read_bytes()))
        faults += [f"cut {x}" for x in cut] + [f"other {x}" for x in other]
        extra = f"  cut {len(cut)} other {len(other)}"
        if o.twin:
            plain = d.parent / f"{d.name}-4x3"
            code |= run(plain, o, at, 0)
            moments, same, pictures, wrong = sprites(d, plain)
            faults += wrong
            extra += f"  sprites: {moments} moments, {same} comparable, {pictures} pictures the same, wrong {len(wrong)}"
            for folder in (d, plain) if not wrong else ():
                shutil.rmtree(folder / "dumps")
    if o.spread or o.rooms:
        late = [x for x in wide if int(x.split()[2][:-1]) > 1450]
        judged = [re.search(r"([1-9]\d*) judged, (\d+) mismatched", x) for x in ends]
        middle = [int(m[1]) for x in ends if (m := re.search(r"wide lines, (\d+) differ", x))]
        print(f"exit {code}  {d.name:>10}  judged {sum(int(m[1]) for m in judged if m):5}  wrong {sum(int(m[2]) for m in judged if m)}"
              f"  middle {middle}  refused {sum('differs from' in x for x in late)}  battles {sum(': battle' in x for x in late)}{extra}"
              + "".join(f"\n      {x}" for x in faults[:4]), flush=True)
        return code or bool(faults) or sum(int(m[2]) for m in judged if m) > 0 or any(middle)
    print(f"exit {code}, pictures {len(shots)}, {d}")
    print("\n".join(wide[-12:]))
    print("\n".join(ends[-8:]))
    print("\n".join([extra.strip(), *faults[:12]]).strip())
    return code or bool(faults)


if __name__ == "__main__":
    sys.exit(main())
