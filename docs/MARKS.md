# Marking keys and play recordings (the owner's copy only)

Not part of the port. They exist only in a build made with `--play`; a build for other people does not contain them, and
`tests/check_player_build.py` must pass before anything is packaged.

    tools/build.sh --play
    python -B tools/play_copy.py        makes or updates play/ (git-ignored); start the game in there

| Key | What it does |
|---|---|
| B | Marks this moment: save state, picture, the 3 seconds before it, and a line in the session log |
| N | Writes a note for the last mark |
| , (comma) | Copies a report about the last mark for the agent |

Everything goes to `play/diagnostics`. It holds game data, so it never goes in the repository. Every session also records
the buttons, so it can be played again on both builds and compared:

    python -B tools/replay.py play/diagnostics

Loading a save state is fine: the recording carries on from there. Only player 1's buttons are recorded.

Tests: `tests/check_marks.py` (the keys and a recorded session), `tests/check_player_build.py`.
