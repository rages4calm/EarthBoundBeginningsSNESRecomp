"""Run the native and the interpreter-only build on the same input, hidden, and compare them.

    python tools/compare_builds.py tests/inputs/first-battle.txt --frames 21500 --every 500 [--edition redux]

Both builds run at the same time, unpaced, with no window, sound or controller, each in its own new folder under
runs/. Every --every frames each one dumps its memory and picture. Exit code 0: the same game state everywhere.
Bytes of the work RAM stack at or below the stack pointer are dead and are counted apart.

A frame can end while the game is still working, and then the two builds may stand an instruction apart: a loop counter
one step on, a scratch value not stored yet. So a checkpoint is three frames in a row. Video memory, save memory,
palettes, sprites and picture must match in all three, the work RAM in at least one. A lasting difference fails.
"""
import argparse, csv, os, re, shutil, subprocess, sys, time, zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from edition import REFERENCE, ROM, ROOT, SUFFIX, TARGET  # noqa: E402

BUILDS = {"native": {}, "reference": {"SNESRECOMP_PROGRAM_FALLBACK": "interpreter"}}
# native: this repository, built by tools/build.sh. reference: the toolkit's build_rom.sh --interpreted in work/reference
# EBBR_BUILD=work/build-release checks the release build instead.
EXES = {"native": os.environ.get("EBBR_BUILD", f"work/build{SUFFIX}") + "/" + TARGET, "reference": REFERENCE}
SAVES = {"native": f"saves{SUFFIX}", "reference": "saves"}
PARTS = ("wram.bin", "vram.bin", "sram.bin", "cgram.bin", "oam.bin", "fb.bgrx")
HIDDEN = {"SDL_VIDEODRIVER": "dummy", "SDL_AUDIODRIVER": "dummy", "SDL_XINPUT_ENABLED": "0"} | {
    f"SDL_JOYSTICK_{k}": "0" for k in ("HIDAPI", "RAWINPUT", "DIRECTINPUT", "WGI", "GAMEINPUT")}
LOW_PRIORITY = getattr(subprocess, "BELOW_NORMAL_PRIORITY_CLASS", 0)


def start(name, out, inputs, frames, every, srm=None, state=None, shift=0):
    exe = (ROOT / EXES[name]).with_suffix(".exe" if os.name == "nt" else "")
    folder = out / name
    (folder / "dumps").mkdir(parents=True)
    (folder / "config.ini").write_text("[Graphics]\nOutputMethod = SDL-Software\n[General]\nDisableFrameDelay = 1\n[Redux]\nFixBars = 0\n")
    if srm:
        (folder / SAVES[name]).mkdir()
        shutil.copyfile(srm, folder / SAVES[name] / "save.srm")
    marks = list(range(every - shift % every, frames - 2, every))
    script, last = [], 0
    for m in marks:
        script += [f"wait {m - last}", f"dump f{m:06d}", "wait 1", f"dump f{m + 1:06d}", "wait 1", f"dump f{m + 2:06d}"]
        last = m + 2
    (folder / "dumps.txt").write_text("\n".join(script) + "\n")
    env = os.environ | HIDDEN | BUILDS[name] | {
        "SNESRECOMP_DUMP_DIR": str(folder / "dumps"), "SNESRECOMP_STATE_TRACE": str(folder / "trace.csv")}
    log = open(folder / "log.txt", "wb")
    args = [str(exe), "--rom", str(ROM), "--config", str(folder / "config.ini"),
            "--data-dir", str(folder), "--no-launcher", "--unpaced", "--input-script", str(inputs),
            "--script", str(folder / "dumps.txt"), "--exit-at-frame", str(frames)]
    args += ["--load-state", str(state)] if state else []
    return subprocess.Popen(args, cwd=folder, env=env, stdin=subprocess.DEVNULL, stdout=log, stderr=log,
                            creationflags=LOW_PRIORITY), folder, marks


def stack_pointers(path):
    """CRC32 of the work RAM -> stack pointer. Trace columns: frame, CRC32, A, X, Y, S, D, then three bytes."""
    with open(path, newline="") as f:
        return {int(r[1], 16): int(r[5], 16) for r in csv.reader(f) if len(r) == 10}


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("inputs", type=Path, help="input script, or with --recheck a finished run's folder")
    p.add_argument("--recheck", action="store_true", help="compare a finished run again without playing it")
    p.add_argument("--frames", type=int)
    p.add_argument("--every", type=int, default=500)
    p.add_argument("--timeout", type=int, default=600)
    a = p.parse_args()
    if a.recheck:
        return check(a.inputs)
    if not a.frames:
        p.error("--frames is needed")
    return run(ROOT / "runs" / f"{a.inputs.stem}-{time.strftime('%Y%m%d-%H%M%S')}", a.inputs, a.frames, a.every, a.timeout)


def run(out, inputs, frames, every, timeout, srm=None, state=None, shift=0):
    """Play inputs on both builds, from power-on (with the battery save srm) or from a save state, and compare them.

    shift moves the checkpoints: with the game frame a save state was made at, they fall on multiples of every."""
    began = time.time()
    running = {n: start(n, out, inputs.resolve(), frames, every, srm, state, shift) for n in BUILDS}
    bad = False
    waiting = dict(running)
    while waiting:
        for n, (proc, folder, _) in list(waiting.items()):
            if proc.poll() is not None:
                print(f"{n}: exit {proc.returncode} after {time.time() - began:.1f} s")
                bad |= proc.returncode != 0
                del waiting[n]
            elif time.time() - began > timeout:
                proc.kill()
                print(f"{n}: stopped after {timeout} s")
                bad = True
                del waiting[n]
        time.sleep(0.1)
    for n, (_, folder, _) in running.items():
        text = (folder / "log.txt").read_text(errors="replace")
        for percent in re.findall(r'"processor":"S-CPU".*?"native_percent":([\d.]+)', text):
            print(f"{n}: {percent}% of the main CPU's work compiled")
    return check(out, bad)


def check(out, bad=False):
    """Compare the dumps of a finished run."""
    folders = [out / n for n in BUILDS]
    marks = [int(m) for m in re.findall(r"dump f(\d+)", (folders[0] / "dumps.txt").read_text())]
    sp = [stack_pointers(f / "trace.csv") for f in folders]
    totals = {k: 0 for k in PARTS}
    compared = {k: 0 for k in PARTS}
    dead = missing = midwork = 0
    ram = {}                                     # checkpoint -> does the work RAM match in one of its frames
    first = None
    for m in marks:
        point = next((p for p in (m - 2, m - 1) if p in ram), m)
        for part in PARTS:
            files = [f / "dumps" / f"f{m:06d}.{part}" for f in folders]
            if not all(x.exists() for x in files):
                missing += 1
                continue
            x, y = (f.read_bytes() for f in files)
            compared[part] += 1
            if part == "wram.bin":
                ram.setdefault(point, "")
            if x == y:
                if part == "wram.bin":
                    ram[point] = None
                continue
            diff = [i for i in range(min(len(x), len(y))) if x[i] != y[i]]
            if part == "wram.bin":
                nearby = [s.get(zlib.crc32(d)) for s, d in zip(sp, (x, y))]
                if None not in nearby and nearby[0] == nearby[1]:
                    live = [i for i in diff if not nearby[0] - 0x200 < i <= nearby[0]]
                    dead += len(diff) - len(live)
                    diff = live
                if not diff and len(x) == len(y):
                    ram[point] = None
                elif ram[point] is not None:
                    ram[point] = ram[point] or f"frame {m}, {part}: {len(diff)} bytes, first at {diff[0]:05X}"
                midwork += bool(diff)
                continue
            if diff or len(x) != len(y):
                totals[part] += 1
                first = first or f"frame {m}, {part}: {len(diff)} bytes, first at {diff[0]:05X}" if diff else first or f"frame {m}, {part}: sizes"
    log = folders[0] / "log.txt"                 # the toolkit names a routine that returned with other widths than declared
    widths = sorted(set(re.findall(r"\[exit_widths\].*", log.read_text(errors="replace")))) if log.exists() else []
    for line in widths:
        print("WRONG DECLARATION:", line)
    lasting = [v for v in ram.values() if v is not None]
    totals["wram.bin"] = len(lasting)
    first = first or (lasting[0] if lasting else None)
    print(f"\n{len(ram)} checkpoints, {len(marks)} frames, up to frame {marks[-1]}")
    for part in PARTS:
        print(f"  {part:10} compared {compared[part]:4}  different {totals[part]:4}")
    print(f"  dead stack bytes that differed: {dead}; frames caught in the middle of work: {midwork}")
    if missing:
        print(f"  MISSING dump files: {missing}")
    if first:
        print(f"  first difference: {first}")
    same = not bad and not widths and not missing and not any(totals.values()) and all(compared.values())
    print("RESULT:", "same game state at every checkpoint" if same else "NOT the same (or not fully checked)")
    print(out)
    return 0 if same else 1


if __name__ == "__main__":
    sys.exit(main())
