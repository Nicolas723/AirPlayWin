/* Internal header: included by the patched uxplay.cpp when built with APC_BUILD. */
#ifndef AIRPLAY_CORE_EVENTS_H
#define AIRPLAY_CORE_EVENTS_H

#include "airplay_core.h"

#ifdef __cplusplus
extern "C" {
#endif

/* Deliver an event to the host callback (no-op if none registered). */
void apc_emit(int type, const char *data);

/* Store a copy of the cover art and emit APC_EV_COVERART. */
void apc_set_coverart(const void *data, int len);

#ifdef __cplusplus
}
#endif

#endif
