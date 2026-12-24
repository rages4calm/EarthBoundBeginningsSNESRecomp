#!/usr/bin/env bash
# Generate the C from the ROM and build the port into work/build. Low priority, 4 jobs, and only starts once the PC has
# 10 GB of free memory and is under 60% CPU.
#
#   tools/build.sh [--no-regen] [--play] [--train] [--release]
#     --no-regen  only the port's own code changed
#     --play      also build work/build-play, the owner's own copy with the marking keys (never for a release)
#     --train     build work/build-train, play it through known parts of the game and save which code is busy
#                 (work/ebbr.profdata). Needed once after each regen, before --release
#     --release   build work/build-release instead, with full optimization, for tools/package_release.py
set -euo pipefail
cd "$(dirname "$0")/.."
ROM="EarthBound Beginnings (USA).sfc"
WANT=e878b83e9b00b51f8da6d038a5cbaf31cb9dccff5e11f0a7014048f4511f582c
[ "$(sha256sum "$ROM" | cut -d' ' -f1)" = "$WANT" ] || { echo "$ROM is not EBBR 1.2" >&2; exit 1; }
export CMAKE_BUILD_PARALLEL_LEVEL=4 CARGO_BUILD_JOBS=4 PYTHONDONTWRITEBYTECODE=1
PY=python3; command -v $PY >/dev/null || PY=python

room() {
    # Not Win32_Processor.LoadPercentage: on this PC it says 100% while the counters say 10-30%.
    powershell.exe -NoProfile -Command '$c = ((Get-Counter "\Processor(_Total)\% Processor Time" -SampleInterval 1 -MaxSamples 5).CounterSamples | Measure-Object CookedValue -Average).Average; $m = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB; "{0:N0}% CPU, {1:N1} GB free" -f $c, $m; if ($c -lt 60 -and $m -ge 10) { exit 0 } else { exit 1 }'
}
# One heavy job at a time, also when several people or agents work in this folder.
mkdir -p work
until mkdir work/build.lock 2>/dev/null; do echo "waiting for another build (work/build.lock)"; sleep 15; done
trap 'rmdir work/build.lock' EXIT
if command -v powershell.exe >/dev/null; then
    until room; do echo "waiting for room"; sleep 15; done
fi
if [[ " $* " != *" --no-regen "* ]]; then
    nice -n 10 bash tools/regen.sh --rom "$ROM" --native-coverage work/native_coverage.json
    # Routines whose control flow depends on run-time data stay interpreted (toolkit docs/STACK_IDIOM_PASS.md).
    for pass in 1 2 3; do
        out=$($PY -I snesrecomp/tools/compile_list/stack_idioms.py . "$ROM" --apply); tail -2 <<<"$out"
        grep -q '^0 routine(s) set to interpreted' <<<"$out" && break
        nice -n 10 bash tools/regen.sh --rom "$ROM" --native-coverage work/native_coverage.json
    done
fi
LAUNCH=()
if command -v ccache >/dev/null; then
    BASE=$PWD; command -v cygpath >/dev/null && BASE=$(cygpath -m "$PWD")
    for l in C CXX; do LAUNCH+=("-DCMAKE_${l}_COMPILER_LAUNCHER=cmake;-E;env;CCACHE_BASEDIR=$BASE;ccache"); done
fi
build() {
    nice -n 10 cmake -S . -B "$1" -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_C_COMPILER=clang -DCMAKE_CXX_COMPILER=clang++ "${LAUNCH[@]}" "-DEBBR_PLAYTEST=$2" "-DSNESRECOMP_BUILD_PROFILE=${3:-quick}" "-DSNESRECOMP_PGO=${4:-}"
    nice -n 10 cmake --build "$1"
    echo "built $1"
}
if [[ " $* " == *" --train "* ]]; then
    build work/build-train OFF release GENERATE
    $PY -B tools/train.py
fi
if [[ " $* " == *" --release "* ]]; then
    [ -f work/ebbr.profdata ] && [ -z "$(find src/gen -name '*.c' -newer work/ebbr.profdata -print -quit)" ] ||
        { echo "the generated C is newer than work/ebbr.profdata: run with --train too" >&2; exit 1; }
    build work/build-release OFF release "$PWD/work/ebbr.profdata"
fi
[[ " $* " == *" --train "* || " $* " == *" --release "* ]] && exit 0
build work/build OFF
if [[ " $* " == *" --play "* ]]; then build work/build-play ON; fi
