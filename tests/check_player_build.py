"""The owner's marking keys must not be in a build other people get.

    python -B tests/check_player_build.py [FOLDER]       default: work/build

Looks into every file of FOLDER for the marking code, its files and its folder. The owner's own build
(work/build-play), when there is one, must fail the same search: that proves the search can find it.
"""
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TRACES = [b"EBBR_DIAG", b"diagnostics/on.txt", b"marking keys on", b"Note for MARK", b"[playtest]", b"mark-%u", b"EbbrPlaytest"]
BINARY = {".exe", ".dll", ".so", ".dylib", ""}


def traces(folder):
    found = []
    for f in sorted(folder.glob("*")):
        if f.name == "diagnostics" or f.name.startswith("mark-"):
            found.append(f.name)
        elif f.is_file() and f.suffix.lower() in BINARY:
            data = f.read_bytes()
            found += [f"{f.name}: {t.decode()}" for t in TRACES if t in data]
    return found


def main():
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "work/build"
    exes = list(folder.glob("EarthBoundBeginningsSNESRecomp*"))
    found = traces(folder)
    ok = bool(exes) and not found
    print(f"{'PASS' if ok else 'FAIL'}  {folder}: {found or 'no marking keys'}" if exes else f"FAIL  no game in {folder}")
    own = ROOT / "work/build-play"
    if own.exists():
        seen = any("EBBR_DIAG" in t for t in traces(own))
        print(f"{'PASS' if seen else 'FAIL'}  the search finds them in the owner's own build")
        ok &= seen
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
