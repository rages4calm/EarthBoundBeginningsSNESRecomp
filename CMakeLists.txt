cmake_minimum_required(VERSION 3.20)
project(EarthBoundBeginningsSNESRecomp C CXX)

set(CMAKE_C_STANDARD 11)

# Which game this build tree is for: EBBR 1.2, or ShadowOne333's Redux of it. Each is its own program.
set(EBBR_EDITION "ebbr" CACHE STRING "ebbr or redux")
if(EBBR_EDITION STREQUAL "ebbr")
    set(GAME EarthBoundBeginningsSNESRecomp)
    set(GAME_SUFFIX "")
    set(GAME_IDENTITY rom_identity.txt)
    set(GAME_TITLE "EarthBound Beginnings remake (EBBR)")
elseif(EBBR_EDITION STREQUAL "redux")
    set(GAME EarthBoundBeginningsReduxSNESRecomp)
    set(GAME_SUFFIX "-redux")
    set(GAME_IDENTITY rom_identity_redux.txt)
    set(GAME_TITLE "EarthBound Beginnings Redux")
else()
    message(FATAL_ERROR "EBBR_EDITION is ebbr or redux, not ${EBBR_EDITION}")
endif()

# Release pin for lobby matching. Release builds stamp the VERSION file so two
# peers can prove they are the same build; everything else stamps "dev".
file(READ "${CMAKE_CURRENT_SOURCE_DIR}/VERSION" _GAME_VER_RAW)
string(STRIP "${_GAME_VER_RAW}" GAME_RELEASE_VERSION)
set(SNESRECOMP_BUILD_VERSION "" CACHE STRING
    "Lobby release pin (empty = Release uses VERSION, else dev)")
if(SNESRECOMP_BUILD_VERSION STREQUAL "")
    get_property(_is_multi GLOBAL PROPERTY GENERATOR_IS_MULTI_CONFIG)
    if(_is_multi)
        set(SNESRECOMP_BUILD_VERSION "$<IF:$<CONFIG:Release>,${GAME_RELEASE_VERSION},dev>")
    elseif(CMAKE_BUILD_TYPE STREQUAL "Release")
        set(SNESRECOMP_BUILD_VERSION "${GAME_RELEASE_VERSION}")
    else()
        set(SNESRECOMP_BUILD_VERSION "dev")
    endif()
endif()

set(SNESRECOMP_ROOT "${CMAKE_SOURCE_DIR}/snesrecomp" CACHE PATH
    "Path to the snesrecomp checkout used by this game")
if(NOT EXISTS "${SNESRECOMP_ROOT}/runner/runner.cmake")
    message(FATAL_ERROR
        "snesrecomp submodule missing at ${SNESRECOMP_ROOT}.\n"
        "Run: git submodule update --init --recursive")
endif()
# Mod packages are part of every project, not an option. The launcher's Mods
# page, the .snesmod loader, the trusted-plugin registry and netplay's mod-set
# gate all hang off this one switch; a build without it cannot exchange mods
# with a peer that has them, and the framework says so at every lobby init.
# Must precede the include: runner.cmake reads it to add the loader sources.
set(SNESRECOMP_ENABLE_MODS ON CACHE BOOL
    "Mod package loader + trusted plugins (required for every title)" FORCE)
if(NOT WIN32)
    # What a player's system may lack is built in or not used. libcurl would only serve RetroAchievements, which this port has not.
    include(cmake/portable_deps.cmake)
    set(CMAKE_DISABLE_FIND_PACKAGE_CURL ON)
    # libGL.so.1 is on every desktop; libOpenGL.so.0 is a package of its own that Debian and Ubuntu may lack.
    set(OpenGL_GL_PREFERENCE LEGACY)
endif()
# The toolkit's own marking keys stay out of every build: players must not get them, and the owner's copy has src/playtest.c.
set(SNESRECOMP_ENABLE_MARKS OFF CACHE BOOL "The toolkit's marking keys (docs/PLAYTEST_MARKS.md)" FORCE)
include(${SNESRECOMP_ROOT}/runner/runner.cmake)

if(ANDROID)
    # One app loads the library of the edition being played, each in a process of its own (launcher/android).
    add_library(${GAME} SHARED src/touch.c)
    set_target_properties(${GAME} PROPERTIES OUTPUT_NAME ebbr${GAME_SUFFIX})
    # 16 KB memory pages (Android 15 and newer devices).
    target_link_options(${GAME} PRIVATE -Wl,-z,max-page-size=16384)
else()
    add_executable(${GAME})
endif()
target_sources(${GAME} PRIVATE
    ${SNESRECOMP_RUNNER_SOURCES}
    src/main.c
    src/host_contract.c
    src/game_rtl.c
    src/port.c
    src/smooth.c
    src/gen_stubs.c
)
file(GLOB WIDESCREEN_SOURCES CONFIGURE_DEPENDS src/widescreen*.c)
target_sources(${GAME} PRIVATE ${WIDESCREEN_SOURCES})

if(EBBR_EDITION STREQUAL "redux")
    target_compile_definitions(${GAME} PRIVATE EBBR_REDUX=1)
    # Its own rom-redux.cfg instead of rom.cfg (src/redux_paths.c).
    target_sources(${GAME} PRIVATE src/redux_paths.c)
    set_source_files_properties(${SNESRECOMP_RUNNER_ROOT}/src/launcher_cache.c PROPERTIES
        COMPILE_DEFINITIONS snesrecomp_exe_dir_path=ReduxFilePath)
endif()

# The program's icon, the same as the launcher's.
if(WIN32)
    # A windowed program, as the toolkit's own project setup makes it. A console program opens a black window beside the game.
    set_target_properties(${GAME} PROPERTIES WIN32_EXECUTABLE TRUE)
    target_sources(${GAME} PRIVATE "${SNESRECOMP_RUNNER_ROOT}/src/desktop/winmain.c")
    target_link_libraries(${GAME} PRIVATE shell32 user32)
    enable_language(RC)
    file(WRITE "${CMAKE_BINARY_DIR}/icon.rc.in" "1 ICON \"${CMAKE_SOURCE_DIR}/assets/icon.ico\"\n")
    configure_file("${CMAKE_BINARY_DIR}/icon.rc.in" "${CMAKE_BINARY_DIR}/icon.rc" COPYONLY)
    set_source_files_properties("${CMAKE_BINARY_DIR}/icon.rc" PROPERTIES OBJECT_DEPENDS "${CMAKE_SOURCE_DIR}/assets/icon.ico")
    target_sources(${GAME} PRIVATE "${CMAKE_BINARY_DIR}/icon.rc")
endif()

# The owner's marking keys and play recorder (src/playtest.c). Local builds only: never set this for a release.
option(EBBR_PLAYTEST "Local builds: marking keys and play recorder" OFF)
if(EBBR_PLAYTEST)
    target_sources(${GAME} PRIVATE src/playtest.c)
    set_source_files_properties(src/playtest.c src/main.c src/game_rtl.c PROPERTIES COMPILE_DEFINITIONS EBBR_PLAYTEST)
endif()

# ROM identity. rom_identity.txt is the one place the digests live: the build
# turns it into snesrecomp_rom_identity.h (SNESRECOMP_ROM_EXPECTED_SHA256 and
# friends) for src/main.c, and tools/regen.sh, scripts/package_release.sh and
# the release workflow read the same file. A revision bump is one edit there.
snesrecomp_rom_identity(${GAME} ${CMAKE_SOURCE_DIR}/${GAME_IDENTITY})

# Generated recompiler output. Not committed: it is derived from a copyrighted
# ROM, so every developer regenerates it locally from their own copy -- and a
# release does not ship it either. With -DSNESRECOMP_SETUP_HOST=ON and an empty
# src/gen/, this builds the SETUP HOST instead: the same executable minus the
# recompiled code, whose only path is the launcher's Generate & rebuild wizard.
# That is what release zips contain; the player's machine produces the
# playable binary from their own ROM. Without the option an empty src/gen/ is
# still a hard error (the framework owns the message).
snesrecomp_target_generated_code(${GAME} ${CMAKE_SOURCE_DIR}/src/gen${GAME_SUFFIX})

# The mod catalog. This names WHERE the packages are; the framework owns the
# layout they are staged into beside the executable, and stages them on every
# build OF THE EXECUTABLE -- including the launcher's own Generate & rebuild on
# a player's machine, which builds only this target and would skip a sibling
# ALL target. mods/preloaded/packages/ holds reviewed, default-disabled
# packages; players install .snesmod archives through the launcher.
# snesrecomp/docs/MOD_PACKAGES.md.
#
# The framework insists on a catalog. This one stays empty, and src/main.c gives no game_id, so mods are off.
snesrecomp_target_mod_catalog(${GAME} ${CMAKE_SOURCE_DIR}/mods/preloaded)
# Any other directory the game reads exe-relative (a translations/ table, ...)
# is staged with snesrecomp_target_stage_dir, never with a separate ALL target.

target_include_directories(${GAME} PRIVATE
    ${SNESRECOMP_RUNNER_INCLUDE_DIRS}
    # common_rtl.c includes "config.h": the desktop key-map / Config contract
    # the framework host supplies (snesrecomp_target_desktop_host below).
    ${SNESRECOMP_ROOT}/runner/src/desktop
    ${CMAKE_SOURCE_DIR}/src
    ${CMAKE_SOURCE_DIR}/recomp${GAME_SUFFIX}
)
target_link_libraries(${GAME} PRIVATE ${SNESRECOMP_RUNNER_LIBRARIES})
target_compile_definitions(${GAME} PRIVATE
    SNES_GAME_VERSION="${SNESRECOMP_BUILD_VERSION}"
    SNES_GAME_TITLE="${GAME_TITLE}"
)
snesrecomp_target_sdl(${GAME})

# SDL3.dll for the launcher. The game links SDL3 statically; the launcher's controller page loads SDL3.dll from the game's
# folder and would otherwise list no controller. This is the same static SDL3, linked again into a DLL beside the exe.
if(WIN32 AND TARGET SDL3::SDL3-static AND NOT TARGET SDL3::SDL3-shared)
    add_library(launcher_sdl3 SHARED ${CMAKE_SOURCE_DIR}/cmake/sdl3_dll.c)
    # Spelled out: CMake's WHOLE_ARCHIVE feature emits --push-state, which this toolchain's lld does not take.
    target_link_options(launcher_sdl3 PRIVATE -Wl,--whole-archive $<TARGET_FILE:SDL3::SDL3-static> -Wl,--no-whole-archive
        -Wl,--export-all-symbols -s)
    target_link_libraries(launcher_sdl3 PRIVATE SDL3::SDL3-static)
    set_target_properties(launcher_sdl3 PROPERTIES OUTPUT_NAME SDL3 PREFIX ""
        RUNTIME_OUTPUT_DIRECTORY $<TARGET_FILE_DIR:${GAME}>
        ARCHIVE_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/launcher_sdl3)
    add_dependencies(${GAME} launcher_sdl3)
endif()
# The same for Linux, where the launcher looks for libSDL3.so.0.
if(CMAKE_SYSTEM_NAME STREQUAL "Linux" AND TARGET SDL3::SDL3-static AND NOT TARGET SDL3::SDL3-shared)
    add_library(launcher_sdl3 SHARED ${CMAKE_SOURCE_DIR}/cmake/sdl3_dll.c)
    set_target_properties(SDL3-static PROPERTIES POSITION_INDEPENDENT_CODE ON)
    target_link_options(launcher_sdl3 PRIVATE -Wl,--whole-archive $<TARGET_FILE:SDL3::SDL3-static> -Wl,--no-whole-archive -s
        -Wl,-soname,libSDL3.so.0)
    target_link_libraries(launcher_sdl3 PRIVATE SDL3::SDL3-static)
    set_target_properties(launcher_sdl3 PROPERTIES OUTPUT_NAME SDL3 SUFFIX .so.0 NO_SONAME ON
        LIBRARY_OUTPUT_DIRECTORY $<TARGET_FILE_DIR:${GAME}>)
    add_dependencies(${GAME} launcher_sdl3)
endif()

# The desktop host: launcher flow, ROM resolution, config.ini + [KeyMap],
# window + SDL/OpenGL presenters, audio, gamepads, the save-state browser and
# rewind filmstrip, the pacing clock, crash handlers and the post-mortem
# report. src/main.c is the shim that names this title and supplies its
# hooks; the host is the framework's and improves on a submodule pull.
# Add TIER2 once this port reads the interpreter-gap manifest after each run.
snesrecomp_target_desktop_host(${GAME})
snesrecomp_target_shader_presets(${GAME})
# rom.cfg (the ROM the wizard set this project up from; git-ignored) is
# staged beside the executable when none is there yet, so the first launch
# opens on that dump rather than asking for one.
if(EBBR_EDITION STREQUAL "ebbr")
    snesrecomp_target_rom_cache(${GAME})
endif()

# No pre-boot launcher in the game itself: the Companion Launcher starts it. Never add recomp-ui.

# Netplay is not built into this target.
# No multitap: two seats, one controller per port.
