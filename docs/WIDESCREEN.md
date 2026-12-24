# Widescreen

**100% optional, and off until the player turns it on.** The original 4:3 picture is the default. It works the same in EBBR 1.2 and in Redux: `src/widescreen.c` reads tables and hooks
places that have the same bytes at the same address in both ROMs.

| Shape | Picture |
|---|---|
| Fit | as wide as the window, up to 32:9 |
| 16:9 | 342 x 224 game pixels, 43 more on each side |
| 21:9 | 448 x 224, 96 more on each side |
| 32:9 | 682 x 224, 213 more on each side |

Nothing is stretched, zoomed or redrawn. The middle 256 columns are the original picture.

## What the sides show

- **Outside and in rooms:** the game's own map, read the way the game reads it. On each drawn frame every tile on
  screen is compared with video memory first. If more than a few differ, the picture stays 256 wide.
- **Other rooms:** many rooms lie side by side on one map. Only what is connected to the room you are in is shown, and
  nobody from the room next door.
- **People and enemies:** the game makes them just outside its 256-pixel screen, and removes them 64 pixels past it.
  With widescreen on, both edges move out by the width of the sides. The console's own limits stay: 23 objects besides the
  party, 128 sprites. What only a side shows never takes the last places.
- **Battles and the file screen:** the background is a repeating picture and goes on repeating. Text, enemies and
  psychic effects are 256-pixel art and stay in the middle. An attack that fills the screen, such as the strongest PK Fire,
  therefore has straight edges there.
- **Title, menus that fill the screen, the town map:** 256 wide, as in the original.

## It changes the game a little

People and enemies exist a little earlier and further away, so an enemy can notice you from further off and chance falls
differently than on the console. That is true of every widescreen version of a game like this, and it is why it is off by default.
With widescreen off, none of this code runs, and memory and picture are the original's
(`tools/compare_builds.py`).

## Checks

    python -B tests/check_widescreen.py                                     the recorded opening, up to and in the first battle
    python -B tests/check_widescreen.py --at 2688,2368 --by 3,1             start somewhere and glide
    python -B tests/check_widescreen.py --spread 48 --by 3,2                all over the world
    python -B tests/check_widescreen.py --mash --fight 78 --psi 14,18,22    psychic attacks

`--shape 32:9` and `--edition redux` work with all of them. Each reports whether the middle is the original picture, and
whether the tiles shown at the sides are the ones the game itself put there when they scrolled in.

## Measured 2026-12-23

| | Places | Wrong tiles at the sides | Middle 256 columns |
|---|---|---|---|
| EBBR 1.2, 16:9, gliding | 48 all over the world | 0 | the original in every line |
| Redux, 16:9, gliding | 24 all over the world | 0 | the original in every line |
| Redux, 21:9 | 3 | 0 | the original in every line |
| EBBR 1.2, 32:9 | 2 towns | 0 | the original in every line |
| EBBR 1.2, the opening and first battle, nine psychic attacks, a defeat | | 0 | the original in every line |

Processor time per frame, opening and first battle, test build: 1.17 ms at 256 columns, 1.35 ms at 16:9 and 1.56 ms at 32:9. A
frame has 16.6 ms.

**Not checked:** long normal play, every cutscene, enemies that walk in from the far sides in every place, and psychic attacks in Redux.
