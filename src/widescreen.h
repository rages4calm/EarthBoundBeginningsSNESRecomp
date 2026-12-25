/* Widescreen (src/widescreen.c, docs/WIDESCREEN.md). Off until the player turns it on. */
#ifndef WIDESCREEN_H
#define WIDESCREEN_H

#include <stdint.h>

#include "mod_hook.h"

struct SnesWidescreenMod;
struct SnesConfigBinding;

enum { kWideBindingCount = 2 };
void WideBindings(struct SnesConfigBinding *out);   /* config.ini [Widescreen], for ConfigSetBindings before the host starts */
void WideAfterConfig(void);
const struct SnesWidescreenMod *WideMod(void);
void WidePrepareFrame(int drawable_w, int drawable_h, int *frame_w, int *frame_h);
void WideDrawPpuFrame(void);
void WideKeepPieces(int on);
int WideParty(const uint16_t *oam, uint8_t party[128]);   /* 0: this picture is not one the game's list made */

/* mod_hook callbacks, declared in recomp/bankc0.cfg and recomp-redux/bankc0.cfg. */
uint32 WidePiece(CpuState *cpu, uint32 pc24);
uint32 WideDrawn(CpuState *cpu, uint32 pc24);
uint32 WideNear(CpuState *cpu, uint32 pc24);
uint32 WideNpcLimit(CpuState *cpu, uint32 pc24);
uint32 WideNpcRowStart(CpuState *cpu, uint32 pc24);
uint32 WideNpcRowEnd(CpuState *cpu, uint32 pc24);
uint32 WideNpcColumn(CpuState *cpu, uint32 pc24);
uint32 WideNpcColumnDone(CpuState *cpu, uint32 pc24);
uint32 WideEnemyRow(CpuState *cpu, uint32 pc24);
uint32 WideEnemyRowEnd(CpuState *cpu, uint32 pc24);
uint32 WideEnemyColumn(CpuState *cpu, uint32 pc24);
uint32 WideCollision(CpuState *cpu, uint32 pc24);
uint32 WideCollisionAhead(CpuState *cpu, uint32 pc24);
uint32 WidePathStart(CpuState *cpu, uint32 pc24);

#endif
