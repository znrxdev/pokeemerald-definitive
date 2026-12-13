using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private const string OldaleTown = "MAP_OLDALE_TOWN";
    private const string OldaleMart = "MAP_OLDALE_TOWN_MART";

    private async Task ProveOldale(string mode)
    {
        var town = _session.Catalogue.Find(OldaleTown)!;
        if (town.AdaptedByPackage != "campaign-oldaletown" ||
            _session.Catalogue.Maps.Count(map => map.AdaptedByPackage == town.AdaptedByPackage) != 5)
            throw new InvalidOperationException("Expected the complete Oldale campaign package.");

        if (mode == "oldale-reload")
        {
            if (_session.Snapshot.Map != OldaleMart)
                throw new InvalidOperationException("The Oldale save did not restore the original shop ID.");
            await TakeOldaleDoor(OldaleTown);
        }
        else if (_forgeLaunch is null)
        {
            await TakeOldaleDoor("MAP_LITTLEROOT_TOWN");
            await VisitOldaleMap("MAP_ROUTE101", 11, 0, Facing.Up);
            await VisitOldaleMap(OldaleTown, 10, 0, Facing.Up);
        }

        // Studio abre el punto de aparición del mapa. El jugador llega andando hasta la conversación.
        await WalkOldale(14, 11);
        await ForgeStep(Facing.Right);
        if (_session.Snapshot is not { Map: OldaleTown, X: 15, Y: 11 } ||
            _session.SourceMapMusic005 != "MUS_OLDALE" ||
            !_session.Actors.Any(actor => actor.LocalId == "LOCALID_1" && actor.X == 16 && actor.Y == 11))
            throw new InvalidOperationException($"The registered town, music or actor changed: {_session.Snapshot}.");
        string text = mode == "oldale-edited" || mode == "oldale-reload" && _forgeLaunch is not null
            ? "I saved my progress here in OLDALE TOWN."
            : @"I want to take a rest, so I'm saving my\nprogress.";
        await ForgeDialogue(text, mode + "-girl");
        await ForgeStep(Facing.Left);

        if (mode != "oldale-reload")
        {
            await TakeOldaleDoor(OldaleMart);
            await WalkOldale(1, 5);
            Inject(nameof(Facing.Up));
            await WaitForge(() => _session.Snapshot is { Facing: Facing.Up, Phase: "Blocked" }, "face the counter");
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle at the counter");
            TrainerProofKey(Key.Z);
            var events = _session.Events!;
            await WaitForge(() => events.Snapshot.Dialogue is { TextComplete: true }, "meet the clerk through the counter", 500);
            await CaptureForgeViewport(mode + "-clerk");
            for (int i = 0; i < 300 && !events.Menus001!.IsOpen; i++)
            {
                if (i % 8 == 0 && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            if (!events.Menus001!.IsOpen)
                throw new InvalidOperationException($"Oldale clerk did not open the shop: {events.Snapshot.LastResult}.");
            await CaptureForgeViewport(mode + "-mart");
            TrainerProofKey(Key.X);
            for (int i = 0; i < 450 && _session.SaveBlockedReason is not null; i++)
            {
                if (i % 8 == 0 && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            }
            await WaitForge(() => _session.SaveBlockedReason is null, "return control after closing the shop");
            await SaveForgeCampaignProof(overwrite: _forgeLaunch is null);
        }

        _contentReview?.Report();
        GD.Print($"OLDALE_PASS {mode} map={_session.Snapshot.Map} source={(_forgeLaunch is null ? "campaign" : "Forge")}");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }

    // Las salidas de tienda se pisan en una dirección concreta. El trazador de campaña
    // conoce estas flechas y evita los actores en su posición actual, aunque estén paseando.
    private async Task WalkOldale(int x, int y)
    {
        for (int step = 0; step < 60; step++)
        {
            if (_session.Snapshot.X == x && _session.Snapshot.Y == y)
                return;
            var direction = StoryReplay066.Toward(_session, x, y)
                ?? throw new InvalidOperationException($"No direction towards ({x},{y}).");
            await ForgeStep(direction);
        }
        throw new InvalidOperationException($"Could not reach ({x},{y}) from {_session.Snapshot}.");
    }

    private Task TakeOldaleDoor(string destination)
    {
        var map = _session.Catalogue.Find(_session.Snapshot.Map)!;
        var door = map.Warps.First(warp => warp.DestinationMap == destination);
        return VisitOldaleMap(destination, door.X, door.Y);
    }

    // El recorrido parte del guardado real del rescate. Los encuentros de la ruta siguen activos.
    private async Task VisitOldaleMap(string destination, int x, int y, Facing? crossing = null)
    {
        var events = _session.Events!;
        for (int frame = 0; frame < 4000; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var view = _session.Snapshot;
            if (view.Map == destination)
            {
                Inject(null);
                await WaitForge(() => _session.SaveBlockedReason is null, "finish entering " + destination, 450);
                return;
            }
            if (_battleVisual003.Busy || _session.WildMenu is not null)
            {
                Inject(null);
                if (frame % 8 != 0)
                    continue;
                if (_battleVisual003.WaitingForConfirmation)
                    TrainerProofKey(Key.Z);
                else if (!_battleVisual003.Busy && _session.WildMenu is { } wild)
                {
                    var battle = wild.Snapshot;
                    TrainerProofKey(battle.Phase == "Actions" && battle.ActionSelection != 3
                        ? battle.ActionSelection < 2 ? Key.Down : Key.Right : Key.Z);
                }
                continue;
            }
            if (events.IsActive || events.RequiresNeutralInput || _session.WildRequiresNeutralInput ||
                _session.Lifecycle?.InputLocked == true || _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput)
            {
                Inject(null);
                if (frame % 8 == 0 && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
                continue;
            }
            if (view.RemainingTicks == 0)
            {
                var direction = view.X == x && view.Y == y && crossing is not null
                    ? crossing : StoryReplay066.Toward(_session, x, y);
                Inject(direction?.ToString());
            }
        }
        throw new InvalidOperationException($"Could not enter {destination}: {_session.Snapshot}, {events.Snapshot.LastResult}.");
    }
}
