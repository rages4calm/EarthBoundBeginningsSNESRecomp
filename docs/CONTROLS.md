# Controls and hotkeys

These are the defaults. A controller works as soon as it is plugged in; no setup is needed.

## Hotkeys

| Keys | What it does |
|---|---|
| **F7** | Opens the save-state menu, with a picture of each state |
| **Shift+F1, F2, F3, F4** | Saves a state to slot 1, 2, 3 or 4 |
| **F1, F2, F3, F4** | Loads the state in slot 1, 2, 3 or 4 |
| **P** | Pauses, with the picture dimmed. Press again to carry on |
| **Shift+P** | Pauses without dimming |
| **Ctrl+R** | Resets the game, like the console's Reset button. Unsaved progress is lost |
| **Alt+Enter** | Fullscreen on or off |
| **Ctrl+Up, Ctrl+Down** | Bigger or smaller window. Ctrl with the mouse wheel does the same |
| **Keypad +, Keypad -** | Volume up or down |

On a controller, **Select + R** opens the save-state menu.

### In the save-state menu

There are 12 slots and a quick slot.

| | Keyboard | Controller (SNES names) |
|---|---|---|
| Choose a slot | Up, Down | Up, Down |
| Jump to a slot | 1 to 9, 0, - and = for slots 1 to 12, Q for the quick slot | |
| Load | X | A |
| Save | S | X |
| Close | Esc or Backspace | B, or Select + R again |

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

There is no page for this in the launcher yet. Close the game first, then edit these files beside it with any text editor:

- `keybinds.ini`: the keyboard keys for the SNES buttons
- `config.ini`: the hotkeys under `[KeyMap]`, the controller buttons under `[GamepadMap]`

`None` leaves something without a key. The files appear after the first start.

## Not in this port

Fast-forward, rewind and cheats are switched off. Nothing is added to the game itself.
