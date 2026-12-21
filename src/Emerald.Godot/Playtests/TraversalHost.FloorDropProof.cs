using Emerald.Application;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveGraniteBicycle(bool reload)
    {
        const string upper = "MAP_GRANITE_CAVE_B1F";
        var start = new MapPosition(upper, 12, 1);
        var end = new MapPosition(upper, 1, 1);
        if (reload)
        {
            if (_session.WorldSnapshot.Position != end || _session.MountedBike != NativeBikeKind.Mach || _session.BikeSpeed != 0)
                throw new InvalidOperationException("Continue failed to restore the mounted Mach Bike at rest.");
            await CaptureForgeViewport("granite-bike-reloaded");
            return;
        }

        await PositionOfflineInteriorFixture(start);
        if (_session.TryToggleBike(ItemCatalog.MachBike))
            throw new InvalidOperationException("The preparation save unexpectedly had a Mach Bike.");
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.AddDeveloperBagItem(ItemCatalog.MachBike, 1); }
        finally { _overworldOwner.DisableDeveloperAccess(); }

        var menu = _session.Events!.Menus!;
        await OpenBikeAction();
        for (int i = 0; i < 4 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "REGISTER"; i++)
            TrainerProofKey(Key.Right);
        if (menu.Snapshot.Entries[menu.Snapshot.Selection] != "REGISTER")
            throw new InvalidOperationException("The bicycle has no BAG registration action.");
        TrainerProofKey(Key.Z);
        for (int i = 0; i < 5 && menu.IsOpen; i++) TrainerProofKey(Key.X);
        await WaitForge(() => !menu.IsOpen && _session.SaveBlockedReason is null, "close the bag after registering");
        TrainerProofKey(Key.Shift);
        await WaitForge(() => _session.MountedBike == NativeBikeKind.Mach, "mount with SELECT");
        TrainerProofKey(Key.Shift);
        await WaitForge(() => _session.MountedBike is null, "dismount with SELECT");
        await OpenBikeAction();
        await WaitForge(() => menu.Snapshot.Entries[menu.Snapshot.Selection] == "USE", "select USE in the bag");
        TrainerProofKey(Key.Z);
        await WaitForge(() => !menu.IsOpen && _session.MountedBike == NativeBikeKind.Mach, "mount from the bag");
        Inject(nameof(Facing.Left));
        await WaitForge(() => _session.BikeSpeed == 3 && _session.IsBikingStep,
            "accelerate the Mach Bike before the cracked floor");
        await CaptureForgeViewport("granite-bike-momentum");
        await WaitForge(() => _session.WorldSnapshot.Position == end, "cross the full fragile strip", frameLimit: 360);
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null && _session.BikeSpeed == 0,
            "settle at the solid landing");
        if (_session.WorldSnapshot.Position != end || _session.MountedBike != NativeBikeKind.Mach || _avatar.RegionRect.Size.X != 32)
            throw new InvalidOperationException("The rider or bicycle artwork did not survive the crossing.");
        await CaptureForgeViewport("granite-bike-crossed");
        await SaveForgeCampaignProof(overwrite: true);

        async Task OpenBikeAction()
        {
            TrainerProofKey(Key.Enter);
            await ChoosePokenavEntry(menu, "BAG");
            for (int i = 0; i < 5 && menu.Snapshot.Pocket != 4; i++) TrainerProofKey(Key.Right);
            string item = menu.Snapshot.Entries.First(label => label.Contains("Mach Bike", StringComparison.OrdinalIgnoreCase));
            await ChoosePokenavEntry(menu, item);
            await WaitForge(() => menu.Page == "BagAction", "open the bicycle actions");
        }
    }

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
