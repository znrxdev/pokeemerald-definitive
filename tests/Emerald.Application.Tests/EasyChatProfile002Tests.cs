using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Emerald.Core;
using Emerald.MapImport;
using Emerald.World;
using Xunit;
using static Emerald.Application.CampaignMenuCommand;

namespace Emerald.Application.Tests;

public sealed class EasyChatProfile002Tests
{
    private const string Center = "MAP_PETALBURG_CITY_POKEMON_CENTER_1F";
    private const string Used = "FLAG_SYS_CHAT_USED";
    private static readonly ushort[] Default = [2601, 4128, 526, 2611];

    private static EasyChatPhraseEditor Editor()
    {
        var editor = new EasyChatPhraseEditor("editor", EasyChatPurpose.Profile, Default,
            new(new HashSet<int>()));
        Settle(editor);
        return editor;
    }

    private static void Settle(EasyChatPhraseEditor editor)
    {
        for (int tick = 0; tick < 80 && editor.Snapshot.Motion != EasyChatMotion.None; tick++) editor.Tick();
        Assert.Equal(EasyChatMotion.None, editor.Snapshot.Motion);
    }

    private static void Press(EasyChatPhraseEditor editor, CampaignMenuCommand key)
    {
        Assert.True(editor.Input(key, true), key.ToString());
        editor.Input(key, false);
        Settle(editor);
    }

    [Fact]
    public void TrendEditorRequiresTwoWordsAndCancellationDoesNotPublish()
    {
        var editor = new EasyChatPhraseEditor("trend", EasyChatPurpose.DewfordTrend, [5120, 6656],
            new(new HashSet<int>()));
        Settle(editor);
        Press(editor, Confirm);
        Press(editor, Left);
        Press(editor, Down);
        Press(editor, Confirm);
        Press(editor, Cancel);
        Press(editor, Start);
        Assert.Equal(EasyChatPage.ExitPrompt, editor.Snapshot.Page);
        Press(editor, Up);
        Press(editor, Confirm);
        Assert.Equal(0, editor.Result);
    }

    [Fact]
    public void SourcePhraseDefaultsGlyphsAndSpacingAreLiteral()
    {
        var editor = Editor();
        Assert.Equal(Default, editor.Snapshot.Draft);
        Assert.Equal((0, 0, false), (editor.Snapshot.PhraseColumn, editor.Snapshot.PhraseRow, editor.Snapshot.Alphabet));
        Assert.Equal("I AM A\nPOKéMON FRIEND", EasyChatDisplayText.Profile(new(2601, 4128, 526, 2611)));
        Assert.Equal("I AM \nPOKéMON FRIEND", EasyChatDisplayText.Profile(new(2601, 65535, 526, 2611)));
        Assert.Equal("A\nPOKéMON FRIEND", EasyChatDisplayText.Profile(new(65535, 4128, 526, 2611)));
        Assert.Equal("???", EasyChatDisplayText.Word(65534));
        Assert.Equal("APPEAL", EasyChatDisplayText.Word(8704));
        Assert.Equal("\uE053RS", EasyChatDisplayText.Word(1113));
        Assert.Equal("\uE055\uE056\uE057\uE058\uE059", EasyChatDisplayText.Word(8722));
        Assert.Equal("------------", EasyChatDisplayText.Word(65535, showEmpty: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnchangedOrFullyEmptyDraftOffersExitWithoutPublication(bool deleteAll)
    {
        var editor = Editor();
        if (deleteAll)
        {
            Press(editor, Down);
            Press(editor, Down);
            Press(editor, Confirm);
            Assert.Equal(EasyChatPage.DeleteAllPrompt, editor.Snapshot.Page);
            Assert.False(editor.Snapshot.Yes);
            Press(editor, Cancel);
            Assert.Equal(Default, editor.Snapshot.Draft);
            Press(editor, Confirm);
            Press(editor, Up);
            Press(editor, Confirm);
            Assert.Equal(new ushort[] {65535,65535,65535,65535}, editor.Snapshot.Draft);
            Assert.Equal(EasyChatPage.Footer, editor.Snapshot.Page);
        }
        Press(editor, Start);
        Assert.Equal(EasyChatPage.ExitPrompt, editor.Snapshot.Page);
        Assert.False(editor.Snapshot.Yes);
        Press(editor, Up);
        Press(editor, Confirm);
        Assert.True(editor.Finished);
        Assert.Equal(0, editor.Result);
        Assert.Throws<InvalidOperationException>(() => editor.ConfirmedPhrase);
    }

    [Fact]
    public void DeleteStaysInTheKeyboardAndPartialConfirmationUsesTheOriginalSlots()
    {
        var editor = Editor();
        Press(editor, Confirm);
        Press(editor, Left);
        Press(editor, Down);
        Press(editor, Confirm);
        Assert.Equal(EasyChatPage.Keyboard, editor.Snapshot.Page);
        Assert.Equal(new ushort[] {65535,4128,526,2611}, editor.Snapshot.Draft);
        Press(editor, Cancel);
        Press(editor, Start);
        Assert.Equal(EasyChatPage.ConfirmPrompt, editor.Snapshot.Page);
        Assert.True(editor.Snapshot.Yes);
        Press(editor, Cancel);
        Assert.Equal(EasyChatPage.Phrase, editor.Snapshot.Page);
        Assert.Null(editor.Result);
        Press(editor, Start);
        Press(editor, Confirm);
        Assert.Equal(new ushort[] {65535,4128,526,2611}, editor.ConfirmedPhrase);
    }

    [Fact]
    public void GroupAndAlphabetControlsUseSourceOrderWithPagingAndNoEffectOnTheDraftUntilSelection()
    {
        var editor = Editor();
        Press(editor, Confirm);
        Assert.Equal("TRAINER", editor.Snapshot.Groups[0]);
        Press(editor, Select);
        Assert.True(editor.Snapshot.Alphabet);
        Press(editor, Confirm); // A
        Assert.All(editor.Snapshot.Words, word => Assert.StartsWith("A", word.Text));
        Press(editor, Cancel);
        Press(editor, Select);
        Press(editor, Confirm); // TRAINER
        Assert.Equal(new ushort[] {533,519,520,538,517,516,527,513,512}, editor.Snapshot.Words.Take(9).Select(word => word.Id));
        Assert.Equal(Default, editor.Snapshot.Draft);
        Press(editor, Select);
        Assert.Equal(4, editor.Snapshot.WordScroll);
        Press(editor, Start);
        Assert.Equal(0, editor.Snapshot.WordScroll);
        for (int i = 0; i < 4; i++) Press(editor, Down);
        Assert.Equal((1, 3), (editor.Snapshot.WordScroll, editor.Snapshot.Row));
        Press(editor, Confirm);
        Assert.Equal((ushort)512, editor.Snapshot.Draft[0]);
        Press(editor, Cancel);
        Press(editor, Up);
        Press(editor, Confirm);
        Assert.Equal(0, editor.Result);
    }

    private static TraversalSession AtProfile(bool used = false, bool legacyPreferences = false)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Petalburg002");
        var map = ImportedWorldAdapter.Adapt(JsonSerializer.Deserialize<ImportedMap>(
            File.ReadAllText(Path.Combine(directory, "Center.json")))!);
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(
            File.ReadAllText(Path.Combine(directory, "ProfileEvents.json")), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(bundle, movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        var baseGame = LegalNewGameTests.Content();
        var maps = new WorldMapCatalogue(baseGame.Maps.Maps.Append(map));
        var fresh = NewGameSessionFactory.Create(maps, content, new("HOENN", PlayerAvatar.Brendan),
            baseGame.Reset, [], baseGame.Doors, _ => new(true, "Component fixture"), new(TextSpeed.Instant), 1, new WorldClock(() => 0));
        LegalNewGameTests.SettleTruck(fresh);
        var room = new TraversalSession(maps, Center, 11, 3, Facing.Up, eventContent: content,
            gameState: ApplicationGameState.Empty(7), options: new(TextSpeed.Instant));
        var domain = fresh.CaptureGameSave();
        var atCenter = room.CaptureGameSave();
        // A position fixture with the real map/object definitions. Legal travel is tested separately in the host.
        domain = domain with
        {
            Actors = atCenter.Actors,
            World = domain.World with { Map = Center, X = 11, Y = 3, Elevation = 3, Facing = Facing.Up,
                DynamicObjects = atCenter.World.DynamicObjects, Metatiles = atCenter.World.Metatiles,
                Flags = used ? domain.World.Flags.Append(Used).ToArray() : domain.World.Flags }
        };
        return fresh.CreateGameSaveCandidate(domain, fresh.GameState.PlayerIdentity,
            services: fresh.CaptureCampaignServices(), acquisition: fresh.GameState.CampaignServices!.Acquisition!.Capture(),
            stacks: fresh.GameState.Inventory.StackSnapshot().ToArray(), campaignBerries: fresh.CaptureCampaignTimeline(),
            advanceBerryTime: false, pokedexPreferences: legacyPreferences ? null : fresh.GameState.PokedexPreferences);
    }

    private static void Advance(TraversalSession session, Func<bool> ready)
    {
        var events = session.Events!;
        for (int tick = 0; tick < 2500 && !ready(); tick++)
        {
            if (events.CanConfirmDialogue && events.Snapshot.Dialogue is { } text)
            {
                var acknowledged = events.Confirm(text.ExecutionId, text.Revision);
                Assert.True(acknowledged.Accepted, acknowledged.Reason);
            }
            session.Tick(null);
            Assert.False(events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal), events.Snapshot.LastResult);
        }
        Assert.True(ready(), events.Snapshot.LastResult + " " + events.Snapshot.Phase);
    }

    private static void Input(TraversalSession session, CampaignMenuCommand key)
    {
        var events = session.Events!;
        Assert.True(events.HandleEasyChat(events.Snapshot.ExecutionId!, key, true), key.ToString());
        events.HandleEasyChat(events.Snapshot.ExecutionId!, key, false);
    }

    private static void Open(TraversalSession session)
    {
        Assert.True(session.Interact().Accepted, session.Events!.Snapshot.LastResult);
        Advance(session, () => session.Events!.EasyChatChoice is not null);
        session.Tick(null);
        session.Tick(null);
    }

    private static void ReadyEditor(TraversalSession session) => Advance(session,
        () => session.Events!.EasyChatEditor is { Motion: EasyChatMotion.None });

    private static void End(TraversalSession session)
    {
        Advance(session, () => !session.Events!.IsActive);
        Assert.Equal("EventCompleted", session.Events!.Snapshot.LastResult);
        session.Tick(null);
        Assert.Null(session.SaveBlockedReason);
    }

    [Fact]
    public void SourceInfoLoopAndBDeclineKeepLegacySavesFreeOfSyntheticProfiles()
    {
        var session = AtProfile(legacyPreferences: true);
        var before = session.GameState.RandomState;
        Open(session);
        Input(session, Down);
        Input(session, Down);
        Input(session, Confirm);
        Advance(session, () => session.Events!.Snapshot.Dialogue?.MessageId == "ProfileMan_Text_EasyChatExplanation");
        Advance(session, () => session.Events!.EasyChatChoice is not null);
        session.Tick(null);
        session.Tick(null);
        Assert.Equal(0, session.Events!.EasyChatChoice!.Selection);
        Input(session, Cancel);
        End(session);
        Assert.DoesNotContain(Used, session.WorldSnapshot.Flags);
        Assert.Equal(before, session.GameState.RandomState);
        var decoded = GameSaveSerializer.Decode(GameSaveSerializer.Encode(session));
        Assert.NotNull(decoded.Campaign);
        Assert.Null(decoded.Campaign.EasyChatProfile);
        Assert.Null(decoded.Campaign.PokedexPreferences);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceProfileCommitsWithTheFlagAndPreservesOtherOwnersAcrossLoad(bool legacyPreferences)
    {
        var session = AtProfile(legacyPreferences: legacyPreferences);
        var before = session.CaptureGameSave();
        Open(session);
        Input(session, Confirm);
        ReadyEditor(session);
        Assert.Equal(Default, session.Events!.EasyChatEditor!.Draft);
        Assert.NotNull(session.SaveBlockedReason);
        Assert.Throws<InvalidOperationException>(() => GameSaveSerializer.Encode(session));
        Assert.False(session.Events.HandleEasyChat("stale-owner", Confirm, true));
        Input(session, Confirm);
        ReadyEditor(session);
        Input(session, Confirm);
        ReadyEditor(session);
        Input(session, Confirm);
        ReadyEditor(session);
        Input(session, Start);
        ReadyEditor(session);
        Input(session, Confirm);
        Advance(session, () => session.Events.Snapshot.Dialogue?.MessageId == "EasyChatPlayerProfile002");
        var display = session.Events.Snapshot.Dialogue!;
        Assert.Equal("BAG A\nPOKéMON FRIEND", display.Text);
        Assert.False(session.Events.CanConfirmDialogue);
        Assert.Equal("SourceAutoPrintingOwnsInput", session.Events.Confirm(display.ExecutionId, display.Revision).Reason);
        Advance(session, () => session.Events.Snapshot.Phase == "SuspendedForDelay");
        for (int tick = 0; tick < 79; tick++)
        {
            Assert.Equal("EasyChatPlayerProfile002", session.Events.Snapshot.Dialogue?.MessageId);
            session.Tick(null);
        }
        Advance(session, () => session.Events.Snapshot.Dialogue?.MessageId == "ProfileMan_Text_FantasticProfile");
        End(session);
        var profile = new EasyChatProfile(533, 4128, 526, 2611);
        Assert.Equal(profile, session.GameState.CampaignServices!.EasyChatProfile);
        Assert.Contains(Used, session.WorldSnapshot.Flags);
        var after = session.CaptureGameSave();
        Assert.Equal(before.WorldRandom, after.WorldRandom);
        Assert.Equal(before.Money, after.Money);
        Assert.Equal(before.Inventory.Items, after.Inventory.Items);
        Assert.Equal(before.Party, after.Party);
        string directory = Path.Combine(Path.GetTempPath(), "EasyChatProfile002", Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(directory);
        Assert.True(store.Save("profile.json", session).Success);
        var decoded = GameSaveSerializer.Decode(File.ReadAllBytes(Path.Combine(directory, "profile.json")));
        Assert.NotNull(decoded.Campaign);
        Assert.Equal(profile, decoded.Campaign.EasyChatProfile);
        Assert.Equal(session.GameState.PokedexPreferences, decoded.Campaign.PokedexPreferences);
        var loaded = store.Load("profile.json", AtProfile());
        Assert.True(loaded.Success, loaded.Reason);
        var copy = loaded.Candidate!;
        Assert.Equal(session.GameState.PlayerIdentity, copy.GameState.PlayerIdentity);
        Assert.Equal(after.WorldRandom, copy.CaptureGameSave().WorldRandom);
        Assert.Equal(profile, copy.GameState.CampaignServices!.EasyChatProfile);
        Open(copy);
        Assert.Equal("ProfileMan_Text_MayISeeYourNewProfile", copy.Events!.Snapshot.Dialogue?.MessageId);
        Input(copy, Confirm);
        ReadyEditor(copy);
        Assert.Equal(new ushort[] {533,4128,526,2611}, copy.Events.EasyChatEditor!.Draft);
        Input(copy, Cancel);
        ReadyEditor(copy);
        Input(copy, Up);
        Input(copy, Confirm);
        End(copy);
        Assert.Equal(profile, copy.GameState.CampaignServices.EasyChatProfile);
    }

    [Fact]
    public void LegacyFlagWithNoSavedWordsDoesNotAcquireAProfileWhenCancelled()
    {
        var session = AtProfile(used: true);
        Open(session);
        Assert.Equal("ProfileMan_Text_MayISeeYourNewProfile", session.Events!.Snapshot.Dialogue?.MessageId);
        Input(session, Confirm);
        ReadyEditor(session);
        Assert.Equal(new ushort[] {65535,65535,65535,65535}, session.Events.EasyChatEditor!.Draft);
        Input(session, Cancel);
        ReadyEditor(session);
        Input(session, Up);
        Input(session, Confirm);
        End(session);
        Assert.Contains(Used, session.WorldSnapshot.Flags);
        Assert.Null(GameSaveSerializer.Decode(GameSaveSerializer.Encode(session)).Campaign!.EasyChatProfile);
    }

    [Theory]
    [InlineData("wrong-digest")]
    [InlineData("unknown-word")]
    [InlineData("empty")]
    [InlineData("no-flag")]
    [InlineData("extra-slot")]
    public void SaveRejectsMalformedProfileBeforeReplacingTheCurrentOwners(string mutation)
    {
        var current = AtProfile();
        var before = GameSaveSerializer.Encode(current);
        var sender = AtProfile(used: true);
        sender.GameState.CampaignServices!.EasyChatProfile = new(533, 4128, 526, 2611);
        var root = JsonNode.Parse(HistoricalSaveFixtures.EncodeHistorical(sender))!;
        var state = root["state"]!;
        var words = state["profile"]!;
        switch (mutation)
        {
            case "unknown-word": words["first"] = 65534; break;
            case "empty": foreach (string slot in new[] {"first","second","third","fourth"}) words[slot] = 65535; break;
            case "no-flag":
                var flags = state["campaign"]!["domain"]!["world"]!["flags"]!.AsArray();
                flags.Remove(flags.Single(flag => flag!.GetValue<string>() == Used));
                break;
            case "extra-slot": words["fifth"] = 533; break;
        }
        root["integritySha256"] = mutation == "wrong-digest" ? new string('0', 64) :
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state, GameSaveJson.Options)));
        string directory = Path.Combine(Path.GetTempPath(), "BadEasyChat002", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "invalid.json"), root.ToJsonString(GameSaveJson.Options));
        var loaded = new GameSaveStore(directory).Load("invalid.json", current);
        Assert.False(loaded.Success, loaded.Reason);
        Assert.Null(loaded.Candidate);
        Assert.Equal(before, GameSaveSerializer.Encode(current));
    }
}
