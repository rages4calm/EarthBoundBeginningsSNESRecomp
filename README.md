# EarthBound Beginnings remake (EBBR): unofficial native PC port

A native PC port of the EarthBound Beginnings remake (EBBR), the fan-made ROM hack that remakes Mother 1 inside EarthBound's
engine. The game's own code is recompiled to run on your PC, with no emulator needed.

> [!IMPORTANT]
> **Widescreen is 100% optional, and it is off until you turn it on.** You never need it. Out of the box you get the original 4:3
> picture. Rewind and the screen shaders are off too. The one thing that starts on is the fix for the original's stutter while you walk,
> and you can switch that off as well.

## Screenshots

The same moment in every shape. The middle is always the original picture; widescreen only shows more of the map around it.

<p align="center">
  <img src="docs/images/reindeer-4x3.png" alt="A street in Reindeer in the original 4:3 picture" width="42%">
  <img src="docs/images/reindeer-16x9.png" alt="The same street in 16:9, with more of the town at both sides" width="56%"><br>
  <b>Left: original 4:3, the default. Right: 16:9, optional.</b>
</p>
<p align="center">
  <img src="docs/images/reindeer-21x9.png" alt="The same street in 21:9" width="98%"><br>
  <b>21:9, optional</b>
</p>
<p align="center">
  <img src="docs/images/reindeer-32x9.png" alt="The same street in 32:9, with the hospital in view" width="98%"><br>
  <b>32:9, optional</b>
</p>

<details>
<summary><b>More screenshots:</b> home, a battle and Snowman</summary>
<p align="center">
  <img src="docs/images/home-4x3.png" alt="Outside the hero's home in 4:3" width="42%">
  <img src="docs/images/home-16x9.png" alt="Outside the hero's home in 16:9" width="56%"><br>
  <b>Home: 4:3 and 16:9</b>
</p>
<p align="center">
  <img src="docs/images/battle-4x3.png" alt="The first battle in 4:3" width="42%">
  <img src="docs/images/battle-16x9.png" alt="The first battle in 16:9, the background continues at both sides" width="56%"><br>
  <b>The first battle: 4:3 and 16:9</b>
</p>
<p align="center">
  <img src="docs/images/snowman-32x9.png" alt="Snowman in 32:9" width="98%"><br>
  <b>Snowman in 32:9</b>
</p>
</details>

All pictures show EBBR 1.2 running in this port. To switch widescreen on or off, use the **Display** page in the launcher, or press Esc in
the game.

## Two editions, chosen in the launcher

| Edition | Made by | Program |
|---|---|---|
| **EarthBound Beginnings (EBBR) 1.2** | the EBBR team | `EarthBoundBeginningsSNESRecomp.exe` |
| **EarthBound Beginnings Redux** | ShadowOne333, building on EBBR 1.2 | `EarthBoundBeginningsReduxSNESRecomp.exe` |

Each needs its own patched ROM and keeps its own saves. The port plays ShadowOne333's Redux of 29 December 2026. With an older one, apply his newest patch to
your EarthBound (USA) ROM again; your in-game saves stay.

## Whose work this is

- **The game is the EBBR team's work.** All credit goes to them: [their site](https://ebbr.neocities.org),
  [their credits](https://ebbr.neocities.org/credits). The Redux version is by **ShadowOne333**.
- **This port is unofficial.** The EBBR team did not make, approve or endorse it, and is not responsible for it.
- **It is made with AI assistance and static recompilation.**
- **Report problems to this port, never to the EBBR team.** Check a bug against the original game in an
  emulator before calling it theirs.
- **You need your own EarthBound (USA) ROM and the patch for the edition you want.** Neither is included, and neither are any
  graphics, text, music or maps. The game programs in the download are compiled from the code of both.

## What the port adds

| | Starts |
|---|---|
| **Widescreen:** 16:9, 21:9, 32:9 or as wide as your window. The sides show the real map, people and enemies. Nothing is stretched. [How it works](docs/WIDESCREEN.md) | off |
| **Rewind:** step back through the last seconds | off |
| **Screen shaders:** an old TV, an LCD, or sharper and smoother pixels | off |
| **Smooth walking:** takes out the uneven scroll and the slowdown the original has while you walk. Two switches. [What they do](docs/PERFORMANCE.md) | **on** |
| **Fix black bars,** Redux only: in two scenes Redux flashes its black bars at the end. [Which ones](docs/REDUX.md#the-black-bars) | **on** |
| **Fast-forward** | only while you hold Tab |
| Save states, controllers, changeable keys, fullscreen, a settings menu in the game (Esc) | ready |

**With all of these off, the game plays exactly like the ROM.** Story, text and balance are never changed. There are no cheats
and no mods.

## How far it has been checked

This is a young port, so be ready for problems and tell me about them.

- Both editions were compared with the original code running interpreted, from power-on to the end of the first battle:
  the same memory and the same picture at every checkpoint. So were fights with 153 of the 174 sets of enemies in EBBR 1.2 and ten in Redux.
- 97.6% of the main processor's work runs as compiled code in EBBR 1.2 and 96.9% in Redux. The rest runs interpreted.
- **The rest of the story has not been checked yet.** Widescreen was checked in places all over the map, not in every scene.

## How to play (Windows, 64-bit)

Download the newest version from the [Releases page](https://github.com/rages4calm/EarthBoundBeginningsSNESRecomp/releases/latest).

1. Install Microsoft's [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) if you don't have it.
2. Apply the patch of the edition you want to your own EarthBound (USA) ROM: EBBR 1.2's, which
   [EBBR's site](https://ebbr.neocities.org) explains, or ShadowOne333's Redux, from
   [his Discord server](https://discord.gg/paPZES4cxC).
3. Unpack the whole download into a folder of its own and open **EarthBound Beginnings Launcher**.
4. Pick the edition at the top right, choose your patched game file on the Game page, then press Play. The launcher says so
   if a file belongs to the other edition. Your file is only read, never changed or copied.

Saves are in the `saves` folder beside the game, and Redux's in `saves-redux`. To update, press
**Check for updates** in the launcher: the new version goes in its own folder beside the old one, and your saves, settings and
screenshots come along. Version 0.2.0 and older don't have that button. From those, unpack the new download over the old folder.

## Hotkeys

| Keys | What it does |
|---|---|
| Esc, or Select + L on a controller | Settings |
| Tab, held | Fast-forward |
| F8, or Select + right stick | Rewind, once it is switched on |
| Shift+F1 to F4 | Save a state to slot 1 to 4 |
| F1 to F4 | Load the state in slot 1 to 4 |
| F7, or Select + R on a controller | Save-state menu, with all 12 slots |
| P | Pause |
| Ctrl+R | Reset the game |
| Alt+Enter | Fullscreen |
| Ctrl+Up, Ctrl+Down | Window size |
| Keypad +, Keypad - | Volume |

Controllers work when plugged in. The keyboard keys and how to change anything: [Controls and hotkeys](docs/CONTROLS.md).

## Contact

Port author, on Discord: **`chrono.trigger`**. Report problems with the port here or there, never to the EBBR team.

The icon is the port author's own, from [EarthBound Companion](https://github.com/rages4calm/earthbound-companion), made with
AI image generation. It is not the EBBR team's logo.

Not affiliated with Nintendo, Shigesato Itoi or HOBONICHI.
