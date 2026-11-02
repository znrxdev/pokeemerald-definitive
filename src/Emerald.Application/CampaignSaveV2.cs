using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Core;
using Emerald.World;
namespace Emerald.Application;

public sealed record CampaignClockStateV1(bool Configured,int MinutesOfDay);
public sealed record CampaignStateV1(string RngContract,WorldScenePersistentState Scene,CampaignClockStateV1 Clock,
    SavedItemV1[] PcItems,uint?[] PartyOriginalTrainerIds);
public sealed record GameSaveStateV2Campaign(GameSaveStateV1 Domain,PlayerTrainerIdentity001 PlayerIdentity,CampaignStateV1 Campaign);
public sealed record GameSaveV2Campaign(string Format,int SchemaVersion,string Compatibility,GameSaveStateV2Campaign State,string IntegritySha256);

internal static class CampaignSaveCodec
{
    internal const string Compatibility="canonical-domain-v2-campaign-start-v1";
    internal static byte[] Encode(TraversalSession session,GameSaveStateV1 domain)
    {
        var payload=new GameSaveStateV2Campaign(domain,session.GameState.PlayerIdentity??throw new InvalidDataException("Campaign requires OTID."),session.CaptureCampaignState()!);
        string hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(payload,GameSaveJson.Options)));
        return JsonSerializer.SerializeToUtf8Bytes(new GameSaveV2Campaign(GameSaveJson.Format,2,Compatibility,payload,hash),GameSaveJson.Options);
    }
    internal static DecodedGameSave001 Decode(byte[] bytes,JsonElement root)
    {
        var state=root.GetProperty("state");GameSaveJson.Shape(state,"domain playerIdentity campaign");GameSaveJson.ValidateShape(state.GetProperty("domain"));
        GameSaveJson.Shape(state.GetProperty("playerIdentity"),"originalTrainerId");
        var c=state.GetProperty("campaign");GameSaveJson.Shape(c,"rngContract scene clock pcItems partyOriginalTrainerIds");
        GameSaveJson.Shape(c.GetProperty("clock"),"configured minutesOfDay");
        GameSaveJson.Shape(c.GetProperty("scene"),"freshCampaign dynamicWarp respawn sourceGraphics berryTrees berryTimeOriginMinutes savedMusic sourceMetatiles");
        foreach(var i in c.GetProperty("pcItems").EnumerateArray())GameSaveJson.Shape(i,"id count");
        var value=JsonSerializer.Deserialize<GameSaveV2Campaign>(bytes,GameSaveJson.Options)??throw new InvalidDataException("Empty campaign save.");
        if(value.State?.PlayerIdentity is null||value.State.Campaign is null)throw new InvalidDataException("Missing campaign identity/state.");
        string hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value.State,GameSaveJson.Options)));
        if(hash!=value.IntegritySha256)throw new InvalidDataException("Campaign save integrity mismatch.");
        Validate(value.State.Campaign,value.State.Domain);
        return new(value.State.Domain,value.State.PlayerIdentity,2,value.State.Campaign);
    }
    internal static void Validate(CampaignStateV1 c,GameSaveStateV1 domain)
    {
        if(domain.Party is not{Length:PartyState.MaxPartySize}||c.RngContract!=NewGameSessionFactory.RngContract||c.Clock is null||c.Clock.MinutesOfDay is <0 or >=1440||c.Scene is null||c.PcItems is null||c.PartyOriginalTrainerIds is not{Length:PartyState.MaxPartySize})throw new InvalidDataException("Incompatible campaign state/clock/RNG.");
        // First milestone exposes the original initial PC Potion but no PC withdrawal UI yet.
        if(c.PcItems.Length!=1||c.PcItems[0] is not{Id:(ushort)ItemId.Potion,Count:1})throw new InvalidDataException("Unreviewed campaign PC inventory.");
        for(int i=0;i<PartyState.MaxPartySize;i++)if(domain.Party[i] is null&&c.PartyOriginalTrainerIds[i] is not null)throw new InvalidDataException("OTID assigned to an empty slot.");
    }
}

public sealed partial class TraversalSession
{
    public bool IsCampaign => _world.IsFreshNewGame;
    public CampaignStateV1? CaptureCampaignState()
    {
        if(!IsCampaign)return null;
        if(SaveBlockedReason is {} reason)throw new InvalidOperationException(reason);
        var clock=Events?.ClockState??throw new InvalidOperationException("Campaign clock service missing.");
        return new(NewGameSessionFactory.RngContract,_world.CaptureSceneState(),new(clock.Configured,clock.MinutesOfDay),
            [new((ushort)ItemId.Potion,1)],Party.Slots.Select(p=>p?.OriginalTrainerId).ToArray());
    }
    private void RestoreCampaignState(CampaignStateV1 campaign,GameSaveStateV1 domain)
    {
        CampaignSaveCodec.Validate(campaign,domain);_world.RestoreSceneState(campaign.Scene);
        var clock=Events?.ClockState??throw new InvalidDataException("Campaign scene capabilities absent.");
        clock.Restore(campaign.Clock);
        for(int i=0;i<PartyState.MaxPartySize;i++)if(Party.Slots[i] is {} p)Party.UpdateSlot(i,m=>m with{OriginalTrainerId=campaign.PartyOriginalTrainerIds[i]});
    }
}
