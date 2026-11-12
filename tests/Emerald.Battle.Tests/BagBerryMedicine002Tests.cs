using Emerald.Core;
using Xunit;

namespace Emerald.Battle.Tests;

public sealed class BagBerryMedicine002Tests
{
    private static PartyPokemon Member(ushort hp,ushort ability=67)=>PartyPokemon.Create(42,
        new(SpeciesId.Mudkip,30,21760,NatureId.Hardy,IndividualValues.Max,new(),ability),
        [new((int)MoveId.Tackle,20,35)],currentHp:hp) with{OriginalTrainerId=99};

    // Literal gItemEffect_OranBerry quantity10 and Sitrus ITEM6_HEAL_HP_QUARTER;
    // these are manual uses, without the held-berry <=half-HP requirement.
    [Theory]
    [InlineData(ItemId.OranBerry,20,30,true)]
    [InlineData(ItemId.OranBerry,70,79,true)]
    [InlineData(ItemId.OranBerry,79,79,false)]
    [InlineData(ItemId.OranBerry,0,0,false)]
    [InlineData(ItemId.SitrusBerry,20,39,true)]
    [InlineData(ItemId.SitrusBerry,70,79,true)]
    [InlineData(ItemId.SitrusBerry,79,79,false)]
    [InlineData(ItemId.SitrusBerry,0,0,false)]
    public void ManualHpBerriesUseLiteralEffectsAndPreserveOtherProperties(ItemId item,ushort hp,ushort after,bool applied)
    {
        var member=Member(hp) with{HeldItem=ItemId.BrightPowder};
        Assert.Equal(79,member.MaxHp);
        var result=BattleItemEffects.Apply(item,member);
        Assert.Equal(applied,result.Applied);
        Assert.Equal(after,result.Pokemon.CurrentHp);
        Assert.Equal(member,result.Pokemon with{CurrentHp=hp});
        if(!applied)Assert.Same(member,result.Pokemon);
    }

    [Theory]
    [InlineData(103)] // Klutz
    [InlineData(247)] // Ripen
    [InlineData(127)] // Unnerve
    public void BagUseDoesNotApplyEquippedBerrySuppressionOrRipen(ushort ability)
    {
        var member=Member(60,ability);
        Assert.Equal(70,BattleItemEffects.Apply(ItemId.OranBerry,member).Pokemon.CurrentHp);
        Assert.Equal(79,BattleItemEffects.Apply(ItemId.SitrusBerry,member).Pokemon.CurrentHp);
    }

    [Theory]
    [InlineData(PrimaryStatusCondition.Poison,true)]
    [InlineData(PrimaryStatusCondition.ToxicPoison,true)]
    [InlineData(PrimaryStatusCondition.None,false)]
    [InlineData(PrimaryStatusCondition.Paralysis,false)]
    [InlineData(PrimaryStatusCondition.Burn,false)]
    [InlineData(PrimaryStatusCondition.Sleep,false)]
    public void PechaUsesTheOriginalAntidoteEffect(PrimaryStatusCondition condition,bool applied)
    {
        var status=new PersistentStatus(condition,condition==PrimaryStatusCondition.ToxicPoison?(byte)6:(byte)0,
            condition==PrimaryStatusCondition.Sleep?(byte)2:(byte)0);
        var member=Member(30) with{Status=status};
        var result=BattleItemEffects.Apply(ItemId.PechaBerry,member);
        Assert.Equal(applied,result.Applied);
        Assert.Equal(applied?default:status,result.Pokemon.Status);
        Assert.Equal(member,result.Pokemon with{Status=status});
        if(!applied)Assert.Same(member,result.Pokemon);
    }

    [Fact]
    public void PechaCannotReviveAPoisonedFaintedPokemon()
    {
        var member=Member(0) with{Status=new(PrimaryStatusCondition.Poison)};
        var result=BattleItemEffects.Apply(ItemId.PechaBerry,member);
        Assert.False(result.Applied);
        Assert.Same(member,result.Pokemon);
    }
}
