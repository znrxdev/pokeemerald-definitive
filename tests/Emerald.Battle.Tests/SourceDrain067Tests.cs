using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class SourceDrain067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,ushort ability=0)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static BattleState Duel(ushort ability,ItemId? item,ushort foeAbility=0,MoveId move=MoveId.MegaDrain)
    {
        var hero=Mon(SpeciesId.Treecko,ability);var battle=new BattleState(hero,Mon(SpeciesId.Mudkip,foeAbility),[move],[MoveId.Withdraw]);battle.SwitchPlayer(PartyPokemon.Create(1,hero,[new((int)move,MoveCatalog.Get(move).Pp,MoveCatalog.Get(move).Pp)],currentHp:10,heldItem:item));battle.SwitchOpponent(PartyPokemon.Create(2,Mon(SpeciesId.Mudkip,foeAbility),[new((int)MoveId.Withdraw,40,40)],currentHp:9));return battle;
    }
    [Theory][InlineData(MoveId.Absorb,50)][InlineData(MoveId.MegaDrain,50)][InlineData(MoveId.LeechLife,50)][InlineData(MoveId.GigaDrain,50)][InlineData(MoveId.DrainPunch,50)][InlineData(MoveId.HornLeech,50)][InlineData(MoveId.DrainingKiss,75)][InlineData(MoveId.OblivionWing,75)][InlineData(MoveId.BouncyBubble,100)][InlineData(MoveId.BitterBlade,50)]
    public void SourceFamilyRetainsItsPrimaryDrainPercentage(MoveId move,byte percentage)
    {Assert.True(SourceDrainRules067.Contains(move));Assert.Equal(percentage,MoveCatalog.Get(move).DrainPercent);Assert.True(BattleState.HasPrimaryHandler(move));}
    [Theory][InlineData(0,5)][InlineData(103,4)]
    public void KlutzDisablesBigRootAfterActualHpFloor(ushort ability,ushort restored)
    {var battle=Duel(ability,ItemId.BigRoot);var rng=new Sfc32Random(1);var result=battle.ResolveTurn(MoveId.MegaDrain,ref rng,MoveId.Withdraw);Assert.Equal(restored,result.Player.DrainHealHp);Assert.Equal(10+restored,battle.PlayerHp);Assert.Equal(ItemId.BigRoot,battle.PlayerHeldItem);}
    [Fact] public void MagicGuardPreventsLiquidOozeInsteadOfHealing()
    {var battle=Duel(98,null,64);var rng=new Sfc32Random(1);var result=battle.ResolveTurn(MoveId.MegaDrain,ref rng,MoveId.Withdraw);Assert.Equal(0,result.Player.DrainDamageHp);Assert.Equal(0,result.Player.DrainHealHp);Assert.Equal(10,battle.PlayerHp);Assert.Equal(0,battle.OpponentHp);}
    [Theory][InlineData(256)][InlineData(292)]
    public void UnreviewedAbilitiesRejectWithoutPpOrRandomCommit(ushort ability)
    {var battle=Duel(ability,null);var rng=new Sfc32Random(1);var before=rng.Capture();var pp=battle.PlayerPp[MoveId.MegaDrain];Assert.Throws<NotSupportedException>(()=>battle.ResolveTurn(MoveId.MegaDrain,ref rng,MoveId.Withdraw));Assert.Equal(before,rng.Capture());Assert.Equal(pp,battle.PlayerPp[MoveId.MegaDrain]);Assert.Equal(10,battle.PlayerHp);}
    [Theory][InlineData(MoveId.Absorb)][InlineData(MoveId.MegaDrain)]
    public void TargetIlluminateDoesNotChangeThePrimaryDrainCallback(MoveId move)
    {
        var battle=Duel(0,null,35,move);var rng=new Sfc32Random(1);
        var result=battle.ResolveTurn(move,ref rng,MoveId.Withdraw);
        // Even the minimum roll exceeds the target's9HP. Source drain uses
        // actual lostHP: floor(9*50/100)=4, not overkill or target ability.
        Assert.Equal(0,battle.OpponentHp);Assert.Equal(4,result.Player.DrainHealHp);
        Assert.Equal(14,battle.PlayerHp);Assert.Equal(0,result.Player.DrainDamageHp);
    }
    [Fact] public void PrimaryAbsorbHasNoSecondaryShieldDustOrCloakGate()
    {var battle=Duel(0,null,19);var foe=Mon(SpeciesId.Mudkip,19);battle.SwitchOpponent(PartyPokemon.Create(2,foe,[new((int)MoveId.Withdraw,40,40)],currentHp:9,heldItem:ItemId.CovertCloak));var rng=new Sfc32Random(1);var result=battle.ResolveTurn(MoveId.MegaDrain,ref rng,MoveId.Withdraw);Assert.Equal(4,result.Player.DrainHealHp);}
}
