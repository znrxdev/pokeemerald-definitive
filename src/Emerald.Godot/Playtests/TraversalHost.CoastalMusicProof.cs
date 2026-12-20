using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveCoastalMusic()
    {
        const string town = "MAP_DEWFORD_TOWN";
        const string house = "MAP_ROUTE104_MR_BRINEYS_HOUSE";
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        // Only this private fixture prepares the letter. The trip itself is driven by the normal dialogue.
        var inventory = _session.GameState.Inventory;
        if (inventory.Count(ItemId.Letter) == 0 && !inventory.TryAdd(ItemId.Letter, 1))
            throw new InvalidOperationException("No room for the private voyage fixture.");
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(new(town, 11, 9)); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await WaitForge(() => _sourceSounds?.IsLoopingMusicPlaying("MUS_DEWFORD") == true,
            "hear the configured town loop");
        await ForgeCollision(nameof(Facing.Right), "Object");
        TrainerProofKey(Key.Z);
        await ObserveMusicScene("MUS_SAILING", "sailing-return");
        if (_session.WorldSnapshot.Position.Map != house)
            throw new InvalidOperationException("The homeward voyage did not arrive in Briney's house.");
        await WaitForge(() => _sourceSounds?.IsLoopingMusicPlaying("MUS_PETALBURG") == true,
            "restore the destination music after the homeward voyage");

        await ForgeCollision(nameof(Facing.Up), "Object");
        TrainerProofKey(Key.Z);
        await ObserveMusicScene("MUS_SAILING", "sailing-dewford");
        if (_session.WorldSnapshot.Position.Map != town)
            throw new InvalidOperationException("The outward voyage did not arrive in Dewford.");
        await WaitForge(() => _sourceSounds?.IsLoopingMusicPlaying("MUS_DEWFORD") == true,
            "restore the destination music in Dewford");
    }

    private async Task ProveAquaMusic()
    {
        const string city = "MAP_RUSTBORO_CITY";
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        if (_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_RUSTBORO_CITY_STATE") != 1)
            throw new InvalidOperationException("Use the isolated post-first-badge theft fixture.");
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(new(city, 22, 20)); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        Inject(nameof(Facing.Right));
        await WaitForge(() => _session.Events?.IsActive == true, "activate the theft in Rustboro");
        Inject(null);
        await ObserveMusicScene("MUS_ENCOUNTER_AQUA", "aqua-intro");
        await WaitForge(() => _sourceSounds?.IsLoopingMusicPlaying("MUS_RUSTBORO") == true,
            "restore Rustboro music after the theft");
        if (_session.WorldSnapshot.Vars.GetValueOrDefault("VAR_RUSTBORO_CITY_STATE") != 2)
            throw new InvalidOperationException("The theft scene did not advance the actual campaign.");
    }

    private async Task ObserveMusicScene(string track, string evidence)
    {
        var events = _session.Events!;
        bool observed = false;
        bool started = false;
        for (int frame = 0; frame < 6000; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            started |= events.IsActive;
            if (!observed && _sourceSounds?.IsLoopingMusicPlaying(track) == true)
            {
                observed = true;
                await CaptureForgeViewport(evidence);
            }
            if (started && _session.SaveBlockedReason is null)
            {
                if (!observed || events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                    throw new InvalidOperationException($"The sequence did not complete with {track}: {events.Snapshot.LastResult}.");
                return;
            }
            if (frame % 12 == 0 && (events.AuthoredChoice is not null ||
                events.Snapshot.Dialogue is { TextComplete: true } && events.CanConfirmDialogue))
                TrainerProofKey(Key.Z);
        }
        throw new InvalidOperationException($"Timed out while checking {track}: {events.Snapshot.LastResult}.");
    }
}
