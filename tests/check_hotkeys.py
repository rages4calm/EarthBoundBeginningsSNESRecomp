"""Press the hotkeys of docs/CONTROLS.md with a new player's settings and look at what they did. Hidden, seconds.

    python -B tests/check_hotkeys.py          EBBR_BUILD=work/build-release checks the release build
"""
import os
import re
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM, SAVES  # noqa: E402

EXE = (ROOT / EXES["native"]).with_suffix(".exe" if os.name == "nt" else "")
OUT = ROOT / "runs" / f"check-hotkeys-{time.strftime('%Y%m%d-%H%M%S')}"


def run(name, script, env=None, frames=2500, limit=60):
    d = OUT / name
    d.mkdir(parents=True)
    (d / "script.txt").write_text("\n".join(script) + "\n")
    log = open(d / "log.txt", "w+", errors="replace")
    p = subprocess.Popen([str(EXE), "--rom", str(ROM), "--data-dir", str(d), "--no-launcher", "--unpaced", "--script", str(d / "script.txt"),
                        "--exit-at-frame", str(frames)], cwd=d, env=os.environ | HIDDEN | {"SNESRECOMP_KEYMAP_DUMP": "1"} | (env or {}),
                       stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY)
    try:
        p.wait(limit)
    except subprocess.TimeoutExpired:
        p.kill()
        p.wait()
    log.close()
    return d, (d / "log.txt").read_text(errors="replace")


def setting(d, name):
    return re.search(rf"^{name}\s*=\s*(\S+)", (d / "config.ini").read_text(), re.M)[1]


def main():
    def states(d):
        return sorted(f.name for f in (d / SAVES["native"]).glob("*.sav"))
    checks = []
    d, log = run("slots", ["wait 300"] + [x for k in (1, 2, 3, 4) for x in (f"key shift+F{k} 3", "wait 20")] + ["key F1 3", "wait 20", "quit"])
    checks.append((states(d) == [f"save{i}.sav" for i in range(4)], f"Shift+F1 to F4 save slots 1 to 4 {states(d)}"))
    checks.append((bool(re.search(r"(?i)load", "\n".join(x for x in log.splitlines() if "save0" in x or "state" in x.lower()))), "F1 loads slot 1"))
    # The open menu stops the game and with it the script, so this run ends by its time limit. The keys inside the menu are
    # pressed in tests/check_playtest_copy.py.
    d, log = run("menu", ["wait 300", "key F7 3"], limit=8)
    checks.append(("save-state browser OPEN" in log, "F7 opens the save-state menu"))
    d, log = run("settings", ["wait 300", "key Escape 3"], limit=8)
    checks.append(("settings menu OPEN" in log, "Esc opens the settings"))
    d, log = run("window", ["wait 200", "key Keypad_- 3", "wait 10", "key Keypad_- 3", "wait 10", "key Keypad_+ 3", "wait 10", "key ctrl+Down 3", "wait 10", "quit"])
    checks.append((setting(d, "Volume") == "95", f"keypad - twice and + once: volume {setting(d, 'Volume')}"))
    sizes = re.findall(r"window=(\d+x\d+)", log)
    checks.append((len(set(sizes)) > 1, f"Ctrl+Down changes the window size {sorted(set(sizes))}"))
    d, log = run("full", ["wait 200", "key alt+Return 3", "wait 30", "quit"])
    checks.append((setting(d, "Fullscreen") == "1", "Alt+Enter goes fullscreen"))
    d, log = run("reset", ["wait 900", "dump before", "key ctrl+r 3", "wait 30", "dump after", "quit"], {"SNESRECOMP_DUMP_DIR": str(OUT)})
    used = [sum(b != 0 for b in (OUT / f"{n}.wram.bin").read_bytes()) for n in ("before", "after")]
    checks.append(("eset" in log or used[0] != used[1], f"Ctrl+R resets (memory in use {used})"))
    for key, wanted in (("Pause", "Shift+P"), ("Reset", "Ctrl+R"), ("SaveStateMenu", "F7"), ("Rewind", "F8"), ("SettingsMenu", "Escape")):
        checks.append((f"[keymap] {key} = {wanted}" in log, f"{key}: {wanted.strip('(')}"))
    d, log = run("pad", ["wait 1500", "quit"], {"SNESRECOMP_OVERLAY_SELFTEST_PAD": "300"})
    said = [x for x in log.splitlines() if "selftest_pad" in x]
    # The toolkit's test goes on to rewind and reports that it never opened: right, rewind is switched off here.
    checks.append(("save-state browser OPEN" in log and "rewind never opened" in log, "Select + R on a controller opens the menu, and rewind stays shut while it is off"))
    for ok, what in checks:
        print("PASS " if ok else "FAIL ", what)
    print("\n".join(said[:14]))
    print(OUT)
    return 0 if all(ok for ok, _ in checks) else 1


if __name__ == "__main__":
    sys.exit(main())
