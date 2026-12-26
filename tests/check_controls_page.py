"""Change keys on the game's own Controls page (Esc, Controls), starting from files as the launcher writes them.

    python -B tools/hidden_desktop.py . work/controls-page.log python -B tests/check_controls_page.py

Run it only that way: it opens a real window, on a desktop nobody sees. No sound, no controllers. About 40 seconds.
The files the game wrote end up in runs/controls-page/game. The launcher's tests read them there (EBBR_PAGE_FILES).
EBBR_BUILD and EBBR_EDITION choose the program, as for the other checks. Controller buttons are not pressed here.
"""
import os
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "tests")]
from check_playtest_copy import until, user, windows  # noqa: E402
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM  # noqa: E402

EXE = (ROOT / EXES["native"]).with_suffix(".exe")
OUT = ROOT / "runs" / "controls-page"
# name: Windows key code, place on the keyboard (0x100: one of the extra keys)
KEYS = {"up": (0x26, 0x148), "down": (0x28, 0x150), "enter": (0x0D, 0x1C), "esc": (0x1B, 0x01), "delete": (0x2E, 0x153),
        "shift": (0x10, 0x2A), "g": (0x47, 0x22), "t": (0x54, 0x14), "f8": (0x77, 0x42), "f9": (0x78, 0x43)}
A, B, TURBO, REWIND, SAVE, LOAD, SCREENSHOT = 0, 1, 12, 13, 16, 17, 20      # rows of the page


def press(window, *names):
    """Two keys go down together: Windows does not know of a posted Shift, and SDL lets go of it at its next look."""
    for down in (True, False):
        for name in names if down else reversed(names):
            code, scan = KEYS[name]
            user.PostMessageW(window, 0x100 if down else 0x101, code, 1 | (scan & 0xFF) << 16 | (scan >> 8) << 24 | (0 if down else 3 << 30))
        time.sleep(0.12)


def main():
    shutil.rmtree(OUT, ignore_errors=True)
    game = OUT / "game"
    game.mkdir(parents=True)
    default = re.search(r"kPortDefaultConfig\[\] =\n(.*?);\n", (ROOT / "src/port.c").read_text(), re.S)[1]
    text = "".join(x + "\n" for x in re.findall(r'"(.*?)\\n"', default))
    # What a player changed in the launcher.
    for old, new in (("Turbo = Tab", "Turbo = Space"), ("PauseDimmed = p", "PauseDimmed = O"), ("Lb, Rb\nControlsP2", "Lb, Rb\nTurbo = R2\nControlsP2")):
        assert old in text, old
        text = text.replace(old, new)
    (game / "config.ini").write_text(text + "\n[Controller]\nSettingsGesture = L3+R3\n")
    # The game reads its own buttons' keys only while its window is in front, which it never is here. With the D-pad and Start
    # on letters, the arrows and Enter reach the menu another way.
    (game / "keybinds.ini").write_text("# SNES Controller Keybinds\n\n[player1]\na = X\nb = Z\nx = S\ny = A\nl = C\nr = V\nstart = M\nselect = Right Shift\nup = I\ndown = K\nleft = J\nright = L\n")
    env = os.environ | HIDDEN | {"SNESRECOMP_PANEL_SCRIPT": "W," * 15 + "P," + "W," * 900, "SNESRECOMP_PANEL_DUMP": str(OUT / "page")}      # a picture of the page
    del env["SDL_VIDEODRIVER"]
    log = open(OUT / "log.txt", "w", errors="replace")
    p = subprocess.Popen([str(EXE), "--rom", str(ROM), "--data-dir", str(game), "--no-launcher"], cwd=game, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY)
    try:
        window = until("the game opens", 30, lambda: [h for h, title, pid, seen in windows() if pid == p.pid and seen and "earthbound" in title.lower()])[0]
        time.sleep(4)

        def menu_to_page():
            press(window, "esc")
            time.sleep(0.5)
            for step in ["down"] * 24 + ["up"] * 3:     # the end is Quit, then Reset, Save states, Controls
                press(window, step)
            press(window, "enter")
            time.sleep(0.6)
        menu_to_page()
        until("Esc, Controls opens the page", 10, lambda: (OUT / "page-0.ppm").exists())
        at = 0

        def change(row, *keys):
            nonlocal at
            while at != row:
                press(window, "down")
                at += 1
            if keys[0] == "delete":
                press(window, "delete")
            else:
                press(window, "enter")
                time.sleep(0.15)
                press(window, *keys)
            time.sleep(0.3)
        change(B, "g")
        change(TURBO, "shift", "t")
        change(SAVE, "f9")
        change(LOAD, "delete")
        change(SCREENSHOT, "f8")    # Rewind's
        press(window, "esc")
        time.sleep(0.5)
        user.PostMessageW(window, 0x10, 0, 0)
        until("the game closes by itself", 20, lambda: p.poll() is not None)
    finally:
        if p.poll() is None:
            p.kill()
        log.close()
    ini, keys = (game / "config.ini").read_text(), (game / "keybinds.ini").read_text()
    print("\n".join(x for x in ini.splitlines() if re.match(r"(Turbo|Rewind|Save|Load|Screenshot|PauseDimmed|SettingsMenu|SettingsGesture|Controls|\[)", x)))
    said = (OUT / "log.txt").read_text(errors="replace")
    checks = [(bool(re.search(want, text, re.M)), what) for want, text, what in (
        (r"^b\s*= G\s*$", keys, "B is on G"), (r"^a\s*= X\s*$", keys, "A keeps X"), (r"^up\s*= I\s*$", keys, "Up keeps the I it had from the launcher"),
        (r"^\[KeyMap\][^[]*^Turbo = Shift\+T\s*$", ini, "fast-forward is on Shift+T, which the launcher had on Space"),
        (r"^Save = F9, *Shift\+F2, *Shift\+F3, *Shift\+F4\b", ini, "Save state 1 is on F9, the other slots keep their keys"),
        (r"^Load = None, *F2, *F3, *F4\b", ini, "Load state 1 has no key, the other slots keep theirs"),
        (r"^Screenshot = F8\s*$", ini, "Screenshot took F8"), (r"^Rewind = None\s*$", ini, "and Rewind lost it"),
        (r"^PauseDimmed = O\s*$", ini, "a key set in the launcher stays"),
        (r"^\[GamepadMap\][^[]*^Turbo = R2\s*$", ini, "a button set in the launcher stays"), (r"^SettingsGesture = L3\+R3\s*$", ini, "and so does a pair"))]
    checks.append(("[Messages]" not in ini, "no message at the start"))
    checks.append(("rror" not in said.replace("no error", ""), "nothing in the log looks wrong"))
    for ok, what in checks:
        print("PASS " if ok else "FAIL ", what)
    return 0 if all(ok for ok, _ in checks) else 1


if __name__ == "__main__":
    sys.exit(main())
