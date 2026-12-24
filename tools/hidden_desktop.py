"""Run a command on its own invisible Windows desktop: windows it opens never appear on the owner's screen.

    python -B tools/hidden_desktop.py FOLDER LOG COMMAND...        low priority, 4 processor threads

HIDDEN_NORMAL=1 gives it a player's priority and all threads: for measuring one paced game, nothing heavier.
"""
import ctypes as c
import subprocess
import sys
from ctypes import wintypes as w


class Startup(c.Structure):
    _fields_ = [("cb", w.DWORD), ("reserved", w.LPWSTR), ("desktop", w.LPWSTR), ("title", w.LPWSTR)] + [
        (n, w.DWORD) for n in ("x", "y", "xs", "ys", "xc", "yc", "fill", "flags")] + [
        ("show", w.WORD), ("cb2", w.WORD), ("reserved2", c.c_void_p), ("stdin", w.HANDLE), ("stdout", w.HANDLE), ("stderr", w.HANDLE)]


class Process(c.Structure):
    _fields_ = [("process", w.HANDLE), ("thread", w.HANDLE), ("pid", w.DWORD), ("tid", w.DWORD)]


def main():
    folder, log, command = sys.argv[1], sys.argv[2], sys.argv[3:]
    user, kernel = c.WinDLL("user32", use_last_error=True), c.WinDLL("kernel32", use_last_error=True)
    user.CreateDesktopW.restype = w.HANDLE
    user.CreateDesktopW.argtypes = [w.LPCWSTR, w.LPCWSTR, c.c_void_p, w.DWORD, w.DWORD, c.c_void_p]
    kernel.CreateProcessW.argtypes = [w.LPCWSTR, w.LPWSTR, c.c_void_p, c.c_void_p, w.BOOL, w.DWORD, c.c_void_p, w.LPCWSTR, c.c_void_p, c.c_void_p]
    kernel.SetProcessAffinityMask.argtypes = [w.HANDLE, c.c_size_t]
    kernel.WaitForSingleObject.argtypes = [w.HANDLE, w.DWORD]
    kernel.GetExitCodeProcess.argtypes = [w.HANDLE, c.POINTER(w.DWORD)]
    kernel.ResumeThread.argtypes = [w.HANDLE]
    if not user.CreateDesktopW("claude-hidden-tests", None, None, 0, 0x10000000, None):
        raise c.WinError(c.get_last_error())
    import msvcrt, os
    normal = os.environ.get("HIDDEN_NORMAL") == "1"
    with open(log, "wb") as out, open(os.devnull, "rb") as none:
        for f in (out, none):
            os.set_handle_inheritable(msvcrt.get_osfhandle(f.fileno()), True)
        h = msvcrt.get_osfhandle(out.fileno())
        start = Startup(cb=c.sizeof(Startup), desktop="claude-hidden-tests", flags=0x100, stdin=msvcrt.get_osfhandle(none.fileno()), stdout=h, stderr=h)
        made = Process()
        # suspended, below normal priority, no console window: Windows 11 opens a new console (0x10) in Windows Terminal, on the desktop people see
        if not kernel.CreateProcessW(None, c.create_unicode_buffer(subprocess.list2cmdline(command)), None, None, True, 0x4 | (0x20 if normal else 0x4000) | 0x08000000, None, folder, c.byref(start), c.byref(made)):
            raise c.WinError(c.get_last_error())
        if not normal:
            kernel.SetProcessAffinityMask(made.process, 0xF)
        kernel.ResumeThread(made.thread)
        kernel.WaitForSingleObject(made.process, 0xFFFFFFFF)
        code = w.DWORD()
        kernel.GetExitCodeProcess(made.process, c.byref(code))
    return code.value


if __name__ == "__main__":
    sys.exit(main())
