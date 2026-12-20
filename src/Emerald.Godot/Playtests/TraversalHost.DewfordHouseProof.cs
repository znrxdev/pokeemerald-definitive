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

        var sounds = _session.Events!.Sounds!;
        await Follow(Facing.Up, Facing.Up);
        await Visit(Facing.Up, "dewford-house-man");
        await Follow(Facing.Down, Facing.Right, Facing.Right, Facing.Right, Facing.Up);
        await Visit(Facing.Up, "dewford-house-woman");
        int previousRequests = sounds.Requests.Count;
        await Follow(Facing.Down, Facing.Left, Facing.Left, Facing.Left, Facing.Left,
            Facing.Up, Facing.Up, Facing.Up, Facing.Right);
        await Visit(Facing.Right, "dewford-house-zigzagoon");
        if (sounds.Requests.Skip(previousRequests).All(request => request.Identity != "CRY_ZIGZAGOON"))
            throw new InvalidOperationException("The house Zigzagoon did not request its field cry.");

        await Follow(Facing.Left, Facing.Down, Facing.Down, Facing.Down, Facing.Down, Facing.Right);
        Inject(nameof(Facing.Down));
        await WaitForge(() => _session.WorldSnapshot.Position.Map == town, "exit the Dewford house");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle outside the Dewford house");
        await CaptureForgeViewport("dewford-house-return");

        async Task Follow(params Facing[] path)
        {
            foreach (Facing direction in path) await ForgeStep(direction);
        }

        async Task Visit(Facing facing, string evidence)
        {
            await ForgeCollision(facing.ToString(), "Object");
            await AcknowledgeDewfordInteriorInteraction(evidence);
        }
    }
}
