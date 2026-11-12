using System.Text.Json;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BerryPlotInteraction002Tests
{
    private const string BerryPocket="POCKET_BERRIES";
    private const ItemId Pecha=(ItemId)516;
    private const string Route="MAP_ROUTE102";
    private static readonly SourceEventBundle Source=JsonSerializer.Deserialize<SourceEventBundle>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus/berry-tree-002.json")),EventContentCatalog.JsonOptions)!;

    internal static TraversalSession AtPlots(ushort x=25,ushort y=3,int? plantingPlot=null,ItemId? berry=null,bool pail=false,Facing facing=Facing.Up,BerryStage002 stage=BerryStage002.Planted)
    {
        var original=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(original);
        var catalogue=original.Catalogue;
        var keyItems=JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Corpus/key-item-field-003.json")),EventContentCatalog.JsonOptions)!;
        var content=new EventContentCatalog(Source with {Events=Source.Events.Concat(keyItems.Events).ToArray(),
            Dialogues=Source.Dialogues.Concat(keyItems.Dialogues).DistinctBy(d=>d.Id).ToArray()},
            movementEnabled:true,sourceObjectsEnabled:true,sceneServicesEnabled:true);
        var shell=new TraversalSession(catalogue,Route,x,y,facing,eventContent:content,options:new(TextSpeed.Instant),
            clockState:original.Events!.ClockState.Fork002());
        if(berry is {} item) Assert.True(original.GameState.Inventory.TryAdd(item,1));
        if(pail) Assert.True(original.GameState.Inventory.TryAdd(ItemId.WailmerPail,1));
        var before=original.CaptureGameSave();
        var location=shell.CaptureGameSave();
        var world=location.World with{PlayerName=before.World.PlayerName,PlayerGender=before.World.PlayerGender,Variables=before.World.Variables};
        var campaign=original.CaptureCampaignStateV2();
        if(plantingPlot is {} id) campaign.Scene.BerryPlots[id]=new(3,stage,180,0,0,0,false,100,0);
        return shell.CreateGameSaveCandidate(before with{World=world,Actors=location.Actors},original.GameState.PlayerIdentity,
            services:original.CaptureCampaignServices005(),acquisition:original.GameState.CampaignServices005!.Acquisition006!.Capture(),
            stacks008:original.GameState.Inventory.StackSnapshot008().ToArray(),campaignBerries002:campaign);
    }

    private static IReadOnlyList<string> Drive(TraversalSession session,bool answer=true,bool cancelBag=false,int selectDown=0)
    {
        var events=session.Events!;
        var text=new List<string>();
        for(int i=0;i<1500 && events.IsActive;i++)
        {
            if(events.Snapshot.Dialogue is {} visible && !text.Contains(visible.Text))
                text.Add(visible.Text);
            if(events.Menus001 is {IsOpen:true} menu)
            {
                Assert.Equal("BerryPlantBag002",menu.Page);
                Assert.Equal(3,menu.Snapshot.Pocket);
                Assert.False(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Right));
                Assert.False(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Select));
                if(selectDown>0){selectDown--;Assert.True(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Down));}
                else Assert.True(menu.Handle(menu.Snapshot.Revision,cancelBag?CampaignMenuCommand001.Cancel:CampaignMenuCommand001.Confirm));
            }
            else if(events.Choice is {} choice &&
                (events.Snapshot.Dialogue is null || events.Snapshot.Dialogue is {TextComplete:true} prompt && prompt.Page==prompt.PageCount))
            {
                Assert.True(events.SelectChoice(choice.ExecutionId,choice.Revision,answer).Accepted);
            }
            else if(events.Snapshot.Dialogue is {} dialogue)
            {
                if(events.CanConfirmDialogue) events.Confirm(dialogue.ExecutionId,dialogue.Revision);
            }
            session.Tick(null);
            Assert.False(events.Snapshot.LastResult.StartsWith("EventFailed",StringComparison.Ordinal),events.Snapshot.LastResult);
        }
        Assert.False(events.IsActive,events.Snapshot.LastResult);
        session.Tick(null);
        Assert.Null(session.SaveBlockedReason);
        return text;
    }

    [Fact]
    public void OriginalRipeScriptHarvestsFullYieldAndPlantsFromTheOriginalBagOwner()
    {
        var s=AtPlots();
        var bag=s.GameState.Inventory;
        var rng=s.GameState.RandomState;
        Assert.Equal((1,2), (s.ActiveBerryPlots002().Single(p=>p.X==25).PlotId,s.ActiveBerryPlots002().Single(p=>p.X==24).PlotId));
        Assert.True(s.Events!.Interact(false).Accepted);
        Assert.NotNull(s.SaveBlockedReason);
        var harvest=Drive(s);
        Assert.Contains(harvest,t=>t.Contains("2 Pecha Berries",StringComparison.Ordinal));
        Assert.Equal(2,bag.Count(Pecha));
        Assert.Equal(BerryTreeState002.Empty,s.BerryPlots002[1]);
        Assert.Equal((int)Pecha,s.WorldSnapshot.Vars["VAR_DAILY_PICKED_BERRIES"]);
        Assert.Equal(2,s.BerryPlots002[2].Yield);
        Assert.Equal("MUS_OBTAIN_BERRY",s.Events.Fanfare!.Snapshot!.Identity);
        Assert.True(s.Events.Interact(false).Accepted);
        var planted=Drive(s);
        Assert.Contains(planted,t=>t.Contains("planted one Pecha Berry",StringComparison.Ordinal));
        Assert.Equal(1,bag.Count(Pecha));
        Assert.Equal(new BerryTreeState002(3,BerryStage002.Planted,180,0,0,0,false,100,0),s.BerryPlots002[1]);
        Assert.Equal(1,s.WorldSnapshot.Vars["VAR_DAILY_PLANTED_BERRIES"]);
        Assert.Equal(1,s.WorldSnapshot.Vars["GAME_STAT_GAME_STAT_PLANTED_BERRIES"]);
        Assert.Equal(rng,s.GameState.RandomState);
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"BerryPlot002",Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("plot.json",s).Success);
        var result=store.Load("plot.json",s);
        Assert.True(result.Success,result.Reason);
        Assert.Equal(s.BerryPlots002,result.Candidate!.BerryPlots002);
        Assert.Equal(bag.StackSnapshot008(),result.Candidate.GameState.Inventory.StackSnapshot008());
    }

    [Fact]
    public void DecliningAndCancellingPreserveYieldInventoryAndEmptySoil()
    {
        var s=AtPlots();
        Assert.True(s.Events!.Interact(false).Accepted);
        var no=Drive(s,answer:false);
        Assert.Contains(no,t=>t.Contains("unpicked",StringComparison.Ordinal));
        Assert.Equal(2,s.BerryPlots002[1].Yield);
        Assert.Equal(0,s.GameState.Inventory.Count(Pecha));
        Assert.True(s.Events.Interact(false).Accepted); Drive(s);
        var piles=s.GameState.Inventory.StackSnapshot008();
        Assert.True(s.Events.Interact(false).Accepted); Drive(s,cancelBag:true);
        Assert.Equal(piles,s.GameState.Inventory.StackSnapshot008());
        Assert.Equal(BerryTreeState002.Empty,s.BerryPlots002[1]);
        Assert.Equal(0,s.WorldSnapshot.Vars.GetValueOrDefault("VAR_DAILY_PLANTED_BERRIES"));
    }

    [Fact]
    public void WholeHarvestIsRejectedWhenOnlyPartOfItsYieldFits()
    {
        var s=AtPlots();
        var bag=s.GameState.Inventory;
        // Effective BAG_BERRIES_COUNT and MAX_BAG_ITEM_CAPACITY from
        // the source profile, independent of the inventory under test.
        const int capacity=46;
        const ushort maximum=999;
        Assert.True(bag.TryAdd(Pecha,(ushort)(maximum-1)));
        foreach(var item in SourceBerryCatalog002.Berries.Where(b=>b.ItemId!=(ushort)Pecha).Take(capacity-1))
            Assert.True(bag.TryAdd((ItemId)item.ItemId,1));
        Assert.Equal(capacity,bag.PocketStacks008(BerryPocket).Count);
        var before=bag.StackSnapshot008();
        Assert.True(s.Events!.Interact(false).Accepted);
        var text=Drive(s);
        Assert.Contains(text,t=>t.Contains("BERRIES POCKET is full",StringComparison.Ordinal));
        Assert.Equal(before,bag.StackSnapshot008());
        Assert.Equal(2,s.BerryPlots002[1].Yield);
        Assert.Equal(0,s.WorldSnapshot.Vars.GetValueOrDefault("VAR_DAILY_PICKED_BERRIES"));
        Assert.Null(s.Events.Fanfare!.Snapshot);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OriginalWateringRequiresTheOwnedPailAndRunsTheHeldMovement(bool pail)
    {
        var s=AtPlots(plantingPlot:1,pail:pail);
        Assert.True(s.Events!.Interact(false).Accepted);
        var text=Drive(s);
        Assert.Contains(text,t=>t.Contains("One Pecha Berry was planted here.",StringComparison.Ordinal));
        Assert.Equal(pail,(s.BerryPlots002[1].Watered&1)!=0);
        Assert.Equal(pail?11:0,s.Events.MovementSignals.Count(r=>r.Kind=="StepStarted" && r.Command=="walk_in_place_normal_up"));
        Assert.Equal(pail?1:0,s.GameState.Inventory.Count(ItemId.WailmerPail));
        if(pail) Assert.Contains(text,t=>t.Contains("delighted",StringComparison.Ordinal));
    }

    [Fact]
    public void NearbyCameraUnfreezesOnlyThePlotsWithinTheOriginalTileRectangle()
    {
        var s=AtPlots(x:16,y:3,facing:Facing.Right);
        s.Tick(null);
        Assert.True(s.BerryPlots002[1].StopGrowth);
        Assert.True(s.BerryPlots002[2].StopGrowth);
        for(int i=0;i<17;i++)s.Tick(Facing.Right);
        Assert.True(s.BerryPlots002[1].StopGrowth);
        Assert.False(s.BerryPlots002[2].StopGrowth);
        for(int i=0;i<16;i++)s.Tick(Facing.Right);
        Assert.False(s.BerryPlots002[1].StopGrowth);
        Assert.False(s.BerryPlots002[2].StopGrowth);
        Assert.True(s.BerryPlots002[5].StopGrowth);
    }
}
