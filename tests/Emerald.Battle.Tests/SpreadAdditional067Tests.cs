using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class SpreadAdditional067Tests
{
    private static PartyPokemon Mon(uint id,MoveId move=MoveId.WorkUp,byte level=100,ushort ability=0,ItemId? held=null,SpeciesId species=SpeciesId.Mudkip,ushort? hp=null)
        =>PartyPokemon.Create(id,new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability),[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],heldItem:held,currentHp:hp);
    private static DoublesMoveChoice067[] Choices(MoveId move)=>[new(0,move,1),new(1,MoveId.WorkUp,1),new(2,MoveId.WorkUp,2),new(3,MoveId.WorkUp,3)];
    [Theory]
    [InlineData(MoveId.Acid)] [InlineData(MoveId.Bubble)] [InlineData(MoveId.RockSlide)] [InlineData(MoveId.PowderSnow)]
    [InlineData(MoveId.IcyWind)] [InlineData(MoveId.HeatWave)] [InlineData(MoveId.MuddyWater)] [InlineData(MoveId.Discharge)]
    [InlineData(MoveId.LavaPlume)] [InlineData(MoveId.SludgeWave)] [InlineData(MoveId.StruggleBug)] [InlineData(MoveId.Electroweb)]
    [InlineData(MoveId.SearingShot)] [InlineData(MoveId.Glaciate)] [InlineData(MoveId.DiamondStorm)] [InlineData(MoveId.BreakingSwipe)]
    [InlineData(MoveId.FieryWrath)] [InlineData(MoveId.SpringtideStorm)]
    public void EighteenSourceRowsUseOneActionAndSourceEffectRecordsForEachAffectedRecipient(MoveId move)
    {
        var battle=new BattleState(new[]{Mon(1,move,5),Mon(2),Mon(3),Mon(4)});var random=new Sfc32Random(40);
        var turn=battle.ResolveDoublesTurn(Choices(move),ref random);var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.True(action.Executed);Assert.Equal(4,turn.Actions.Count);Assert.Equal(MoveCatalog.Get(move).Pp-1,turn.Participants[0].Member.Moves[0].CurrentPp);
        int hitCount=action.SpreadTargets!.Count(t=>t.Damage is not null);Assert.Equal(hitCount,action.SpreadEffects!.Count);
        Assert.All(action.SpreadEffects!,t=>Assert.All(t.Effects,e=>Assert.NotEqual(SecondaryEffectFailure.Unsupported,e.Failure)));
        Assert.Equal(move==MoveId.DiamondStorm?Math.Min(1,hitCount):hitCount,action.SecondaryEffects!.Count);
    }
    [Fact]
    public void AllyAndFoesUseSelectedFoeThenAbsoluteRemainingEffectOrderWithIndependentRolls()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.Discharge,5),Mon(2),Mon(3),Mon(4)});var random=new Sfc32Random(40);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.Discharge),ref random);var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.Equal(new[]{2,1,3},action.SpreadTargets!.Select(t=>t.Target));Assert.Equal(new[]{1,2,3},action.SpreadEffects!.Select(t=>t.Target));
        var oracle=new Sfc32Random(0);oracle.Restore(action.SpreadTargets!.Single(t=>t.Target==3).Damage!.Value.RandomState);
        foreach(var target in action.SpreadEffects!)
        {
            Assert.Equal(oracle.Capture(),target.Before);byte roll=(byte)(100u*oracle.Next16()>>16);Assert.Equal(roll,Assert.Single(target.Effects).Roll);Assert.Equal(oracle.Capture(),target.After);
        }
        oracle.Next16();Assert.Equal(oracle.Capture(),random.Capture());
    }
    [Fact]
    public void GuaranteedSpeedDropsReuseBlockersForEachReceiverAndDoNotAddProbabilityDraws()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.IcyWind,5),Mon(2,ability:19),Mon(3),Mon(4,held:ItemId.CovertCloak)});var random=new Sfc32Random(40);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.IcyWind),ref random);var effects=turn.Actions.Single(a=>a.Actor==0).Result.SpreadEffects!;
        Assert.Equal(SecondaryEffectFailure.AbilityBlocked,Assert.Single(effects[0].Effects).Failure);Assert.Equal(SecondaryEffectFailure.ItemBlocked,Assert.Single(effects[1].Effects).Failure);
        Assert.All(effects,e=>Assert.Equal(e.Before,e.After));Assert.Equal(6,turn.Participants[1].Stages[Stat.Speed]);Assert.Equal(6,turn.Participants[3].Stages[Stat.Speed]);
    }
    [Fact]
    public void SelfGroupRollsOnceAfterBothKoAndBeforeTheTerminalOutcomeIsReturned()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.DiamondStorm),Mon(2,level:1,hp:1),Mon(3,level:1),Mon(4,level:1,hp:1)});var random=new Sfc32Random(40);var oracle=random;
        for(int i=0;i<13;i++)oracle.Next16();byte roll=(byte)(100u*oracle.Next16()>>16);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.DiamondStorm),ref random);var action=Assert.Single(turn.Actions).Result;
        Assert.Equal(BattleStatus.Won,turn.Status);Assert.Empty(action.SpreadEffects![0].Effects);var effect=Assert.Single(action.SpreadEffects[1].Effects);
        Assert.Equal(roll,effect.Roll);Assert.Equal(roll>=50,effect.Applied);Assert.Equal(roll>=50?8:6,turn.Participants[0].Stages[Stat.Defense]);Assert.Equal(oracle.Capture(),random.Capture());
    }
    [Fact]
    public void TargetKoStillConsumesEachProbabilityDrawWithoutApplyingTheSecondaryStatus()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.HeatWave),Mon(2,level:1,hp:1),Mon(3,level:1),Mon(4,level:1,hp:1)});var random=new Sfc32Random(40);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.HeatWave),ref random);var action=Assert.Single(turn.Actions).Result;
        var oracle=new Sfc32Random(0);oracle.Restore(action.SpreadTargets!.Single(t=>t.Target==3).Damage!.Value.RandomState);
        foreach(var result in action.SpreadEffects!)
        {
            byte roll=(byte)(100u*oracle.Next16()>>16);var effect=Assert.Single(result.Effects);Assert.Equal(roll,effect.Roll);Assert.False(effect.Applied);
            Assert.Equal(roll>=90?SecondaryEffectFailure.RecipientFainted:SecondaryEffectFailure.ChanceMiss,effect.Failure);
        }
        Assert.Equal(oracle.Capture(),random.Capture());Assert.All(turn.Participants.Where(p=>p.Side==1),p=>Assert.Equal(PrimaryStatusCondition.None,p.Member.Status.Condition));
    }
    [Fact]
    public void FlinchUsesEachTargetsRealActionHistoryAndInnerFocusWithoutAnExtraSelector()
    {
        bool found=false;
        for(uint seed=0;seed<256&&!found;seed++)
        {
            var battle=new BattleState(new[]{Mon(1,MoveId.RockSlide,species:SpeciesId.Electrike),Mon(2,ability:39),Mon(3),Mon(4)});var random=new Sfc32Random(seed);
            var turn=battle.ResolveDoublesTurn(Choices(MoveId.RockSlide),ref random);var action=turn.Actions.Single(a=>a.Actor==0).Result;
            if(action.SpreadEffects!.Count!=2||action.SpreadEffects.Any(t=>t.Effects[0].Roll<70))continue;
            found=true;Assert.Equal(SecondaryEffectFailure.AbilityBlocked,action.SpreadEffects[0].Effects[0].Failure);Assert.True(action.SpreadEffects[1].Effects[0].Applied);
            Assert.True(turn.Actions.Single(a=>a.Actor==1).Result.Executed);Assert.True(turn.Actions.Single(a=>a.Actor==3).Result.PreventedByFlinch);Assert.Equal(30,turn.Participants[3].Member.Moves[0].CurrentPp);
        }
        Assert.True(found);
    }
    [Fact]
    public void ImmuneTargetGetsNoAdditionalRollWhileOtherReceiversStillGetTheirs()
    {
        var battle=new BattleState(new[]{Mon(1,MoveId.Discharge,5),Mon(2,species:SpeciesId.Marshtomp),Mon(3),Mon(4)});var random=new Sfc32Random(40);
        var turn=battle.ResolveDoublesTurn(Choices(MoveId.Discharge),ref random);var action=turn.Actions.Single(a=>a.Actor==0).Result;
        Assert.Null(action.SpreadTargets!.Single(t=>t.Target==1).Damage);Assert.Equal(new[]{2,3},action.SpreadEffects!.Select(t=>t.Target));
        var oracle=new Sfc32Random(0);oracle.Restore(action.SpreadTargets!.Single(t=>t.Target==3).Damage!.Value.RandomState);oracle.Next16();oracle.Next16();oracle.Next16();Assert.Equal(oracle.Capture(),random.Capture());
    }
}
