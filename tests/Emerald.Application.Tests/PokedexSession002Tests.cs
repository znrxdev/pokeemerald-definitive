using System.Text.Json;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokedexSession002Tests
{
    // Independent small adversarial catalogue. National order and species IDs
    // intentionally differ; never derive expected values from the implementation.
    private static string Projection() => JsonSerializer.Serialize(new
    {
        Schema = 1,
        SourceHashes = new Dictionary<string, string> { ["test-source"] = new('a', 64) },
        Species = new[]
        {
            Entry(100, 1, 2, "ALPHA", "BODY_COLOR_GREEN", ["TYPE_GRASS"], 7, 90),
            Entry(110, 2, 1, "BETA", "BODY_COLOR_BLUE", ["TYPE_WATER"], 4, 76),
            Entry(120, 3, 3, "GAMMA", "BODY_COLOR_RED", ["TYPE_FIRE", "TYPE_FLYING"], 6, 85)
        },
        Orders = new { Alphabetical = new[] { 1, 2, 3 }, Weight = new[] { 2, 3, 1 }, Height = new[] { 2, 3, 1 } }
    });

    private static PokedexSpecies002 Entry(ushort id, int nat, int region, string name, string color,
        string[] types, int height, int weight) => new()
    {
        SpeciesId = id, Symbol = "SPECIES_" + name, NationalNumber = nat, RegionalNumber = region,
        IsCanonical = true, Name = name, Category = "TEST", Description = "An independent source vector.",
        HeightDecimeters = height, WeightHectograms = weight, Color = color, Types = types,
        PokemonScale = 256, TrainerScale = 256
    };

    private static PokedexSession002 Session(PokedexState dex, bool national = false) =>
        new(PokedexCatalog002.Parse(Projection()), () => dex, () => national);
    private static void Press(PokedexSession002 session, PokedexCommand002 command)
    {
        Assert.True(session.Handle(session.Snapshot.Revision, command));
        for (int tick = 0; tick < 16; tick++) session.Tick();
    }

    [Fact]
    public void EntryRequiresObtainedHistoryAndDoesNotInventUnknownLegacy()
    {
        var absent = new PokedexSession002(PokedexCatalog002.Parse(Projection()), () => null, () => false);
        Assert.False(absent.Open());
        var dex = new PokedexState();
        var session = Session(dex);
        Assert.False(session.Open());
        dex.Grant();
        Assert.True(session.Open());
        Assert.Empty(session.Snapshot.Rows);
        Assert.Equal(0, session.Snapshot.Seen);
        Assert.False(session.Handle(session.Snapshot.Revision, PokedexCommand002.Confirm));
        Assert.Equal(PokedexPage002.List, session.Snapshot.Page);
    }

    [Fact]
    public void RegionalNumbersRetainUnknownGapsAndTrimAfterLastSeen()
    {
        var dex = new PokedexState(); dex.Grant(); dex.RegisterSeen((SpeciesId)100);
        var before = JsonSerializer.Serialize(dex.CaptureCheckpoint105());
        var session = Session(dex); Assert.True(session.Open());
        Assert.Equal(new[] { 2, 1 }, session.Snapshot.Rows.Select(x => x.NationalNumber));
        Assert.Equal(new[] { 1, 2 }, session.Snapshot.Rows.Select(x => x.DisplayNumber));
        Assert.Equal("----------", session.Snapshot.Rows[0].Name);
        Assert.False(session.Handle(session.Snapshot.Revision, PokedexCommand002.Confirm));
        Assert.Null(session.Snapshot.Info);
        Press(session, PokedexCommand002.Down); Press(session, PokedexCommand002.Confirm);
        Assert.Equal("ALPHA", session.Snapshot.Info!.Name);
        Assert.Null(session.Snapshot.Info.Description);
        Assert.Null(session.Snapshot.Info.HeightDecimeters);
        Assert.Equal(before, JsonSerializer.Serialize(dex.CaptureCheckpoint105()));
    }

    [Fact]
    public void SeenCanReadAreaAndCryButSizeRequiresCaughtAndConsumesNothing()
    {
        var dex = new PokedexState(); dex.Grant(); dex.RegisterSeen((SpeciesId)110);
        var session = Session(dex); Assert.True(session.Open());
        Press(session, PokedexCommand002.Confirm); Press(session, PokedexCommand002.Confirm);
        Assert.Equal(PokedexPage002.Area, session.Snapshot.Page);
        Press(session, PokedexCommand002.Right);
        Assert.Equal(PokedexPage002.Area, session.Snapshot.Page);
        Assert.Equal("SE_FAILURE", session.Snapshot.Sound);
        Press(session, PokedexCommand002.Cancel);
        Press(session, PokedexCommand002.Right);
        Press(session, PokedexCommand002.Confirm);
        Assert.Equal(PokedexPage002.Cry, session.Snapshot.Page);
        long cries = session.Snapshot.CrySequence;
        Press(session, PokedexCommand002.Confirm);
        Assert.Equal(cries + 1, session.Snapshot.CrySequence);
        Press(session, PokedexCommand002.Right);
        Assert.Equal(PokedexPage002.Cry, session.Snapshot.Page);
        Assert.Equal("SE_FAILURE", session.Snapshot.Sound);
        Assert.Empty(dex.Caught);
        dex.RegisterCaught((SpeciesId)110);
        // Reopen rebuilds the list from the same owner, without resetting history.
        Press(session, PokedexCommand002.Cancel); Press(session, PokedexCommand002.Cancel);
        Press(session, PokedexCommand002.Cancel);
        Assert.True(session.Open()); Press(session, PokedexCommand002.Confirm);
        Press(session, PokedexCommand002.Right); Press(session, PokedexCommand002.Right);
        Press(session, PokedexCommand002.Confirm);
        Assert.Equal(PokedexPage002.Size, session.Snapshot.Page);
        Assert.Equal(4, session.Snapshot.Info!.HeightDecimeters);
    }

    [Fact]
    public void SearchHidesUnseenAndTypeRequiresCaughtEvenWhenNameAndColorMatch()
    {
        var dex = new PokedexState(); dex.Grant();
        dex.RegisterSeen((SpeciesId)100); dex.RegisterSeen((SpeciesId)110); dex.RegisterCaught((SpeciesId)120);
        var session = Session(dex); Assert.True(session.Open());
        Assert.Equal(1, session.Search(new(Color: "BODY_COLOR_GREEN")));
        Assert.Equal(0, session.Search(new(Color: "BODY_COLOR_GREEN", Type1: "TYPE_GRASS")));
        Assert.Equal(1, session.Search(new(Type1: "TYPE_FLYING", Type2: "TYPE_FIRE")));
        Assert.Equal("GAMMA", session.Snapshot.Rows.Single().Name);
        Assert.Equal(1, session.Search(new(FirstLetterFrom: 'B', FirstLetterTo: 'F')));
        Assert.Equal("BETA", session.Snapshot.Rows.Single().Name);
    }

    [Fact]
    public void SourceWeightOrderUsesCaughtOnlyAndNationalUnlockIsNotInvented()
    {
        var dex = new PokedexState(); dex.Grant();
        dex.RegisterCaught((SpeciesId)100); dex.RegisterSeen((SpeciesId)110); dex.RegisterCaught((SpeciesId)120);
        var session = Session(dex); Assert.True(session.Open());
        Assert.Throws<InvalidOperationException>(() => session.Configure(new(PokedexMode002.National)));
        session.Configure(new(Order: PokedexOrder002.Heaviest));
        Assert.Equal(new[] { "ALPHA", "GAMMA" }, session.Snapshot.Rows.Select(x => x.Name));
        session.Configure(new(Order: PokedexOrder002.Lightest));
        Assert.Equal(new[] { "GAMMA", "ALPHA" }, session.Snapshot.Rows.Select(x => x.Name));
        session.Configure(new(Order: PokedexOrder002.Alphabetical));
        Assert.Equal(new[] { "ALPHA", "BETA", "GAMMA" }, session.Snapshot.Rows.Select(x => x.Name));
        long revision = session.Snapshot.Revision;
        Assert.False(session.Handle(revision - 1, PokedexCommand002.Down));
        Assert.Equal(revision, session.Snapshot.Revision);
    }

    [Fact]
    public void CatalogRejectsDuplicateNumbersMissingOrdersAndBadProvenance()
    {
        var good = Projection();
        Assert.Throws<InvalidDataException>(() => PokedexCatalog002.Parse(good.Replace(new string('a', 64), "bad")));
        Assert.Throws<InvalidDataException>(() => PokedexCatalog002.Parse(good.Replace("\"NationalNumber\":3", "\"NationalNumber\":2")));
        Assert.Throws<InvalidDataException>(() => PokedexCatalog002.Parse(good.Replace("\"Height\":[2,3,1]", "\"Height\":[2,3,3]")));
    }

    [Fact]
    public void EffectiveCatalogAndAreaUseNativeNumbersAndLocations()
    {
        var catalog = PokedexCatalog002.Original;
        Assert.Equal(1571, catalog.Species.Count);
        Assert.Equal(1025, catalog.National.Count);
        Assert.Equal(214, catalog.Regional.Count);
        Assert.Equal(new[] { 252, 255, 258, 263, 280, 386 },
            new[] { 1, 4, 7, 12, 30, 214 }.Select(n => catalog.Regional[n - 1].NationalNumber));
        Assert.Equal("Pecharunt", catalog.Entry(1025).Name);
        Assert.Equal((5, 50), (catalog.Entry(252).HeightDecimeters, catalog.Entry(252).WeightHectograms));
        Assert.Contains("protector of the forest", catalog.Entry(252).Description);
        Assert.Empty(PokedexHabitat002.ForNationalNumber(252, _ => false).Cells);
        var ralts = PokedexHabitat002.ForNationalNumber(280, _ => false);
        Assert.NotEmpty(ralts.Cells);
        Assert.Empty(ralts.Markers);
    }

    [Fact]
    public void CampaignMenuUsesTheExistingOwnerAndGatesLegacyRecords()
    {
        var state = ApplicationGameState.Empty(7282);
        bool acquired = false;
        var menu = new CampaignMenuSession001(state, () => false, hasFlag: flag => acquired && flag == "FLAG_SYS_POKEDEX_GET");
        menu.OpenField();
        Assert.DoesNotContain("POKéDEX", menu.Snapshot.Entries);
        var random = state.RandomState;
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Cancel));
        acquired = true;
        menu.OpenField();
        Assert.Equal("POKéDEX", menu.Snapshot.Entries[0]);
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Confirm));
        Assert.Equal("Notice", menu.Page);
        Assert.Contains("unavailable", menu.Snapshot.Details[0]);
        Assert.Equal(random, state.RandomState);
        Assert.Empty(state.Party.Slots.OfType<PartyPokemon>());
    }
}
