using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class ThickFat002Tests
{
    private static PersistentPokemon Mon(byte level, ushort ability = 0, IndividualValues? ivs = null) =>
        new(SpeciesId.Zigzagoon, level, ExperienceTables.For(GrowthRate.MediumFast, level),
            NatureId.Hardy, ivs ?? IndividualValues.Max, new(), ability);

    [Theory]
    [InlineData(MoveId.Ember, 0, 0, null, false, 29u)]
    [InlineData(MoveId.Ember, 0, 47, null, false, 15u)]
    [InlineData(MoveId.IceBeam, 0, 47, null, false, 15u)]
    [InlineData(MoveId.FirePunch, 0, 47, null, false, 15u)]
    [InlineData(MoveId.WaterPulse, 0, 47, null, false, 29u)]
    [InlineData(MoveId.Ember, 66, 0, (ushort)37, false, 42u)]
    [InlineData(MoveId.Ember, 66, 47, (ushort)38, false, 15u)]
    [InlineData(MoveId.Ember, 66, 47, (ushort)37, false, 22u)]
    [InlineData(MoveId.FirePunch, 37, 47, null, false, 29u)]
    [InlineData(MoveId.FirePunch, 62, 47, null, true, 22u)]
    public void SourceFactorsModifyTheSelectedStatBeforeOneFinalRounding(
        MoveId move, ushort userAbility, ushort targetAbility, ushort? hp, bool burned, uint expected)
    {
        // Lv50 attacker Atk/SpAtk 41, max HP 113. Defender Lv31 has
        // Def/SpDef 40. At P60, base damage is floor(60 * 22 * stat / 40 / 50) + 2.
        // Thick Fat gives stat 20. Blaze/Guts plus Thick Fat gives 31, not 30.
        var input = new DamageInput(Mon(50, userAbility, new(31, 12, 31, 31, 12, 31)),
            Mon(31, targetAbility), move, Randomize: false, CurrentHp: hp,
            Burned: burned, PowerOverride: 60);
        var random = new Sfc32Random(57);

        Assert.Equal(expected, DamageCalculator.Calculate(input, random).Damage);
        var staged = DamageCalculator.Calculate(input, 6, 6, random);
        Assert.Equal(expected, staged.Damage);
        Assert.Equal(random.State, staged.RandomState);
    }

    [Fact]
    public void ThickFatUsesCurrentStagesAndTheAttackersEffectiveMoveType()
    {
        var user = Mon(50, ivs: new(31, 12, 31, 31, 12, 31));
        var input = new DamageInput(user, Mon(31, 47), MoveId.IceBeam, Randomize: false, PowerOverride: 60);

        // At +2, 41 * 2 = 82. Halving gives 41 and base damage 29.
        Assert.Equal(29u, DamageCalculator.Calculate(input, 8, 6).Damage);
        Assert.Equal(56u, DamageCalculator.Calculate(input with { Move = MoveId.WaterPulse }, 8, 6).Damage);
    }

    [Fact]
    public void UnreviewedAbilityBypassRejectsBeforeRngOrPpCommit()
    {
        var battle = new BattleState(Mon(50, 104), Mon(31, 47), [MoveId.Ember], [MoveId.Withdraw]);
        var random = new Sfc32Random(1);
        var before = random.Capture();
        ushort hp = battle.OpponentHp;

        var error = Assert.Throws<NotSupportedException>(
            () => battle.ResolveTurn(MoveId.Ember, ref random, MoveId.Withdraw));

        Assert.Contains("Thick Fat", error.Message);
        Assert.Equal(before, random.Capture());
        Assert.Equal((byte)25, battle.PlayerPp[MoveId.Ember]);
        Assert.Equal(hp, battle.OpponentHp);
    }
}
