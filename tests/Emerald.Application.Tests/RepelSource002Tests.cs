using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class RepelSource002Tests
{
    private static void Press(CampaignMenuSession001 menu,CampaignMenuCommand001 command) =>
        Assert.True(menu.Handle(menu.Snapshot.Revision,command));

    private static TraversalSession Start(ushort count)
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        session.Events!.Sounds!.ReadPlayback=()=>new(false,false);
        Assert.True(session.GameState.Inventory.TryAdd(ItemId.Repel,count));
        Use(session);
        return session;
    }

    private static void Use(TraversalSession session)
    {
        var menu=session.Events!.Menus001!;
        menu.OpenField();
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG")Press(menu,CampaignMenuCommand001.Down);
        Press(menu,CampaignMenuCommand001.Confirm);
        Press(menu,CampaignMenuCommand001.Confirm);
        Press(menu,CampaignMenuCommand001.Confirm);
        for(int tick=0;tick<9;tick++)session.Events.TickFieldMenuFrame005();
        Assert.Equal("Notice",menu.Page);
        Assert.Equal("HOENN used the\nRepel.",menu.Snapshot.Details[0]);
        Press(menu,CampaignMenuCommand001.Confirm);
        Press(menu,CampaignMenuCommand001.Cancel);
        Press(menu,CampaignMenuCommand001.Cancel);
        Assert.False(menu.IsOpen);
    }

    private static void Move(TraversalSession session,Facing direction)
    {
        session.Tick(null);
        int start=session.Snapshot.X;
        int goal=start+(direction==Facing.Right?1:-1);
        for(int tick=0;tick<60;tick++)
        {
            session.Tick(direction);
            if(session.Snapshot.X==goal && session.Snapshot.Phase=="Idle")return;
        }
        Assert.Fail($"Source walking did not finish the expected step. Goal {goal}. {session.Snapshot}. {session.Events!.Snapshot.LastResult}. {session.Events.Snapshot.Phase}.");
    }

    [Fact]
    public void RepelWaitsForTheOriginalSoundThenConsumesOnceAndCannotBeStacked()
    {
        var session=LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var owner=session.GameState;
        var sounds=session.Events!.Sounds!;
        bool busy=false;
        sounds.ReadPlayback=()=>new(busy,false);
        owner.Inventory.TryAdd(ItemId.Repel,2);
        var random=owner.RandomState;
        var menu=session.Events.Menus001!;
        menu.OpenField();
        while(menu.Snapshot.Entries[menu.Snapshot.Selection]!="BAG")Press(menu,CampaignMenuCommand001.Down);
        Press(menu,CampaignMenuCommand001.Confirm);
        Press(menu,CampaignMenuCommand001.Confirm);
        Press(menu,CampaignMenuCommand001.Confirm);
        for(int tick=0;tick<7;tick++)session.Events.TickFieldMenuFrame005();
        Assert.DoesNotContain(sounds.Requests,cue=>cue.Identity=="SE_REPEL");
        Assert.Equal(2,owner.Inventory.Count(ItemId.Repel));
        session.Events.TickFieldMenuFrame005();
        Assert.Single(sounds.Requests,cue=>cue.Identity=="SE_REPEL");
        busy=true;
        for(int tick=0;tick<10;tick++)session.Events.TickFieldMenuFrame005();
        Assert.Equal(2,owner.Inventory.Count(ItemId.Repel));
        Assert.Equal(0,session.WorldSnapshot.Vars.GetValueOrDefault("VAR_REPEL_STEP_COUNT"));
        Assert.False(menu.Handle(menu.Snapshot.Revision,CampaignMenuCommand001.Cancel));
        busy=false;
        session.Events.TickFieldMenuFrame005();
        Assert.Equal(1,owner.Inventory.Count(ItemId.Repel));
        Assert.Equal(100,session.WorldSnapshot.Vars["VAR_REPEL_STEP_COUNT"]);
        Press(menu,CampaignMenuCommand001.Confirm);
        Press(menu,CampaignMenuCommand001.Confirm);
        Press(menu,CampaignMenuCommand001.Confirm);
        Assert.Equal("But the effects of a REPEL\nlingered from earlier.",menu.Snapshot.Details[0]);
        Assert.Equal(1,owner.Inventory.Count(ItemId.Repel));
        Assert.Single(sounds.Requests,cue=>cue.Identity=="SE_REPEL");
        Assert.Equal(random,owner.RandomState);
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void OneHundredCompletedStepsRunTheOriginalExpiryAndOptionalRenewal(bool renew)
    {
        var session=Start(2);
        var random=session.GameState.RandomState;
        // The original truck has a wall south of the initial tile.
        for(int tick=0;tick<80;tick++)session.Tick(Facing.Down);
        Assert.Equal(100,session.WorldSnapshot.Vars["VAR_REPEL_STEP_COUNT"]);
        Assert.Equal(2,session.Snapshot.X);
        for(int step=0;step<100;step++)Move(session,step%2==0?Facing.Right:Facing.Left);
        Assert.Equal(0,session.WorldSnapshot.Vars["VAR_REPEL_STEP_COUNT"]);
        Assert.True(session.Events!.IsActive);
        Assert.Contains(session.Signals,signal=>signal.Kind=="SourceRepelExpired");
        bool answered=false;
        for(int tick=0;tick<500 && session.Events.IsActive;tick++)
        {
            var events=session.Events;
            if(events.Choice is {} choice)
            {
                Assert.Contains("Use a Repel?",choice.Prompt);
                Assert.True(events.SelectChoice(choice.ExecutionId,choice.Revision,renew).Accepted);
                answered=true;
            }
            else if(events.Snapshot.Dialogue is {} dialogue)
                Assert.True(events.Confirm(dialogue.ExecutionId,dialogue.Revision).Accepted);
            session.Tick(null);
        }
        Assert.True(answered);
        Assert.False(session.Events.IsActive,session.Events.Snapshot.LastResult);
        Assert.Equal("Completed",session.Events.Snapshot.Phase);
        Assert.DoesNotContain(session.Events.Signals,signal=>signal.Kind=="EventFailed");
        Assert.Equal(renew?100:0,session.WorldSnapshot.Vars["VAR_REPEL_STEP_COUNT"]);
        Assert.Equal(renew?0:1,session.GameState.Inventory.Count(ItemId.Repel));
        Assert.Equal(random,session.GameState.RandomState);
    }

    [Fact]
    public void RemainingStepsSaveAndLoadWithoutAdvancingInMenusOrDuringIdle()
    {
        var session=Start(1);
        for(int step=0;step<24;step++)Move(session,step%2==0?Facing.Right:Facing.Left);
        for(int tick=0;tick<240;tick++)session.Tick(null);
        Assert.Equal(76,session.WorldSnapshot.Vars["VAR_REPEL_STEP_COUNT"]);
        var store=new GameSaveStore(Path.Combine(Path.GetTempPath(),"Campaign002Repel",Guid.NewGuid().ToString("N")));
        var save=store.Save("repel.json",session);
        Assert.True(save.Success,save.Reason);
        var load=store.Load("repel.json",session);
        Assert.True(load.Success,load.Reason);
        Assert.Equal(76,load.Candidate!.WorldSnapshot.Vars["VAR_REPEL_STEP_COUNT"]);
        Assert.Equal(session.GameState.RandomState,load.Candidate.GameState.RandomState);
        Assert.Equal(session.GameState.PlayerIdentity,load.Candidate.GameState.PlayerIdentity);
        Assert.Equal(0,load.Candidate.GameState.Inventory.Count(ItemId.Repel));
    }

    [Fact]
    public void ExpirationWithNoSpareUsesTheSourceMessageAndReturnsControls()
    {
        var session=Start(1);
        for(int step=0;step<100;step++)Move(session,step%2==0?Facing.Right:Facing.Left);
        var events=session.Events!;
        Assert.True(events.IsActive);
        bool sawMessage=false;
        for(int tick=0;tick<200 && events.IsActive;tick++)
        {
            session.Tick(null);
            Assert.Null(events.Choice);
            if(events.Snapshot.Dialogue is {} dialogue)
            {
                Assert.Contains("Repel's effect wore off",dialogue.Text);
                sawMessage=true;
                Assert.True(events.Confirm(dialogue.ExecutionId,dialogue.Revision).Accepted);
            }
        }
        Assert.True(sawMessage);
        Assert.False(events.IsActive,events.Snapshot.LastResult);
        Assert.Equal("Completed",events.Snapshot.Phase);
        Assert.Equal(0,session.WorldSnapshot.Vars["VAR_REPEL_STEP_COUNT"]);
    }

    [Fact]
    public void RepelAllowsAnEqualLevelWithTheSameCreationDraws()
    {
        var before=new Sfc32State(0,0,0,1,1);
        var random=new Sfc32Random(7);
        var lead=CampaignBattleRules066.Create(SpeciesId.Mudkip,3,ref random);
        var normalOwner=new ApplicationGameState(new(),before);
        var repelOwner=new ApplicationGameState(new(),before);
        var normal=new LandWildEncounter067(normalOwner);
        var repel=new LandWildEncounter067(repelOwner);
        for(int step=0;step<4;step++)
        {
            normal.Step("MAP_ROUTE102",2,lead);
            repel.Step("MAP_ROUTE102",2,lead,repelSteps:100);
        }
        var expected=normal.Step("MAP_ROUTE102",2,lead);
        var result=repel.Step("MAP_ROUTE102",2,lead,repelSteps:100);
        Assert.Equal(WildStepStatus.Encountered,result.Status);
        Assert.Equal((byte)3,result.Opponent!.Pokemon.Level);
        Assert.Equal(expected.After,result.After);
        Assert.Equal(expected.Opponent!.Personality,result.Opponent.Personality);
        Assert.Equal(expected.Opponent.Pokemon.IVs,result.Opponent.Pokemon.IVs);
        Assert.Equal(expected.Opponent.HeldItem,result.Opponent.HeldItem);
    }

    [Fact]
    public void RepelStopsBeforePidIvsHeldItemAndAbilityDrawsForALowerLevelSlot()
    {
        // Independent SFC32 prefix. A zero state yields rate=0 and slot=0,
        // then level 3 in Route102. The first non-egg party slot owns Repel.
        var before=new Sfc32State(0,0,0,1,1);
        var random=new Sfc32Random(7);
        var lead=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref random) with{CurrentHp=0};
        var owner=new ApplicationGameState(new(),before);
        var field=new LandWildEncounter067(owner);
        for(int step=0;step<4;step++)Assert.Equal(WildStepStatus.Immunity,field.Step("MAP_ROUTE102",2,lead,repelSteps:100).Status);
        var result=field.Step("MAP_ROUTE102",2,lead,repelSteps:100);
        Assert.Equal(WildStepStatus.NoEncounter,result.Status);
        Assert.Equal("Repel prevented a lower-level encounter",result.Reason);
        Assert.Equal((0,0,0),(result.RateRoll,result.SlotRoll,result.Slot));
        Assert.Null(result.Opponent);
        var oracle=before;
        for(int draw=0;draw<3;draw++)
        {
            uint value=unchecked(oracle.A+oracle.B+oracle.Counter);
            oracle=new(oracle.B^(oracle.B>>9),unchecked(oracle.C*9),
                unchecked(((oracle.C<<21)|(oracle.C>>11))+value),oracle.Counter+1,1);
        }
        Assert.Equal(oracle,result.After);
        Assert.Equal(4u,owner.RandomState.Counter);
    }
}
