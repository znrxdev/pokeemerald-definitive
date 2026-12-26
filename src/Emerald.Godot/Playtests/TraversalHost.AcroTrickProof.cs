using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Godot;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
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

        var b = ProductControls.Physical(_productBindings, Key.X);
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
            HoldB(true);
            Inject(direction.ToString());
            try
            {
                await WaitForge(() => _session.Snapshot.Phase == phase, "start " + phase);
            }
            finally
            {
                Inject(null);
                HoldB(false);
            }

            await WaitForge(() => _session.Snapshot.Phase == phase &&
                _session.Snapshot.RemainingTicks <= _session.Snapshot.DurationTicks / 2, "show " + phase + " in the air");
            await CaptureForgeViewport(screenshot);
            await WaitForge(() => _session.SaveBlockedReason is null, "land and restore field control");
        }

        void HoldB(bool pressed)
        {
            using var input = new InputEventKey { Keycode = b, PhysicalKeycode = b, Pressed = pressed };
            Input.ParseInputEvent(input);
            Input.FlushBufferedEvents();
        }
    }
}
