#!/usr/bin/env bash
# Build both editions' libraries for 64-bit ARM Android, for tools/package_android.py: work/build-android and work/build-redux-android.
#
#   tools/build_android.sh [--edition redux]        without --edition: both
#
# The generated C has to be there already (tools/build.sh). Needs the Android NDK (ANDROID_NDK_HOME, else the newest in the
# Android SDK), cmake and ninja. The Windows build's profile is not used: it comes from another compiler version, and what one
# gains on a phone has not been measured.
set -euo pipefail
cd "$(dirname "$0")/.."
editions="ebbr redux"; [ "${1:-}" = --edition ] && editions=$2
export CMAKE_BUILD_PARALLEL_LEVEL=${CMAKE_BUILD_PARALLEL_LEVEL:-4}      # 2 when memory is short
SDK="${ANDROID_HOME:-${LOCALAPPDATA:-$HOME}/Android/Sdk}"
NDK="${ANDROID_NDK_HOME:-$(ls -d "$SDK"/ndk/* | sort -V | tail -1)}"
NDK="$(cygpath -m "$NDK" 2>/dev/null || echo "$NDK")"
CACHE=(); if command -v ccache >/dev/null; then CACHE=(-DCMAKE_C_COMPILER_LAUNCHER=ccache -DCMAKE_CXX_COMPILER_LAUNCHER=ccache); fi
for edition in $editions; do
    case $edition in ebbr) S=;; redux) S=-redux;; *) echo "unknown edition $edition: ebbr or redux" >&2; exit 1;; esac
    BUILD=work/build$S-android
    nice -n 10 cmake -S . -B "$BUILD" -G Ninja "-DEBBR_EDITION=$edition" -DCMAKE_BUILD_TYPE=Release -DEBBR_PLAYTEST=OFF \
        -DSNESRECOMP_ENABLE_LUA=OFF -DSNESRECOMP_BUILD_PROFILE=release "-DCMAKE_TOOLCHAIN_FILE=$NDK/build/cmake/android.toolchain.cmake" \
        -DANDROID_ABI=arm64-v8a -DANDROID_PLATFORM=android-26 "${CACHE[@]}"
    nice -n 10 cmake --build "$BUILD"
    echo "built $BUILD"
done
