using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class Binding002Tests
{
    private static PartyPokemon Mon(uint id, byte level, MoveId[] moves,
        ushort? hp = null, ushort ability = 0, ItemId? item = null,
        PrimaryStatusCondition status = PrimaryStatusCondition.None, SpeciesId species = SpeciesId.Zigzagoon)
    {
        var pokemon = new PersistentPokemon(species, level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level), NatureId.Hardy,
            new(29, 31, 31, 31, 31, 31), new(), ability);
        return PartyPokemon.Create(id, pokemon,
            moves.Select(m => new MoveState((int)m, MoveCatalog.Get(m).Pp, MoveCatalog.Get(m).Pp)),
            currentHp: hp, heldItem: item) with { Status = new(status, 0) };
    }

    private static BattleState Singles(PartyPokemon player, PartyPokemon foe)
    {
        var battle = new BattleState(player.Pokemon, foe.Pokemon,
            player.Moves.Select(m => (MoveId)m.MoveId), foe.Moves.Select(m => (MoveId)m.MoveId),
            deferVictoryRewards: true);
        battle.SwitchPlayer(player);
        battle.SwitchOpponent(foe);
        return battle;
    }

    // Independently computed SFC32 states from the fixed source phase sequence.
    // Opening consumes tie, two Quick Draw checks, accuracy, crit, variance,
    // binding duration and next tie. A duplicate retains the existing timer.
    [Theory]
    [InlineData(MoveId.Bind, 1u, 4, 60143332u, 636057833u, 3536975069u, 1077506989u, 3466690869u, 130613804u)]
    [InlineData(MoveId.Wrap, 7u, 5, 4204481496u, 3453577272u, 1719302048u, 3555084020u, 2364294905u, 4133269244u)]
    public void DurationAndDuplicateUseExactlyTheNativeDraws(MoveId move, uint seed, byte turns,
        uint a, uint b, uint c, uint duplicateA, uint duplicateB, uint duplicateC)
    {
        var player = Mon(1, 40, [move, MoveId.Withdraw]);
        var foe = Mon(2, 58, [MoveId.Withdraw]);
        Assert.Equal((ushort)128, foe.MaxHp);
        var battle = Singles(player, foe);
        var random = new Sfc32Random(seed);

        var first = battle.ResolveTurn(move, ref random, MoveId.Withdraw);
        var applied = Assert.Single(first.Player.SecondaryEffects!);
        Assert.Equal(SecondaryEffectKind.Binding, applied.Kind);
        Assert.True(applied.Applied);
        Assert.Equal(turns, applied.ResultingStage);
        Assert.Equal(new Sfc32State(a, b, c, 25, 1), random.Capture());
        Assert.Equal((byte)19, battle.PlayerPp[move]);
        var firstTick = Assert.Single(first.BindingResiduals!);
        Assert.Equal(1, firstTick.Actor);
        Assert.Equal(move, firstTick.Move);
        Assert.Equal(16, firstTick.HpBefore - firstTick.HpAfter);

        var duplicate = battle.ResolveTurn(move, ref random, MoveId.Withdraw);
        Assert.Equal(SecondaryEffectFailure.AlreadyAffected, Assert.Single(duplicate.Player.SecondaryEffects!).Failure);
        Assert.Equal((byte)18, battle.PlayerPp[move]);
        Assert.Equal(new Sfc32State(duplicateA, duplicateB, duplicateC, 31, 1), random.Capture());
        Assert.Equal(16, Assert.Single(duplicate.BindingResiduals!).HpBefore - duplicate.OpponentHp);

        for (int i = 2; i < turns; i++)
            Assert.Equal(16, Assert.Single(battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Withdraw)
                .BindingResiduals!).HpBefore - battle.OpponentHp);

        Assert.Throws<InvalidOperationException>(() => battle.ValidateVoluntarySwitch002(false));
        var expiration = Assert.Single(battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Withdraw).BindingResiduals!);
        Assert.True(expiration.Released);
        Assert.Equal(expiration.HpBefore, expiration.HpAfter);
        battle.ValidateVoluntarySwitch002(false);
    }

    [Theory]
    [InlineData(MoveId.Bind, 85)]
    [InlineData(MoveId.Wrap, 90)]
    public void ContactPressureAndTechnicianUseImportedEffectiveRows(MoveId move, byte accuracy)
    {
        var data = MoveCatalog.Get(move);
        Assert.Equal(accuracy, data.Accuracy);
        Assert.True(SourceContactRules067.MoveFlags(move).MakesContact);
        Assert.Equal(2, SourcePpRules067.Cost(move, 46));
        Assert.Equal(22, SourcePowerRules067.Apply(data, 101).Power); // 15 × 1.5, ties round down
    }

    [Fact]
    public void MissConsumesPpWithoutDrawingDuration()
    {
        var battle = Singles(Mon(1, 40, [MoveId.Wrap]), Mon(2, 58, [MoveId.Withdraw]));
        var random = new Sfc32Random(25);
        var miss = battle.ResolveTurn(MoveId.Wrap, ref random, MoveId.Withdraw);

        Assert.False(miss.Player.Hit);
        Assert.Equal((byte)7, miss.Player.Accuracy!.Value.Roll);
        Assert.Null(miss.BindingResiduals);
        Assert.Equal((byte)19, battle.PlayerPp[MoveId.Wrap]);
        Assert.Equal(new Sfc32State(2854648258, 3300063949, 2965174493, 22, 1), random.Capture());
        battle.ValidateVoluntarySwitch002(false);
    }

    [Theory]
    [InlineData(19, null)]       // Shield Dust
    [InlineData(0, ItemId.CovertCloak)]
    public void GuaranteedBindingIgnoresOrdinarySecondaryProtection(ushort ability, ItemId? item)
    {
        var battle = Singles(Mon(1, 40, [MoveId.Bind], ability: 125), // Sheer Force
            Mon(2, 58, [MoveId.Withdraw], ability: ability, item: item));
        var random = new Sfc32Random(1);
        var turn = battle.ResolveTurn(MoveId.Bind, ref random, MoveId.Withdraw);
        Assert.True(Assert.Single(turn.Player.SecondaryEffects!).Applied);
        Assert.Equal(4, Assert.Single(turn.Player.SecondaryEffects!).ResultingStage);
        Assert.Equal(16, Assert.Single(turn.BindingResiduals!).HpBefore - turn.OpponentHp);
    }

    [Fact]
    public void LethalDirectHitCannotLeaveAVolatileOrResidual()
    {
        var battle = Singles(Mon(1, 40, [MoveId.Bind]), Mon(2, 58, [MoveId.Withdraw], hp: 1));
        var random = new Sfc32Random(1);
        var turn = battle.ResolveTurn(MoveId.Bind, ref random, MoveId.Withdraw);
        Assert.Equal(BattleStatus.Won, turn.Status);
        Assert.Equal(SecondaryEffectFailure.RecipientFainted, Assert.Single(turn.Player.SecondaryEffects!).Failure);
        Assert.Null(turn.BindingResiduals);
    }

    [Fact]
    public void MagicGuardSuppressesDamageButTheTimerAndEscapeRestrictionRemain()
    {
        var battle = Singles(Mon(1, 58, [MoveId.Withdraw], ability: 98),
            Mon(2, 40, [MoveId.Bind, MoveId.Withdraw]));
        var random = new Sfc32Random(1);
        var first = battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Bind);
        Assert.True(Assert.Single(first.Opponent.SecondaryEffects!).Applied);
        Assert.Null(first.BindingResiduals);
        var beforeRun = random.Capture();
        var escape = EscapeMechanics.Attempt(battle, 0, true, ref random);
        Assert.False(escape.Success);
        Assert.False(escape.ConsumedTurn);
        Assert.Equal(0, escape.Attempts);
        Assert.Equal(beforeRun, random.Capture());

        for (int i = 1; i < 4; i++)
        {
            var next = battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Withdraw);
            Assert.Null(next.BindingResiduals);
            Assert.Equal(first.PlayerHp, next.PlayerHp);
        }
        Assert.Throws<InvalidOperationException>(() => battle.ValidateVoluntarySwitch002());
        var freed = Assert.Single(battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Withdraw).BindingResiduals!);
        Assert.True(freed.Released);
        battle.ValidateVoluntarySwitch002();
    }

    [Fact]
    public void BindingCanTriggerAThresholdBerryAfterPoisonInTheSameTurn()
    {
        var battle = Singles(Mon(1, 25, [MoveId.Wrap]),
            Mon(2, 58, [MoveId.Withdraw], hp: 93, item: ItemId.OranBerry, status: PrimaryStatusCondition.Poison));
        var random = new Sfc32Random(1);
        var turn = battle.ResolveTurn(MoveId.Wrap, ref random, MoveId.Withdraw);
        var tick = Assert.Single(turn.BindingResiduals!);
        ushort direct = checked((ushort)turn.Player.Damage!.Value.Damage);
        Assert.Equal(93 - direct - 16, tick.HpBefore);
        Assert.True(tick.HpBefore > 64);
        Assert.Equal(tick.HpBefore - 16, tick.HpAfter);
        var berry = Assert.IsType<HpItemEvent097>(tick.Item);
        Assert.Equal(new HpItemEvent097(1, ItemId.OranBerry, "BindingResidual", tick.HpAfter,
            (ushort)(tick.HpAfter + 10)), berry);
        Assert.Equal(berry.HpAfter, turn.OpponentHp);
        Assert.Null(battle.OpponentHeldItem);
        Assert.Single(battle.HpItemEvents097);
    }

    [Fact]
    public void RapidSpinReleasesTheActorAndPreventsAnotherResidualTick()
    {
        var battle = Singles(Mon(1, 40, [MoveId.Bind, MoveId.Withdraw]),
            Mon(2, 58, [MoveId.Withdraw, MoveId.RapidSpin]));
        var random = new Sfc32Random(1);
        Assert.NotNull(battle.ResolveTurn(MoveId.Bind, ref random, MoveId.Withdraw).BindingResiduals);
        var spin = battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.RapidSpin);
        Assert.Equal(MoveId.Bind, spin.Opponent.BindingRemoved);
        Assert.Null(spin.BindingResiduals);
        battle.ValidateVoluntarySwitch002(false);
    }

    [Fact]
    public void BinderFaintingToPoisonReleasesTargetBeforeBindingPhase()
    {
        var battle = Singles(Mon(1, 40, [MoveId.Wrap], hp: 1, status: PrimaryStatusCondition.Poison),
            Mon(2, 58, [MoveId.Withdraw]));
        var random = new Sfc32Random(1);
        var turn = battle.ResolveTurn(MoveId.Wrap, ref random, MoveId.Withdraw);

        Assert.True(Assert.Single(turn.Player.SecondaryEffects!).Applied);
        Assert.Equal(BattleStatus.Lost, turn.Status);
        Assert.Null(turn.BindingResiduals);
        Assert.Equal(128 - turn.Player.Damage!.Value.Damage, turn.OpponentHp);
        battle.SwitchPlayer(Mon(3, 40, [MoveId.Withdraw]), forced: true);
        battle.ValidateVoluntarySwitch002(false);
    }

    [Fact]
    public void DoublesRejectsOnlyBoundSwitchAndClearsItWhenBinderLeaves()
    {
        var battle = new BattleState(
            [Mon(1, 58, [MoveId.Bind]), Mon(2, 42, [MoveId.Withdraw]),
                Mon(3, 38, [MoveId.Withdraw]), Mon(4, 52, [MoveId.Withdraw])],
            playerReserves: [Mon(5, 45, [MoveId.Withdraw])],
            opponentReserves: [Mon(6, 45, [MoveId.Withdraw])]);
        var random = new Sfc32Random(0);
        var opening = battle.ResolveDoublesTurn(
            [new(0, MoveId.Bind, 3), new(1, MoveId.Withdraw, 1), new(2, MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)],
            ref random);
        Assert.Equal(3, Assert.Single(opening.BindingResiduals!).Actor);
        Assert.False(battle.CanSelectDoublesSwitch067(3, 6));
        Assert.True(battle.CanSelectDoublesSwitch067(1, 6));
        var before = random.Capture();
        Assert.Throws<ArgumentException>(() => battle.ResolveDoublesTurn(
            [new(0, MoveId.Bind, 1), new(1, MoveId.Withdraw, 1), new(2, MoveId.Withdraw, 2)], ref random, [new(3, 6)]));
        Assert.Equal(before, random.Capture());
        Assert.Equal(opening.Participants.Select(p => p.Member.CurrentHp), battle.ParticipantSnapshots().Select(p => p.Member.CurrentHp));

        var switched = battle.ResolveDoublesTurn(
            [new(1, MoveId.Withdraw, 1), new(2, MoveId.Withdraw, 2), new(3, MoveId.Withdraw, 3)], ref random, [new(0, 5)]);
        Assert.Equal(5u, Assert.Single(switched.Switches!).Incoming.Personality);
        Assert.Null(switched.BindingResiduals);
        Assert.True(battle.CanSelectDoublesSwitch067(3, 6));
    }

    [Fact]
    public void RunAwayCanEscapeBindingWithoutConsumingAnEscapeRoll()
    {
        var battle = Singles(Mon(1, 58, [MoveId.Withdraw], ability: 50),
            Mon(2, 40, [MoveId.Bind]));
        var random = new Sfc32Random(1);
        Assert.NotNull(battle.ResolveTurn(MoveId.Withdraw, ref random, MoveId.Bind).BindingResiduals);
        var before = random.Capture();
        var result = EscapeMechanics.Attempt(battle, 2, true, ref random);
        Assert.True(result.Success);
        Assert.Equal(2, result.Attempts);
        Assert.Equal(before, random.Capture());
    }

    [Fact]
    public void ProtectionPreventsBothDamageAndBinding()
    {
        var battle = Singles(Mon(1, 40, [MoveId.Wrap]), Mon(2, 58, [MoveId.Protect]));
        var random = new Sfc32Random(1);
        var turn = battle.ResolveTurn(MoveId.Wrap, ref random, MoveId.Protect);
        Assert.True(turn.Player.BlockedByProtection);
        Assert.Null(turn.Player.SecondaryEffects);
        Assert.Null(turn.BindingResiduals);
        Assert.Equal((ushort)128, turn.OpponentHp);
    }
}
