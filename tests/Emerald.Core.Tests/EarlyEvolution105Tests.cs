using Emerald.Core;
using Xunit;

public sealed class EarlyEvolution105Tests
{
    [Theory]
    [InlineData(0u, 268)]
    [InlineData(4u, 268)]
    [InlineData(5u, 266)]
    [InlineData(9u, 266)]
    [InlineData(10u, 268)]
    [InlineData(65535u, 266)]
    public void SelectsWurmpleBranchFromUpperHalfOnly(uint upper, ushort target)
    {
        var member = Wurmple((upper << 16) | (upper % 10 < 5 ? 9u : 0u));
        Assert.Equal((SpeciesId)target, SourceEvolutionRules105.LevelTarget(member, 6));
        Assert.Equal((SpeciesId)target, SourceEvolutionRules105.PrepareByLevel(member, 6)!.Pokemon.Species);
    }

    [Fact]
    public void UsesMinimumLevelPlusGainAndPreventsEvolutionWithEverstone()
    {
        var member = Wurmple(0x00050000, 9);
        Assert.Null(SourceEvolutionRules105.LevelTarget(Wurmple(0x00050000, 6), 5));
        Assert.Null(SourceEvolutionRules105.LevelTarget(member, 9));
        Assert.Null(SourceEvolutionRules105.LevelTarget(member with { HeldItem = (ItemId)245 }, 8));
        Assert.Equal((SpeciesId)266, SourceEvolutionRules105.LevelTarget(member, 8));
        Assert.Equal(7, SourceEvolutionRules105.UnevolvedBonusLevel(SpeciesId.Wurmple));
    }

    [Fact]
    public void ChangesStatsAndSourceAbilityWhilePreservingIdentityAndResources()
    {
        var member = Wurmple(0x00050000) with
        {
            OriginalTrainerId = 0x12345678,
            Origin005 = new("BRENDAN", 0, 3, 16, 3, 1, 70, 0, 0, false, false),
            Nickname = "SUNRISE",
            Status = new(PrimaryStatusCondition.Poison),
            Pokerus = 0x21,
            HeldItem = ItemId.OranBerry
        };
        var evolved = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(member, 6));
        Assert.Equal((SpeciesId)266, evolved.Pokemon.Species);
        Assert.Equal(61, evolved.Pokemon.AbilityId);
        Assert.Equal(member.Pokemon, evolved.Pokemon with { Species = SpeciesId.Wurmple, AbilityId = 19 });
        Assert.Equal((byte)3, evolved.AbilitySlotMask107);
        Assert.Null(member.AbilitySlotMask107);
        Assert.Equal(member, evolved with { Pokemon = member.Pokemon, CurrentHp = member.CurrentHp, AbilitySlotMask107 = null });
        Assert.Equal(member.CurrentHp + evolved.MaxHp - member.MaxHp, evolved.CurrentHp);
        Assert.Equal(120, SpeciesCatalog.Get(evolved.Pokemon.Species).CatchRate);
        Assert.Equal(72, SpeciesCatalog.Get(evolved.Pokemon.Species).ExperienceYield);
    }

    [Fact]
    public void KeepsAFaintedMemberFaintedAndResolvesOnlyTheDefaultName()
    {
        var member = Wurmple(0x00040000) with { CurrentHp = 0, Nickname = "Wurmple" };
        var evolved = Assert.IsType<PartyPokemon>(SourceEvolutionRules105.PrepareByLevel(member, 6));
        Assert.True(evolved.IsFainted);
        Assert.Null(evolved.Nickname);
        Assert.Equal("Cascoon", SpeciesCatalog.Get(evolved.Pokemon.Species).Name);
        Assert.Null(SourceEvolutionRules105.PrepareByLevel(member with { Pokemon = member.Pokemon with { AbilityId = 0 } }, 6));
    }

    [Theory]
    [InlineData(266, 267)]
    [InlineData(268, 269)]
    public void ReadsLaterEdgesAndLevelZeroMovesFromDestination(ushort cocoon, ushort adult)
    {
        var member = Wurmple(0, 10);
        member = member with { Pokemon = member.Pokemon with { Species = (SpeciesId)cocoon, AbilityId = 61 } };
        Assert.Equal((SpeciesId)adult, SourceEvolutionRules105.LevelTarget(member, 9));
        Assert.Equal((ushort)106, Assert.Single(SourceEvolutionRules105.EvolutionMoves((SpeciesId)cocoon, 7)).MoveId);
        Assert.Equal((ushort)16, Assert.Single(SourceEvolutionRules105.EvolutionMoves((SpeciesId)adult, 10)).MoveId);
        // Shed Skin can be the resolution of more than one slot. The saved ID
        // alone cannot establish which subsequent ability the individual gets.
        Assert.Null(SourceEvolutionRules105.PrepareByLevel(member, 9));
    }

    private static PartyPokemon Wurmple(uint pid, byte level = 7)
    {
        var pokemon = new PersistentPokemon(SpeciesId.Wurmple, level, ExperienceTables.MediumFast(level),
            NatureId.Jolly, new(6, 2, 1, 5, 8, 13), new(2, 0, 0, 0, 1, 0), 19);
        return PartyPokemon.Create(pid, pokemon, [new(33, 21, 40), new(81, 18, 40)], currentHp: 5);
    }
}
