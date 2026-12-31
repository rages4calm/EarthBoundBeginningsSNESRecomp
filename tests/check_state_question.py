"""The save-state menu asks before it loads a state or saves over one, with real key presses in the release build.

    python -B tools/hidden_desktop.py . runs/state-question.log python -B tests/check_state_question.py

Run it only that way: it opens a real window, on a desktop nobody sees. No sound, no controllers. About 20 seconds.
EBBR_EDITION=redux checks the other edition.
"""
import os
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path[:0] = [str(ROOT / "tools"), str(ROOT / "tests")]
os.environ.setdefault("EBBR_BUILD", f"work/build{'-redux' if os.environ.get('EBBR_EDITION') == 'redux' else ''}-release")
from check_playtest_copy import key, on_hidden_desktop, until, user, windows  # noqa: E402
from compare_builds import EXES, HIDDEN, LOW_PRIORITY, ROM  # noqa: E402

OUT = ROOT / "runs" / f"state-question-{time.strftime('%Y%m%d-%H%M%S')}"
F7, S, X, ESC = (0x76, 0x41), (0x53, 0x1F), (0x58, 0x2D), (0x1B, 0x01)


def main():
    on_hidden_desktop()
    OUT.mkdir(parents=True)
    env = os.environ | HIDDEN
    del env["SDL_VIDEODRIVER"]
    log = open(OUT / "log.txt", "wb")
    game = subprocess.Popen([str((ROOT / EXES["native"]).with_suffix(".exe")), "--rom", str(ROM), "--data-dir", str(OUT), "--no-launcher"],
                            cwd=OUT, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=LOW_PRIORITY)
    said = lambda what: (OUT / "log.txt").read_text(errors="replace").count(what)
    failed = []

    def check(ok, what):
        print("PASS " if ok else "FAIL ", what, flush=True)
        if not ok:
            failed.append(what)

    try:
        window = until("the game opens", 30, lambda: [x for x in windows() if x[2] == game.pid and x[3] and "earthbound" in x[1].lower()])[0][0]
        time.sleep(4)
        key(window, *F7)
        until("F7 opens the menu", 10, lambda: said("browser OPEN"))
        time.sleep(0.6)
        key(window, *S)
        state = until("an empty slot is saved to at once", 10, lambda: list(OUT.rglob("save*.sav")))[0]
        time.sleep(1)
        before = state.stat().st_mtime_ns
        key(window, *S)
        time.sleep(1)
        check(state.stat().st_mtime_ns == before, "a used slot is not saved over by one press")
        key(window, *ESC)
        time.sleep(0.6)
        check(not said("browser CLOSED"), "Esc takes the question back and leaves the menu open")
        key(window, *X)
        time.sleep(1)
        check(not said("browser CLOSED"), "a state is not loaded by one press")
        key(window, *X)      # the menu closes by itself only when a state was loaded
        until("the second press loads it and play goes on", 10, lambda: said("browser CLOSED"))
        time.sleep(1)
        key(window, *F7)
        time.sleep(1)
        key(window, *S)
        time.sleep(1)
        key(window, *S)
        until("a second press saves over it", 10, lambda: state.stat().st_mtime_ns != before)
        key(window, *ESC)
        time.sleep(0.6)
        user.PostMessageW(window, 0x10, 0, 0)
        game.wait(20)
        log.close()
        check(said("*** Saving slot 0") == 2, "two saves in all")
    finally:
        if game.poll() is None:
            game.kill()
    print("all passed" if not failed else f"{len(failed)} failed", OUT)
    return bool(failed)


if __name__ == "__main__":
    sys.exit(main())
