using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class Technician067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,ushort ability=0)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    [Theory][InlineData(15,22)][InlineData(59,88)][InlineData(60,90)][InlineData(61,61)]
    public void CurrentIntrinsicPowerUsesInclusiveThresholdAndHalfDown(ushort intrinsic,ushort expected)
    {var data=MoveCatalog.Get(MoveId.TripleAxel) with{Power=intrinsic};Assert.Equal(expected,SourcePowerRules067.Apply(data,101).Power);Assert.Equal(intrinsic,SourcePowerRules067.Apply(data,0).Power);}
    [Fact] public void DamageEntryPointAppliesTechnicianAfterPerHitPowerOverride()
    {
        var defender=Mon(SpeciesId.Mudkip);var input=new DamageInput(Mon(SpeciesId.Treecko,101),defender,MoveId.TripleAxel,Randomize:false,PowerOverride:60);var expected=input with{Attacker=Mon(SpeciesId.Treecko),PowerOverride=90};Assert.Equal(DamageCalculator.Calculate(expected,6,6),DamageCalculator.Calculate(input,6,6));input=input with{PowerOverride=61};expected=expected with{PowerOverride=61};Assert.Equal(DamageCalculator.Calculate(expected),DamageCalculator.Calculate(input));Assert.Equal((ushort)20,MoveCatalog.Get(MoveId.TripleAxel).Power);
    }
    [Theory][InlineData(MoveId.Bite)][InlineData(MoveId.Confusion)]
    public void DeferredTargetOrLegacyPowerFamilyRejectsBeforeCommit(MoveId move)
    {
        var s=new BattleState(Mon(SpeciesId.Treecko,101),Mon(SpeciesId.Mudkip),[move],[MoveId.Withdraw]);var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(move,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(MoveCatalog.Get(move).Pp,s.PlayerPp[move]);
    }
    [Fact] public void StruggleRemainsAnExplicitDeferredExceptionWhenFallbackIsLegal()
    {
        var player=Mon(SpeciesId.Treecko,101);var s=new BattleState(player,Mon(SpeciesId.Mudkip),[MoveId.Tackle],[MoveId.Withdraw]);s.SwitchPlayer(PartyPokemon.Create(1,player,[new((int)MoveId.Tackle,0,35)]));Assert.True(s.RequiresStruggle(true));var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.Struggle,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(0,s.PlayerPp[MoveId.Tackle]);
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void PowerItemOrSuppressionGuardPreservesPpAndRandom(bool gas)
    {
        var player=Mon(SpeciesId.Treecko,101);var s=new BattleState(player,Mon(SpeciesId.Mudkip,gas?(ushort)256:(ushort)0),[MoveId.Tackle],[MoveId.Withdraw]);s.SwitchPlayer(PartyPokemon.Create(1,player,[new((int)MoveId.Tackle,35,35)],heldItem:gas?null:ItemId.LoadedDice));var r=new Sfc32Random(1);var before=r.Capture();Assert.Throws<NotSupportedException>(()=>s.ResolveTurn(MoveId.Tackle,ref r,MoveId.Withdraw));Assert.Equal(before,r.Capture());Assert.Equal(35,s.PlayerPp[MoveId.Tackle]);
    }
    [Theory][InlineData(MoveId.Swift,1,32)][InlineData(MoveId.Swift,2,24)][InlineData(MoveId.BrutalSwing,3,19)][InlineData(MoveId.RazorLeaf,2,50)]
    public void SpreadPowerPrecedesTargetModifierAndTypeRounding(MoveId move,int present,uint expected)
    {
        var input=new DamageInput(Mon(SpeciesId.Treecko,101),Mon(SpeciesId.Mudkip),move,Randomize:false,PresentTargets:present);
        Assert.Equal(expected,DamageCalculator.Calculate(input).Damage);
    }
    [Fact] public void ConfiguredContactFlagsDistinguishFeintAttackAndAncientPower()
    {
        Assert.True(SourceContactRules067.MoveFlags(MoveId.FeintAttack).MakesContact);Assert.False(SourceContactRules067.MoveFlags(MoveId.AncientPower).MakesContact);
        foreach(var move in new[]{MoveId.FeintAttack,MoveId.AncientPower})
        {var s=new BattleState(Mon(SpeciesId.Treecko,101),Mon(SpeciesId.Mudkip,24),[move],[MoveId.Withdraw]);var r=new Sfc32Random(1);s.ResolveTurn(move,ref r,MoveId.Withdraw);Assert.Equal(move==MoveId.FeintAttack?64:73,s.PlayerHp);}
    }
}
