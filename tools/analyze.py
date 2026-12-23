"""Run only the analyzer on the current recomp/ settings and say what stays interpreted. Quick: no C is generated.

    python -B tools/analyze.py [OLD_MANIFEST]      writes work/manifest.json; compares with an earlier manifest if given
"""
import collections
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path[:0] = [str(ROOT / "snesrecomp/tools"), str(ROOT / "snesrecomp/recompiler")]
from sync_symbols import sync_symbols  # noqa: E402

EXE = ROOT / "snesrecomp/recompiler-rs/target/release" / ("snesrecomp-analyze" + (".exe" if sys.platform == "win32" else ""))


def load(path):
    return json.loads(Path(path).read_text())["nodes"]


def tally(nodes):
    return dict(collections.Counter(v["disposition"] for v in nodes.values()))


roots, out = ROOT / "work/roots.txt", ROOT / "work/manifest.json"
listed = [s for s in sync_symbols(ROOT / "recomp") if s.emit]
roots.write_text("".join(f"{s.pc24:06X}:{s.entry_m}:{s.entry_x}\n" for s in listed), newline="\n")
low = {"creationflags": subprocess.IDLE_PRIORITY_CLASS} if sys.platform == "win32" else {}
subprocess.run([EXE, "--rom", ROOT / "EarthBound Beginnings (USA).sfc", "--cfg-dir", ROOT / "recomp", "--manifest", out,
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
