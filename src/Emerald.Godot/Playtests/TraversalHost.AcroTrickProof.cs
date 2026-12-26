using Emerald.Application;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveAcroTerrain(bool reload)
    {
        const string rails = "MAP_ACRO_RAILS";
        const string slope = "MAP_ACRO_SLOPE";
        if (!reload)
        {
            if (_session.WorldSnapshot.Position != new MapPosition(rails, 5, 6))
                throw new InvalidOperationException("Start at the north end of the Acro rails.");
            if (_session.GameState.Inventory.Count(ItemCatalog.AcroBike) == 0)
                _session.AddDeveloperBagItem(ItemCatalog.AcroBike, 1);
            if (!_session.TryToggleBike(ItemCatalog.AcroBike))
                throw new InvalidOperationException("Mount the Acro Bike before approaching the rail.");

            HoldAcroButton(true);
            Inject(nameof(Facing.Down));
            try
            {
                await WaitForge(() => _session.AcroPhase == AcroWheeliePhase.Rising && _session.IsBikingStep,
                    "raise the front wheel in motion");
                await WaitForge(() => _session.AcroPhase == AcroWheeliePhase.Raised && _session.IsBikingStep,
                    "ride the continuous rail on the back wheel");
                await CaptureForgeViewport("acro-rail-wheelie");
                HoldAcroButton(false);
                await WaitForge(() => _session.AcroPhase == AcroWheeliePhase.Lowering && _session.IsBikingStep,
                    "lower the front wheel in motion");
                await WaitForge(() => _session.Snapshot.Y == 10, "reach the broken section");
            }
            finally
            {
                Inject(null);
                HoldAcroButton(false);
            }
            await WaitForge(() => _session.SaveBlockedReason is null, "stop at the rail end");
            await ForgeCollision(nameof(Facing.Down), "UnsupportedMode");
            int before = _session.Snapshot.CompletedSteps;
            int cues = CountHops();
            for (int x = 6; x <= 9; x++)
            {
                HoldAcroButton(true);
                Inject(nameof(Facing.Right));
                try
                {
                    await WaitForge(() => _session.Snapshot.Phase == "AcroSideHop", "jump across the rail gap");
                }
                finally
                {
                    Inject(null);
                    HoldAcroButton(false);
                }
                if (x == 7)
                {
                    await WaitForge(() => _session.Snapshot.RemainingTicks <= 9, "reach the top of the jump");
                    await CaptureForgeViewport("acro-isolated-rail");
                }
                await WaitForge(() => _session.SaveBlockedReason is null, "land on the next rail");
                if (_session.WorldSnapshot.Position != new MapPosition(rails, (ushort)x, 10) ||
                    _session.Snapshot.Facing != Facing.Down || _session.Snapshot.Elevation != 4 ||
                    _session.TryToggleBike(ItemCatalog.AcroBike))
                    throw new InvalidOperationException("A side hop lost its rail, facing, height or bicycle.");
            }
            if (_session.Snapshot.CompletedSteps != before + 4 || CountHops() != cues + 4)
                throw new InvalidOperationException("Each rail jump must count and sound exactly once.");
            await ForgeStep(Facing.Down);
            if (_session.WorldSnapshot.Position != new MapPosition(rails, 9, 11))
                throw new InvalidOperationException("Riding did not resume on the far rail.");

            _session.ApplyForgeSpawn(new(slope, 22, 24));
            await ForgeCollision(nameof(Facing.Up), "Directional");
            await ClimbTo(22, "acro-climb");
            await SaveForgeCampaignProof();
        }

        if (_session.WorldSnapshot.Position != new MapPosition(slope, 22, 22) || _session.Snapshot.Elevation != 5 ||
            _session.MountedBike != NativeBikeKind.Acro || !_session.AcroWheelie || _session.AcroHopping ||
            _session.TryToggleBike(ItemCatalog.AcroBike))
            throw new InvalidOperationException("Only the mount and the forced slope pose should persist.");
        if (reload)
        {
            await CaptureForgeViewport("acro-slope-reload");
            await ClimbTo(20, "acro-crest");
            await WaitForge(() => !_session.AcroWheelie, "lower the front wheel on level ground");
            if (!_session.TryToggleBike(ItemCatalog.AcroBike))
                throw new InvalidOperationException("Could not dismount above the slope.");
            await ForgeStep(Facing.Up);
            if (_session.WorldSnapshot.Position != new MapPosition(slope, 22, 19))
                throw new InvalidOperationException("Walking did not resume above the slope.");
        }

        int CountHops() => _session.Events!.Sounds!.Requests.Count(cue => cue.Identity == "SE_BIKE_HOP");

        async Task ClimbTo(int y, string capture)
        {
            HoldAcroButton(true);
            try
            {
                await WaitForge(() => _session.Snapshot.Phase == "AcroStandingHop", "begin hopping in place");
                Inject(nameof(Facing.Up));
                await WaitForge(() => _session.Snapshot.Y == y && _session.AcroHopping,
                    "climb with the Acro Bike");
                await CaptureForgeViewport(capture);
            }
            finally
            {
                Inject(null);
                HoldAcroButton(false);
            }
            await WaitForge(() => !_session.AcroHopping && _session.SaveBlockedReason is null, "land on the slope");
        }
    }

    private void HoldAcroButton(bool pressed)
    {
        var b = ProductControls.Physical(_productBindings, Key.X);
        using var input = new InputEventKey { Keycode = b, PhysicalKeycode = b, Pressed = pressed };
        Input.ParseInputEvent(input);
        Input.FlushBufferedEvents();
    }

    private async Task ProveAcroTricks()
    {
        const string route = "MAP_ROUTE110";
        // El tramo plano junto al enlace con Ruta 103 queda fuera de la visión de los entrenadores.
        var start = new MapPosition(route, 2, 70);
        var sideLanding = new MapPosition(route, 3, 70);
        await PositionOfflineInteriorFixture(start);
        _overworldOwner!.EnableDeveloperAccess();
        try
        {
            if (_session.GameState.Inventory.Count(ItemCatalog.AcroBike) == 0)
                _session.AddDeveloperBagItem(ItemCatalog.AcroBike, 1);
        }
        finally { _overworldOwner.DisableDeveloperAccess(); }

        if (_session.MountedBike != NativeBikeKind.Acro && !_session.TryToggleBike(ItemCatalog.AcroBike))
            throw new InvalidOperationException("The Acro Bike could not mount on Route 110.");
        if (_session.MountedBike != NativeBikeKind.Acro || _session.Snapshot.Facing != Facing.Down)
            throw new InvalidOperationException("The Route 110 starting pose was not established.");

        int before = _session.Snapshot.CompletedSteps;
        await ShowTrick(Facing.Right, "AcroSideHop", "dynamo-acro-side-hop");
        if (_session.WorldSnapshot.Position != sideLanding || _session.Snapshot.Facing != Facing.Down ||
            _session.Snapshot.CompletedSteps != before + 1)
            throw new InvalidOperationException("The side hop did not land one tile away without turning.");

        await ShowTrick(Facing.Up, "AcroTurnJump", "dynamo-acro-turn-jump");
        if (_session.WorldSnapshot.Position != sideLanding || _session.Snapshot.Facing != Facing.Up ||
            _session.Snapshot.CompletedSteps != before + 1)
            throw new InvalidOperationException("The turn jump moved the rider or did not turn them around.");

        await ForgeStep(Facing.Up);
        if (_session.WorldSnapshot.Position != new MapPosition(route, 3, 69) ||
            _session.Snapshot.CompletedSteps != before + 2)
            throw new InvalidOperationException("Ordinary riding did not resume after the tricks.");

        async Task ShowTrick(Facing direction, string phase, string screenshot)
        {
            HoldAcroButton(true);
            Inject(direction.ToString());
            try
            {
                await WaitForge(() => _session.Snapshot.Phase == phase, "start " + phase);
            }
            finally
            {
                Inject(null);
                HoldAcroButton(false);
            }

            await WaitForge(() => _session.Snapshot.Phase == phase &&
                _session.Snapshot.RemainingTicks <= _session.Snapshot.DurationTicks / 2, "show " + phase + " in the air");
            await CaptureForgeViewport(screenshot);
            await WaitForge(() => _session.SaveBlockedReason is null, "land and restore field control");
        }

    }
}
