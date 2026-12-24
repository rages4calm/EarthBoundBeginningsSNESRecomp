"""Disassemble a stretch of the ROM: python tools/disasm.py C09466 M0X0 [instructions]. Prints to the screen only.
EBBR_ROM names another ROM in this folder."""
import os
import sys
from pathlib import Path
ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "snesrecomp" / "tools" / "compile_list")); sys.path.insert(0, str(ROOT / "snesrecomp" / "recompiler"))
sys.dont_write_bytecode = True
import snes65816 as cpu

def rom():
    return (ROOT / os.environ.get("EBBR_ROM", "EarthBound Beginnings (USA).sfc")).read_bytes()

def main():
    data = rom(); a = int(sys.argv[1], 16); w = sys.argv[2] if len(sys.argv) > 2 else "M0X0"
    m, x, n = int(w[1]), int(w[3]), int(sys.argv[3]) if len(sys.argv) > 3 else 60
    for _ in range(n):
        i = cpu.decode_insn(data, a & 0x3FFFFF, a & 0xFFFF, a >> 16, m=m, x=x)
        raw = data[a & 0x3FFFFF:(a & 0x3FFFFF) + i.length]
        print(f"{a:06X} M{m}X{x} {raw.hex(' '):12} {i.mnem} {i.mode} {i.operand:X}")
        if i.mnem == "REP": m &= ~(i.operand >> 5) & 1; x &= ~(i.operand >> 4) & 1
        if i.mnem == "SEP": m |= i.operand >> 5 & 1; x |= i.operand >> 4 & 1
        a += i.length
        if i.mnem in ("RTS", "RTL", "RTI"): break
main()
