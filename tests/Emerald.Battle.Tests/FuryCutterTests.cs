using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class FuryCutterTests
{
    [Fact]
    public void SuccessiveHitsCapAt160ThenResetAndSpendOnePpPerUse()
    {
        var user = Member(1, SpeciesId.Ninjask, 15, 3, MoveId.FuryCutter, MoveId.FocusEnergy);
        var foe = Member(2, SpeciesId.Magikarp, 58, 33, MoveId.FocusEnergy);
        var battle = Singles(user, foe);
        var random = new Sfc32Random(42);
        var expectedRandom = new Sfc32Random(42);
        int[] powers = [40, 80, 160, 160, 160, 160, 40];

        for (int turn = 0; turn < powers.Length; turn++)
        {
            var result = battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy);
            AssertDamage(user, foe, result.Player, powers[turn]);
            Assert.Equal(19 - turn, battle.PlayerPp[MoveId.FuryCutter]);
            Assert.Null(battle.RequiredMove(true));
            Assert.True(battle.CanSelectMove(MoveId.FocusEnergy, true));
            Assert.Equal(BattleStatus.AwaitingAction, result.Status);
            // Initial tie, then two order checks, critical, variance and the next tie.
            for (int draw = 0; draw < (turn == 0 ? 6 : 5); draw++) expectedRandom.Next32();
            Assert.Equal(expectedRandom.Capture(), random.Capture());
        }
    }

    [Fact]
    public void ATruantInterruptionClearsTheChainAndDoesNotSpendPp()
    {
        var user = Member(1, SpeciesId.Slakoth, 20, SourceTruantRules.Truant, MoveId.FuryCutter);
        var foe = Member(2, SpeciesId.Magikarp, 58, 33, MoveId.FocusEnergy);
        var battle = Singles(user, foe);
        var random = new Sfc32Random(42);
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);
        Assert.True(battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player.LoafedAround);
        Assert.Equal(19, battle.PlayerPp[MoveId.FuryCutter]);
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);
    }

    [Fact]
    public void TheStreakIsRetainedWhenOnlyTheTargetSwitches()
    {
        var user = Member(1, SpeciesId.Ninjask, 15, 3, MoveId.FuryCutter);
        var foe = Member(2, SpeciesId.Magikarp, 58, 33, MoveId.FocusEnergy);
        var battle = Singles(user, foe);
        var random = new Sfc32Random(42);
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);
        var replacement = Member(3, SpeciesId.Magikarp, 57, 33, MoveId.FocusEnergy);
        battle.SwitchOpponent(replacement);
        AssertDamage(user, replacement, battle.ResolvePlayerResponse002(MoveId.FuryCutter, ref random).Player, 80);
    }

    [Fact]
    public void ProtectAndAnAccuracyMissClearTheStreakWithoutBypassingPpCost()
    {
        var user = Member(1, SpeciesId.Ninjask, 15, 3, MoveId.FuryCutter);
        var foe = Member(2, SpeciesId.Magikarp, 58, 33, MoveId.FocusEnergy, MoveId.Protect);
        var battle = Singles(user, foe);
        var random = new Sfc32Random(42);

        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);
        Assert.True(battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.Protect).Player.BlockedByProtection);
        Assert.Equal(18, battle.PlayerPp[MoveId.FuryCutter]);
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);

        battle.PlayerAccuracyStages[AccuracyStat.Accuracy] = 0;
        battle.OpponentAccuracyStages[AccuracyStat.Evasion] = 12;
        var miss = battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player;
        Assert.False(miss.Hit);
        Assert.NotNull(miss.Accuracy);
        Assert.Null(miss.Damage);
        Assert.Equal(16, battle.PlayerPp[MoveId.FuryCutter]);

        battle.PlayerAccuracyStages[AccuracyStat.Accuracy] = 12;
        battle.OpponentAccuracyStages[AccuracyStat.Evasion] = 6;
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);
    }

    [Fact]
    public void RejectedCommandsPreserveTheStreakWhileSwitchingAndItemTurnsClearIt()
    {
        var user = Member(1, SpeciesId.Ninjask, 15, 3, MoveId.FuryCutter, MoveId.MudSport, MoveId.FocusEnergy);
        var foe = Member(2, SpeciesId.Magikarp, 58, 33, MoveId.FocusEnergy);
        var battle = Singles(user, foe);
        var random = new Sfc32Random(42);
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);

        var before = random.Capture();
        ushort foeHp = battle.OpponentHp;
        Assert.Throws<NotSupportedException>(() => battle.ResolveTurn(MoveId.MudSport, ref random, MoveId.FocusEnergy));
        Assert.Equal(before, random.Capture());
        Assert.Equal(foeHp, battle.OpponentHp);
        Assert.Equal(19, battle.PlayerPp[MoveId.FuryCutter]);
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 80);

        battle.ResolveOpponentResponse(MoveId.FocusEnergy, ref random);
        AssertDamage(user, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);
        var replacement = Member(3, SpeciesId.Ninjask, 15, 3, MoveId.FuryCutter);
        battle.SwitchPlayer(replacement);
        battle.PlayerAccuracyStages[AccuracyStat.Accuracy] = 12;
        AssertDamage(replacement, foe, battle.ResolveTurn(MoveId.FuryCutter, ref random, MoveId.FocusEnergy).Player, 40);
    }

    [Fact]
    public void DoublesTrackTheStreakOnEachAttacker()
    {
        const ushort compoundEyes = SourceSpeciesAbilityRules110.CompoundEyes;
        var user = Member(1, SpeciesId.Nincada, 15, compoundEyes, MoveId.FuryCutter, MoveId.FocusEnergy);
        var ally = Member(2, SpeciesId.Nincada, 15, compoundEyes, MoveId.FuryCutter);
        var firstFoe = Member(3, SpeciesId.Magikarp, 58, 33, MoveId.FocusEnergy);
        var secondFoe = Member(4, SpeciesId.Magikarp, 57, 33, MoveId.FocusEnergy);
        var battle = new BattleState([user, firstFoe, ally, secondFoe]);
        var random = new Sfc32Random(42);

        var first = battle.ResolveDoublesTurn(Choices(MoveId.FuryCutter), ref random);
        AssertDamage(user, firstFoe, first.Actions.Single(action => action.Actor == 0).Result, 40);
        AssertDamage(ally, secondFoe, first.Actions.Single(action => action.Actor == 2).Result, 40);

        var second = battle.ResolveDoublesTurn(Choices(MoveId.FocusEnergy), ref random);
        AssertDamage(ally, secondFoe, second.Actions.Single(action => action.Actor == 2).Result, 80);
        var third = battle.ResolveDoublesTurn(Choices(MoveId.FuryCutter), ref random);
        AssertDamage(user, firstFoe, third.Actions.Single(action => action.Actor == 0).Result, 40);
        AssertDamage(ally, secondFoe, third.Actions.Single(action => action.Actor == 2).Result, 160);

        static DoublesMoveChoice067[] Choices(MoveId left) =>
            [new(0, left, left == MoveId.FocusEnergy ? 0 : 1), new(1, MoveId.FocusEnergy, 1),
            new(2, MoveId.FuryCutter, 3), new(3, MoveId.FocusEnergy, 3)];
    }

    [Fact]
    public void TheSlicingFlagUsesTheExistingPowerModifierPhase()
    {
        var cutter = MoveCatalog.Get(MoveId.FuryCutter);
        Assert.Equal(60, SourcePowerRules067.Apply(cutter, 292).Power);
        Assert.Equal(120, SourcePowerRules067.Apply(cutter with { Power = 80 }, 292).Power);
        Assert.Equal(60, SourcePowerRules067.Apply(cutter, 101).Power);
        Assert.Equal(80, SourcePowerRules067.Apply(cutter with { Power = 80 }, 101).Power);
    }

    private static PartyPokemon Member(uint personality, SpeciesId species, byte level, ushort ability,
        params MoveId[] moves)
    {
        var facts = SpeciesCatalog.Get(species);
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(facts.GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, new(), ability);
        return PartyPokemon.Create(personality, pokemon, moves.Select(move =>
        {
            byte pp = MoveCatalog.Get(move).Pp;
            return new MoveState((int)move, pp, pp);
        }));
    }

    private static BattleState Singles(PartyPokemon user, PartyPokemon foe)
    {
        var battle = new BattleState(user.Pokemon, foe.Pokemon, user.Moves.Select(move => (MoveId)move.MoveId),
            foe.Moves.Select(move => (MoveId)move.MoveId), deferVictoryRewards: true);
        battle.PlayerAccuracyStages[AccuracyStat.Accuracy] = 12;
        return battle;
    }

    private static void AssertDamage(PartyPokemon user, PartyPokemon foe, ActionResult action, int power)
    {
        Assert.True(action.Hit);
        var actual = Assert.IsType<DamageResult>(action.Damage);
        Assert.Equal(1d, actual.TypeMultiplier);
        // Neutral, unmodified matchup. Use the reported roll and critical only.
        int damage = (2 * user.Pokemon.Level / 5 + 2) * power * user.Pokemon.CalculateStats().Attack
            / foe.Pokemon.CalculateStats().Defense / 50 + 2;
        if (actual.IsCritical) damage = damage * 3 / 2;
        damage = damage * actual.RollPercent / 100;
        if (user.Pokemon.GetSpeciesFacts().Types.Contains(PokemonType.Bug)) damage = damage * 3 / 2;
        Assert.Equal((uint)Math.Max(1, damage), actual.Damage);
    }
}
