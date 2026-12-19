using System.Text.Json;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class OpeningVigoroth008Tests
{
    [Theory]
    [InlineData("MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F", 5, 5, Facing.Left, 1, "Fugiiiiih!")]
    [InlineData("MAP_LITTLEROOT_TOWN_BRENDANS_HOUSE_1F", 1, 4, Facing.Up, 2, "Huggoh, uggo uggo…")]
    [InlineData("MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F", 5, 5, Facing.Right, 1, "Fugiiiiih!")]
    [InlineData("MAP_LITTLEROOT_TOWN_MAYS_HOUSE_1F", 9, 4, Facing.Up, 2, "Huggoh, uggo uggo…")]
    public void OriginalVigorothLocksUntilEffectsAndCryAreReleased(
        string map, int x, int y, Facing facing, int version, string expectedText)
    {
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(File.ReadAllText(
            Path.Combine(LegalNewGameTests.Root, "Events/opening-vigoroth008.json")), EventContentCatalog.JsonOptions)!;
        var content = new EventContentCatalog(bundle, movementEnabled: true, sourceObjectsEnabled: true, sceneServicesEnabled: true);
        string script = $"PlayersHouse_1F_EventScript_Vigoroth{version}";
        Assert.Equal(new[] { EventOpCode.LockAll, EventOpCode.FacePlayer, EventOpCode.WaitSe, EventOpCode.PlayMonCry,
            EventOpCode.Message, EventOpCode.WaitMonCry, EventOpCode.ReleaseAll, EventOpCode.End },
            content.GetExecutable(script).Operations.Select(op => op.Code));
        var session = new TraversalSession(LegalNewGameTests.Content().Maps, map, (ushort)x, (ushort)y,
            facing, eventContent: content);
        var events = session.Events!;
        var sounds = events.Sounds!;
        var playback = new SourceSoundPlayback(EffectsBusy: true, CryBusy: true);
        sounds.ReadPlayback = () => playback;
        var random = session.GameState.RandomState;

        Assert.True(EventProductCommands.Activate(session).Accepted);
        Assert.Equal(script, events.Snapshot.EventId);
        Assert.Equal("SE_SELECT", Assert.Single(sounds.Requests).Identity);
        session.Tick(null);
        Assert.Equal(WorldEventPhase.SuspendedForSound.ToString(), events.Snapshot.Phase);
        Assert.True(events.Snapshot.InputLocked);
        Assert.Single(sounds.Requests);
        Assert.Null(events.Snapshot.Dialogue);

        playback = playback with { EffectsBusy = false };
        session.Tick(null);
        Assert.Single(sounds.Requests);
        session.Tick(null);
        Assert.Equal(expectedText, content.Dialogue(events.Snapshot.Dialogue!.MessageId).RawText);
        Assert.Equal(new[] { "SE_SELECT", "CRY_VIGOROTH" }, sounds.Requests.Select(request => request.Identity));
        for (int i = 0; i < 120 && events.Snapshot.Phase != WorldEventPhase.SuspendedForSound.ToString(); i++)
        {
            session.Tick(null);
            if (events.Snapshot.Dialogue is not null) EventProductCommands.Activate(session);
        }
        Assert.NotNull(events.Snapshot.Dialogue);
        Assert.True(events.Snapshot.InputLocked);
        Assert.Equal(WorldEventPhase.SuspendedForSound.ToString(), events.Snapshot.Phase);
        Assert.False(EventProductCommands.Activate(session).Accepted);
        session.Tick(null);
        Assert.True(events.IsActive);

        playback = playback with { CryBusy = false };
        session.Tick(null);
        Assert.True(events.IsActive);
        session.Tick(null);
        Assert.False(events.IsActive);
        Assert.Null(events.Snapshot.Dialogue);
        Assert.Equal("EventCompleted", events.Snapshot.LastResult);
        Assert.Equal(1, events.Snapshot.ReleaseCount);
        Assert.Single(sounds.Requests, request => request.Kind == "CRY");
        Assert.Equal(random, session.GameState.RandomState);
    }

    [Theory]
    [InlineData("WINGULL", 278)]
    [InlineData("PIKACHU", 25)]
    [InlineData("ZIGZAGOON", 263)]
    [InlineData("SKITTY", 300)]
    public void FieldCryPreservesSpeciesAndRejectsUnsupportedModes(string name, int number)
    {
        var sounds = new SourceSoundService { ReadPlayback = () => default };
        sounds.PlayCry("owner", "SPECIES_" + name, "CRY_MODE_NORMAL");
        var cry = Assert.Single(sounds.Requests);
        Assert.Equal("CRY_" + name, cry.Identity);
        Assert.Equal(number, SourceSoundService.NormalCryNumber(cry.Identity));
        Assert.Throws<NotSupportedException>(() => sounds.PlayCry("other", "SPECIES_" + name, "CRY_MODE_FAINT"));
        Assert.Throws<NotSupportedException>(() => sounds.PlayCry("other", "SPECIES_UNKNOWN", "CRY_MODE_NORMAL"));
        Assert.Same(cry, sounds.CryRequest);
        sounds.CancelCry("owner");
        Assert.Null(sounds.CryRequest);
    }

    [Fact]
    public void SoundWithoutPlaybackOrWithUnsupportedCryFailsExplicitly()
    {
        var sounds = new SourceSoundService();
        Assert.Throws<NotSupportedException>(() => sounds.Playback());
        Assert.Throws<NotSupportedException>(() => sounds.PlayCry("script", "SPECIES_VIGOROTH", "CRY_MODE_NORMAL"));
        sounds.ReadPlayback = () => default;
        Assert.Throws<NotSupportedException>(() => sounds.PlayCry("script", "SPECIES_VIGOROTH", "CRY_MODE_FAINT"));
        Assert.Empty(sounds.Requests);
        sounds.PlayCry("script", "SPECIES_VIGOROTH", "CRY_MODE_NORMAL");
        sounds.CancelCry("other");
        Assert.NotNull(sounds.CryRequest);
        sounds.CancelCry("script");
        Assert.Null(sounds.CryRequest);
    }
}
