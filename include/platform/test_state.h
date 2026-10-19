#ifndef GUARD_PLATFORM_TEST_STATE_H
#define GUARD_PLATFORM_TEST_STATE_H

#include <stdio.h>
#include "gba/types.h"

void WriteTestState(FILE *file, u32 frame);
#ifdef NATIVE_BATTLE_TEST
void WriteSaveInspection(FILE *file, u32 frame);
#endif

#endif // GUARD_PLATFORM_TEST_STATE_H

