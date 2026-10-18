#ifdef PORTABLE

#include <stdio.h>
#include <string.h>

#include "global.h"
#include "battle.h"
#include "battle_util.h"
#include "move.h"
#include "pokemon.h"
#include "constants/moves.h"

// Runs focused engine checks without initializing SDL. This translation unit
// uses the game's short-enum ABI; the SDL/Win32 translation unit deliberately
// does not, because those system APIs require ordinary C enum sizes.
int RunNativeFeatureTest(const char *name)
{
    static struct BattleStruct testBattleStruct;
    struct DamageContext damageContext = {0};
    s32 waterfallWithAttack;
    s32 waterfallWithSpAttack;
    s32 shadowBallWithAttack;
    s32 shadowBallWithSpAttack;

    if (strcmp(name, "physical-special") != 0)
    {
        fprintf(stderr, "Unknown feature test: %s\n", name);
        return 2;
    }

    memset(&testBattleStruct, 0, sizeof(testBattleStruct));
    memset(gBattleMons, 0, sizeof(gBattleMons));
    gBattleMons[0].level = 50;
    gBattleMons[0].attack = 200;
    gBattleMons[0].spAttack = 40;
    gBattleMons[1].defense = 100;
    gBattleMons[1].spDefense = 100;
    for (int battler = 0; battler < 2; battler++)
    {
        for (int stat = 0; stat < NUM_BATTLE_STATS; stat++)
            gBattleMons[battler].statStages[stat] = DEFAULT_STAT_STAGE;
    }

    // Link battles do not apply badge boosts, keeping this check independent
    // from save data. Both selected moves have 80 power.
    gBattleStruct = &testBattleStruct;
    gBattleStruct->dynamicMoveCategory = DAMAGE_CATEGORY_NONE;
    gBattlersCount = 2;
    gBattlerAttacker = 0;
    gBattlerTarget = 1;
    gBattleTypeFlags = BATTLE_TYPE_LINK;

    damageContext.battlerAtk = 0;
    damageContext.battlerDef = 1;
    damageContext.move = damageContext.chosenMove = damageContext.baseMove = MOVE_WATERFALL;
    damageContext.moveType = GetMoveType(MOVE_WATERFALL);
    waterfallWithAttack = CalculateMoveDamageVars(&damageContext);
    damageContext.move = damageContext.chosenMove = damageContext.baseMove = MOVE_SHADOW_BALL;
    damageContext.moveType = GetMoveType(MOVE_SHADOW_BALL);
    shadowBallWithAttack = CalculateMoveDamageVars(&damageContext);

    gBattleMons[0].attack = 40;
    gBattleMons[0].spAttack = 200;
    damageContext.move = damageContext.chosenMove = damageContext.baseMove = MOVE_WATERFALL;
    damageContext.moveType = GetMoveType(MOVE_WATERFALL);
    waterfallWithSpAttack = CalculateMoveDamageVars(&damageContext);
    damageContext.move = damageContext.chosenMove = damageContext.baseMove = MOVE_SHADOW_BALL;
    damageContext.moveType = GetMoveType(MOVE_SHADOW_BALL);
    shadowBallWithSpAttack = CalculateMoveDamageVars(&damageContext);

    printf("Waterfall category=%u attack=%d spAttack=%d\n",
           GetBattleMoveCategory(MOVE_WATERFALL), waterfallWithAttack, waterfallWithSpAttack);
    printf("Shadow Ball category=%u attack=%d spAttack=%d\n",
           GetBattleMoveCategory(MOVE_SHADOW_BALL), shadowBallWithAttack, shadowBallWithSpAttack);

    if (!IsBattleMovePhysical(MOVE_WATERFALL)
     || !IsBattleMoveSpecial(MOVE_SHADOW_BALL)
     || waterfallWithAttack <= waterfallWithSpAttack
     || shadowBallWithAttack >= shadowBallWithSpAttack)
    {
        fprintf(stderr, "Physical/special split check failed\n");
        return 1;
    }

    puts("PASS: physical/special categories select the expected battle stats");
    return 0;
}

#endif // PORTABLE
