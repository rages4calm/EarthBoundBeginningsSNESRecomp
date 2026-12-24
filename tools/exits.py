"""Prove which register widths routines return with, where the toolkit's analyzer gives up, and declare them.

    python -B tools/exits.py MANIFEST [--write] [--edition redux]

A caller is compiled only when the widths (M, X) its callee returns with are known. The analyzer gives up in this game
for three reasons:
  * EBBR's patch jumps out of the middle of a routine and back into it (JML $F8xxxx ... JML $C0xxxx). The second half is
    analyzed alone, pulls a frame it did not push, and counts as never returning.
  * EBBR calls a bank's near routines from another bank by pushing the return addresses by hand
    (PHK; PER back-1; PEA rtl-1; JML routine). The routine's RTS runs an RTL in its own bank, which goes back.
  * A few places jump through a pointer in memory.
This walks every path of the whole routine across those jumps with the bytes it pushed, so a return only counts with a
balanced stack, and pushed addresses are followed when a return pops them. A jump through memory is taken to keep the widths it was entered with; every such place is listed, and
the routines that could break that are reported, because the generated code does not check it while running. Where this
walk gets stuck but the analyzer has a proof of its own, the analyzer's is used.
"""
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

from edition import NAME, RECOMP, ROM as ROM_FILE, ROOT, offset

sys.path.insert(0, str(ROOT / "snesrecomp" / "recompiler"))
import snes65816 as cpu  # noqa: E402

ROM = ROM_FILE.read_bytes()
BEGIN, END = "# >>> BEGIN proven exits (tools/exits.py)", "# <<< END proven exits"
PUSH = {"PHB": 1, "PHK": 1, "PHP": 1, "PHD": 2, "PEA": 2, "PEI": 2, "PER": 2}
PULL = {"PLB": 1, "PLP": 1, "PLD": 2}
# $C0:8F68 restores the stack, D, P and return address that $C0:8F42 saved: it goes back there, never to its caller.
NO_RETURN = {0xC08F68}
# Redux unpacks graphics with a block move it writes into the registers of DMA channel 7 ($C4:FD56), followed by a jump
# back to $C4:1AF4. That code in $00:4375 changes no widths.
VIA_REGISTERS = {0x004375: 0xC41AF4} if NAME == "redux" else {}
BRANCH = {"BPL", "BMI", "BVC", "BVS", "BCC", "BCS", "BNE", "BEQ"}


class Unknown(Exception):
    pass


def at(pc):
    return offset(pc, len(ROM))


def insn(pc, m, x):
    bank, a = pc >> 16, pc & 0xFFFF
    if bank in (0x7E, 0x7F) or not (bank & 0x40 or a >= 0x8000) or at(pc) >= len(ROM):
        raise Unknown(f"leaves the ROM at {pc:06X}")
    i = cpu.decode_insn(ROM, at(pc), a, bank, m=m, x=x)
    if i is None:
        raise Unknown(f"no instruction at {pc:06X}")
    return i, ROM[at(pc)]


class Prover:
    def __init__(self, analyzer):
        self.analyzer, self.lent = analyzer, set()
        self.memo, self.dynamic = {}, defaultdict(set)
        self.changed = False

    def exits(self, key):
        """Return widths of a routine called at KEY. Recursion is solved by repeating until nothing changes."""
        if key[0] in NO_RETURN:
            return set()
        if key not in self.memo:
            self.memo[key] = set()
            self.changed = True
        return self.memo[key]

    def solve(self, keys):
        for k in keys:
            self.exits(k)
        while True:
            self.changed = False
            for k in list(self.memo):
                if isinstance(self.memo[k], str):
                    continue
                try:
                    got = self.walk(k)
                except Unknown as why:
                    proof = self.analyzer.get(f"{k[0]:06X}:M{k[1]}X{k[2]}")
                    if not proof:
                        self.memo[k], self.changed = str(why), True
                        continue
                    self.lent.add(k)
                    got = {(proof["m"], proof["x"])}
                if got != self.memo[k]:
                    self.memo[k], self.changed = got, True
            if not self.changed:
                return

    def walk(self, key):
        out, seen, todo = set(), set(), [(*key, ())]
        while todo:
            state = todo.pop()
            if state in seen:
                continue
            seen.add(state)
            if len(seen) > 40000:
                raise Unknown("too many paths")
            pc, m, x, stack = state
            i, op = insn(pc, m, x)
            bank, arg, n = pc >> 16, i.operand, i.length
            nxt = bank << 16 | (pc + n) & 0xFFFF

            def go(p, mm=m, xx=x, s=stack):
                todo.append((p, mm, xx, s))

            if i.mnem in ("BRK", "COP", "STP", "WAI", "WDM", "TCS", "TXS", "XCE"):
                raise Unknown(f"{i.mnem} at {pc:06X}")
            def back(kind, s):
                """Return: to the caller, or to an address this routine pushed."""
                if not s:
                    out.add((m, x))
                    return
                size = 3 if kind == 0x6B else 2
                if len(s) < size:
                    raise Unknown(f"returns into {len(s)} pushed bytes at {pc:06X}")
                top, rest = s[-1:-size - 1:-1], s[:-size]
                if all(isinstance(v, int) for v in top):
                    go((top[2] if size == 3 else bank) << 16 | (top[0] + top[1] * 256 + 1) & 0xFFFF, s=rest)
                elif size == 2 and top == (".", "."):          # an address taken from memory: a jump, then its return
                    self.dynamic[pc].add((m, x))
                    back(0x60, rest)
                else:
                    raise Unknown(f"returns with {len(s)} pushed bytes at {pc:06X}")

            if op == 0x40:
                raise Unknown(f"RTI at {pc:06X}")
            if op in (0x60, 0x6B):
                back(op, stack)
            elif i.mnem in BRANCH:
                rel = ROM[at(pc) + 1]
                go(nxt)
                go(bank << 16 | (pc + 2 + (rel ^ 0x80) - 0x80) & 0xFFFF)
            elif op == 0x80:
                go(bank << 16 | (pc + 2 + (ROM[at(pc) + 1] ^ 0x80) - 0x80) & 0xFFFF)
            elif op == 0x82:
                go(bank << 16 | (pc + 3 + int.from_bytes(ROM[at(pc) + 1:at(pc) + 3], "little")) & 0xFFFF)
            elif op == 0x4C:
                go(bank << 16 | arg & 0xFFFF)
            elif op == 0x5C:
                go(VIA_REGISTERS.get(arg, arg))
            elif op in (0x20, 0x22):
                got = self.exits((arg if op == 0x22 else bank << 16 | arg & 0xFFFF, m, x))
                if isinstance(got, str):
                    raise Unknown(got if "<" in got else f"{got} < {arg:06X}")
                for mm, xx in got:
                    go(nxt, mm, xx)
            elif op in (0x6C, 0xDC, 0x7C):
                self.dynamic[pc].add((m, x))
                back(0x6B if op == 0xDC and len(stack) == 3 else 0x60, stack)
            elif op == 0xFC:
                self.dynamic[pc].add((m, x))
                go(nxt)
            elif i.mnem == "REP":
                go(nxt, m & ~(arg >> 5) & 1, x & ~(arg >> 4) & 1)
            elif i.mnem == "SEP":
                go(nxt, m | arg >> 5 & 1, x | arg >> 4 & 1)
            elif i.mnem in PUSH or i.mnem in ("PHA", "PHX", "PHY"):
                size = PUSH.get(i.mnem) or (2 - m if i.mnem == "PHA" else 2 - x)
                data = (".",) * size
                if i.mnem == "PHP":
                    data = (("P", m, x),)
                elif i.mnem == "PHK":
                    data = (bank,)
                elif i.mnem in ("PEA", "PER"):
                    raw = int.from_bytes(ROM[at(pc) + 1:at(pc) + 3], "little")
                    raw = raw if i.mnem == "PEA" else (pc + 3 + raw) & 0xFFFF
                    data = (raw >> 8, raw & 0xFF)
                if len(stack) > 200:
                    raise Unknown(f"pushes in a loop at {pc:06X}")
                go(nxt, s=stack + data)
            elif i.mnem in PULL or i.mnem in ("PLA", "PLX", "PLY"):
                size = PULL.get(i.mnem) or (2 - m if i.mnem == "PLA" else 2 - x)
                if len(stack) < size:
                    raise Unknown(f"pulls what it did not push at {pc:06X}")
                if i.mnem == "PLP":
                    if not isinstance(stack[-1], tuple):
                        raise Unknown(f"PLP of other data at {pc:06X}")
                    go(nxt, *stack[-1][1:], stack[:-1])
                else:
                    go(nxt, s=stack[:-size])
            else:
                go(nxt)
        return out


def name(key):
    return f"{key[0]:06X} M{key[1]}X{key[2]}"


def main():
    man = json.loads(Path(sys.argv[1]).read_text())
    nodes = man["nodes"]
    wanted, blocks = set(), defaultdict(int)
    for k, v in nodes.items():
        for why in v["reasons"]:
            m = re.match(r"unproven_call_at_\w{6}_to_(\w{6})_m(\d)x(\d)", why)
            if m:
                key = (int(m[1], 16), int(m[2]), int(m[3]))
                wanted.add(key)
                blocks[key] += 1
        # A call the analyzer believes never comes back, and the routines it calls
        if "truncated_call_continuation" in v["reasons"]:
            for d in v["demands"]:
                if d["kind"] == "direct_call" and d["target"]:
                    t = d["target"]
                    if man["exit_mode_sets"].get(f"{t['pc24']:06X}:M{t['m']}X{t['x']}") == []:
                        wanted.add((t["pc24"], t["m"], t["x"]))
    p = Prover(man["exit_modes"])
    p.solve(sorted(wanted))
    new, no, two = {}, {}, {}
    for k in sorted(wanted):
        got = p.exits(k)
        (no if isinstance(got, str) or not got else new if len(got) == 1 else two)[k] = got
    clash = [k for k, v in new.items() if (e := man["exit_modes"].get(f"{k[0]:06X}:M{k[1]}X{k[2]}")) and {(e["m"], e["x"])} != v]
    same = sum(1 for k, v in p.memo.items() if (e := man["exit_modes"].get(f"{k[0]:06X}:M{k[1]}X{k[2]}")) and v == {(e["m"], e["x"])})
    differ = [(name(k), v, e) for k, v in p.memo.items() if (e := man["exit_modes"].get(f"{k[0]:06X}:M{k[1]}X{k[2]}")) and v != {(e["m"], e["x"])}]
    print(f"{len(new)} proven, {len(two)} with two widths, {len(no)} not; {same} agree with the analyzer's own proofs, {len(differ)} differ")
    print("only the analyzer could follow:", [name(k) for k in sorted(p.lent)])
    for d in differ[:20]:
        print("  differs:", *d)
    for k, v in two.items():
        print("  two:", name(k), sorted(v))
    for k, v in no.items():
        print("  not:", name(k), v or "never returns", f"(holds back {blocks[k]})")
    print("changes widths:", [f"{name(k)} -> {next(iter(v))}" for k, v in new.items() if next(iter(v)) != k[1:]])
    print("jumps through memory:", {f"{k:06X}": sorted(v) for k, v in sorted(p.dynamic.items())})
    if "--write" in sys.argv and not clash and not differ:
        rows = defaultdict(set)
        for (pc, m, x), v in new.items():
            em, ex = next(iter(v))
            rows[pc >> 16].add(f"exit_mx_variant {pc:06x} {m} {x} {em} {ex}")
        for path in sorted(RECOMP.glob("bank*.cfg")):
            bank, text = int(path.stem[4:], 16), path.read_text(encoding="utf-8")
            old = re.search(re.escape(BEGIN) + "\n(.*?)" + re.escape(END), text, re.S)
            keep = rows.pop(bank, set()) | set(old[1].splitlines() if old else ())
            text = re.sub("\n*" + re.escape(BEGIN) + ".*?" + re.escape(END) + "\n", "\n", text, flags=re.S).rstrip("\n") + "\n"
            if keep:
                text += "\n" + "\n".join([BEGIN, *sorted(keep), END]) + "\n"
            path.write_text(text, encoding="utf-8", newline="\n")
        assert not rows, f"no cfg for banks {sorted(rows)}"


if __name__ == "__main__":
    main()
