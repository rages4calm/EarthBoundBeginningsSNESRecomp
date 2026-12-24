"""Hidden checks of what the port adds around the game: battery saves, save states, rewind, and what must stay off.

    python -B tests/check_port.py          about a minute; needs work/build (tools/build.sh)

  crash  the save is on disk although the process is killed
  states a save state brings the machine back: the frames after loading repeat byte for byte
  off    a new player gets the keys, but rewind keeps nothing, the picture is 256 wide and there are no mods
  old    a config.ini from 0.1.1 gets the keys for fast-forward and rewind once
  rewind when switched on, the history is kept and the key opens it
"""
import re
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM  # noqa: E402
from edition import SUFFIX  # noqa: E402
import os  # noqa: E402

EXE = (ROOT / EXES["native"]).with_suffix(".exe" if os.name == "nt" else "")
INPUTS = ROOT / "tests/inputs/first-battle.txt"
OUT = ROOT / "runs" / f"check-port-{time.strftime('%Y%m%d-%H%M%S')}"


def run(name, script, frames, config=True, env=None, inputs_until=10 ** 9, ini=None):
    folder = OUT / name
    (folder / "dumps").mkdir(parents=True)
    (folder / "script.txt").write_text("\n".join(script) + "\n")
    played = [r for r in INPUTS.read_text().splitlines() if r[:1].isdigit() and int(r.split()[0]) < inputs_until]
    (folder / "inputs.txt").write_text("\n".join(played + [f"{int(played[-1].split()[0]) + 4} -"]) + "\n")
    args = [str(EXE), "--rom", str(ROM), "--data-dir", str(folder), "--no-launcher", "--unpaced", "--input-script",
            str(folder / "inputs.txt"), "--script", str(folder / "script.txt"), "--exit-at-frame", str(frames)]
    if config:
        (folder / "test.ini").write_text("[Graphics]\nOutputMethod = SDL-Software\nNoSpriteLimits = 1\n")
        args += ["--config", str(folder / "test.ini")]
    if ini:
        (folder / "config.ini").write_text(ini)
    log = open(folder / "log.txt", "wb")
    return folder, subprocess.Popen(args, cwd=folder, stdin=subprocess.DEVNULL, stdout=log, stderr=log,
                                    creationflags=LOW_PRIORITY,
                                    env=os.environ | HIDDEN | {"SNESRECOMP_DUMP_DIR": str(folder / "dumps")} | (env or {}))


def text(folder):
    return (folder / "log.txt").read_text(errors="replace")


def main():
    results = {}
    crash, p1 = run("crash", ["wait 6000", "dump save"], 10 ** 7)
    states, p2 = run("states", ["wait 5000", "savestate 9", "wait 300", "dump first", "wait 200", "loadstate 9",
                                "wait 300", "dump second"], 5900,
                     inputs_until=4900)          # no buttons around the save, so both stretches get the same input
    dump = {"SNESRECOMP_KEYMAP_DUMP": "1"}
    off, p3 = run("off", ["wait 100", "key F8 3", "key Tab 60", "dump picture"], 400, config=False, env=dump)
    old, p4 = run("old", ["wait 100"], 200, config=False, env=dump,
                  ini="[General]\nAutosave = 0\n[KeyMap]\nTurbo = None\nRewind = None\nSettingsMenu = None\n")
    # The open filmstrip stops the game, so this one ends by its time limit.
    rewind, p5 = run("rewind", ["wait 900", "key F8 3"], 2000, config=False, env=dump, ini="[Rewind]\nEnabled = 1\nDepth = 60\nInterval = 6\n")

    wanted, end = crash / "dumps/save.sram.bin", time.time() + 120
    while not wanted.exists() and p1.poll() is None and time.time() < end:
        time.sleep(0.05)
    time.sleep(0.2)
    p1.kill()                                                  # like a crash or a power cut
    p1.wait()
    disk = crash / f"saves{SUFFIX}/save.srm"
    memory = wanted.read_bytes() if wanted.exists() else b""
    results["crash"] = (disk.exists() and disk.read_bytes()[:len(memory)] == memory and any(memory),
                        f"save file {'exists' if disk.exists() else 'MISSING'}, {sum(1 for b in memory if b)} bytes set")

    code = p2.wait(timeout=180)
    pairs = {f.name[6:]: (f.read_bytes(), (f.parent / f.name.replace("first", "second")).read_bytes())
             for f in (states / "dumps").glob("first.*") if (f.parent / f.name.replace("first", "second")).exists()}
    # The write log is a history kept by frame number. After loading, those numbers come round again and it still holds
    # the first pass, so it is not part of the machine.
    pairs.pop("ppuw.tsv", None)
    differ = [k for k, (a, b) in pairs.items() if a != b]
    results["states"] = (code == 0 and len(pairs) >= 5 and not differ, f"exit {code}, compared {sorted(pairs)}, differ {differ}")

    code = p3.wait(timeout=60)
    log, ini = text(off), (off / "config.ini").read_text() if (off / "config.ini").exists() else ""
    keys = re.search(r"\[keymap\] Rewind = (.*)", log)
    faults = [n for n, bad in {
        "rewind history kept": "snapshots every" in log, "rewind opened": "filmstrip OPEN" in log, "rewind key": not keys or "F8" not in keys[1],
        "turbo key": not re.search(r"^Turbo\s*=\s*Tab", ini, re.M), "widescreen": not re.search(r"^\[Widescreen\]\s*Enabled\s*=\s*0", ini, re.M),
        "picture": sum(f.stat().st_size for f in (off / "dumps").glob("picture.fb.bgrx")) != 256 * 224 * 4, "mods": re.search(r"mods?:", log, re.I),
        "mods folder": (off / "mods").exists(), "exit": code != 0}.items() if bad]
    results["off"] = (not faults, f"faults: {faults or 'none'}")
    p4.wait(timeout=60)
    ini = (old / "config.ini").read_text()
    results["old"] = (all(re.search(x, ini, re.M) for x in (r"^Turbo = Tab\s*$", r"^Rewind = F8\s*$", r"^\[Rewind\]\s*Enabled\s*=\s*0")),
                      " ".join(x.strip() for x in ini.splitlines() if re.match("Turbo|Rewind|Enabled", x)))
    try:
        p5.wait(timeout=8)
    except subprocess.TimeoutExpired:
        p5.kill()
        p5.wait()
    log = text(rewind)
    results["rewind"] = ("snapshots every" in log and "filmstrip OPEN" in log, "; ".join(x for x in log.splitlines() if "ewind" in x)[:200])

    for name, (ok, note) in results.items():
        print(f"{'PASS' if ok else 'FAIL'}  {name}: {note}")
    print(OUT)
    return 0 if all(ok for ok, _ in results.values()) else 1


if __name__ == "__main__":
    sys.exit(main())
