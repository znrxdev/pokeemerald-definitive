using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class PpRecovery067Tests
{
    private static PartyPokemon Mon(ushort? hp=null)=>PartyPokemon.Create(67,new(SpeciesId.Mudkip,10,ExperienceTables.MediumSlow(10),NatureId.Hardy,IndividualValues.Max,new(),0),[new MoveState(33,7,56),new MoveState(45,2,40)],currentHp:hp);
    [Theory]
    [InlineData(ItemId.Ether,17,2)] [InlineData(ItemId.MaxEther,56,2)]
    [InlineData(ItemId.Elixir,17,12)] [InlineData(ItemId.MaxElixir,56,40)]
    public void RestoreUsesSourceScopeAndPreservesPpUpCapacity(ItemId item,int first,int second)
    {
        var member=Mon();var effect=BattleItemEffects.Apply(item,member,0);
        Assert.True(effect.Applied);Assert.Equal(first,effect.Pokemon.Moves[0].CurrentPp);Assert.Equal(second,effect.Pokemon.Moves[1].CurrentPp);
        Assert.Equal(56,effect.Pokemon.Moves[0].MaxPp);Assert.Equal(member.Personality,effect.Pokemon.Personality);
        Assert.Equal(member.Pokemon,effect.Pokemon.Pokemon);Assert.Equal(member.CurrentHp,effect.Pokemon.CurrentHp);
    }
    [Fact]
    public void MissingSlotAndFullPpHaveNoEffect()
    {
        var member=Mon();
        Assert.False(BattleItemEffects.Apply(ItemId.Ether,member).Applied);
        Assert.False(BattleItemEffects.Apply(ItemId.MaxEther,member,2).Applied);
        var full=BattleItemEffects.Apply(ItemId.MaxElixir,member).Pokemon;
        Assert.False(BattleItemEffects.Apply(ItemId.Ether,full,0).Applied);
        Assert.False(BattleItemEffects.Apply(ItemId.Elixir,full).Applied);
    }
    [Fact]
    public void RestoreCapsAtStoredMaximumAndCanTargetAFaintedMember()
    {
        var member=Mon(0) with{Moves=[new MoveState(33,54,56)]};
        var result=BattleItemEffects.Apply(ItemId.Ether,member,0);
        Assert.True(result.Applied);Assert.Equal(56,result.Pokemon.Moves[0].CurrentPp);Assert.True(result.Pokemon.IsFainted);
    }
    [Fact]
    public void ActivePpRecoveryPreservesBattleLocalEffectsAndRejectsChangedSlotsAtomically()
    {
        var member=Mon();var battle=new BattleState(member.Pokemon,member.Pokemon,[MoveId.Tackle,MoveId.Growl],deferVictoryRewards:true);
        battle.SwitchPlayer(member);battle.PlayerVolatile.TryApplyTaunt(false);battle.PlayerStages[Stat.Attack]=8;
        battle.ApplyPlayerPpRecovery(BattleItemEffects.Apply(ItemId.Ether,member,0).Pokemon.Moves);
        Assert.Equal(17,battle.PlayerPp[MoveId.Tackle]);Assert.Equal(3,battle.PlayerVolatile.TauntTurns);Assert.Equal(8,battle.PlayerStages[Stat.Attack]);
        Assert.Throws<InvalidOperationException>(()=>battle.ApplyPlayerPpRecovery([new MoveState(45,40,40),new MoveState(33,56,56)]));
        Assert.Equal(17,battle.PlayerPp[MoveId.Tackle]);Assert.Equal(2,battle.PlayerPp[MoveId.Growl]);
    }
}
