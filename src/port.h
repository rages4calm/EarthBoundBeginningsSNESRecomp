/* What this port adds around the unchanged game: safe battery saves and the switches that keep extras out. */
#ifndef PORT_H
#define PORT_H

extern const char kPortDefaultConfig[];

void PortAfterConfig(void);
void PortOnMachineReady(void);
void PortAfterFrame(void);
void PortOnStateLoaded(int source);

#endif
