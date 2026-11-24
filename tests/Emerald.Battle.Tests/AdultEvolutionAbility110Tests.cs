using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class AdultEvolutionAbility110Tests
{
    private static PersistentPokemon Mon(SpeciesId species, ushort ability = 0) => new(
        species, 30, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, 30),
        NatureId.Hardy, IndividualValues.Max, new(), ability);

    [Theory]
    [InlineData(1u, 2u, 50)]
    [InlineData(1u, 200u, 30)]
    [InlineData(1u, null, 40)]
    public void RivalryUsesKnownGenderAtThePowerBoundary(uint attacker, uint? target, ushort power)
    {
        var input = new DamageInput(Mon((SpeciesId)267, SourceSpeciesAbilityRules110.Rivalry), Mon(SpeciesId.Zigzagoon),
            MoveId.Gust, Randomize: false, AttackerPersonality: attacker, DefenderPersonality: target);
        var baseline = input with { Attacker = input.Attacker with { AbilityId = 0 }, PowerOverride = power };
        Assert.Equal(DamageCalculator.Calculate(baseline), DamageCalculator.Calculate(input));
    }

    [Fact]
    public void SwarmActivatesAtOneThirdHpForBugMovesOnly()
    {
        var mon = Mon((SpeciesId)267, SourceSpeciesAbilityRules110.Swarm);
        var input = new DamageInput(mon, Mon(SpeciesId.Zigzagoon), MoveId.Gust, CurrentHp: (ushort)(mon.CalculateStats().Hp / 3));
        var flying = MoveCatalog.Get(MoveId.Gust);
        var bug = flying with { Type = PokemonType.Bug };
        Assert.Equal((ushort)60, SourceAttackModifiers067.Apply(40, bug, input));
        Assert.Equal((ushort)40, SourceAttackModifiers067.Apply(40, bug, input with { CurrentHp = (ushort)(input.CurrentHp!.Value + 1) }));
        Assert.Equal((ushort)40, SourceAttackModifiers067.Apply(40, flying, input));
    }

    [Theory]
    [InlineData(70, 0, 100, 91)]
    [InlineData(70, -1, 80, 53)]
    [InlineData(100, 0, 100, 100)]
    public void CompoundEyesAppliesAfterStagesBeforeTargetModifiers(byte accuracy, sbyte stage, int targetPercent, byte result)
    {
        Assert.Equal(result, AccuracyCalculator.Effective(accuracy, stage, targetAccuracyPercent: targetPercent, compoundEyes: true));
    }
}
