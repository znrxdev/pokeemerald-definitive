using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class RecklessPower067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,ushort ability)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory][InlineData(11,13)][InlineData(13,16)][InlineData(90,108)][InlineData(130,156)]
    public void NativeFixedPointPowerUsesNearestHalfDown(ushort power,ushort expected)=>Assert.Equal(expected,SourcePowerRules067.BoostPower(power));
    [Fact] public void UnrelatedEffectAndItsCatalogPowerAreUnchangedInBothDamageEntryPoints()
    {
        var defender=Mon(SpeciesId.Mudkip,0);var original=new DamageInput(Mon(SpeciesId.Treecko,0),defender,MoveId.Tackle,Randomize:false);var reckless=original with{Attacker=Mon(SpeciesId.Treecko,120)};
        Assert.Equal(DamageCalculator.Calculate(original),DamageCalculator.Calculate(reckless));Assert.Equal(DamageCalculator.Calculate(original,6,6),DamageCalculator.Calculate(reckless,6,6));Assert.Equal((ushort)40,MoveCatalog.Get(MoveId.Tackle).Power);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void UnreviewedItemOrSuppressionRejectsBeforeRandomAndPp(bool gas)
    {
        var player=Mon(SpeciesId.Treecko,120);var s=new BattleState(player,Mon(SpeciesId.Mudkip,gas?(ushort)256:(ushort)0),[MoveId.DoubleEdge],[MoveId.Withdraw]);s.SwitchPlayer(PartyPokemon.Create(1,player,[new((int)MoveId.DoubleEdge,15,15)],heldItem:gas?null:ItemId.LoadedDice));var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.DoubleEdge,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(15,s.PlayerPp[MoveId.DoubleEdge]);Assert.Equal(73,s.PlayerHp);
    }
    [Fact] public void RecklessBoostNeverChangesProtectedCrashHpFormula()
    {
        var s=new BattleState(Mon(SpeciesId.Treecko,120),Mon(SpeciesId.Mudkip,0),[MoveId.HighJumpKick],[MoveId.Protect]);var r=new Sfc32Random(1);var t=s.ResolveTurn(MoveId.HighJumpKick,ref r,MoveId.Protect);Assert.Equal(36,t.Player.Crash!.Requested);Assert.Equal(37,s.PlayerHp);Assert.Equal(21u,r.Capture().Counter);Assert.Equal((ushort)130,MoveCatalog.Get(MoveId.HighJumpKick).Power);
    }
}
