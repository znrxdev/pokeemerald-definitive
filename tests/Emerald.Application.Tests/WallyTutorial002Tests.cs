using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Emerald.MapImport;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class WallyTutorial002Tests
{
    public static IEnumerable<object[]> IdentityVectors()
    {
        // Independent Python transcription of SFC32, PID filtering, IV bit
        // fields and stat formula. No C# generation used to obtain these values.
        yield return [0u,947923937u,new byte[]{6,15,30,2,4,5},3964400089u,new byte[]{9,8,10,16,5,31},
            new ushort[]{18,7,8,9,9,9},new Sfc32State(849796104,3358709899,2602907635,21,1),4208506024u];
        yield return [1u,1857996408u,new byte[]{26,20,28,11,18,25},4155912429u,new byte[]{16,27,17,31,13,16},
            new ushort[]{18,8,8,10,10,8},new Sfc32State(3061017998,3969809759,1186023843,21,1),2735860482u];
        yield return [67u,2784420114u,new byte[]{21,20,14,5,8,7},1938590342u,new byte[]{25,18,19,16,22,26},
            new ushort[]{19,8,8,8,11,9},new Sfc32State(1037193004,1071159367,617456418,23,1),2108352394u];
    }
    [Theory][MemberData(nameof(IdentityVectors))]
    public void SourceCreationFiltersMalePidBeforeIvsAndPreservesNextRandom(uint seed,uint zigPid,byte[] zigIvs,uint raltsPid,byte[] raltsIvs,ushort[] stats,Sfc32State after,uint next)
    {
        var random=new Sfc32Random(seed);
        var zig=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Zigzagoon,7,ref random);
        var ralts=SourceProgressionRules067.CreateMaleRandom002(SpeciesId.Ralts,5,ref random);
        Assert.Equal(zigPid,zig.Personality);Assert.Equal(zigIvs,Ivs(zig));
        Assert.Equal(raltsPid,ralts.Personality);Assert.Equal(raltsIvs,Ivs(ralts));
        Assert.True((ralts.Personality&255)>=127);
        Assert.Equal((NatureId)(raltsPid%25),ralts.Pokemon.Nature);
        Assert.Equal((ushort)((raltsPid&1)==0?28:36),ralts.Pokemon.AbilityId);
        var s=ralts.Pokemon.CalculateStats();Assert.Equal(stats,new[]{s.Hp,s.Attack,s.Defense,s.Speed,s.SpecialAttack,s.SpecialDefense});
        Assert.Equal(new[]{MoveId.Growl,MoveId.DisarmingVoice,MoveId.DoubleTeam},ralts.Moves.Select(m=>(MoveId)m.MoveId));
        Assert.Equal(after,random.Capture());Assert.Equal(next,random.Next32());
    }
    private static byte[] Ivs(PartyPokemon p){var v=p.Pokemon.IVs;return [v.Hp,v.Attack,v.Defense,v.Speed,v.SpecialAttack,v.SpecialDefense];}
    private static ApplicationGameState Player(uint seed=1)
    {
        var party=new PartyState();var separate=new Sfc32Random(891);
        party.Add(SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Treecko,8,ref separate));party.SelectActive(0);
        var bag=InventoryState.CreateSourcePockets133();Assert.True(bag.TryAdd(ItemId.PokeBall,7));Assert.True(bag.TryAdd(ItemId.Potion,3));
        var owner=new ApplicationGameState(party,new Sfc32Random(seed).Capture(),new(2345),bag);
        owner.InitializeExplicitDiagnosticIdentity(0x12345678);
        owner.CampaignServices005=new(party){Acquisition006=CampaignAcquisitionState006.Fresh()};
        return owner;
    }
    private static string Resources(ApplicationGameState state)=>JsonSerializer.Serialize(new{Party=state.Party.Snapshot(),Bag=state.Inventory.CaptureCheckpoint104(),state.Wallet.Money,
        state.PlayerIdentity,Storage=state.CampaignServices005!.Storage.Snapshot(),Acquisition=state.CampaignServices005.Acquisition006!.Capture()});
    private static Sfc32State State(JsonElement e)=>new(e[0].GetUInt32(),e[1].GetUInt32(),e[2].GetUInt32(),e[3].GetUInt32(),e[4].GetUInt32());
    private static JsonDocument Oracle()=>JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Corpus/wally-tutorial-turns002.json")));

    [Theory][InlineData(0u)][InlineData(1u)][InlineData(67u)][InlineData(12u)]
    public void TwoTurnsMatchIndependentDecisionsHpPpStagesAndRandomNotOnlyFinalRng(uint seed)
    {
        using var oracle=Oracle();Assert.True(oracle.RootElement.GetProperty("FirstTurnTieBeforeMove").GetBoolean());
        var vector=seed==12?oracle.RootElement.GetProperty("boundedKoSearch").GetProperty("counterexample")
            :oracle.RootElement.GetProperty("vectors").EnumerateArray().Single(v=>v.GetProperty("seed").GetUInt32()==seed);
        var state=Player(seed);var scenario=new WallyTutorialSession002(state);
        scenario.SavePlayerParty("oracle");scenario.LoadWallyZigzagoon("oracle");scenario.StartBattle("oracle");
        Assert.Equal(State(vector.GetProperty("initialOrderPreparation").GetProperty("after")),state.RandomState);
        var noDraw=new Sfc32Random();noDraw.Restore(state.RandomState);var beforeIdempotent=noDraw.Capture();
        int prepared=scenario.Battle!.PrepareInitialActionOrder002(ref noDraw);
        Assert.Equal(beforeIdempotent,noDraw.Capture());
        int turns=0;
        for(int tick=0;tick<1800&&turns<2;tick++)
        {
            if(scenario.PendingPresentation is {} p)
            {
                if(p.Kind=="Turn")
                {
                    var expected=vector.GetProperty("turns")[turns++];var actual=p.Turn!.Value;
                    Assert.Equal(State(expected.GetProperty("before")),scenario.Trace.Last().Before);
                    Assert.Equal(State(expected.GetProperty("after")),state.RandomState);
                    Assert.Equal(expected.GetProperty("opponentMove").GetUInt16(),(ushort)scenario.Trace.Last().OpponentMove!);
                    Assert.Equal(expected.GetProperty("afterHp")[0].GetUInt16(),actual.PlayerHp);
                    Assert.Equal(expected.GetProperty("afterHp")[1].GetUInt16(),actual.OpponentHp);
                    var pp=expected.GetProperty("afterPp").EnumerateArray().Select(v=>v.GetByte()).ToArray();
                    Assert.Equal(pp,new[]{scenario.Battle.PlayerPp[MoveId.Tackle],scenario.Battle.OpponentPp[MoveId.Growl],
                        scenario.Battle.OpponentPp[MoveId.DisarmingVoice],scenario.Battle.OpponentPp[MoveId.DoubleTeam]});
                    Assert.Equal(expected.GetProperty("playerAttackStage").GetByte(),scenario.Battle.PlayerStages[Stat.Attack]);
                    Assert.Equal(expected.GetProperty("opponentEvasionStage").GetByte(),scenario.Battle.OpponentAccuracyStages[AccuracyStat.Evasion]);
                    foreach(var action in expected.GetProperty("actions").EnumerateArray())
                    {
                        var a=action.GetProperty("actor").GetInt32()==0?actual.Player:actual.Opponent;
                        Assert.Equal(action.GetProperty("hit").GetBoolean(),a.Hit);
                        Assert.Equal(action.GetProperty("damage").GetUInt32(),a.Damage?.Damage??0);
                        Assert.False(a.Critical?.IsCritical==true);
                    }
                    if(turns==1)Assert.Equal(prepared,scenario.Battle.CurrentTurnTieIndex);
                }
                Assert.True(scenario.AcknowledgePresentation("oracle",p.Revision));
            }
            else scenario.Tick(tick);
        }
        Assert.Equal(2,turns);Assert.Equal(State(vector.GetProperty("after")),state.RandomState);
        noDraw.Restore(state.RandomState);Assert.Equal(vector.GetProperty("next").GetUInt32(),noDraw.Next32());
    }

    [Fact]
    public void SourceKoCounterexampleCommitsActualTurnThenReturnsWithoutInventingCaptureOrPlayerRewards()
    {
        var state=Player(12);var resources=Resources(state);var scenario=new WallyTutorialSession002(state);
        scenario.SavePlayerParty("ko");scenario.LoadWallyZigzagoon("ko");scenario.StartBattle("ko");
        using var oracle=Oracle();var vector=oracle.RootElement.GetProperty("boundedKoSearch").GetProperty("counterexample");
        uint temporaryExperience=scenario.TemporaryParty!.Active!.Pokemon.Experience;
        int turns=0,experience=0,returns=0;
        for(int tick=0;tick<1800&&scenario.Phase!=WallyTutorialPhase002.Completed;tick++)
        {
            if(scenario.PendingPresentation is {} p)
            {
                Assert.DoesNotContain(p.Kind,new[]{"Capture","Recall"});
                if(p.Kind=="Turn")
                {
                    turns++;
                    if(turns==2)
                    {
                        Assert.Equal(BattleStatus.Won,p.Turn!.Value.Status);Assert.Equal("Won",p.After!.Outcome);
                        Assert.False(p.Turn.Value.Opponent.Executed);Assert.Equal((ushort)0,p.After.OpponentHp);
                        Assert.Equal(State(vector.GetProperty("after")),state.RandomState);
                    }
                }
                if(p.Kind=="Experience")
                {
                    experience++;Assert.Equal("ZIGZAGOON gained 32 EXP. Points!",p.After!.Message);
                    Assert.Equal(new EffortValues(0,0,0,0,1,0),scenario.TemporaryParty!.Active!.Pokemon.EVs);
                    Assert.Equal(temporaryExperience,scenario.TemporaryParty.Active.Pokemon.Experience);
                    Assert.Equal((byte)7,scenario.TemporaryParty.Active.Pokemon.Level);
                }
                if(p.Kind=="Return")returns++;
                var waiting=state.RandomState;scenario.Tick(tick);Assert.Equal(waiting,state.RandomState);
                Assert.False(scenario.AcknowledgePresentation("stale",p.Revision));
                Assert.True(scenario.AcknowledgePresentation("ko",p.Revision));
                Assert.False(scenario.AcknowledgePresentation("ko",p.Revision));
            }
            else scenario.Tick(tick);
            Assert.Equal(resources,Resources(state));
        }
        Assert.Equal(WallyTutorialPhase002.Completed,scenario.Phase);Assert.Equal((2,1,1),(turns,experience,returns));
        Assert.Equal(PartyBattlePhase.Won,scenario.Result002);Assert.Equal((ushort)0,scenario.Battle!.OpponentHp);
        Assert.Null(scenario.TemporaryInventory);Assert.DoesNotContain(scenario.Trace,t=>t.Kind=="TutorialCapture");
        Assert.Equal(State(vector.GetProperty("after")),state.RandomState);
        var next=new Sfc32Random();next.Restore(state.RandomState);Assert.Equal(vector.GetProperty("next").GetUInt32(),next.Next32());
        Assert.Equal(resources,Resources(state));Assert.True(scenario.StartBattle("ko"));
        scenario.LoadPlayerParty("ko");Assert.False(scenario.IsActive);Assert.Equal(resources,Resources(state));
    }

    [Theory][InlineData(0u)][InlineData(1u)][InlineData(67u)]
    public void SourceTutorialUsesRealTurnsTemporaryBagAndGuaranteedCaptureWithoutPlayerAcquisition(uint seed)
    {
        var state=Player(seed);var before=Resources(state);var source=new WallyTutorialSession002(state);
        source.SavePlayerParty("source");source.LoadWallyZigzagoon("source");
        var zig=source.TemporaryParty!.Active!;
        Assert.Equal((SpeciesId.Zigzagoon,7,82),(zig.Pokemon.Species,(int)zig.Pokemon.Level,(int)zig.Pokemon.AbilityId));
        Assert.Equal(0x12345678u,zig.OriginalTrainerId);Assert.Equal(MoveId.Tackle,(MoveId)Assert.Single(zig.Moves).MoveId);
        Assert.False(source.StartBattle("source"));Assert.NotSame(state.Party,source.TemporaryParty);
        Assert.True(source.Snapshot!.CatchTutorial002);Assert.Equal("TRAINER_PIC_WALLY",source.Snapshot.PlayerTrainerSymbol002);
        Assert.NotNull(source.Battle!.LastEntryPhase067);
        int turns=0,recalls=0,captures=0,returns=0;bool items=false,balls=false,context=false;
        long tick=0;
        for(;tick<2500&&source.Phase!=WallyTutorialPhase002.Completed;tick++)
        {
            if(source.PendingPresentation is {} presentation)
            {
                Assert.False(source.AcknowledgePresentation("stale",presentation.Revision));
                var rng=state.RandomState;
                source.Tick(tick);Assert.Equal(rng,state.RandomState); // playback time cannot commit an action
                if(presentation.Kind=="Turn")
                {
                    turns++;Assert.NotNull(presentation.Turn);
                    Assert.InRange(presentation.After!.PlayerHp,(ushort)1,presentation.Before!.PlayerHp);
                    Assert.InRange(presentation.After.OpponentHp,(ushort)1,presentation.Before.OpponentHp);
                }
                if(presentation.Kind=="Recall"){recalls++;Assert.Equal(2,source.TurnsResolved);}
                if(presentation.Kind=="Capture")
                {
                    captures++;var capture=presentation.Capture!;
                    Assert.True(capture.Result.Success);Assert.Equal(4,capture.Result.Checks);
                    Assert.False(capture.Result.CriticalRoll);Assert.Equal(capture.Result.Before,capture.Result.After);
                    Assert.Equal(PartyBattlePhase.Captured,source.Battle!.Status==BattleStatus.Captured?PartyBattlePhase.Captured:PartyBattlePhase.Interrupted);
                    Assert.Equal(1,source.TemporaryInventory!.Count(ItemId.Potion));Assert.Equal(0,source.TemporaryInventory.Count(ItemId.PokeBall));
                    Assert.True(CaptureVisual006.Build(capture).Frames.Count>100);
                }
                if(presentation.Kind=="Return")returns++;
                Assert.True(source.AcknowledgePresentation("source",presentation.Revision));
                Assert.False(source.AcknowledgePresentation("source",presentation.Revision));
            }
            else source.Tick(tick);
            if(source.Snapshot?.Bag005 is {} bag)
            {
                if(bag.Pocket==0){items=true;Assert.Equal(ItemId.Potion,Assert.Single(bag.Items!).Id);}
                if(bag.Pocket==1){balls=true;Assert.Equal(ItemId.PokeBall,Assert.Single(bag.Items!).Id);}
                if(bag.Page=="BattleBagAction")context=true;
            }
            Assert.Equal(before,Resources(state));
        }
        Assert.True(tick<2500);Assert.Equal((2,1,1,1),(turns,recalls,captures,returns));
        Assert.True(items&&balls&&context);
        Assert.Equal(MoveCatalog.Get(MoveId.Tackle).Pp-2,source.TemporaryParty!.Active!.Moves[0].CurrentPp);
        Assert.Equal(2,source.Trace.Count(e=>e.Kind.StartsWith("Tackle")));
        Assert.True(source.StartBattle("source"));source.LoadPlayerParty("source");
        Assert.Equal(WallyTutorialPhase002.Idle,source.Phase);Assert.Null(source.Snapshot);
        Assert.Equal(before,Resources(state));
    }

    [Fact]
    public void RepeatedOrStaleLoanOperationsFailWithoutDuplicatingGenerationAndCancelPreservesOwners()
    {
        var state=Player();var before=Resources(state);var scenario=new WallyTutorialSession002(state);
        var random=state.RandomState;
        Assert.Throws<InvalidOperationException>(()=>scenario.LoadWallyZigzagoon("bad"));Assert.Equal(random,state.RandomState);
        scenario.SavePlayerParty("scene");Assert.Throws<InvalidOperationException>(()=>scenario.SavePlayerParty("scene"));
        scenario.LoadWallyZigzagoon("scene");random=state.RandomState;
        Assert.Throws<InvalidOperationException>(()=>scenario.LoadWallyZigzagoon("scene"));Assert.Equal(random,state.RandomState);
        Assert.Throws<InvalidOperationException>(()=>scenario.LoadPlayerParty("scene"));
        scenario.Cancel("other");Assert.True(scenario.IsActive);scenario.Cancel("scene");
        Assert.Equal(before,Resources(state));Assert.Equal(random,state.RandomState);Assert.False(scenario.IsActive);
    }

    [Fact]
    public void ATaskTickFailureCancelsTheLoanWithoutCommittingTheRemainingStoryScript()
    {
        var state=Player(12);string resources=Resources(state);
        var city=ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Petalburg002/City.json")))!);
        var maps=new WorldMapCatalogue([city,LegalNewGameTests.Content().Maps.Find("MAP_ROUTE102")!]);
        var world=new WorldState(city.Id,15,9,Facing.Down,maps);world.MarkFreshNewGame();
        world.SetVar("VAR_PETALBURG_CITY_STATE",2);world.SetVar("VAR_PETALBURG_GYM_STATE",1);
        var program=new DataDrivenEventProgram(1,"LoanFaultBoundary","test-component","test/loan-fault",1,new('a',64),[],
            [new(EventOpCode.LockAll),new(EventOpCode.Special,"SavePlayerParty"),new(EventOpCode.Special,"LoadWallyZigzagoon"),
             new(EventOpCode.Delay,Value:1),new(EventOpCode.Special,"StartWallyTutorialBattle"),
             new(EventOpCode.SetFlag,"FLAG_TEST_COMPLETED"),new(EventOpCode.ReleaseAll),new(EventOpCode.End)]);
        var content=new EventContentCatalog(new(1,[new(program.Label,program,null)],[],new('b',64)),movementEnabled:true,sceneServicesEnabled:true);
        var objects=new NativeObjectRegistry();objects.EnterMap(city.Id,world,[]);
        var events=new WorldEventSession(world,objects,content,state);
        Assert.True(events.RunMapCallback(city.Id,program.Label).Accepted);
        // Explicit component fixture for the asynchronous special boundary.
        // R10 separately verifies the real connected Application movement.
        // Actual unsupported preflight, raised by the asynchronous special
        // when the delay resumes. Seed12 KO is now a supported source outcome.
        world.SetPosition("MAP_ROUTE102",6,5);
        for(int tick=1;tick<1500&&events.IsActive;tick++)
        {
            if(events.WallyTutorial002!.PendingPresentation is {} p)
                Assert.True(events.WallyTutorial002.AcknowledgePresentation(events.Snapshot.ExecutionId!,p.Revision));
            events.Tick(tick,null);
        }
        Assert.Equal("Failed",events.Snapshot.Phase);Assert.StartsWith("EventFailed",events.Snapshot.LastResult);
        Assert.Contains("requires its original connected route destination",events.Snapshot.LastResult);
        Assert.Equal(WallyTutorialPhase002.Aborted,events.WallyTutorial002!.Phase);
        Assert.False(world.HasFlag("FLAG_TEST_COMPLETED"));Assert.False(events.Snapshot.InputLocked);
        Assert.Equal(resources,Resources(state));
    }
}
