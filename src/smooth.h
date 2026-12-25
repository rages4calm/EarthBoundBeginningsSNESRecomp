/* Even scrolling, and no slowdown, while walking (src/smooth.c). Off gives the console's own picture and timing. */
#ifndef SMOOTH_H
#define SMOOTH_H

#include <stddef.h>
#include <stdint.h>

struct SnesConfigBinding;
struct SnesMotionRecord;

enum { kSmoothBindingCount = 2, kSmoothBytes = 144 };
void SmoothBindings(struct SnesConfigBinding *out);   /* config.ini [Scrolling] */
void SmoothAddSetting(void);
void SmoothAfterRun(void);                            /* after every frame of the game */
void SmoothStateLoaded(void);
int SmoothNoSlowdown(void);

/* Host hooks. */
int SmoothRecord(void);
void SmoothCapture(struct SnesMotionRecord *record);
int SmoothScale(int w, int h);
int SmoothDraw(uint8_t *dst, size_t pitch, const uint8_t *field, int w, int h, int k, double alpha);

#endif
