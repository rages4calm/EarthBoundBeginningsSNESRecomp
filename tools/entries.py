"""Find routines the game reaches only through stored pointers, and list them in recomp/entries.txt.

    python -B tools/entries.py [CAPTURE.json ...] [--write] [--edition redux]

The toolkit's static_seed.py follows calls and jump tables from the reset vector. EarthBound also stores routine
addresses: in the battle action table, in event scripts, and as constants that are called later. Sources here:

  battle  the 318 battle actions at $D5:7B68, 12 bytes each, routine at +8
  script  event script commands $42 (call a routine) and $08 (per-frame routine), with a 24-bit address
  const   behind a return and starting with REP #$31, the way every routine of the game's compiler does
  near    behind a return and named by a constant or a call in its own bank
  run     calls and closing jumps to unlisted code, from coverage captures of real runs

All are entered with 16-bit registers except those from runs, which carry their own widths. A wrong guess is harmless:
the compiled code only runs when the game really jumps there with those widths. --write: update recomp/entries.txt and
add new routines to recomp/symbols.toml with static_seed.py --entries. Only addresses and widths are written.
"""
import json
import re
import shutil
import subprocess
import sys
from collections import Counter
from pathlib import Path

from edition import NAME, RECOMP, ROM, ROOT, SUFFIX, offset

LIST = RECOMP / "entries.txt"
SYMBOLS = RECOMP / "symbols.toml"
# Banks known to hold code: EarthBound's own, then the ones each edition's patch added.
CODE = {0xC0, 0xC1, 0xC2, 0xC3, 0xC4, 0xEF} | {"ebbr": {0xF3, 0xF4, 0xF5, 0xF7, 0xF8, 0xF9},
                                               "redux": {0xF6, 0xF7, 0xF8, 0xF9}}[NAME]
# Jumps through a pointer with nothing left on the stack: what they reach is a whole routine, as after a call.
TAIL_JUMPS = {0x80A0F6, 0x809ABA, 0xC08518, 0xC09D9E}
ENDS = (0x60, 0x6B)                                                                # RTS, RTL
NOT_CODE = (0x00, 0x02, 0x42, 0xDB, 0xFF)


def main():
    rom = ROM.read_bytes()
    place = lambda a: offset(a, len(rom))
    at = lambda a: rom[place(a)]
    banks = b"\x80" + bytes(sorted(CODE))
    code_end = {b: b << 16 | 0xFFFF for b in CODE}
    found = {}                                             # (address, M, X) -> source

    def add(a, source, m=0, x=0):
        if a >> 16 in CODE and at(a) not in NOT_CODE:
            found.setdefault((a, m, x), source)

    for i in range(318):
        add(int.from_bytes(rom[0x157B68 + i * 12 + 8:][:3], "little"), "battle")
    behind = lambda a: a & 0xFFFF and at(a - 1) in ENDS
    for b in sorted(CODE):
        start = place(b << 16)
        bank = rom[start:start + 0x10000]
        for m in re.finditer(rb"\xc2\x31", bank):
            a = b << 16 | m.start()
            if behind(a):
                add(a, "const")
        for m in re.finditer(rb"(?=[\xa9\xa2\xa0\x20\xf4](..))", bank, re.S):
            a = b << 16 | int.from_bytes(m[1], "little")
            if behind(a) and a <= code_end[b]:
                add(a, "near")
        for m in re.finditer(rb"(?=[\x42\x08](..[" + re.escape(banks) + rb"]))", bank, re.S):
            a = int.from_bytes(m[1], "little")
            a = a | 0xC00000 if a >> 16 == 0x80 else a
            if behind(a):
                add(a, "script")
    for path in [p for p in sys.argv[1:] if not p.startswith("--")]:
        for d in json.loads(Path(path).read_text())["discoveries"]:
            if d["fallback_reason"] != "missing_entry" or d["emulation"]:
                continue
            if d["site_kind"] != "call_gap" and int(d["site_pc24"], 16) not in TAIL_JUMPS:
                continue
            a = int(d["target_pc24"], 16)
            if a >> 16 in CODE | {0x80} and at(a) not in NOT_CODE:
                found[a, int(d["entry_mx"][1]), int(d["entry_mx"][3])] = "run"
    if LIST.exists():                                      # what earlier runs found stays
        for a, m, x in re.findall(r"^([0-9A-F]{6}) M(\d)X(\d)$", LIST.read_text().split("# run\n")[-1], re.M):
            found[int(a, 16), int(m), int(x)] = "run"
    text = SYMBOLS.read_text(encoding="utf-8")
    have = {place(int(b) << 16 | int(a, 16)) for a, b in re.findall(r'addr = "([^"]+)"\s*bank = (\d+)', text)}
    new = {k: s for k, s in found.items() if place(k[0]) not in have}
    print("found", dict(Counter(found.values())), "\nnot listed yet", dict(Counter(new.values())))
    if "--write" in sys.argv:
        LIST.write_text("# Routines reached only through stored pointers. Written by tools/entries.py; addresses and widths only.\n" + "".join(
            f"# {source}\n" + "".join(f"{a:06X} M{m}X{x}\n" for (a, m, x), s in sorted(found.items()) if s == source)
            for source in ("battle", "const", "near", "script", "run")), newline="\n")
        view = ROOT / f"work/seed{SUFFIX}"                   # the toolkit's script only knows a folder named recomp
        (view / "recomp").mkdir(parents=True, exist_ok=True)
        shutil.copyfile(SYMBOLS, view / "recomp/symbols.toml")
        subprocess.run([sys.executable, "-I", str(ROOT / "snesrecomp/tools/compile_list/static_seed.py"), str(view), str(ROM),
                        "--entries", str(LIST)], check=True)
        shutil.copyfile(view / "recomp/symbols.toml", SYMBOLS)


if __name__ == "__main__":
    main()
