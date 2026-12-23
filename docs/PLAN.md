# Plan

Status 2026-12-23: steps 1 and 2 are done, step 3 is under way. The launcher (step 7) has been started early: see [LAUNCHER.md](LAUNCHER.md).

## Measured so far

Toolkit `e26e56cb` (the first two columns: `774434f3`), 21,500 frames from power-on to the end of the first battle, both builds at once, hidden, unpaced.

| | First build | After step 2 | Now | Reference |
|---|---|---|---|---|
| Main CPU work compiled | 94.66% | 96.38% | 97.59% | 0.015% |
| Routine versions compiled | 907 | 1,197 | 2,439 | |
| Routine versions refused | 228 | 7 | 41 | |

- 42 checkpoints, 500 frames apart: live work memory, video memory, save memory, palettes, sprites and picture are the
  same as the reference. 114 dead stack bytes differed.
- The compare tool caught each of four planted one-byte changes.
- A save is on disk even when the game is killed right after it. A save state brings the machine back exactly. A new
  player's settings have no mods, rewind or fast-forward.
- `tools/entries.py` finds routines the game reaches only through stored pointers (battle actions, event scripts,
  constants, captured runs). Most of the 41 refused are guesses of its that turned out to be data.
- **Fights:** `tests/battle_sweep.py` puts each of the 174 different sets of enemies into the first battle. On the build
  before this one, checked at single frames, 162 were the same and 12 had small differences in work memory. Those 12
  were run again on this build, checked at three frames in a row: 8 are the same, 4 are not (groups 78, 236, 302, 454).
  The other 162 have not been run again.
- **Open: a small timing drift.** In those 4 fights the compiled game is briefly out of step with the same program
  running interpreted (`tests/closeup.py`). In fight 78 a rolling HP digit runs one step apart for part of the fight,
  and the end is the same. The interpreted runs agree with each other in every frame, so it is the compiled code's
  clock. Reported to the toolkit session on 2026-12-23.

Not tested: anything after the first battle except those fights, sound by ear, loading a battery save, long sessions, a real window, a real
controller, speed.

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
