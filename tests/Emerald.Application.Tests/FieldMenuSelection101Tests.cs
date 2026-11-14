using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

/// <summary>Owner-requested transient field-menu return behavior, not save history.</summary>
public sealed class FieldMenuSelection101Tests
{
    private static void Press(CampaignMenuSession001 menu, CampaignMenuCommand001 command)
        => Assert.True(menu.Handle(menu.Snapshot.Revision, command));

    private static string Selected(CampaignMenuSession001 menu)
        => menu.Snapshot.Entries[menu.Snapshot.Selection];

    private static void Pick(CampaignMenuSession001 menu, string entry)
    {
        Assert.Contains(entry, menu.Snapshot.Entries);
        int available = menu.Snapshot.Entries.Count;
        for (int i = 0; i < available && Selected(menu) != entry; i++)
            Press(menu, CampaignMenuCommand001.Down);
        Assert.Equal(entry, Selected(menu));
        Press(menu, CampaignMenuCommand001.Confirm);
    }

    private static CampaignMenuSession001 WithParty(ApplicationGameState state, Func<string, bool>? flags = null)
    {
        var random = new Sfc32Random(42);
        state.Party.Add(CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref random)
            with { OriginalTrainerId = 123, Nickname = "MUDDY" });
        state.Party.SelectActive(0);
        return new(state, () => true, hasFlag: flags);
    }

    private static void SettlePokedex(CampaignMenuSession001 menu)
    {
        for (int i = 0; i < 240 && (menu.Snapshot.PokedexFieldTransition002 is not null ||
            menu.Snapshot.Pokedex?.InfoTransition002 is not null); i++) menu.TickSourceUi005();
        Assert.Null(menu.Snapshot.PokedexFieldTransition002);
        Assert.Null(menu.Snapshot.Pokedex?.InfoTransition002);
    }

    [Theory]
    [InlineData("POKéMON", "Party")]
    [InlineData("BAG", "Bag")]
    public void ChildReturnsToTheActualActionAndNewOpeningStartsAtPokedex(string action, string page)
    {
        var session = PokedexPreferencesSave002Tests.WithDex();
        var menu = WithParty(session.GameState);
        string domain = JsonSerializer.Serialize(session.CaptureGameSave());
        var random = session.GameState.RandomState;
        menu.OpenField();
        Assert.Equal("POKéDEX", Selected(menu));
        Pick(menu, action);
        Assert.Equal(page, menu.Page);
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("Pause", menu.Page);
        Assert.Equal(action, Selected(menu));
        // The retained arrow must also be the action Confirm executes.
        Press(menu, CampaignMenuCommand001.Confirm);
        Assert.Equal(page, menu.Page);
        Press(menu, CampaignMenuCommand001.Cancel);
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.False(menu.IsOpen);
        menu.OpenField();
        Assert.Equal("POKéDEX", Selected(menu));
        Assert.Equal(domain, JsonSerializer.Serialize(session.CaptureGameSave()));
        Assert.Equal(random, session.GameState.RandomState);
    }

    [Fact]
    public void SummaryAndBagActionsDoNotReplaceTheirFieldMenuParentSelection()
    {
        var session = PokedexPreferencesSave002Tests.WithDex();
        var menu = WithParty(session.GameState);
        Assert.True(session.GameState.Inventory.TryAdd(ItemId.Potion, 1));
        menu.OpenField();
        Pick(menu, "POKéMON");
        Press(menu, CampaignMenuCommand001.Confirm);
        Pick(menu, "SUMMARY");
        Assert.Equal("Summary", menu.Page);
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("Party", menu.Page);
        Pick(menu, "CANCEL");
        Assert.Equal("POKéMON", Selected(menu));
        Pick(menu, "BAG");
        Press(menu, CampaignMenuCommand001.Confirm);
        Assert.Equal("BagAction", menu.Page);
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("Bag", menu.Page);
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("BAG", Selected(menu));
    }

    [Fact]
    public void ExistingPokedexFadesReturnCorrectlyAfterVisitingAnotherChild()
    {
        var session = PokedexPreferencesSave002Tests.WithDex();
        var menu = WithParty(session.GameState);
        menu.OpenField();
        Pick(menu, "BAG");
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("BAG", Selected(menu));
        Pick(menu, "POKéDEX");
        SettlePokedex(menu);
        Assert.Equal("Pokedex", menu.Page);
        Press(menu, CampaignMenuCommand001.Cancel);
        SettlePokedex(menu);
        Assert.Equal("Pause", menu.Page);
        Assert.Equal("POKéDEX", Selected(menu));
        Pick(menu, "POKéMON");
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("POKéMON", Selected(menu));
    }

    [Fact]
    public void BeforeDexAcquisitionConditionalEntriesStillRestoreByActionIdentity()
    {
        var state = new ApplicationGameState(new PartyState(), new Sfc32Random(1).Capture(),
            new(3000), InventoryState.CreateSourcePockets133());
        bool obtained = false;
        var menu = WithParty(state, flag => flag == "FLAG_SYS_POKEDEX_GET" && obtained);
        menu.OpenField();
        Assert.Equal("POKéMON", Selected(menu));
        Assert.DoesNotContain("POKéDEX", menu.Snapshot.Entries);
        Pick(menu, "BAG");
        // Component change of the conditional menu catalogue, not legal story progression.
        obtained = true;
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("BAG", Selected(menu));
        Assert.Equal(2, menu.Snapshot.Selection);
        Press(menu, CampaignMenuCommand001.Cancel);
        menu.OpenField();
        Assert.Equal("POKéDEX", Selected(menu));
    }

    [Fact]
    public void EmptyPartyAndUnavailableDexStartAndReturnAtTheFirstAvailableAction()
    {
        var state = new ApplicationGameState(new PartyState(), new Sfc32Random(1).Capture(),
            new(3000), InventoryState.CreateSourcePockets133());
        var menu = new CampaignMenuSession001(state, () => false);
        var random = state.RandomState;
        menu.OpenField();
        Assert.Equal("BAG", Selected(menu));
        Assert.DoesNotContain("POKéDEX", menu.Snapshot.Entries);
        Assert.DoesNotContain("POKéMON", menu.Snapshot.Entries);
        Press(menu, CampaignMenuCommand001.Confirm);
        Assert.Equal("Bag", menu.Page);
        Press(menu, CampaignMenuCommand001.Cancel);
        Assert.Equal("BAG", Selected(menu));
        Press(menu, CampaignMenuCommand001.Cancel);
        menu.OpenField();
        Assert.Equal("BAG", Selected(menu));
        Assert.Equal(0, state.Party.Count);
        Assert.Equal(random, state.RandomState);
    }

    [Fact]
    public void OptionsHandoffAndFreshOpenHaveDistinctSelectionLifetimes()
    {
        var session = PokedexPreferencesSave002Tests.WithDex();
        var menu = WithParty(session.GameState);
        menu.OpenField();
        Pick(menu, "OPTION");
        Assert.False(menu.IsOpen);
        Assert.True(menu.OptionsRequested008);
        menu.ReturnFromFieldOptions008();
        Assert.Equal("OPTION", Selected(menu));
        Press(menu, CampaignMenuCommand001.Cancel);
        menu.OpenField();
        Assert.Equal("POKéDEX", Selected(menu));
    }
}
