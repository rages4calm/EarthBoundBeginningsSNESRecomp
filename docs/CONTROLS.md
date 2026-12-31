# Controls and hotkeys

These are the defaults. A controller works as soon as it is plugged in; no setup is needed.

## Hotkeys

| Keys | What it does |
|---|---|
| **Esc** | Opens the settings, on top of the paused game |
| **Tab** | Fast-forward while held |
| **F8** | Opens rewind, once it is switched on in the settings |
| **F7** | Opens the save-state menu, with a picture of each state |
| **Shift+F1, F2, F3, F4** | Saves a state to slot 1, 2, 3 or 4 |
| **F1, F2, F3, F4** | Loads the state in slot 1, 2, 3 or 4 |
| **P** | Pauses, with the picture dimmed. Press again to carry on |
| **Shift+P** | Pauses without dimming |
| **Ctrl+R** | Resets the game, like the console's Reset button. Unsaved progress is lost |
| **Alt+Enter** | Fullscreen on or off |
| **Ctrl+Up, Ctrl+Down** | Bigger or smaller window. Ctrl with the mouse wheel does the same |
| **Keypad +, Keypad -** | Volume up or down |
| **Print Screen** | Saves a picture to the `screenshots` folder |

On a controller, **Select + R** opens the save-state menu, **Select + L** the settings, and **Select + right stick** rewind.

### In the save-state menu

There are 12 slots and a quick slot.

| | Keyboard | Controller (SNES names) |
|---|---|---|
| Choose a slot | Up, Down | Up, Down |
| Jump to a slot | 1 to 9, 0, - and = for slots 1 to 12, Q for the quick slot | |
| Load | X | A |
| Save | S | X |
| Close | Esc or Backspace | B, or Select + R again |

Loading a state, or saving over one, asks first: press the same button again, or **Close** to leave it. F1 to F4 and Shift + F1 to F4 act
at once.

A save state is separate from the game's own save. Saving in the game is written to disk at once.

## Playing

| SNES button | Keyboard | Xbox controller | PlayStation controller |
|---|---|---|---|
| D-pad | Arrow keys | D-pad | D-pad |
| A | X | B | Circle |
| B | Z | A | Cross |
| X | S | Y | Triangle |
| Y | A | X | Square |
| L, R | C, V | LB, RB | L1, R1 |
| Start | Enter | Menu | Options |
| Select | Right Shift | View | Create or Share |

Buttons go by where they are, as on a SNES pad: A is the right one, B the bottom one.

## Changing them

In the game or in the launcher; both change the same settings. A change is saved at once and counts for both editions.

**In the game:** press **Esc** (Select + L on a controller) and choose **Controls**. Pick a row and the Key or Gamepad column,
press **Enter** or **A**, then the new key or button. **Delete** or **X** takes it away. Fast-forward, rewind, the settings, save
states, pause, fullscreen and the screenshot can also be on Shift, Ctrl or Alt with a key, or on two buttons held together.
**Everything back to default** is at the end of the list.

**In the launcher**, with the game closed:

- **Keyboard**: the keys for the SNES buttons
- **Hotkeys**: the keys in the first table
- **Controller**: the controller's buttons, and extra ones for fast-forward, rewind, the settings, save states, pause,
  fullscreen and the screenshot. Click **Remap** first
- **Input**: other button pairs for the settings and rewind. Select + R always opens the save-state menu

Click a key and press the new one. **Delete** leaves it without a key. If two things use the same key, the launcher says so.
**Back to the default keys** undoes everything on that page.

You can also edit the files beside the game with any text editor: `keybinds.ini` has the keyboard keys for the SNES buttons,
`config.ini` the hotkeys under `[KeyMap]` and the controller buttons under `[GamepadMap]`. `None` leaves something without a
key. The files appear after the first start.

## What the port adds, and what it starts with

Widescreen, rewind and the screen shader are **off** until you switch them on, in the launcher or with Esc in the game.
Fast-forward only runs while its key is held. **Smooth walking** and **No slowdown** start on: they take out the original's stutter
while you walk, and can be switched off in the same places. With all of that off, the game plays exactly like the ROM.
There are no cheats and no mods.
