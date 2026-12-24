"""Keep routines whose control flow depends on run-time data interpreted (toolkit docs/STACK_IDIOM_PASS.md). Run by
tools/build.sh after each regen. The toolkit's own script only knows recomp/ and src/gen/; this points it at an edition's."""
import sys

from edition import RECOMP, ROM, ROOT, SUFFIX

sys.path.insert(0, str(ROOT / "snesrecomp/tools/compile_list"))
from rommap import RomMap  # noqa: E402
from stack_idioms import apply, compiled_functions, scan  # noqa: E402

found = scan(compiled_functions(str(ROOT / f"src/gen{SUFFIX}")), RomMap(ROM.read_bytes()))
for (name, entry), (_, _, why) in sorted(found.items(), key=lambda k: k[0][1]):
    print(name, f"${entry:06X}", *why, sep="\n   ")
print(f"{len(found)} compiled routine(s) have data-dependent control flow")
print(f"{len(apply(str(RECOMP / 'symbols.toml'), found))} routine(s) set to interpreted")
