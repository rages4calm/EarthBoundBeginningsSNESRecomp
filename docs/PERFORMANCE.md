# Speed and smoothness

How the program is compiled, and when a finished picture is shown, never change the game. Its loading, transitions, and the
slowdown in battles and scenes are the original's and stay that way. Walking has two settings of its own:

## Walking

EarthBound has two stutters that EBBR and Redux inherited. The owner asked for both to be fixed, so both fixes start on.
Switch them off in the settings menu (Esc) or on the launcher's Display page, and the picture and the timing are the console's again.

| Setting | The original | With it on |
|---|---|---|
| **Smooth walking** | He walks 1.375 pixels a frame (0.972 each way on a diagonal), but the console scrolls whole pixels: 1, 1, 2, 1, 2 ... | The map is drawn at his exact place, to a quarter of a pixel: 1.25, 1.5, 1.25 ... |
| **No slowdown** | In a busy place the console misses frames, and the map stands still: 56 of 326 frames in one town | None in that town. Only while he walks |

- **Smooth walking changes only the picture.** After 4,000 frames of random walking in three places the game's memory was the
  same with it on and off. The party stays where the game draws it. No pictures are made up in between. EarthBound Companion does the same.
- **It does nothing while a screen shader is chosen.** The toolkit draws shaders from the console's own picture.
- **No slowdown changes the game's timing a little,** as the console's late frames did, so chance can fall differently.
- It costs 1 ms a frame in 4:3 and 2.5 ms at 32:9 on the PC below. A frame has 16.6 ms.

- **Edges are softened by about one screen pixel** while smooth walking is on and no shader is chosen. A window is rarely a
  multiple of the game's picture, and pixels that are 4 wide in one place and 5 in the next shimmer when the map moves over
  them. This way an edge is within about 0.1 of a screen pixel of its place instead of up to 1. Off keeps every pixel hard.
- **Things in front of the party cover it as in the original.** What covers is decided tile by tile, so between two tiles a
  row of the party's shadow could show as a thin line. `tests/check_behind.py` walks behind things and looks for such lines.

`tests/check_smooth.py` walks in all eight directions and measures the pictures that go to the screen. The code is `src/smooth.c`.

## Measurements

Measured 2026-12-23 on one PC (Core Ultra 7 265F, RTX 5070), 0.1.1 against 0.1.0:

| | 0.1.0 | 0.1.1 |
|---|---|---|
| Processor time per frame, opening and first battle | 1.13 ms | 0.86 ms |
| Work per frame, four fights the profile was not trained on | 0.96 to 0.99 ms | 0.78 to 0.80 ms |
| Slowest frame in those fights | 2.1 to 2.3 ms | 1.8 ms |

A frame has 16.6 ms, so both versions have plenty of room on this PC. The gain is for slower PCs.

## What changed

- **Profile-guided compiling.** `tools/build.sh --train` plays an instrumented build through known parts of the game;
  `--release` then compiles for the code that was busy. It is the same program, laid out better.
- **60 Hz screens:** each frame is held for exactly one refresh (`FramePacing = lock`). The toolkit measured this with another
  game at 60 Hz: unevenness 0.187 ms down to 0.033 ms. It has not been measured with this port.
- **HD Mode 7 is off.** The toolkit has it on by default, and 0.1.0 did not switch it off. It redraws Mode 7 scenes sharper than
  the console did, so it does not belong in an exact replica. `tests/check_picture.py` keeps it off.

## Tried and not used

- The sharper timer (`FramePacing = vrr`) on a 75 Hz screen: 0.167 ms of unevenness against 0.168 ms. No difference.
- Direct3D 11 instead of OpenGL: it can tear on screens without variable refresh.
- Holding back each frame to shorten input delay (`AutoFrameDelay`): only simulated so far. It needs a real 60 Hz screen and a person.

On 75, 144 and 165 Hz screens without FreeSync or G-Sync, some frames stay up longer than others, because 60 does not divide
into those rates. Setting the screen to 60 or 120 Hz avoids it.

## Measure it

    python -B tools/measure.py work/build-release/EarthBoundBeginningsSNESRecomp.exe [OTHER.exe] [--unpaced]
