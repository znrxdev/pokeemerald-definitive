#ifndef GUARD_PLATFORM_H
#define GUARD_PLATFORM_H

#include "global.h"
#include "siirtc.h"

void Platform_StoreSaveFile(void);
void Platform_ReadFlash(u16 sectorNum, u32 offset, u8 *dest, u32 size);
void Platform_QueueAudio(float *audioBuffer, s32 samplesPerFrame);
u16 Platform_GetKeyInput(void);
void Platform_GetStatus(struct SiiRtcInfo *rtc);
void Platform_SetStatus(struct SiiRtcInfo *rtc);
static void UpdateInternalClock(void);
void Platform_GetDateTime(struct SiiRtcInfo *rtc);
void Platform_SetDateTime(struct SiiRtcInfo *rtc);
void Platform_GetTime(struct SiiRtcInfo *rtc);
void Platform_SetTime(struct SiiRtcInfo *rtc);
void Platform_SetAlarm(u8 *alarmData);
#ifdef NATIVE_BATTLE_TEST
void NativeBattleTest_Tick(u32 frame);
bool32 NativeBattleTest_IsFinished(void);
void NativeBattleTest_SetTrainerMode(bool32 enabled);
void NativeBattleTest_SetMultiPartyMode(bool32 enabled);
void NativeBattleTest_SetForcedSwitchMode(bool32 enabled);
void NativeBattleTest_SetDefeatMode(bool32 enabled);
void NativeBattleTest_SetStatusMode(u8 mode);
void NativeBattleTest_SetEvolutionMode(bool32 enabled);
void NativeBattleTest_SetHeldItemMode(bool32 enabled);
void NativeBattleTest_SetMegaMode(bool32 enabled);
void NativeBattleTest_SetMegaRestrictionMode(u8 mode);
bool32 NativeBattleTest_IsTrainerMode(void);
bool32 NativeBattleTest_IsMultiPartyMode(void);
bool32 NativeBattleTest_IsForcedSwitchMode(void);
bool32 NativeBattleTest_IsDefeatMode(void);
bool32 NativeBattleTest_IsStatusMode(void);
bool32 NativeBattleTest_IsEvolutionMode(void);
bool32 NativeBattleTest_IsHeldItemMode(void);
bool32 NativeBattleTest_IsMegaMode(void);
bool32 NativeBattleTest_IsMegaRestrictionMode(void);
bool32 NativeBattleTest_DidObserveAiOffense(void);
bool32 NativeBattleTest_DidObserveSwitchAndMove(void);
bool32 NativeBattleTest_DidObserveForcedSwitch(void);
bool32 NativeBattleTest_DidObserveDefeat(void);
bool32 NativeBattleTest_DidObserveStatusEffect(void);
bool32 NativeBattleTest_DidObserveEvolution(void);
bool32 NativeBattleTest_DidObserveLeftovers(void);
bool32 NativeBattleTest_DidObserveMegaEvolution(void);
bool32 NativeBattleTest_DidObserveMegaRejection(void);
void NativeBattleTest_RecordAiChoice(enum BattlerId battler, u32 moveIndex, enum BattlerId target);
void NativeBattleTest_RecordPlayerMove(enum Species species);
void NativeBattleTest_RecordStatusPrevention(u8 mode, enum BattlerId battler);
void NativeBattleTest_RecordStatusRecovery(u8 mode, enum BattlerId battler);
void NativeBattleTest_RecordLeftovers(enum BattlerId battler);
void NativeBattleTest_AutomateActionMenu(void);
void NativeBattleTest_AutomateMoveMenu(void);
void NativeBattleTest_AutomatePartyMenu(s8 slot, u8 action);
void NativeBattleTest_AutomatePartySelectionMenu(void);
#endif

#endif
