# Working rules

1. **Two editions, each faithful to its ROM:** EBBR 1.2 and ShadowOne333's Redux of it. With every option off, the game plays
   exactly like the ROM. Change none of their story, text, balance or bugs. A difference that only happens in this port is this
   port's bug. The port adds widescreen, turbo, rewind, optional shaders, controllers and save states (owner, 2026-12-23).
   New options start off, except the two walking fixes: the owner asked for the stutter to be gone (2026-12-24). Cheats, mods, HD art and HD Mode 7 stay out unless the owner asks.
2. **Never commit** or package a ROM, the EBBR or Redux patch, C generated from the ROM, or graphics, text, music or maps from either.
   Screenshots of the running port that the owner asked for are fine, in `docs/images` (owner, 2026-12-24).
   `.gitignore` and `.githooks/pre-commit` guard this. After cloning: `git config core.hooksPath .githooks`.
3. **This repository is public** (the owner made it so on 2026-12-23). Push tested work here as it progresses. Look at what a
   push contains first. A release, a post or a picture still needs the owner's yes each time.
4. Do not contact the EBBR team or imply that they made, approve or support this port. Do not quote private
   talks with them in public.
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
| The same, from the patch of 2027-01-01 (also "1.2"), which the launcher puts back in the July order | `85ceb0bdd0b87cf4040bbc26fbd0332a97c4a112c315ca81cd3de98d00629cca` |
| Redux patch (`Mother-Remake-Redux.bps`), for EarthBound (USA) | `4f2cc8a0566654b8e2ea05fa3598fe2fe63bf7ee8f0f5166f96387d598a30df4` |
| Patched Redux, 6 MB (ExHiROM) | `4f01361224d789af30db5359cd93620253cb8b60a5e3f544b7dd4f4d04980079` |
