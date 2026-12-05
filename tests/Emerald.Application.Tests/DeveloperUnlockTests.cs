using System.Text.Json;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DeveloperUnlockTests
{
    [Fact]
    public void UnlockSurvivesReopeningAndChangingOrdinaryFrontendPreferences()
    {
        string directory = Path.Combine(Path.GetTempPath(), "DeveloperUnlock", Guid.NewGuid().ToString("N"));
        var store = new FrontendPreferencesStore001(directory);
        Assert.False(store.Load().DeveloperModeUnlocked);
        Assert.False(store.TryUnlockDeveloperMode("DEVX"));
        Assert.False(File.Exists(store.Path));

        var options = new GameOptions(TextSpeed.Fast, WindowFrame: 6);
        var bindings = new GameKeyBindings001().Rebind(GameAction001.A, "K");
        store.Save(new(1, options, bindings));
        Assert.True(store.TryUnlockDeveloperMode(" devmode "));

        var reopened = new FrontendPreferencesStore001(directory);
        var unlocked = reopened.Load();
        Assert.Equal(new FrontendPreferences001(1, options, bindings) { DeveloperModeUnlocked = true }, unlocked);
        Assert.DoesNotContain("devmode", File.ReadAllText(store.Path), StringComparison.Ordinal);
        reopened.Save(unlocked with { Options = options with { WindowFrame = 7 } });
        Assert.True(store.Load().DeveloperModeUnlocked);
    }

    [Fact]
    public void TitleOffersCodeEntryAndGatesScenariosWhileKeepingContinue()
    {
        var content = JsonSerializer.Deserialize<FrontendContent>(
            File.ReadAllText(Path.Combine(LegalNewGameTests.Root, "frontend.json")))!;
        var session = new FrontendSession(content, canContinue: true);
        session.Confirm();
        Assert.False(session.OpenDeveloperScenarios());
        session.Navigate(-1);
        session.Confirm();
        Assert.Equal(FrontendPhase.Options, session.Snapshot.Phase);
        session.MoveOption(-2);
        Assert.True(session.EnterCodeSelected);

        session.UnlockDeveloperOptions();
        session.Cancel();
        session.Navigate(1);
        session.Confirm();
        Assert.Equal(FrontendPhase.DeveloperScenarios, session.Snapshot.Phase);
        session.Cancel();
        session.Navigate(1);
        session.Confirm();
        Assert.Equal(FrontendPhase.ContinueRequested, session.Snapshot.Phase);
    }

    [Fact]
    public void PauseAddsDeveloperEntryAfterOptionsAndRestoresItsCursorAfterCancel()
    {
        var menus = new CampaignMenuSession001(ApplicationGameState.Empty(0), () => true);
        menus.OpenField();
        Assert.DoesNotContain(DeveloperText.DevOptions, menus.Snapshot.Entries);
        while (menus.Snapshot.Entries[menus.Snapshot.Selection] != "OPTION")
            menus.Handle(menus.Snapshot.Revision, CampaignMenuCommand001.Down);
        menus.Handle(menus.Snapshot.Revision, CampaignMenuCommand001.Confirm);
        menus.ReturnFromFieldOptions008(developerOptionsAvailable: true);

        int optionIndex = menus.Snapshot.Selection;
        Assert.Equal("OPTION", menus.Snapshot.Entries[optionIndex]);
        Assert.Equal(DeveloperText.DevOptions, menus.Snapshot.Entries[optionIndex + 1]);
        menus.Handle(menus.Snapshot.Revision, CampaignMenuCommand001.Down);
        menus.Handle(menus.Snapshot.Revision, CampaignMenuCommand001.Confirm);
        Assert.False(menus.IsOpen);
        Assert.True(menus.DeveloperOptionsRequested);
        menus.ReturnFromDeveloperOptions();
        Assert.False(menus.DeveloperOptionsRequested);
        Assert.Equal(DeveloperText.DevOptions, menus.Snapshot.Entries[menus.Snapshot.Selection]);
    }
}
