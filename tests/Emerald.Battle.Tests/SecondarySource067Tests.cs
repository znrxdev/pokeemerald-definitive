using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class SecondarySource067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,byte level,byte ability=0)=>new(species,level,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,level),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory]
    [InlineData(0,10,false)]
    [InlineData(58982,10,false)]
    [InlineData(58983,10,true)]
    [InlineData(65535,10,true)]
    [InlineData(32767,50,false)]
    [InlineData(32768,50,true)]
    public void SourceWeightedSuccessUsesLastBucket(ushort sample,byte chance,bool expected)
    {
        var random=new Sfc32Random(0);random.Restore(new Sfc32State((uint)sample<<16,0,0,0,1));var oracle=random;oracle.Next16();
        Assert.Equal(expected,SecondaryEffectRules.ChancePasses(chance,ref random,out _));Assert.Equal(oracle.Capture(),random.Capture());
    }
    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(200)]
    public void PrimaryOrGuaranteedEffectDoesNotDraw(int chance)
    {
        var random=new Sfc32Random(67);var before=random.Capture();Assert.True(SecondaryEffectRules.ChancePasses(chance,ref random,out _));Assert.Equal(before,random.Capture());
    }
    private static (BattleState Battle,TurnResult Turn) Ember(uint seed,byte ability=0,ItemId? item=null,byte attackerAbility=0)
    {
        var attacker=Mon(SpeciesId.Mudkip,30,attackerAbility);var target=Mon(SpeciesId.Zigzagoon,50,ability);
        var battle=new BattleState(attacker,target,[MoveId.Ember],[MoveId.Growl],deferVictoryRewards:true);
        battle.SwitchOpponent(PartyPokemon.Create(2,target,[new((int)MoveId.Growl,40,40)],heldItem:item));
        var random=new Sfc32Random(seed);return(battle,battle.ResolveTurn(MoveId.Ember,ref random,MoveId.Growl));
    }
    [Theory]
    [InlineData(19,null,SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(0,ItemId.CovertCloak,SecondaryEffectFailure.ItemBlocked)]
    public void TargetShieldAndCloakBlockAfterChanceWithoutChangingRollConsumption(byte ability,ItemId? item,SecondaryEffectFailure failure)
    {
        bool found=false;
        for(uint seed=0;seed<256&&!found;seed++)
        {
            var normal=Ember(seed);if(normal.Battle.OpponentStatus.Condition!=PrimaryStatusCondition.Burn)continue;
            found=true;var blocked=Ember(seed,ability,item);var result=Assert.Single(blocked.Turn.Player.SecondaryEffects!);
            Assert.Equal(failure,result.Failure);Assert.False(result.Applied);Assert.Equal(PrimaryStatusCondition.None,blocked.Battle.OpponentStatus.Condition);
            Assert.Equal(normal.Turn.RandomState,blocked.Turn.RandomState);Assert.Equal(item,blocked.Battle.OpponentHeldItem);
        }
        Assert.True(found);
    }
    [Fact]
    public void SereneGraceExpandsFinalProbabilityBucketWithSameNumberOfDraws()
    {
        bool found=false;
        for(uint seed=0;seed<512&&!found;seed++)
        {
            var ordinary=Ember(seed);var effect=Assert.Single(ordinary.Turn.Player.SecondaryEffects!);
            if(effect.Roll is <80 or >=90)continue;
            found=true;var grace=Ember(seed,attackerAbility:32);
            Assert.Equal(SecondaryEffectFailure.ChanceMiss,effect.Failure);Assert.Equal(PrimaryStatusCondition.Burn,grace.Battle.OpponentStatus.Condition);Assert.Equal(ordinary.Turn.RandomState,grace.Turn.RandomState);
        }
        Assert.True(found);
    }
    [Fact]
    public void InnerFocusRejectsFlinchWhileOtherMoveConsequencesRemainShared()
    {
        bool found=false;
        for(uint seed=0;seed<256&&!found;seed++)
        {
            var player=Mon(SpeciesId.Zigzagoon,50);var target=Mon(SpeciesId.Mudkip,50);
            var normal=new BattleState(player,target,[MoveId.Bite],[MoveId.Growl]);var random=new Sfc32Random(seed);var turn=normal.ResolveTurn(MoveId.Bite,ref random,MoveId.Growl);
            if(turn.Player.SecondaryEffects?.Any(e=>e.Applied)!=true)continue;
            found=true;var focus=new BattleState(player,target with{AbilityId=39},[MoveId.Bite],[MoveId.Growl]);random=new(seed);var blocked=focus.ResolveTurn(MoveId.Bite,ref random,MoveId.Growl);
            Assert.Equal(SecondaryEffectFailure.AbilityBlocked,Assert.Single(blocked.Player.SecondaryEffects!).Failure);Assert.False(blocked.Opponent.PreventedByFlinch);Assert.Equal(turn.Player.Damage?.Damage,blocked.Player.Damage?.Damage);
        }
        Assert.True(found);
    }
    [Fact]
    public void FaintedRecipientStillConsumesTheSourceChanceRollBeforeRejection()
    {
        var player=Mon(SpeciesId.Mudkip,50);var target=Mon(SpeciesId.Zigzagoon,1);
        var battle=new BattleState(player,target,[MoveId.Ember],[MoveId.Growl],deferVictoryRewards:true);
        battle.SwitchOpponent(PartyPokemon.Create(2,target,[new((int)MoveId.Growl,40,40)],currentHp:1));
        var random=new Sfc32Random(0);var turn=battle.ResolveTurn(MoveId.Ember,ref random,MoveId.Growl);
        Assert.Equal(BattleStatus.Won,turn.Status);var effect=Assert.Single(turn.Player.SecondaryEffects!);Assert.False(effect.Applied);
        Assert.Contains(effect.Failure,new[]{SecondaryEffectFailure.ChanceMiss,SecondaryEffectFailure.RecipientFainted});
        var oracle=new Sfc32Random(0);oracle.Restore(turn.Player.Damage!.Value.RandomState);oracle.Next16();Assert.Equal(oracle.State,turn.RandomState);
    }
}
