"""The owner's test copy from start to finish: its launcher opens, Play starts the game, and B marks the moment.

    python -B tools/hidden_desktop.py . work/playtest-copy.log python -B tests/check_playtest_copy.py

Run it only that way: it opens real windows, on a desktop nobody sees. It works on a throwaway copy, never the owner's
folder. No sound, no controllers. About 40 seconds.
"""
import ctypes as c
import os
import shutil
import subprocess
import sys
import time
from ctypes import wintypes as w
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import HIDDEN, LOW_PRIORITY  # noqa: E402
from play_copy import TO  # noqa: E402

GAME, LAUNCHER = "EarthBoundBeginningsSNESRecomp.exe", "EarthBound Beginnings Launcher.exe"
OUT = ROOT / "runs" / f"playtest-copy-{time.strftime('%Y%m%d-%H%M%S')}"
user = c.WinDLL("user32")
user.PostMessageW.argtypes = [w.HWND, w.UINT, c.c_size_t, c.c_ssize_t]
VISITOR = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)


def windows(parent=None):
    found = []

    def visit(h, _):
        text, pid = c.create_unicode_buffer(256), w.DWORD()
        user.GetWindowTextW(h, text, 256)
        user.GetWindowThreadProcessId(h, c.byref(pid))
        found.append((h, text.value, pid.value, bool(user.IsWindowVisible(h))))
        return True
    user.EnumChildWindows(parent, VISITOR(visit), 0) if parent else user.EnumWindows(VISITOR(visit), 0)
    return found


def until(what, seconds, find):
    end = time.time() + seconds
    while time.time() < end:
        if got := find():
            print("PASS ", what, flush=True)
            return got
        time.sleep(0.25)
    raise SystemExit(f"FAIL  {what} (waited {seconds} s)")


def key(window, code, scan):
    user.PostMessageW(window, 0x100, code, 1 | scan << 16)
    time.sleep(0.12)
    user.PostMessageW(window, 0x101, code, 1 | scan << 16 | 3 << 30)


def on_hidden_desktop():
    name = c.create_unicode_buffer(128)
    user.GetThreadDesktop.restype = w.HANDLE
    user.GetUserObjectInformationW.argtypes = [w.HANDLE, c.c_int, c.c_void_p, w.DWORD, c.c_void_p]
    user.GetUserObjectInformationW(user.GetThreadDesktop(c.WinDLL("kernel32").GetCurrentThreadId()), 2, name, 256, None)
    if name.value != "claude-hidden-tests":
        raise SystemExit("start it with tools/hidden_desktop.py: it opens windows")


def main():
    on_hidden_desktop()
    copy = OUT / "copy"
    (copy / "diagnostics").mkdir(parents=True)
    for f in (GAME, LAUNCHER, "rom.cfg", "diagnostics/on.txt"):
        shutil.copy2(TO / f, copy / f)
    env = {k: v for k, v in os.environ.items() if k != "EBBR_DIAG_DIR"} | HIDDEN | {"COMPANION_DATA_ROOT": str(OUT / "launcher-data"), "EBBR_DIAG_NOTE": "a test note"}
    del env["SDL_VIDEODRIVER"]      # real windows, on this hidden desktop
    launcher, game = subprocess.Popen([str(copy / LAUNCHER)], cwd=copy, env=env, creationflags=LOW_PRIORITY), 0
    try:
        top = until("the launcher opens", 30, lambda: [h for h, text, pid, seen in windows() if pid == launcher.pid and seen and "Companion" in text])[0]
        play = until("Play is there and can be pressed (the ROM is found and accepted)", 30, lambda: [
            h for h, text, _, seen in windows(top) if text == "Play" and seen and user.IsWindowEnabled(h) and "BUTTON" in kind(h)][1:])   # the first is the sidebar's
        user.PostMessageW(play[-1], 0xF5, 0, 0)
        window, _, game, _ = until("Play starts the game", 30, lambda: [x for x in windows() if x[2] != launcher.pid and x[3] and "earthbound" in x[1].lower()])[0]
        until("marking is on and the session is recorded", 20, lambda: list((copy / "diagnostics").glob("session-*.txt")))
        time.sleep(8)
        d = copy / "diagnostics"
        key(window, 0x42, 0x30)
        until("B makes a mark with a save state and a picture", 15, lambda: list(d.glob("mark-*.sav")) and list(d.glob("mark-*.bmp")))
        time.sleep(1)
        key(window, 0x4E, 0x31)
        time.sleep(1)
        key(window, 0xBC, 0x33)
        until("N and comma: the text for the agent has the note", 15, lambda: any("a test note" in f.read_text(errors="replace") for f in d.glob("mark-*-prompt.md")))
        for code, scan in ((0x76, 0x41), (0x37, 0x08), (0x53, 0x1F), (0x1B, 0x01)):      # F7, 7, S, Esc
            key(window, code, scan)
            time.sleep(0.6)
        until("F7 opens the save-state menu, 7 goes to slot 7, S saves there", 10, lambda: list(copy.rglob("save6.sav")))
        user.PostMessageW(window, 0x10, 0, 0)
        until("the game closes by itself", 20, lambda: not any(x[2] == game for x in windows()))
        game = 0
    finally:
        print("\n".join(str(f.relative_to(copy)) for f in sorted(copy.rglob("*"))[:40]))
        for pid in (game, launcher.pid):
            if pid:
                subprocess.run(["taskkill", "/F", "/PID", str(pid)], capture_output=True)
    print("all passed", OUT)


def kind(h):
    text = c.create_unicode_buffer(256)
    user.GetClassNameW(h, text, 256)
    return text.value.upper()


if __name__ == "__main__":
    main()
