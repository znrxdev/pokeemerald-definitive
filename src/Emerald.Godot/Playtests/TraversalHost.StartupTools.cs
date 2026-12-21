using Godot;

public partial class TraversalHost
{
    private static readonly string[] OutdoorReplayMaps = ["LittlerootTown", "Route101", "OldaleTown"];

    private static string? ToolArgument(string[] args, string prefix)
    {
        string? option = args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal));
        return option?[prefix.Length..];
    }

    private static string RequireToolArgument(string[] args, string prefix) =>
        ToolArgument(args, prefix) ?? throw new ArgumentException($"Missing argument {prefix}");

    private bool TryRunAssetTool(string[] args)
    {
        if (ToolArgument(args, "--build-world-presentation001=") is { } worldAssets)
        {
            WorldPresentationAssets.Build(worldAssets);
        }
        else if (ToolArgument(args, "--build-battle-visual-assets003=") is { } visualAssets)
        {
            BattleVisualAssets.Build(visualAssets);
        }
        else if (args.Contains("--startup-art-proof"))
        {
            var gallery = new HeroArtGallery();
            AddChild(gallery);
            gallery.Run(RequireToolArgument(args, "--evidence-dir="));
            return true;
        }
        else if (ToolArgument(args, "--build-original-heroes004=") is { } originalHeroes)
        {
            StartupAssets.Build(originalHeroes, originalHeroesOnly: true);
        }
        else if (ToolArgument(args, "--build-startup-assets=") is { } startupAssets)
        {
            StartupAssets.Build(startupAssets);
        }
        else if (args.Contains("--build-battle-cards001"))
        {
            BattleArtAssets.BuildOriginalCards(ToolArgument(args, "--card-output="));
        }
        else if (args.Contains("--build-battle-art001"))
        {
            BattleArtAssets.Build(RequireToolArgument(args, "--art-source="));
        }
        else
            return false;

        GetTree().Quit();
        return true;
    }

    // El constructor de Forge necesita funcionar incluso si el proyecto solo contiene un mapa.
    private bool TryRunMapTool(string[] args)
    {
        if (args.Contains("--map-replay"))
        {
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://MapHost.tscn");
            return true;
        }
        else if (args.Contains("--poc-replay"))
        {
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://Main.tscn");
            return true;
        }
        else if (ToolArgument(args, "--build-map=") is { } mapBuild)
        {
            MapResourceBuilder.Build(mapBuild);
        }
        else if (args.Contains("--build-map-resources"))
        {
            foreach (var name in OutdoorReplayMaps)
                MapResourceBuilder.Build(name);
        }
        else if (args.Contains("--build-interior-resources"))
        {
            foreach (var name in RegisteredMaps().Skip(OutdoorReplayMaps.Length))
                MapResourceBuilder.Build(name);
        }
        else if (args.Contains("--interior-visuals"))
        {
            var oracle = new InteriorVisualCapture();
            AddChild(oracle);
            oracle.Run(RegisteredMaps().Skip(OutdoorReplayMaps.Length).ToArray(), RequireToolArgument(args, "--evidence-dir="));
            return true;
        }
        else
            return false;

        GetTree().Quit();
        return true;
    }

    private void RunFieldStartupChecks(string[] args)
    {
        if (args.Contains("--world-fixes-validation=depth"))
        {
            RunActorDepthProof();
            return;
        }
        if (args.Contains("--battle-presentation-proof"))
        {
            RunBattlePresentationPlaytest();
            return;
        }
        GD.Print(_forgeLaunch is { Standalone: true }
            ? $"TRAVERSAL_READY native package; Application→World; maps={_session.Catalogue.Maps.Count()}; fixed ticks=60"
            : $"TRAVERSAL_READY original avatar; Application→World; maps={_maps.Count}; fixed ticks=60; no Godot collision authority");
        if (_forgeLaunch?.Proof is { } forgeProof)
            RunForgeProof(forgeProof);
        if (NativeCampaignPlaytest.Read(args, _installedNativeCampaign) is { } nativeProof)
            RunNativeCampaignProof(nativeProof);
    }
}
