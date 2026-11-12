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
        Assert.Equal(new Emerald.Core.PokedexHabitatMarker002(px, py),
            Emerald.Core.PokedexHabitat002.PlayerMarker(section, x, y, width, height, indoor));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SharedFieldBoundaryWaitsForSourceFadesAndRestoresItsCursor(bool naturalLight)
    {
        var session = PokedexPreferencesSave002Tests.WithDex();
        var before = JsonSerializer.Serialize(session.CaptureGameSave());
        var menu = new CampaignMenuSession001(session.GameState, () => true)
            { PokedexNaturalLight002 = () => naturalLight };
        menu.OpenField();
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Confirm));
        Assert.Equal("Pause", menu.Page);

        for (int tick = 1; tick <= 52; tick++)
        {
            var frame = Assert.IsType<PokedexFieldTransitionView002>(menu.Snapshot.PokedexFieldTransition002);
            Assert.Equal(tick, frame.Tick);
            Assert.Equal(tick < 22 ? PokedexFieldPhase002.FieldOut :
                tick < 32 ? PokedexFieldPhase002.LoadingDex : PokedexFieldPhase002.DexIn, frame.Phase);
            int bg = tick < 22 ? Math.Min(16, tick / 2 * 2) : tick < 32 ? 16 :
                Math.Max(0, 16 - (tick - 30) / 2 * 2);
            int obj = tick < 32 ? bg : Math.Max(0, 16 - (tick - 31) / 2 * 2);
            Assert.Equal((bg, obj), (frame.BackgroundFade, frame.SpriteFade));
            Assert.Equal(tick >= 26, frame.ReduceMusic);
            foreach (var command in Enum.GetValues<CampaignMenuCommand001>())
                Assert.False(menu.Handle(menu.Snapshot.Revision, command));
            menu.TickSourceUi005();
        }
        Assert.Null(menu.Snapshot.PokedexFieldTransition002);
        Assert.Equal(PokedexPage002.List, menu.Snapshot.Pokedex!.Page);
        Assert.Equal(before, JsonSerializer.Serialize(session.CaptureGameSave()));
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Cancel));
        for (int tick = 1; tick <= 22; tick++)
        {
            Assert.Equal(PokedexInfoTransitionKind002.Close, menu.Snapshot.Pokedex!.InfoTransition002!.Kind);
            Assert.False(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Confirm));
            menu.TickSourceUi005();
        }
        Assert.Equal("Pause", menu.Page);
        int untilField = 6 + (menu.Snapshot.Entries.Count + 1) / 2;
        for (int tick = 1; tick < untilField; tick++)
        {
            Assert.Equal(PokedexFieldPhase002.RestoringField, menu.Snapshot.PokedexFieldTransition002!.Phase);
            Assert.False(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Cancel));
            menu.TickSourceUi005();
        }
        int duration = naturalLight ? 21 : 22;
        for (int tick = 1; tick <= duration; tick++)
        {
            var frame = menu.Snapshot.PokedexFieldTransition002!;
            Assert.Equal(PokedexFieldPhase002.FieldIn, frame.Phase);
            int bg = Math.Max(0, 16 - tick / 2 * 2);
            int obj = naturalLight ? bg : Math.Max(0, 16 - (tick - 1) / 2 * 2);
            Assert.Equal((bg, obj), (frame.BackgroundFade, frame.SpriteFade));
            Assert.False(frame.ReduceMusic);
            Assert.False(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Cancel));
            menu.TickSourceUi005();
        }
        Assert.Null(menu.Snapshot.PokedexFieldTransition002);
        Assert.Equal("POKéDEX", menu.Snapshot.Entries[menu.Snapshot.Selection]);
        Assert.Equal(before, JsonSerializer.Serialize(session.CaptureGameSave()));
        Assert.True(menu.Handle(menu.Snapshot.Revision, CampaignMenuCommand001.Cancel));
        Assert.False(menu.IsOpen);
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(16, 0)]
    public void SimultaneousPaletteFadeRetainsItsInitialSkipAndFinishingCallbacks(int start, int target)
    {
        var fade = new SourcePaletteFade005(start, target, simultaneous: true);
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
