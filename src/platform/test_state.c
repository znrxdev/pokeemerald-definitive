#ifdef PORTABLE
#include <stdio.h>
#include "global.h"
#include "global.fieldmap.h"
#include "fieldmap.h"
#include "main.h"
#include "m4a.h"
#include "overworld.h"
#include "palette.h"
#include "pokemon.h"
#include "script.h"
#include "event_data.h"
#include "item.h"
#include "money.h"
#include "constants/flags.h"
#include "constants/opponents.h"
#include "constants/songs.h"
#include "platform/test_state.h"

// The song the BGM player is playing, or -1
static int GetBgmSong(void)
{
    if (gMPlayInfo_BGM.songHeader == NULL || (gMPlayInfo_BGM.status & MUSICPLAYER_STATUS_PAUSE)
     || !(gMPlayInfo_BGM.status & MUSICPLAYER_STATUS_TRACK))
        return -1;
    // PH_NURSE_SOLO is the last song in the table
    for (int i = 0; i <= PH_NURSE_SOLO; i++)
    {
        if (gSongTable[i].header == gMPlayInfo_BGM.songHeader)
            return i;
    }
    return -1;
}

// What the headless tests' driver needs to know to play: where the player is,
// whether they can move, and what's going on, as one line of JSON
void WriteTestState(FILE *file, u32 frame)
{
    const struct ObjectEvent *player = &gObjectEvents[gPlayerAvatar.objectEventId];
    bool32 first = TRUE;
    // There's no save block until a game is started or continued
    s8 mapGroup = gSaveBlock1Ptr != NULL ? gSaveBlock1Ptr->location.mapGroup : -1;
    s8 mapNum = gSaveBlock1Ptr != NULL ? gSaveBlock1Ptr->location.mapNum : -1;

    fprintf(file, "{\"frame\": %u, \"map\": [%d, %d], \"pos\": [%d, %d], \"facing\": %d, \"moving\": %d, "
                  "\"overworld\": %d, \"locked\": %d, \"script\": %d, \"battle\": %d, \"fade\": %d, \"bgm\": %d, \"objects\": [",
            frame, mapGroup, mapNum,
            player->currentCoords.x - MAP_OFFSET, player->currentCoords.y - MAP_OFFSET, player->facingDirection,
            gPlayerAvatar.tileTransitionState, gMain.callback2 == CB2_Overworld, ArePlayerFieldControlsLocked(),
            ScriptContext_IsEnabled(), gMain.inBattle, gPaletteFade.active, GetBgmSong());

    // Where the other people and things are, since they block the way
    for (int i = 0; i < OBJECT_EVENTS_COUNT; i++)
    {
        const struct ObjectEvent *object = &gObjectEvents[i];

        if (!object->active || object->isPlayer || object->invisible)
            continue;
        fprintf(file, "%s[%d, %d]", first ? "" : ", ", object->currentCoords.x - MAP_OFFSET,
                object->currentCoords.y - MAP_OFFSET);
        first = FALSE;
    }
    fprintf(file, "]}\n");
    fflush(file);
}

#ifdef NATIVE_BATTLE_TEST
static void WritePocket(FILE *file, enum Pocket pocket, u32 count)
{
    bool32 first = TRUE;

    fputc('[', file);
    for (u32 i = 0; i < count; i++)
    {
        struct ItemSlot slot = GetBagItemIdAndQuantity(pocket, i);

        if (slot.itemId == ITEM_NONE || slot.quantity == 0)
            continue;
        fprintf(file, "%s{\"item\":%u,\"quantity\":%u}", first ? "" : ",",
                slot.itemId, slot.quantity);
        first = FALSE;
    }
    fputc(']', file);
}

void WriteSaveInspection(FILE *file, u32 frame)
{
    fprintf(file, "{\"frame\":%u,\"map\":[%u,%u],\"pos\":[%d,%d],\"money\":%u,\"party\":[",
            frame, gSaveBlock1Ptr->location.mapGroup, gSaveBlock1Ptr->location.mapNum,
            gSaveBlock1Ptr->pos.x, gSaveBlock1Ptr->pos.y, GetMoney(&gSaveBlock1Ptr->money));

    for (u32 i = 0; i < gSaveBlock1Ptr->playerPartyCount && i < PARTY_SIZE; i++)
    {
        struct Pokemon *mon = &gSaveBlock1Ptr->playerParty[i];
        fprintf(file, "%s{\"species\":%u,\"level\":%u,\"hp\":%u,\"maxHp\":%u,\"status\":%u,\"exp\":%u,\"heldItem\":%u,\"moves\":[%u,%u,%u,%u],\"pp\":[%u,%u,%u,%u]}",
                i == 0 ? "" : ",",
                GetMonData(mon, MON_DATA_SPECIES), GetMonData(mon, MON_DATA_LEVEL),
                GetMonData(mon, MON_DATA_HP), GetMonData(mon, MON_DATA_MAX_HP),
                GetMonData(mon, MON_DATA_STATUS), GetMonData(mon, MON_DATA_EXP),
                GetMonData(mon, MON_DATA_HELD_ITEM),
                GetMonData(mon, MON_DATA_MOVE1), GetMonData(mon, MON_DATA_MOVE2),
                GetMonData(mon, MON_DATA_MOVE3), GetMonData(mon, MON_DATA_MOVE4),
                GetMonData(mon, MON_DATA_PP1), GetMonData(mon, MON_DATA_PP2),
                GetMonData(mon, MON_DATA_PP3), GetMonData(mon, MON_DATA_PP4));
    }

    fprintf(file, "],\"inventory\":{\"items\":");
    WritePocket(file, POCKET_ITEMS, BAG_ITEMS_COUNT);
    fprintf(file, ",\"keyItems\":");
    WritePocket(file, POCKET_KEY_ITEMS, BAG_KEYITEMS_COUNT);
    fprintf(file, ",\"balls\":");
    WritePocket(file, POCKET_POKE_BALLS, BAG_POKEBALLS_COUNT);
    fprintf(file, ",\"tmhm\":");
    WritePocket(file, POCKET_TM_HM, BAG_TMHM_COUNT);
    fprintf(file, ",\"berries\":");
    WritePocket(file, POCKET_BERRIES, BAG_BERRIES_COUNT);
    fprintf(file, "},\"flags\":{\"pokedex\":%u,\"badge1\":%u,\"badge8\":%u,\"trainerCalvin\":%u}}\n",
            FlagGet(FLAG_SYS_POKEDEX_GET), FlagGet(FLAG_BADGE01_GET), FlagGet(FLAG_BADGE08_GET),
            FlagGet(TRAINER_FLAGS_START + TRAINER_CALVIN_1));
    fflush(file);
}
#endif // NATIVE_BATTLE_TEST
#endif // PORTABLE

