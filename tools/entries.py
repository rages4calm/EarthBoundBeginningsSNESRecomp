"""Find routines the game reaches only through stored pointers, and list them in recomp/entries.txt.

    python -B tools/entries.py [CAPTURE.json ...] [--write]

The toolkit's static_seed.py follows calls and jump tables from the reset vector. EarthBound also stores routine
addresses: in the battle action table, in event scripts, and as constants that are called later. Sources here:

  battle  the 318 battle actions at $D5:7B68, 12 bytes each, routine at +8
  script  event script commands $42 (call a routine) and $08 (per-frame routine), with a 24-bit address
  const   behind a return and starting with REP #$31, the way every routine of the game's compiler does
  near    behind a return and named by a constant or a call in its own bank
  run     calls to unlisted code, from coverage captures of real runs

All are entered with 16-bit registers except those from runs, which carry their own widths. A wrong guess is harmless:
the compiled code only runs when the game really jumps there with those widths. --write: update recomp/entries.txt and
add new routines to recomp/symbols.toml with static_seed.py --entries. Only addresses and widths are written.
"""
import json
import re
import subprocess
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ROM = ROOT / "EarthBound Beginnings (USA).sfc"
LIST = ROOT / "recomp/entries.txt"
SYMBOLS = ROOT / "recomp/symbols.toml"
CODE = {0xC0, 0xC1, 0xC2, 0xC3, 0xC4, 0xEF, 0xF3, 0xF4, 0xF5, 0xF7, 0xF8, 0xF9}  # banks known to hold code
ENDS = (0x60, 0x6B)                                                                # RTS, RTL
NOT_CODE = (0x00, 0x02, 0x42, 0xDB, 0xFF)


def main():
    rom = ROM.read_bytes()
    at = lambda a: rom[a & 0x3FFFFF]
    code_end = {b: b << 16 | 0xFFFF for b in CODE}
    found = {}                                             # (address, M, X) -> source

    def add(a, source, m=0, x=0):
        if a >> 16 in CODE and at(a) not in NOT_CODE:
            found.setdefault((a, m, x), source)

    for i in range(318):
        add(int.from_bytes(rom[0x157B68 + i * 12 + 8:][:3], "little"), "battle")
    behind = lambda a: a & 0xFFFF and at(a - 1) in ENDS
    for b in sorted(CODE):
        start = (b & 0x3F) << 16
        bank = rom[start:start + 0x10000]
        for m in re.finditer(rb"\xc2\x31", bank):
            a = b << 16 | m.start()
            if behind(a):
                add(a, "const")
        for m in re.finditer(rb"(?=[\xa9\xa2\xa0\x20\xf4](..))", bank, re.S):
            a = b << 16 | int.from_bytes(m[1], "little")
            if behind(a) and a <= code_end[b]:
                add(a, "near")
        for m in re.finditer(rb"(?=[\x42\x08](..[\x80\xc0-\xc4\xef\xf3-\xf9]))", bank, re.S):
            a = int.from_bytes(m[1], "little")
            a = a | 0xC00000 if a >> 16 == 0x80 else a
            if behind(a):
                add(a, "script")
    for path in [p for p in sys.argv[1:] if not p.startswith("--")]:
        for d in json.loads(Path(path).read_text())["discoveries"]:
            if d["fallback_reason"] != "missing_entry" or d["emulation"] or d["site_kind"] != "call_gap":
                continue
            a = int(d["target_pc24"], 16)
            if a >> 16 in CODE | {0x80} and at(a) not in NOT_CODE:
                found[a, int(d["entry_mx"][1]), int(d["entry_mx"][3])] = "run"
    if LIST.exists():                                      # what earlier runs found stays
        for a, m, x in re.findall(r"^([0-9A-F]{6}) M(\d)X(\d)$", LIST.read_text().split("# run\n")[-1], re.M):
            found[int(a, 16), int(m), int(x)] = "run"
    text = SYMBOLS.read_text(encoding="utf-8")
    have = {(int(b) << 16 | int(a, 16)) & 0x3FFFFF for a, b in re.findall(r'addr = "([^"]+)"\s*bank = (\d+)', text)}
    new = {k: s for k, s in found.items() if k[0] & 0x3FFFFF not in have}
    print("found", dict(Counter(found.values())), "\nnot listed yet", dict(Counter(new.values())))
    if "--write" in sys.argv:
        LIST.write_text("# Routines reached only through stored pointers. Written by tools/entries.py; addresses and widths only.\n" + "".join(
            f"# {source}\n" + "".join(f"{a:06X} M{m}X{x}\n" for (a, m, x), s in sorted(found.items()) if s == source)
            for source in ("battle", "const", "near", "script", "run")), newline="\n")
        subprocess.run([sys.executable, "-I", str(ROOT / "snesrecomp/tools/compile_list/static_seed.py"), str(ROOT), str(ROM),
                        "--entries", str(LIST)], check=True)


if __name__ == "__main__":
    main()
