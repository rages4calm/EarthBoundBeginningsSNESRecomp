# Speed and smoothness

Only what runs around the game is tuned: how the program is compiled, and when a finished picture is shown. The game's own
speed, slowdown, loading and transitions are the original's and stay that way.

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
