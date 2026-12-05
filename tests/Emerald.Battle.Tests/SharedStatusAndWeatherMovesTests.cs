using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class SharedStatusAndWeatherMovesTests
{
    [Theory]
    [InlineData(MoveId.Hypnosis)]
    [InlineData(MoveId.Sing)]
    [InlineData(MoveId.GrassWhistle)]
    [InlineData(MoveId.LovelyKiss)]
    [InlineData(MoveId.Spore)]
    public void PrimarySleepUsesOneDurationDrawAfterAnUnmissableStatusMove(MoveId move)
    {
        var battle = Singles(Member(1, SpeciesId.Ralts, move, ability: 99), Member(2, SpeciesId.Mudkip));
        var expected = new Sfc32Random(41);
        byte turns = (byte)(2 + ((3u * expected.Next16()) >> 16));
        var result = battle.UseMove(move, new Sfc32Random(41));

        Assert.Equal(expected.State, result.RandomState);
        Assert.Equal(PrimaryStatusCondition.Sleep, battle.OpponentStatus.Condition);
        Assert.Equal(turns, battle.OpponentStatus.SleepTurns);
        Assert.Equal(MoveCatalog.Get(move).Pp - 1, battle.PlayerPp[move]);
    }

    [Theory]
    [InlineData(MoveId.Spore, SpeciesId.Treecko, 0, null, StatusApplicationFailure.TypeImmune)]
    [InlineData(MoveId.StunSpore, SpeciesId.Mudkip, 142, null, StatusApplicationFailure.AbilityImmune)]
    [InlineData(MoveId.StunSpore, SpeciesId.Mudkip, 0, ItemId.SafetyGoggles, StatusApplicationFailure.ItemImmune)]
    public void PowderTestsItsTargetBeforeAnyAccuracyOrEffectDraw(MoveId move, SpeciesId target,
        ushort ability, ItemId? item, StatusApplicationFailure failure)
    {
        var battle = Singles(Member(1, SpeciesId.Treecko, move), Member(2, target, ability: ability, item: item));
        var random = new Sfc32Random(41);
        var result = battle.UseMove(move, random);
        Assert.Equal(random.State, result.RandomState);
        Assert.Equal(failure, battle.LastStatusEffect?.Failure);
        Assert.Equal(PrimaryStatusCondition.None, battle.OpponentStatus.Condition);
        Assert.Equal(MoveCatalog.Get(move).Pp - 1, battle.PlayerPp[move]);
    }

    [Theory]
    [InlineData(MoveId.Sing)]
    [InlineData(MoveId.GrassWhistle)]
    public void SoundproofBlocksSoundBasedSleepBeforeAccuracy(MoveId move)
    {
        var user = Member(1, SpeciesId.Ralts, move, ability: 99, level: 40);
        var foe = Member(2, SpeciesId.Mudkip, ability: 43);
        var battle = Singles(user, foe);
        var random = new Sfc32Random(41);
        var result = battle.ResolveTurn(move, ref random, MoveId.Harden).Player;

        Assert.Null(result.Accuracy);
        Assert.Equal(43, Assert.Single(result.TargetAbilities!).Ability);
        Assert.Equal(PrimaryStatusCondition.None, battle.OpponentStatus.Condition);
    }

    [Theory]
    [InlineData(MoveId.Glare, SpeciesId.Marshtomp, PrimaryStatusCondition.Paralysis)]
    [InlineData(MoveId.Glare, SpeciesId.Duskull, PrimaryStatusCondition.Paralysis)]
    [InlineData(MoveId.WillOWisp, SpeciesId.Mudkip, PrimaryStatusCondition.Burn)]
    public void OrdinaryStatusUsesItsOwnImmunityRules(MoveId move, SpeciesId target, PrimaryStatusCondition condition)
    {
        var battle = Singles(Member(1, SpeciesId.Ralts, move, ability: 99), Member(2, target));
        battle.UseMove(move, new Sfc32Random(41));
        Assert.True(battle.LastStatusEffect?.Applied);
        Assert.Equal(condition, battle.OpponentStatus.Condition);
    }

    [Fact]
    public void PoisonGasSpendsOneActionAndUsesProtectionAndStatusSeparatelyPerFoe()
    {
        var battle = new BattleState([
            Member(1, SpeciesId.Gulpin, MoveId.PoisonGas, ability: 99),
            Member(2, SpeciesId.Mudkip, MoveId.Protect, ability: 46),
            Member(3, SpeciesId.Treecko), Member(4, SpeciesId.Zigzagoon, ability: 46),
        ]);
        var random = new Sfc32Random(41);
        Assert.Equal(new[] { 1 }, battle.LegalDoublesTargets(0, MoveId.PoisonGas));
        var turn = battle.ResolveDoublesTurn([
            new(0, MoveId.PoisonGas, 1), new(1, MoveId.Protect, 1),
            new(2, MoveId.Harden, 2), new(3, MoveId.Harden, 3),
        ], ref random);
        var reports = turn.Actions.Single(action => action.Actor == 0).Result.PrimaryStatusTargets!;

        Assert.Collection(reports,
            blocked =>
            {
                Assert.Equal(1, blocked.Target);
                Assert.True(blocked.Protected);
                Assert.Null(blocked.Accuracy);
            },
            poisoned =>
            {
                Assert.Equal(3, poisoned.Target);
                Assert.True(poisoned.Effect?.Applied);
                Assert.True(poisoned.Accuracy?.Hit);
            });
        Assert.Equal(37, Assert.Single(turn.Participants[0].Member.Moves).CurrentPp);
        Assert.Equal(PrimaryStatusCondition.None, turn.Participants[2].Member.Status.Condition);
        Assert.Equal(PrimaryStatusCondition.Poison, turn.Participants[3].Member.Status.Condition);
    }

    [Fact]
    public void CottonSporeSkipsGrassAndAppliesOneSpeedDropVectorToTheOtherFoe()
    {
        var battle = new BattleState([
            Member(1, SpeciesId.Treecko, MoveId.CottonSpore, ability: 99), Member(2, SpeciesId.Treecko),
            Member(3, SpeciesId.Mudkip), Member(4, SpeciesId.Zigzagoon),
        ]);
        var random = new Sfc32Random(41);
        var turn = battle.ResolveDoublesTurn([
            new(0, MoveId.CottonSpore, 1), new(1, MoveId.Harden, 1),
            new(2, MoveId.Harden, 2), new(3, MoveId.Harden, 3),
        ], ref random);
        var changes = turn.Actions.Single(action => action.Actor == 0).Result.PrimaryStatTargets!;

        Assert.Equal(StatusApplicationFailure.TypeImmune, changes[0].PowderFailure);
        Assert.Null(changes[0].Accuracy);
        Assert.Equal(new byte[] { 6, 6, 6, 4 }, turn.Participants.Select(mon => mon.Stages[Stat.Speed]));
    }

    [Fact]
    public void BulldozeHitsTheAllyAndAppliesSpeedChangesThroughTheSameItemPhase()
    {
        var battle = new BattleState([
            Member(1, SpeciesId.Mudkip, MoveId.Bulldoze, ability: 99, level: 33), Member(2, SpeciesId.Zigzagoon),
            Member(3, SpeciesId.Mudkip, item: ItemId.WhiteHerb), Member(4, SpeciesId.Wingull),
        ]);
        var random = new Sfc32Random(41);
        var turn = battle.ResolveDoublesTurn([
            new(0, MoveId.Bulldoze, 1), new(1, MoveId.Harden, 1),
            new(2, MoveId.Harden, 2), new(3, MoveId.Harden, 3),
        ], ref random);
        var action = turn.Actions.Single(choice => choice.Actor == 0).Result;

        Assert.True(action.SpreadTargets!.Single(hit => hit.Target == 2).Damage?.Damage > 0);
        Assert.Null(action.SpreadTargets!.Single(hit => hit.Target == 3).Damage);
        Assert.Equal(2, Assert.Single(action.StatItems!).Actor);
        Assert.Null(turn.Participants[2].Member.HeldItem);
        Assert.Equal(new byte[] { 6, 5, 6, 6 }, turn.Participants.Select(mon => mon.Stages[Stat.Speed]));
    }

    [Theory]
    [InlineData(MoveId.Thunder, 70)]
    [InlineData(MoveId.Hurricane, 70)]
    [InlineData(MoveId.WildboltStorm, 80)]
    [InlineData(MoveId.BleakwindStorm, 80)]
    [InlineData(MoveId.SandsearStorm, 80)]
    public void RainBypassesAccuracyAndAirLockRestoresTheOrdinaryRoll(MoveId move, int ordinaryAccuracy)
    {
        var battle = Singles(Member(1, SpeciesId.Mudkip, move, ability: 2), Member(2, SpeciesId.Zigzagoon));
        battle.PlayerAccuracyStages[AccuracyStat.Accuracy] = 0;
        var random = new Sfc32Random(41);
        var wet = battle.ResolveTurn(move, ref random, MoveId.Harden).Player;
        Assert.True(wet.Accuracy?.Hit);
        Assert.Equal((byte)100, wet.Accuracy!.Value.EffectiveAccuracy);
        Assert.Equal((byte)0, wet.Accuracy!.Value.Roll);
        Assert.Equal(4, battle.RainTurns);

        battle.SwitchOpponent(Member(3, SpeciesId.Zigzagoon, ability: 76));
        var suppressed = battle.ResolveTurn(move, ref random, MoveId.Harden).Player;
        Assert.Equal((byte)(ordinaryAccuracy / 3), suppressed.Accuracy!.Value.EffectiveAccuracy);
        Assert.Equal(3, battle.RainTurns);
    }

    [Fact]
    public void HazeResetsEveryActiveBattlerThroughProtectionAndKeepsFocusEnergy()
    {
        static PartyPokemon WithHarden(PartyPokemon member) => member with
        {
            Moves = [.. member.Moves, new((int)MoveId.Harden, 30, 30)]
        };
        var battle = new BattleState([
            WithHarden(Member(1, SpeciesId.Ralts, MoveId.Haze, level: 10)),
            WithHarden(Member(2, SpeciesId.Mudkip, MoveId.Protect, ability: 46)),
            Member(3, SpeciesId.Zigzagoon, MoveId.FocusEnergy),
            Member(4, SpeciesId.Treecko, ability: 46),
        ]);
        var random = new Sfc32Random(41);
        battle.ResolveDoublesTurn([
            new(0, MoveId.Harden, 0), new(1, MoveId.Harden, 1),
            new(2, MoveId.FocusEnergy, 2), new(3, MoveId.Harden, 3),
        ], ref random);

        Assert.Equal(new[] { 0 }, battle.LegalDoublesTargets(0, MoveId.Haze));
        var turn = battle.ResolveDoublesTurn([
            new(0, MoveId.Haze, 0), new(1, MoveId.Protect, 1),
            new(2, MoveId.FocusEnergy, 2), new(3, MoveId.Harden, 3),
        ], ref random);
        var haze = turn.Actions.Single(action => action.Actor == 0).Result;
        Assert.Equal(new[] { 0, 1, 2, 3 }, haze.ResetStageTargets);
        Assert.Null(haze.Accuracy);
        Assert.All(turn.Participants, mon => Assert.All(mon.Stages.Values, stage => Assert.Equal((byte)6, stage)));
        Assert.Equal(27, turn.Participants[0].Member.Moves.Single(move => move.MoveId == (int)MoveId.Haze).CurrentPp);

        var singles = Singles(Member(5, SpeciesId.Treecko, MoveId.Haze), Member(6, SpeciesId.Mudkip));
        singles.PlayerVolatile.TryApplyFocusEnergy();
        singles.OpponentAccuracyStages[AccuracyStat.Evasion] = 8;
        singles.OpponentStatus.Restore(new(PrimaryStatusCondition.Burn));
        var before = new Sfc32Random(2);
        Assert.Equal(before.State, singles.UseMove(MoveId.Haze, before).RandomState);
        Assert.True(singles.PlayerVolatile.FocusEnergy);
        Assert.Equal(PrimaryStatusCondition.Burn, singles.OpponentStatus.Condition);
        Assert.Equal((byte)6, singles.OpponentAccuracyStages[AccuracyStat.Evasion]);
    }

    [Fact]
    public void ClearSmogResetsStagesOnAnEnduredHitEvenWhenNoHpWasLost()
    {
        var foe = Member(2, SpeciesId.Mudkip, MoveId.Endure) with { CurrentHp = 1 };
        var battle = Singles(Member(1, SpeciesId.Gulpin, MoveId.ClearSmog), foe);
        battle.OpponentStages[Stat.Attack] = 9;
        battle.OpponentAccuracyStages[AccuracyStat.Evasion] = 8;
        battle.PlayerStages[Stat.Attack] = 7;
        var random = new Sfc32Random(41);
        var turn = battle.ResolveTurn(MoveId.ClearSmog, ref random, MoveId.Endure);

        Assert.Equal(1, turn.OpponentHp);
        Assert.Equal(new[] { 1 }, turn.Player.ResetStageTargets);
        Assert.Equal((byte)6, battle.OpponentStages[Stat.Attack]);
        Assert.Equal((byte)6, battle.OpponentAccuracyStages[AccuracyStat.Evasion]);
        Assert.Equal((byte)7, battle.PlayerStages[Stat.Attack]);
    }

    [Theory]
    [InlineData(SpeciesId.Magnemite, MoveId.Harden, 8)]
    [InlineData(SpeciesId.Mudkip, MoveId.Protect, 8)]
    [InlineData(SpeciesId.Mudkip, MoveId.FocusEnergy, 6)]
    public void ClearSmogReportsNoResetForImmuneProtectedOrUnmodifiedTargets(SpeciesId species, MoveId move, byte stage)
    {
        var battle = Singles(Member(1, SpeciesId.Gulpin, MoveId.ClearSmog), Member(2, species, move));
        battle.OpponentAccuracyStages[AccuracyStat.Evasion] = stage;
        var random = new Sfc32Random(41);
        var turn = battle.ResolveTurn(MoveId.ClearSmog, ref random, move);
        Assert.Null(turn.Player.ResetStageTargets);
        Assert.Equal(stage, battle.OpponentAccuracyStages[AccuracyStat.Evasion]);
    }

    [Fact]
    public void TrainerAiAvoidsPowderImmunityAndSoundproof()
    {
        var player = Member(1, SpeciesId.Treecko, ability: 43);
        var trainer = Member(2, SpeciesId.Ralts, MoveId.Sing) with
        {
            Moves = [new((int)MoveId.Sing, 15, 15), new((int)MoveId.Spore, 15, 15), new((int)MoveId.Hypnosis, 20, 20)]
        };
        var battle = Singles(player, trainer);
        var policy = new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove);
        var decision = policy.Decide(battle);

        Assert.Equal(MoveId.Hypnosis, decision.Move);
        Assert.True(decision.CandidateScores[MoveId.Sing] < decision.CandidateScores[MoveId.Hypnosis]);
        Assert.True(decision.CandidateScores[MoveId.Spore] < decision.CandidateScores[MoveId.Hypnosis]);
    }

    [Fact]
    public void VCreateLowersTheUsersThreeStatsAndRestoresThemWithWhiteHerb()
    {
        var user = Member(1, SpeciesId.Torchic, MoveId.VCreate, ability: 99, item: ItemId.WhiteHerb);
        var battle = Singles(user, Member(2, SpeciesId.Mudkip, MoveId.FocusEnergy));
        var random = new Sfc32Random(41);
        var action = battle.ResolveTurn(MoveId.VCreate, ref random, MoveId.FocusEnergy).Player;

        Assert.True(action.Damage?.Damage > 0);
        var deltas = Assert.Single(action.SecondaryEffects!).Changes!;
        Assert.Equal(new Stat?[] { Stat.Defense, Stat.SpecialDefense, Stat.Speed }, deltas.Select(change => change.Stat));
        Assert.All(deltas, change => Assert.Equal((byte)5, change.After));
        Assert.Equal(0, Assert.Single(action.StatItems!).Actor);
        Assert.Null(battle.PlayerHeldItem);
        Assert.All(battle.PlayerStages.Values, stage => Assert.Equal((byte)6, stage));
        Assert.All(battle.OpponentStages.Values, stage => Assert.Equal((byte)6, stage));
    }

    [Fact]
    public void PoisonFangUsesTheSharedToxicEffectAndContactPower()
    {
        var user = Member(1, SpeciesId.Zubat, MoveId.PoisonFang, ability: 173);
        var battle = Singles(user, Member(2, SpeciesId.Mudkip));
        var random = new Sfc32Random(41);
        Assert.Equal(75, SourcePowerRules067.Apply(MoveCatalog.Get(MoveId.PoisonFang), 173).Power);

        var action = battle.ResolveTurn(MoveId.PoisonFang, ref random, MoveId.Harden).Player;
        var effect = Assert.Single(action.SecondaryEffects!);
        var roll = new Sfc32Random(0);
        roll.Restore(action.Damage!.Value.RandomState);
        var sample = (byte)((100u * roll.Next16()) >> 16);
        Assert.Equal(SecondaryEffectKind.Toxic, effect.Kind);
        Assert.Equal(sample, effect.Roll);
        Assert.Equal(sample >= 50, effect.Applied);
        Assert.Equal(sample >= 50 ? PrimaryStatusCondition.ToxicPoison : PrimaryStatusCondition.None,
            battle.OpponentStatus.Condition);
    }

    private static BattleState Singles(PartyPokemon user, PartyPokemon target)
    {
        var battle = new BattleState(user.Pokemon, target.Pokemon, user.Moves.Select(slot => (MoveId)slot.MoveId),
            target.Moves.Select(slot => (MoveId)slot.MoveId), deferVictoryRewards: true);
        battle.SwitchPlayer(user);
        battle.SwitchOpponent(target);
        return battle;
    }

    private static PartyPokemon Member(uint identity, SpeciesId species, MoveId move = MoveId.Harden,
        ushort ability = 0, byte level = 30, ItemId? item = null)
    {
        byte pp = MoveCatalog.Get(move).Pp;
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate,
            level), NatureId.Hardy, IndividualValues.Max, new(), ability);
        return PartyPokemon.Create(identity, pokemon, [new((int)move, pp, pp)], heldItem: item);
    }
}
