using System.Text.Json;
using Emerald.Application;
using Emerald.Content;
using Emerald.MapImport;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private sealed record CampaignResources(
        WorldMapCatalogue Maps,
        EventContentCatalog Events,
        SourceMapScriptDefinition[] Scripts,
        SourceEventBundle[] Bundles,
        Func<WorldMap, WarpResourceStatus> WarpResources,
        IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> NativePlacements);

    private static string[] RegisteredMaps() =>
        JsonSerializer.Deserialize<string[]>(Godot.FileAccess.GetFileAsString("res://WorldMaps.json"))
        ?? throw new InvalidDataException("Missing map registry.");

    private WorldMapCatalogue LoadFieldMaps()
    {
        if (_forgeLaunch is { Standalone: true })
            return new WorldMapCatalogue([]);
        var extensions = _normalCampaign
            ? ProjectWorldExtensions.Read(Godot.FileAccess.GetFileAsString("res://WorldExtensions.json"))
            : null;
        bool outdoorsOnly = _replay is not null || _eventReplay is not null;
        var names = outdoorsOnly
            ? OutdoorReplayMaps
            : RegisteredMaps().Concat(extensions?.Maps.Select(map => map.Name) ?? []);

        var worldMaps = new List<WorldMap>();
        foreach (string name in names)
        {
            try
            {
                var imported = MapResourceBuilder.Read(name);
                var map = ImportedWorldAdapter.Adapt(imported);
                _maps.Add(map.Id, imported);
                worldMaps.Add(map);
            }
            catch (Exception error) when (!outdoorsOnly && name != "LittlerootTown")
            {
                // Los mapas de proyecto obligatorios se comprueban al aplicar sus conexiones.
                GD.Print($"REGISTERED_MAP_UNAVAILABLE {name}: {error.Message}");
            }
        }

        if (extensions is null)
            return new WorldMapCatalogue(worldMaps);

        return extensions.Apply(worldMaps.Select(map => PokemonCenterMaintenance.Apply(map)));
    }

    private CampaignResources LoadCampaignResources(WorldMapCatalogue maps)
    {
        if (_forgeLaunch is { Standalone: true } isolated)
        {
            var package = isolated.Package;
            // El intérprete y sus servicios reciben exclusivamente programas del paquete nativo.
            var services = new EventContentCatalog(new SourceEventBundle(1, [], [], new string('0', 64)),
                movementEnabled: true, sceneServicesEnabled: true);
            var content = NativeWorldAdapter.Adapt(package.Project, package.Fingerprint,
                campaign: services, formatDialogue: NativeDialogueFormatter());
            _nativePackages = [package];
            return new(content.Maps, content.Events, [], [],
                CaptureWarpResourceValidator(_maps, hasNativePackages: true), NativeLayout.Place(package.Project));
        }
        IEnumerable<NativePackage> packages = _forgeLaunch is { } run ? [run.Package] :
            _installedNativeCampaign?.Packages ?? [];
        var stories = packages.SelectMany(package => package.Project.Maps)
            .SelectMany(map => map.Events).Where(entry => entry.Story is not null)
            .Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var map in packages.SelectMany(package => package.Project.Maps))
            if (map.OnTransition is not null)
                stories.Add(map.CampaignBase + "_OnTransition");
        var history = HistoricalCampaign.Load(ReadEventResource, stories);
        var bundles = history.Bundles;
        var centers = ProjectPokemonCenters.Bind(maps, history.CenterBindings, bundles);
        var events = history.CreateCatalog(centers.Bundle, PokemonCenterMaintenance.Content());
        SourceMapScriptDefinition[] scripts = [.. history.Scripts, .. centers.MapScripts];

        IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> nativePlacements = [];
        if (_forgeLaunch is { } forge)
        {
            var package = forge.Package;
            // Standalone previews own their terrain and callbacks. Campaign overlays still need their base map.
            var standalone = package.Project.Maps.Where(map => map.CampaignBase is null)
                .Select(map => map.Id).ToHashSet(StringComparer.Ordinal);
            foreach (string id in standalone) _maps.Remove(id);
            scripts = scripts.Where(script => !standalone.Contains(script.Map)).ToArray();
            var native = NativeWorldAdapter.Adapt(package.Project, package.Fingerprint,
                maps.Maps.Where(map => !standalone.Contains(map.Id)), events, NativeDialogueFormatter());
            maps = native.Maps;
            events = native.Events;
            _nativePackages = [package];
            nativePlacements = NativeLayout.Place(package.Project with
            {
                Maps = package.Project.Maps.Where(map => map.CampaignBase is null).ToArray()
            });
        }
        else if (_installedNativeCampaign is { } deployment)
        {
            var native = NativeCampaignWorld.Mount(maps, events, deployment, NativeDialogueFormatter());
            maps = native.Maps;
            events = native.Events;
            _nativePackages = deployment.Packages;
            nativePlacements = native.ConnectedComponents;
        }

        var warpResources = CaptureWarpResourceValidator(_maps, _nativePackages.Count != 0);
        return new(maps, events, scripts, bundles, warpResources, nativePlacements);
    }

    private void PlaceFieldMaps(WorldMapCatalogue maps,
        IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> nativePlacements)
    {
        var placements = maps.Find("MAP_LITTLEROOT_TOWN") is null
            ? new Dictionary<string, MapPlacement>(StringComparer.Ordinal)
            : new Dictionary<string, MapPlacement>(ConnectedMapLayout.Place(maps, "MAP_LITTLEROOT_TOWN"));
        if (nativePlacements.Count > 0)
            AddNativePlacements(nativePlacements, placements);
        foreach (var map in maps.Maps)
        {
            if (placements.ContainsKey(map.Id)) continue;
            // A warp-only branch may itself consist of several connected maps.
            foreach (var pair in ConnectedMapLayout.Place(maps, map.Id))
                placements.TryAdd(pair.Key, pair.Value);
        }

        _placements = placements;
    }

    // Una sesión puede sobrevivir a la escena. El validador solo retiene rutas de recursos.
    private static Func<WorldMap, WarpResourceStatus> CaptureWarpResourceValidator(
        IReadOnlyDictionary<string, ImportedMap> maps, bool hasNativePackages = false)
    {
        var paths = maps.ToDictionary(entry => entry.Key, entry =>
            (Scene: $"res://Imported/{entry.Value.Name}/{entry.Value.Name}.tscn",
             Atlas: MapResourceBuilder.AtlasTexturePath(entry.Value)));
        return map =>
        {
            if (hasNativePackages && map.AuthoredPackageId is not null)
                return WarpResourceStatus.Available;
            if (!paths.TryGetValue(map.Id, out var resource))
                return new(false, "PresentationMapMissing");
            if (!ResourceLoader.Exists(resource.Scene) || !ResourceLoader.Exists(resource.Atlas))
                return new(false, "PresentationResourceMissing");
            return WarpResourceStatus.Available;
        };
    }

    private static byte[] ReadEventResource(string file) =>
        Godot.FileAccess.GetFileAsBytes("res://Events/" + file);

    private static SourceEventBundle ReadEventBundle(string file) =>
        HistoricalCampaign.ReadBundle(ReadEventResource(file), file);

    private static SourceDoorCatalog ReadCampaignDoors() =>
        JsonSerializer.Deserialize<SourceDoorCatalog>(Godot.FileAccess.GetFileAsString("res://Doors066/door-assets.json"))
        ?? throw new InvalidDataException("Missing campaign door assets.");
}
