"""clean_kit_paths.py OUT_FOLDER DLL...

Copies the Companion Launcher packages' DLLs without the full path of their builder's .pdb files, which only debuggers
read (tools/package_release.py does the same for Windows). EbbrPort.Launcher.Android.csproj puts the copies in the APK.
"""
import re
import sys
from pathlib import Path

out = Path(sys.argv[1])
out.mkdir(parents=True, exist_ok=True)
for name in sys.argv[2:]:
    data = Path(name).read_bytes()
    clean = re.sub(rb"[A-Za-z]:[\\/][^\0]{1,400}?[\\/]([^\\/\0]+\.pdb)\0", lambda m: m[1].ljust(len(m[0]), b"\0"), data)
    assert len(clean) == len(data)
    (out / Path(name).name).write_bytes(clean)
