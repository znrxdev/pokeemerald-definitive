using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDewfordOfflineInteriors()
    {
        const string town = "MAP_DEWFORD_TOWN";
        const string house = "MAP_DEWFORD_TOWN_HOUSE2";
        const string clinic = "MAP_DEWFORD_TOWN_POKEMON_CENTER_1F";
        const string upstairs = "MAP_DEWFORD_TOWN_POKEMON_CENTER_2F";
        await PositionOfflineInteriorFixture(new(town, 8, 9));
        await ForgeStep(Facing.Up);
        await WaitForge(() => _session.Snapshot.Map == house, "enter the second Dewford house");
        await CaptureForgeViewport("dewford-house2-entry");
        await PositionOfflineInteriorFixture(new(house, 2, 4));
        await ForgeCollision(nameof(Facing.Up), "Object");
        await AcknowledgeDewfordInteriorInteraction("dewford-house2-boy");
        await PositionOfflineInteriorFixture(new(house, 6, 6));
        await ForgeCollision(nameof(Facing.Up), "Object");
        await AcknowledgeDewfordInteriorInteraction("dewford-house2-unavailable");
        await PositionOfflineInteriorFixture(new(house, 4, 7));
        await ForgeStep(Facing.Down);
        await WaitForge(() => _session.Snapshot.Map == town, "return through the second house exit");

        if (_session.Catalogue.Find(upstairs) is not null)
            throw new InvalidOperationException("A connectivity floor was mounted in the single-player campaign.");

        var centers = _session.Catalogue.Maps
            .Where(map => map.Id.EndsWith("_POKEMON_CENTER_1F", StringComparison.Ordinal)).ToArray();
        if (centers.All(map => map.Id != clinic))
            throw new InvalidOperationException("The Dewford Center was not mounted.");
        foreach (var center in centers)
        {
            var stair = center.Warps.Single(warp => warp.DestinationMap.EndsWith("_POKEMON_CENTER_2F", StringComparison.Ordinal));
            var scientist = center.Objects.Single(actor => actor.LocalId == Emerald.Application.PokemonCenterMaintenance.LocalId);
            if (scientist.X != stair.X || scientist.Y != stair.Y ||
                scientist.GraphicsId != Emerald.Application.PokemonCenterMaintenance.GraphicsId)
                throw new InvalidOperationException("Missing shared maintenance scientist in " + center.Id);
            foreach (var approach in new[] { (X: stair.X + 1, Y: stair.Y, Toward: Facing.Left),
                         (X: stair.X, Y: stair.Y + 1, Toward: Facing.Up) })
            {
                var at = new MapPosition(center.Id, checked((ushort)approach.X), checked((ushort)approach.Y));
                await PositionOfflineInteriorFixture(at);
                Inject(approach.Toward.ToString());
                await WaitForge(() => _session.Snapshot.Phase == "Blocked", "block the upstairs approach");
                Inject(null);
                await WaitForge(() => _session.SaveBlockedReason is null, "settle the blocked approach");
                if (_session.WorldSnapshot.Position != at)
                    throw new InvalidOperationException("The maintenance scientist let the player proceed.");
                await AcknowledgeDewfordInteriorInteraction("center-maintenance-" + center.Id + "-" + approach.Toward);
            }
            await ForgeStep(Facing.Right);
        }

    }

    private async Task ProveRustboroSecondaryInteriors()
    {
        const string city = "MAP_RUSTBORO_CITY";
        const string house = "MAP_RUSTBORO_CITY_HOUSE2";
        const string extension = "MAP_RUSTBORO_CANAL_HOUSE";
        await PositionOfflineInteriorFixture(new(city, 30, 29));
        await ForgeStep(Facing.Up);
        await WaitForge(() => _session.Snapshot.Map == house, "enter Rustboro's original second house");
        await CaptureForgeViewport("rustboro-original-house");
        await PositionOfflineInteriorFixture(new(house, 6, 7));
        await CrossInteriorPortal(Facing.Down, city);

        await PositionOfflineInteriorFixture(new(city, 30, 29));
        Inject(nameof(Facing.Up));
        await WaitForge(() => _session.Snapshot.Facing == Facing.Up, "face the shared Rustboro entrance");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle at the shared Rustboro entrance");
        TrainerProofKey(Key.Z);
        await WaitForge(() => _session.Snapshot.Map == extension, "enter the custom Canal House by its secondary access");
        await CaptureForgeViewport("rustboro-canal-secondary-access");

        const string garden = "MAP_RUSTBORO_CITY_HOUSE3";
        const string cutter = "MAP_RUSTBORO_CITY_CUTTERS_HOUSE";
        const string flats1 = "MAP_RUSTBORO_CITY_FLAT2_1F";
        const string flats2 = "MAP_RUSTBORO_CITY_FLAT2_2F";
        const string flats3 = "MAP_RUSTBORO_CITY_FLAT2_3F";
        await Enter(city, 26, 47, Facing.Up, garden, "rustboro-garden-original");
        await Enter(garden, 6, 7, Facing.Down, city, "rustboro-garden-return");
        await Enter(city, 9, 39, Facing.Up, cutter, "rustboro-cutter-original");
        await Enter(cutter, 6, 7, Facing.Down, city, "rustboro-cutter-return");
        await Enter(city, 5, 52, Facing.Up, flats1, "rustboro-flats-original");
        await Enter(flats1, 3, 2, Facing.Up, flats2, "rustboro-flats-2f");

        int premierBalls = _session.GameState.Inventory.Count(ItemId.PremierBall);
        for (int before = 0; before < 2; before++)
        {
            await PositionOfflineInteriorFixture(new(flats2, 7, 4));
            await ForgeCollision(nameof(Facing.Up), "Object");
            await AcknowledgeDewfordInteriorInteraction(before == 0 ? "rustboro-premier-ball" : "rustboro-premier-ball-repeat");
        }
        if (_session.GameState.Inventory.Count(ItemId.PremierBall) != premierBalls + 1)
            throw new InvalidOperationException("The original Rustboro flats resident did not grant exactly one Premier Ball.");

        await Enter(flats2, 1, 2, Facing.Up, flats3, "rustboro-flats-3f");
        await Enter(flats3, 1, 2, Facing.Up, flats2, "rustboro-flats-3f-return");
        await Enter(flats2, 3, 2, Facing.Up, flats1, "rustboro-flats-2f-return");
        await Enter(flats1, 3, 7, Facing.Down, city, "rustboro-flats-return");

        async Task Enter(string map, ushort x, ushort y, Facing direction, string destination, string proof)
        {
            await PositionOfflineInteriorFixture(new(map, x, y));
            await CrossInteriorPortal(direction, destination);
            await CaptureForgeViewport(proof);
        }

    }

    private async Task CrossInteriorPortal(Facing direction, string destination)
    {
        Inject(direction.ToString());
        await WaitForge(() => _session.Snapshot.Map == destination, "cross the portal to " + destination, frameLimit: 400);
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle the arrival portal", frameLimit: 400);
    }

    private async Task PositionOfflineInteriorFixture(MapPosition position)
    {
        await WaitForge(() => _session.SaveBlockedReason is null, "settle for the next private position");
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(position); }
        finally { _overworldOwner.DisableDeveloperAccess(); }
        await WaitForge(() => _session.SaveBlockedReason is null, "load the private interior position");
    }
}
