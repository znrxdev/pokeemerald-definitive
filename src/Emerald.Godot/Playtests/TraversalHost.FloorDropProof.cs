using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveGraniteFloor(bool reload)
    {
        var upper = new MapPosition("MAP_GRANITE_CAVE_B1F", 2, 6);
        var landing = new MapPosition("MAP_GRANITE_CAVE_B2F", 3, 6);
        var saved = landing with { X = 4 };
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        if (reload)
        {
            if (_session.WorldSnapshot.Position != saved)
                throw new InvalidOperationException("Continue did not restore the saved lower floor.");
            await ForgeStep(Facing.Left);
            if (_session.WorldSnapshot.Position != landing)
                throw new InvalidOperationException("Could not move on the lower floor after reloading.");
            await CaptureForgeViewport("granite-reloaded");
            return;
        }

        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(upper); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await WaitForge(() => _session.SaveBlockedReason is null, "settle B1F");
        if (_session.WorldSnapshot.Position != upper)
            throw new InvalidOperationException("Could not prepare the private upper-floor fixture.");

        await CaptureForgeViewport("granite-before");
        long before = _session.Snapshot.StepId;
        Inject(nameof(Facing.Right));
        await WaitForge(() => _session.Snapshot.StepId > before, "start the walk onto cracked ground");
        Inject(null);
        await WaitForge(() => _session.FloorDropPresentation is { Stage: FloorDropStage.Collapse, ElapsedTicks: >= 8 },
            "show the cracked floor opening");
        if (_session.WorldSnapshot.Position != (upper with { X = landing.X }) ||
            _floorDropEffect is not { Visible: true } || _avatar.RegionRect.Size.Y >= 32 ||
            _session.SaveBlockedReason is null)
            throw new InvalidOperationException("The opening did not hold the player on the upper floor.");
        await CaptureForgeViewport("granite-collapse");

        await WaitForge(() => _session.FloorDropPresentation is { Stage: FloorDropStage.Landing, ElapsedTicks: >= 9 },
            "show the player descending into B2F");
        if (_session.WorldSnapshot.Position != landing ||
            _avatar.Position.Y >= Pixel(landing.Map, landing.X, landing.Y).Y - 8 ||
            _session.SaveBlockedReason is null)
            throw new InvalidOperationException("The fall did not animate above its locked landing cell.");
        await CaptureForgeViewport("granite-falling");

        await WaitForge(() => _session.FloorDropPresentation is { Stage: FloorDropStage.Landing, ElapsedTicks: >= 17 },
            "show the landing impact");
        await CaptureForgeViewport("granite-impact");
        await WaitForge(() => _session.SaveBlockedReason is null, "restore the lower-floor controls");
        if (_floorDropEffect is { Visible: true })
            throw new InvalidOperationException("The effect remained visible after the fall.");
        if (_session.WorldSnapshot.Position != landing)
            throw new InvalidOperationException($"Unexpected floor-drop arrival {_session.WorldSnapshot.Position}.");
        await CaptureForgeViewport("granite-arrival");
        await ForgeStep(Facing.Right);
        if (_session.WorldSnapshot.Position != saved)
            throw new InvalidOperationException("Field input did not return after dropping.");
        await SaveForgeCampaignProof(overwrite: true);
    }
}
