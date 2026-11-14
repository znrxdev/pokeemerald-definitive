using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignCapture006Tests
{
    // Controlled transaction fixtures, not campaign acquisition evidence.
    internal static (ApplicationGameState State, PartyPokemon Wild) Fixture(int count=1, bool obtained=true)
    {
        var shell=LegalNewGameTests.New(); var state=shell.GameState;
        var random=new Sfc32Random(42);
        for(int i=0;i<count;i++)
        {
            var mon=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Mudkip,5,ref random) with
            {Personality=(uint)(100+i),OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId,
                Origin005=new("HOENN",0,5,16,3,1,70,0,0,false,false)};
            state.Party.Add(mon);
        }
        state.Party.SelectActive(0);
        state.CampaignServices005!.Acquisition006!.Pokedex!.RegisterCaught(SpeciesId.Mudkip);
        if(obtained)state.CampaignServices005.Acquisition006.ReceiveSourcePokedex();
        var wild=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Zigzagoon,2,ref random) with
        {Personality=999,OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId,
            Origin005=new("HOENN",0,2,16,3,1,70,0,0,false,false)};
        return(state,wild);
    }

    // Independent SFC32 transition, without Sfc32Random or Battle's preparation.
    private static ushort Next(ref Sfc32State s)
    {
        uint result=unchecked(s.A+s.B+s.Counter);
        s=new(s.B^(s.B>>9),unchecked(s.C*9),unchecked(result+((s.C<<21)|(s.C>>11))),unchecked(s.Counter+s.Stream),s.Stream);
        return (ushort)(result>>16);
    }

    [Theory][InlineData(ItemId.PokeBall)][InlineData(ItemId.GreatBall)][InlineData(ItemId.UltraBall)][InlineData(ItemId.MasterBall)][InlineData(ItemId.PremierBall)]
    public void CaptureBorrowsPersistentOwnersConsumesOnceAndAddsTheExactAcquiredPokemon(ItemId ball)
    {
        var (state,wild)=Fixture(); state.Inventory.TryAdd(ball,2);
        var session=new EncounterBattleSession067("unit",state,wild,new(0,1),captureAllowed:true);
        var originalPlayer=state.Party.Active!;
        var before=state.RandomState;var expected=before;_=Next(ref expected);_=Next(ref expected);
        var result=session.Submit(new("unit",0,EncounterActionKind.Item,Item:ball));
        Assert.True(result.Accepted,result.Reason);Assert.True(result.Capture!.Value.Success);
        Assert.Equal(before.Counter+2,state.RandomState.Counter);Assert.Equal(expected,state.RandomState);
        Assert.Equal(EncounterOutcome.Captured,result.Outcome);Assert.Equal(1,state.Inventory.Count(ball));
        Assert.Same(state.CampaignServices005!.Storage,session.Storage);
        Assert.Same(state.CampaignServices005.Acquisition006!.Pokedex,session.Pokedex);
        var caught=state.Party.Slots[1]!;
        Assert.Equal(wild.Pokemon,caught.Pokemon);Assert.Equal(wild.Personality,caught.Personality);
        Assert.Equal(wild.CurrentHp,caught.CurrentHp);Assert.Equal(wild.Status,caught.Status);
        Assert.Equal(wild.Moves,caught.Moves);Assert.Equal(wild.OriginalTrainerId,caught.OriginalTrainerId);
        Assert.Equal(wild.Origin005! with{BallId=(byte)ball},caught.Origin005);
        Assert.Contains(SpeciesId.Zigzagoon,session.Pokedex.Seen);Assert.Contains(SpeciesId.Zigzagoon,session.Pokedex.Caught);
        Assert.Equal(originalPlayer.Moves,state.Party.Active!.Moves);Assert.Equal(originalPlayer.CurrentHp,state.Party.Active.CurrentHp);
        Assert.False(session.Submit(new("unit",0,EncounterActionKind.Item,Item:ball)).Accepted);
        Assert.Equal(expected,state.RandomState);Assert.Equal(1,state.Inventory.Count(ball));Assert.Equal(2,state.Party.Count);
    }

    [Fact]
    public void CapturedRaltsKeepsItsOriginalTraceAbility()
    {
        var (state, specimen) = Fixture();
        var random = new Sfc32Random(11);
        var generated = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Ralts, 4, ref random);
        var wild = generated with
        {
            Pokemon = generated.Pokemon with { AbilityId = 36 },
            OriginalTrainerId = specimen.OriginalTrainerId,
            Origin005 = specimen.Origin005! with { MetLevel = 4, MetLocationId = 17 },
        };
        state.Inventory.TryAdd(ItemId.MasterBall, 1);
        var before = state.RandomState;
        var session = new EncounterBattleSession067("trace-capture", state, wild, new(0, 1), captureAllowed: true);
        Assert.Equal(67, session.Battle.Opponent.AbilityId);
        Assert.Equal(before, state.RandomState);
        var capture = session.Submit(new(session.Id, session.Revision, EncounterActionKind.Item, Item: ItemId.MasterBall));
        Assert.True(capture.Capture!.Value.Success);
        Assert.Equal(wild.Pokemon, state.Party.Slots[1]!.Pokemon);
        Assert.Equal(wild.Personality, state.Party.Slots[1]!.Personality);
        Assert.Contains(SpeciesId.Ralts, session.Pokedex.Caught);
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void FullPartyWaitsForARealSharedPcPlacementAndRestoresOnlyDepositedPp(bool swap)
    {
        var (state,wild)=Fixture(6);state.Inventory.TryAdd(ItemId.PokeBall,1);
        wild=wild with{Moves=wild.Moves.Select(m=>m with{CurrentPp=1}).ToArray()};
        var session=new EncounterBattleSession067("unit",state,wild,new(0,1),captureAllowed:true);
        var caught=session.Submit(new("unit",0,EncounterActionKind.Item,Item:ItemId.PokeBall));
        Assert.True(caught.Capture!.Value.Success);Assert.Equal(EncounterOutcome.AwaitingCapturePlacement,session.Outcome);
        Assert.Equal(6,state.Party.Count);Assert.Equal(0,session.Storage.Count);Assert.True(session.RewardsPending);
        Assert.False(session.Submit(new("unit",session.Revision,EncounterActionKind.Move,Move:MoveId.Tackle)).Accepted);
        var chosen=state.Party.Slots[1]!;
        var random=state.RandomState;
        var placed=session.Submit(new("unit",session.Revision,swap?EncounterActionKind.SwapCapturedIntoParty:EncounterActionKind.SendCapturedToPc,Slot:1));
        Assert.True(placed.Accepted,placed.Reason);Assert.Equal(EncounterOutcome.Captured,session.Outcome);
        Assert.Equal(random,state.RandomState);Assert.Equal(1,session.Storage.Count);Assert.False(session.RewardsPending);
        var boxed=state.CampaignServices005!.Storage.Get(new(0,0))!;
        Assert.Equal(swap?chosen.Personality:wild.Personality,boxed.Personality);
        Assert.All(boxed.Moves,m=>Assert.Equal(m.MaxPp,m.CurrentPp));
        if(swap){Assert.Equal(wild.Personality,state.Party.Slots[1]!.Personality);Assert.All(state.Party.Slots[1]!.Moves,m=>Assert.Equal(1,m.CurrentPp));}
        Assert.False(session.Submit(new("unit",session.Revision,EncounterActionKind.SendCapturedToPc)).Accepted);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void CaptureMenuUsesPreviousDexFlagAndNamesBeforeNativePartyPlacement(bool alreadyCaught, bool swap)
    {
        var (state, wild) = Fixture(6);
        state.Inventory.TryAdd(ItemId.MasterBall, 1);
        var session = new EncounterBattleSession067("capture-menu", state, wild, new(0, 1), captureAllowed: true);
        if (alreadyCaught) session.Pokedex.RegisterCaught(wild.Pokemon.Species);
        var menu = new EncounterBattleMenu067(session);
        void Press(CampaignBattleCommand command) => Assert.True(menu.Handle(session.Id, menu.Snapshot.Revision, command));
        Press(CampaignBattleCommand.Right);   // BAG
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Right);   // Poké Balls
        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Confirm); // USE
        var presentation = Assert.Single(menu.Results).Presentation006!;
        Assert.Equal(alreadyCaught, presentation.PreviouslyCaught);
        Assert.Equal(wild.Personality, presentation.Personality);
        Assert.Equal(ItemId.MasterBall, presentation.Ball);
        Assert.True(presentation.Result.Success);
        var rng = state.RandomState;
        Press(CampaignBattleCommand.Confirm);
        if (!alreadyCaught)
        {
            Assert.Equal("CaptureDexNotice", menu.Phase);
            Press(CampaignBattleCommand.Confirm);
            Assert.Equal(SpeciesId.Zigzagoon, menu.Snapshot.CaptureDex006);
            Press(CampaignBattleCommand.Cancel);
        }
        Assert.Equal("CaptureNameQuestion", menu.Phase);
        Press(CampaignBattleCommand.Confirm);
        var editor = menu.NicknameEditor006!;
        foreach (char letter in "Scout") Assert.True(editor.Type(letter));
        editor.Submit();
        Assert.False(menu.SubmitCaptureNickname006(session.Id, menu.Snapshot.Revision - 1));
        Assert.True(menu.SubmitCaptureNickname006(session.Id, menu.Snapshot.Revision));
        Assert.Equal("CapturePlacement", menu.Phase);
        Assert.True(session.RewardsPending);
        Assert.Equal(0, session.Storage.Count);
        if (swap)
        {
            Press(CampaignBattleCommand.Confirm);
            Assert.Equal("Party", menu.Snapshot.Party005?.Page);
            Press(CampaignBattleCommand.Down);
            Press(CampaignBattleCommand.Confirm);
            Assert.Equal("Scout", state.Party.Slots[1]!.Nickname);
            Assert.Equal(wild.Personality, state.Party.Slots[1]!.Personality);
        }
        else
        {
            Press(CampaignBattleCommand.Cancel);
            Assert.Equal("Scout", session.Storage.Get(new(0, 0))!.Nickname);
            Assert.Equal(wild.Personality, session.Storage.Get(new(0, 0))!.Personality);
        }
        Assert.Equal(rng, state.RandomState);
        Assert.Equal(1, session.Storage.Count);
        Assert.False(session.RewardsPending);
    }

    [Theory]
    [InlineData(true, false, 0, 3, 443)]
    [InlineData(true, true, 1, 1, 359)]
    [InlineData(false, false, 2, 2, 335)]
    [InlineData(false, true, 0, 0, 251)]
    public void CapturePlaybackUsesTheResolvedThrowWithoutReinterpretingItsRng(
        bool success, bool critical, byte checks, int visibleShakes, int controllerTicks)
    {
        var result = new ActiveCaptureResult(true, success, checks, 255, 0, critical,
            success && critical, default, default, "contract");
        var clip = CaptureVisual006.Build(new(ItemId.PokeBall, result, SpeciesId.Poochyena, 7, false));
        Assert.Equal(controllerTicks, clip.ControllerTicks);
        Assert.Equal(visibleShakes, clip.Frames.Count(frame => frame.Phase == "NextShake"));
        Assert.Equal(new[] { "SE_BALL_BOUNCE_1", "SE_BALL_BOUNCE_2", "SE_BALL_BOUNCE_3", "SE_BALL_BOUNCE_4" },
            clip.Frames.Where(frame => frame.Cue?.StartsWith("SE_BALL_BOUNCE_", StringComparison.Ordinal) == true)
                .Select(frame => frame.Cue));
        Assert.Equal(critical ? "SE_FALL" : "SE_BALL_THROW", clip.Frames[0].Cue);
        Assert.Equal(!success, clip.Frames[^1].MonVisible);
        if (success) Assert.Equal("MUS_RG_CAUGHT_INTRO", clip.Frames[controllerTicks - 1].Cue);
        else Assert.DoesNotContain(clip.Frames, frame => frame.Cue == "MUS_RG_CAUGHT_INTRO");
    }

    [Theory][InlineData("unknown-history")][InlineData("unobtained")][InlineData("origin")][InlineData("otid")]
    public void MissingPersistentCaptureContractsRejectBeforeEntryOrRng(string mutation)
    {
        var (state,wild)=Fixture(obtained:mutation!="unobtained");
        if(mutation=="unknown-history")state.CampaignServices005!.Acquisition006=null;
        if(mutation=="origin")wild=wild with{Origin005=null};
        if(mutation=="otid")wild=wild with{OriginalTrainerId=123};
        var rng=state.RandomState;
        Assert.Throws<NotSupportedException>(()=>new EncounterBattleSession067("unit",state,wild,new(0,1),captureAllowed:true));
        Assert.Equal(rng,state.RandomState);Assert.Equal(1,state.Party.Count);
    }

    [Theory][InlineData("empty")][InlineData("duplicate")][InlineData("full")]
    public void InvalidCaptureCapacityAndInventoryLeaveTurnAndRngUntouched(string failure)
    {
        var (state,wild)=Fixture(failure=="full"?6:1);
        if(failure!="empty")state.Inventory.TryAdd(ItemId.PokeBall,1);
        if(failure=="duplicate")wild=wild with{Personality=100};
        if(failure=="full")for(int box=0;box<14;box++)for(int pos=0;pos<30;pos++)
            state.CampaignServices005!.Storage.Deposit(new(box,pos),wild with{Personality=(uint)(10000+box*30+pos)});
        var session=new EncounterBattleSession067("unit",state,wild,new(0,1),captureAllowed:true);
        var before=state.CaptureBattleRollback();
        var result=session.Submit(new("unit",0,EncounterActionKind.Item,Item:ItemId.PokeBall));
        Assert.False(result.Accepted);Assert.Equal(0,session.Revision);Assert.Equal(before.Random,state.RandomState);
        Assert.Equal(JsonSerializer.Serialize(before),JsonSerializer.Serialize(state.CaptureBattleRollback()));
    }

    [Fact]
    public void FailureAfterBallRemovalRestoresAllOwnersAndRetiresUnusableBattle()
    {
        var (state,wild)=Fixture();state.Inventory.TryAdd(ItemId.PokeBall,1);
        var session=new EncounterBattleSession067("unit",state,wild,new(0,1),captureAllowed:true);
        var before=state.CaptureBattleRollback();var dex=session.Pokedex;var pc=session.Storage;
        session.CaptureCommitProbe006=()=>
        {
            dex.RegisterCaught(SpeciesId.Poochyena);
            pc.Deposit(new(0,0),wild with{Personality=12345});
            state.Party.UpdateSlot(0,mon=>mon with{CurrentHp=1});
            _=state.Random.Next16();
            throw new InvalidOperationException("Injected commit boundary failure");
        };
        var result=session.Submit(new("unit",0,EncounterActionKind.Item,Item:ItemId.PokeBall));
        Assert.False(result.Accepted);Assert.Equal(EncounterOutcome.Interrupted,session.Outcome);
        Assert.Equal(JsonSerializer.Serialize(before),JsonSerializer.Serialize(state.CaptureBattleRollback()));
        Assert.Same(dex,state.CampaignServices005!.Acquisition006!.Pokedex);Assert.Same(pc,state.CampaignServices005.Storage);
        Assert.False(session.RewardsPending);Assert.False(session.Submit(new("unit",session.Revision,EncounterActionKind.Item,Item:ItemId.PokeBall)).Accepted);
    }

    [Fact]
    public void FailedBallMatchesIndependentShakeRngThenOneOriginalOpponentResponse()
    {
        bool exercised=false;
        for(uint seed=0;seed<64&&!exercised;seed++)
        {
            var (state,wild)=Fixture();
            var mon=new PersistentPokemon(SpeciesId.Nosepass,30,ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Nosepass).GrowthRate,30),NatureId.Hardy,new(),new(),0);
            wild=wild with{Pokemon=mon,AbilitySlot105=null,CurrentHp=mon.CalculateStats().Hp,Moves=[new((int)MoveId.WorkUp,30,30)],
                Origin005=wild.Origin005! with{MetLevel=30}};
            state.Random=new Sfc32Random(seed);state.Inventory.TryAdd(ItemId.PokeBall,1);
            var expected=state.RandomState;_=Next(ref expected);_=Next(ref expected);
            var captureBefore=expected;
            // Full HP, no status or level/badge penalty: floor(catchRate / 3).
            uint odds=SpeciesCatalog.Get(SpeciesId.Nosepass).CatchRate/3u;
            static uint Root(uint value){uint root=(uint)Math.Sqrt(value);while((ulong)(root+1)*(root+1)<=value)root++;while((ulong)root*root>value)root--;return root;}
            uint threshold=1048560/Root(Root(16711680/odds));
            int passed=0;bool success=true;
            for(int i=0;i<4;i++)if(Next(ref expected)>=threshold){success=false;break;}else passed++;
            if(success)continue;
            exercised=true;var afterShake=expected;_=Next(ref expected); // next turn tie, Work Up has no other RNG
            var session=new EncounterBattleSession067("unit",state,wild,new(8,1),captureAllowed:true);
            var hp=state.Party.Active!.CurrentHp;
            var result=session.Submit(new("unit",0,EncounterActionKind.Item,Item:ItemId.PokeBall));
            Assert.True(result.Accepted);Assert.False(result.Capture!.Value.Success);
            Assert.Equal(odds,result.Capture.Value.Odds);Assert.Equal(threshold,result.Capture.Value.ShakeThreshold);
            Assert.Equal(passed,result.Capture.Value.Checks);Assert.Equal(captureBefore,result.Capture.Value.Before);
            Assert.Equal(afterShake,result.Capture.Value.After);Assert.Equal(expected,state.RandomState);
            Assert.Equal(0,state.Inventory.Count(ItemId.PokeBall));Assert.Equal(1,state.Party.Count);
            Assert.Equal(hp,state.Party.Active.CurrentHp);Assert.DoesNotContain(SpeciesId.Nosepass,session.Pokedex.Caught);
            Assert.True(result.Turn!.Value.Opponent.Executed);Assert.Equal(MoveId.WorkUp,result.Turn.Value.Opponent.Move);
            Assert.Equal(29,session.Battle.OpponentPp[MoveId.WorkUp]);Assert.Equal(EncounterOutcome.Active,session.Outcome);
        }
        Assert.True(exercised);
    }
}
