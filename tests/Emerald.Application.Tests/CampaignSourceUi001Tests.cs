using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignSourceUi001Tests
{
    [Fact]public void SourceHpGeometryAndOddThresholdsUseIndependentVectors()
    {
        Assert.Equal(new[]{0,1,24,47,48},new ushort[]{0,1,50,99,100}.Select(h=>CampaignSourceUi001.HpPixels(h,100)));
        Assert.Equal(new[]{2,2,1,1,0},new ushort[]{0,1,2,4,5}.Select(h=>CampaignSourceUi001.HpColor(h,9)));
        Assert.Throws<ArgumentOutOfRangeException>(()=>CampaignSourceUi001.HpPixels(1,0));
    }
    [Fact]public void SourceIconCallbacksIncludeDelayAndJumpTicks()
    {
        long[] ticks=[0,6,7,13,14,15];int[] frames=[0,0,1,1,1,0];
        Assert.Equal(frames,ticks.Select(t=>CampaignSourceUi001.PartyIcon(20,20,true,0,t).Frame));
        Assert.Equal(new[]{0,0,0},new long[]{0,29,30}.Select(t=>CampaignSourceUi001.PartyIcon(0,20,true,0,t).Frame));
        Assert.Equal(-3,CampaignSourceUi001.PartyIcon(0,20,true,0,29).Y);Assert.Equal(1,CampaignSourceUi001.PartyIcon(0,20,true,0,30).Y);
        Assert.Equal(-4,CampaignSourceUi001.PartyIcon(20,20,false,1,0).X);
    }
    [Fact]public void SourceLongListKeepsMiddleScrollAnchorAndClampsBothEnds()
    {
        int selected=0,scroll=0;var down=new List<(int,int)>();
        for(int i=0;i<12;i++){(selected,scroll)=CampaignSourceUi001.BagListStep(selected,scroll,11,true);down.Add((selected,scroll));}
        Assert.Equal(new[]{(1,0),(2,0),(3,0),(4,0),(5,1),(6,2),(7,3),(8,3),(9,3),(10,3),(10,3),(10,3)},down);
        var up=new List<(int,int)>();for(int i=0;i<11;i++){(selected,scroll)=CampaignSourceUi001.BagListStep(selected,scroll,11,false);up.Add((selected,scroll));}
        Assert.Equal(new[]{(9,3),(8,3),(7,3),(6,3),(5,2),(4,1),(3,0),(2,0),(1,0),(0,0),(0,0)},up);
    }
    private static void Press(CampaignMenuSession001 menu,CampaignMenuCommand001 command)=>Assert.True(menu.Handle(menu.Snapshot.Revision,command));
    private static ApplicationGameState State(bool party)
    {
        var state=ApplicationGameState.Empty(13);state.Inventory.TryAdd(ItemId.Potion,1);state.Inventory.TryAdd(ItemId.Antidote,2);
        if(party){var random=new Sfc32Random(1);state.Party.Add(CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref random));state.Party.SelectActive(0);}
        return state;
    }
    [Fact]public void TypedBagViewRetainsPocketCursorAndUsesActualQuantitiesWithoutMutation()
    {
        var s=State(false);var before=JsonSerializer.Serialize(s.Inventory.Snapshot());var rng=s.RandomState;
        var m=new CampaignMenuSession001(s,()=>false,PlayerAvatar.May);m.OpenField();Press(m,CampaignMenuCommand001.Confirm);
        Assert.Equal(PlayerAvatar.May,m.Snapshot.Avatar);Assert.Equal(2,m.Snapshot.Items[1].Quantity);
        Press(m,CampaignMenuCommand001.Up);Assert.Equal(0,m.Snapshot.Selection);
        Press(m,CampaignMenuCommand001.Down);Assert.Equal(1,m.Snapshot.Selection);
        Press(m,CampaignMenuCommand001.Right);Assert.Empty(m.Snapshot.Items);Press(m,CampaignMenuCommand001.Left);Assert.Equal(1,m.Snapshot.Selection);
        Press(m,CampaignMenuCommand001.Confirm);Press(m,CampaignMenuCommand001.Down);Assert.Equal("TOSS",m.Snapshot.Entries[m.Snapshot.Selection]);
        Press(m,CampaignMenuCommand001.Right);Assert.Equal("CANCEL",m.Snapshot.Entries[m.Snapshot.Selection]);
        Press(m,CampaignMenuCommand001.Cancel);Assert.Equal(1,m.Snapshot.Selection);
        Assert.Equal(before,JsonSerializer.Serialize(s.Inventory.Snapshot()));Assert.Equal(rng,s.RandomState);
    }
    [Theory][InlineData(false)][InlineData(true)]public void EmptyPartyUseAndGiveReturnTheSourceNoPokemonMessage(bool give)
    {
        var s=State(false);var m=new CampaignMenuSession001(s,()=>false);m.OpenField();Press(m,CampaignMenuCommand001.Confirm);Press(m,CampaignMenuCommand001.Confirm);
        if(give)Press(m,CampaignMenuCommand001.Right);Press(m,CampaignMenuCommand001.Confirm);
        Assert.Equal("Notice",m.Page);Assert.Contains("There is no\nPOKéMON.",m.Snapshot.Details);Assert.Equal(0,s.Party.Count);Assert.Equal(1,s.Inventory.Count(ItemId.Potion));
    }
    [Fact]public void TossSingleItemSkipsQuantityAndCancelPreservesInventory()
    {
        var s=State(false);var m=new CampaignMenuSession001(s,()=>false);m.OpenField();Press(m,CampaignMenuCommand001.Confirm);Press(m,CampaignMenuCommand001.Confirm);
        Press(m,CampaignMenuCommand001.Down);Press(m,CampaignMenuCommand001.Confirm);Assert.Equal("Confirm",m.Page);
        Press(m,CampaignMenuCommand001.Cancel);Assert.Equal(1,s.Inventory.Count(ItemId.Potion));
    }
    [Fact]public void SinglePartyHidesSwitchButRetainsKnownSourceFieldMoveBadgeGate()
    {
        var s=State(true);var mon=s.Party.Active!;s.Party.UpdateSlot(0,p=>p with{Moves=[new((int)MoveId.RockSmash,15,15)]});
        var before=JsonSerializer.Serialize(s.Party.Snapshot());var rng=s.RandomState;var m=new CampaignMenuSession001(s,()=>false);m.OpenField();Press(m,CampaignMenuCommand001.Confirm);Press(m,CampaignMenuCommand001.Confirm);
        Assert.DoesNotContain("SWITCH",m.Snapshot.Entries);Assert.Contains("ROCK SMASH",m.Snapshot.Entries);
        Press(m,CampaignMenuCommand001.Down);Press(m,CampaignMenuCommand001.Confirm);Assert.Contains("This can't be used until a new\nBADGE is obtained.",m.Snapshot.Details);
        Assert.Equal(before,JsonSerializer.Serialize(s.Party.Snapshot()));Assert.Equal(rng,s.RandomState);
    }
}
