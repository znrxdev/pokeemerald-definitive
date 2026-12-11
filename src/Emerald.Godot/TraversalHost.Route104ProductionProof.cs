using Emerald.World;
using Godot;
using File = System.IO.File;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveRoute104Bridge(string mode)
    {
        const string route = "MAP_ROUTE104";
        MapPosition south = new(route, 30, 22), middle = new(route, 27, 15), north = new(route, 24, 8);
        var map = _session.Catalogue.Find(route)!;
        Facing[] crossing = [..Enumerable.Repeat(Facing.Up, 7), ..Enumerable.Repeat(Facing.Left, 6), ..Enumerable.Repeat(Facing.Up, 7)];
        if (_forgeLaunch?.Package.Project.Id != "legacy-route104" ||
            map.Cells.Count(TerrainRules.IsBridgeDeck) != 38)
            throw new InvalidOperationException("Open the Route 104 package with its historical bridge deck.");

        bool reload = mode == "route104-bridge-reload";
        if (_session.WorldSnapshot.Position != (reload ? middle : south) || File.Exists(SaveFile) != reload)
            throw new InvalidOperationException("Start on the south bank or restore the private save on the middle of the bridge.");
        await WaitForForgeTrack("MUS_ROUTE104");
        if (!reload)
        {
            foreach (var direction in crossing.Take(10)) await ForgeStep(direction);
        }
        if (_session.WorldSnapshot.Position != middle || _session.Snapshot.Elevation != 3 || _session.IsSurfing002)
            throw new InvalidOperationException("The player did not reach or restore the elevated bridge on foot.");
        await CaptureForgeViewport($"{mode}-deck");
        if (!reload) await SaveForgeCampaignProof();

        foreach (var direction in crossing.Skip(10)) await ForgeStep(direction);
        if (_session.WorldSnapshot.Position != north) throw new InvalidOperationException("The north bank is unreachable.");
        foreach (var direction in Enumerable.Reverse(crossing).Select(TerrainRules.Opposite)) await ForgeStep(direction);
        if (_session.WorldSnapshot.Position != south) throw new InvalidOperationException("The south bank is unreachable on return.");
        GD.Print($"FORGE_PLAYTEST PASS {mode}");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }

    private async Task ProveRoute104Ambient()
    {
        var start = new MapPosition("MAP_ROUTE104", 27, 65);
        const string actorId = "route104-boy-one";
        if (_forgeLaunch?.Package.Project.Id != "legacy-route104" || _session.WorldSnapshot.Position != start ||
            !_npcs.TryGetValue($"{start.Map}:{actorId}", out var node) || !node.Visible ||
            !_campaignActorDefinitions.TryGetValue(node, out var art) || art.GraphicsId != "OBJ_EVENT_GFX_BOY_1")
            throw new InvalidOperationException("Start near the walking boy on the actual south Route 104.");
        await WaitForge(() => _session.Actors.Any(actor => actor.LocalId == actorId && actor.X == 27 && actor.Y is 62 or 64),
            "watch the boy use his historical vertical walking range", frameLimit: 1150);
        if (_session.WorldSnapshot.Position != start) throw new InvalidOperationException("The ambient actor moved the player.");
        await CaptureForgeViewport("route104-ambient-walk");
        await ForgeStep(Facing.Right);
        if (_session.WorldSnapshot.Position != (start with { X = 28 }))
            throw new InvalidOperationException("The ambient actor did not leave field control available.");
        GD.Print("FORGE_PLAYTEST PASS route104-ambient");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}
