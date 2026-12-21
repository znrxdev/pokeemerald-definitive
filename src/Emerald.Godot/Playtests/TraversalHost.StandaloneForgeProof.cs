using Emerald.Content;
using Emerald.World;
using Godot;
using File = System.IO.File;

public partial class TraversalHost
{
    private async Task ProveStandaloneForge()
    {
        var launch = _forgeLaunch ?? throw new InvalidOperationException("Missing native package launch.");
        var catalogue = _session.Catalogue;
        if (!launch.Standalone || _session.IsCampaign || _session.Party.Count != 0 || _session.PlayerGender != (int)launch.Avatar ||
            !catalogue.Maps.Select(map => map.Id).ToHashSet().SetEquals(launch.Package.Project.Maps.Select(map => map.Id)))
            throw new InvalidOperationException("The standalone session contains campaign state or the wrong avatar.");

        var origin = catalogue.Find(_session.Snapshot.Map)!;
        await CaptureForgeViewport("standalone-spawn");

        var authored = launch.Package.Project.Maps.Single(map => map.Id == origin.Id);
        var movingActor = authored.Actors.FirstOrDefault(actor => actor.Sprite is not null &&
            actor.Movement is { } movement && (movement.RangeX > 0 || movement.RangeY > 0) &&
            Math.Abs(actor.At.X - _session.Snapshot.X) <= 6 && Math.Abs(actor.At.Y - _session.Snapshot.Y) <= 4);
        if (movingActor is not null)
        {
            var sprite = _npcs[$"{origin.Id}:{movingActor.Id}"];
            await WaitForge(() => sprite.Visible && sprite.RegionRect.Position.X == 16,
                "show the first authored NPC walking pose", frameLimit: 360);
            await CaptureForgeViewport("standalone-npc-walk-a");
            await WaitForge(() => sprite.Visible && sprite.RegionRect.Position.X == 32,
                "show the second authored NPC walking pose", frameLimit: 360);
            await CaptureForgeViewport("standalone-npc-walk-b");
        }
        var directions = new[] { (Facing.Up, 0, -1), (Facing.Down, 0, 1), (Facing.Left, -1, 0), (Facing.Right, 1, 0) };
        var approaches = from actor in authored.Actors
                         where actor.Movement is null || actor.Movement is { RangeX: 0, RangeY: 0 }
                         where authored.Events.Any(entry => entry.Id == actor.Event && entry.Actions.Any(action => action is SayAction))
                         from direction in directions
                         let path = FindForgeRoute(origin, actor.At.X - direction.Item2, actor.At.Y - direction.Item3)
                         where path is not null
                         orderby path.Count
                         select (Direction: direction.Item1, Path: path);
        var approach = approaches.FirstOrDefault();
        if (approach.Path is not null)
        {
            foreach (var direction in approach.Path) await ForgeStep(direction);
            await ForgeCollision(approach.Direction.ToString(), "Object");
            TrainerProofKey(Key.Z);
            await WaitForge(() => _session.Events?.Snapshot.Dialogue is not null, "open native actor dialogue");
            await AcknowledgeForgeDialogue(_session.Events!.Snapshot.Dialogue!.RawText, "standalone-dialogue");
        }

        var solidApproaches = from cell in origin.Cells
                              where cell.Collision != 0 && cell.Behavior is < 0x38 or > 0x3B
                              from direction in directions
                              let x = cell.X - direction.Item2
                              let y = cell.Y - direction.Item3
                              where origin.Cell(x, y) is { Collision: 0 }
                              let route = FindForgeRoute(origin, x, y)
                              where route is not null
                              orderby route.Count
                              select (Direction: direction.Item1, Route: route);
        var solid = solidApproaches.FirstOrDefault();
        if (solid.Route is not null)
        {
            foreach (var direction in solid.Route) await ForgeStep(direction);
            await ForgeCollision(solid.Direction.ToString(), "Terrain");
            await CaptureForgeViewport("standalone-terrain-blocked");
        }

        var overhead = origin.Cells.Where(cell => cell.Collision == 0 && authored.Layers.Any(layer =>
                layer.Foreground && layer.Tiles[cell.Y * authored.Width + cell.X] is not null))
            .Select(cell => FindForgeRoute(origin, cell.X, cell.Y)).OfType<Stack<Facing>>()
            .OrderBy(route => route.Count).FirstOrDefault();
        if (overhead is not null)
        {
            foreach (var direction in overhead) await ForgeStep(direction);
            await CaptureForgeViewport("standalone-foreground");
        }

        var ledges = from cell in origin.Cells
                     from direction in directions
                     where TerrainRules.IsLedge(cell.Behavior, direction.Item1)
                     let landing = origin.Cell(cell.X + direction.Item2, cell.Y + direction.Item3)
                     where landing is { Collision: 0 }
                     let route = FindForgeRoute(origin, cell.X - direction.Item2, cell.Y - direction.Item3)
                     where route is not null
                     orderby route.Count
                     select (Direction: direction.Item1, Landing: landing!, Route: route);
        var ledge = ledges.FirstOrDefault();
        if (ledge.Route is not null)
        {
            foreach (var direction in ledge.Route) await ForgeStep(direction);
            await ForgeStep(ledge.Direction);
            if (_session.Snapshot.X != ledge.Landing.X || _session.Snapshot.Y != ledge.Landing.Y)
                throw new InvalidOperationException("The authored ledge did not land on its ordinary ground.");
            await CaptureForgeViewport("standalone-ledge-landing");
        }

        // Busca un borde conectado cuyo camino y cruce sean válidos desde la posición actual.
        var crossings = from connection in origin.Connections
                        let delta = directions.Single(direction => direction.Item1 == connection.Direction)
                        from cell in origin.Cells
                        let outsideX = cell.X + delta.Item2
                        let outsideY = cell.Y + delta.Item3
                        where origin.Cell(outsideX, outsideY) is null
                        let destination = WorldConnectionCoordinates.Resolve(catalogue, origin.Id, outsideX, outsideY)
                        where destination is { } point && point.Map == connection.DestinationMap
                        let arrival = catalogue.Find(destination!.Value.Map)!.Cell(destination.Value.X, destination.Value.Y)
                        where arrival is not null && AllowedForgeStep(cell, arrival, connection.Direction)
                        let route = FindForgeRoute(origin, cell.X, cell.Y)
                        where route is not null
                        orderby route.Count
                        select (connection, Route: route);
        var crossing = crossings.First();
        bool capturedWalk = false;
        foreach (var direction in crossing.Route)
        {
            if (capturedWalk) { await ForgeStep(direction); continue; }
            long before = _session.Snapshot.StepId;
            Inject(direction.ToString());
            await WaitForge(() => _session.Snapshot.StepId > before && _session.Snapshot.RemainingTicks > 0, "start walking animation");
            await CaptureForgeViewport("standalone-walking");
            if (launch.Package.Project.PlayerSprites is not null)
            {
                await WaitForge(() => _avatar.RegionRect.Position.X == 32 && _session.Snapshot.RemainingTicks > 0,
                    "display the second player walking pose");
                await CaptureForgeViewport("standalone-walking-b");
            }
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle animated step");
            capturedWalk = true;
        }
        await CaptureForgeViewport("standalone-edge");
        await ForgeStep(crossing.connection.Direction);
        if (_session.Snapshot.Map != crossing.connection.DestinationMap)
            throw new InvalidOperationException("The authored connection did not cross to the destination map.");

        var destinationMap = catalogue.Find(_session.Snapshot.Map)!;
        var position = _session.WorldSnapshot.Position;
        var next = directions.FirstOrDefault(direction => destinationMap.Cell(position.X + direction.Item2, position.Y + direction.Item3) is { } cell &&
            AllowedForgeStep(destinationMap.Cell(position.X, position.Y)!, cell, direction.Item1) &&
            !destinationMap.Objects.Any(actor => actor.X == cell.X && actor.Y == cell.Y));
        if (next != default) await ForgeStep(next.Item1);
        await CaptureForgeViewport("standalone-connected-map");

        var grass = destinationMap.Cells.Where(cell => cell.Behavior == 2)
            .Select(cell => FindForgeRoute(destinationMap, cell.X, cell.Y))
            .OfType<Stack<Facing>>().OrderBy(route => route.Count).FirstOrDefault();
        if (grass is not null)
        {
            foreach (var direction in grass) await ForgeStep(direction);
            await CaptureForgeViewport("standalone-tall-grass");
        }

        var returnCrossings = from connection in destinationMap.Connections
                              where connection.DestinationMap == origin.Id
                              let delta = directions.Single(direction => direction.Item1 == connection.Direction)
                              from cell in destinationMap.Cells
                              where destinationMap.Cell(cell.X + delta.Item2, cell.Y + delta.Item3) is null
                              let arrival = WorldConnectionCoordinates.Resolve(catalogue, destinationMap.Id,
                                  cell.X + delta.Item2, cell.Y + delta.Item3)
                              where arrival is { } point && point.Map == origin.Id
                              let target = origin.Cell(arrival!.Value.X, arrival.Value.Y)
                              where target is not null && AllowedForgeStep(cell, target, connection.Direction)
                              let route = FindForgeRoute(destinationMap, cell.X, cell.Y)
                              where route is not null
                              orderby route.Count
                              select (connection, Route: route);
        var returning = returnCrossings.First();
        foreach (var direction in returning.Route) await ForgeStep(direction);
        await ForgeStep(returning.connection.Direction);
        if (_session.Snapshot.Map != origin.Id)
            throw new InvalidOperationException("The native connection did not return to the first map.");

        position = _session.WorldSnapshot.Position;
        TrainerProofKey(Key.F5);
        await WaitForge(() => File.Exists(SaveFile), "save the native package position");
        TrainerProofKey(Key.F9);
        await WaitForge(() => _session.SaveBlockedReason is null, "reload the native package position");
        if (_session.WorldSnapshot.Position != position || _session.IsCampaign || _session.PlayerGender != (int)launch.Avatar)
            throw new InvalidOperationException("The native saved profile or position was changed.");
        GD.Print($"FORGE_STANDALONE_PASS maps={catalogue.Maps.Count()} avatar={launch.Avatar}");
        _sourceSounds?.PrepareProcessShutdown();
        GetTree().Quit();
    }
}
