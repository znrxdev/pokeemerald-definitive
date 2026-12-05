using Emerald.Core;
namespace Emerald.Battle.Tests;
public sealed class ConditionalPower067Tests
{
    private static PersistentPokemon Mon(SpeciesId species,ushort ability=0)=>new(species,30,ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,30),NatureId.Hardy,IndividualValues.Max,new(),ability);
    private static DamageInput Input(MoveId move)=>new(Mon(SpeciesId.Treecko),Mon(SpeciesId.Mudkip),move,Randomize:false);
    [Theory][InlineData(PrimaryStatusCondition.None,140)][InlineData(PrimaryStatusCondition.Burn,140)][InlineData(PrimaryStatusCondition.Poison,140)][InlineData(PrimaryStatusCondition.ToxicPoison,140)][InlineData(PrimaryStatusCondition.Paralysis,140)]
    public void FacadeBurnedInputAndPrimaryStatusBoostWithoutBurnHalving(PrimaryStatusCondition status,ushort power)
    {
        var input=Input(MoveId.Facade) with{AttackerStatus=status,Burned=true};var expected=DamageCalculator.CalculateRaw(30,41,44,MoveCatalog.Get(MoveId.Facade) with{Power=power},false,false,1,randomize:false);Assert.Equal(expected.Damage,DamageCalculator.Calculate(input).Damage);
    }
    [Theory][InlineData(39,130)][InlineData(40,65)]
    public void BrineUsesInclusiveFloorHalfOfOddMaxHp(ushort hp,ushort power)
    {var input=Input(MoveId.Brine) with{DefenderHp=hp};Assert.Equal(power==130?22u:11u,DamageCalculator.Calculate(input).Damage);}
    [Theory][InlineData(MoveId.Hex,PrimaryStatusCondition.Burn,130)][InlineData(MoveId.Hex,PrimaryStatusCondition.Sleep,130)][InlineData(MoveId.Venoshock,PrimaryStatusCondition.Burn,65)][InlineData(MoveId.Venoshock,PrimaryStatusCondition.ToxicPoison,130)]
    public void TargetMasksResolveIntrinsicPowerBeforeOtherModifiers(MoveId move,PrimaryStatusCondition status,ushort power)
    {var input=Input(move) with{DefenderStatus=status};Assert.Equal(power,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),input).Power);}
    [Theory]
    [InlineData(MoveId.BarbBarrage, PrimaryStatusCondition.None, 60)]
    [InlineData(MoveId.BarbBarrage, PrimaryStatusCondition.Burn, 60)]
    [InlineData(MoveId.BarbBarrage, PrimaryStatusCondition.Poison, 120)]
    [InlineData(MoveId.BarbBarrage, PrimaryStatusCondition.ToxicPoison, 120)]
    [InlineData(MoveId.InfernalParade, PrimaryStatusCondition.None, 60)]
    [InlineData(MoveId.InfernalParade, PrimaryStatusCondition.Paralysis, 120)]
    [InlineData(MoveId.InfernalParade, PrimaryStatusCondition.Sleep, 120)]
    public void AdditionalStatusMovesUseTheTargetConditionBeforeTechnician(MoveId move, PrimaryStatusCondition status, ushort power)
    {
        var input = Input(move) with { DefenderStatus = status, Attacker = Mon(SpeciesId.Treecko, 101) };
        var resolved = SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move), input);
        Assert.Equal(power, resolved.Power);
        Assert.Equal(power == 60 ? 90 : 120, SourcePowerRules067.Apply(resolved, 101).Power);
    }

    [Theory]
    [InlineData(MoveId.BarbBarrage, SecondaryEffectKind.Poison, 50)]
    [InlineData(MoveId.InfernalParade, SecondaryEffectKind.Burn, 30)]
    public void StatusDamageUsesOneSecondaryRollAndSupportsSheerForce(MoveId move, SecondaryEffectKind ailment, int chance)
    {
        var ordinary = new BattleState(Mon(SpeciesId.Treecko), Mon(SpeciesId.Mudkip), [move], [MoveId.Withdraw]);
        var boosted = new BattleState(Mon(SpeciesId.Treecko, 125), Mon(SpeciesId.Mudkip), [move], [MoveId.Withdraw]);
        var random = new Sfc32Random(7);
        var boostedRandom = random;
        var hit = ordinary.ResolveTurn(move, ref random, MoveId.Withdraw).Player;
        var boostedHit = boosted.ResolveTurn(move, ref boostedRandom, MoveId.Withdraw).Player;
        var effect = Assert.Single(hit.SecondaryEffects!);
        var expectedRoll = new Sfc32Random(0);
        expectedRoll.Restore(hit.Damage!.Value.RandomState);
        Assert.Equal(ailment, effect.Kind);
        Assert.Equal(SecondaryEffectRules.RollPercent(ref expectedRoll), effect.Roll);
        Assert.Equal(chance, Assert.Single(MoveCatalog.Get(move).SecondaryEffects!).Chance);
        Assert.Equal(effect.Roll >= 100 - chance, effect.Applied);
        Assert.Equal(MoveCatalog.Get(move).Pp - 1, ordinary.PlayerPp[move]);
        Assert.True(boostedHit.Damage!.Value.Damage > hit.Damage.Value.Damage);
        Assert.Empty(boostedHit.SecondaryEffects!);
    }
    [Fact] public void ComatoseIsSleepForHexButNotVenoshock()
    {foreach(var move in new[]{MoveId.Hex,MoveId.Venoshock}){var input=Input(move) with{Defender=Mon(SpeciesId.Mudkip,213)};Assert.Equal(move==MoveId.Hex?130:65,SourceConditionalPower067.Intrinsic(MoveCatalog.Get(move),input).Power);}}
    [Theory][InlineData(false,110)][InlineData(true,82)]
    public void AcrobaticsItemConditionPrecedesTechnicianThreshold(bool held,ushort expectedPower)
    {
        var input=Input(MoveId.Acrobatics) with{Attacker=Mon(SpeciesId.Treecko,101),HeldItem=held?ItemId.ProtectivePads:null};var move=SourceConditionalPower067.Intrinsic(MoveCatalog.Get(MoveId.Acrobatics),input);Assert.Equal(expectedPower,SourcePowerRules067.Apply(move,101).Power);Assert.Equal((ushort)55,MoveCatalog.Get(MoveId.Acrobatics).Power);
    }
    [Fact] public void ReviewedGutsFacadeCombinesAttackAndMoveModifiers()
    {
        var input=Input(MoveId.Facade) with{Attacker=Mon(SpeciesId.Treecko,62),AttackerStatus=PrimaryStatusCondition.Burn,Burned=true};
        // Atk41*1.5 half-down ->61; Facade140; floor(14*140*61/44/50)+2=56.
        Assert.Equal(56u,DamageCalculator.Calculate(input).Damage);
        var state=new BattleState(input.Attacker,input.Defender,[MoveId.Facade],[MoveId.Withdraw]);
        state.PlayerStatus.Restore(new(PrimaryStatusCondition.Burn));var rng=new Sfc32Random(1);
        var turn=state.ResolveTurn(MoveId.Facade,ref rng,MoveId.Withdraw);
        Assert.Equal(50u,turn.Player.Damage!.Value.Damage);Assert.Equal(19,state.PlayerPp[MoveId.Facade]);
    }
}
