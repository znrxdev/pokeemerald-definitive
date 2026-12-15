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

    private static PokedexSpecies Entry(ushort id, int nat, int region, string name, string color,
        string[] types, int height, int weight) => new()
    {
        SpeciesId = id, Symbol = "SPECIES_" + name, NationalNumber = nat, RegionalNumber = region,
        IsCanonical = true, Name = name, Category = "TEST", Description = "An independent source vector.",
        HeightDecimeters = height, WeightHectograms = weight, Color = color, Types = types,
        PokemonScale = 256, TrainerScale = 256
    };

    private static PokedexSession Session(PokedexState dex, bool national = false) =>
        new(PokedexCatalog.Parse(Projection()), () => dex, () => national);
    private static void Press(PokedexSession session, PokedexCommand command)
    {
        Assert.True(session.Handle(session.Snapshot.Revision, command));
        for (int tick = 0; tick < 160 && (tick < 16 || session.Snapshot.InfoTransition is not null); tick++)
            session.Tick();
        Assert.Null(session.Snapshot.InfoTransition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpeningSeenEntryRetainsSpriteThroughSourceFadeAndWaitsForCry(bool results)
    {
        var history = new PokedexState();
        history.Grant();
        history.RegisterSeen((SpeciesId)110);
        bool cryPlaying = true;
        int cryPolls = 0;
        var dex = new PokedexSession(PokedexCatalog.Parse(Projection()), () => history, () => false,
            isCryPlaying: () => { cryPolls++; return cryPlaying; });
        Assert.True(dex.Open());
        if (results) Assert.Equal(1, dex.Search(new(FirstLetterFrom: 'B', FirstLetterTo: 'B')));
        var listPage = results ? PokedexPage.Results : PokedexPage.List;
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        Assert.Equal("SE_PIN", dex.Snapshot.Sound);

        var checkpoints = new Dictionary<int, (PokedexInfoTransitionPhase Phase, int X, int Y, int Bg, int Obj)>
        {
            [1] = (PokedexInfoTransitionPhase.Moving, 95, 79, 0, 0),
            [2] = (PokedexInfoTransitionPhase.Moving, 94, 78, 2, 0),
            [17] = (PokedexInfoTransitionPhase.Moving, 79, 63, 16, 16),
            [24] = (PokedexInfoTransitionPhase.Moving, 72, 56, 16, 16),
            [48] = (PokedexInfoTransitionPhase.Moving, 48, 56, 16, 16),
            [49] = (PokedexInfoTransitionPhase.Loading, 48, 56, 16, 16),
            [55] = (PokedexInfoTransitionPhase.Loading, 48, 56, 16, 16),
            [56] = (PokedexInfoTransitionPhase.FadingIn, 48, 56, 14, 16),
            [57] = (PokedexInfoTransitionPhase.FadingIn, 48, 56, 14, 14),
            [76] = (PokedexInfoTransitionPhase.FadingIn, 48, 56, 0, 0),
            [77] = (PokedexInfoTransitionPhase.WaitingForCry, 48, 56, 0, 0)
        };
        for (int tick = 1; tick <= 77; tick++)
        {
            var view = dex.Snapshot;
            var opening = Assert.IsType<PokedexInfoTransitionView>(view.InfoTransition);
            Assert.Equal(tick, opening.Tick);
            Assert.Equal(tick < 56 ? listPage : PokedexPage.Info, view.Page);
            Assert.Equal(tick < 77 ? 0 : 1, view.CrySequence);
            if (checkpoints.TryGetValue(tick, out var expected))
                Assert.Equal(expected, (opening.Phase, opening.CenterX, opening.CenterY, opening.BackgroundFade, opening.OtherSpriteFade));
            Assert.False(dex.Handle(view.Revision, PokedexCommand.Cancel));
            Assert.Equal(0, cryPolls);
            if (tick < 77) dex.Tick();
        }
        dex.Tick();
        Assert.Equal(1, cryPolls);
        Assert.Equal(PokedexInfoTransitionPhase.WaitingForCry, dex.Snapshot.InfoTransition!.Phase);
        cryPlaying = false;
        dex.Tick();
        Assert.Equal(PokedexInfoTransitionPhase.Finishing, dex.Snapshot.InfoTransition!.Phase);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Cancel));
        dex.Tick();
        Assert.Null(dex.Snapshot.InfoTransition);
        Assert.Equal("BETA", dex.Snapshot.Info!.Name);
        Assert.Null(dex.Snapshot.Info.Description);
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Cancel));
        for (int i = 0; i < 50; i++) dex.Tick();
        Assert.Null(dex.Snapshot.InfoTransition);
        Assert.Equal(listPage, dex.Snapshot.Page);
        Assert.Empty(history.Caught);
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void AdjacentInfoSkipsUnknownPreservesTabAndReturnsToSameList(bool results, int nextIndex)
    {
        var history = new PokedexState();
        history.Grant();
        history.RegisterSeen((SpeciesId)110);
        history.RegisterCaught((SpeciesId)120);
        var dex = Session(history);
        Assert.True(dex.Open());
        if (results) Assert.Equal(2, dex.Search(new()));
        Press(dex, PokedexCommand.Confirm);
        Press(dex, PokedexCommand.Right);
        Assert.Equal("BETA", dex.Snapshot.Info!.Name);
        Assert.Equal(1, dex.Snapshot.InfoTab);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Up));

        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Down));
        Assert.Equal("SE_DEX_SCROLL", dex.Snapshot.Sound);
        for (int i = 0; i < 21; i++) dex.Tick();
        Assert.Equal("BETA", dex.Snapshot.Info!.Name);
        Assert.Equal(16, dex.Snapshot.InfoTransition!.OtherSpriteFade);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Down));
        dex.Tick();
        Assert.Equal(PokedexInfoTransitionPhase.Loading, dex.Snapshot.InfoTransition!.Phase);
        Assert.Equal(nextIndex, dex.Snapshot.Selection);
        Assert.Equal(80, dex.Snapshot.WheelRotation);
        for (int i = 0; i < 8; i++) dex.Tick();
        Assert.Equal((PokedexInfoTransitionPhase.FadingIn, 14, 16),
            (dex.Snapshot.InfoTransition!.Phase, dex.Snapshot.InfoTransition.BackgroundFade,
                dex.Snapshot.InfoTransition.OtherSpriteFade));
        Assert.Equal("GAMMA", dex.Snapshot.Info!.Name);
        Assert.Equal(1, dex.Snapshot.CrySequence);
        for (int i = 0; i < 23; i++) dex.Tick();
        Assert.Null(dex.Snapshot.InfoTransition);
        Assert.Equal(2, dex.Snapshot.CrySequence);
        Assert.Equal(1, dex.Snapshot.InfoTab);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Down));

        Press(dex, PokedexCommand.Cancel);
        Assert.Equal(results ? PokedexPage.Results : PokedexPage.List, dex.Snapshot.Page);
        Assert.Equal(nextIndex, dex.Snapshot.Selection);
        Assert.Equal(80, dex.Snapshot.WheelRotation);
        Assert.Equal(2, dex.Snapshot.CrySequence);
        Press(dex, PokedexCommand.Confirm);
        Assert.Equal("GAMMA", dex.Snapshot.Info!.Name);
        Assert.Equal(1, dex.Snapshot.InfoTab);
        Assert.Equal(new[] { (SpeciesId)120 }, history.Caught);
    }

    [Fact]
    public void CrySubpageStartsPlaybackOnlyAfterItsSourceHandlerIsReady()
    {
        var history = new PokedexState();
        history.Grant();
        history.RegisterSeen((SpeciesId)110);
        var dex = Session(history);
        Assert.True(dex.Open());
        Press(dex, PokedexCommand.Confirm);
        Press(dex, PokedexCommand.Right);
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        Assert.Equal("SE_PIN", dex.Snapshot.Sound);
        for (int i = 0; i < 22; i++) dex.Tick();
        var view = dex.Snapshot.InfoTransition!;
        Assert.Equal((PokedexInfoTransitionPhase.Loading, PokedexPage.Cry, false),
            (view.Phase, view.Destination!.Value, view.DestinationBar));
        dex.Tick();
        Assert.True(dex.Snapshot.InfoTransition!.DestinationLoading);
        for (int i = 0; i < 12; i++) dex.Tick();
        Assert.Equal(PokedexPage.Cry, dex.Snapshot.Page);
        Assert.Equal(1, dex.Snapshot.CrySequence);
        Assert.Null(dex.Snapshot.CryArrowActive);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        dex.Tick();
        dex.Tick();
        Assert.False(dex.Snapshot.CryArrowActive);
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        Assert.Equal(2, dex.Snapshot.CrySequence);
        Assert.True(dex.Snapshot.CryArrowActive);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Cancel));
        for (int i = 0; i < 20; i++) dex.Tick();
        Assert.Null(dex.Snapshot.InfoTransition);
        Press(dex, PokedexCommand.Cancel);
        Assert.Equal(PokedexPage.Info, dex.Snapshot.Page);
        Assert.Equal(1, dex.Snapshot.InfoTab);
        Assert.Equal(2, dex.Snapshot.CrySequence);
    }

    [Fact]
    public void CryReplayStopsTheVoiceAfterFourTicksAndRestartsTwoTicksLater()
    {
        var history = new PokedexState();
        history.Grant();
        history.RegisterCaught((SpeciesId)110);
        var before = history.CaptureCheckpoint();
        bool playing = false;
        var dex = new PokedexSession(PokedexCatalog.Parse(Projection()), () => history, () => false,
            isCryPlaying: () => playing);
        Assert.True(dex.Open());
        Press(dex, PokedexCommand.Confirm);
        Press(dex, PokedexCommand.Right);
        Press(dex, PokedexCommand.Confirm);
        Assert.False(dex.Snapshot.CryArrowActive);

        void A() => Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        A();
        playing = true;
        for (int elapsed = 1; elapsed < 4; elapsed++)
        {
            dex.Tick();
            A();
            Assert.Equal((2, 0), (dex.Snapshot.CrySequence, dex.Snapshot.CryStopSequence));
        }
        dex.Tick();
        A();
        Assert.Equal((2, 1), (dex.Snapshot.CrySequence, dex.Snapshot.CryStopSequence));
        Assert.True(dex.Snapshot.CryArrowActive);
        playing = false;
        dex.Tick();
        Assert.Equal(2, dex.Snapshot.CrySequence);
        Assert.False(dex.Snapshot.CryArrowActive);
        A(); // The attempted A lights the arrow, but does not bypass the pending restart.
        Assert.True(dex.Snapshot.CryArrowActive);
        Assert.Equal((2, 1), (dex.Snapshot.CrySequence, dex.Snapshot.CryStopSequence));
        dex.Tick();
        Assert.Equal((3, 1), (dex.Snapshot.CrySequence, dex.Snapshot.CryStopSequence));
        Assert.True(dex.Snapshot.CryArrowActive);

        playing = true;
        dex.Tick();
        dex.Tick();
        A();
        Assert.Equal((3, 2), (dex.Snapshot.CrySequence, dex.Snapshot.CryStopSequence));
        playing = false;
        dex.Tick();
        Press(dex, PokedexCommand.Cancel);
        Assert.Equal(PokedexPage.Info, dex.Snapshot.Page);
        Assert.Equal((3, 2), (dex.Snapshot.CrySequence, dex.Snapshot.CryStopSequence));
        Press(dex, PokedexCommand.Confirm);
        Assert.False(dex.Snapshot.CryArrowActive);
        A();
        Assert.Equal((4, 2), (dex.Snapshot.CrySequence, dex.Snapshot.CryStopSequence));
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(history.CaptureCheckpoint()));
    }

    [Fact]
    public void AreaReturnUsesPageCueAndDefersItsFadeOneCallback()
    {
        var history = new PokedexState();
        history.Grant();
        history.RegisterCaught((SpeciesId)110);
        var dex = Session(history);
        Assert.True(dex.Open());
        Press(dex, PokedexCommand.Confirm);
        Press(dex, PokedexCommand.Confirm);
        Assert.Equal(PokedexPage.Area, dex.Snapshot.Page);
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Cancel));
        Assert.Equal("SE_DEX_PAGE", dex.Snapshot.Sound);
        dex.Tick();
        Assert.Equal(0, dex.Snapshot.InfoTransition!.BackgroundFade);
        dex.Tick();
        Assert.Equal(2, dex.Snapshot.InfoTransition!.BackgroundFade);
        for (int i = 0; i < 21; i++) dex.Tick();
        Assert.Equal(PokedexInfoTransitionPhase.Loading, dex.Snapshot.InfoTransition!.Phase);
        Assert.False(dex.Snapshot.InfoTransition.DestinationLoading);
        for (int i = 0; i < 3; i++) dex.Tick();
        Assert.True(dex.Snapshot.InfoTransition!.DestinationLoading);
        Assert.False(dex.Snapshot.InfoTransition.DestinationBar);
        for (int i = 0; i < 2; i++) dex.Tick();
        Assert.True(dex.Snapshot.InfoTransition!.DestinationBar);
        for (int i = 0; i < 27; i++) dex.Tick();
        Assert.Null(dex.Snapshot.InfoTransition);
        Assert.Equal(PokedexPage.Info, dex.Snapshot.Page);
        Assert.Equal(1, dex.Snapshot.CrySequence);
    }

    [Fact]
    public void SearchWaitsForSoundAndAcknowledgementAndPreservesFiltersOnNoMatches()
    {
        var history = new PokedexState();
        history.Grant();
        history.RegisterSeen((SpeciesId)110);
        bool playing = true;
        var dex = new PokedexSession(PokedexCatalog.Parse(Projection()), () => history, () => false,
            isEffectPlaying: () => playing);
        Assert.True(dex.Open());
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Select));
        Assert.Equal(("SE_SELECT", "SE_PC_LOGIN"), (dex.Snapshot.PrecedingSound, dex.Snapshot.Sound));
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Cancel));
        for (int i = 0; i < 48; i++) dex.Tick();
        Assert.Equal(PokedexPage.Search, dex.Snapshot.Page);
        Press(dex, PokedexCommand.Confirm);
        Press(dex, PokedexCommand.Confirm);
        Press(dex, PokedexCommand.Down);
        Press(dex, PokedexCommand.Down); // DEF does not include the only seen entry, BETA.
        Press(dex, PokedexCommand.Confirm);
        for (int i = 0; i < 4; i++) Press(dex, PokedexCommand.Down);

        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        Assert.Equal("SE_DEX_SEARCH", dex.Snapshot.Sound);
        Assert.Equal("Searching…\nPlease wait.", dex.Snapshot.Search!.Notice);
        for (int i = 0; i < 12; i++) dex.Tick();
        Assert.Equal(PokedexSearchProgress.Searching, dex.Snapshot.Search!.Progress);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        playing = false;
        dex.Tick();
        Assert.Equal("SE_FAILURE", dex.Snapshot.Sound);
        Assert.Equal("No matching POKéMON were found.", dex.Snapshot.Search!.Notice);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Cancel));
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        Assert.Equal("SE_BALL", dex.Snapshot.Sound);
        Assert.Equal("DEF", dex.Snapshot.Search!.Values[0]);
        Assert.Equal(6, dex.Snapshot.Search.Field);
        Assert.False(dex.Snapshot.SearchResults);

        for (int i = 0; i < 4; i++) Press(dex, PokedexCommand.Up);
        Press(dex, PokedexCommand.Confirm);
        Press(dex, PokedexCommand.Up);
        Press(dex, PokedexCommand.Up);
        Press(dex, PokedexCommand.Confirm);
        for (int i = 0; i < 4; i++) Press(dex, PokedexCommand.Down);
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand.Confirm));
        dex.Tick();
        dex.Tick();
        Assert.Equal("SE_SUCCESS", dex.Snapshot.Sound);
        Assert.Equal("Search completed.", dex.Snapshot.Search!.Notice);
        Assert.Equal(PokedexPage.Search, dex.Snapshot.Page);
        Press(dex, PokedexCommand.Confirm);
        Assert.Equal(PokedexPage.Results, dex.Snapshot.Page);
        Assert.Equal("BETA", Assert.Single(dex.Snapshot.Rows).Name);
        Press(dex, PokedexCommand.Cancel);
        Assert.Equal(PokedexPage.List, dex.Snapshot.Page);
        Assert.Equal(0, dex.Snapshot.Selection);
        Assert.Empty(history.Caught);
    }

    [Fact]
    public void EntryRequiresObtainedHistoryAndDoesNotInventUnknownLegacy()
    {
        var absent = new PokedexSession(PokedexCatalog.Parse(Projection()), () => null, () => false);
        Assert.False(absent.Open());
        var dex = new PokedexState();
        var session = Session(dex);
        Assert.False(session.Open());
        dex.Grant();
        Assert.True(session.Open());
        Assert.Empty(session.Snapshot.Rows);
        Assert.Equal(0, session.Snapshot.Seen);
        Assert.False(session.Handle(session.Snapshot.Revision, PokedexCommand.Confirm));
        Assert.Equal(PokedexPage.List, session.Snapshot.Page);
    }

    [Fact]
    public void RegionalNumbersRetainUnknownGapsAndTrimAfterLastSeen()
    {
        var dex = new PokedexState(); dex.Grant(); dex.RegisterSeen((SpeciesId)100);
        var before = JsonSerializer.Serialize(dex.CaptureCheckpoint());
        var session = Session(dex); Assert.True(session.Open());
        Assert.Equal(new[] { 2, 1 }, session.Snapshot.Rows.Select(x => x.NationalNumber));
        Assert.Equal(new[] { 1, 2 }, session.Snapshot.Rows.Select(x => x.DisplayNumber));
        Assert.Equal("----------", session.Snapshot.Rows[0].Name);
        Assert.False(session.Handle(session.Snapshot.Revision, PokedexCommand.Confirm));
        Assert.Null(session.Snapshot.Info);
        Press(session, PokedexCommand.Down); Press(session, PokedexCommand.Confirm);
        Assert.Equal("ALPHA", session.Snapshot.Info!.Name);
        Assert.Null(session.Snapshot.Info.Description);
        Assert.Null(session.Snapshot.Info.HeightDecimeters);
        Assert.Equal(before, JsonSerializer.Serialize(dex.CaptureCheckpoint()));
    }

    [Fact]
    public void SeenCanReadAreaAndCryButSizeRequiresCaughtAndConsumesNothing()
    {
        var dex = new PokedexState(); dex.Grant(); dex.RegisterSeen((SpeciesId)110);
        var session = Session(dex); Assert.True(session.Open());
        Press(session, PokedexCommand.Confirm); Press(session, PokedexCommand.Confirm);
        Assert.Equal(PokedexPage.Area, session.Snapshot.Page);
        Press(session, PokedexCommand.Right);
        Assert.Equal(PokedexPage.Area, session.Snapshot.Page);
        Assert.Equal("SE_FAILURE", session.Snapshot.Sound);
        Press(session, PokedexCommand.Cancel);
        Press(session, PokedexCommand.Right);
        Press(session, PokedexCommand.Confirm);
        Assert.Equal(PokedexPage.Cry, session.Snapshot.Page);
        long cries = session.Snapshot.CrySequence;
        Press(session, PokedexCommand.Confirm);
        Assert.Equal(cries + 1, session.Snapshot.CrySequence);
        Press(session, PokedexCommand.Right);
        Assert.Equal(PokedexPage.Cry, session.Snapshot.Page);
        Assert.Equal("SE_FAILURE", session.Snapshot.Sound);
        Assert.Empty(dex.Caught);
        dex.RegisterCaught((SpeciesId)110);
        // Reopen rebuilds the list from the same owner, without resetting history.
        Press(session, PokedexCommand.Cancel); Press(session, PokedexCommand.Cancel);
        Press(session, PokedexCommand.Cancel);
        Assert.True(session.Open()); Press(session, PokedexCommand.Confirm);
        Press(session, PokedexCommand.Right); Press(session, PokedexCommand.Right);
        Press(session, PokedexCommand.Confirm);
        Assert.Equal(PokedexPage.Size, session.Snapshot.Page);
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
        Assert.Throws<InvalidOperationException>(() => session.Configure(new(PokedexMode.National)));
        session.Configure(new(Order: PokedexOrder.Heaviest));
        Assert.Equal(new[] { "ALPHA", "GAMMA" }, session.Snapshot.Rows.Select(x => x.Name));
        session.Configure(new(Order: PokedexOrder.Lightest));
        Assert.Equal(new[] { "GAMMA", "ALPHA" }, session.Snapshot.Rows.Select(x => x.Name));
        session.Configure(new(Order: PokedexOrder.Alphabetical));
        Assert.Equal(new[] { "ALPHA", "BETA", "GAMMA" }, session.Snapshot.Rows.Select(x => x.Name));
        long revision = session.Snapshot.Revision;
        Assert.False(session.Handle(revision - 1, PokedexCommand.Down));
        Assert.Equal(revision, session.Snapshot.Revision);
    }

    [Fact]
    public void CatalogRejectsDuplicateNumbersMissingOrdersAndBadProvenance()
    {
        var good = Projection();
        Assert.Throws<InvalidDataException>(() => PokedexCatalog.Parse(good.Replace(new string('a', 64), "bad")));
        Assert.Throws<InvalidDataException>(() => PokedexCatalog.Parse(good.Replace("\"NationalNumber\":3", "\"NationalNumber\":2")));
        Assert.Throws<InvalidDataException>(() => PokedexCatalog.Parse(good.Replace("\"Height\":[2,3,1]", "\"Height\":[2,3,3]")));
    }

    [Fact]
    public void EffectiveCatalogAndAreaUseNativeNumbersAndLocations()
    {
        var catalog = PokedexCatalog.Original;
        Assert.Equal(1571, catalog.Species.Count);
        Assert.Equal(1025, catalog.National.Count);
        Assert.Equal(214, catalog.Regional.Count);
        Assert.Equal(new[] { 252, 255, 258, 263, 280, 386 },
            new[] { 1, 4, 7, 12, 30, 214 }.Select(n => catalog.Regional[n - 1].NationalNumber));
        Assert.Equal("Pecharunt", catalog.Entry(1025).Name);
        Assert.Equal((5, 50), (catalog.Entry(252).HeightDecimeters, catalog.Entry(252).WeightHectograms));
        Assert.Contains("protector of the forest", catalog.Entry(252).Description);
        Assert.Empty(PokedexHabitat.ForNationalNumber(252, _ => false).Cells);
        var ralts = PokedexHabitat.ForNationalNumber(280, _ => false);
        Assert.NotEmpty(ralts.Cells);
        Assert.Empty(ralts.Markers);
    }

    [Fact]
    public void CampaignMenuUsesTheExistingOwnerAndGatesLegacyRecords()
    {
        var state = ApplicationGameState.Empty(7282);
        bool acquired = false;
        var menu = new CampaignMenuSession(state, () => false, hasFlag: flag => acquired && flag == "FLAG_SYS_POKEDEX_GET");
        menu.OpenField();
        Assert.DoesNotContain("POKéDEX", menu.Snapshot.Entries);
        var random = state.RandomState;
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Cancel));
        acquired = true;
        menu.OpenField();
        Assert.Equal("POKéDEX", menu.Snapshot.Entries[0]);
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Confirm));
        Assert.Equal("Notice", menu.Page);
        Assert.Contains("unavailable", menu.Snapshot.Details[0]);
        Assert.Equal(random, state.RandomState);
        Assert.Empty(state.Party.Slots.OfType<PartyPokemon>());
    }
}
