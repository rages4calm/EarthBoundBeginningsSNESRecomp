/* What this port adds around the unchanged game: its settings. */
#ifndef PORT_H
#define PORT_H

extern const char kPortDefaultConfig[];

void PortAfterConfig(void);
void PortOnMachineReady(void);

#endif
