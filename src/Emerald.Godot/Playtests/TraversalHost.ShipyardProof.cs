using Emerald.World;

public partial class TraversalHost
{
    private async Task ProveSlateportShipyard()
    {
        const string city = "MAP_SLATEPORT_CITY";
        const string first = "MAP_SLATEPORT_CITY_STERNS_SHIPYARD_1F";
        const string second = "MAP_SLATEPORT_CITY_STERNS_SHIPYARD_2F";
        const string rejected = "FLAG_DOCK_REJECTED_DEVON_GOODS";
        const string delivered = "FLAG_DELIVERED_DEVON_GOODS";
        if (_session.WorldSnapshot.Flags.Contains(rejected) || _session.WorldSnapshot.Flags.Contains(delivered))
            throw new InvalidOperationException("The test requires a save before Dock's first conversation.");

        await PositionOfflineInteriorFixture(new(city, 26, 39));
        await CrossInteriorPortal(Facing.Up, first);
        var shipyard = _session.Catalogue.Find(first)!;
        await WalkForgeRoute(shipyard, 4, 5);
        await ForgeCollision(nameof(Facing.Right), "Object");
        await AcknowledgeDewfordInteriorInteraction("slateport-dock");
        if (!_session.WorldSnapshot.Flags.Contains(rejected) || _session.WorldSnapshot.Flags.Contains(delivered))
            throw new InvalidOperationException("Dock did not advance the search for Stern independently of the delivery.");

        await WalkForgeRoute(shipyard, 3, 2);
        await CrossInteriorPortal(Facing.Up, second);
        await CaptureForgeViewport("slateport-shipyard-upstairs");
        await ForgeStep(Facing.Down);
        await CrossInteriorPortal(Facing.Up, first);
        await WalkForgeRoute(shipyard, 2, 13);
        await CrossInteriorPortal(Facing.Down, city);
        await ForgeStep(Facing.Down);
    }
}
