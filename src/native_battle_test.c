#ifdef PORTABLE
#ifdef NATIVE_BATTLE_TEST

#include <stdio.h>

#include "global.h"
#include "battle.h"
#include "battle_controllers.h"
#include "battle_setup.h"
#include "event_data.h"
#include "constants/flags.h"
#include "constants/maps.h"
#include "constants/map_groups.h"
#include "constants/moves.h"
#include "constants/opponents.h"
#include "constants/species.h"
#include "main.h"
#include "money.h"
#include "move.h"
#include "overworld.h"
#include "pokemon.h"
#include "platform.h"
#include "wild_encounter.h"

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
static bool32 sTrainerMode;
static bool32 sAiChoicePending;
static bool32 sAiOffenseObserved;
static u32 sAiTurn;
static enum Move sAiMove;
static enum DamageCategory sAiMoveCategory;
static enum BattlerId sAiTarget;
static u16 sPlayerHpBeforeAi;
static u32 sPlayerStatusBeforeAi;

void NativeBattleTest_SetTrainerMode(bool32 enabled)
{
    sTrainerMode = enabled;
}

bool32 NativeBattleTest_IsTrainerMode(void)
{
    return sTrainerMode;
}

bool32 NativeBattleTest_DidObserveAiOffense(void)
{
    return sAiOffenseObserved;
}

void NativeBattleTest_RecordAiChoice(enum BattlerId battler, u32 moveIndex, enum BattlerId target)
{
    sAiTurn++;
    sAiMove = gBattleMons[battler].moves[moveIndex];
    sAiMoveCategory = GetMoveCategory(sAiMove);
    sAiTarget = target;
    sPlayerHpBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].hp;
    sPlayerStatusBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].status1;
    sAiChoicePending = TRUE;
    fprintf(stderr, "NATIVE_BATTLE ai-choice turn=%u battler=%u slot=%u move=%u category=%u target=%u pp=%u playerHp=%u playerStatus=%08x\n",
            sAiTurn, battler, moveIndex, sAiMove, sAiMoveCategory, target,
            gBattleMons[battler].pp[moveIndex], sPlayerHpBeforeAi, sPlayerStatusBeforeAi);
    fflush(stderr);
}

static void PrepareBattleParty(void)
{
    struct Pokemon *mon = &gParties[B_TRAINER_PLAYER][0];

    CreateMon(mon, SPECIES_MUDKIP, sTrainerMode ? 8 : 20, 0x12345678, OTID_STRUCT_PLAYER_ID);
    SetMonMoveSlot(mon, sTrainerMode ? MOVE_TACKLE : MOVE_WATERFALL, 0);
    SetMonMoveSlot(mon, sTrainerMode ? MOVE_WATERFALL : MOVE_SHADOW_BALL, 1);
    // CreateMon deliberately leaves battle stats uncalculated; production
    // callers normally calculate them while constructing a party.
    CalculateMonStats(mon);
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
        // Route 102 has no introductory Birch rescue script, so the battle
        // request cannot race a map-script transition.
        // Calvin is a real Route 102 object event at (33,14), facing down with
        // sight range 3. Trainer mode lands in that sight line and lets field
        // control discover and run Route102_EventScript_Calvin.
        SetWarpDestination(MAP_GROUP(MAP_ROUTE102), MAP_NUM(MAP_ROUTE102), WARP_ID_NONE,
                           sTrainerMode ? 33 : 10, sTrainerMode ? 17 : 10);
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
        // Prepare the party only after the production map-loading path has
        // completed. This avoids the warp/save-block initialization path
        // replacing the test party before BattleSetup_StartWildBattle().
        PrepareBattleParty();
        fprintf(stderr, "NATIVE_BATTLE initial-state species=%u level=%u hp=%u exp=%u money=%u move0=%u move1=%u pp=%u/%u count=%u\n",
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_SPECIES),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_LEVEL),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_EXP),
                GetMoney(&gSaveBlock1Ptr->money),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_MOVE1),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_MOVE2),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_PP1),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_PP2),
                gPartiesCount[B_TRAINER_PLAYER]);
        fflush(stderr);
        if (sTrainerMode)
        {
            sBattleTestState = BATTLE_TEST_WAIT_BATTLE;
            printf("NATIVE_BATTLE trainer-event-ready frame=%u trainer=CALVIN_1 map=ROUTE102 pos=33,17\n", frame);
            fflush(stdout);
            return;
        }
        // The production BattleSetup_StartWildBattle path expects the
        // encounter generator to have populated the opponent party first.
        // Use the same production constructor with a fixed species/level so
        // this test remains deterministic without touching battle HP/flags.
        // Level 50 keeps the target alive for multiple production turns so
        // the second move (Shadow Ball) can be observed in the same battle.
        CreateWildMon(SPECIES_ZIGZAGOON, 50);
        fprintf(stderr, "NATIVE_BATTLE party-before-battle species=%u hp=%u maxhp=%u move0=%u move1=%u count=%u\n",
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_SPECIES),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_MAX_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_MOVE1),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_MOVE2),
                gPartiesCount[B_TRAINER_PLAYER]);
        fflush(stderr);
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

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE && frame % 120 == 0)
    {
        fprintf(stderr, "NATIVE_BATTLE battle-state frame=%u mons=%u:%u/%u,%u:%u/%u party=%u enemy=%u pp=%u/%u status=%08x/%08x flags=%08x main=%p player-controller=%p opponent-controller=%p\n",
                frame, gBattleMons[B_POSITION_PLAYER_LEFT].hp,
                gBattleMons[B_POSITION_PLAYER_LEFT].species,
                gBattleMons[B_POSITION_PLAYER_LEFT].maxHP,
                gBattleMons[B_POSITION_OPPONENT_LEFT].hp,
                gBattleMons[B_POSITION_OPPONENT_LEFT].species,
                gBattleMons[B_POSITION_OPPONENT_LEFT].maxHP,
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_HP),
                GetMonData(&gEnemyParty[0], MON_DATA_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_PP1),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_PP2),
                gBattleMons[B_POSITION_PLAYER_LEFT].status1,
                gBattleMons[B_POSITION_OPPONENT_LEFT].status1,
                (unsigned)gBattleControllerExecFlags, (void *)gBattleMainFunc,
                (void *)gBattlerControllerFuncs[B_POSITION_PLAYER_LEFT],
                (void *)gBattlerControllerFuncs[B_POSITION_OPPONENT_LEFT]);
        fflush(stderr);
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE && sAiChoicePending
     && sAiMoveCategory != DAMAGE_CATEGORY_STATUS
     && (gBattleMons[B_POSITION_PLAYER_LEFT].hp != sPlayerHpBeforeAi
      || gBattleMons[B_POSITION_PLAYER_LEFT].status1 != sPlayerStatusBeforeAi))
    {
        fprintf(stderr, "NATIVE_BATTLE ai-result turn=%u move=%u target=%u hp=%u->%u status=%08x->%08x result=applied\n",
                sAiTurn, sAiMove, sAiTarget, sPlayerHpBeforeAi,
                gBattleMons[B_POSITION_PLAYER_LEFT].hp, sPlayerStatusBeforeAi,
                gBattleMons[B_POSITION_PLAYER_LEFT].status1);
        fflush(stderr);
        sAiChoicePending = FALSE;
        sAiOffenseObserved = TRUE;
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && !gMain.inBattle
     && gMain.callback2 == CB2_Overworld)
    {
        printf("NATIVE_BATTLE returned-to-overworld frame=%u map=%u,%u\n",
               frame, gSaveBlock1Ptr->location.mapGroup, gSaveBlock1Ptr->location.mapNum);
        fprintf(stderr, "NATIVE_BATTLE post-battle species=%u hp=%u maxhp=%u level=%u exp=%u money=%u pp=%u/%u status=%08x trainer=%u trainerFlag=%u aiOffense=%u\n",
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_SPECIES),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_MAX_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_LEVEL),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_EXP),
                GetMoney(&gSaveBlock1Ptr->money),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_PP1),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_PP2),
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_STATUS),
                sTrainerMode ? TRAINER_CALVIN_1 : 0,
                sTrainerMode ? HasTrainerBeenFought(TRAINER_CALVIN_1) : 0,
                sAiOffenseObserved);
        fflush(stdout);
        fflush(stderr);
        sBattleTestState = BATTLE_TEST_FINISHED;
    }
}

bool32 NativeBattleTest_IsFinished(void)
{
    return sBattleTestState == BATTLE_TEST_FINISHED;
}

#endif // NATIVE_BATTLE_TEST
#endif // PORTABLE
