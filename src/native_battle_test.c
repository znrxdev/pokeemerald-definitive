#ifdef PORTABLE
#ifdef NATIVE_BATTLE_TEST

#include <stdio.h>

#include "global.h"
#include "battle.h"
#include "battle_controllers.h"
#include "battle_gimmick.h"
#include "battle_setup.h"
#include "battle_util.h"
#include "event_data.h"
#include "item.h"
#include "constants/abilities.h"
#include "constants/flags.h"
#include "constants/items.h"
#include "constants/maps.h"
#include "constants/map_groups.h"
#include "constants/moves.h"
#include "constants/opponents.h"
#include "constants/party_menu.h"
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
static bool32 sMultiPartyMode;
static bool32 sForcedSwitchMode;
static bool32 sDefeatMode;
static u8 sStatusMode;
static bool32 sEvolutionMode;
static bool32 sHeldItemMode;
static bool32 sLeftoversObserved;
static bool32 sMegaMode;
static bool32 sMegaRestrictionMode;
static bool32 sMegaRejectionObserved;
static bool32 sMegaEligibleObserved;
static bool32 sMegaEvolutionObserved;
static bool32 sMegaMoveObserved;
static u16 sMegaBaseAttack;
static u16 sMegaInitialPp;
static bool32 sAiChoicePending;
static bool32 sAiOffenseObserved;
static u32 sAiTurn;
static enum Move sAiMove;
static enum DamageCategory sAiMoveCategory;
static enum BattlerId sAiTarget;
static u16 sPlayerHpBeforeAi;
static u32 sPlayerStatusBeforeAi;
static enum Species sPlayerSpeciesBeforeAi;
static enum Species sInitialPlayerSpecies;
static enum Species sSwitchedPlayerSpecies;
static bool32 sMoveAfterSwitch;
static bool32 sInitialMonFainted;
static bool32 sDefeatObserved;
static u32 sForcedSwitchCount;
static enum Species sLastActiveSpecies;
static bool32 sStatusApplied;
static bool32 sStatusResidualObserved;
static bool32 sStatusBehaviorObserved;
static u32 sObservedOpponentStatus;
static u16 sOpponentHpAfterStatus;
static u8 sActionMenuAutomationPhase;
static bool32 sPartyMenuConfirmPending;
static bool32 sPartySelectionConfirmPending;
static u8 sMoveMenuAutomationPhase;
static u8 sPostSwitchActionAutomationPhase;
static u8 sPostSwitchMoveAutomationPhase;
static bool32 sMegaInitialActionDone;

static void OverrideTestKeys(u16 keys)
{
    gMain.newKeys = keys;
    gMain.newAndRepeatedKeys = keys;
}

void NativeBattleTest_AutomateActionMenu(void)
{
    if (!sMultiPartyMode || sForcedSwitchMode)
        return;

    // Mega-switch starts with a normal FIGHT selection.  The move menu then
    // consumes START/A through the production gimmick path; only the next
    // action menu should select Pokemon for the voluntary switch.
    if (sMegaMode && !sMegaEvolutionObserved && !sMegaInitialActionDone)
    {
        OverrideTestKeys(A_BUTTON);
        fprintf(stderr, "NATIVE_BATTLE input context=action-menu key=A selection=FIGHT_BEFORE_MEGA\n");
        sMegaInitialActionDone = TRUE;
        fflush(stderr);
        return;
    }

    // After the voluntary switch the production battle controller returns to
    // the normal action menu.  Continue through that menu so the replacement
    // Pokemon can take a real turn; no battle state is changed here.
    if (sSwitchedPlayerSpecies != SPECIES_NONE && !sMoveAfterSwitch)
    {
        if (sPostSwitchActionAutomationPhase == 0)
        {
            OverrideTestKeys(A_BUTTON);
            fprintf(stderr, "NATIVE_BATTLE input context=post-switch-action key=A selection=FIGHT\n");
            sPostSwitchActionAutomationPhase = 1;
            fflush(stderr);
        }
        return;
    }

    if (sSwitchedPlayerSpecies != SPECIES_NONE || sActionMenuAutomationPhase >= 3)
        return;

    switch (sActionMenuAutomationPhase++)
    {
    case 0:
        OverrideTestKeys(DPAD_DOWN);
        fprintf(stderr, "NATIVE_BATTLE input context=action-menu key=DOWN\n");
        break;
    case 1:
        OverrideTestKeys(0);
        break;
    case 2:
        OverrideTestKeys(A_BUTTON);
        fprintf(stderr, "NATIVE_BATTLE input context=action-menu key=A selection=POKEMON\n");
        break;
    }
    fflush(stderr);
}

void NativeBattleTest_AutomateMoveMenu(void)
{
    if (sMultiPartyMode && sSwitchedPlayerSpecies != SPECIES_NONE && !sMoveAfterSwitch)
    {
        if (sPostSwitchMoveAutomationPhase == 0)
        {
            OverrideTestKeys(A_BUTTON);
            fprintf(stderr, "NATIVE_BATTLE input context=post-switch-move key=A selection=MOVE\n");
            sPostSwitchMoveAutomationPhase = 1;
            fflush(stderr);
        }
        return;
    }

    if ((sMegaMode || sMegaRestrictionMode) && !sMegaEvolutionObserved && sMoveMenuAutomationPhase < 3)
    {
        switch (sMoveMenuAutomationPhase++)
        {
        case 0:
            OverrideTestKeys(START_BUTTON);
            fprintf(stderr, "NATIVE_BATTLE input context=move-menu key=START selection=MEGA\n");
            break;
        case 1:
            OverrideTestKeys(0);
            break;
        case 2:
            OverrideTestKeys(A_BUTTON);
            fprintf(stderr, "NATIVE_BATTLE input context=move-menu key=A selection=MOVE_WITH_MEGA\n");
            break;
        }
        fflush(stderr);
        return;
    }

    if (sStatusMode < 3 || !sStatusBehaviorObserved || sMoveMenuAutomationPhase >= 3)
        return;

    switch (sMoveMenuAutomationPhase++)
    {
    case 0:
        OverrideTestKeys(DPAD_RIGHT);
        fprintf(stderr, "NATIVE_BATTLE input context=move-menu key=RIGHT targetSlot=1\n");
        break;
    case 1:
        OverrideTestKeys(0);
        break;
    case 2:
        OverrideTestKeys(A_BUTTON);
        fprintf(stderr, "NATIVE_BATTLE input context=move-menu key=A targetSlot=1\n");
        break;
    }
    fflush(stderr);
}

void NativeBattleTest_AutomatePartyMenu(s8 slot, u8 action)
{
    bool32 targetSlot;

    if (!sMultiPartyMode || (!sDefeatMode && sStatusMode != 5
                          && sSwitchedPlayerSpecies != SPECIES_NONE))
        return;

    if (sForcedSwitchMode)
        targetSlot = (action == PARTY_ACTION_SEND_OUT
                   && slot < PARTY_SIZE
                   && GetMonData(&gParties[B_TRAINER_PLAYER][slot], MON_DATA_HP) != 0);
    else
        targetSlot = (slot == 1);

    if (!targetSlot)
    {
        OverrideTestKeys(DPAD_DOWN);
        fprintf(stderr, "NATIVE_BATTLE input context=party-menu key=DOWN slot=%d action=%u\n", slot, action);
        sPartyMenuConfirmPending = FALSE;
    }
    else if (!sPartyMenuConfirmPending)
    {
        OverrideTestKeys(0);
        sPartyMenuConfirmPending = TRUE;
    }
    else
    {
        OverrideTestKeys(A_BUTTON);
        fprintf(stderr, "NATIVE_BATTLE input context=party-menu key=A slot=%d action=%u\n", slot, action);
        sPartyMenuConfirmPending = FALSE;
        sPartySelectionConfirmPending = FALSE;
    }
    fflush(stderr);
}

void NativeBattleTest_AutomatePartySelectionMenu(void)
{
    if (!sMultiPartyMode || (!sDefeatMode && sStatusMode != 5
                          && sSwitchedPlayerSpecies != SPECIES_NONE))
        return;

    if (!sPartySelectionConfirmPending)
    {
        OverrideTestKeys(0);
        sPartySelectionConfirmPending = TRUE;
    }
    else
    {
        OverrideTestKeys(A_BUTTON);
        fprintf(stderr, "NATIVE_BATTLE input context=party-action key=A selection=SHIFT\n");
        sPartySelectionConfirmPending = FALSE;
    }
    fflush(stderr);
}

void NativeBattleTest_SetTrainerMode(bool32 enabled)
{
    sTrainerMode = enabled;
}

void NativeBattleTest_SetMultiPartyMode(bool32 enabled)
{
    sMultiPartyMode = enabled;
}

void NativeBattleTest_SetForcedSwitchMode(bool32 enabled)
{
    sForcedSwitchMode = enabled;
}

void NativeBattleTest_SetDefeatMode(bool32 enabled)
{
    sDefeatMode = enabled;
}

void NativeBattleTest_SetStatusMode(u8 mode)
{
    sStatusMode = mode;
}

void NativeBattleTest_SetEvolutionMode(bool32 enabled)
{
    sEvolutionMode = enabled;
}

void NativeBattleTest_SetHeldItemMode(bool32 enabled)
{
    sHeldItemMode = enabled;
}

void NativeBattleTest_SetMegaMode(bool32 enabled)
{
    sMegaMode = enabled;
}

void NativeBattleTest_SetMegaRestrictionMode(u8 mode)
{
    sMegaRestrictionMode = mode;
}

bool32 NativeBattleTest_IsTrainerMode(void)
{
    return sTrainerMode;
}

bool32 NativeBattleTest_IsMultiPartyMode(void)
{
    return sMultiPartyMode;
}

bool32 NativeBattleTest_IsForcedSwitchMode(void)
{
    return sForcedSwitchMode;
}

bool32 NativeBattleTest_IsDefeatMode(void)
{
    return sDefeatMode;
}

bool32 NativeBattleTest_IsStatusMode(void)
{
    return sStatusMode != 0;
}

bool32 NativeBattleTest_IsEvolutionMode(void)
{
    return sEvolutionMode;
}

bool32 NativeBattleTest_IsHeldItemMode(void)
{
    return sHeldItemMode;
}

bool32 NativeBattleTest_IsMegaMode(void)
{
    return sMegaMode;
}

bool32 NativeBattleTest_IsMegaRestrictionMode(void)
{
    return sMegaRestrictionMode;
}

bool32 NativeBattleTest_DidObserveAiOffense(void)
{
    return sAiOffenseObserved;
}

bool32 NativeBattleTest_DidObserveSwitchAndMove(void)
{
    return sSwitchedPlayerSpecies != SPECIES_NONE && sMoveAfterSwitch;
}

bool32 NativeBattleTest_DidObserveForcedSwitch(void)
{
    return sInitialMonFainted && sSwitchedPlayerSpecies != SPECIES_NONE && sMoveAfterSwitch;
}

bool32 NativeBattleTest_DidObserveDefeat(void)
{
    return sDefeatObserved && sForcedSwitchCount >= 2;
}

bool32 NativeBattleTest_DidObserveStatusEffect(void)
{
    if (sStatusMode <= 2)
        return sStatusApplied && sStatusResidualObserved;
    return sStatusApplied && sStatusBehaviorObserved;
}

bool32 NativeBattleTest_DidObserveEvolution(void)
{
    enum Species species = GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_SPECIES);
    return sEvolutionMode
        && GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_LEVEL) >= 7
        && (species == SPECIES_SILCOON || species == SPECIES_CASCOON);
}

bool32 NativeBattleTest_DidObserveLeftovers(void)
{
    return sLeftoversObserved;
}

bool32 NativeBattleTest_DidObserveMegaEvolution(void)
{
    // The switch scenario intentionally validates the form transition and
    // subsequent party change separately; the single-mon Mega scenario still
    // requires a consumed move PP as its execution proof.
    return sMegaEligibleObserved && sMegaEvolutionObserved
        && (sMegaMoveObserved || sMultiPartyMode);
}

bool32 NativeBattleTest_DidObserveMegaRejection(void)
{
    return sMegaRejectionObserved && !sMegaEvolutionObserved
        && GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_SPECIES) == SPECIES_BLAZIKEN;
}

void NativeBattleTest_RecordLeftovers(enum BattlerId battler)
{
    if (!sHeldItemMode || GetBattlerSide(battler) != B_SIDE_PLAYER)
        return;

    sLeftoversObserved = TRUE;
    fprintf(stderr, "NATIVE_BATTLE leftovers-activated battler=%u hp=%u maxhp=%u heal=%d\n",
            battler, gBattleMons[battler].hp, gBattleMons[battler].maxHP,
            -gBattleStruct->passiveHpUpdate[battler]);
    fflush(stderr);
}

void NativeBattleTest_RecordStatusPrevention(u8 mode, enum BattlerId battler)
{
    if (sStatusMode == mode && battler == B_POSITION_OPPONENT_LEFT && !sStatusBehaviorObserved)
    {
        sStatusBehaviorObserved = TRUE;
        fprintf(stderr, "NATIVE_BATTLE status-behavior mode=%u battler=%u result=action-prevented hp=%u status1=%08x confusion=%u\n",
                mode, battler, gBattleMons[battler].hp,
                gBattleMons[battler].status1,
                gBattleMons[battler].volatiles.confusionTimer);
        fflush(stderr);
    }
}

void NativeBattleTest_RecordStatusRecovery(u8 mode, enum BattlerId battler)
{
    if (sStatusMode == mode && battler == B_POSITION_OPPONENT_LEFT && !sStatusBehaviorObserved)
    {
        sStatusBehaviorObserved = TRUE;
        fprintf(stderr, "NATIVE_BATTLE status-behavior mode=%u battler=%u result=recovered hp=%u status1=%08x\n",
                mode, battler, gBattleMons[battler].hp,
                gBattleMons[battler].status1);
        fflush(stderr);
    }
}

void NativeBattleTest_RecordPlayerMove(enum Species species)
{
    if (sSwitchedPlayerSpecies == species)
        sMoveAfterSwitch = TRUE;
}

void NativeBattleTest_RecordAiChoice(enum BattlerId battler, u32 moveIndex, enum BattlerId target)
{
    sAiTurn++;
    sAiMove = gBattleMons[battler].moves[moveIndex];
    sAiMoveCategory = GetMoveCategory(sAiMove);
    sAiTarget = target;
    sPlayerHpBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].hp;
    sPlayerStatusBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].status1;
    sPlayerSpeciesBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].species;
    sAiChoicePending = TRUE;
    fprintf(stderr, "NATIVE_BATTLE ai-choice turn=%u battler=%u slot=%u move=%u category=%u target=%u pp=%u playerHp=%u playerStatus=%08x\n",
            sAiTurn, battler, moveIndex, sAiMove, sAiMoveCategory, target,
            gBattleMons[battler].pp[moveIndex], sPlayerHpBeforeAi, sPlayerStatusBeforeAi);
    fflush(stderr);
}

static void PrepareBattleParty(void)
{
    struct Pokemon *mon = &gParties[B_TRAINER_PLAYER][0];
    enum Species species;
    u8 level;
    enum Move move0;
    enum Move move1;

    switch (sStatusMode)
    {
    case 1:
        species = SPECIES_GENGAR;
        level = 20;
        move0 = MOVE_TOXIC;
        move1 = MOVE_NONE;
        break;
    case 2:
        species = SPECIES_GENGAR;
        level = 20;
        move0 = MOVE_WILL_O_WISP;
        move1 = MOVE_NONE;
        break;
    case 3:
        species = SPECIES_PIKACHU;
        level = 12;
        move0 = MOVE_NUZZLE;
        move1 = MOVE_QUICK_ATTACK;
        break;
    case 4:
        species = SPECIES_BRELOOM;
        level = 20;
        move0 = MOVE_SPORE;
        move1 = MOVE_MACH_PUNCH;
        break;
    case 5:
        species = SPECIES_SMEARGLE;
        level = 100;
        move0 = MOVE_POWDER_SNOW;
        move1 = MOVE_THUNDERBOLT;
        break;
    case 6:
        species = SPECIES_GENGAR;
        level = 20;
        move0 = MOVE_CONFUSE_RAY;
        move1 = MOVE_SHADOW_BALL;
        break;
    default:
        species = (sMegaMode || sMegaRestrictionMode) ? SPECIES_BLAZIKEN : (sEvolutionMode ? SPECIES_WURMPLE : (sDefeatMode ? SPECIES_HOPPIP : (sForcedSwitchMode ? SPECIES_WURMPLE : SPECIES_MUDKIP)));
        level = (sMegaMode || sMegaRestrictionMode) ? 50 : (sEvolutionMode ? 6 : (sForcedSwitchMode ? 1 : (sTrainerMode ? 8 : 20)));
        move0 = (sMegaMode || sMegaRestrictionMode) ? (sMultiPartyMode ? MOVE_GROWL : MOVE_WATERFALL)
                                                     : (sEvolutionMode ? MOVE_TACKLE : (sDefeatMode ? MOVE_SPLASH : (sForcedSwitchMode ? MOVE_GROWL : (sTrainerMode ? MOVE_TACKLE : MOVE_WATERFALL))));
        move1 = (sEvolutionMode || sDefeatMode) ? MOVE_NONE : (sTrainerMode ? MOVE_WATERFALL : MOVE_SHADOW_BALL);
        break;
    }

    CreateMon(mon, species, level, 0x12345678, OTID_STRUCT_PLAYER_ID);
    SetMonMoveSlot(mon, move0, 0);
    SetMonMoveSlot(mon, move1, 1);
    if (sEvolutionMode)
    {
        u32 exp = gExperienceTables[gSpeciesInfo[SPECIES_WURMPLE].growthRate][7] - 1;
        SetMonData(mon, MON_DATA_EXP, &exp);
    }
    // CreateMon deliberately leaves battle stats uncalculated; production
    // callers normally calculate them while constructing a party.
    CalculateMonStats(mon);
    if (sHeldItemMode)
    {
        u16 item = ITEM_LEFTOVERS;
        SetMonData(mon, MON_DATA_HELD_ITEM, &item);
    }
    if (sMegaMode || sMegaRestrictionMode)
    {
        u16 item = ITEM_BLAZIKENITE;
        if (sMegaRestrictionMode == 1)
            item = ITEM_NONE;
        else if (sMegaRestrictionMode == 2)
            item = ITEM_LEFTOVERS;
        SetMonData(mon, MON_DATA_HELD_ITEM, &item);
        if (sMegaRestrictionMode != 3)
            AddBagItem(ITEM_MEGA_RING, 1);
        sMegaInitialPp = GetMonData(mon, MON_DATA_PP1) + GetMonData(mon, MON_DATA_PP2);
    }
    gPartiesCount[B_TRAINER_PLAYER] = 1;

    if (sMultiPartyMode)
    {
        mon = &gParties[B_TRAINER_PLAYER][1];
        CreateMon(mon, sStatusMode == 5 ? SPECIES_SMEARGLE : (sDefeatMode ? SPECIES_MAGIKARP : (sForcedSwitchMode ? SPECIES_MUDKIP : SPECIES_TREECKO)),
                  sStatusMode == 5 ? 100 : (sDefeatMode ? 1 : (sMegaMode ? 50 : 8)), 0x23456789, OTID_STRUCT_PLAYER_ID);
        SetMonMoveSlot(mon, sStatusMode == 5 ? MOVE_POWDER_SNOW : (sDefeatMode ? MOVE_SPLASH : (sForcedSwitchMode ? MOVE_TACKLE : (sMegaMode ? MOVE_WATERFALL : MOVE_POUND))), 0);
        SetMonMoveSlot(mon, sStatusMode == 5 ? MOVE_THUNDERBOLT : (sDefeatMode ? MOVE_NONE : (sForcedSwitchMode ? MOVE_WATERFALL : MOVE_ABSORB)), 1);
        CalculateMonStats(mon);

        mon = &gParties[B_TRAINER_PLAYER][2];
        CreateMon(mon, sStatusMode == 5 ? SPECIES_SMEARGLE : (sDefeatMode ? SPECIES_FEEBAS : SPECIES_TORCHIC),
                  sStatusMode == 5 ? 100 : (sDefeatMode ? 1 : 8), 0x3456789A, OTID_STRUCT_PLAYER_ID);
        SetMonMoveSlot(mon, sStatusMode == 5 ? MOVE_POWDER_SNOW : (sDefeatMode ? MOVE_SPLASH : MOVE_SCRATCH), 0);
        SetMonMoveSlot(mon, sStatusMode == 5 ? MOVE_THUNDERBOLT : (sDefeatMode ? MOVE_NONE : MOVE_EMBER), 1);
        CalculateMonStats(mon);
        gPartiesCount[B_TRAINER_PLAYER] = 3;
    }
}

void NativeBattleTest_Tick(u32 frame)
{
    enum BattlerId playerBattler = GetBattlerAtPosition(B_POSITION_PLAYER_LEFT);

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
        CreateWildMon((sStatusMode == 5 || (sMegaMode && sMultiPartyMode)) ? SPECIES_MAGIKARP : SPECIES_ZIGZAGOON,
                      sStatusMode == 5 ? 100 : ((sMegaMode && sMultiPartyMode) ? 20
                                             : (sMegaMode ? 20 : 50)));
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

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && sForcedSwitchMode
     && !sInitialMonFainted
     && sInitialPlayerSpecies != SPECIES_NONE
     && gBattleMons[B_POSITION_PLAYER_LEFT].species == sInitialPlayerSpecies
     && gBattleMons[B_POSITION_PLAYER_LEFT].hp == 0)
    {
        sInitialMonFainted = TRUE;
        fprintf(stderr, "NATIVE_BATTLE player-fainted species=%u cause=production-damage\n",
                sInitialPlayerSpecies);
        fflush(stderr);
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && sMultiPartyMode
     && sInitialPlayerSpecies == SPECIES_NONE
     && gBattleMons[B_POSITION_PLAYER_LEFT].species != SPECIES_NONE)
    {
        sInitialPlayerSpecies = gBattleMons[B_POSITION_PLAYER_LEFT].species;
        sLastActiveSpecies = sInitialPlayerSpecies;
        fprintf(stderr, "NATIVE_BATTLE initial-active species=%u hp=%u\n",
                sInitialPlayerSpecies, gBattleMons[B_POSITION_PLAYER_LEFT].hp);
        fflush(stderr);
    }
    else if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && sMultiPartyMode
     && sInitialPlayerSpecies != SPECIES_NONE
     && gBattleMons[B_POSITION_PLAYER_LEFT].species != SPECIES_NONE
     && gBattleMons[B_POSITION_PLAYER_LEFT].species != sLastActiveSpecies)
    {
        enum Species previousSpecies = sLastActiveSpecies;
        sLastActiveSpecies = gBattleMons[B_POSITION_PLAYER_LEFT].species;
        if (sSwitchedPlayerSpecies == SPECIES_NONE
         && !(sMegaMode && sLastActiveSpecies == SPECIES_BLAZIKEN_MEGA))
            sSwitchedPlayerSpecies = sLastActiveSpecies;
        sForcedSwitchCount++;
        fprintf(stderr, "NATIVE_BATTLE %s-switch count=%u from=%u to=%u hp=%u pp=%u/%u\n",
                sForcedSwitchMode ? "forced" : "voluntary",
                sForcedSwitchCount, previousSpecies, sLastActiveSpecies,
                gBattleMons[B_POSITION_PLAYER_LEFT].hp,
                gBattleMons[B_POSITION_PLAYER_LEFT].pp[0],
                gBattleMons[B_POSITION_PLAYER_LEFT].pp[1]);
        fflush(stderr);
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
     && gBattleMons[B_POSITION_PLAYER_LEFT].species != sPlayerSpeciesBeforeAi)
    {
        fprintf(stderr, "NATIVE_BATTLE ai-target-updated turn=%u species=%u->%u hpBaseline=%u\n",
                sAiTurn, sPlayerSpeciesBeforeAi,
                gBattleMons[B_POSITION_PLAYER_LEFT].species,
                gBattleMons[B_POSITION_PLAYER_LEFT].hp);
        fflush(stderr);
        sPlayerSpeciesBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].species;
        sPlayerHpBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].hp;
        sPlayerStatusBeforeAi = gBattleMons[B_POSITION_PLAYER_LEFT].status1;
    }

    u32 expectedStatus = 0;
    if (sStatusMode == 1)
        expectedStatus = STATUS1_TOXIC_POISON;
    else if (sStatusMode == 2)
        expectedStatus = STATUS1_BURN;
    else if (sStatusMode == 3)
        expectedStatus = STATUS1_PARALYSIS;
    else if (sStatusMode == 4)
        expectedStatus = STATUS1_SLEEP;
    else if (sStatusMode == 5)
        expectedStatus = STATUS1_FREEZE;

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE && sStatusMode
     && !sStatusApplied
     && ((sStatusMode == 6 && gBattleMons[B_POSITION_OPPONENT_LEFT].volatiles.confusionTimer != 0)
      || (sStatusMode != 6
       && (gBattleMons[B_POSITION_OPPONENT_LEFT].status1 & expectedStatus) != 0)))
    {
        sStatusApplied = TRUE;
        sObservedOpponentStatus = sStatusMode == 6
                                ? gBattleMons[B_POSITION_OPPONENT_LEFT].volatiles.confusionTimer
                                : gBattleMons[B_POSITION_OPPONENT_LEFT].status1;
        sOpponentHpAfterStatus = gBattleMons[B_POSITION_OPPONENT_LEFT].hp;
        fprintf(stderr, "NATIVE_BATTLE status-applied mode=%u status=%08x hp=%u\n",
                sStatusMode, sObservedOpponentStatus, sOpponentHpAfterStatus);
        fflush(stderr);
    }
    else if (sBattleTestState == BATTLE_TEST_IN_BATTLE && sStatusMode
          && sStatusApplied && !sStatusResidualObserved
          && (gBattleMons[B_POSITION_OPPONENT_LEFT].status1 & sObservedOpponentStatus) == sObservedOpponentStatus
          && gBattleMons[B_POSITION_OPPONENT_LEFT].hp < sOpponentHpAfterStatus)
    {
        fprintf(stderr, "NATIVE_BATTLE status-residual mode=%u status=%08x hp=%u->%u\n",
                sStatusMode, sObservedOpponentStatus, sOpponentHpAfterStatus,
                gBattleMons[B_POSITION_OPPONENT_LEFT].hp);
        fflush(stderr);
        sStatusResidualObserved = TRUE;
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE && sDefeatMode
     && !sDefeatObserved && gBattleOutcome == B_OUTCOME_LOST)
    {
        sDefeatObserved = TRUE;
        fprintf(stderr, "NATIVE_BATTLE complete-defeat outcome=%u switches=%u partyHp=%u/%u/%u\n",
                gBattleOutcome, sForcedSwitchCount,
                GetMonData(&gParties[B_TRAINER_PLAYER][0], MON_DATA_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][1], MON_DATA_HP),
                GetMonData(&gParties[B_TRAINER_PLAYER][2], MON_DATA_HP));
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
     && sMegaMode && !sMegaEligibleObserved
     && gBattleStruct->gimmick.usableGimmick[playerBattler] == GIMMICK_MEGA
     && CanMegaEvolve(playerBattler))
    {
        sMegaEligibleObserved = TRUE;
        sMegaBaseAttack = gBattleMons[B_POSITION_PLAYER_LEFT].attack;
        fprintf(stderr, "NATIVE_BATTLE mega-eligible species=%u item=%u attack=%u ability=%u types=%u/%u gimmick=%u\n",
                gBattleMons[B_POSITION_PLAYER_LEFT].species,
                gBattleMons[B_POSITION_PLAYER_LEFT].item,
                gBattleMons[B_POSITION_PLAYER_LEFT].attack,
                GetBattlerAbility(playerBattler),
                gBattleMons[B_POSITION_PLAYER_LEFT].types[0],
                gBattleMons[B_POSITION_PLAYER_LEFT].types[1],
                gBattleStruct->gimmick.usableGimmick[playerBattler]);
        fflush(stderr);
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && sMegaRestrictionMode && !sMegaRejectionObserved
     && gBattleStruct->gimmick.usableGimmick[playerBattler] == GIMMICK_NONE
     && !CanMegaEvolve(playerBattler))
    {
        sMegaRejectionObserved = TRUE;
        fprintf(stderr, "NATIVE_BATTLE mega-rejected species=%u item=%u ring=%u gimmick=%u\n",
                gBattleMons[B_POSITION_PLAYER_LEFT].species,
                gBattleMons[B_POSITION_PLAYER_LEFT].item,
                CheckBagHasItem(ITEM_MEGA_RING, 1),
                gBattleStruct->gimmick.usableGimmick[playerBattler]);
        fflush(stderr);
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && sMegaMode && !sMegaEvolutionObserved
     && gBattleMons[B_POSITION_PLAYER_LEFT].species == SPECIES_BLAZIKEN_MEGA)
    {
        sMegaEvolutionObserved = TRUE;
        fprintf(stderr, "NATIVE_BATTLE mega-transformed species=%u attack=%u ability=%u types=%u/%u active=%u\n",
                gBattleMons[B_POSITION_PLAYER_LEFT].species,
                gBattleMons[B_POSITION_PLAYER_LEFT].attack,
                GetBattlerAbility(playerBattler),
                gBattleMons[B_POSITION_PLAYER_LEFT].types[0],
                gBattleMons[B_POSITION_PLAYER_LEFT].types[1],
                GetActiveGimmick(playerBattler));
        fflush(stderr);
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && sMegaMode && sMegaEvolutionObserved && !sMegaMoveObserved
     && gBattleMons[B_POSITION_PLAYER_LEFT].species == SPECIES_BLAZIKEN_MEGA
     && gBattleMons[B_POSITION_PLAYER_LEFT].pp[0] + gBattleMons[B_POSITION_PLAYER_LEFT].pp[1] < sMegaInitialPp)
    {
        sMegaMoveObserved = TRUE;
        fprintf(stderr, "NATIVE_BATTLE mega-move species=%u moves=%u/%u pp=%u->%u/%u attack=%u increased=%u\n",
                gBattleMons[B_POSITION_PLAYER_LEFT].species,
                gBattleMons[B_POSITION_PLAYER_LEFT].moves[0],
                gBattleMons[B_POSITION_PLAYER_LEFT].moves[1], sMegaInitialPp,
                gBattleMons[B_POSITION_PLAYER_LEFT].pp[0],
                gBattleMons[B_POSITION_PLAYER_LEFT].pp[1],
                gBattleMons[B_POSITION_PLAYER_LEFT].attack,
                gBattleMons[B_POSITION_PLAYER_LEFT].attack > sMegaBaseAttack);
        fflush(stderr);
    }

    if (sBattleTestState == BATTLE_TEST_IN_BATTLE
     && !gMain.inBattle
     && gMain.callback2 == CB2_Overworld)
    {
        printf("NATIVE_BATTLE returned-to-overworld frame=%u map=%u,%u\n",
               frame, gSaveBlock1Ptr->location.mapGroup, gSaveBlock1Ptr->location.mapNum);
        fprintf(stderr, "NATIVE_BATTLE post-battle species=%u hp=%u maxhp=%u level=%u exp=%u money=%u pp=%u/%u status=%08x trainer=%u trainerFlag=%u aiOffense=%u switched=%u moveAfterSwitch=%u initialFainted=%u defeat=%u forcedSwitches=%u statusMode=%u statusApplied=%u residual=%u behavior=%u evolutionMode=%u evolved=%u megaMode=%u mega=%u\n",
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
                sAiOffenseObserved, sSwitchedPlayerSpecies, sMoveAfterSwitch,
                sInitialMonFainted, sDefeatObserved, sForcedSwitchCount,
                sStatusMode, sStatusApplied, sStatusResidualObserved,
                sStatusBehaviorObserved, sEvolutionMode,
                NativeBattleTest_DidObserveEvolution(), sMegaMode,
                NativeBattleTest_DidObserveMegaEvolution());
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
