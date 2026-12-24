"""Run only the analyzer on an edition's current recomp/ settings and say what stays interpreted. Quick: no C is generated.

    python -B tools/analyze.py [OLD_MANIFEST] [--edition redux]

Writes work/manifest.json (work/manifest-redux.json) and compares with an earlier manifest if given.
"""
import collections
import json
import subprocess
import sys
from pathlib import Path

from edition import RECOMP, ROM, ROOT, SUFFIX

sys.path[:0] = [str(ROOT / "snesrecomp/tools"), str(ROOT / "snesrecomp/recompiler")]
from sync_symbols import sync_symbols  # noqa: E402

EXE = ROOT / "snesrecomp/recompiler-rs/target/release" / ("snesrecomp-analyze" + (".exe" if sys.platform == "win32" else ""))


def load(path):
    return json.loads(Path(path).read_text())["nodes"]


def tally(nodes):
    return dict(collections.Counter(v["disposition"] for v in nodes.values()))


roots, out = ROOT / f"work/roots{SUFFIX}.txt", ROOT / f"work/manifest{SUFFIX}.json"
listed = [s for s in sync_symbols(RECOMP) if s.emit]
roots.write_text("".join(f"{s.pc24:06X}:{s.entry_m}:{s.entry_x}\n" for s in listed), newline="\n")
low = {"creationflags": subprocess.IDLE_PRIORITY_CLASS} if sys.platform == "win32" else {}
subprocess.run([EXE, "--rom", ROM, "--cfg-dir", RECOMP, "--manifest", out,
                "--max-insns", "4096", "--max-nodes", "100000", "--roots-file", roots], check=True, **low)
new = load(out)
print("now:", tally(new))
if len(sys.argv) > 1:
    old = load(sys.argv[1])
    ok = {k for k, v in new.items() if v["disposition"] == "aot_eligible"}
    print("before:", tally(old))
    print("compiled before, not now:", sorted(k for k, v in old.items() if v["disposition"] == "aot_eligible" and k not in ok))
for k, v in new.items():
    if v["disposition"] != "aot_eligible":
        print("  stays interpreted:", k, v["reasons"][:5])
