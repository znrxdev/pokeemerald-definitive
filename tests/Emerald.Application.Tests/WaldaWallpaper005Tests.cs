using System.Text.Json;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class WaldaWallpaper005Tests
{
    // Independent inverse bit-packing vector. Trainer ID 0x6EBE, decoded
    // bytes AC 1E 1E 61 11 0D CD CC 00, including both checksum bytes.
    private const string Phrase = "RjVBNhKVqQGLVmb";
    private const string House = "MAP_RUSTBORO_CITY_FLAT1_2F";
    private static readonly WaldaWallpaper005 Expected = new(Phrase, true, 13, 17, 0x1eac, 0x611e);

    [Fact]
    public void PhraseDecodingUsesTrainerIdCaseAndWrapBits()
    {
        var input = WaldaWallpaper005.Initial with { Phrase = Phrase };
        Assert.Equal(Expected, input.TryPhrase(0x6ebe));
        Assert.False(input.TryPhrase(0x6ebf).Unlocked);
        Assert.False((input with { Phrase = Phrase[..^1] + "B" }).TryPhrase(0x6ebe).Unlocked);
        Assert.False((input with { Phrase = Phrase.ToUpperInvariant() }).TryPhrase(0x6ebe).Unlocked);
        Assert.Equal(Expected with { Phrase = "PEEKABOO!", Unlocked = false },
            (Expected with { Phrase = "PEEKABOO!" }).TryPhrase(0x6ebe));
        // Key A9 exercises both transforms. Decoded icon FA/pattern FF
        // pass the checksum but each setter preserves the old valid ID.
        Assert.Equal(new WaldaWallpaper005("NkDchkWGdWRfZVN", true, 13, 17, 0x8123, 0x70bc),
            (Expected with { Phrase = "NkDchkWGdWRfZVN" }).TryPhrase(0x6ebe));
    }

    [Fact]
    public void OriginalDadEventAndPcPersistTheUnlockColorsAndSelection()
    {
        var session = AtWaldasHouse();
        if (Environment.GetEnvironmentVariable("EMERALD_WALDA_PRIVATE_FIXTURE") is { } fixture)
        {
            Assert.False(File.Exists(Path.Combine(fixture, "gamesave-v1.json")));
            var result = new GameSaveStore(fixture).Save("gamesave-v1.json", session);
            Assert.True(result.Success, result.Reason);
        }
        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "Walda005", Guid.NewGuid().ToString("N")));
        Assert.True(store.Save("before.json", session).Success);
        var before = store.Load("before.json", session);
        Assert.True(before.Success, before.Reason);
        Assert.Equal(WaldaWallpaper005.Initial, before.Candidate!.GameState.CampaignServices005!.Walda);
        var rng = session.GameState.RandomState;

        Speak(session, null, "ThinkOfMyOwnPhrase");
        Assert.Equal("PEEKABOO!", session.GameState.CampaignServices005!.Walda.Phrase);
        Speak(session, Phrase, "ThankYouIllGiveYouWallpaper");
        Assert.Equal(Expected, session.GameState.CampaignServices005!.Walda);
        ApplyFriends(session);

        var saved = store.Save("after.json", session);
        Assert.True(saved.Success, saved.Reason);
        var reloaded = store.Load("after.json", AtWaldasHouse());
        Assert.True(reloaded.Success, reloaded.Reason);
        session = reloaded.Candidate!;
        Assert.Equal(Expected, session.GameState.CampaignServices005!.Walda);
        Assert.Equal(WaldaWallpaper005.Friends, session.GameState.CampaignServices005!.Wallpapers[0]);
        Assert.Equal(rng, session.GameState.RandomState);
        Assert.Equal(House, session.Snapshot.Map);

        Speak(session, Phrase, "OhYouDontKnowAny");
        Assert.Equal(Expected, session.GameState.CampaignServices005!.Walda);
        Speak(session, "BBBBBBBBBBBBBBB", "ShesNotSmilingAtAll");
        Assert.Equal(Expected with { Phrase = "BBBBBBBBBBBBBBB", Unlocked = false },
            session.GameState.CampaignServices005!.Walda);
        Assert.Equal(WaldaWallpaper005.Friends, session.GameState.CampaignServices005!.Wallpapers[0]);
        Assert.True(store.Save("locked.json", session).Success);
        var locked = store.Load("locked.json", session);
        Assert.True(locked.Success, locked.Reason);
        Assert.Equal(session.GameState.CampaignServices005!.Walda, locked.Candidate!.GameState.CampaignServices005!.Walda);
        var lockedMenu = locked.Candidate.Events!.Menus001!;
        Assert.False(lockedMenu.Execute("walda-locked", "StorageMenu"));
        foreach (var command in new[] { Confirm, Up, Confirm, Down, Confirm })
            Assert.True(lockedMenu.Handle(lockedMenu.Snapshot.Revision, command));
        Assert.DoesNotContain("FRIENDS", lockedMenu.Snapshot.Storage!.BoxOptions!.Entries);
        Assert.Equal(WaldaWallpaper005.Friends, lockedMenu.Snapshot.Storage!.Wallpaper);
    }

    private static TraversalSession AtWaldasHouse()
    {
        var original = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(original);
        var content = LegalNewGameTests.Content();
        string root = Path.Combine(AppContext.BaseDirectory, "WaldaCorpus");
        var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(root, "Map.json")))!);
        var events = JsonSerializer.Deserialize<SourceEventBundle>(
            File.ReadAllText(Path.Combine(root, "Events.json")), EventContentCatalog.JsonOptions)!;
        var shell = new TraversalSession(new WorldMapCatalogue(content.Maps.Maps.Append(map)), House, 7, 5, Facing.Right,
            eventContent: new(events, movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true),
            options: new(TextSpeed.Instant));
        var world = shell.CaptureGameSave();
        var prior = original.CaptureGameSave();
        return shell.CreateGameSaveCandidate(prior with
        {
            World = world.World with
            {
                PlayerName = prior.World.PlayerName, PlayerGender = prior.World.PlayerGender,
                InteriorWarpsEnabled = true
            },
            Actors = world.Actors
        }, original.GameState.PlayerIdentity, original.CaptureCampaignState(), original.CaptureCampaignServices005());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("range")]
    [InlineData("trainer")]
    public void InvalidWaldaExtensionFailsBeforeChangingLiveOwners(string mutation)
    {
        var session = AtWaldasHouse();
        var services = session.GameState.CampaignServices005!;
        services.Walda = Expected;
        var random = session.GameState.RandomState;
        var root = JsonNode.Parse(GameSaveIdentityCodec001.Encode(session))!.AsObject();
        var payload = root["state"]!;
        var walda = payload["services"]!["walda"]!;
        if (mutation == "missing") payload["services"]!.AsObject().Remove("walda");
        else if (mutation == "range") walda["pattern"] = 16;
        else payload["playerIdentity"]!["originalTrainerId"] = 3863703231u;
        root["integritySha256"] = Convert.ToHexString(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(payload, GameSaveJson.Options)));
        string directory = Path.Combine(Path.GetTempPath(), "Walda005-invalid", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "corrupt.json"), root.ToJsonString(GameSaveJson.Options));
        var result = new GameSaveStore(directory).Load("corrupt.json", session);
        Assert.False(result.Success);
        Assert.Null(result.Candidate);
        Assert.Same(services, session.GameState.CampaignServices005);
        Assert.Equal(Expected, services.Walda);
        Assert.Equal(random, session.GameState.RandomState);
    }

    private static void Speak(TraversalSession session, string? phrase, string expectedTextId)
    {
        var events = session.Events!;
        var opened = events.Interact(false);
        Assert.True(opened.Accepted, opened.Reason);
        bool submitted = false;
        bool expected = false;
        for (int tick = 0; events.IsActive && tick < 1000; tick++)
        {
            if (events.Nickname is { } naming && !submitted)
            {
                Assert.True(naming.Editor005.IsWaldaPhrase);
                while (naming.Editor005.Text.Length > 0) naming.Editor005.Delete();
                foreach (char letter in phrase ?? "") Assert.True(naming.Editor005.Type(letter));
                naming.Editor005.Submit();
                Assert.True(events.SubmitNickname(naming.ExecutionId, naming.Editor005.Result));
                submitted = true;
            }
            else if (events.Choice is { } choice)
                Assert.True(events.SelectChoice(choice.ExecutionId, choice.Revision, true).Accepted);
            else if (events.Snapshot.Dialogue is { } dialogue)
            {
                expected |= dialogue.MessageId.EndsWith(expectedTextId, StringComparison.Ordinal);
                var result = events.Confirm(dialogue.ExecutionId, dialogue.Revision);
                Assert.True(result.Accepted, result.Reason);
            }
            session.Tick(null);
        }
        session.Tick(null);
        Assert.False(events.IsActive, events.Snapshot.LastResult);
        Assert.Equal("EventCompleted", events.Snapshot.LastResult);
        Assert.True(submitted);
        Assert.True(expected);
    }

    private static void ApplyFriends(TraversalSession session)
    {
        var menu = session.Events!.Menus001!;
        Assert.False(menu.Execute("walda-pc-test", "StorageMenu"));
        void Press(CampaignMenuCommand001 command = Confirm) => Assert.True(menu.Handle(menu.Snapshot.Revision, command));
        Press(); Press(Up); Press(); Press(Down); Press();
        Assert.Contains("FRIENDS", menu.Snapshot.Storage!.BoxOptions!.Entries);
        Press(Up); Press();
        Assert.Equal(0, menu.Snapshot.Storage!.Wallpaper);
        for (int frame = 0; frame < 33; frame++) menu.TickSourceUi005();
        Assert.Equal(16, menu.Snapshot.Storage!.WallpaperFade);
        Assert.Equal(WaldaWallpaper005.Friends, menu.Snapshot.Storage!.Wallpaper);
        for (int frame = 0; frame < 33; frame++) menu.TickSourceUi005();
        Assert.Equal(0, menu.Snapshot.Storage!.WallpaperFade);
        Assert.Equal(Expected, menu.Snapshot.Storage!.FriendsWallpaper);
        Press(Cancel); Press(Cancel); Press(Cancel);
        Assert.True(menu.Execute("walda-pc-test", "StorageMenu"));
    }
}
