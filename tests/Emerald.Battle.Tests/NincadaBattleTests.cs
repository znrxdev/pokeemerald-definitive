using Emerald.Core;

namespace Emerald.Battle.Tests;

public sealed class NincadaBattleTests
{
    [Fact]
    public void LevelSixNincadaExecutesItsSourceMovesAgainstAnOrdinaryOpponent()
    {
        var random = new Sfc32Random(42);
        var nincada = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Nincada, 6, ref random);
        var facts = SpeciesCatalog.Get(SpeciesId.Nincada);
        Assert.Equal(new[] { PokemonType.Bug, PokemonType.Ground }, facts.Types);
        Assert.Equal(new BaseStats(31, 45, 90, 40, 30, 30), facts.BaseStats);
        Assert.Equal(GrowthRate.Erratic, facts.GrowthRate);
        Assert.Equal(53, facts.ExperienceYield);
        Assert.Equal(new EffortValues(0, 0, 1, 0, 0, 0), SourceProgressionRules067.Yield(SpeciesId.Nincada));
        Assert.Equal(SourceSpeciesAbilityRules110.CompoundEyes, nincada.Pokemon.AbilityId);

        var moves = nincada.Moves.Select(move => (MoveId)move.MoveId).ToArray();
        Assert.Equal(new[] { MoveId.SandAttack, MoveId.Scratch, MoveId.Harden }, moves);
        var rival = new PersistentPokemon(SpeciesId.Zigzagoon, 6, ExperienceTables.For(GrowthRate.MediumFast, 6),
            NatureId.Hardy, IndividualValues.Max, new(), 0);
        var battle = new BattleState(nincada.Pokemon, rival, moves, [MoveId.Harden], deferVictoryRewards: true);
        var sand = battle.ResolveTurn(MoveId.SandAttack, ref random).Player;
        Assert.True(sand.Hit);
        Assert.Equal(BattleStages.Default - 1, battle.OpponentAccuracyStages[AccuracyStat.Accuracy]);
        Assert.True(battle.ResolveTurn(MoveId.Scratch, ref random).Player.Damage?.Damage > 0);
        Assert.True(battle.ResolveTurn(MoveId.Harden, ref random).Player.Executed);
        Assert.Equal(BattleStages.Default + 1, battle.PlayerStages[Stat.Defense]);
    }

    [Fact]
    public void NincadasLevelTwentyEvolutionPreservesItsIdentityAndResolvesAbilitySlots()
    {
        var random = new Sfc32Random(42);
        var nincada = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Nincada, 19, ref random);
        Assert.Null(SourceEvolutionRules105.LevelTarget(nincada, 18));
        var leveled = nincada with
        {
            Pokemon = nincada.Pokemon with { Level = 20, Experience = ExperienceTables.For(GrowthRate.Erratic, 20) }
        };
        Assert.Null(SourceEvolutionRules105.LevelTarget(leveled, 20));
        var evolved = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(leveled, 19));
        Assert.Equal(SpeciesId.Ninjask, evolved.Pokemon.Species);
        Assert.Equal(3, evolved.Pokemon.AbilityId);
        Assert.Equal(leveled.Personality, evolved.Personality);
        Assert.Equal(leveled.Pokemon.Experience, evolved.Pokemon.Experience);
        Assert.Equal(new[] { 103, 210, 104 }, SourceEvolutionRules105.EvolutionMoves(SpeciesId.Ninjask, 20)
            .Select(move => (int)move.MoveId));
    }

    [Fact]
    public void CompoundEyesDoesNotBlockDrainingOrMultistrikeMoves()
    {
        var random = new Sfc32Random(19);
        var nincada = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Nincada, 10, ref random);
        var treecko = new PersistentPokemon(SpeciesId.Treecko, 7, ExperienceTables.For(GrowthRate.MediumSlow, 7),
            NatureId.Hardy, IndividualValues.Max, new(), 65);
        var battle = new BattleState(treecko, nincada.Pokemon, [MoveId.Absorb, MoveId.BulletSeed],
            [MoveId.Harden], deferVictoryRewards: true);
        battle.SwitchPlayer(PartyPokemon.Create(1, treecko, [new((int)MoveId.Absorb, 25, 25),
            new((int)MoveId.BulletSeed, 30, 30)], currentHp: 10));

        var absorb = battle.ResolveTurn(MoveId.Absorb, ref random).Player;
        Assert.Equal(1d, absorb.Damage!.Value.TypeMultiplier);
        Assert.True(absorb.DrainHealHp > 0);
        var seeds = battle.ResolveTurn(MoveId.BulletSeed, ref random).Player.FixedStrikes;
        Assert.InRange(Assert.IsType<FixedStrikes067>(seeds).Applied, 2, 5);
    }

    [Fact]
    public void CompoundEyesDoesNotBlockOrdinaryPowderEffectsOrWeightBasedDamage()
    {
        var random = new Sfc32Random(31);
        var nincada = SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Nincada, 6, ref random);
        var shroomish = new PersistentPokemon(SpeciesId.Shroomish, 6, ExperienceTables.For(GrowthRate.Fluctuating, 6),
            NatureId.Hardy, IndividualValues.Max, new(), 27);
        var battle = new BattleState(shroomish, nincada.Pokemon, [MoveId.Spore],
            [MoveId.Harden], deferVictoryRewards: true);
        Assert.True(battle.ResolveTurn(MoveId.Spore, ref random).Player.Hit);
        Assert.Equal(PrimaryStatusCondition.Sleep, battle.OpponentPersistentStatus.Condition);
        Assert.Equal(55u, SourceWeightPower067.EffectiveWeight(SpeciesId.Nincada, nincada.Pokemon.AbilityId));
        var combusken = new PersistentPokemon(SpeciesId.Combusken, 16, ExperienceTables.For(GrowthRate.MediumSlow, 16),
            NatureId.Hardy, IndividualValues.Max, new(), 66);
        var weightBattle = new BattleState(combusken, nincada.Pokemon, [MoveId.LowKick],
            [MoveId.Harden], deferVictoryRewards: true);
        Assert.True(weightBattle.ResolveTurn(MoveId.LowKick, ref random).Player.Damage?.Damage > 0);
    }
}
