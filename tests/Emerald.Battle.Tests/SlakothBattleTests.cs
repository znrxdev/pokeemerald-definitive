using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class SlakothBattleTests
{
    [Fact]
    public void NativeSlakothHasItsOwnGrowthMovesEvAndEvolutionFamily()
    {
        var random = new Sfc32Random(42);
        var wild = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Slakoth, 5, ref random);
        Assert.Equal(SourceTruantRules.Truant, wild.Pokemon.AbilityId);
        Assert.Equal(GrowthRate.Slow, SpeciesCatalog.Get(SpeciesId.Slakoth).GrowthRate);
        Assert.Equal(255, SpeciesCatalog.Get(SpeciesId.Slakoth).CatchRate);
        Assert.Equal(156u, wild.Pokemon.Experience);
        Assert.Equal(new EffortValues(1, 0, 0, 0, 0, 0), SourceProgressionRules067.Yield(SpeciesId.Slakoth));
        Assert.Equal(new[] { MoveId.Scratch, MoveId.Yawn }, wild.Moves.Select(move => (MoveId)move.MoveId));
        Assert.Equal(new[] { MoveId.Scratch, MoveId.Yawn, MoveId.Encore },
            SourceProgressionRules067.InitialMoves(SpeciesId.Slakoth, 6));

        var atEighteen = wild with
        {
            Pokemon = wild.Pokemon with { Level = 18, Experience = ExperienceTables.For(GrowthRate.Slow, 18) }
        };
        Assert.Null(SourceEvolutionRules105.LevelTarget(atEighteen, 18));
        var vigoroth = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(atEighteen, 17));
        Assert.Equal(SpeciesId.Vigoroth, vigoroth.Pokemon.Species);
        Assert.Equal(SourceTruantRules.VitalSpirit, vigoroth.Pokemon.AbilityId);
        Assert.Equal(wild.Personality, vigoroth.Personality);

        var atThirtySix = vigoroth with
        {
            Pokemon = vigoroth.Pokemon with { Level = 36, Experience = ExperienceTables.For(GrowthRate.Slow, 36) }
        };
        var slaking = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(atThirtySix, 35));
        Assert.Equal(SpeciesId.Slaking, slaking.Pokemon.Species);
        Assert.Equal(SourceTruantRules.Truant, slaking.Pokemon.AbilityId);
        Assert.Contains(SourceEvolutionRules105.EvolutionMoves(SpeciesId.Slaking, 36),
            move => (MoveId)move.MoveId == MoveId.Swagger);
    }

    [Fact]
    public void TruantConsumesNoMovePpOnLoafingAndSwitchingRestartsTheCycle()
    {
        var slakoth = Mon(SpeciesId.Slakoth, SourceTruantRules.Truant);
        var rival = Mon(SpeciesId.Zigzagoon, 0);
        var battle = new BattleState(slakoth, rival, [MoveId.Amnesia], [MoveId.TailWhip], deferVictoryRewards: true);
        var random = new Sfc32Random(123);
        var first = battle.ResolveTurn(MoveId.Amnesia, ref random).Player;
        Assert.True(first.Executed);
        byte remaining = battle.PlayerPp[MoveId.Amnesia];
        var second = battle.ResolveTurn(MoveId.Amnesia, ref random).Player;
        Assert.True(second.LoafedAround);
        Assert.False(second.Executed);
        Assert.Equal(remaining, battle.PlayerPp[MoveId.Amnesia]);
        Assert.True(battle.ResolveTurn(MoveId.Amnesia, ref random).Player.Executed);

        battle.SwitchPlayer(PartyPokemon.Create(1234, slakoth,
            [new((int)MoveId.Amnesia, remaining, MoveCatalog.Get(MoveId.Amnesia).Pp)]));
        Assert.True(battle.ResolveTurn(MoveId.Amnesia, ref random).Player.Executed);
        Assert.True(battle.ResolveTurn(MoveId.Amnesia, ref random).Player.LoafedAround);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void YawnSleepsAfterTheNextTurnAndRespectsVitalSpirit(bool vitalSpirit)
    {
        var slakoth = Mon(SpeciesId.Slakoth, SourceTruantRules.Truant);
        var rival = vitalSpirit ? Mon(SpeciesId.Vigoroth, SourceTruantRules.VitalSpirit) : Mon(SpeciesId.Zigzagoon, 0);
        var battle = new BattleState(slakoth, rival, [MoveId.Yawn], [MoveId.TailWhip], deferVictoryRewards: true);
        var random = new Sfc32Random(123);
        var first = battle.ResolveTurn(MoveId.Yawn, ref random);
        Assert.Equal(!vitalSpirit, first.Player.YawnStarted);
        Assert.Equal(PrimaryStatusCondition.None, battle.OpponentPersistentStatus.Condition);
        Assert.Null(first.YawnSleepTargets);

        var second = battle.ResolveTurn(MoveId.Yawn, ref random);
        Assert.True(second.Player.LoafedAround);
        Assert.True(second.Opponent.Executed);
        if (vitalSpirit)
        {
            Assert.Null(second.YawnSleepTargets);
            Assert.Equal(PrimaryStatusCondition.None, battle.OpponentPersistentStatus.Condition);
        }
        else
        {
            Assert.Equal(1, Assert.Single(second.YawnSleepTargets!));
            Assert.Equal(PrimaryStatusCondition.Sleep, battle.OpponentPersistentStatus.Condition);
            Assert.InRange(battle.OpponentPersistentStatus.SleepTurns, (byte)2, (byte)4);
        }
    }

    [Fact]
    public void SwitchingRemovesDrowsinessBeforeTheSleepRoll()
    {
        var rival = Mon(SpeciesId.Zigzagoon, 0);
        var battle = new BattleState(Mon(SpeciesId.Slakoth, SourceTruantRules.Truant), rival,
            [MoveId.Yawn], [MoveId.TailWhip], deferVictoryRewards: true);
        var random = new Sfc32Random(123);
        Assert.True(battle.ResolveTurn(MoveId.Yawn, ref random).Player.YawnStarted);
        battle.SwitchOpponent(PartyPokemon.Create(11, rival, [new((int)MoveId.TailWhip, 30, 30)]));
        Assert.Null(battle.ResolveTurn(MoveId.Yawn, ref random).YawnSleepTargets);
        Assert.Equal(PrimaryStatusCondition.None, battle.OpponentPersistentStatus.Condition);
    }

    [Fact]
    public void LowLevelMagikarpTakesAnOrdinaryTrainerTurnUsingSplash()
    {
        var random = new Sfc32Random(8);
        var opponent = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Magikarp, 7, ref random);
        Assert.Equal(MoveId.Splash, (MoveId)Assert.Single(opponent.Moves).MoveId);
        var battle = new BattleState(Mon(SpeciesId.Zigzagoon, 0), opponent.Pokemon,
            [MoveId.TailWhip], [MoveId.Splash], deferVictoryRewards: true);
        ushort playerHp = battle.PlayerHp;
        ushort opponentHp = battle.OpponentHp;
        var turn = battle.ResolveTurn(MoveId.TailWhip, ref random);
        Assert.True(turn.Opponent.Executed);
        Assert.True(turn.Opponent.NoEffect);
        Assert.Equal(39, battle.OpponentPp[MoveId.Splash]);
        Assert.Equal(playerHp, battle.PlayerHp);
        Assert.Equal(opponentHp, battle.OpponentHp);
    }

    [Theory]
    [InlineData(MoveId.Swagger, Stat.Attack, 2)]
    [InlineData(MoveId.Flatter, Stat.SpecialAttack, 1)]
    public void ConfusionAndTheStatIncreaseResolveIndependently(MoveId move, Stat stat, byte increase)
    {
        Sfc32Random random = new(55);
        var slaking = Mon(SpeciesId.Slaking, SourceTruantRules.Truant);
        var ownTempo = Mon(SpeciesId.Zigzagoon, 20);
        var battle = new BattleState(slaking, ownTempo, [move], [MoveId.TailWhip], deferVictoryRewards: true);
        ActionResult hit = default;
        for (int turn = 0; turn < 12 && !hit.Hit; turn++) hit = battle.ResolveTurn(move, ref random).Player;
        Assert.True(hit.Hit);
        Assert.Equal(BattleStages.Default + increase, battle.OpponentStages[stat]);
        Assert.Equal(SecondaryEffectFailure.AbilityBlocked,
            Assert.Single(hit.SecondaryEffects!, effect => effect.Kind == SecondaryEffectKind.Confusion).Failure);
    }

    private static PersistentPokemon Mon(SpeciesId species, ushort ability) => new(
        species, 30, ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, 30),
        NatureId.Hardy, IndividualValues.Max, new(), ability);
}
