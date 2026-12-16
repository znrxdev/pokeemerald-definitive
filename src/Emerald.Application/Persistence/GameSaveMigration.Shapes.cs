using System.Text.Json;
using Emerald.Core;

namespace Emerald.Application;

internal static partial class GameSaveMigration
{
    private static void ValidateDomainShape(JsonElement state)
    {
        GameSaveJson.Shape(state, "party activeSlot inventory money worldRandom world actors");
        GameSaveJson.Shape(state.GetProperty("worldRandom"), "a b c counter stream");
        var inventory = state.GetProperty("inventory");
        GameSaveJson.Shape(inventory, "distinctItemCapacity sourcePocketProfile items");
        foreach (var item in inventory.GetProperty("items").EnumerateArray())
            GameSaveJson.Shape(item, "id count");
        foreach (var mon in state.GetProperty("party").EnumerateArray())
        {
            if (mon.ValueKind == JsonValueKind.Null)
                continue;
            ValidatePokemonShape(mon);
        }
        var world = state.GetProperty("world");
        GameSaveJson.Shape(world, "map x y facing elevation playerName playerGender variables flags rewardLedger itemLedger consumedItems consumedTriggers removedObjects dynamicObjects metatiles sourceObjectsActive interiorWarpsEnabled historicalRoute101Gate playerHidden");
        foreach (var obj in world.GetProperty("dynamicObjects").EnumerateArray())
            GameSaveJson.Shape(obj, "localId map x y visible");
        foreach (var tile in world.GetProperty("metatiles").EnumerateArray())
            GameSaveJson.Shape(tile, "x y name collision");
        var actors = state.GetProperty("actors");
        GameSaveJson.Shape(actors, "active positions movementTypes removed");
        foreach (var actor in actors.GetProperty("active").EnumerateArray())
            GameSaveJson.Shape(actor, "key x y facing movementType cycle acceptedMoves");
        foreach (var actor in actors.GetProperty("positions").EnumerateArray())
            GameSaveJson.Shape(actor, "key x y");
        foreach (var actor in actors.GetProperty("movementTypes").EnumerateArray())
            GameSaveJson.Shape(actor, "key movementType");
    }

    private static void ValidatePokemonShape(JsonElement mon)
    {
        GameSaveJson.Shape(mon, "personality species level experience nature iVs eVs abilityId hp moves status toxicCounter sleepTurns nickname heldItem pokerus");
        foreach (var move in mon.GetProperty("moves").EnumerateArray())
            GameSaveJson.Shape(move, "id pp maxPp");
    }

    private static void ValidateOpeningShape(JsonElement campaign)
    {
        GameSaveJson.Shape(campaign, "rngContract scene clock pcItems partyOriginalTrainerIds");
        GameSaveJson.Shape(campaign.GetProperty("clock"), "configured minutesOfDay");
        GameSaveJson.Shape(campaign.GetProperty("scene"), "freshCampaign dynamicWarp respawn sourceGraphics berryTrees berryTimeOriginMinutes savedMusic sourceMetatiles");
        foreach (var item in campaign.GetProperty("pcItems").EnumerateArray())
            GameSaveJson.Shape(item, "id count");
    }

    private static void ValidateServicesShape(JsonElement services, bool walda)
    {
        const string serviceKeys = "partyOrigins bagOrder currentBox boxNames wallpapers boxPokemon";
        GameSaveJson.Shape(services, walda ? serviceKeys + " walda" : serviceKeys);
        if (walda)
            GameSaveJson.Shape(services.GetProperty("walda"), "phrase unlocked pattern icon background foreground");
        foreach (var origin in services.GetProperty("partyOrigins").EnumerateArray())
            ValidateOriginShape(origin);
        foreach (var entry in services.GetProperty("boxPokemon").EnumerateArray())
        {
            GameSaveJson.Shape(entry, "box position pokemon originalTrainerId origin");
            ValidatePokemonShape(entry.GetProperty("pokemon"));
            ValidateOriginShape(entry.GetProperty("origin"));
        }
    }

    private static void ValidateOriginShape(JsonElement origin)
    {
        if (origin.ValueKind == JsonValueKind.Null)
            return;
        GameSaveJson.Shape(origin, "trainerName trainerGender metLevel metLocationId metGameVersion ballId friendship markings ribbonCount isEgg shinyModifier");
    }

    private static void ValidateTimelineShape(JsonElement state)
    {
        GameSaveJson.Shape(state, "domain playerIdentity campaign services acquisition bagStacks");
        ValidateDomainShape(state.GetProperty("domain"));
        GameSaveJson.Shape(state.GetProperty("playerIdentity"), "originalTrainerId");
        var campaign = state.GetProperty("campaign");
        GameSaveJson.Shape(campaign, "rngContract scene clock pcItems partyOriginalTrainerIds");
        GameSaveJson.Shape(campaign.GetProperty("clock"), "configured absoluteSeconds hostUtcSeconds lastBerryUpdateMinute");
        var scene = campaign.GetProperty("scene");
        GameSaveJson.Shape(scene, "freshCampaign dynamicWarp respawn sourceGraphics berryPlots initialBerryTimeOfDay savedMusic sourceMetatiles");
        foreach (var plot in scene.GetProperty("berryPlots").EnumerateArray())
            GameSaveJson.Shape(plot, "berry stage minutesUntilNextStage yield watered regrowthCount stopGrowth moisture moistureClock");
        if (scene.GetProperty("dynamicWarp") is var warp && warp.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(warp, "map x y");
        foreach (var tile in scene.GetProperty("sourceMetatiles").EnumerateArray())
        {
            GameSaveJson.Shape(tile, "position metatileId collision");
            GameSaveJson.Shape(tile.GetProperty("position"), "map x y");
        }
        foreach (var item in campaign.GetProperty("pcItems").EnumerateArray())
            GameSaveJson.Shape(item, "id count");
        var services = state.GetProperty("services");
        if (services.ValueKind != JsonValueKind.Null)
            ValidateServicesShape(services, true);
        var acquisition = state.GetProperty("acquisition");
        if (acquisition.ValueKind != JsonValueKind.Null)
            ValidateAcquisitionShape(acquisition);
        var stacks = state.GetProperty("bagStacks");
        if (stacks.ValueKind != JsonValueKind.Null)
            ValidateStacks(stacks);
    }

    private static void ValidateAcquisitionShape(JsonElement acquisition)
    {
        GameSaveJson.Shape(acquisition, "pokedex gcnLinkFlags");
        var dex = acquisition.GetProperty("pokedex");
        if (dex.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(dex, "obtained seen caught");
    }

    private static void ValidateStacks(JsonElement stacks)
    {
        foreach (var stack in stacks.EnumerateArray())
            GameSaveJson.Shape(stack, "item quantity");
    }

    private static void ValidateMailRows(JsonElement rows, int count)
    {
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() != count)
            throw new InvalidDataException("Invalid written mail slot count.");
        foreach (var row in rows.EnumerateArray())
            if (row.ValueKind != JsonValueKind.Null)
                GameSaveJson.Shape(row, "item species author authorTrainerId words");
    }

    private static void ValidateTelevisionShape(JsonElement television)
    {
        GameSaveJson.Shape(television, "contract shows");
        foreach (var show in television.GetProperty("shows").EnumerateArray())
        {
            if (show.ValueKind == JsonValueKind.Null)
                continue;
            GameSaveJson.Shape(show, "kind trainerId playerName language masters numberOne caught failed shopping");
            ValidateOptional(show, "masters", "caught caughtSpecies steps playerSpecies location");
            ValidateOptional(show, "numberOne", "action count");
            ValidateOptional(show, "caught", "species nickname ball ballsUsed nicknameLanguage");
            ValidateOptional(show, "failed", "playerSpecies opponentSpecies ballsUsed outcome location");
            ValidateOptional(show, "shopping", "location priceReduced purchases");
            var shopping = show.GetProperty("shopping");
            if (shopping.ValueKind == JsonValueKind.Null)
                continue;
            foreach (var purchase in shopping.GetProperty("purchases").EnumerateArray())
                GameSaveJson.Shape(purchase, "item quantity");
        }
    }

    private static void ValidateOptional(JsonElement parent, string property, string keys)
    {
        var value = parent.GetProperty(property);
        if (value.ValueKind != JsonValueKind.Null)
            GameSaveJson.Shape(value, keys);
    }
}
