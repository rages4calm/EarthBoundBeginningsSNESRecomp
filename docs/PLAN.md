# Plan

Status 2026-12-23: steps 1 and 2 are done, step 3 is under way, and the launcher (step 7) works: see [LAUNCHER.md](LAUNCHER.md).

Since 0.1.1 the port is more than an exact copy, as the owner decided with a wider plan. All of it starts off:

| What | State | Where |
|---|---|---|
| Redux, ShadowOne333's version, as a second program | native, checked like EBBR up to the first battle | [REDUX.md](REDUX.md) |
| Widescreen in both editions | checked in 48 places in EBBR and 24 in Redux, and in battles | [WIDESCREEN.md](WIDESCREEN.md) |
| Fast-forward, rewind, screen shaders, settings in the game | working | [CONTROLS.md](CONTROLS.md) |
| Edition choice, keys, hotkeys and controller pages in the launcher | working | [LAUNCHER.md](LAUNCHER.md) |

**Not tried yet:** a long session of real play with any of it, and the new launcher pages with a real controller.

## Measured so far

Toolkit `9d77f3b4` (the first two columns: `774434f3`), 21,500 frames from power-on to the end of the first battle, both builds at once, hidden, unpaced.

| | First build | After step 2 | Now | Reference |
|---|---|---|---|---|
| Main CPU work compiled | 94.66% | 96.38% | 97.58% | 0.015% |
| Routine versions compiled | 907 | 1,197 | 2,439 | |
| Routine versions refused | 228 | 7 | 41 | |

- 42 checkpoints, 500 frames apart, three frames at each: live work memory, video memory, save memory, palettes, sprites and picture are the
  same as the reference, and so is the dead part of the stack.
- The compare tool caught each of four planted one-byte changes.
- A save is on disk even when the game is killed right after it. A save state brings the machine back exactly. A new
  player's settings have no mods, rewind or fast-forward.
- `tools/entries.py` finds routines the game reaches only through stored pointers (battle actions, event scripts,
  constants, captured runs). Most of the 41 refused are guesses of its that turned out to be data.
- **Fights:** `tests/battle_sweep.py` puts each of the 174 different sets of enemies into the first battle. On the 0.1.1 release
  build, 153 were run, at three frames in a row, and all 153 are the same. The owner ended the run there; the other
  21 were last run on older builds.
- **The owner's own session** of 2026-12-23, 10,980 frames, replays the same as it was played and the same as the reference.
- **Fixed: a small timing drift.** In 4 of those fights (78, 236, 302, 454) the compiled game was briefly out of step with
  the same program running interpreted. The cause was in the toolkit's timing and is fixed in `9d77f3b4`. In each of the
  4, 200 frames in a row now match exactly (`tests/closeup.py`).
- The hotkeys in [CONTROLS.md](CONTROLS.md) were pressed and do what it says, except Pause, which was only read from the
  settings (`tests/check_hotkeys.py`, `tests/check_playtest_copy.py`).
- Keys changed on the game's Controls page show in the launcher and the other way round (`tests/check_controls_page.py`, then the
  launcher's tests with `EBBR_PAGE_FILES`). Controller buttons were checked through the settings file, not pressed on that page.

Not tested: anything after the first battle except those fights, sound by ear, loading a battery save, long sessions. Speed: [PERFORMANCE.md](PERFORMANCE.md). The owner plays with a
real controller in a real window, and it works.

Repeat it:

    tools/build.sh
    python -B tests/check_port.py
    python -B tools/compare_builds.py tests/inputs/first-battle.txt --frames 21500
    python -B tests/battle_sweep.py --spread 10

## Why routines were refused

A caller is compiled only when the register widths its callee returns with are known. The toolkit lost track because
EBBR's patch jumps out of the middle of routines and back in, and calls routines in other banks with hand-pushed return
addresses. `tools/exits.py` follows both and writes what it proves into `recomp/bank*.cfg`; it agrees with all 720
returns the toolkit had proven itself. A jump through a pointer in memory is assumed to keep the widths, because every
routine that would not is only ever called directly. The compiled game checks these facts while it runs and writes an
`[exit_widths]` line when one is wrong. None has appeared so far.

Seven are right to stay interpreted: the outermost game loop (4 entries), a jump back to a saved point (`C40085`)
and two error screens that never return. `tools/analyze.py` lists them in seconds without building.

## Steps

1. **Done. Project in the repository.** Move the scaffold (no generated code) to the root, pin the toolkit, write saves when
   the game saves, switch off cheats and mods.
2. **Done. Fix the refused routines at their cause,** starting with the helpers that hold back the most.
3. **Cover the whole game** (below), growing the compiled list from each run.
4. **Check against Snes9x and Mesen** at points across the game, and move saves both ways.
5. **Sound:** compare, then try the sound-chip recompiler. Keep it only if the output is identical.
6. **Speed and stability:** measure before and after, list the original's slowdowns, long runs, unplug, sleep, quitting
   during a save.
7. **Companion Launcher** with setup, settings, saves, updates and credits.
8. **`docs/NEW-EBBR-VERSION.md`** and a rehearsal with a stand-in version.
9. **Release list for the owner.** Nothing public before a yes.

## Covering the whole game

- **A recorded real playthrough is the backbone.** The port records only the buttons, from power-on. The recording is
  then replayed on both builds, and compared all the way ([MARKS.md](MARKS.md)). It is also the only honest way to measure "100% native".
- **Scripted runs from saves** fill what one playthrough misses: each shop, PSI, status effect, vehicle, losing a
  battle, the optional Zoo, each party leader.
- **A checklist** of places, enemies, PSI, items and scenes, made on this PC from the player's ROM, marks what has been
  reached. Only numbers go in the repository.
- **The toolkit's per-call check** runs each compiled routine against the interpreter on its first real calls.

## Risks

| Risk | What it means | Answer |
|---|---|---|
| Coverage | Rare scenes stay untested | The checklist shows what is missing; the interpreter stays as a safety net |
| A recording stops matching after a change | It has to be replayed from a save | Split recordings at each save |
| Both builds share graphics and sound code | They could be wrong together | Snes9x and Mesen comparison |
| A refusal needs a toolkit change | Waiting on the toolkit | Report it to the toolkit session |
| Compiled code runs a few clocks off | A busy frame can end a step apart | Toolkit fix; repeat with `tests/closeup.py` |
| Real window, controllers, screens and sound | Hidden runs cannot judge these | Short checks by the owner |

## Known issues in EBBR 1.2 that stay

Magic Butterflies out of bounds in some caves; the "ghost equip scramble"; Ana rarely starting Mushroomised; enemies that
appear during the PSI Teleport run-up can be invisible. Source: their newsroom page.
