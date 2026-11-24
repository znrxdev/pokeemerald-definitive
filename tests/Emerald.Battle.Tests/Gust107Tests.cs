using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Gust107Tests
{
    [Fact]
    public void OneSourceRowBindsMovePriorityTargetPpContactAndCritical()
    {
        var move = MoveCatalog.Get(MoveId.Gust);
        Assert.Equal((ushort)40, move.Power);
        Assert.Equal((byte)100, move.Accuracy);
        Assert.Equal((byte)35, move.Pp);
        Assert.Equal(PokemonType.Flying, move.Type);
        Assert.Equal(MoveCategory.Special, move.Category);
        Assert.Equal((sbyte)0, BattleSourceRules.Priority(MoveId.Gust));
        Assert.Equal("TARGET_SELECTED", BattleSourceRules.Target(MoveId.Gust));
        Assert.Equal((byte)1, SourcePpRules067.Cost(MoveId.Gust, 0));
        Assert.Equal((byte)2, SourcePpRules067.Cost(MoveId.Gust, 46));
        Assert.False(SourcePpRules067.EncoreBanned(MoveId.Gust));
        Assert.False(SourceContactRules067.MoveFlags(MoveId.Gust).MakesContact);
        Assert.False(SourceContactRules067.MoveFlags(MoveId.Gust).PunchingMove);
        Assert.Equal(0, SourceCriticalRules.Move(MoveId.Gust).Stage);
        Assert.False(SourceCriticalRules.Move(MoveId.Gust).Always);
    }

    [Theory]
    [InlineData(false, false, 1.0, 18u, 36u)]
    [InlineData(true, false, 1.0, 27u, 54u)]
    [InlineData(false, true, 1.0, 27u, 54u)]
    [InlineData(true, true, 1.0, 40u, 80u)]
    [InlineData(true, true, 0.5, 20u, 40u)]
    [InlineData(false, true, 2.0, 54u, 108u)]
    public void AirborneDoublesFinalDamageRatherThanBasePower(bool critical, bool stab, double type,
        uint ordinary, uint airborne)
    {
        var move = MoveCatalog.Get(MoveId.Gust);
        var normal = DamageCalculator.CalculateRaw(20, 100, 50, move, critical, stab, type, randomize: false);
        var onAir = DamageCalculator.CalculateRaw(20, 100, 50, move, critical, stab, type,
            randomize: false, defenderAirborne107: true);
        Assert.Equal(ordinary, normal.Damage);
        Assert.Equal(airborne, onAir.Damage);
        Assert.Equal((ushort)40, MoveCatalog.Get(MoveId.Gust).Power);
    }

    private static PersistentPokemon Mon(SpeciesId species, byte level, ushort ability = 0) =>
        new(species, level, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, new(), ability);

    [Fact]
    public void RealTurnHitsAChargedBounceAndUsesSpecialStatsWithOrdinaryAccuracyAndPp()
    {
        var own = Mon(SpeciesId.Wingull, 40);
        var foe = Mon(SpeciesId.Zigzagoon, 40);
        var battle = new BattleState(own, foe, [MoveId.Harden, MoveId.Gust], [MoveId.Bounce], deferVictoryRewards: true);
        var random = new Sfc32Random(7);
        var first = battle.ResolveTurn(MoveId.Harden, ref random, MoveId.Bounce);
        Assert.True(first.Opponent.TwoTurn002?.Charging);
        var turn = battle.ResolveTurn(MoveId.Gust, ref random, MoveId.Bounce);
        Assert.True(turn.PlayerActionOrder003![0]);
        Assert.True(turn.Player.Hit);
        Assert.False(turn.Player.AvoidedAirborne002);
        var damage = Assert.IsType<DamageResult>(turn.Player.Damage);
        var attack = own.CalculateStats().SpecialAttack;
        var defense = foe.CalculateStats().SpecialDefense;
        uint expected = (uint)((ulong)40 * attack * (2u * own.Level / 5 + 2) / defense / 50 + 2);
        if (damage.IsCritical) expected = expected * 3 / 2;
        expected = expected * damage.RollPercent / 100;
        expected = expected * 3 / 2; // Wingull's Flying STAB.
        Assert.Equal(expected * 2, damage.Damage);
        Assert.Equal((byte)34, battle.PlayerPp[MoveId.Gust]);
        Assert.NotNull(turn.Player.Accuracy);
    }

    [Theory]
    [InlineData(274)]
    [InlineData(277)]
    public void UnreviewedWindTargetCallbacksRejectBeforePpOrRng(ushort ability)
    {
        var battle = new BattleState(Mon(SpeciesId.Wingull, 20), Mon(SpeciesId.Zigzagoon, 20, ability),
            [MoveId.Gust], [MoveId.Harden], deferVictoryRewards: true);
        var random = new Sfc32Random(2);
        var before = random.Capture();
        Assert.Throws<NotSupportedException>(() => battle.ResolveTurn(MoveId.Gust, ref random, MoveId.Harden));
        Assert.Equal(before, random.Capture());
        Assert.Equal((byte)35, battle.PlayerPp[MoveId.Gust]);
        Assert.Equal(BattleStatus.AwaitingAction, battle.Status);
    }

    [Fact]
    public void TechnicianUsesTheExistingPowerModifier()
    {
        var ordinary = DamageCalculator.Calculate(new(Mon(SpeciesId.Wingull, 20), Mon(SpeciesId.Zigzagoon, 20),
            MoveId.Gust, Randomize: false));
        var boosted = DamageCalculator.Calculate(new(Mon(SpeciesId.Wingull, 20, 101), Mon(SpeciesId.Zigzagoon, 20),
            MoveId.Gust, Randomize: false));
        Assert.True(boosted.Damage > ordinary.Damage);
        Assert.Equal((ushort)40, MoveCatalog.Get(MoveId.Gust).Power);
    }
}
