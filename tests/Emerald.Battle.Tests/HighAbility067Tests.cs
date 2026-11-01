using Emerald.Core;
namespace Emerald.Battle.Tests;

public sealed class HighAbility067Tests
{
    private static PersistentPokemon Mon(ushort ability)=>new(SpeciesId.Mudkip,30,ExperienceTables.MediumSlow(30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory]
    [InlineData(270,PrimaryStatusCondition.Burn,MoveId.Ember)]
    [InlineData(272,PrimaryStatusCondition.Burn,MoveId.Ember)]
    [InlineData(272,PrimaryStatusCondition.Freeze,MoveId.IceBeam)]
    [InlineData(272,PrimaryStatusCondition.Paralysis,MoveId.Thunderbolt)]
    public void HighAbilityUsesFullIdentityAtStatusPhaseWithoutExtraRandomDraws(ushort ability,PrimaryStatusCondition status,MoveId move)
    {
        bool found=false;
        for(uint seed=0;seed<512&&!found;seed++)
        {
            // The faster target has already acted, isolating the status application
            // from freeze/paralysis turn-start RNG and action cancellation.
            BattleState Create(ushort id)=>new(Mon(0),Mon(id) with{Level=50},[move],[MoveId.Growl],deferVictoryRewards:true);
            var ordinary=Create(0);var random=new Sfc32Random(seed);var normal=ordinary.ResolveTurn(move,ref random,MoveId.Growl);
            if(ordinary.OpponentStatus.Condition!=status)continue;
            found=true;var blocked=Create(ability);random=new(seed);var actual=blocked.ResolveTurn(move,ref random,MoveId.Growl);
            Assert.Equal(PrimaryStatusCondition.None,blocked.OpponentStatus.Condition);
            Assert.Equal(SecondaryEffectFailure.AbilityBlocked,Assert.Single(actual.Player.SecondaryEffects!).Failure);
            Assert.Equal(normal.RandomState,actual.RandomState);Assert.Equal(ability,blocked.Opponent.AbilityId);
        }
        Assert.True(found);
    }
}
