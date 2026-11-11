using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class WaterPulse002Tests
{
    private const uint HitSeed = 127777;
    private const uint KnockoutSeed = 154129;
    private static readonly Sfc32State AfterDamage = new(3366893432, 69142524, 491794519, 22, 1);
    private static readonly Sfc32State AfterLethalDamage = new(678551106, 3551747748, 4009306404, 23, 1);
    private static readonly Sfc32State AfterKnockoutChance = new(3554313995, 1724019268, 549657634, 24, 1);
    private static readonly Sfc32State AfterEndWithoutDuration = new(131226582, 2503783952, 1040822738, 24, 1);
    private static readonly Sfc32State AfterEndWithDuration = new(2507548747, 777470050, 3612791604, 25, 1);

    private static PersistentPokemon Mon(SpeciesId species, ushort ability = 0) =>
        new(species, 20, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, 20),
            NatureId.Hardy, IndividualValues.Max, new(), ability);

    private static BattleState Setup(ushort attackerAbility = 0, ushort defenderAbility = 0) =>
        new(Mon(SpeciesId.Mudkip, attackerAbility), Mon(SpeciesId.Zigzagoon, defenderAbility),
            [MoveId.WaterPulse], [MoveId.Withdraw], deferVictoryRewards: true);

    [Fact]
    public void CatalogUsesTheConfiguredSpecialNonContactPulseAndSharedPpRules()
    {
        var move = MoveCatalog.Get(MoveId.WaterPulse);
        Assert.Equal((ushort)352, (ushort)move.Id);
        Assert.Equal((ushort)60, move.Power);
        Assert.Equal((byte)100, move.Accuracy);
        Assert.Equal((byte)20, move.Pp);
        Assert.Equal(PokemonType.Water, move.Type);
        Assert.Equal(MoveCategory.Special, move.Category);
        Assert.False(move.SoundBased);
        Assert.False(SourceContactRules067.MoveFlags(move.Id).MakesContact);
        Assert.Equal((byte)2, SourcePpRules067.Cost(move.Id, 46));
        Assert.Equal("TARGET_SELECTED", BattleSourceRules.Target(move.Id));
        Assert.Equal(0, BattleSourceRules.Priority(move.Id));
        var effect = Assert.Single(move.SecondaryEffects!);
        Assert.Equal(SecondaryEffectKind.Confusion, effect.Kind);
        Assert.Equal((byte)20, effect.Chance);
        Assert.False(effect.Self);
    }

    [Theory]
    [InlineData(152648u, 79, 21u, 0)]
    [InlineData(HitSeed, 80, 21u, 2)]
    public void SourceTwentyPercentBoundaryHasExactlyTheExpectedDraws(uint seed, byte bucket, uint damage, byte duration)
    {
        // Independent SFC32 vectors. After the tie draw and both Quick Draw
        // rolls, critical and damage consume one draw each. Samples 52428/52429 straddle the
        // last 20% of the 16-bit weighted lottery. Only success draws duration.
        var battle = Setup();
        var random = new Sfc32Random(seed);
        var turn = battle.ResolveTurn(MoveId.WaterPulse, ref random, MoveId.Withdraw);

        Assert.Equal(damage, turn.Player.Damage!.Value.Damage);
        Assert.Equal((ushort)(51 - damage), turn.OpponentHp);
        Assert.Equal((byte)19, battle.PlayerPp[MoveId.WaterPulse]);
        Assert.Equal((byte)39, battle.OpponentPp[MoveId.Withdraw]);
        Assert.Equal(new[] { false, true }, turn.PlayerActionOrder003);
        var effect = Assert.Single(turn.Player.SecondaryEffects!);
        Assert.Equal(bucket, effect.Roll);
        Assert.Equal(duration > 0, effect.Applied);
        Assert.Equal(duration, battle.OpponentVolatile.ConfusionTurns);
        Assert.Equal(duration > 0 ? AfterEndWithDuration : new(3611766474, 1177229972, 2915963532, 24, 1), random.Capture());
    }

    [Theory]
    [InlineData(20, false, 0, SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(19, false, 0, SecondaryEffectFailure.AbilityBlocked)]
    [InlineData(0, true, 0, SecondaryEffectFailure.ItemBlocked)]
    [InlineData(0, false, 1, SecondaryEffectFailure.RecipientFainted)]
    public void SuccessfulRollDoesNotDrawDurationForBlockedOrFaintedTargets(
        ushort ability, bool cloak, ushort hp, SecondaryEffectFailure failure)
    {
        var battle = Setup(defenderAbility: ability);
        battle.SwitchOpponent(PartyPokemon.Create(2, Mon(SpeciesId.Zigzagoon, ability),
            [new((int)MoveId.Withdraw, 40, 40)], currentHp: hp == 0 ? null : hp,
            heldItem: cloak ? ItemId.CovertCloak : null));
        var random = new Sfc32Random(hp == 1 ? KnockoutSeed : HitSeed);

        var turn = battle.ResolveTurn(MoveId.WaterPulse, ref random, MoveId.Withdraw);

        var effect = Assert.Single(turn.Player.SecondaryEffects!);
        Assert.Equal(hp == 1 ? (byte)98 : (byte)80, effect.Roll);
        Assert.Equal(failure, effect.Failure);
        Assert.False(effect.Applied);
        Assert.Equal((byte)0, battle.OpponentVolatile.ConfusionTurns);
        Assert.Equal(hp == 1 ? AfterKnockoutChance : AfterEndWithoutDuration, random.Capture());
        // The source also consumes a survival draw whenever damage is lethal.
        var damageState = hp == 1 ? AfterLethalDamage : AfterDamage;
        Assert.Equal((damageState.A, damageState.B, damageState.C, damageState.Counter), turn.Player.Damage!.Value.RandomState);
        Assert.Equal(hp == 1 ? BattleStatus.Won : BattleStatus.AwaitingAction, turn.Status);
    }

    [Theory]
    [InlineData(0, 22u)]
    [InlineData(101, 33u)]
    [InlineData(178, 33u)]
    public void ActualDamageUsesTheSourcePowerBeforeStab(ushort ability, uint expected)
    {
        // Lv20 gives factor 10; SpAtk 31 and SpDef 27. P60 gives
        // base damage 15, P90 gives 22. STAB is then applied with floor.
        var damage = DamageCalculator.Calculate(new(Mon(SpeciesId.Mudkip, ability),
            Mon(SpeciesId.Zigzagoon), MoveId.WaterPulse, Randomize: false));
        Assert.Equal(expected, damage.Damage);
    }

    [Theory]
    [InlineData(MoveId.AuraSphere, 120)]
    [InlineData(MoveId.DarkPulse, 120)]
    [InlineData(MoveId.DragonPulse, 127)]
    [InlineData(MoveId.OriginPulse, 165)]
    [InlineData(MoveId.WaterGun, 40)]
    public void MegaLauncherUsesExistingPulseFlagsAndRoundsHalfDown(MoveId move, ushort power) =>
        Assert.Equal(power, SourcePowerRules067.Apply(MoveCatalog.Get(move), 178).Power);

    [Fact]
    public void UnreviewedSheerForceCompositionRejectsBeforeTurnCommit()
    {
        var battle = Setup(attackerAbility: 125);
        var random = new Sfc32Random(HitSeed);
        var before = random.Capture();
        var exception = Assert.Throws<NotSupportedException>(
            () => battle.ResolveTurn(MoveId.WaterPulse, ref random, MoveId.Withdraw));

        Assert.Contains("Sheer Force", exception.Message);
        Assert.Equal(before, random.Capture());
        Assert.Equal((byte)20, battle.PlayerPp[MoveId.WaterPulse]);
        Assert.Equal((ushort)51, battle.OpponentHp);
    }
}
