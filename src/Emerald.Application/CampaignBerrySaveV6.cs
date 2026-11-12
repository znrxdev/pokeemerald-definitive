using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed record CampaignStateV2(string RngContract,WorldScenePersistentStateV2 Scene,CampaignClockStateV2 Clock,
    SavedItemV1[] PcItems,uint?[] PartyOriginalTrainerIds);
internal sealed record GameSaveStateV6Berries(GameSaveStateV1 Domain,PlayerTrainerIdentity001 PlayerIdentity,
    CampaignStateV2 Campaign,CampaignServicesState005? Services,CampaignAcquisitionCheckpoint006? Acquisition,
    InventoryStack008[]? BagStacks);
internal sealed record GameSaveV6Berries(string Format,int SchemaVersion,string Compatibility,GameSaveStateV6Berries State,string IntegritySha256);

internal static class CampaignBerrySaveCodec002
{
    internal const string Compatibility="canonical-domain-v6-campaign-berries-rtc-v1";
    internal static byte[] Encode(TraversalSession session)
    {
        var payload=Capture(session);
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV6Berries(GameSaveJson.Format,6,Compatibility,payload,Digest(payload)),GameSaveJson.Options);
    }
    internal static GameSaveStateV6Berries Capture(TraversalSession session)
    {
        if(session.SaveBlockedReason is {} reason) throw new InvalidOperationException(reason);
        var clock=session.Events?.ClockState??throw new InvalidDataException("Campaign clock absent.");
        // Sample once: update plots and RNG before capturing the Domain. The
        // same sample anchors the scene, RNG and clock snapshot coherently.
        var sampled=clock.Capture002(); session.ProcessBerryTime002(sampled);
        var campaign=session.CaptureCampaignStateV2(sampled with{LastBerryUpdateMinute=clock.LastBerryUpdateMinute002});
        var payload=new GameSaveStateV6Berries(session.CaptureGameSave(),
            session.GameState.PlayerIdentity??throw new InvalidDataException("Campaign identity absent."),campaign,
            session.GameState.CampaignServices005 is {} services?session.CaptureCampaignServices005() with{Walda=services.Walda}:null,
            session.GameState.CampaignServices005?.Acquisition006?.Capture(),
            session.GameState.Inventory.UsesSourcePockets133?session.GameState.Inventory.StackSnapshot008().ToArray():null);
        Validate(payload);
        return payload;
    }
    internal static DecodedGameSave001 Decode(byte[] bytes,JsonElement root)
    {
        var state=root.GetProperty("state");
        ValidateShape(state);
        var value=JsonSerializer.Deserialize<GameSaveV6Berries>(bytes,GameSaveJson.Options);
        if(value?.State is not {} payload || value.IntegritySha256!=Digest(payload))
            throw new InvalidDataException("Missing or invalid V6 berry/RTC payload.");
        Validate(payload);
        return new(payload.Domain,payload.PlayerIdentity,6,Services:payload.Services,Acquisition:payload.Acquisition)
        {BagStacks008=payload.BagStacks,CampaignBerries002=payload.Campaign};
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
        ValidateCampaign(payload.Campaign,payload.Domain);
        if(payload.Services is {} services)
        {
            CampaignServicesSaveCodec.ValidateWalda(services,payload.PlayerIdentity);
            if(payload.BagStacks is {} ordered && !ordered.Select(s=>(ushort)s.Item).Distinct().SequenceEqual(services.BagOrder))
                throw new InvalidDataException("Physical BAG order differs from campaign services.");
        }
        if((payload.Domain.Inventory.SourcePocketProfile is not null)!=(payload.BagStacks is not null))
            throw new InvalidDataException("V6 source BAG requires its exact physical piles.");
        if(payload.Acquisition is {} history)
        {
            if(payload.Services is null) throw new InvalidDataException("Acquisition requires its services owner.");
            _=CampaignAcquisitionState006.FromCheckpoint(history,payload.Domain.World.Flags.Contains("FLAG_SYS_POKEDEX_GET"));
        }
    }
    internal static void ValidateCampaign(CampaignStateV2 state,GameSaveStateV1 domain)
    {
        if(state is not {Scene:not null,Clock:not null}) throw new InvalidDataException("Campaign scene/clock missing.");
        WorldClock.Validate002(state.Clock);
        if(state.Scene.BerryPlots is not {Length:SourceBerryCatalog002.PlotCount}) throw new InvalidDataException("V6 requires 128 indexed plots.");
        foreach(var plot in state.Scene.BerryPlots) BerryGrowthRules002.Validate(plot);
        int minute=(int)((WorldClock.Minute002(state.Clock.AbsoluteSeconds)%1440+1440)%1440);
        // Existing RNG/PC/identity invariants are shared, not copied into a
        // second validator. No legacy berry representation is serialized.
        CampaignSaveCodec.Validate(new(state.RngContract,
            new(state.Scene.FreshCampaign,state.Scene.DynamicWarp,state.Scene.Respawn,state.Scene.SourceGraphics,[],state.Scene.InitialBerryTimeOfDay,state.Scene.SavedMusic,state.Scene.SourceMetatiles),
            new(state.Clock.Configured,minute),state.PcItems,state.PartyOriginalTrainerIds),domain);
    }
    private static string Digest(GameSaveStateV6Berries state)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,GameSaveJson.Options)));
}

public sealed partial class TraversalSession
{
    public IReadOnlyList<BerryTreeState002> BerryPlots002=>_world.BerryPlots002;
    public CampaignStateV2 CaptureCampaignStateV2()=>CaptureCampaignStateV2(Events?.ClockState.Capture002()
        ??throw new InvalidOperationException("Campaign clock missing."));
    internal CampaignStateV2 CaptureCampaignStateV2(CampaignClockStateV2 clock)
    {
        if(!IsCampaign) throw new InvalidOperationException("Not a campaign session.");
        if(SaveBlockedReason is {} reason) throw new InvalidOperationException(reason);
        return new(NewGameSessionFactory.RngContract,_world.CaptureSceneStateV2(),clock,
            GameState.PcItems001.Snapshot().Select(i=>new SavedItemV1((ushort)i.Item,i.Quantity)).ToArray(),
            Party.Slots.Select(p=>p?.OriginalTrainerId).ToArray());
    }
    private void RestoreCampaignStateV2(CampaignStateV2 saved,GameSaveStateV1 domain,long? lastBerryUpdateSeconds002)
    {
        CampaignBerrySaveCodec002.ValidateCampaign(saved,domain); _world.RestoreSceneStateV2(saved.Scene);
        GameState.PcItems001.RestoreInPlace(saved.PcItems.Select(i=>new PcItemStack001((ItemId)i.Id,i.Count)));
        (Events?.ClockState??throw new InvalidDataException("Campaign clock service missing.")).Restore002(saved.Clock,lastBerryUpdateSeconds002);
        for(int i=0;i<PartyState.MaxPartySize;i++) if(Party.Slots[i] is not null)
            Party.UpdateSlot(i,p=>p with{OriginalTrainerId=saved.PartyOriginalTrainerIds[i]});
    }
}
