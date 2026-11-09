using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class ShopMedicine002Tests
{
    private static PartyPokemon Member(ushort hp) => PartyPokemon.Create(42,
        new(SpeciesId.Mudkip,50,ExperienceTables.MediumSlow(50),NatureId.Hardy,IndividualValues.Max,new(),67),
        [new((int)MoveId.Tackle,20,35)]) with {CurrentHp=hp,OriginalTrainerId=99};

    [Theory]
    [InlineData(1,61)][InlineData(20,80)][InlineData(0,0)]
    public void EffectiveSuperPotionRestoresSixtyAndNeverRevives(ushort before,ushort after)
    {
        var member=Member(before);
        var result=BattleItemEffects.Apply(ItemId.SuperPotion,member);
        Assert.Equal(before!=0,result.Applied);
        Assert.Equal(after,result.Pokemon.CurrentHp);
        Assert.Equal(member,result.Pokemon with {CurrentHp=before});
    }

    [Fact]
    public void HealingClampsAndFullHpUseLeavesTheOriginalMemberUntouched()
    {
        var full=Member(1);
        full=full with{CurrentHp=full.MaxHp};
        var declined=BattleItemEffects.Apply(ItemId.SuperPotion,full);
        Assert.False(declined.Applied);
        Assert.Same(full,declined.Pokemon);
        var partial=BattleItemEffects.Apply(ItemId.SuperPotion,full with{CurrentHp=(ushort)(full.MaxHp-7)});
        Assert.True(partial.Applied);
        Assert.Equal(full.MaxHp,partial.Pokemon.CurrentHp);
        Assert.Equal(full,partial.Pokemon);
    }
}
