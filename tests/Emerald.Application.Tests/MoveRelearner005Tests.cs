using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class MoveRelearner005Tests
{
    private static PartyPokemon Mudkip(params MoveId[] moves)=>PartyPokemon.Create(0x12345678,
        new(SpeciesId.Mudkip,9,ExperienceTables.For(GrowthRate.MediumSlow,9),NatureId.Hardy,default,default,67),
        moves.Select(id=>new MoveState((int)id,1,MoveCatalog.Get(id).Pp)));

    private static (TraversalSession Session,CampaignMenuSession001 Menus) Open(PartyPokemon member)
    {
        var session=LegalNewGameTests.New();LegalNewGameTests.SettleTruck(session);
        session.Party.Add(member);session.Party.SelectActive(0);
        var menus=session.Events!.Menus001!;menus.OpenField();
        Press(menus,CampaignMenuCommand001.Confirm);Press(menus,CampaignMenuCommand001.Confirm);Press(menus,CampaignMenuCommand001.Confirm);
        Press(menus,CampaignMenuCommand001.Right);Press(menus,CampaignMenuCommand001.Right);Press(menus,CampaignMenuCommand001.Start);
        return(session,menus);
    }
    private static void Press(CampaignMenuSession001 menus,CampaignMenuCommand001 command=CampaignMenuCommand001.Confirm)
        =>Assert.True(menus.Handle(menus.Snapshot.Revision,command));
    private static void Until(TraversalSession session,Func<bool> condition)
    {
        for(int frame=0;frame<6000&&!condition();frame++)session.Events!.TickFieldMenuFrame005();
        Assert.True(condition());
    }
    private static void FinishText(TraversalSession session)
    {
        Until(session,()=>session.Events!.Menus001!.Snapshot.Relearner!.TextComplete);
        var menu=session.Events!.Menus001!;
        if(menu.Snapshot.Relearner!.State=="Message")Press(menu);
    }
    private static void Question(TraversalSession session)=>Until(session,()=>session.Events!.Menus001!.Snapshot.Relearner!.State=="YesNo");

    [Fact]
    public void EligibilityUsesEmeraldStarterOrderCurrentLevelAndKnownMovesOnly()
    {
        Assert.Equal(new[]{MoveId.MudSlap},CampaignMenuSession001.EligibleReminders005(Mudkip(MoveId.Tackle,MoveId.Growl,MoveId.WaterGun)));
        Assert.Empty(CampaignMenuSession001.EligibleReminders005(Mudkip(MoveId.Tackle,MoveId.Growl) with
        {Pokemon=Mudkip(MoveId.Tackle).Pokemon with {Level=1,Experience=0}}));
    }

    [Fact]
    public void FreeSlotCommitsOncePreservesPpIdentityRngAndUsesExistingFanfareTask()
    {
        var member=Mudkip(MoveId.Tackle,MoveId.Growl,MoveId.WaterGun);
        var (session,menus)=Open(member);var random=session.GameState.RandomState;long worldTick=session.Snapshot.Tick;
        Assert.Equal(new[]{189},menus.Snapshot.Relearner!.Moves.Select(m=>m.Id));
        Press(menus);Question(session);Press(menus);
        Assert.Equal(new[]{33,45,55,189},session.Party.Active!.Moves.Select(m=>m.MoveId));
        Assert.Equal(new byte[]{1,1,1,10},session.Party.Active.Moves.Select(m=>m.CurrentPp));
        FinishText(session);
        Assert.Equal("WaitFanfare",menus.Snapshot.Relearner!.State);
        Assert.Equal("MUS_LEVEL_UP",session.Events!.Fanfare!.Snapshot!.Identity);
        Assert.Equal(80,session.Events.Fanfare.Snapshot.RemainingTicks);
        for(int i=0;i<80;i++)session.Events.TickFieldMenuFrame005();
        Assert.Equal("WaitFanfare",menus.Snapshot.Relearner!.State);
        session.Events.TickFieldMenuFrame005();Assert.Equal("List",menus.Snapshot.Relearner!.State);
        Assert.Equal(member.Personality,session.Party.Active.Personality);Assert.Equal(random,session.GameState.RandomState);
        Assert.Equal(worldTick,session.Snapshot.Tick);
        // Advancing a menu task must not move the World guard ahead of the paused World clock.
        session.Events.Fanfare.Play("later-event","MUS_LEVEL_UP");session.Events.Fanfare.Tick(worldTick+1);
        Assert.Equal(79,session.Events.Fanfare.Snapshot.RemainingTicks);
        Assert.False(menus.Handle(menus.Snapshot.Revision-1,CampaignMenuCommand001.Confirm));
    }

    [Fact]
    public void ReplacementRejectsHmAtomicallyThenCommitsAfterNativePoofWithoutFanfare()
    {
        var member=Mudkip(MoveId.RockSmash,MoveId.Tackle,MoveId.Growl,MoveId.WaterGun);
        var (session,menus)=Open(member);var random=session.GameState.RandomState;
        Press(menus);Question(session);Press(menus);
        FinishText(session);FinishText(session);Question(session);Press(menus);FinishText(session);
        Assert.Equal("SummaryRelearnPick",menus.Page);
        Press(menus);Assert.Equal("HM moves can't be\nforgotten now.",menus.Snapshot.Relearner!.PickerNotice);
        Assert.Same(member,session.Party.Active);Press(menus,CampaignMenuCommand001.Cancel);
        Press(menus,CampaignMenuCommand001.Down);Press(menus);
        Assert.Same(member,session.Party.Active); // no early replacement during Poof pages
        var sounds=session.Events!.Sounds!;
        for(int i=0;i<5;i++)
        {
            Press(menus);Assert.Same(member,session.Party.Active);
            for(int frame=0;frame<15;frame++)session.Events.TickFieldMenuFrame005();
        }
        FinishText(session);Assert.Single(sounds.Requests,r=>r.Identity=="SE_BALL_BOUNCE_1");
        FinishText(session);FinishText(session);
        Assert.Equal(new[]{249,189,45,55},session.Party.Active!.Moves.Select(m=>m.MoveId));
        Assert.Equal(new byte[]{1,10,1,1},session.Party.Active.Moves.Select(m=>m.CurrentPp));
        FinishText(session);Assert.Equal("List",menus.Snapshot.Relearner!.State);
        Assert.Null(session.Events.Fanfare!.Snapshot);
        Assert.Equal(random,session.GameState.RandomState);
        Assert.Equal(member.Pokemon,session.Party.Active.Pokemon);Assert.Equal(member.CurrentHp,session.Party.Active.CurrentHp);
    }

    [Fact]
    public void CancellingTeachOrLeavingDoesNotMutateDomainOrLearnTwice()
    {
        var member=Mudkip(MoveId.Tackle);var (session,menus)=Open(member);var random=session.GameState.RandomState;
        Press(menus);Question(session);Press(menus,CampaignMenuCommand001.Cancel);
        Assert.Equal("List",menus.Snapshot.Relearner!.State);Assert.Same(member,session.Party.Active);
        Press(menus,CampaignMenuCommand001.Cancel);Question(session);Press(menus,CampaignMenuCommand001.Cancel);
        Assert.Equal("Relearn",menus.Page);Press(menus,CampaignMenuCommand001.Cancel);Question(session);Press(menus);
        Assert.Equal("Summary",menus.Page);Assert.Same(member,session.Party.Active);Assert.Equal(random,session.GameState.RandomState);
    }

    [Fact]
    public void MarillCanReplaceAMoveWithHelpingHandThroughTheOriginalReminder()
    {
        var member = PartyPokemon.Create(68608314,
            new((SpeciesId)183, 8, 409, NatureId.Naughty, default, default, 47),
            new[] { MoveId.WaterGun, MoveId.Rollout, MoveId.DefenseCurl, MoveId.BubbleBeam }
                .Select(move => new MoveState((int)move, 2, MoveCatalog.Get(move).Pp)));
        var (session, menus) = Open(member);
        var rng = session.GameState.RandomState;
        Press(menus, CampaignMenuCommand001.Down);
        Assert.Equal(270, menus.Snapshot.Relearner!.Moves[menus.Snapshot.Relearner.Selection].Id);
        Press(menus); Question(session); Press(menus);
        FinishText(session); FinishText(session); Question(session); Press(menus); FinishText(session);
        Assert.Equal("SummaryRelearnPick", menus.Page);
        Press(menus);
        Assert.Same(member, session.Party.Active);
        FinishText(session); FinishText(session); FinishText(session);
        Assert.Equal(new[] { 270, 205, 111, 61 }, session.Party.Active!.Moves.Select(move => move.MoveId));
        Assert.Equal(new byte[] { 20, 2, 2, 2 }, session.Party.Active.Moves.Select(move => move.CurrentPp));
        Assert.Equal(member.Personality, session.Party.Active.Personality);
        Assert.Equal(member.CurrentHp, session.Party.Active.CurrentHp);
        Assert.Equal(rng, session.GameState.RandomState);
    }

    [Fact]
    public void TextCueRespectsFiveExplicitPausesAndFailedLoadKeepsPriorPage()
    {
        var cues=new List<string>();var text=new SourceTextPlayback();var options=new GameOptions(TextSpeed.Instant);
        text.Load("1,{PAUSE 15}2{PAUSE 15}…{PAUSE 15}…{PAUSE 15}…{PAUSE 15}{PLAY_SE SE_BALL_BOUNCE_1}Poof!",cues.Add);
        for(int i=0;i<5;i++)
        {
            text.RevealToNextPause();Assert.Equal(15,text.PauseRemaining);Assert.Empty(cues);
            text.RevealToNextPause();Assert.Equal(15,text.PauseRemaining);
            for(int j=0;j<15;j++)text.Tick(options);
        }
        text.RevealToNextPause();Assert.Equal(new[]{"SE_BALL_BOUNCE_1"},cues);Assert.True(text.Complete);
        text.Tick(options);text.RevealToNextPause();Assert.Single(cues);
        Assert.Throws<NotSupportedException>(()=>text.Load("bad{PLAY_SE SE_BALL_BOUNCE_1}"));
        Assert.True(text.Complete);Assert.Equal("1,2………Poof!",text.Text);
    }
}
