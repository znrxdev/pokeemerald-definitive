using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DeveloperUnlockTests
{
    [Fact]
    public void PreferencesIgnoreLegacyUnlockAndPreserveOrdinaryOptionsAndControls()
    {
        string directory = Path.Combine(Path.GetTempPath(), "DeveloperUnlock", Guid.NewGuid().ToString("N"));
        var store = new FrontendPreferencesStore001(directory);
        var options = new GameOptions(TextSpeed.Fast, WindowFrame: 6);
        var bindings = new GameKeyBindings001().Rebind(GameAction001.A, "K");
        var expected = new FrontendPreferences001(1, options, bindings);
        store.Save(expected);
        var legacy = JsonNode.Parse(File.ReadAllText(store.Path))!.AsObject();
        legacy["DeveloperModeUnlocked"] = true;
        string original = legacy.ToJsonString();
        File.WriteAllText(store.Path, original);

        var reopened = new FrontendPreferencesStore001(directory);
        var loaded = reopened.Load();
        Assert.Equal(expected, loaded);
        Assert.Equal(original, File.ReadAllText(store.Path));
        reopened.Save(loaded);
        Assert.Equal(expected, store.Load());
        Assert.DoesNotContain("DeveloperModeUnlocked", File.ReadAllText(store.Path), StringComparison.Ordinal);
    }

    [Fact]
    public void TitleOffersCodeEntryAndGatesScenariosWhileKeepingContinue()
    {
        var content = JsonSerializer.Deserialize<FrontendContent>(
            File.ReadAllText(Path.Combine(LegalNewGameTests.Root, "frontend.json")))!;
        bool access = false;
        var session = new FrontendSession(content, canContinue: true, readDeveloperAccess: () => access);
        session.Confirm();
        Assert.False(session.OpenDeveloperScenarios());
        session.Navigate(-1);
        session.Confirm();
        Assert.Equal(FrontendPhase.Options, session.Snapshot.Phase);
        session.MoveOption(-2);
        Assert.True(session.EnterCodeSelected);

        access = true;
        session.Cancel();
        session.Navigate(1);
        session.Confirm();
        Assert.Equal(FrontendPhase.DeveloperScenarios, session.Snapshot.Phase);
        session.Cancel();
        session.Navigate(1);
        session.Confirm();
        Assert.Equal(FrontendPhase.ContinueRequested, session.Snapshot.Phase);

        var launcher = new FrontendSession(content, developerLauncher: true, readDeveloperAccess: () => access);
        Assert.True(launcher.OpenDeveloperScenarios());
        launcher.Cancel();
        access = false;
        Assert.False(launcher.OpenDeveloperScenarios());
        launcher.Confirm();
        Assert.Equal(FrontendPhase.Options, launcher.Snapshot.Phase);
    }

    [Fact]
    public void PauseAddsDeveloperEntryAfterOptionsAndHandsOffExactlyOnce()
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
        Assert.True(menus.TakeDeveloperOptionsRequest());
        Assert.False(menus.TakeDeveloperOptionsRequest());
        Assert.False(menus.IsOpen);
    }
}
