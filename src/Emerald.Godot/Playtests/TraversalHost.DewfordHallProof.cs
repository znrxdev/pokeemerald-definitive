using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDewfordHall()
    {
        const string town = "MAP_DEWFORD_TOWN";
        const string hall = "MAP_DEWFORD_TOWN_HALL";
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(new(town, 3, 4)); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await ForgeStep(Facing.Up);
        if (_session.WorldSnapshot.Position.Map != hall)
            throw new InvalidOperationException("The Hall door did not open.");
        await CaptureForgeViewport("dewford-hall-entry");
        await ForgeStep(Facing.Up);
        var map = _session.Catalogue.Find(hall)!;
        var bag = _session.GameState.Inventory;

        await Visit(4, 7, Facing.Up, "hall-girl");
        await Visit(1, 6, Facing.Up, "hall-woman");
        await WalkForgeRoute(map, 7, 2);
        await ForgeCollision(nameof(Facing.Up), "Terrain");
        await AcknowledgeDewfordInteriorInteraction("hall-painting");
        if (bag.Count(MachineCatalog.SludgeBombTm) != 0 ||
            _session.Actors.Any(actor => map.Objects.Any(o => o.LocalId == actor.LocalId &&
                o.GraphicsId == "OBJ_EVENT_GFX_MANIAC")))
            throw new InvalidOperationException("The later campaign reward was exposed during this milestone.");
        await WalkForgeRoute(map, 5, 7);
        await ForgeStep(Facing.Down);
        if (_session.WorldSnapshot.Position.Map == hall)
        {
            Inject(nameof(Facing.Down));
            await WaitForge(() => _session.WorldSnapshot.Position.Map == town, "exit using the Hall's directional portal");
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle outside the Hall");
        }
        if (_session.WorldSnapshot.Position.Map != town)
            throw new InvalidOperationException("The Hall exit did not return to Dewford.");

        async Task Visit(int x, int y, Facing facing, string evidence)
        {
            await WalkForgeRoute(map, x, y);
            await ForgeCollision(facing.ToString(), "Object");
            await AcknowledgeDewfordInteriorInteraction(evidence);
        }
    }

    private async Task AcknowledgeDewfordInteriorInteraction(string evidence)
    {
        var events = _session.Events!;
        TrainerProofKey(Key.Z);
        int count = 0;
        do
        {
            await WaitForge(() => events.Snapshot.Dialogue is not null || _session.SaveBlockedReason is null,
                "show " + evidence, frameLimit: 600);
            if (events.Snapshot.Dialogue is not { } dialogue) break;
            await AcknowledgeForgeDialogue(dialogue.RawText, evidence + "-" + count, settle: false);
            await WaitForge(() => events.Snapshot.Dialogue?.RawText != dialogue.RawText || _session.SaveBlockedReason is null,
                "dismiss " + evidence, frameLimit: 900);
            count++;
        } while (count < 24);
        if (count == 0 || count == 24 || events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
            throw new InvalidOperationException("Dewford interior interaction failed: " + events.Snapshot.LastResult);
        await WaitForge(() => _session.SaveBlockedReason is null, "finish " + evidence);
    }
}
