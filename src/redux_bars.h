/* Redux only: its black bars in eight scenes (src/redux_bars.c). Off gives Redux's own scenes. */
#ifndef REDUX_BARS_H
#define REDUX_BARS_H

struct SnesConfigBinding;

void ReduxBarsBinding(struct SnesConfigBinding *out);   /* config.ini [Redux] */
void ReduxBarsStart(void);                              /* once, when the ROM is in place */

#endif
