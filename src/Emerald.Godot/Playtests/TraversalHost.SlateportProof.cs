using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveSlateportPotion()
    {
        const string beach = "MAP_ROUTE109";
        const string receipt = "FLAG_FORGE_legacy-route104:route109-potion";
        var inventory = _session.GameState.Inventory;
        int before = inventory.Count(ItemId.Potion);
        await PreparePokenavPosition(new(beach, 24, 6));
        await ForgeCollision(nameof(Facing.Right), "Object");
        await AcknowledgeDewfordInteriorInteraction("route109-potion");
        if (inventory.Count(ItemId.Potion) != before + 1 || !_session.WorldSnapshot.Flags.Contains(receipt))
            throw new InvalidOperationException("The Route 109 Potion did not commit its pickup receipt.");
        await ForgeStep(Facing.Right);
        await ForgeStep(Facing.Left);
        if (inventory.Count(ItemId.Potion) != before + 1)
            throw new InvalidOperationException("The pickup changed the inventory after it was collected.");
        var buried = new (ItemId Item, string Receipt, ushort X, ushort Y, Facing Facing)[]
        {
            (ItemId.Revive, "route109-hidden-revive", 17, 23, Facing.Left),
            (ItemId.GreatBall, "route109-hidden-great-ball", 10, 10, Facing.Left),
            (ItemId.Ether, "route109-hidden-ether", 27, 20, Facing.Right)
        };
        foreach (var item in buried)
        {
            int quantity = inventory.Count(item.Item);
            var approach = new MapPosition(beach, item.X, item.Y);
            await PreparePokenavPosition(approach);
            await ForgeStep(item.Facing);
            if (_session.WorldSnapshot.Position == approach || inventory.Count(item.Item) != quantity)
                throw new InvalidOperationException("A buried pickup blocked the field or was collected by walking.");
            await PreparePokenavPosition(approach);
            Inject(item.Facing.ToString());
            await WaitForge(() => _session.Snapshot.Facing == item.Facing, "face the hidden pickup");
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle the hidden pickup approach");
            await AcknowledgeDewfordInteriorInteraction(item.Receipt);
            if (inventory.Count(item.Item) != quantity + 1 ||
                !_session.WorldSnapshot.Flags.Contains("FLAG_FORGE_legacy-route104:" + item.Receipt))
                throw new InvalidOperationException($"The hidden {item.Item} did not commit its receipt.");
            TrainerProofKey(Key.Z);
            if (_session.Events?.IsActive == true || inventory.Count(item.Item) != quantity + 1)
                throw new InvalidOperationException($"The hidden {item.Item} could be collected twice.");
        }

    }


    private async Task ProveSlateportVoyage()
    {
        const string town = "MAP_DEWFORD_TOWN";
        const string beach = "MAP_ROUTE109";
        const string city = "MAP_SLATEPORT_CITY";
        const string receipt = "FLAG_FORGE_legacy-route104:delivered-steven-letter";
        var dock = new MapPosition(town, 11, 9);
        var events = _session.Events!;
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        if (_session.WorldSnapshot.Flags.Contains(receipt) || _session.WorldSnapshot.Flags.Contains("FLAG_BADGE02_GET"))
            throw new InvalidOperationException("Start from a private save before the letter delivery and second badge.");
        var inventory = _session.GameState.Inventory;
        if (inventory.Count(ItemId.Letter) == 0 && !inventory.TryAdd(ItemId.Letter, 1))
            throw new InvalidOperationException("No room for the test letter.");

        await PlaceFixture(dock);
        await TalkToBriney(Facing.Right);
        if (events.AuthoredChoice!.Options.Any(option => option.Label == "Slateport"))
            throw new InvalidOperationException("Briney offers Slateport before delivery.");
        TrainerProofKey(Key.X);
        await WaitForField();

        await PlaceFixture(new("MAP_GRANITE_CAVE_STEVENS_ROOM", 7, 9));
        await ForgeCollision(nameof(Facing.Up), "Object");
        await AcknowledgeDewfordInteriorInteraction("slateport-letter");
        if (!_session.WorldSnapshot.Flags.Contains(receipt) || inventory.Count(ItemId.Letter) != 0)
            throw new InvalidOperationException("Steven's real event did not consume the letter and authorize travel.");

        await PlaceFixture(dock);
        await TalkToBriney(Facing.Right);
        TrainerProofKey(Key.Down);
        await WaitForge(() => events.AuthoredChoice?.Selection == 1, "select Slateport");
        if (events.AuthoredChoice!.Options[1].Label != "Slateport")
            throw new InvalidOperationException("Briney still does not offer Slateport.");
        await CaptureForgeViewport("slateport-destination");
        TrainerProofKey(Key.Z);
        await ObserveMusicScene("MUS_SAILING", "slateport-sailing");
        RequirePosition(new(beach, 21, 23));
        var sand = _session.Catalogue.Find(beach)!;
        // Stay on the beach while walking around the raised umbrellas.
        (int X, int Y)[] shoreline = [(21, 23), (21, 17), (24, 17), (24, 16), (25, 16),
            (25, 12), (22, 12), (22, 11), (21, 11), (21, 0)];
        foreach (var point in shoreline.Skip(1)) await WalkForgeRoute(sand, point.X, point.Y);
        await AcrossBoundary(Facing.Up, city);
        await WaitForge(() => _sourceSounds?.IsLoopingMusicPlaying("MUS_SLATEPORT") == true,
            "play Slateport's configured loop");
        await CaptureForgeViewport("slateport-city");
        await AcrossBoundary(Facing.Down, beach);
        foreach (var point in shoreline.AsEnumerable().Reverse().Skip(1).SkipLast(1))
            await WalkForgeRoute(sand, point.X, point.Y);
        await WalkForgeRoute(sand, 21, 22);
        Inject(nameof(Facing.Down));
        await WaitForge(() => _session.WorldSnapshot.Position == new MapPosition(beach, 21, 23),
            "reach Briney on the return pier");
        Inject(null);
        for (int frame = 0; frame < 900 && events.AuthoredChoice is null; frame++)
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (frame % 12 == 0 && (_session.SaveBlockedReason is null ||
                events.Snapshot.Dialogue is { TextComplete: true } && events.CanConfirmDialogue))
                TrainerProofKey(Key.Z);
        }
        if (events.AuthoredChoice is null)
            throw new InvalidOperationException("Briney did not offer the homeward voyage.");
        TrainerProofKey(Key.Z);
        await ObserveMusicScene("MUS_SAILING", "slateport-return");
        RequirePosition(dock);
        await ForgeStep(Facing.Left);

        async Task PlaceFixture(MapPosition position)
        {
            _overworldOwner!.EnableDeveloperAccess();
            try { _session.TravelForDevelopment(position); }
            finally { _overworldOwner.DisableDeveloperAccess(); }
            await WaitForField();
        }

        async Task TalkToBriney(Facing direction)
        {
            await ForgeCollision(direction.ToString(), "Object");
            TrainerProofKey(Key.Z);
            for (int frame = 0; frame < 900; frame++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (events.AuthoredChoice is not null) return;
                if (frame % 12 == 0 && events.Snapshot.Dialogue is { TextComplete: true } && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
            }
            throw new InvalidOperationException("Briney did not offer a destination: " + events.Snapshot.LastResult);
        }

        async Task AcrossBoundary(Facing direction, string destination)
        {
            Inject(direction.ToString());
            await WaitForge(() => _session.WorldSnapshot.Position.Map == destination, "cross into " + destination);
            Inject(null);
            await WaitForField();
        }

        void RequirePosition(MapPosition expected)
        {
            if (_session.WorldSnapshot.Position != expected)
                throw new InvalidOperationException($"Expected {expected}, found {_session.WorldSnapshot.Position}.");
        }

        async Task WaitForField()
        {
            for (int frame = 0; frame < 1000; frame++)
            {
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                if (_session.SaveBlockedReason is null) return;
                if (frame % 12 == 0 && events.Snapshot.Dialogue is { TextComplete: true } && events.CanConfirmDialogue)
                    TrainerProofKey(Key.Z);
            }
            throw new InvalidOperationException("Developer fixture did not return field control: " + events.Snapshot.LastResult);
        }
    }
}
