using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

/// <summary>
/// Presentation-only contracts with literal confirmed results. These tests do
/// not call BattleState to manufacture their own expected HP or event order.
/// </summary>
public sealed class BattleVisualPlayback003Tests
{
    [Theory]
    [InlineData(true,55)][InlineData(false,15)]
    public void ItemHealingPrecedesTheOpponentResponseAndReserveHealingDoesNotChangeTheActiveHud(bool active,ushort hpAfter)
    {
        var before=Snapshot(hp:20);
        var after=before with{PlayerHp=hpAfter};
        var visual=Ready(before);
        var turn=Turn(NoAction,Damage(MoveId.Tackle,5),hpAfter,60,order:[false]) with
        {
            PlayerItem002=new(ItemId.SuperPotion,active?0:1,active,10,60,
                PrimaryStatusCondition.None,PrimaryStatusCondition.None,null)
        };
        visual.Commit(before,after,turn);
        var hp=visual.Pending.Where(clip=>clip.Kind==BattleVisualKind003.Hp && clip.Actor==0).ToArray();
        Assert.Equal(active?2:1,hp.Length);
        if(active)
        {
            Assert.Equal((ushort)20,hp[0].Before.PlayerHp);
            Assert.Equal((ushort)60,hp[0].After.PlayerHp);
            Assert.True(hp[0].Id<visual.Pending.Single(clip=>clip.Kind==BattleVisualKind003.Move).Id);
        }
        Assert.Equal(hpAfter,hp[^1].After.PlayerHp);
    }

    [Theory]
    [InlineData(Stat.Attack, ItemId.XAttack, 2, 6, 8, 86, "Attack rose sharply!", "SE_M_STAT_INCREASE")]
    [InlineData(Stat.Defense, ItemId.XDefense, 2, 11, 12, 64, "Defense rose!", "SE_M_STAT_INCREASE")]
    [InlineData(Stat.Speed, ItemId.XSpeed, -2, 6, 4, 86, "Speed harshly fell!", "SE_M_STAT_DECREASE")]
    [InlineData(Stat.Attack, ItemId.XAttack, 4, 6, 10, 86, "Attack rose drastically!", "SE_M_STAT_INCREASE")]
    [InlineData(Stat.Defense, ItemId.XDefense, -2, 1, 0, 64, "Defense fell!", "SE_M_STAT_DECREASE")]
    public void StatItemMessageAndEffectPrecedeTheOpponentMoveWithoutInventingAPlayerMove(Stat stat, ItemId item,
        sbyte delta, byte start, byte end, int duration, string suffix, string cue)
    {
        var before=Snapshot();
        var visual=Ready(before);
        var turn=Turn(NoAction,new(true,true,MoveId.Withdraw,null,null),60,60,order:[false]) with
        {
            PlayerItem002=new(item,0,true,60,60,PrimaryStatusCondition.None,
                PrimaryStatusCondition.None,new(stat,null,delta,start,end))
        };
        visual.Commit(before,before,turn);
        var clips = visual.Pending;
        Assert.Equal(BattleVisualKind003.Outcome, clips[0].Kind);
        Assert.Equal("", clips[0].After.Message);
        Assert.Equal(48, clips[0].Duration);
        Assert.Equal(BattleVisualKind003.ItemUse002, clips[1].Kind);
        Assert.Equal("SE_USE_ITEM", clips[1].Sound.Cue);
        Assert.Equal(64, clips[1].Duration);
        var animation = clips[2];
        Assert.Equal(BattleVisualKind003.StatChange002, animation.Kind);
        Assert.Equal(0, animation.Actor);
        Assert.Equal(clips[1].After.Message, animation.After.Message);
        Assert.Equal(duration, animation.Duration);
        Assert.Equal(cue, animation.Sound.Cue);
        Assert.Equal(new SourceStatItemPresentation002(stat,end-start), animation.StatChange002);
        Assert.Equal("Mudkip's "+suffix, clips[3].After.Message);
        Assert.False(clips[3].RequiresConfirmation);
        Assert.Equal(64, clips[3].Duration);
        Assert.True(clips[3].Id<Assert.Single(clips,clip=>clip.Kind==BattleVisualKind003.Move).Id);
        Assert.DoesNotContain(visual.Pending,clip=>clip.Kind==BattleVisualKind003.Move && clip.Actor==0);
        Assert.DoesNotContain(visual.Pending,clip=>clip.Kind==BattleVisualKind003.Status);
    }

    [Fact]
    public void StatItemTaskPassesFollowTheNativeBlendAndScrollBoundaries()
    {
        var rise = new SourceStatItemPresentation002(Stat.Attack, 2);
        Assert.Equal((0, 0, 0), rise.At(2));
        Assert.Equal((0, 3, 0), rise.At(3));
        Assert.Equal((0, 6, 1), rise.At(4));
        Assert.Equal((0, 78, 13), rise.At(28));
        Assert.Equal((0, 168, 13), rise.At(58));
        Assert.Equal((0, 171, 13), rise.At(59));
        Assert.Equal((0, 174, 12), rise.At(60));
        Assert.Equal((0, 243, 1), rise.At(83));
        Assert.Equal((0, 246, 0), rise.At(84));
        Assert.Equal((0, 0, 0), rise.At(85));
        var fall = new SourceStatItemPresentation002(Stat.Speed, -1);
        Assert.Equal((64, -6, 1), fall.At(4));
        Assert.Equal((64, -60, 10), fall.At(22));
        Assert.Equal((64, -120, 10), fall.At(42));
        Assert.Equal((64, -126, 9), fall.At(44));
        Assert.Equal((64, -180, 0), fall.At(62));
        Assert.Equal((0, 0, 0), fall.At(63));
        Assert.Equal(206, SourceStatItemPresentation002.BlendChannel(255, 0, 13));
        Assert.Equal(107, SourceStatItemPresentation002.BlendChannel(0, 255, 9));
    }
    [Theory]
    [InlineData(true, "AquaRingStarted", "Mudkip surrounded itself with a veil of water!")]
    [InlineData(false, "AquaRingFailed", "But it failed!")]
    public void AquaRingMessagesAndHealingPrecedeTheLaterResidualHp(bool started, string tag, string text)
    {
        var before = Snapshot(hp: 12);
        var after = before with { PlayerHp = 4 };
        var visual = Ready(before);
        var turn = Turn(new(true, started, MoveId.AquaRing, null, null, AquaRingStarted: started),
            NoAction, 4, 60) with
        {
            AquaRingRecovery = [new(0, 12, 20, 8, 8, "AquaRing")]
        };
        visual.Commit(before, after, turn);

        var action = Assert.Single(visual.Pending, e => e.MessageTag008 == tag);
        Assert.Equal(text, action.After.Message);
        var heal = Assert.Single(visual.Pending, e => e.MessageTag008 == "AquaRingRecovered");
        Assert.Equal("A veil of water restored Mudkip's HP!", heal.After.Message);
        Assert.True(action.Id < heal.Id);
        var hp = visual.Pending.Where(e => e.Kind == BattleVisualKind003.Hp && e.Actor == 0).ToArray();
        Assert.Equal(2, hp.Length);
        Assert.True(heal.Id < hp[0].Id);
        Assert.Equal((ushort)20, hp[0].After.PlayerHp);
        Assert.Equal((ushort)4, hp[1].After.PlayerHp);
        visual.CompleteForTest();
        Assert.Equal(after, visual.Sample.Snapshot);
    }

    [Fact]
    public void ConfirmedBindingMessagesSeparateHitResidualAndBerryHp()
    {
        var before = Snapshot(foeHp: 41);
        var after = before with { OpponentHp = 35 };
        var visual = Ready(before);
        var hit = Damage(MoveId.Wrap, 8) with
        {
            SecondaryEffects = [new(SecondaryEffectKind.Binding, true, 0, 0, SecondaryEffectFailure.None, null, 0, 4)]
        };
        var turn = Turn(hit, NoAction, 60, 35) with
        {
            BindingResiduals = [new(1, MoveId.Wrap, 32, 25,
                Item: new(1, ItemId.OranBerry, "BindingResidual", 25, 35))]
        };

        visual.Commit(before, after, turn);
        var messages = visual.Pending.Where(e => e.RequiresConfirmation).ToArray();
        Assert.Equal(new[] { "BindingStarted", "BindingDamage", "BindingHpItem" }, messages.Select(e => e.MessageTag008));
        Assert.Equal(new[] { "Treecko was wrapped by Mudkip!", "Treecko is hurt by Wrap!",
            "Treecko restored HP using its Oran Berry!" }, messages.Select(e => e.After.Message));
        Assert.Equal(new ushort[] { 33, 32, 25, 35 }, visual.Pending
            .Where(e => e.Kind == BattleVisualKind003.Hp && e.Actor == 1).Select(e => e.After.OpponentHp));
        visual.CompleteForTest();
        Assert.Equal(after, visual.Sample.Snapshot);
    }

    [Fact]
    public void RainMessagesAndRainDishHpPrecedeAquaRingAndLaterDamage()
    {
        var before = Snapshot(hp:12);
        var after = before with { PlayerHp=12 };
        var visual = Ready(before);
        var turn = Turn(new(true,true,MoveId.RainDance,null,null,RainStarted:true),NoAction,12,60) with
        {
            RainEndTurn = new(5,4,[new(0,12,20,8,8,"RainDish")]),
            AquaRingRecovery = [new(0,20,28,8,8,"AquaRing")]
        };
        visual.Commit(before,after,turn);

        Assert.Equal(new[] { "RainStarted","RainContinues","AquaRingRecovered" },
            visual.Pending.Where(clip=>clip.RequiresConfirmation).Select(clip=>clip.MessageTag008));
        Assert.Equal(new ushort[] { 20,28,12 },visual.Pending
            .Where(clip=>clip.Kind==BattleVisualKind003.Hp && clip.Actor==0).Select(clip=>clip.After.PlayerHp));
    }

    [Theory]
    [InlineData(MoveId.Swallow,true,"SwallowRecovered","Mudkip's HP was restored.")]
    [InlineData(MoveId.Swallow,false,"StockpileFailed","But it failed!")]
    [InlineData(MoveId.Stockpile,true,"Stockpiled","Mudkip stockpiled 1!")]
    public void ConfirmedStockpileCallbacksHaveTheirOwnAcknowledgedMessages(
        MoveId move,bool success,string tag,string expected)
    {
        var before=Snapshot(hp:20);
        var after=before with { PlayerHp=success && move==MoveId.Swallow?(ushort)35:(ushort)20 };
        var effect=move==MoveId.Stockpile ? new StockpileEffect067(0,1,true,false,[])
            : new StockpileEffect067(1,0,success,true,[]);
        var action=new ActionResult(true,success,move,null,null,Stockpile:effect,
            Recovery:move==MoveId.Swallow && success ? new(0,20,35,15,15,"Swallow") : null);
        var turn=Turn(action,NoAction,after.PlayerHp,60);
        var visual=Ready(before);
        visual.Commit(before,after,turn);

        var message=Assert.Single(visual.Pending,clip=>clip.MessageTag008==tag);
        Assert.True(message.RequiresConfirmation);
        Assert.Equal(expected,message.After.Message);
        if (move==MoveId.Swallow)
        {
            var consumed=Assert.Single(visual.Pending,clip=>clip.MessageTag008=="StockpileConsumed");
            Assert.Equal("Mudkip's stockpiled effect wore off!",consumed.After.Message);
            Assert.True(consumed.Id>message.Id);
        }
        visual.CompleteForTest();
        Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Theory]
    [InlineData(true,"Soaked","Treecko transformed into the Water type!")]
    [InlineData(false,"SoakFailed","But it failed!")]
    public void ConfirmedSoakUsesItsOwnAcknowledgedMessage(bool applied,string tag,string text)
    {
        var before=Snapshot();var visual=Ready(before);
        visual.Commit(before,before,Turn(new(true,applied,MoveId.Soak,null,null,SoakApplied:applied),NoAction,60,60));
        var message=Assert.Single(visual.Pending,c=>c.MessageTag008==tag);
        Assert.True(message.RequiresConfirmation);Assert.Equal(text,message.After.Message);
        Assert.DoesNotContain(visual.Pending,c=>c.Kind==BattleVisualKind003.Move);
    }

    [Fact]
    public void EndeavorWithInsufficientHpDifferenceAnnouncesFailureWithoutAnAttack()
    {
        var before = Snapshot();
        var visual = Ready(before);
        var endeavor = new ActionResult(true, false, MoveId.Endeavor, null, null) { FailedHpRequirement = true };
        visual.Commit(before, before, Turn(endeavor, NoAction, 60, 60));

        Assert.Equal("Mudkip used Endeavor!", visual.Pending[0].After.Message);
        var failure = Assert.Single(visual.Pending, clip => clip.MessageTag008 == "MoveHpRequirementFailed");
        Assert.True(failure.RequiresConfirmation);
        Assert.Equal("But it failed!", failure.After.Message);
        Assert.DoesNotContain(visual.Pending, clip => clip.Kind is BattleVisualKind003.Move or BattleVisualKind003.Impact or BattleVisualKind003.Hp);
    }

    [Fact]
    public void HelpingHandFailureHasTheSourceWaitsWithoutAnAttackAnimationOrImpact()
    {
        var before = Snapshot();
        var visual = Ready(before);
        visual.Commit(before, before, Turn(new(true, false, MoveId.HelpingHand, null, null), NoAction, 60, 60));
        var announcement = visual.Pending[0];
        Assert.Equal("Mudkip used Helping Hand!", announcement.After.Message);
        Assert.Equal(32, announcement.Duration);
        var failure = Assert.Single(visual.Pending, clip => clip.MessageTag008 == "HelpingHandFailed");
        Assert.Equal("But it failed!", failure.After.Message);
        Assert.Equal(64, failure.Duration);
        Assert.False(failure.RequiresConfirmation);
        Assert.DoesNotContain(visual.Pending, clip => clip.Kind is BattleVisualKind003.Move or BattleVisualKind003.Impact);
    }

    [Fact]
    public void TwoTurnVisibilityFollowsConfirmedResultsAndTheReleaseReturnsTheSprite()
    {
        var before=Snapshot();var charged=before with { PlayerAirborne002=true };
        var visual=Ready(before);
        var charge=new ActionResult(true,true,MoveId.Bounce,null,null,TwoTurn002:new(true));
        var avoided=new ActionResult(true,false,MoveId.AerialAce,null,null,AvoidedAirborne002:true);
        visual.Commit(before,charged,Turn(charge,avoided,60,60));
        Assert.Contains(visual.Pending,c=>c.MessageTag008=="AirborneAvoided" && c.RequiresConfirmation);
        Assert.DoesNotContain(visual.Pending,c=>c.Kind==BattleVisualKind003.Move);
        visual.CompleteForTest();Assert.False(visual.Sample.PlayerVisible);Assert.True(visual.Sample.OpponentVisible);
        var release=new ActionResult(true,false,MoveId.Bounce,null,null,TwoTurn002:new(false));
        visual.Commit(charged,before,Turn(release,NoAction,60,60));
        visual.CompleteForTest();Assert.True(visual.Sample.PlayerVisible);
    }

    private static readonly Sfc32State Rng = new(11,22,33,44,1);
    private static readonly ActionResult NoAction = new(false,false,null,null,null);

    private static CampaignBattleSnapshot Snapshot(string owner="battle-a",ushort hp=60,ushort foeHp=60)
        =>new(owner,1,"Actions",0,true,0,0,"Choose an action.",SpeciesId.Mudkip,SpeciesId.Treecko,
            20,20,hp,60,foeHp,60,
            [new(MoveId.Tackle,"Tackle",35,35)],null,Rng)
        {
            PlayerIdentity003=100,OpponentIdentity003=200,
            PlayerName="Mudkip",OpponentName="Treecko"
        };

    private static BattleVisualPlayback003 Ready(CampaignBattleSnapshot before)
    {
        var visual=new BattleVisualPlayback003();
        visual.Observe(before,false);visual.CompleteForTest();
        Assert.False(visual.Busy);Assert.Equal(before,visual.Sample.Snapshot);
        return visual;
    }

    private static ActionResult Damage(MoveId move,uint hp,bool hit=true)
        =>new(true,hit,move,new(hp,100,false,1,(11,22,33,44)),null);

    private static TurnResult Turn(ActionResult player,ActionResult foe,ushort hp,ushort foeHp,
        BattleStatus status=BattleStatus.AwaitingAction,IReadOnlyList<bool>? order=null)
        =>new(player,foe,status,hp,foeHp,(11,22,33,44))
        {PlayerActionOrder003=order??new[]{true,false}};

    private static void FinishCurrent(BattleVisualPlayback003 visual)
    {
        var sample=visual.Sample;
        Assert.NotNull(sample.Event);
        visual.Advance(sample.Event!.Duration-sample.Tick);
    }

    [Fact]
    public void UnprojectedMovesKeepUnavailableAudioProvenance()
    {
        var before=Snapshot();var visual=Ready(before);
        visual.Commit(before,before,Turn(new(true,false,MoveId.Scratch,null,null),NoAction,60,60));
        var move=Assert.Single(visual.Pending);
        Assert.Equal("move:Scratch:Move",move.Sound.Cue);
        Assert.Equal(BattleSoundAvailability003.NotAvailable,move.Sound.Availability);
    }

    [Fact]
    public void SnapshotRefreshDoesNotEnqueueAnotherEntranceOrReplayAConfirmedMove()
    {
        var before=Snapshot();var visual=new BattleVisualPlayback003();
        visual.Observe(before,true,"TRAINER_RICK",1);
        var initial=visual.Pending.ToArray();
        Assert.Equal(new[]{BattleVisualKind003.Transition,BattleVisualKind003.SceneReveal,BattleVisualKind003.TrainerEntrance,BattleVisualKind003.Message,
            BattleVisualKind003.TrainerExit,BattleVisualKind003.SendOut,BattleVisualKind003.Message,BattleVisualKind003.SendOut},initial.Select(e=>e.Kind));
        Assert.Equal(17,initial[1].Duration);
        Assert.Equal(35,initial[4].Duration);
        Assert.Same(initial[4].NativeSendOut002,initial[5].NativeSendOut002);
        Assert.Equal(35,initial[5].NativeSendOutOffset002);
        Assert.All(initial.Where(e=>e.Kind==BattleVisualKind003.SendOut),e=>
            Assert.Equal(e.NativeSendOut002!.Duration-e.NativeSendOutOffset002,e.Duration));
        Assert.Equal(initial[1].After.Message,initial[2].After.Message);
        Assert.Equal(initial[4].After.Message,initial[5].After.Message);
        Assert.Equal("TrainerChallenge",initial[3].MessageTag008);Assert.Equal("TrainerSendOut",initial[6].MessageTag008);
        Assert.Equal(new[]{1,0},initial.Where(e=>e.Kind==BattleVisualKind003.SendOut).Select(e=>e.Actor));
        for(int i=0;i<10;i++)visual.Observe(before with{Revision=i+2},true,"TRAINER_RICK",1);
        Assert.Equal(initial.Select(e=>e.Id),visual.Pending.Select(e=>e.Id));
        visual.CompleteForTest();long completed=visual.CompletedEvents;
        var after=before with{Revision=12,OpponentHp=40};
        visual.Commit(before,after,Turn(Damage(MoveId.Tackle,20),NoAction,60,40));
        var ids=visual.Pending.Select(e=>e.Id).ToArray();
        for(int i=0;i<10;i++)visual.Observe(after,true,"TRAINER_RICK",1);
        Assert.Equal(ids,visual.Pending.Select(e=>e.Id));
        visual.CompleteForTest();
        Assert.Equal(completed+3,visual.CompletedEvents);
        visual.Observe(after,true,"TRAINER_RICK",1);
        Assert.False(visual.Busy);Assert.Empty(visual.Pending);
        Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void WildEntranceHasNoOpponentThrowAndSettlesBeforeThePlayersThrow()
    {
        var visual = new BattleVisualPlayback003();
        var before=Snapshot();visual.Observe(before,false);
        Assert.Equal(new[] { BattleVisualKind003.Transition, BattleVisualKind003.SceneReveal,
            BattleVisualKind003.WildEntrance, BattleVisualKind003.AppearanceMessage, BattleVisualKind003.SendOut },visual.Pending.Select(e=>e.Kind));
        Assert.Equal(1,visual.Pending[2].Actor);
        Assert.Equal(0,visual.Pending[4].Actor);
        Assert.Equal(92,visual.Pending[4].NativeSendOut002!.CryTick);
        Assert.Equal(SpeciesId.Mudkip,visual.Pending[4].NativeSendOut002!.Species);
        FinishCurrent(visual);
        FinishCurrent(visual);
        Assert.False(visual.Sample.OpponentVisible);
        FinishCurrent(visual);
        Assert.True(visual.Sample.OpponentVisible);
        Assert.True(visual.WaitingForConfirmation);
        Assert.False(visual.Sample.PlayerVisible);
        Assert.Equal("Wild Treecko appeared!",visual.Sample.Snapshot!.Message);
        var waiting=JsonSerializer.Serialize(visual.Sample);
        visual.Advance(100_000);
        Assert.Equal(waiting,JsonSerializer.Serialize(visual.Sample));
        Assert.Throws<InvalidOperationException>(()=>visual.Commit(Snapshot(),Snapshot(),null));
        Assert.True(visual.ConfirmMessage());
        Assert.False(visual.ConfirmMessage());
        Assert.Equal(BattleVisualKind003.SendOut,visual.Sample.Event!.Kind);
        Assert.Equal(Rng,visual.Sample.Snapshot!.RandomState);
        visual.CompleteForTest();
        Assert.Equal(before,visual.Sample.Snapshot);
    }

    [Fact]
    public void DamageWaitsForNativeTackleAndItsFeedbackThenInterpolatesTheConfirmedHp()
    {
        var before=Snapshot();var after=before with{Revision=2,OpponentHp=40};
        var visual=Ready(before);
        visual.Commit(before,after,Turn(Damage(MoveId.Tackle,20),NoAction,60,40));
        Assert.Equal(new[]{BattleVisualKind003.Move,BattleVisualKind003.HitFeedback104,BattleVisualKind003.Hp},visual.Pending.Select(e=>e.Kind));
        Assert.Equal(60,visual.Sample.Snapshot!.OpponentHp);
        visual.Advance(12);Assert.Equal(60,visual.Sample.Snapshot!.OpponentHp);
        FinishCurrent(visual);Assert.Equal(BattleVisualKind003.HitFeedback104,visual.Sample.Event!.Kind);
        Assert.Equal(60,visual.Sample.Snapshot!.OpponentHp);
        FinishCurrent(visual);Assert.Equal(BattleVisualKind003.Hp,visual.Sample.Event!.Kind);
        Assert.Equal(60,visual.Sample.Snapshot!.OpponentHp);
        visual.Advance(10);Assert.Equal(50,visual.Sample.Snapshot!.OpponentHp);
        visual.Advance(10);Assert.False(visual.Busy);Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void ARejectedUnchangedCommandCannotAnimateAMoveOrAWithdrawal()
    {
        var before=Snapshot();var visual=Ready(before);long completed=visual.CompletedEvents;
        visual.Commit(before,before,null);
        Assert.False(visual.Busy);Assert.Empty(visual.Pending);
        Assert.Equal(completed,visual.CompletedEvents);Assert.Equal(before,visual.Sample.Snapshot);
    }

    [Fact]
    public void SuccessfulEscapeWithoutAnAttackCannotReuseDamageOrFaintingFromAnEarlierBattle()
    {
        var visual=Ready(Snapshot(hp:60));
        var previous=Snapshot(hp:60);
        visual.Commit(previous,previous with{OpponentHp=0,Outcome="Won"},
            Turn(Damage(MoveId.Tackle,60),NoAction,60,0,BattleStatus.Won));
        visual.CompleteForTest();
        visual.Observe(null,false);visual.CompleteForTest();
        var current=Snapshot(hp:15) with{ExecutionId="next-wild",PlayerMaxHp=15,PlayerIdentity003=301};
        visual.Observe(current,false);visual.CompleteForTest();
        var escaped=current with{Revision=2,Outcome="Escaped",Message="Got away safely!"};
        visual.Commit(current,escaped,null);
        Assert.Empty(visual.Pending);
        Assert.Equal(escaped,visual.Sample.Snapshot);
        Assert.Equal(48,BattleLayout001.HpFill(visual.Sample.Snapshot!.PlayerHp,
            visual.Sample.Snapshot.PlayerMaxHp,48));
    }

    [Fact]
    public void SameSpeciesIdentitySwitchStillRecallsBeforeSendingTheNewMember()
    {
        var before=Snapshot();var after=before with{Revision=2,PlayerIdentity003=101};
        var visual=Ready(before);visual.Commit(before,after,null);
        Assert.Equal(before.Player,after.Player);
        var events=visual.Pending.ToArray();
        Assert.Equal(new[]{BattleVisualKind003.Recall,BattleVisualKind003.SendOut},events.Select(e=>e.Kind));
        Assert.All(events,e=>Assert.Equal(0,e.Actor));
        Assert.Equal((uint)100,events[0].Before.PlayerIdentity003);
        Assert.Equal((uint)101,events[1].After.PlayerIdentity003);
        Assert.DoesNotContain(events,e=>e.Kind is BattleVisualKind003.Move or BattleVisualKind003.Impact);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void ADefeatedOpponentFaintsBeforeTheReplacementAppears()
    {
        var before=Snapshot(foeHp:20);
        var after=before with{Revision=2,OpponentIdentity003=201,OpponentHp=60};
        var visual=Ready(before);
        visual.Commit(before,after,Turn(Damage(MoveId.Tackle,20),NoAction,60,0,BattleStatus.Won));
        var events=visual.Pending.ToArray();
        Assert.Equal(new[]{BattleVisualKind003.Move,BattleVisualKind003.HitFeedback104,
            BattleVisualKind003.Hp,BattleVisualKind003.Faint,BattleVisualKind003.Message,BattleVisualKind003.Settle,BattleVisualKind003.SendOut,
            BattleVisualKind003.Message,BattleVisualKind003.Settle},events.Select(e=>e.Kind));
        Assert.DoesNotContain(events,e=>e.Kind==BattleVisualKind003.Recall);
        var faint = events.Single(e=>e.Kind==BattleVisualKind003.Faint);
        Assert.Equal((uint)200,faint.Before.OpponentIdentity003);
        Assert.Equal((ushort)0,faint.Before.OpponentHp);
        Assert.Equal(84,faint.Duration); // Treecko front offset 8, source print at F84.
        Assert.Equal(faint.Id, events[5].WaitForKnockout002);
        Assert.Equal(90, SourceKnockoutReaction002.For(faint)!.WaitCompleteTick); // Mudkip H_SLIDE, variant0.
        Assert.Equal("SE_FAINT",faint.Sound.Cue);
        Assert.DoesNotContain("fainted!",faint.After.Message);
        Assert.Contains("fainted!",events.Single(e=>e.MessageTag008=="Faint").After.Message);
        Assert.Equal((uint)201,events.Last().After.OpponentIdentity003);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void KnockoutAbilityUsesTheSharedPopupAndAttackAnimationBeforeReplacement()
    {
        var before = Snapshot(foeHp:20);
        var after = before with { Revision = 2, OpponentIdentity003 = 201, OpponentHp = 60 };
        var visual = Ready(before);
        var action = Damage(MoveId.Tackle, 20) with
        {
            KnockoutBoost = new(0, SourceSpeciesAbilityRules110.Moxie, new(Stat.Attack, null, 1, 6, 7))
        };
        visual.Commit(before, after, Turn(action, NoAction, 60, 0, BattleStatus.Won));

        var clips = visual.Pending.ToArray();
        var faint = Assert.Single(clips, clip => clip.MessageTag008 == "Faint");
        var popup = Assert.Single(clips, clip => clip.AbilityPopupName == "Moxie");
        var animation = Assert.Single(clips, clip => clip.Kind == BattleVisualKind003.StatChange002);
        var message = Assert.Single(clips, clip => clip.MessageTag008 == "KnockoutAbilityBoost");
        var replacement = Assert.Single(clips, clip => clip.Kind == BattleVisualKind003.SendOut);
        Assert.True(faint.Id < popup.Id && popup.Id < animation.Id && animation.Id < message.Id
            && message.Id < replacement.Id);
        Assert.Equal(SourceAbilityPopup106.Sound, popup.Sound.Cue);
        Assert.Equal(new SourceStatItemPresentation002(Stat.Attack, 1), animation.StatChange002);
        Assert.EndsWith("Attack rose!", message.After.Message);

        for (int tick = 0; tick < 400 && visual.Sample.Event?.Id != popup.Id; tick++)
            if (!visual.ConfirmMessage()) visual.Advance();
        Assert.Equal(popup.Id, visual.Sample.Event?.Id);
        Assert.Equal("Moxie", Assert.Single(visual.Sample.AbilityPopups106!).Ability);
        visual.Advance(SourceAbilityPopup106.IntroPause);
        Assert.Equal(animation.Id, visual.Sample.Event?.Id);
        Assert.Equal(SourceAbilityPopup106.IntroPause, Assert.Single(visual.Sample.AbilityPopups106!).Tick);
        visual.CompleteForTest();
        Assert.Equal(after, visual.Sample.Snapshot);
    }

    [Fact]
    public void SwitchInUsesTheEntryStatusBeforeAnOpponentCanInflictPoison()
    {
        var before = Snapshot();
        var after = before with { Revision = 2, PlayerIdentity003 = 101, PlayerHp = 25,
            PlayerEntryHp003 = 60, PlayerEntryStatus002 = PrimaryStatusCondition.None,
            PlayerStatus = PrimaryStatusCondition.Poison };
        var visual = Ready(before);
        visual.Commit(before,after,Turn(NoAction,Damage(MoveId.Tackle,35),25,60));
        var send = Assert.Single(visual.Pending,e=>e.Kind==BattleVisualKind003.SendOut);
        Assert.Equal((ushort)60,send.After.PlayerHp);
        Assert.Equal(PrimaryStatusCondition.None,send.After.PlayerStatus);
        visual.CompleteForTest();
        Assert.Equal(after,visual.Sample.Snapshot);
        Assert.Equal(PrimaryStatusCondition.Poison,visual.Sample.Snapshot!.PlayerStatus);
    }

    [Fact]
    public void ResolvedActionOrderIsPreservedInsteadOfAssumingPlayerFirst()
    {
        var before=Snapshot();var after=before with{PlayerHp=53,OpponentHp=49,Revision=2};
        var visual=Ready(before);
        visual.Commit(before,after,Turn(Damage(MoveId.Tackle,11),Damage(MoveId.Pound,7),53,49,
            order:new[]{false,true}));
        Assert.Equal(new[]{1,0},visual.Pending.Where(e=>e.Kind==BattleVisualKind003.Move).Select(e=>e.Actor));
        Assert.Equal(new[]{MoveId.Pound,MoveId.Tackle},visual.Pending.Where(e=>e.Kind==BattleVisualKind003.Move).Select(e=>e.Move!.Value));
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void MissedTackleTakesSourceFailureWaitWithoutMovingOrImpact()
    {
        var before=Snapshot();var after=before with{Revision=2};var visual=Ready(before);
        visual.Commit(before,after,Turn(new(true,false,MoveId.Tackle,null,null),NoAction,60,60));
        var wait=Assert.Single(visual.Pending);Assert.Equal(BattleVisualKind003.Outcome,wait.Kind);
        Assert.Equal(32,wait.Duration);Assert.Null(wait.Move);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void SeparateResidualHpEventsCannotRevealTheOtherSidesHpPrematurely()
    {
        var before=Snapshot();var after=before with{Revision=2,PlayerHp=50,OpponentHp=40};
        var visual=Ready(before);
        // A confirmed residual-only boundary: both deltas must display, but
        // neither is recalculated by this presentation test or by the renderer.
        visual.Commit(before,after,Turn(NoAction,NoAction,50,40));
        var hp=visual.Pending.Where(e=>e.Kind==BattleVisualKind003.Hp).ToArray();
        Assert.Equal(2,hp.Length);
        Assert.Equal(0,hp[0].Actor);Assert.Equal(1,hp[1].Actor);
        Assert.Equal(60,hp[0].Before.PlayerHp);Assert.Equal(50,hp[0].After.PlayerHp);
        Assert.Equal(60,hp[0].After.OpponentHp);
        Assert.Equal(60,hp[1].Before.OpponentHp);Assert.Equal(40,hp[1].After.OpponentHp);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Fact]
    public void MultihitShowsExactlyTheConfirmedAppliedHits()
    {
        var before=Snapshot();var after=before with{Revision=2,OpponentHp=30};
        var action=Damage(MoveId.DoubleSlap,10);
        Strike067[] hits=
        [
            new(1,60,60,60,50,Rng,Rng,action),
            new(2,60,60,50,40,Rng,Rng,action),
            new(3,60,60,40,30,Rng,Rng,action)
        ];
        var confirmed=new ActionResult(true,true,MoveId.DoubleSlap,null,null,
            FixedStrikes:new(0,1,3,3,30,"Completed",hits));
        var visual=Ready(before);visual.Commit(before,after,Turn(confirmed,NoAction,60,30));
        Assert.Single(visual.Pending,e=>e.Kind==BattleVisualKind003.Move);
        Assert.Equal(new[]{0,1,2},visual.Pending.Where(e=>e.Kind==BattleVisualKind003.Impact).Select(e=>e.ImpactIndex));
        var hp=visual.Pending.Where(e=>e.Kind==BattleVisualKind003.Hp).ToArray();
        Assert.Equal(new ushort[]{60,50,40},hp.Select(e=>e.Before.OpponentHp));
        Assert.Equal(new ushort[]{50,40,30},hp.Select(e=>e.After.OpponentHp));
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecoveryAndDrainDisplayConfirmedAmountsWithoutChangingTheDomain(bool recovery)
    {
        var before=Snapshot(hp:30);var after=before with{Revision=2,PlayerHp=40,OpponentHp=recovery?(ushort)60:(ushort)40};
        ActionResult action=recovery
            ?new(true,true,MoveId.Recover,null,null,Recovery:new(0,30,40,10,10,"Restored"))
            :new(true,true,MoveId.Absorb,new(20,100,false,1,(11,22,33,44)),null,DrainHealHp:10);
        var visual=Ready(before);visual.Commit(before,after,Turn(action,NoAction,40,after.OpponentHp));
        var heal=Assert.Single(visual.Pending,e=>e.Kind==BattleVisualKind003.Recovery);
        Assert.Equal(0,heal.Actor);Assert.Equal(30,heal.Before.PlayerHp);Assert.Equal(40,heal.After.PlayerHp);
        visual.CompleteForTest();Assert.Equal(after,visual.Sample.Snapshot);
        Assert.Equal((ushort)30,before.PlayerHp);Assert.Equal(Rng,before.RandomState);Assert.Equal(Rng,after.RandomState);
    }

    [Fact]
    public void HealPulseAnimatesTheRecipientsHpAndAcknowledgesAFullRecipient()
    {
        var before = Snapshot(hp: 30) with { OpponentHp = 30 };
        var after = before with { Revision = 2, OpponentHp = 60 };
        var action = new ActionResult(true, true, MoveId.HealPulse, null, null,
            Recovery: new(1, 30, 60, 30, 30, "Recovered"));
        var visual = Ready(before);
        visual.Commit(before, after, Turn(action, NoAction, 30, 60));

        var recovery = Assert.Single(visual.Pending, entry => entry.Kind == BattleVisualKind003.Recovery);
        Assert.Equal(1, recovery.Actor);
        Assert.Equal(30, recovery.Before.OpponentHp);
        Assert.Equal(60, recovery.After.OpponentHp);
        Assert.Equal(30, recovery.After.PlayerHp);
        Assert.Contains(visual.Pending, entry => entry.MessageTag008 == "TargetRecovered" && entry.Actor == 1);
        visual.CompleteForTest();
        Assert.Equal(after, visual.Sample.Snapshot);

        var failed = action with { Hit = false, Recovery = new(1, 60, 60, 30, 0, "AlreadyAtFullHp") };
        var full = after with { Revision = 3 };
        visual.Commit(after, full, Turn(failed, NoAction, 30, 60));
        Assert.DoesNotContain(visual.Pending, entry => entry.Kind == BattleVisualKind003.Recovery);
        Assert.Contains(visual.Pending, entry => entry.MessageTag008 == "TargetAtFullHp" && entry.Actor == 1);
    }

    [Fact]
    public void FastPlaybackAndSingleTicksHaveTheSameFinalSnapshotAndEventCount()
    {
        var before=Snapshot(hp:30);var after=before with{Revision=2,PlayerHp=40,OpponentHp=40};
        string beforeBytes=JsonSerializer.Serialize(before),afterBytes=JsonSerializer.Serialize(after);
        var turn=Turn(new(true,true,MoveId.Absorb,new(20,100,false,1,(11,22,33,44)),null,DrainHealHp:10),NoAction,40,40);
        var slow=Ready(before);var fast=Ready(before);
        slow.Commit(before,after,turn);fast.Commit(before,after,turn);
        int guard=0;while(slow.Busy&&guard++<1000)slow.Advance();
        Assert.False(slow.Busy);fast.CompleteForTest();
        Assert.Equal(after,slow.Sample.Snapshot);Assert.Equal(slow.Sample.Snapshot,fast.Sample.Snapshot);
        Assert.Equal(slow.CompletedEvents,fast.CompletedEvents);
        Assert.Equal(beforeBytes,JsonSerializer.Serialize(before));Assert.Equal(afterBytes,JsonSerializer.Serialize(after));
        Assert.Equal(Rng,slow.Sample.Snapshot!.RandomState);
    }

    [Fact]
    public void EventIdsAreUniqueAndCancellationClearsPresentationBeforeAnotherEncounter()
    {
        var before=Snapshot();var visual=new BattleVisualPlayback003();visual.Observe(before,true,"TRAINER_RICK");
        var ids=visual.Pending.Select(e=>e.Id).ToArray();Assert.Equal(ids.Length,ids.Distinct().Count());
        visual.Advance(7);visual.Cancel();
        Assert.False(visual.Busy);Assert.Empty(visual.Pending);Assert.Null(visual.Sample.Snapshot);Assert.Null(visual.Sample.Event);
        visual.Observe(before with{ExecutionId="battle-b"},false);
        Assert.All(visual.Pending,e=>Assert.True(e.Id>ids.Max()));
        visual.CompleteForTest();Assert.False(visual.Busy);
    }

    [Fact]
    public void ReturningToWorldStaysVisibleUntilReturnCompletesThenClearsEverything()
    {
        var before=Snapshot();var visual=Ready(before);
        visual.Observe(null,false);
        Assert.Equal(new[]{BattleVisualKind003.Outcome,BattleVisualKind003.Return},visual.Pending.Select(e=>e.Kind));
        Assert.NotNull(visual.Sample.Snapshot);
        FinishCurrent(visual);Assert.Equal(BattleVisualKind003.Return,visual.Sample.Event!.Kind);
        Assert.NotNull(visual.Sample.Snapshot);
        FinishCurrent(visual);
        Assert.False(visual.Busy);Assert.Empty(visual.Pending);Assert.Null(visual.Sample.Snapshot);
        visual.Observe(null,false);Assert.False(visual.Busy);Assert.Empty(visual.Pending);
    }

    [Fact]
    public void SurvivorContinuesDuringTheFaintPromptAndTheFollowingWaitUsesTheSameClock()
    {
        var before = Snapshot(foeHp: 10) with { Player = SpeciesId.Zigzagoon, PlayerIdentity003 = 2,
            Opponent = SpeciesId.Ralts, PlayerName = "ZIGZAGOON", OpponentName = "RALTS" };
        var after = before with { Revision = 2, OpponentHp = 0, Outcome = "Won" };
        var visual = Ready(before);
        visual.Commit(before, after, Turn(Damage(MoveId.Tackle, 10), NoAction, 60, 0, BattleStatus.Won));
        // Exercise the existing headless Advance entry point with no render
        // clock supplied. Presentation still drives the one native clock.
        for (int i = 0; i < 200 && visual.Sample.Event?.Kind != BattleVisualKind003.Faint; i++) visual.Advance();
        Assert.Equal(BattleVisualKind003.Faint, visual.Sample.Event!.Kind);
        for (int i = 0; i < 84; i++) visual.Advance();
        Assert.Equal("Faint", visual.Sample.Event!.MessageTag008);
        var reaction = Assert.Single(visual.Sample.Knockout002!);
        Assert.Equal(84, reaction.Tick);
        Assert.Equal(new SourceKnockoutReaction002.Pose(2, 2, 2, false), reaction.Reaction.At(reaction.Tick));
        Assert.True(visual.ConfirmMessage());
        Assert.NotNull(visual.Sample.Event!.WaitForKnockout002);
        visual.AdvanceSceneClock002(20);
        visual.Advance();
        Assert.Equal(104, Assert.Single(visual.Sample.Knockout002!).Tick);
        Assert.NotNull(visual.Sample.Event!.WaitForKnockout002);
        visual.AdvanceSceneClock002(); visual.Advance();
        Assert.Equal(105, Assert.Single(visual.Sample.Knockout002!).Tick);
        Assert.NotNull(visual.Sample.Event!.WaitForKnockout002);
        visual.AdvanceSceneClock002(); visual.Advance();
        Assert.Null(visual.Sample.Event?.WaitForKnockout002);
        Assert.Equal(before.RandomState, visual.Sample.Snapshot!.RandomState);
        visual.CompleteForTest();
        Assert.Equal(after, visual.Sample.Snapshot);
        visual.Cancel();
        Assert.Null(visual.Sample.Knockout002);
    }

    [Fact]
    public void RotatingBackSurvivorFinishesBothDipsBeforeTheFaintContinuation()
    {
        var before = Snapshot(foeHp: 10) with
        {
            Player = (SpeciesId)273, PlayerIdentity003 = 2, PlayerName = "SEEDOT",
            Opponent = SpeciesId.Ralts, OpponentName = "RALTS"
        };
        var after = before with { Revision = 2, OpponentHp = 0, Outcome = "Won" };
        var visual = Ready(before);
        visual.Commit(before, after, Turn(Damage(MoveId.Tackle, 10), NoAction, 60, 0, BattleStatus.Won));
        for (int i = 0; i < 200 && visual.Sample.Event?.Kind != BattleVisualKind003.Faint; i++)
            visual.Advance();
        Assert.Equal(BattleVisualKind003.Faint, visual.Sample.Event!.Kind);
        Assert.Equal(84, visual.Sample.Event.Duration);
        visual.Advance(84);
        Assert.Equal("Faint", visual.Sample.Event!.MessageTag008);
        Assert.True(visual.ConfirmMessage());
        var wait = visual.Sample.Event!;
        Assert.NotNull(wait.WaitForKnockout002);
        visual.Advance(14);
        var halfway = Assert.Single(visual.Sample.Knockout002!);
        Assert.Equal(98, halfway.Tick);
        Assert.Equal(SourceAffinePose002.Identity with { DoubleSize = true }, halfway.Reaction.AffineAt(98));
        Assert.Equal(wait.Id, visual.Sample.Event!.Id);
        visual.Advance(32);
        var complete = Assert.Single(visual.Sample.Knockout002!);
        Assert.Equal(130, complete.Tick);
        Assert.True(complete.Reaction.At(130).CallbackEnded);
        Assert.Equal(wait.Id, visual.Sample.Event!.Id);
        visual.Advance();
        Assert.Null(visual.Sample.Event?.WaitForKnockout002);
        Assert.Equal(before.RandomState, visual.Sample.Snapshot!.RandomState);
        visual.CompleteForTest();
        Assert.Equal(after, visual.Sample.Snapshot);
    }

    [Fact]
    public void FrontSurvivorKeepsItsImageTrackDuringTheMessageAndBlocksUntilTheSourceTaskFinishes()
    {
        var before = Snapshot(hp: 10, foeHp: 10) with { Player = SpeciesId.Ralts, Opponent = SpeciesId.Zigzagoon,
            PlayerName = "RALTS", OpponentName = "ZIGZAGOON", OpponentIdentity003 = 1 };
        var after = before with { Revision = 2, PlayerHp = 0, Outcome = "Lost" };
        var visual = Ready(before);
        visual.Commit(before, after, Turn(NoAction, Damage(MoveId.Tackle, 10), 0, 10, BattleStatus.Lost));
        for (int i = 0; i < 200 && visual.Sample.Event?.Kind != BattleVisualKind003.Faint; i++) visual.Advance();
        Assert.Equal(BattleVisualKind003.Faint, visual.Sample.Event!.Kind);
        Assert.Equal(82, visual.Sample.Event.Duration); // Ralts backYOffset15,14fall steps, destroy80 then print82.
        visual.Advance(82);
        Assert.Equal("Faint", visual.Sample.Event!.MessageTag008);
        Assert.True(visual.ConfirmMessage());
        Assert.NotNull(visual.Sample.Event!.WaitForKnockout002);
        visual.AdvanceSceneClock002(11); visual.Advance();
        var reaction = Assert.Single(visual.Sample.Knockout002!);
        Assert.Equal(93, reaction.Tick);
        Assert.Equal(1, reaction.Reaction.GraphicFrameAt(reaction.Tick));
        visual.AdvanceSceneClock002(20); visual.Advance();
        Assert.NotNull(visual.Sample.Event!.WaitForKnockout002);
        Assert.Equal(113, Assert.Single(visual.Sample.Knockout002!).Tick);
        visual.AdvanceSceneClock002(); visual.Advance();
        Assert.Null(visual.Sample.Event?.WaitForKnockout002);
        Assert.Equal(before.RandomState, visual.Sample.Snapshot!.RandomState);
        visual.CompleteForTest();
        Assert.Equal(after, visual.Sample.Snapshot);
        visual.Cancel(); Assert.Null(visual.Sample.Knockout002);
    }

    [Fact]
    public void CommandsCannotCommitWhileAnEntranceOrAnotherPresentationIsPending()
    {
        var before=Snapshot();var visual=new BattleVisualPlayback003();visual.Observe(before,false);
        var ids=visual.Pending.Select(e=>e.Id).ToArray();
        Assert.Throws<InvalidOperationException>(()=>visual.Commit(before,before,null));
        Assert.Equal(ids,visual.Pending.Select(e=>e.Id));
        Assert.Throws<ArgumentOutOfRangeException>(()=>visual.Advance(-1));
    }
}
