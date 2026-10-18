#ifdef PORTABLE

#include "global.h"
#include "main.h"

// The GBA build obtains these bytes from rom_header.s and gbafix. The native
// executable does not link the ARM startup/header assembly, but Mystery Gift
// compatibility data still expects the Emerald identity.
const u8 RomHeaderGameCode[GAME_CODE_LENGTH] = {'B', 'P', 'E', 'E'};
const u8 RomHeaderSoftwareVersion = 0;

#endif // PORTABLE
