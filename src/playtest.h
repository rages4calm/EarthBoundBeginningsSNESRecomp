/* The owner's marking keys and play recorder (src/playtest.c). Local builds only; empty in a player build. */
#pragma once
#ifdef EBBR_PLAYTEST
#include "desktop/sdl_compat.h"

void EbbrPlaytestStart(void);
int EbbrPlaytestEvent(const SDL_Event *event);   /* B, N and comma; 1: taken */
void EbbrPlaytestBeforeFrame(void);
void EbbrPlaytestAfterDraw(void);
#endif
