> [!CAUTION]
> # NO GAME FILES. NO ROMS. NO ROM HACKS. NO ASSETS FROM ANY COMPANY.
> **Nothing that belongs to Nintendo, Shigesato Itoi/HOBONICHI, HAL Laboratory, the EBBR team or ShadowOne333 is given out here.
> Not in this repository, and not in the downloads.**
>
> | Not here, and never will be | |
> |---|---|
> | ❌ **ROMs** | No EarthBound, no MOTHER, no EarthBound Beginnings, patched or not, whole or in part |
> | ❌ **ROM hacks and patches** | Not the EarthBound Beginnings Remake (EBBR), not ShadowOne333's Mother Remake Redux, no `.bps` or `.ips` file |
> | ❌ **Graphics** | No sprites, tiles, backgrounds, maps, fonts, logos or box art taken from any game |
> | ❌ **Music and sound** | No songs, samples or sound effects |
> | ❌ **Text and story** | No script, dialogue or translation |
> | ❌ **Code made from a ROM** | It is made on the author's own PC and kept out of this repository |
> | ❌ **Links to ROMs** | Please don't ask for one. Nobody here will send you a ROM |
>
> **You bring everything yourself:** your own EarthBound (USA) ROM, and the patch from the people who made it. The port reads the graphics, music,
> text and maps from **your** file while you play. **Without your file it does nothing.**
>
> **What is here:** the port's own source code, its launcher, its icon, open-source libraries and screen shaders, lists of addresses and checksums, and notes.
>
> **To be completely open about two things:** the pictures on this page are screenshots of the port running, so they show the game. And the game programs in the
> download are compiled from the game's program code, translated to run on a PC. They hold none of its graphics, music, text or maps.

> [!WARNING]
> # NO LONGER SUPPORTED OR UPDATED
> **0.3.9 is the last version from me.** I am no longer supporting or updating this port, and this repository is archived. The downloads stay up.
>
> **It is open source. Anyone may pick it up and continue the work:** fork it and go on, under the terms in [LICENSE](LICENSE) and [THIRD-PARTY.md](THIRD-PARTY.md).
>
> **Why:** the "1.2" patch on EBBR's site was changed around New Year 2027, and files made with it stopped working in this port. 0.3.9 plays them again, but I expect
> the EBBR developers to just keep updating their patcher to break it, and I don't want to keep chasing that. If a file from a later patch is refused, that is why.

# EarthBound Beginnings remake (EBBR): unofficial native PC port

**EarthBound Beginnings Remake (EBBR)** is a fan-made remake of Mother 1 inside EarthBound's engine. A team of fans built it over
**about nineteen years**, and it is finished, free and wonderful. **All credit for the game goes to them.**

This is an unofficial way to play their game on a PC without an emulator. It also plays **ShadowOne333's Redux** of it.

> [!TIP]
> ### Play the original first
> The EBBR team's own release is the real thing, and we recommend it. It runs in SNES emulators and on a real Super NES with a flashcart.
> **Get it from the people who made it: [ebbr.neocities.org](https://ebbr.neocities.org)** ([download page](https://ebbr.neocities.org/downloads)).
> You don't need this port to enjoy their game.

> [!IMPORTANT]
> ### Everything this port adds is 100% optional
> **You never have to turn anything on, and you never have to use any of it.** Widescreen, rewind and the screen shaders are off until you
> switch them on. Fast-forward and save states do nothing unless you press their keys.
>
> The only extras that start on are two fixes for the original's stutter while you walk. **Each has its own switch, so you can turn those off
> too.** With everything off, each game plays exactly like its ROM. Its story, text and balance are never changed.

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

## The people who made this game

EBBR's own [FAQ](https://ebbr.neocities.org/FAQ) says it has been in the works, in one form or another, for about nineteen years. In short:

| When | What happened |
|---|---|
| **2007** | **Tomato** (Clyde Mandelin) works on an early version, until his project gets corrupted and much of the map work is lost. |
| **2010 to 2020** | **H.S** starts again and works on it for almost ten years, then disappears from the community. His project files were never shared, and the remake seems lost. |
| **2021** | Fans gather and archive every map, sprite and song they can still find. **Gabbi** begins a new version, using a few of H.S's maps as a starting point and making the rest from scratch with the **PK Hack community**. |
| **June 2026** | **The remake is released.** That same week H.S comes back, after six years of silence, to [congratulate the team](https://ebbr.neocities.org/newsroom). Version 1.1 follows, and on 2 July 2026 version 1.2, the one this port plays. |

Everything you see and hear in the game is that work: the maps, the sprites, the battles, the script and a full soundtrack arranged
for the Super NES, with new songs of their own.

**The team, as [their credits page](https://ebbr.neocities.org/credits) lists it:**

- **Project directors:** Gabbi, and before her H.S and Tomato
- **Graphics:** Tricimir, CoolMike, BigSharkZ, Gabbi, Akogiri, dart_nova, AvatarNeo, Zeta_Null, ShadowOne333, djont, chalkmuncher, stickychannel92, H.S
- **Maps:** Tricimir, Gabbi, CoolMike, dweise1998, food_eater, ShadowOne333, H.S
- **Programmers:** Gabbi, SupremeKirb, Tricimir, Catador, Vittorio, cooprocks123e, JTolmar, PhoenixBound, ShadowOne333, livvy94, D-Man, thekirby1, Herringway, H.S
- **Music & sound:** livvy94, Pinci, MaryStrawberry, SupremeKirb, Gabbi, ShadowOne333, BlueStone, Snyderman
- **Translation:** livvy94, Gabbi, Khaj and SupremeKirb, based on the work of Phil Sandhop, Marcus Lindblom and Clyde "Tomato" Mandelin
- **Box art & logo:** BigSharkZ, MP64
- **Player's guide:** The_Void, Khaj, GentleGhost, sooty, Tricimir, Ne0n, SupremeKirb, kenisu3000

Their special thanks, who arranged each song, and everything else: **[full credits](docs/CREDITS.md)**. The launcher has them on its
Credits page too.

**See and hear their work where they put it:**
[website](https://ebbr.neocities.org) ·
[download](https://ebbr.neocities.org/downloads) ·
[soundtrack](https://ebbr.neocities.org/soundtrack) ([free on Bandcamp](https://livvy94.bandcamp.com/album/the-earthbound-beginnings-remake-hack-sound-selection)) ·
["Once in a Lifetime", their release trailer and credits](https://www.youtube.com/watch?v=_aYMQ-Mx3xo) ·
[their "commercial" trailer](https://www.youtube.com/watch?v=0MjgPUsnTaU)

And before all of them: **MOTHER** itself, by **Shigesato Itoi**, with music by **Keiichi Suzuki** and **Hirokazu Tanaka**.

## ShadowOne333's Redux

**EarthBound Beginnings Redux** is **ShadowOne333's** own version of the remake, building on EBBR 1.2. ShadowOne333 is part of the
remake's story as well: the team credits him for graphics, maps, programming and sound.

This port plays Redux as natively as EBBR 1.2. Get his patch from **[his Discord server](https://discord.gg/paPZES4cxC)**.

> [!NOTE]
> The port plays the Redux of **29 December 2026** (the second one of that day). If your game file was made with an older one, apply his
> newest patch to your EarthBound (USA) ROM again; your in-game saves stay.

## Two editions, chosen in the launcher

| Edition | Made by | Program |
|---|---|---|
| **EarthBound Beginnings (EBBR) 1.2** | the EBBR team | `EarthBoundBeginningsSNESRecomp.exe` |
| **EarthBound Beginnings Redux** | ShadowOne333, building on EBBR 1.2 | `EarthBoundBeginningsReduxSNESRecomp.exe` |

Each needs its own patched ROM and keeps its own saves.

## What the port adds, all of it optional

| | How it starts |
|---|---|
| **Widescreen:** 16:9, 21:9, 32:9 or as wide as your window. The sides show the real map, people and enemies. Nothing is stretched. [How it works](docs/WIDESCREEN.md) | off |
| **Rewind:** step back through the last seconds | off |
| **Screen shaders:** an old TV, an LCD, or sharper and smoother pixels | off |
| **Fast-forward** | only while you hold Tab |
| **Save states,** 12 slots | only when you press their keys |
| **Smooth walking** and **No slowdown:** they take out the uneven scroll and the hitches the original has while you walk. [What they do](docs/PERFORMANCE.md) | **on**, one switch each to turn them off |
| Controllers, changeable keys, fullscreen, a settings menu in the game (Esc) | there if you want them |

There are no cheats and no mods.

## About this port

- **It is unofficial.** The EBBR team did not make, approve or endorse it, and is not responsible for it. Being named here does not mean that
  anyone supports it. The same goes for ShadowOne333.
- **It is made with AI assistance and static recompilation:** the game's own code is translated so that it runs directly on your PC.
- **Report problems to this port, never to the EBBR team or ShadowOne333.** Check a bug against the original game in an emulator
  before calling it theirs.
- **You need your own EarthBound (USA) ROM and the patch for the edition you want.** Neither is included, and neither are any
  graphics, text, music or maps. [The full list is at the top](#no-game-files-no-roms-no-rom-hacks-no-assets-from-any-company).
  The game programs in the download are compiled from the code of both.

## How far it has been checked

This is a young port, so be ready for problems.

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
   if a file belongs to the other edition. Your file is only read, never changed.

**Both EBBR 1.2 patches work.** The patch on EBBR's site was replaced around New Year 2027. It is still called 1.2, and it puts the same
game's data in another order. The port is built for the order of July 2026, so when you press Play the launcher makes its own copy in that
order, on your PC, from your file, and checks that it is right to the last bit. One number in the settings of a battle animation is
different in the newer patch; the port uses July's. This needs the launcher: the game program started by itself takes the July file only.

Saves are in the `saves` folder beside the game, and those of Mother Remake Redux in `saves-redux`. To update, press
**Check for updates** in the launcher: the new version goes in its own folder beside the old one, and your saves, settings and
screenshots come along. Version 0.2.0 and older don't have that button. From those, unpack the new download over the old folder.

## Linux, Steam Deck and Android

> [!NOTE]
> **These two are new, and nobody has played them on a real Linux PC, Steam Deck, phone or tablet yet.** They were made and checked on a
> Windows PC. Keep a copy of your saves.

Both have the launcher and both editions, and need the same patched game file as Windows. Both are on the
[Releases page](https://github.com/rages4calm/EarthBoundBeginningsSNESRecomp/releases/latest).

- **Linux and Steam Deck** (64-bit PC): an AppImage or a zip. Nothing has to be installed first. [How to play, and where your saves are](docs/LINUX.md)
- **Android** 8 or newer (64-bit ARM): an APK with touch controls. It asks for no permission, not even the internet. Uninstalling it deletes
  your saves, so copy them out first. [How to play, and how to keep your saves](docs/ANDROID.md)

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

Port author, on Discord: **`chrono.trigger`**. Never report problems with the port to the EBBR team.

The icon is the port author's own, from [EarthBound Companion](https://github.com/rages4calm/earthbound-companion), made with
AI image generation. It is not the EBBR team's logo.

EarthBound/MOTHER games and scenario are copyright Shigesato Itoi/HOBONICHI and Nintendo. EarthBound/MOTHER music is copyright HAL Laboratory, Inc.
and Nintendo. This project is not affiliated with any of them.
