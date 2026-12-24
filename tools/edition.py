"""The two editions of this port and where each keeps its files.

Every tool takes --edition redux (or EBBR_EDITION=redux in the environment). Without it a tool works on EBBR 1.2.
"""
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


class _Popen(subprocess.Popen):
    """No program that a tool or test starts may open a console window on the owner's screen."""

    def __init__(self, *args, creationflags=0, **more):
        for name in ("stdout", "stderr"):                       # without a window, what it says is lost unless it is handed over
            if more.get(name) is None and getattr(sys, name) is not None:
                more[name] = getattr(sys, name)
        super().__init__(*args, creationflags=creationflags | getattr(subprocess, "CREATE_NO_WINDOW", 0), **more)


subprocess.Popen = _Popen                                       # subprocess.run uses it too

EDITIONS = {
    "ebbr": dict(rom="EarthBound Beginnings (USA).sfc", target="EarthBoundBeginningsSNESRecomp", suffix="",
                 reference="work/reference/projects/EbbrSNESRecomp/build/EbbrSNESRecomp"),
    "redux": dict(rom="EarthBound Beginnings Redux (USA).sfc", target="EarthBoundBeginningsReduxSNESRecomp", suffix="-redux",
                  reference="work/reference-redux/projects/EbbrReduxSNESRecomp/build/EbbrReduxSNESRecomp"),
}


def _pick():
    name = os.environ.get("EBBR_EDITION") or "ebbr"
    for i, a in enumerate(sys.argv[1:], 1):
        if a == "--edition" and i + 1 < len(sys.argv):
            name = sys.argv[i + 1]
            del sys.argv[i:i + 2]
            break
        if a.startswith("--edition="):
            name = a[10:]
            del sys.argv[i]
            break
    if name not in EDITIONS:
        sys.exit(f"unknown edition {name}: ebbr or redux")
    os.environ["EBBR_EDITION"] = name                       # for the programs a tool starts
    return name


NAME = _pick()
ROM = ROOT / EDITIONS[NAME]["rom"]
TARGET, SUFFIX, REFERENCE = (EDITIONS[NAME][k] for k in ("target", "suffix", "reference"))
RECOMP = ROOT / f"recomp{SUFFIX}"
INPUTS = ROOT / "tests/inputs/first-battle.txt"        # the same buttons fit both editions


def offset(address, size):
    """Place in the ROM file of a CPU address. EBBR 1.2 is a 4 MB HiROM cartridge. Redux is a 6 MB ExHiROM one: banks $80
    and up show the first 4 MB, banks below $80 the rest."""
    at = address & 0x3FFFFF
    return at + 0x400000 if size > 0x400000 and not address & 0x800000 else at


if __name__ == "__main__":                                  # for the shell scripts: the value of one setting
    print(globals()[sys.argv[1]])
