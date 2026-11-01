using Emerald.Core;

namespace Emerald.Core.Tests;

public sealed class SpeciesCatalogTests
{
    [Fact]
    public void MudkipMatchesExpansionSpeciesTable()
    {
        var mudkip = SpeciesCatalog.Get(SpeciesId.Mudkip);
        Assert.Equal("Mudkip", mudkip.Name);
        Assert.Equal(new BaseStats(50, 70, 50, 40, 50, 50), mudkip.BaseStats);
        Assert.Equal(PokemonType.Water, mudkip.PrimaryType);
        Assert.Equal(new[] { 67, 0, 6 }, mudkip.Abilities);
    }

    [Fact]
    public void UnknownSpeciesIsNotSilentlyInvented()
        => Assert.Throws<KeyNotFoundException>(() => SpeciesCatalog.Get((SpeciesId)1));

    [Fact]
    public void TreeckoMatchesExpansionSpeciesTable()
    {
        var treecko = SpeciesCatalog.Get(SpeciesId.Treecko);
        Assert.Equal(new BaseStats(40, 45, 35, 70, 65, 55), treecko.BaseStats);
        Assert.Equal(PokemonType.Grass, treecko.PrimaryType);
        Assert.Equal(new[] { 65, 0, 84 }, treecko.Abilities);
    }

    [Fact]
    public void ExpandedValidatedSpeciesMetadataPreservesSourceCoverage()
    {
        Assert.Equal(18, SpeciesCatalog.ValidatedSpeciesCount);
        Assert.Equal(164, SpeciesCatalog.ValidatedLearnsetEntryCount);
        Assert.True(SpeciesCatalog.TryGetMetadata((ushort)SpeciesId.Mudkip, out var mudkip));
        Assert.Equal("MUDKIP", mudkip.Identifier);
        Assert.Equal(new BaseStats(50, 70, 50, 40, 50, 50), mudkip.BaseStats);
        Assert.Contains(mudkip.Learnset, move => move.MoveIdentifier == "MUD_SLAP" && move.Level == 6);
        Assert.True(SpeciesCatalog.TryGetMetadata(309, out var electrike));
        Assert.Equal("ELECTRIKE", electrike.Identifier);
        Assert.Contains(electrike.Learnset, move => move.MoveIdentifier == "THUNDER_WAVE");
    }
}
