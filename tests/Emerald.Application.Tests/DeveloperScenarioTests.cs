using System.Text.Json;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DeveloperScenarioTests
{
    [Fact]
    public void DeveloperModeUsesItsOwnSaveAndPreferencesIncludingWithExplicitOverrides()
    {
        string profile = Path.GetFullPath("profile");
        string saves = Path.GetFullPath("saves");
        string settings = Path.GetFullPath("settings");
        var normal = GameLaunchStorage.Resolve(profile, []);
        var developer = GameLaunchStorage.Resolve(profile, ["--developer-mode", "--save-slot=gamesave-v1.json"]);
        Assert.Equal(Path.Combine(profile, "saves"), normal.SaveDirectory);
        Assert.Equal(Path.Combine(profile, "config"), normal.PreferencesDirectory);
        Assert.Equal(Path.Combine(profile, "developer", "saves"), developer.SaveDirectory);
        Assert.Equal(Path.Combine(profile, "developer", "config"), developer.PreferencesDirectory);
        Assert.NotEqual(normal.SaveSlot, developer.SaveSlot);

        string[] overrides = [$"--save-dir={saves}", $"--preferences-dir={settings}", "--save-slot=manual.json"];
        var ordinaryOverride = GameLaunchStorage.Resolve(profile, overrides);
        var developerOverride = GameLaunchStorage.Resolve(profile, [.. overrides, "--developer-mode"]);
        Assert.Equal(developerOverride, GameLaunchStorage.Resolve(profile, overrides, enterDeveloperMode: true));
        Assert.Equal(ordinaryOverride,
            GameLaunchStorage.Resolve(profile, [.. overrides, "--developer-mode"], enterDeveloperMode: false));
        Assert.Equal(saves, ordinaryOverride.SaveDirectory);
        Assert.Equal(settings, ordinaryOverride.PreferencesDirectory);
        Assert.Equal("manual.json", ordinaryOverride.SaveSlot);
        Assert.Equal(Path.Combine(saves, "developer"), developerOverride.SaveDirectory);
        Assert.Equal(Path.Combine(settings, "developer"), developerOverride.PreferencesDirectory);
        Assert.NotEqual("manual.json", developerOverride.SaveSlot);
    }

    [Theory]
    [InlineData(DeveloperScenarioId.General)]
    [InlineData(DeveloperScenarioId.Followers)]
    [InlineData(DeveloperScenarioId.Evolution)]
    [InlineData(DeveloperScenarioId.Battle)]
    [InlineData(DeveloperScenarioId.Exploration)]
    [InlineData(DeveloperScenarioId.SurveyRematch)]
    public void EachPresetCanBeRegeneratedAndLoadedThroughTheCampaignSaveCodec(DeveloperScenarioId id)
    {
        var first = Create(id);
        var second = Create(id);
        var scenario = DeveloperScenario.All.Single(entry => entry.Id == id);
        Assert.Equal(scenario.Spawn, first.WorldSnapshot.Position);
        Assert.Equal(first.WorldSnapshot.Position, second.WorldSnapshot.Position);
        Assert.Equal(first.GameState.RandomState, second.GameState.RandomState);
        Assert.Equal(first.Party.Slots.Select(member => member?.Personality), second.Party.Slots.Select(member => member?.Personality));
        Assert.Equal(250_000u, first.GameState.Wallet.Money);
        Assert.True(first.GameState.Inventory.Count(ItemId.RareCandy) > 0);
        Assert.True(first.GameState.CampaignServices005!.Acquisition006!.Pokedex!.Obtained);
        Assert.True(first.GameState.CampaignServices005!.Storage.Count > 0);
        Assert.Null(first.SaveBlockedReason);
        Assert.DoesNotContain("FLAG_SYS_GAME_CLEAR", first.WorldSnapshot.Flags);
        Assert.Contains("FLAG_SYS_B_DASH", first.WorldSnapshot.Flags);
        foreach (var item in first.GameState.Inventory.Snapshot().Keys)
            Assert.False(string.IsNullOrWhiteSpace(CampaignItemServices001.Describe(item).Name));

        var persisted = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(first));
        var loaded = second.CreateGameSaveCandidate(persisted, advanceBerryTime002: false);
        Assert.Equal(first.WorldSnapshot.Position, loaded.WorldSnapshot.Position);
        Assert.Equal(first.GameState.Wallet.Money, loaded.GameState.Wallet.Money);
        Assert.Equal(first.FollowerPersonality, loaded.FollowerPersonality);
        Assert.Equal(first.GameState.CampaignServices005.Storage.Count, loaded.GameState.CampaignServices005!.Storage.Count);
        Assert.Throws<InvalidOperationException>(() => loaded.SupplyDeveloperParty());
        loaded.BindDeveloperAccess(static () => true);
        loaded.SupplyDeveloperParty();
    }

    [Fact]
    public void RareCandyUsesTheNormalEvolutionAndDoesNotChangeOwnership()
    {
        var session = Create(DeveloperScenarioId.Evolution);
        var before = session.Party.Active!;
        Assert.Equal((SpeciesId.Treecko, 15), (before.Pokemon.Species, (int)before.Pokemon.Level));
        ushort candies = session.GameState.Inventory.Count(ItemId.RareCandy);
        session.UseDeveloperRareCandy(session.Party.ActiveSlot);
        Assert.Equal(candies - 1, session.GameState.Inventory.Count(ItemId.RareCandy));
        Assert.Equal(16, session.Party.Active!.Pokemon.Level);
        Assert.Equal(before.Personality, session.Party.Active.Personality);
        Assert.Equal(before.OriginalTrainerId, session.Party.Active.OriginalTrainerId);
        Assert.True(session.EvolutionOwnsInput105);
        var evolution = DeveloperTrainingTests.Advance(session, EvolutionPhase105.FadeIn)!;
        Assert.Contains(session.Party.Active.Moves, move => move.MoveId == (int)MoveId.Pursuit);
        Assert.Equal(SpeciesId.Grovyle, evolution.Proposal.After.Pokemon.Species);
    }

    [Fact]
    public void FieldToolsRejectBlockedTilesAndStartOrdinaryEncounters()
    {
        var session = Create(DeveloperScenarioId.General);
        var before = session.WorldSnapshot.Position;
        Assert.Throws<InvalidOperationException>(() => session.TravelForDevelopment(new("MAP_PETALBURG_CITY", 0, 0)));
        Assert.Equal(before, session.WorldSnapshot.Position);
        var route = session.DeveloperDestinations().Single(entry => entry.Position.Map == "MAP_ROUTE102");
        session.TravelForDevelopment(route.Position);
        Assert.Equal(route.Position, session.WorldSnapshot.Position);

        session.StartDeveloperEncounter(TraversalSession.DeveloperOpponents.First());
        Assert.True(session.WildOwnsInput);
        Assert.True(session.WildBattle!.CaptureAllowed);
        Assert.Equal(SpeciesId.Zigzagoon, session.WildMenu!.Snapshot.Opponent);
        Assert.Throws<InvalidOperationException>(() => session.SupplyDeveloperParty());
    }

    [Theory]
    [InlineData(0, MoveId.Hypnosis)]
    [InlineData(1, MoveId.WillOWisp)]
    [InlineData(2, MoveId.RainDance)]
    [InlineData(4, MoveId.Bulldoze)]
    public void PreparedCombatantCanUseItsFeaturedMove(int slot, MoveId move)
    {
        var session = Create(DeveloperScenarioId.Battle);
        session.Party.SelectActive(slot);
        session.StartDeveloperEncounter(TraversalSession.DeveloperOpponents.First());
        var battle = session.WildBattle!;
        var result = battle.Submit(new(battle.Id, battle.Revision, EncounterActionKind.Move, move));
        Assert.True(result.Accepted, result.Reason);
        Assert.True(result.Turn?.Player.Executed);
        Assert.Equal(move, result.Turn?.Player.Move);
    }

    internal static TraversalSession Create(DeveloperScenarioId id)
    {
        var (maps, events, reset, scripts, doors) = LegalNewGameTests.Content();
        var city = JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Petalburg002", "City.json")))!;
        var camp = JsonSerializer.Deserialize<ImportedMap>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WestWorld", "SurveyCamp.json")))!;
        var catalogue = new WorldMapCatalogue([.. maps.Maps, ImportedWorldAdapter.Adapt(city), ImportedWorldAdapter.Adapt(camp)]);
        var game = NewGameSessionFactory.Create(catalogue, events, new("PRUEBA", PlayerAvatar.Brendan), reset,
            scripts, doors, _ => WarpResourceStatus.Available, testEntropySeed: 87453, clockState: new WorldClock(() => 0));
        game.PrepareDeveloperScenario(DeveloperScenario.All.Single(scenario => scenario.Id == id),
            member => member.Pokemon.Species == SpeciesId.Zigzagoon && PokemonAppearanceRules002.IsShiny(member) == false);
        game.BindDeveloperAccess(static () => true);
        return game;
    }
}
