# Working rules

1. **Exact replica of EBBR 1.2.** Add nothing to the game and fix none of its bugs. A difference that only
   happens in this port is this port's bug. Controller support and save states are part of the port (owner,
   2026-12-23): they are what a player of the ROM hack has anyway. Cheats and mods stay out.
2. **Never commit** a ROM, the EBBR patch, C generated from the ROM, or graphics, text, music or maps from either.
   `.gitignore` and `.githooks/pre-commit` guard this. After cloning: `git config core.hooksPath .githooks`.
3. **This repository is public** (the owner made it so on 2026-12-23). Push tested work here as it progresses. Look at what a
   push contains first. A release, a post or a picture still needs the owner's yes each time.
4. Do not contact the EBBR team or imply that they support this port.
5. The launcher is the Companion Launcher. Never use, build, include or package recomp-ui.
6. Do not change the snesrecomp toolkit from here. Report toolkit problems directly to the owner's snesrecomp
   session, with steps to repeat them, and tell the owner.
7. Test runs are hidden and unpaced, with controllers blocked (toolkit `docs/HEADLESS_GATES.md`).
   One heavy job at a time, at most 4 build jobs, only with 10 GB free memory and CPU under about 60%.
8. Test only what changed. Say what was tested and what was not.
9. macOS checks run weekly, by hand or before a release, never on every push.
10. Never access tcrf.net or its subdomains.

## Exact inputs

| File | SHA-256 |
|---|---|
| EarthBound (USA), 3 MB | `a8fe2226728002786d68c27ddddf0b90a894db52e4dfe268fdf72a68cae5f02e` |
| EBBR 1.2 patch (`01 EBBR.bps`) | `ff819b755451dfdd1509bf048e1c9c7349cce93699e2ddbdc3f55a9314e41a79` |
| Patched EBBR 1.2, 4 MB | `e878b83e9b00b51f8da6d038a5cbaf31cb9dccff5e11f0a7014048f4511f582c` |
