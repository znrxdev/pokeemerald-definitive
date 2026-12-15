using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class PokedexFieldTransitions002Tests
{
    [Theory]
    [InlineData("MAPSEC_LITTLEROOT_TOWN", 11, 6, 14, 12, true, 44, 116)]
    [InlineData("MAPSEC_OLDALE_TOWN", 7, 4, 14, 9, true, 44, 100)]
    [InlineData("MAPSEC_PETALBURG_CITY", 4, 7, 15, 11, true, 20, 100)]
    [InlineData("MAPSEC_ROUTE_102", 0, 10, 50, 20, false, 28, 100)]
    [InlineData("MAPSEC_ROUTE_102", 25, 10, 50, 20, false, 36, 100)]
    [InlineData("MAPSEC_ROUTE_102", 49, 10, 50, 20, false, 36, 100)]
    [InlineData("MAPSEC_ROUTE_103", 0, 5, 80, 20, false, 44, 92)]
    [InlineData("MAPSEC_ROUTE_103", 20, 5, 80, 20, false, 52, 92)]
    [InlineData("MAPSEC_ROUTE_103", 40, 5, 80, 20, false, 60, 92)]
    [InlineData("MAPSEC_ROUTE_103", 79, 5, 80, 20, false, 68, 92)]
    public void AreaPlayerIconUsesOriginalMapDivisionsAndEightPixelShift(string section, int x, int y,
        int width, int height, bool indoor, int px, int py)
    {
        Assert.Equal(new PokedexHabitatMarker(px, py),
            PokedexHabitat.PlayerMarker(section, x, y, width, height, indoor));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SharedFieldBoundaryWaitsForSourceFadesAndRestoresItsCursor(bool naturalLight)
    {
        var session = PokedexPreferencesSave002Tests.WithDex();
        var before = JsonSerializer.Serialize(session.CaptureGameSave());
        var menu = new CampaignMenuSession(session.GameState, () => true)
            { PokedexNaturalLight = () => naturalLight };
        menu.OpenField();
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Confirm));
        Assert.Equal("Pause", menu.Page);

        for (int tick = 1; tick <= 52; tick++)
        {
            var frame = Assert.IsType<PokedexFieldTransitionView>(menu.Snapshot.PokedexFieldTransition);
            Assert.Equal(tick, frame.Tick);
            Assert.Equal(tick < 22 ? PokedexFieldPhase.FieldOut :
                tick < 32 ? PokedexFieldPhase.LoadingDex : PokedexFieldPhase.DexIn, frame.Phase);
            int bg = tick < 22 ? Math.Min(16, tick / 2 * 2) : tick < 32 ? 16 :
                Math.Max(0, 16 - (tick - 30) / 2 * 2);
            int obj = tick < 32 ? bg : Math.Max(0, 16 - (tick - 31) / 2 * 2);
            Assert.Equal((bg, obj), (frame.BackgroundFade, frame.SpriteFade));
            Assert.Equal(tick >= 26, frame.ReduceMusic);
            foreach (var command in Enum.GetValues<CampaignMenuCommand>())
                Assert.False(menu.Handle(menu.Snapshot.Revision, command));
            menu.TickSourceUi();
        }
        Assert.Null(menu.Snapshot.PokedexFieldTransition);
        Assert.Equal(PokedexPage.List, menu.Snapshot.Pokedex!.Page);
        Assert.Equal(before, JsonSerializer.Serialize(session.CaptureGameSave()));
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Cancel));
        for (int tick = 1; tick <= 22; tick++)
        {
            Assert.Equal(PokedexInfoTransitionKind.Close, menu.Snapshot.Pokedex!.InfoTransition!.Kind);
            Assert.False(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Confirm));
            menu.TickSourceUi();
        }
        Assert.Equal("Pause", menu.Page);
        int untilField = 6 + (menu.Snapshot.Entries.Count + 1) / 2;
        for (int tick = 1; tick < untilField; tick++)
        {
            Assert.Equal(PokedexFieldPhase.RestoringField, menu.Snapshot.PokedexFieldTransition!.Phase);
            Assert.False(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Cancel));
            menu.TickSourceUi();
        }
        int duration = naturalLight ? 21 : 22;
        for (int tick = 1; tick <= duration; tick++)
        {
            var frame = menu.Snapshot.PokedexFieldTransition!;
            Assert.Equal(PokedexFieldPhase.FieldIn, frame.Phase);
            int bg = Math.Max(0, 16 - tick / 2 * 2);
            int obj = naturalLight ? bg : Math.Max(0, 16 - (tick - 1) / 2 * 2);
            Assert.Equal((bg, obj), (frame.BackgroundFade, frame.SpriteFade));
            Assert.False(frame.ReduceMusic);
            Assert.False(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Cancel));
            menu.TickSourceUi();
        }
        Assert.Null(menu.Snapshot.PokedexFieldTransition);
        Assert.Equal("POKéDEX", menu.Snapshot.Entries[menu.Snapshot.Selection]);
        Assert.Equal(before, JsonSerializer.Serialize(session.CaptureGameSave()));
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand.Cancel));
        Assert.False(menu.IsOpen);
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(16, 0)]
    public void SimultaneousPaletteFadeRetainsItsInitialSkipAndFinishingCallbacks(int start, int target)
    {
        var fade = new SourcePaletteFade(start, target, simultaneous: true);
        for (int tick = 1; tick <= 21; tick++)
        {
            Assert.True(fade.Tick());
            int coefficient = start == 0 ? Math.Min(16, tick / 2 * 2) : Math.Max(0, 16 - tick / 2 * 2);
            Assert.Equal((coefficient, coefficient), (fade.Background, fade.Sprites));
            Assert.Equal(tick < 21, fade.Active);
        }
        Assert.False(fade.Tick());
        Assert.Equal(21, fade.Updates);
    }
}
