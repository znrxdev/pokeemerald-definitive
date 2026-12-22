using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDynamoField(bool reload)
    {
        const string west = "MAP_ROUTE103";
        const string east = "MAP_ROUTE110";
        if (reload)
        {
            if (_session.WorldSnapshot.Position != new MapPosition(east, 0, 70) ||
                _session.MountedBike != Emerald.Content.NativeBikeKind.Acro || _session.AcroWheelie)
                throw new InvalidOperationException("The field save did not restore the expected settled rider.");
            await CaptureForgeViewport("dynamo-field-reloaded");
            return;
        }

        await PositionOfflineInteriorFixture(new(west, 21, 9));
        _overworldOwner!.EnableDeveloperAccess();
        try
        {
            _session.GrantDeveloperFieldBadge(5);
            _session.SetDeveloperLevel(_session.Party.ActiveSlot, 55);
            if (_session.GameState.Inventory.Count(ItemCatalog.AcroBike) == 0)
                _session.AddDeveloperBagItem(ItemCatalog.AcroBike, 1);
        }
        finally { _overworldOwner.DisableDeveloperAccess(); }

        _session.Party.UpdateSlot(_session.Party.ActiveSlot, member => member with
        {
            Moves = [new MoveState((int)MoveId.Surf, MoveCatalog.Get(MoveId.Surf).Pp, MoveCatalog.Get(MoveId.Surf).Pp)]
        });
        // Face the river without stepping into it.
        await ForgeCollision(nameof(Facing.Right), "Elevation");
        if (!_session.InspectSurf().Allowed)
            throw new InvalidOperationException(_session.InspectSurf().Reason);
        TrainerProofKey(Key.Z);
        // Source choices use their own input owner, including while the text is printing.
        for (int frame = 0; frame < 900 && (!_session.IsSurfing || _session.SaveBlockedReason is not null); frame++)
        {
            if (frame % 8 == 0 && (_session.Events!.Choice is not null || _session.Events.Snapshot.Dialogue is not null))
                TrainerProofKey(Key.Z);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        if (!_session.IsSurfing || _session.SaveBlockedReason is not null)
            throw new InvalidOperationException($"Surf did not mount. {_session.Events!.Snapshot}; {_session.SaveBlockedReason}");
        await CaptureForgeViewport("dynamo-surf");
        for (int step = 0; step < 27; step++) await MuseumStep(Facing.Right);
        if (_session.IsSurfing || _session.WorldSnapshot.Position != new MapPosition(west, 49, 9))
            throw new InvalidOperationException("Surf did not reach the opposite bank.");

        // Deliberately prepare the boundary after checking the river. This isolates
        // the reciprocal edge from unrelated trainers in the older campaign.
        await PositionOfflineInteriorFixture(new(west, 79, 10));
        await CrossInteriorPortal(Facing.Right, east);
        if (_session.WorldSnapshot.Position != new MapPosition(east, 0, 70))
            throw new InvalidOperationException("Route103 arrived at the wrong offset.");
        await CrossInteriorPortal(Facing.Left, west);
        await CrossInteriorPortal(Facing.Right, east);

        if (!_session.TryToggleBike(ItemCatalog.AcroBike))
            throw new InvalidOperationException("Acro Bike could not mount at the boundary.");
        var b = ProductControls.Physical(_productBindings, Key.X);
        Hold(true);
        try
        {
            await WaitForge(() => _session.AcroWheelie, "show Acro wheelie");
            await CaptureForgeViewport("dynamo-acro-wheelie");
            await WaitForge(() => _session.AcroHopping, "show Acro bunny hop");
            await CaptureForgeViewport("dynamo-acro-hop");
        }
        finally { Hold(false); }
        await WaitForge(() => !_session.AcroWheelie, "release B and return to resting pose");
        await SaveForgeCampaignProof(overwrite: true);

        void Hold(bool pressed)
        {
            using var key = new InputEventKey { Keycode = b, PhysicalKeycode = b, Pressed = pressed };
            Input.ParseInputEvent(key);
            Input.FlushBufferedEvents();
        }
    }
}
