#!/usr/bin/env bash
# Build both editions for 64-bit Linux, fully optimized, for tools/package_linux.py: work/build-linux and work/build-redux-linux.
#
#   LINUX_KIT=<folder> tools/build_linux.sh [--edition redux]        without --edition: both
#
# The generated C has to be there already (tools/build.sh). On Linux itself nothing else is needed but clang, lld and the
# packages SDL3 needs for a build, and LINUX_KIT stays unset. Elsewhere, such as on Windows, LINUX_KIT names a folder with
#   sysroot/              a Debian 11 with those packages (cmake/linux_x64_toolchain.cmake says which folders of it)
#   pkgconf/pkgconf/.bin/pkgconf.exe and wayland-scanner.bat      the two programs SDL's build asks
# The profile is the Windows build's (work/ebbr*.profdata, docs/PERFORMANCE.md): the game's code is the same C on both. The build
# folders lie as deep as work/build-train, because the profile knows a file's own functions by its path from there.
set -euo pipefail
cd "$(dirname "$0")/.."
editions="ebbr redux"; [ "${1:-}" = --edition ] && editions=$2
export CMAKE_BUILD_PARALLEL_LEVEL=4
CROSS=()
if [ -n "${LINUX_KIT:-}" ]; then
    export LINUX_SYSROOT="$LINUX_KIT/sysroot"
    CROSS=(-DCMAKE_TOOLCHAIN_FILE=cmake/linux_x64_toolchain.cmake "-DPKG_CONFIG_EXECUTABLE=$LINUX_KIT/pkgconf/pkgconf/.bin/pkgconf.exe"
           "-DWAYLAND_SCANNER=$LINUX_KIT/wayland-scanner.bat")
else
    CROSS=(-DCMAKE_C_COMPILER=clang -DCMAKE_CXX_COMPILER=clang++)
fi
for edition in $editions; do
    case $edition in ebbr) S=;; redux) S=-redux;; *) echo "unknown edition $edition: ebbr or redux" >&2; exit 1;; esac
    PROFILE=work/ebbr$S.profdata BUILD=work/build$S-linux
    [ -f "$PROFILE" ] && [ -z "$(find src/gen$S -name '*.c' -newer "$PROFILE" -print -quit)" ] ||
        { echo "no $PROFILE, or the generated C is newer: run tools/build.sh with --train first" >&2; exit 1; }
    # Parts compiled with an older profile do not link with new ones, and ninja does not see that the profile changed.
    if [ -f "$BUILD/build.ninja" ] && ! sha256sum --status -c "$BUILD/profile.sum" 2>/dev/null; then cmake --build "$BUILD" --target clean; fi
    nice -n 10 cmake -S . -B "$BUILD" -G Ninja "-DEBBR_EDITION=$edition" -DCMAKE_BUILD_TYPE=Release "${CROSS[@]}" -DEBBR_PLAYTEST=OFF \
        -DSNESRECOMP_ENABLE_LUA=OFF -DSNESRECOMP_BUILD_PROFILE=release "-DSNESRECOMP_PGO=$PWD/$PROFILE"
    sha256sum "$PROFILE" > "$BUILD/profile.sum"
    nice -n 10 cmake --build "$BUILD"
    echo "built $BUILD"
done
