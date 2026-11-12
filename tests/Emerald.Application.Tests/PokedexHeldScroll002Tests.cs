using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokedexHeldScroll002Tests
{
    private static PokedexSession002 Open()
    {
        var history = new PokedexState();
        history.Grant();
        history.RegisterSeen(SpeciesId.Wingull);
        var dex = new PokedexSession002(PokedexCatalog002.Original, () => history, () => false);
        Assert.True(dex.Open());
        return dex;
    }

    [Fact]
    public void FirstScrollAppliesTheInitialSourceUpdateBeforeReturning()
    {
        var dex = Open();
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Down));
        // pokedex.c TryDoPokedexScroll calls UpdateDexListScroll immediately:
        // timer8 becomes7; BG2 has moved2px and14px remain to the selected row.
        Assert.Equal(1, dex.Snapshot.Selection);
        Assert.Equal(14, dex.Snapshot.ScrollOffset);
        foreach (int offset in new[] { 12, 10, 8, 6, 4, 2, 0 })
        {
            dex.Tick();
            Assert.Equal(offset, dex.Snapshot.ScrollOffset);
        }
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Down));
        dex.Tick(); // WaitForScroll returns to HandlePokedexInput, without consuming input.
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Down));
    }

    [Fact]
    public void HeldDirectionUsesTheLiteralSourceCallbackTimelineAndSaturates()
    {
        var dex = Open();
        dex.SetHeldListInput002(false, true);
        // Independent task schedule: timerN has N updates (including start),
        // one WaitForScroll completion frame, then another input callback.
        int[] starts = [0, 9, 18, 27, 36, 41, 46, 51, 56, 59, 62, 65, 68, 70, 72];
        int[] firstOffsets = [14, 14, 14, 14, 12, 12, 12, 12, 8, 8, 8, 8, 0, 0, 0];
        int previous = 0, observed = 0;
        for (int tick = 0; tick <= 72; tick++)
        {
            dex.Tick();
            var view = dex.Snapshot;
            if (view.Selection == previous) continue;
            Assert.Equal(starts[observed], tick);
            Assert.Equal(firstOffsets[observed], view.ScrollOffset);
            Assert.Equal(Math.Min(12, observed + 1), view.ScrollSpeed002);
            Assert.Equal("SE_DEX_SCROLL", view.Sound);
            previous = view.Selection;
            observed++;
        }
        Assert.Equal(starts.Length, observed);
    }

    [Fact]
    public void ReleaseFinishesTheRowThenResetsSpeedWithoutAnotherMove()
    {
        var dex = Open();
        dex.SetHeldListInput002(false, true);
        for (int tick = 0; tick <= 36; tick++) dex.Tick();
        Assert.Equal(5, dex.Snapshot.Selection);
        Assert.Equal(12, dex.Snapshot.ScrollOffset); // fifth row uses timer4.
        dex.SetHeldListInput002(false, false);
        for (int tick = 0; tick < 6; tick++) dex.Tick();
        Assert.Equal(5, dex.Snapshot.Selection);
        Assert.Equal(0, dex.Snapshot.ScrollOffset);
        Assert.Equal(0, dex.Snapshot.ScrollSpeed002);
        dex.SetHeldListInput002(false, true);
        dex.Tick();
        Assert.Equal(6, dex.Snapshot.Selection);
        Assert.Equal(14, dex.Snapshot.ScrollOffset);
    }

    [Theory]
    [InlineData(PokedexCommand002.Confirm)]
    [InlineData(PokedexCommand002.Cancel)]
    [InlineData(PokedexCommand002.Start)]
    [InlineData(PokedexCommand002.Select)]
    [InlineData(PokedexCommand002.Up)]
    [InlineData(PokedexCommand002.Left)]
    [InlineData(PokedexCommand002.Right)]
    public void NativeWaitCallbackIgnoresCommandsInsteadOfPartiallyChangingPage(PokedexCommand002 command)
    {
        var dex = Open();
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Down));
        long revision = dex.Snapshot.Revision;
        Assert.False(dex.Handle(revision, command));
        Assert.Equal(revision, dex.Snapshot.Revision);
        Assert.Equal(PokedexPage002.List, dex.Snapshot.Page);
        Assert.Equal(1, dex.Snapshot.Selection);
    }

    [Fact]
    public void UpTakesPriorityOnlyWhenItCanScrollAndReversalDoesNotResetAcceleration()
    {
        var dex = Open();
        dex.SetHeldListInput002(true, true);
        dex.Tick(); // Up cannot move at0, so the source's else-if admits Down.
        Assert.Equal(1, dex.Snapshot.Selection);
        Assert.Equal(14, dex.Snapshot.ScrollOffset);
        dex.SetHeldListInput002(false, true);
        for (int tick = 1; tick <= 36; tick++) dex.Tick();
        Assert.Equal(5, dex.Snapshot.Selection);
        dex.SetHeldListInput002(true, true);
        for (int tick = 37; tick <= 41; tick++) dex.Tick();
        Assert.Equal(4, dex.Snapshot.Selection);
        Assert.Equal(-12, dex.Snapshot.ScrollOffset);
        Assert.Equal(6, dex.Snapshot.ScrollSpeed002);
    }

    [Fact]
    public void BoundariesAndCloseNeverCreateRowsOrRetainHeldInput()
    {
        var dex = Open();
        dex.SetHeldListInput002(true, false);
        long revision = dex.Snapshot.Revision;
        for (int tick = 0; tick < 20; tick++) dex.Tick();
        Assert.Equal(0, dex.Snapshot.Selection);
        Assert.Equal(revision, dex.Snapshot.Revision);
        while (dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Right)) { }
        int last = dex.Snapshot.Rows.Count - 1;
        dex.SetHeldListInput002(false, true);
        for (int tick = 0; tick < 20; tick++) dex.Tick();
        Assert.Equal(last, dex.Snapshot.Selection);
        Assert.Equal(0, dex.Snapshot.ScrollSpeed002);
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Cancel));
        Assert.False(dex.Open());
        for (int tick = 0; tick < 23; tick++) dex.Tick();
        Assert.False(dex.IsOpen);
        Assert.True(dex.Open());
        for (int tick = 0; tick < 20; tick++) dex.Tick();
        Assert.Equal(last, dex.Snapshot.Selection);
        Assert.Equal(0, dex.Snapshot.ScrollSpeed002);
    }

    [Fact]
    public void SearchResultsUseTheSameHeldMechanismWithoutExposingUnseenSpecies()
    {
        var history = new PokedexState(); history.Grant();
        history.RegisterSeen(SpeciesId.Treecko);
        history.RegisterSeen(SpeciesId.Wurmple);
        history.RegisterSeen(SpeciesId.Wingull);
        var before = history.CaptureCheckpoint105();
        var dex = new PokedexSession002(PokedexCatalog002.Original, () => history, () => false);
        Assert.True(dex.Open());
        Assert.Equal(3, dex.Search(new()));
        dex.SetHeldListInput002(false, true);
        dex.Tick();
        Assert.Equal(PokedexPage002.Results, dex.Snapshot.Page);
        Assert.Equal(1, dex.Snapshot.Selection);
        Assert.Equal(14, dex.Snapshot.ScrollOffset);
        for (int tick = 0; tick < 40; tick++) dex.Tick();
        Assert.Equal(2, dex.Snapshot.Selection);
        Assert.All(dex.Snapshot.Rows, row => Assert.True(row.Seen));
        Assert.Equal(before.Seen, history.CaptureCheckpoint105().Seen);
        Assert.Equal(before.Caught, history.CaptureCheckpoint105().Caught);
    }

    [Fact]
    public void ShortTapIsSampledOnceButATapDuringWaitIsNotQueuedAfterTheRow()
    {
        var dex = Open();
        dex.SetHeldListInput002(false, true);
        dex.SetHeldListInput002(false, false);
        Assert.Equal(0, dex.Snapshot.Selection); // input processing owns no partial scroll.
        dex.Tick();
        Assert.Equal(1, dex.Snapshot.Selection);
        Assert.Equal(14, dex.Snapshot.ScrollOffset);
        dex.SetHeldListInput002(false, true);
        dex.SetHeldListInput002(false, false);
        for (int tick = 0; tick < 20; tick++) dex.Tick();
        Assert.Equal(1, dex.Snapshot.Selection);
        Assert.Equal(0, dex.Snapshot.ScrollSpeed002);
    }

    [Fact]
    public void MenuSlideDoesNotProcessListInputOnItsLastClosingFrame()
    {
        var dex = Open();
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Start));
        for (int tick = 0; tick < 10; tick++) dex.Tick();
        Assert.Equal(80, dex.Snapshot.MenuOffset);
        Assert.True(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Cancel));
        dex.SetHeldListInput002(false, true);
        Assert.False(dex.Handle(dex.Snapshot.Revision, PokedexCommand002.Down));
        for (int tick = 0; tick < 10; tick++) dex.Tick();
        Assert.Equal(0, dex.Snapshot.MenuOffset);
        Assert.Equal(0, dex.Snapshot.Selection);
        dex.Tick();
        Assert.Equal(1, dex.Snapshot.Selection);
        Assert.Equal(14, dex.Snapshot.ScrollOffset);
    }
}
