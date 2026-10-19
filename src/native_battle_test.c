#ifdef PORTABLE
#ifdef NATIVE_BATTLE_TEST

#include <stdio.h>

#include "global.h"
#include "battle.h"
#include "battle_setup.h"
#include "constants/maps.h"
#include "constants/map_groups.h"
#include "constants/moves.h"
#include "constants/species.h"
#include "main.h"
#include "overworld.h"
#include "pokemon.h"
#include "platform.h"

// This fixture is compiled only by `make native-battle-test`.  It uses the
// production warp and battle setup paths, then leaves the battle callbacks and
// controllers entirely in charge of the encounter.
static enum
{
    BATTLE_TEST_WAIT_FIELD,
    BATTLE_TEST_WAIT_ROUTE,
    BATTLE_TEST_WAIT_BATTLE,
    BATTLE_TEST_IN_BATTLE,
    BATTLE_TEST_FINISHED,
} sBattleTestState;

static void PrepareBattleParty(void)
{
    struct Pokemon *mon = &gParties[B_TRAINER_PLAYER][0];

    CreateMon(mon, SPECIES_MUDKIP, 20, 0x12345678, OTID_STRUCT_PLAYER_ID);
    SetMonMoveSlot(mon, MOVE_WATERFALL, 0);
    SetMonMoveSlot(mon, MOVE_SHADOW_BALL, 1);
    gPartiesCount[B_TRAINER_PLAYER] = 1;
}

void NativeBattleTest_Tick(u32 frame)
{
    if (sBattleTestState == BATTLE_TEST_FINISHED)
        return;

    if (sBattleTestState == BATTLE_TEST_WAIT_FIELD
     && gMain.callback2 == CB2_Overworld
     && !gMain.inBattle)
    {
        PrepareBattleParty();
        // Route 102 has no introductory Birch rescue script, so the battle
        // request cannot race a map-script transition.
        SetWarpDestination(MAP_GROUP(MAP_ROUTE102), MAP_NUM(MAP_ROUTE102), WARP_ID_NONE, 10, 10);
        WarpIntoMap();
        SetMainCallback2(CB2_LoadMap);
        sBattleTestState = BATTLE_TEST_WAIT_ROUTE;
        printf("NATIVE_BATTLE warp-request frame=%u map=ROUTE102 pos=10,10\n", frame);
        fflush(stdout);
        return;
    }

    if (sBattleTestState == BATTLE_TEST_WAIT_ROUTE
     && gMain.callback2 == CB2_Overworld
     && gSaveBlock1Ptr->location.mapGroup == MAP_GROUP(MAP_ROUTE102)
     && gSaveBlock1Ptr->location.mapNum == MAP_NUM(MAP_ROUTE102)
     && !gMain.inBattle)
    {
        BattleSetup_StartWildBattle();
        sBattleTestState = BATTLE_TEST_WAIT_BATTLE;
        printf("NATIVE_BATTLE wild-request frame=%u\n", frame);
        fflush(stdout);
        return;
    }

    if (sBattleTestState == BATTLE_TEST_WAIT_BATTLE && gMain.inBattle)
    {
        printf("NATIVE_BATTLE started frame=%u\n", frame);
        fflush(stdout);
        sBattleTestState = BATTLE_TEST_IN_BATTLE;
        return;
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && !gMain.inBattle
     && gMain.callback2 == CB2_Overworld)
    {
        printf("NATIVE_BATTLE returned-to-overworld frame=%u map=%u,%u\n",
               frame, gSaveBlock1Ptr->location.mapGroup, gSaveBlock1Ptr->location.mapNum);
        fflush(stdout);
        sBattleTestState = BATTLE_TEST_FINISHED;
    }
}

#endif // NATIVE_BATTLE_TEST
#endif // PORTABLE
