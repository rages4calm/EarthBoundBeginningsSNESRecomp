# Plan

Status 2026-12-23: both builds work and match through the first battle. Waiting for the owner's go-ahead.

## Measured so far

Toolkit `774434f3`, 21,500 frames from power-on to the end of the first battle, both builds at once, hidden, unpaced.

| | Native | Reference |
|---|---|---|
| Main CPU work compiled | 94.66% | 0.015% |
| Crashes | none | none |

- 42 checkpoints, 500 frames apart: live work memory, video memory, save memory, palettes, sprites and picture are the
  same. 38 dead stack bytes differed.
- The compare tool caught each of four planted one-byte changes.
- 1,037 routines listed, 907 of 1,135 variants compiled, 228 refused. Most refusals trace to a few shared helpers.
- The in-game save reaches the disk only on a clean exit (proven by stopping a run). Reported to the toolkit; the port
  must write it when the game saves.

Not tested: anything after the first battle, sound by ear, loading a save, long sessions, a real window, speed.

Repeat it: `python tools/compare_builds.py tests/inputs/first-battle.txt --frames 21500`

## Steps

1. **Project in the repository.** Move the scaffold (no generated code) to the root, pin the toolkit, write saves when
   the game saves, switch off cheats and mods.
2. **Fix the refused routines at their cause,** starting with the helpers that hold back the most.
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
