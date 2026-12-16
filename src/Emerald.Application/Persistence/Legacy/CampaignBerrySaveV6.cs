using System.Text.Json;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed record GameSaveStateV6Berries(SavedDomain Domain,PlayerTrainerIdentity PlayerIdentity,
    CampaignTimeline Campaign,CampaignServicesState? Services,CampaignAcquisitionCheckpoint? Acquisition,
    InventoryStack[]? BagStacks);
internal sealed record GameSaveV6Berries(string Format,int SchemaVersion,string Compatibility,GameSaveStateV6Berries State,string IntegritySha256);

internal static class CampaignBerrySaveCodec
{
    internal const string Compatibility="canonical-domain-v6-campaign-berries-rtc-v1";
    internal static LegacySaveParts Decode(byte[] bytes,JsonElement root)
    {
        var state=root.GetProperty("state");
        ValidateShape(state);
        var value=JsonSerializer.Deserialize<GameSaveV6Berries>(bytes,GameSaveJson.Options);
        if(value?.State is not {} payload || value.IntegritySha256!=GameSaveJson.Digest(payload))
            throw new InvalidDataException("Missing or invalid V6 berry/RTC payload.");
        Validate(payload);
        return new(payload.Domain,payload.PlayerIdentity,6,Services:payload.Services,Acquisition:payload.Acquisition)
        {BagStacks=payload.BagStacks,CampaignBerries=payload.Campaign};
    }
    internal static void ValidateShape(JsonElement state)
    {
        GameSaveJson.Shape(state,"domain playerIdentity campaign services acquisition bagStacks");
        GameSaveJson.ValidateShape(state.GetProperty("domain"));
        GameSaveJson.Shape(state.GetProperty("playerIdentity"),"originalTrainerId");
        var campaign=state.GetProperty("campaign");
        GameSaveJson.Shape(campaign,"rngContract scene clock pcItems partyOriginalTrainerIds");
        GameSaveJson.Shape(campaign.GetProperty("clock"),"configured absoluteSeconds hostUtcSeconds lastBerryUpdateMinute");
        var scene=campaign.GetProperty("scene");
        GameSaveJson.Shape(scene,"freshCampaign dynamicWarp respawn sourceGraphics berryPlots initialBerryTimeOfDay savedMusic sourceMetatiles");
        foreach(var plot in scene.GetProperty("berryPlots").EnumerateArray())
            GameSaveJson.Shape(plot,"berry stage minutesUntilNextStage yield watered regrowthCount stopGrowth moisture moistureClock");
        if(scene.GetProperty("dynamicWarp") is var warp && warp.ValueKind!=JsonValueKind.Null) GameSaveJson.Shape(warp,"map x y");
        foreach(var tile in scene.GetProperty("sourceMetatiles").EnumerateArray())
        { GameSaveJson.Shape(tile,"position metatileId collision"); GameSaveJson.Shape(tile.GetProperty("position"),"map x y"); }
        foreach(var item in campaign.GetProperty("pcItems").EnumerateArray()) GameSaveJson.Shape(item,"id count");
        var services=state.GetProperty("services");
        if(services.ValueKind!=JsonValueKind.Null) CampaignServicesSaveCodec.ValidateServicesShape(services,true);
        var acquisition=state.GetProperty("acquisition");
        if(acquisition.ValueKind!=JsonValueKind.Null)
        {
            GameSaveJson.Shape(acquisition,"pokedex gcnLinkFlags");
            var dex=acquisition.GetProperty("pokedex");
            if(dex.ValueKind!=JsonValueKind.Null) GameSaveJson.Shape(dex,"obtained seen caught");
        }
        var stacks=state.GetProperty("bagStacks");
        if(stacks.ValueKind!=JsonValueKind.Null)
            foreach(var stack in stacks.EnumerateArray()) GameSaveJson.Shape(stack,"item quantity");
    }
    internal static void Validate(GameSaveStateV6Berries payload)
    {
        if(payload is not {Domain:{World:{Flags:not null},Inventory:not null},PlayerIdentity:not null,Campaign:not null}) throw new InvalidDataException("Incomplete V6 campaign.");
        GameSaveValidation.ValidateCampaign(payload.Campaign,payload.Domain);
        if(payload.Services is {} services)
        {
            GameSaveValidation.ValidateWalda(services,payload.PlayerIdentity);
            if(payload.BagStacks is {} ordered && !ordered.Select(s=>(ushort)s.Item).Distinct().SequenceEqual(services.BagOrder))
                throw new InvalidDataException("Physical BAG order differs from campaign services.");
        }
        if((payload.Domain.Inventory.SourcePocketProfile is not null)!=(payload.BagStacks is not null))
            throw new InvalidDataException("V6 source BAG requires its exact physical piles.");
        if(payload.Acquisition is {} history)
        {
            if(payload.Services is null) throw new InvalidDataException("Acquisition requires its services owner.");
            _=CampaignAcquisitionState.FromCheckpoint(history,payload.Domain.World.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
        }
    }
}
