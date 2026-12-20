using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDewfordHouse()
    {
        const string town = "MAP_DEWFORD_TOWN";
        const string house = "MAP_DEWFORD_TOWN_HOUSE1";
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");
        _overworldOwner!.EnableDeveloperAccess();
        try { _session.TravelForDevelopment(new(town, 17, 15)); }
        finally { _overworldOwner.DisableDeveloperAccess(); }

        await ForgeStep(Facing.Up);
        if (_session.WorldSnapshot.Position.Map != house)
            throw new InvalidOperationException("The Dewford house door did not open.");
        await CaptureForgeViewport("dewford-house-entry");
        await ForgeStep(Facing.Up);

        var map = _session.Catalogue.Find(house)!;
        var sounds = _session.Events!.Sounds!;
        await Visit(3, 4, Facing.Up, "dewford-house-man");
        await Visit(6, 4, Facing.Up, "dewford-house-woman");
        int previousRequests = sounds.Requests.Count;
        await Visit(3, 2, Facing.Right, "dewford-house-zigzagoon");
        if (sounds.Requests.Skip(previousRequests).All(request => request.Identity != "CRY_ZIGZAGOON"))
            throw new InvalidOperationException("The house Zigzagoon did not request its field cry.");

        await WalkForgeRoute(map, 3, 6);
        Inject(nameof(Facing.Down));
        await WaitForge(() => _session.WorldSnapshot.Position.Map == town, "exit the Dewford house");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle outside the Dewford house");
        await CaptureForgeViewport("dewford-house-return");

        async Task Visit(int x, int y, Facing facing, string evidence)
        {
            await WalkForgeRoute(map, x, y);
            await ForgeCollision(facing.ToString(), "Object");
            await AcknowledgeDewfordInteriorInteraction(evidence);
        }
    }
}
