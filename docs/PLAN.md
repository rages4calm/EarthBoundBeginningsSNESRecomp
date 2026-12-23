# Plan

Status 2026-12-23: steps 1 and 2 are done. Next is step 3, waiting for the owner's go-ahead.

## Measured so far

Toolkit `774434f3`, 21,500 frames from power-on to the end of the first battle, both builds at once, hidden, unpaced.

| | First build | Now | Reference |
|---|---|---|---|
| Main CPU work compiled | 94.66% | 96.38% | 0.015% |
| Routine versions refused | 228 of 1,135 | 7 of 1,204 | |

- 42 checkpoints, 500 frames apart: live work memory, video memory, save memory, palettes, sprites and picture are the
  same as the reference. 38 dead stack bytes differed.
- The compare tool caught each of four planted one-byte changes.
- A save is on disk even when the game is killed right after it. A save state brings the machine back exactly. A new
  player's settings have no mods, rewind or fast-forward.
- Of the 3.62% still interpreted, half is code no list names yet (step 3) and nearly half is compiled code that was
  interrupted and finished in the interpreter. Refused routines are 0.12% of all work.

Not tested: anything after the first battle, sound by ear, loading a battery save, long sessions, a real window, a real
controller, speed.

Repeat it:

    tools/build.sh
    python -B tests/check_port.py
    python -B tools/compare_builds.py tests/inputs/first-battle.txt --frames 21500

## Why routines were refused

A caller is compiled only when the register widths its callee returns with are known. The toolkit lost track because
EBBR's patch jumps out of the middle of routines and back in, and calls routines in other banks with hand-pushed return
addresses. `tools/exits.py` follows both and writes what it proves into `recomp/bank*.cfg`; it agrees with all 720
returns the toolkit had proven itself. A jump through a pointer in memory is assumed to keep the widths, because every
routine that would not is only ever called directly. **The compiled game does not check these facts while it runs**, so
the comparison with the reference has to cover them. Reported to the toolkit.

The 7 left are right to stay interpreted: the outermost game loop (4 entries), a jump back to a saved point (`C40085`)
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
  then replayed on both builds, and compared all the way. It is also the only honest way to measure "100% native".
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
| Real window, controllers, screens and sound | Hidden runs cannot judge these | Short checks by the owner |

## Known issues in EBBR 1.2 that stay

Magic Butterflies out of bounds in some caves; the "ghost equip scramble"; Ana rarely starting Mushroomised; enemies that
appear during the PSI Teleport run-up can be invisible. Source: their newsroom page.
