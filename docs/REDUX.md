# The Redux edition

ShadowOne333's Redux of EBBR is built from the same source as EBBR 1.2, as a second program:
`EarthBoundBeginningsReduxSNESRecomp`. You bring the patched ROM; the hashes are in [AGENTS.md](../AGENTS.md).

    tools/build.sh --edition redux --reference     once: the interpreter build to compare with
    tools/build.sh --edition redux                 into work/build-redux
    python -B tools/compare_builds.py tests/inputs/first-battle.txt --frames 21500 --edition redux
    python -B tests/battle_sweep.py --spread 10 --edition redux
    python -B tests/check_editions.py              both programs in one folder

`EBBR_EDITION=redux` does the same as `--edition redux`. Without either, every tool works on EBBR 1.2 as before.

## What differs from EBBR 1.2 technically

| | EBBR 1.2 | Redux |
|---|---|---|
| ROM | 4 MB, HiROM | 6 MB, ExHiROM (map mode $35) |
| Banks $C0-$FF | the whole ROM | the first 4 MB |
| Banks $40-$5F, and $00-$3F from $8000 | the same 4 MB again | the last 2 MB |
| Code the patch added | mostly $F3-$F5 and $F7-$F9 | mostly $F6-$F9 |
| Battery save | $30:6000, 8 KB | the same |
| Analysis input | `recomp/` | `recomp-redux/` |
| Generated C, never committed | `src/gen/` | `src/gen-redux/` |

- The start and interrupt addresses are read from the last 2 MB. That code jumps to bank $C0 at once.
- The unpacker at `$C4:1A9E` is rewritten: it puts a block move into the registers of DMA channel 7 and runs it there.
- The battle action table, the actor-script command tables and the memory the test tools read are in the same places.
  This was checked in the ROM, not assumed.

## Side by side

Both programs can be in one folder. Redux keeps its battery save and save states in `saves-redux/` and remembers its ROM in
`rom-redux.cfg`. EBBR keeps `saves/` and `rom.cfg`. `config.ini` is shared.

## The Redux of 2026-12-29

The port moved to it that day. 2,627 routine versions are compiled and 40 refused. Power-on to the end of the first battle and ten
fights are the same as the reference, by the same measure as below. Two places in 16:9, save states, rewind and the battery save
were checked too. The numbers below are from the Redux before it.

## Measured 2026-12-23

Toolkit `7bb7c8bb`, widescreen off, 21,500 frames from power-on to the end of the first battle, hidden and unpaced. The same
buttons fit both editions.

| | EBBR 1.2 | Redux |
|---|---|---|
| Main CPU work compiled | 97.58% | 96.85% |
| Routine versions compiled | 2,439 | 2,620 |
| Routine versions refused | 41 | 36 |

- **Power-on to the end of the first battle:** 42 checkpoints 500 frames apart, three frames at each. Live work memory,
  video memory, save memory, palettes, sprites and picture are the same as the reference.
- **Ten fights** with different sets of enemies, three frames in a row from each: the same as the reference in all ten. 95.3% to 96.7% compiled.
- The game checks the declared register widths while it runs. It found none wrong.
- **Both programs in one folder:** each kept its own battery save and save state, and found its own ROM again without being told.

The reference is the toolkit's interpreter-only build (`build_rom.sh --interpreted`), as for EBBR. The normal program cannot be
its own reference: the switch that turns compiled code off only exists in the interpreter-only build. Both run on the same
toolkit, so this shows that the compiled code is right, not that the toolkit's picture of the console is.

## What still runs interpreted

3.15% of the main CPU's work in the run above. Nearly all of it is code that is also compiled, but that the toolkit gives to
the interpreter while the game runs:

| Part of the 3.15% | |
|---|---|
| The picture interrupt at `$C0:8170`. It runs interpreted from its first instruction, as in EBBR; the reason was not looked into | 39% |
| Sprite drawing behind the jump at `$80:A0F6`. It is `JMP ($11E2,X)`: each object keeps the address of its drawing routine in work memory, so there is no fixed table to compile from | 19% |
| The rewritten unpacker. Its block move runs from hardware registers, so there is nothing to compile | 10% |
| The routine at `$F8:D9A0`. It uses `PEI`, which the toolkit does not time itself either | 8% |
| The jump back to a saved point at `$C4:0085`, as in EBBR | 3% |
| Many small pieces | 21% |

Of the 36 refused versions most are data that looked like code. The rest are the outer loop, the jump back to a saved point,
and routines that never return or do not leave the stack as they found it.

`tools/entries.py` lists routines that are only reached through pointers in memory. New ones turn up as more of the game is
played: record a run with `tests/battle_sweep.py --capture`, give the files to `tools/entries.py ... --write`, and build again.

## Not tested

- Anything after the first battle except those ten fights.
- Loading a battery save, long sessions, sound by ear, a real controller, a real window.
- Comparison with another emulator or a console.
- The ExHiROM support the toolkit calls experimental, beyond what these runs use.
- Screen shaders in this edition. Widescreen was checked in 24 places ([WIDESCREEN.md](WIDESCREEN.md)); save states and rewind with `tests/check_port.py --edition redux`.
- An optimised or profile-trained release build of Redux, macOS and Linux.

## The black bars

Redux draws black bars above and below some scenes. In two of them it closes the bars twice, so they show for a moment at the
end. The owner asked for a fix, so this port has one, on from the start: **Fix black bars** in the game's settings, `FixBars`
under `[Redux]` in `config.ini`.

| Scene | On the ROM | With the fix |
|---|---|---|
| Pet shop: turn down the price, then take the bird for nothing with full bags | they flash at the end | they close once |
| Pilot: a flight for two or more people, with room for some of the ticket stubs but not all | they flash at the end | they close once |

Texts, choices, prices and items stay the same. The code is `src/redux_bars.c`: it changes four jumps in the copy of the ROM in
memory, never the file. It comes out when Redux closes the bars once itself.

The Redux before this one went wrong in eight other scenes, which ports 0.3.3 and older put right. Redux does all eight itself now.

    python -B tests/check_redux_bars.py            plays these with and without the fix, and the scenes beside them

## When Redux changes

Each new Redux has nearly all of its texts and added code at other addresses. The compiled C, the list of routines
(`recomp-redux/`), the profile and the addresses in `src/redux_bars.c` belong to one version, so the port plays exactly one.

- The launcher knows the older versions (`Edition.Older`) and tells the player to patch again.
- In-game saves carry over. Save states do not: they remember addresses in the ROM. The version is in the state's name tag
  (`src/game_rtl.c`), so the game refuses a state made with another one instead of going wrong.
