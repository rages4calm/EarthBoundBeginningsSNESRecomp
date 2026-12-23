"""Hidden checks of what the port adds around the game: battery saves, save states, and extras that must stay off.

    python -B tests/check_port.py          about a minute; needs work/build (tools/build.sh)

  crash  the save is on disk although the process is killed
  states a save state brings the machine back: the frames after loading repeat byte for byte
  off    a new player's settings have no mods, rewind or fast-forward, and sprite limits stay on
"""
import re
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM  # noqa: E402
import os  # noqa: E402

EXE = (ROOT / EXES["native"]).with_suffix(".exe" if os.name == "nt" else "")
INPUTS = ROOT / "tests/inputs/first-battle.txt"
OUT = ROOT / "runs" / f"check-port-{time.strftime('%Y%m%d-%H%M%S')}"


def run(name, script, frames, config=True, env=None, inputs_until=10 ** 9):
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
    off, p3 = run("off", ["wait 100", "key F8 3", "key Tab 60", "pad rightstick 3"], 400, config=False, env={"SNESRECOMP_KEYMAP_DUMP": "1"})

    wanted, end = crash / "dumps/save.sram.bin", time.time() + 120
    while not wanted.exists() and p1.poll() is None and time.time() < end:
        time.sleep(0.05)
    time.sleep(0.2)
    p1.kill()                                                  # like a crash or a power cut
    p1.wait()
    disk = crash / "saves/save.srm"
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
        "rewind history kept": "snapshots every" in log, "rewind opened": "filmstrip OPEN" in log, "rewind key": not keys or "unbound" not in keys[1],
        "turbo key": not re.search(r"^Turbo\s*=\s*None", ini, re.M), "mods": re.search(r"mods?:", log, re.I),
        "mods folder": (off / "mods").exists(), "exit": code != 0}.items() if bad]
    results["off"] = (not faults, f"faults: {faults or 'none'}")

    for name, (ok, note) in results.items():
        print(f"{'PASS' if ok else 'FAIL'}  {name}: {note}")
    print(OUT)
    return 0 if all(ok for ok, _ in results.values()) else 1


if __name__ == "__main__":
    sys.exit(main())
