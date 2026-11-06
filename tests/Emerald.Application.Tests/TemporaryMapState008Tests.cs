using System.Globalization;
using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class TemporaryMapState008Tests
{
    [Fact]
    public void EffectiveTemporaryRangesClearWithoutTouchingStoryScratchGraphicsOrLedgers()
    {
        var world=new WorldState("MAP_OLDALE_TOWN",13,8,Facing.Up,LegalNewGameTests.Content().Maps);
        for(int slot=1;slot<=31;slot++)world.SetFlag("FLAG_TEMP_"+slot.ToString("X",CultureInfo.InvariantCulture));
        for(int slot=0;slot<16;slot++)world.SetVar("VAR_TEMP_"+slot.ToString("X",CultureInfo.InvariantCulture),slot+1);
        foreach(string flag in new[]{"FLAG_RECEIVED_POTION_OLDALE","FLAG_TEMP_20","FLAG_TEMP_UNREVIEWED"})world.SetFlag(flag);
        world.SetFlag("FLAG_NURSE_UNION_ROOM_REMINDER");world.SetFlag("FLAG_TEMP_HIDE_FOLLOWER");
        world.SetVar("VAR_0x8000",28);world.SetVar("VAR_OBJ_GFX_ID_0",17);world.SetVar("VAR_TEMP_10",9);
        world.TryCommitItem("story:oldale-potion");world.TryCommitReward("trainer:example");
        world.ClearTemporaryFieldEventData008();
        Assert.Equal(new[]{"FLAG_RECEIVED_POTION_OLDALE","FLAG_TEMP_20","FLAG_TEMP_UNREVIEWED"},world.Flags.Order());
        Assert.Equal(3,world.Vars.Count);Assert.Equal(28,world.GetVar("VAR_0x8000"));
        Assert.Equal(17,world.GetVar("VAR_OBJ_GFX_ID_0"));Assert.Equal(9,world.GetVar("VAR_TEMP_10"));
        Assert.True(world.HasCommittedItem("story:oldale-potion"));Assert.True(world.HasCommittedReward("trainer:example"));
    }

    [Fact]
    public void StableSaveCandidateDoesNotPretendToBeANewMapEntryOrDiscardSavedTemporaryState()
    {
        var s=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(s);
        // Use an independent stable diagnostic candidate to represent an event
        // flag already saved in V2; loading must preserve those recorded bytes.
        var domain=s.CaptureGameSave();
        domain=domain with{World=domain.World with{Flags=domain.World.Flags.Append("FLAG_TEMP_1").Order(StringComparer.Ordinal).ToArray(),
            Variables=new(domain.World.Variables){{"VAR_TEMP_1",7}}}};
        var copy=s.CreateGameSaveCandidate(domain,s.GameState.PlayerIdentity,s.CaptureCampaignState(),
            s.CaptureCampaignServices005(),s.GameState.CampaignServices005!.Acquisition006!.Capture());
        Assert.Contains("FLAG_TEMP_1",copy.WorldSnapshot.Flags);Assert.Equal(7,copy.WorldSnapshot.Vars["VAR_TEMP_1"]);
        Assert.Equal(s.GameState.RandomState,copy.GameState.RandomState);
        Assert.Equal(JsonSerializer.Serialize(domain),JsonSerializer.Serialize(copy.CaptureGameSave()));
    }
}
