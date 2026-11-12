using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class RegisteredPailUse003Tests
{
    private static void Press(CampaignMenuSession001 menu, CampaignMenuCommand001 command) =>
        Assert.True(menu.Handle(menu.Snapshot.Revision, command));
    private static CampaignMenuSession001 Bag(TraversalSession session)
    {
        var menu = session.Events!.Menus001!;
        menu.OpenField();
        while (menu.Snapshot.Entries[menu.Snapshot.Selection] != "BAG") Press(menu, CampaignMenuCommand001.Down);
        Press(menu, CampaignMenuCommand001.Confirm);
        while (menu.Snapshot.Pocket != 4) Press(menu, CampaignMenuCommand001.Right);
        Press(menu, CampaignMenuCommand001.Confirm);
        Assert.Equal("USE", menu.Snapshot.Entries[menu.Snapshot.Selection]);
        return menu;
    }
    private static List<string> Finish(TraversalSession s, out int wateringFrames)
    {
        var messages = new List<string>(); wateringFrames = 0;
        for (int i = 0; i < 1200 && s.Events!.IsActive; i++)
        {
            if (s.Events.BerryWateringActive002) wateringFrames++;
            if (s.Events.Snapshot.Dialogue is { } d)
            {
                if (!messages.Contains(d.MessageId)) messages.Add(d.MessageId);
                if (s.Events.CanConfirmDialogue) s.Events.Confirm(d.ExecutionId, d.Revision);
            }
            s.Tick(null);
            Assert.DoesNotContain("EventFailed", s.Events.Snapshot.LastResult);
        }
        Assert.False(s.Events!.IsActive);
        s.Tick(null); Assert.Null(s.SaveBlockedReason);
        return messages;
    }

    [Theory]
    [InlineData(BerryStage002.Planted,1)]
    [InlineData(BerryStage002.Sprouted,2)]
    [InlineData(BerryStage002.Taller,4)]
    [InlineData(BerryStage002.Flowering,8)]
    public void RegisteredUseWatersTheExactStageBeforeTheOriginalCallbackWithoutRng(BerryStage002 stage, byte bit)
    {
        var s = BerryPlotInteraction002Tests.AtPlots(plantingPlot:1,pail:true,stage:stage);
        s.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
        var rng = s.GameState.RandomState; var tree = s.BerryPlots002[1];
        Assert.True(s.UseRegisteredKeyItem002().Accepted);
        Assert.Equal((byte)(tree.Watered | bit),s.BerryPlots002[1].Watered);
        Assert.Equal("BerryTree_EventScript_ItemUseWailmerPail",s.Events!.Snapshot.EventId);
        Assert.False(s.UseRegisteredKeyItem002().Accepted);
        var messages = Finish(s,out int frames);
        Assert.Equal(new[]{"BerryTree_Text_WateredTheBerry","BerryTree_Text_PlantIsDelighted"},messages);
        Assert.Equal(176,frames);
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.WailmerPail));
        Assert.Equal(rng,s.GameState.RandomState);
        Assert.True(s.UseRegisteredKeyItem002().Accepted);
        Finish(s,out _);
        Assert.Equal(bit,s.BerryPlots002[1].Watered);
        Assert.Equal(rng,s.GameState.RandomState);
    }

    [Fact]
    public void BagUseReturnsThroughBlackAndWaitsForTheFieldFadeBeforeTheSameEvent()
    {
        var s=BerryPlotInteraction002Tests.AtPlots(plantingPlot:1,pail:true);
        var rng=s.GameState.RandomState;
        var menu=Bag(s);Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal((byte)1,s.BerryPlots002[1].Watered);
        Assert.False(s.Events!.IsActive);
        var phases=new List<KeyItemFieldTransitionView002>();
        for(int i=0;i<150 && menu.IsOpen;i++)
        {
            phases.Add(menu.Snapshot.KeyItemFieldTransition002!);
            Assert.False(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Cancel));
            Assert.False(s.UseRegisteredKeyItem002().Accepted);
            Assert.False(s.TryCommand(Facing.Right));
            s.Events.TickFieldMenuFrame005();
        }
        Assert.False(menu.IsOpen);
        Assert.Contains(phases,v=>v.Phase==KeyItemFieldPhase002.BagOut && v.BackgroundFade==16 && v.SpriteFade==16);
        Assert.Contains(phases,v=>v.Phase==KeyItemFieldPhase002.RestoringField);
        Assert.Contains(phases,v=>v.Phase==KeyItemFieldPhase002.FieldIn && v.BackgroundFade==0 && v.SpriteFade==0);
        Assert.Equal("BerryTree_EventScript_ItemUseWailmerPail",s.Events.Snapshot.EventId);
        Finish(s,out int frames);Assert.Equal(176,frames);
        Assert.Equal(rng,s.GameState.RandomState);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RipeTargetRejectsWateringWithTheOriginalAdviceAndNoMutation(bool bag)
    {
        var s=BerryPlotInteraction002Tests.AtPlots(pail:true);
        s.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
        s.Tick(null); // settle the independent source camera/StopGrowth observation
        var trees=s.BerryPlots002.ToArray();var rng=s.GameState.RandomState;
        if(bag)
        {
            var menu=Bag(s);Press(menu,CampaignMenuCommand001.Confirm);
            Assert.Equal("Notice",menu.Page);
            Assert.Null(menu.Snapshot.KeyItemFieldTransition002);
            Assert.Contains("DAD's advice",menu.Snapshot.FullFieldNotice002);
        }
        else
        {
            var result=s.UseRegisteredKeyItem002();
            Assert.True(result.Accepted,result.Reason);
            Assert.Equal("gText_DadsAdvice",s.Events!.Snapshot.Dialogue!.MessageId);
            Finish(s,out int frames);Assert.Equal(0,frames);
        }
        Assert.Equal(trees,s.BerryPlots002);Assert.Equal(rng,s.GameState.RandomState);
        Assert.Equal(1,s.GameState.Inventory.Count(ItemId.WailmerPail));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SelectWithoutAnOwnedRegisteredItemUsesTheSourceScript(int mode)
    {
        var s=BerryPlotInteraction002Tests.AtPlots();
        if(mode>0)
        {
            s.GameState.Inventory.TryAdd(ItemId.WailmerPail,1);
            s.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
            if(mode==1)s.GameState.ToggleRegisteredKeyItem002(ItemId.WailmerPail);
            else s.GameState.Inventory.TryRemove(ItemId.WailmerPail,1);
        }
        Assert.True(s.UseRegisteredKeyItem002().Accepted);
        Assert.Equal("gText_SelectWithoutRegisteredItem",s.Events!.Snapshot.Dialogue!.MessageId);
        Finish(s,out int frames);Assert.Equal(0,frames);
        Assert.Equal(mode==0?null:(ItemId)0,s.GameState.RegisteredKeyItem002);
    }

    [Fact]
    public void UnsupportedKeyItemRejectsAtomicallyInsteadOfRunningThePail()
    {
        var s=BerryPlotInteraction002Tests.AtPlots();
        s.GameState.Inventory.TryAdd(ItemId.EscapeRope,1);
        s.GameState.ToggleRegisteredKeyItem002(ItemId.EscapeRope);
        var trees=s.BerryPlots002.ToArray();var rng=s.GameState.RandomState;
        var result=s.UseRegisteredKeyItem002();
        Assert.False(result.Accepted);Assert.Equal("UnsupportedKeyItemFieldUse",result.Reason);
        Assert.False(s.Events!.IsActive);Assert.Equal(trees,s.BerryPlots002);Assert.Equal(rng,s.GameState.RandomState);
        Assert.Equal(ItemId.EscapeRope,s.GameState.RegisteredKeyItem002);
    }
}
