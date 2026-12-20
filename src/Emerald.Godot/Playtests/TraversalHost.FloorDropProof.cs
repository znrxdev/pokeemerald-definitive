using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveGraniteFloor(bool reload)
    {
        var upper = new MapPosition("MAP_GRANITE_CAVE_B1F", 1, 1);
        var landing = new MapPosition("MAP_GRANITE_CAVE_B2F", 2, 1);
        var saved = landing with { X = 3 };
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
        await ForgeStep(Facing.Right);
        if (_session.WorldSnapshot.Position != landing)
            throw new InvalidOperationException($"Unexpected floor-drop arrival {_session.WorldSnapshot.Position}.");
        await CaptureForgeViewport("granite-arrival");
        await ForgeStep(Facing.Right);
        if (_session.WorldSnapshot.Position != saved)
            throw new InvalidOperationException("Field input did not return after dropping.");
        await SaveForgeCampaignProof(overwrite: true);
    }
}
