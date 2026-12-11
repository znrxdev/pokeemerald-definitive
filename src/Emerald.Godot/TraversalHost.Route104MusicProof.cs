using Emerald.World;
using Godot;
using File = System.IO.File;
using MapPosition = Emerald.World.MapPosition;

public partial class TraversalHost
{
    private async Task ProveRoute104Music(string mode)
    {
        const string route = "MAP_ROUTE104";
        const string woods = "MAP_PETALBURG_WOODS";
        const string outdoorMusic = "MUS_ROUTE104";
        string destination = mode switch
        {
            "route104-music-house" => "MAP_ROUTE104_MR_BRINEYS_HOUSE",
            "route104-music-flowers" => "MAP_ROUTE104_PRETTY_PETAL_FLOWER_SHOP",
            _ => woods
        };
        string music = destination == woods ? "MUS_PETALBURG_WOODS" : "MUS_PETALBURG";
        if (_forgeLaunch?.Package.Project.Id != "legacy-route104" || _sourceSounds005 is null)
            throw new InvalidOperationException("Open the published Route 104 package with the campaign audio host.");

        if (mode == "route104-music-reload")
        {
            if (!File.Exists(SaveFile) || _session.WorldSnapshot.Position != new MapPosition(woods, 16, 37))
                throw new InvalidOperationException("The private Woods save did not restore beside the south exit.");
            await WaitForForgeTrack(music);
        }
        else
        {
            var at = _session.WorldSnapshot.Position;
            bool atDoor = at.Map == route && _session.Catalogue.Find(route)!.Warps.Any(warp =>
                warp.DestinationMap == destination && at.X == warp.X && at.Y == warp.Y + 1);
            if (!atDoor || File.Exists(SaveFile))
                throw new InvalidOperationException($"Start without a private save one tile south of the door to {destination}.");
            await WaitForForgeTrack(outdoorMusic);
            await ForgeStep(Facing.Up);
            if (_session.WorldSnapshot.Position.Map != destination)
                throw new InvalidOperationException($"The door did not lead to {destination}.");
            await WaitForForgeTrack(music);
            await CaptureForgeViewport(mode);
            await ForgeStep(Facing.Up);
            if (destination == woods) await SaveForgeCampaignProof();
        }

        await ForgeStep(Facing.Down);
        if (_session.WorldSnapshot.Position.Map != route)
            throw new InvalidOperationException("The exit did not return to Route 104.");
        await WaitForForgeTrack(outdoorMusic);
        GD.Print($"FORGE_PLAYTEST PASS {mode}");
        _sourceSounds005.PrepareProcessShutdown005();
        GetTree().Quit();
    }

    private Task WaitForForgeTrack(string id) =>
        WaitForge(() => _sourceSounds005?.IsLoopingMusicPlaying005(id) == true, $"play and loop {id}");
}
