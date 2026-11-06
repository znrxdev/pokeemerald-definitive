using Emerald.Core;
using Emerald.Battle;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BattleFeedbackR11Tests
{
    [Fact]
    public void ActualCatalogMakesWaterResistedByMudkipAndDamageResultRetainsThatMultiplier()
    {
        Assert.Equal(0.5,TypeEffectiveness.Multiplier(PokemonType.Water,SpeciesCatalog.Get(SpeciesId.Mudkip).Types));
        var rng=new Sfc32Random(17);
        var wingull=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Wingull,5,ref rng);
        var mudkip=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref rng);
        var result=DamageCalculator.Calculate(new DamageInput(wingull.Pokemon,mudkip.Pokemon,MoveId.WaterGun,Randomize:false));
        Assert.Equal(0.5,result.TypeMultiplier);Assert.True(result.Damage>0);
    }
    private static readonly Sfc32State Random=new(11,22,33,44,1);
    private static CampaignBattleSnapshot View()=>new("feedback",1,"Actions",0,true,0,0,"",SpeciesId.Mudkip,SpeciesId.Wingull,
        5,5,20,20,20,20,[new(MoveId.WaterGun,"Water Gun",25,25)],null,Random)
        {PlayerIdentity003=1,OpponentIdentity003=2,PlayerName="Mudkip",OpponentName="Wingull"};
    private static readonly ActionResult Idle=new(false,false,null,null,null);
    private static BattleVisualPlayback003 Ready(CampaignBattleSnapshot view)
    {var p=new BattleVisualPlayback003();p.Observe(view,false);p.CompleteForTest();return p;}
    private static void FinishCurrent(BattleVisualPlayback003 p)
    {if(!p.ConfirmMessage())p.Advance(p.Sample.Event!.Duration-p.Sample.Tick);}

    [Theory]
    [InlineData(0.5,"It's not very effective…")]
    [InlineData(0.25,"It's not very effective…")]
    [InlineData(2.0,"It's super effective!")]
    [InlineData(4.0,"It's super effective!")]
    public void ConfirmedEffectivenessIsShownAfterDamageAndWaitsWithoutTouchingTheDomain(double multiplier,string text)
    {
        var before=View();var after=before with{Revision=2,PlayerHp=16};var p=Ready(before);
        var damage=new DamageResult(4,100,false,multiplier,(11,22,33,44));
        p.Commit(before,after,new(Idle,new(true,true,MoveId.WaterGun,damage,null),BattleStatus.AwaitingAction,16,20,(11,22,33,44)));
        var order=p.Pending.Select(c=>c.Kind).ToArray();Assert.Equal(new[]{BattleVisualKind003.Move,BattleVisualKind003.Impact,
            BattleVisualKind003.Hp,BattleVisualKind003.Message,BattleVisualKind003.Settle},order);
        while(!p.WaitingForConfirmation)FinishCurrent(p);
        Assert.Equal("Effectiveness",p.Sample.Event!.MessageTag008);Assert.Equal(text,p.Sample.Snapshot!.Message);
        Assert.Equal((ushort)16,p.Sample.Snapshot.PlayerHp);var waiting=p.Sample;
        p.Advance(100_000);Assert.Equal(waiting,p.Sample);Assert.Equal(Random,p.Sample.Snapshot!.RandomState);
        Assert.Equal((byte)25,p.Sample.Snapshot.Moves[0].Pp);Assert.True(p.ConfirmMessage());p.CompleteForTest();Assert.Equal(after,p.Sample.Snapshot);
    }
    [Fact]
    public void CriticalAndResistanceBothPrecedeFaintAndEachHasItsOwnConfirmation()
    {
        var before=View();var after=before with{OpponentHp=0,Outcome="Won",Phase="Result"};var p=Ready(before);
        var action=new ActionResult(true,true,MoveId.WaterGun,new(20,100,true,0.5,(11,22,33,44)),null);
        p.Commit(before,after,new(action,Idle,BattleStatus.Won,20,0,(11,22,33,44)));
        var messages=p.Pending.Where(e=>e.RequiresConfirmation).ToArray();
        Assert.Equal(new[]{"Critical","Effectiveness","Faint"},messages.Select(e=>e.MessageTag008));
        Assert.Equal(new[]{"A critical hit!","It's not very effective…","Foe Wingull fainted!"},messages.Select(e=>e.After.Message));
        Assert.True(Array.FindIndex(p.Pending.ToArray(),e=>e.Kind==BattleVisualKind003.Faint)>
            Array.FindIndex(p.Pending.ToArray(),e=>e.MessageTag008=="Effectiveness"));
        p.CompleteForTest();Assert.False(p.Sample.OpponentVisible);Assert.Equal(after,p.Sample.Snapshot);
    }
    [Fact]
    public void NeutralDamageHasNoInventedCriticalOrEffectivenessPage()
    {
        var before=View();var p=Ready(before);
        p.Commit(before,before with{OpponentHp=19},new(new(true,true,MoveId.Tackle,new(1,100,false,1,(11,22,33,44)),null),Idle,
            BattleStatus.AwaitingAction,20,19,(11,22,33,44)));
        Assert.DoesNotContain(p.Pending,e=>e.RequiresConfirmation);
    }
    [Fact]
    public void TrainerStaysVisibleAtChallengeThenFoeIsVisibleAtSecondPauseBeforeThePlayersThrow()
    {
        var p=new BattleVisualPlayback003();p.Observe(View(),true,"TRAINER_RICK");
        Assert.Equal(new[]{BattleVisualKind003.Transition,BattleVisualKind003.SceneReveal,BattleVisualKind003.TrainerEntrance,
            BattleVisualKind003.Message,BattleVisualKind003.TrainerExit,BattleVisualKind003.SendOut,
            BattleVisualKind003.Message,BattleVisualKind003.SendOut},p.Pending.Select(e=>e.Kind));
        while(!p.WaitingForConfirmation)FinishCurrent(p);
        Assert.Equal("TrainerChallenge",p.Sample.Event!.MessageTag008);Assert.False(p.Sample.PlayerVisible);Assert.False(p.Sample.OpponentVisible);
        Assert.True(p.ConfirmMessage());while(!p.WaitingForConfirmation)FinishCurrent(p);
        Assert.Equal("TrainerSendOut",p.Sample.Event!.MessageTag008);Assert.True(p.Sample.OpponentVisible);Assert.False(p.Sample.PlayerVisible);
        p.Advance(10_000);Assert.Equal("TrainerSendOut",p.Sample.Event!.MessageTag008);
        p.CompleteForTest();Assert.True(p.Sample.PlayerVisible);
    }
    [Fact]
    public void ExperienceFillsToThresholdThenResetsAtLevelUpBeforeContinuing()
    {
        // Independent Medium-Slow thresholds: Lv5=135, Lv6=179, Lv7=236.
        var before=View() with{PlayerExperience=new(135,135,179,false)};
        var after=before with{OpponentHp=0,PlayerLevel=6,PlayerExperience=new(200,179,236,false),Phase="Result",Outcome="Won"};
        var plan=BattleExperiencePlayback008.Build(SpeciesId.Mudkip,5,before.PlayerExperience!,after.PlayerExperience!);
        Assert.Equal(2,plan.Count);Assert.Equal(64,plan[0].Duration);Assert.Equal((uint)179,plan[0].After.Total);
        Assert.Equal((uint)157,BattleExperiencePlayback008.Sample(plan[0],32).Total);
        Assert.Equal(24,plan[1].Duration);Assert.Equal((uint)200,plan[1].After.Total);
        var p=Ready(before);p.Commit(before,after,new(new(true,true,MoveId.Tackle,new(20,100,false,1,(11,22,33,44)),null),Idle,
            BattleStatus.Won,20,0,(11,22,33,44)));
        Assert.Equal(new[]{"Faint","ExperienceGain","LevelUp"},p.Pending.Where(c=>c.RequiresConfirmation).Select(c=>c.MessageTag008));
        while(p.Sample.Event?.Kind!=BattleVisualKind003.Experience)FinishCurrent(p);
        p.Advance(32);Assert.Equal((uint)157,p.Sample.Snapshot!.PlayerExperience!.Total);Assert.Equal((byte)5,p.Sample.Snapshot.PlayerLevel);
        p.Advance(32);Assert.Equal(BattleVisualKind003.LevelFanfare,p.Sample.Event!.Kind);
        FinishCurrent(p);Assert.Equal(BattleVisualKind003.Experience,p.Sample.Event!.Kind);
        Assert.Equal((byte)6,p.Sample.Snapshot!.PlayerLevel);
        Assert.Equal((uint)179,p.Sample.Snapshot.PlayerExperience!.LevelStart);Assert.Equal(0,BattleLayout001.ExperienceFill(p.Sample.Snapshot.PlayerExperience,64));
        FinishCurrent(p);Assert.Equal("LevelUp",p.Sample.Event!.MessageTag008);
        p.CompleteForTest();Assert.Equal(after,p.Sample.Snapshot);Assert.Equal(Random,after.RandomState);
    }
    [Fact]
    public void NoGainAndLevelCapDoNotCreateExperienceOrConsumeAnything()
    {
        var exp=new BattleExperienceView001(135,135,179,false);
        Assert.Empty(BattleExperiencePlayback008.Build(SpeciesId.Mudkip,5,exp,exp));
        Assert.Empty(BattleExperiencePlayback008.Build(SpeciesId.Mudkip,100,exp with{AtLevelCap=true},exp with{Total=136}));
    }
    [Fact]
    public void ReserveLevelUpAnimatesItsOwnExperienceAndWaitsOnBothStatPages()
    {
        var rng=new Sfc32Random(17);
        var active=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref rng) with{Personality=1};
        var reserve=CampaignBattleRules066.Create(SpeciesId.Treecko,5,ref rng);
        var advanced=reserve with{Pokemon=reserve.Pokemon with{Level=7,Experience=237}};
        var before=View() with{PlayerExperience=BattleExperienceView001.From(active.Pokemon)};
        var after=before with{Phase="Result",Outcome="Won",OpponentHp=0};
        var playback=Ready(before);
        playback.Commit(before,after,null,beforeParty:[active,reserve],afterParty:[active,advanced]);
        var clips=playback.Pending.ToArray();
        Assert.Equal(2,clips.Count(clip=>clip.Kind==BattleVisualKind003.LevelFanfare));
        Assert.Equal(new[]{"ExperienceGain","LevelUp","LevelStatsGain","LevelStatsTotals","LevelUp","LevelStatsGain","LevelStatsTotals"},
            clips.Where(clip=>clip.RequiresConfirmation).Select(clip=>clip.MessageTag008));
        Assert.All(clips.Where(clip=>clip.Kind==BattleVisualKind003.Experience),
            clip=>Assert.Equal("Treecko",clip.ReserveExperience013));
        var pages=clips.Where(clip=>clip.Level013 is not null).ToArray();
        Assert.Equal(new byte[]{6,6,7,7},pages.Select(clip=>clip.Level013!.Level));
        Assert.False(pages[0].Level013!.Active);
        Assert.Equal(pages[0].Level013!.After,pages[2].Level013!.Before);
        Assert.Equal(advanced.Pokemon.CalculateStats(),pages[3].Level013!.After);
        while(playback.Busy)
        {
            Assert.Equal(before.PlayerExperience,playback.Sample.Snapshot!.PlayerExperience);
            Assert.Equal(Random,playback.Sample.Snapshot.RandomState);
            FinishCurrent(playback);
        }
        Assert.Equal(after,playback.Sample.Snapshot);
    }
    [Fact]
    public void OrdinaryUnnamedPokemonRetainTheirSpeciesNamesInFaintAndExperienceMessages()
    {
        var before=View() with{PlayerName=null,OpponentName=null,PlayerExperience=new(135,135,179,false)};
        var after=before with{OpponentHp=0,PlayerLevel=6,PlayerExperience=new(200,179,236,false),Phase="Result",Outcome="Won"};
        var p=Ready(before);p.Commit(before,after,new(new(true,true,MoveId.Tackle,new(20,100,false,1,(11,22,33,44)),null),Idle,
            BattleStatus.Won,20,0,(11,22,33,44)));
        Assert.Equal(new[]{"Foe Wingull fainted!","Mudkip gained 65 EXP. Points!","Mudkip grew to LV. 6!"},
            p.Pending.Where(e=>e.RequiresConfirmation).Select(e=>e.After.Message));
    }
    [Theory]
    [InlineData(0,0)][InlineData(8,0)][InlineData(9,1)][InlineData(17,1)][InlineData(18,2)][InlineData(27,1)][InlineData(36,0)]
    public void OriginalArrowUsesTheSourceNineTickCycle(int tick,int y)=>Assert.Equal(y,BattleMessagePrompt008.ArrowOffset(tick));

    [Fact]
    public void NormalInteractionPlaysSelectExactlyOnceWhenOpeningTheFirstDialogue()
    {
        var content=LegalNewGameTests.Content();var s=new TraversalSession(content.Maps,"MAP_LITTLEROOT_TOWN",14,18,Facing.Up,
            eventContent:content.Events);
        var result=EventProductCommands.Activate(s);Assert.True(result.Accepted);
        Assert.Single(s.Events!.Sounds!.Requests,c=>c.Identity=="SE_SELECT");
    }
    [Fact]
    public void AnUnacceptedInteractionDoesNotChime()
    {
        var content=LegalNewGameTests.Content();var s=new TraversalSession(content.Maps,"MAP_LITTLEROOT_TOWN",14,18,Facing.Down,
            eventContent:content.Events);
        Assert.False(EventProductCommands.Activate(s).Accepted);
        Assert.Empty(s.Events!.Sounds!.Requests);
    }
    [Fact]
    public void MenuDefaultsToEnterWhileAnExplicitLegacyMappingRemainsReadable()
    {
        var keys=new GameKeyBindings001();Assert.Equal("Enter",keys.Start);Assert.Equal(GameAction001.Start,keys.Resolve("Enter"));
        var legacy=keys with{Start="M"};legacy.Validate();Assert.Equal(GameAction001.Start,legacy.Resolve("M"));
    }
}
