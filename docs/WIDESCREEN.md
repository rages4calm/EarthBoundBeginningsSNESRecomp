# Widescreen

**100% optional, and off until the player turns it on.** The original 4:3 picture is the default. It works the same in EBBR 1.2 and in Redux: `src/widescreen.c` reads tables and hooks
places that have the same bytes at the same address in both ROMs.

| Shape | Picture |
|---|---|
| Fit | as wide as the window, up to 32:9 |
| 16:9 | 342 x 224 game pixels, 43 more on each side |
| 21:9 | 448 x 224, 96 more on each side |
| 32:9 | 682 x 224, 213 more on each side |

With whole-number scaling the picture is smaller than most windows. "Fit" then shows more at the sides instead of leaving them black:
410 pixels instead of 342 in a 1920 x 1080 window. The fixed shapes keep their width.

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
    python -B tests/check_widescreen.py --house                             the rooms upstairs in the first house
    python -B tests/check_widescreen.py --rooms 12 --skip 0 --tour --twin   rooms behind the doors of the game
    python -B tests/check_widescreen.py --spread 12 --skip 0 --tour --twin  the same, all over the world
    python -B tests/check_widescreen.py --mash --fight 78 --psi 14,18,22    psychic attacks

`--shape 32:9` and `--edition redux` work with all of them. Each reports whether the middle is the original picture, and
whether the tiles shown at the sides are the ones the game itself put there when they scrolled in.

`--tour` moves the camera to all four sides and holds what a side showed against the original picture once it has got there: is a
side black although the room goes on, or does it show something that is not connected to the room? `--twin` plays the same
moments in 4:3 and compares who is there and how each sprite is drawn, with its priority. The first was tried on two builds that were broken on purpose, and caught both.

## Measured 2026-12-24

EBBR 1.2, 16:9, looking to all four sides: 72 rooms behind doors and 24 places all over the world. No side cut off, nothing from another
room, no wrong tile, nobody missing, and the middle is the original in every line. The three places in the first house: the same at 16:9
and 32:9. Redux, 16:9: the first house and 8 rooms, the same result.

Fixed that day: a narrow strip of the next room could show at the far side of a room, such as the hallway beside the hero's room.

The doll in the first house can lose its head in front of the bench. The map says there that the upper half of whoever stands on that spot is
hidden. Put there with that mark, the doll is drawn without its head by the original in the reference emulator too, exactly as in
the port in 4:3 and in widescreen, so it stays.

If a script moves the camera through walls, the game can stop for half a second, with or without widescreen. The sides can be black that long.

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
