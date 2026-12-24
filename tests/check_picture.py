"""The picture stays the original's in a real window, for a new player and with settings an older version saved, and a chosen
shader and widescreen do what they say. Hidden, seconds.

    python -B tests/check_picture.py          EBBR_BUILD=work/build-release checks the release build
"""
import os
import re
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(ROOT / "tools"))
from compare_builds import EXES, HIDDEN, ROM  # noqa: E402

EXE = (ROOT / EXES["native"]).with_suffix(".exe" if os.name == "nt" else "")
OUT = ROOT / "runs" / f"check-picture-{time.strftime('%Y%m%d-%H%M%S')}"
# What 0.1.0 wrote when the volume was changed, and every extra switched on by hand.
OLD = "Mode7Enabled = 1\nMode7Scale = 8\nMode7Supersample = 4\nOutputMethod = OpenGL\nRenderer = auto\nVSync = 1\n"
EXTRAS = OLD + "LinearFiltering = 1\nBlurBorders = 1\nFrameBlend = 1\nWidescreen = 1\nColorFilter = crt\nShader = nothing.glslp\n"


CHOSEN = "OutputMethod = OpenGL\nShader = assets/shaders/crt-soft.glslp\n[Widescreen]\nEnabled = 1\nShape = 16:9\n"


def main():
    checks = []
    for name, graphics in (("new player", None), ("settings from 0.1.0", OLD), ("extras switched on by hand", EXTRAS), ("shader and widescreen", CHOSEN)):
        d = OUT / name.replace(" ", "-")
        d.mkdir(parents=True)
        args = [str(EXE), "--rom", str(ROM), "--data-dir", str(d), "--no-launcher", "--unpaced", "--exit-at-frame", "300"]
        if graphics:
            (d / "config.ini").write_text(f"[Graphics]\n{graphics}[General]\nRunAhead = 2\n")
        subprocess.run([sys.executable, "-B", str(ROOT / "tools/hidden_desktop.py"), str(d), str(d / "log.txt"), *args],
                       env=os.environ | {k: v for k, v in HIDDEN.items() if k != "SDL_VIDEODRIVER"} | {"EBBR_WS_LOG": "1"}, timeout=60)
        log = (d / "log.txt").read_text(errors="replace")
        checks.append(("RUN_FRAMES reached after 300" in log and "renderer initialized: opengl" in log, f"{name}: a window with OpenGL"))
        if graphics == CHOSEN:
            passes = re.search(r"preset_passes=(\d+)", log)
            checks.append((bool(passes) and int(passes[1]) > 0 and '"enhanced_compositions":0' in log, f"{name}: the shader runs ({passes and passes[1]} passes)"))
            checks.append(("[wide] frame" in log, f"{name}: the wide picture is drawn"))        # said only while there are side columns
            continue
        checks.append(("[wide]" not in log, f"{name}: 256 columns"))
        checks.append(("preset_passes=0 hd_programs=0" in log and '"enhanced_compositions":0' in log, f"{name}: no HD Mode 7 and no shader"))
    for ok, what in checks:
        print("PASS " if ok else "FAIL ", what)
    print(OUT)
    return 0 if all(ok for ok, _ in checks) else 1


if __name__ == "__main__":
    sys.exit(main())
