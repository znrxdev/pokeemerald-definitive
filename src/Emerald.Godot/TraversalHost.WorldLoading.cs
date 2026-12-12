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

        return extensions.Apply(worldMaps.Select(map => PokemonCenterMaintenance001.Apply(map)));
    }

    private CampaignResources LoadCampaignResources(WorldMapCatalogue maps)
    {
        var bundles = CampaignEventFiles.Select(ReadEventBundle).ToArray();
        var centers = ProjectPokemonCenters.Bind(maps,
            Godot.FileAccess.GetFileAsString("res://Events/center-bindings.json"), bundles);
        var events = MergeCampaignEvents([.. bundles, centers.Bundle, PokemonCenterMaintenance001.Content()]);
        SourceMapScriptDefinition[] scripts = [.. ReadCampaignScripts(), .. centers.MapScripts];

        IReadOnlyList<IReadOnlyDictionary<string, NativePoint>> nativePlacements = [];
        if (_forgeLaunch is { } forge)
        {
            var package = forge.Package;
            var native = NativeWorldAdapter.Adapt(package.Project, package.Fingerprint,
                maps.Maps, events, NativeDialogueFormatter());
            maps = native.Maps;
            events = native.Events;
            _nativePackages = [package];
            nativePlacements = NativeLayout.Place(package.Project);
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
        var placements = new Dictionary<string, MapPlacement>(ConnectedMapLayout.Place(maps, "MAP_LITTLEROOT_TOWN"));
        if (nativePlacements.Count > 0)
            AddNativePlacements(nativePlacements, placements);
        foreach (var map in maps.Maps)
            placements.TryAdd(map.Id, new(map.Id, 0, 0));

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

    private static SourceEventBundle ReadEventBundle(string file)
    {
        string json = Godot.FileAccess.GetFileAsString("res://Events/" + file);
        var bundle = JsonSerializer.Deserialize<SourceEventBundle>(json, EventContentCatalog.JsonOptions)
            ?? throw new InvalidDataException($"Empty event bundle: {file}");
        if (bundle.SchemaVersion != 1 || bundle.MacroSourceSha256 is not { Length: 64 })
            throw new InvalidDataException($"Invalid event bundle provenance: {file}");
        return bundle;
    }

    private static EventContentCatalog MergeCampaignEvents(IReadOnlyList<SourceEventBundle> bundles)
    {
        // En campaña el último archivo que declara un ID aporta su versión definitiva.
        var events = bundles.SelectMany(bundle => bundle.Events)
            .GroupBy(entry => entry.Id).Select(group => group.Last()).ToArray();
        var dialogues = bundles.SelectMany(bundle => bundle.Dialogues)
            .GroupBy(dialogue => dialogue.Id).Select(group => group.Last()).ToArray();
        var merged = new SourceEventBundle(1, events, dialogues, bundles[0].MacroSourceSha256);
        return new EventContentCatalog(merged, movementEnabled: true, trainerBattlesEnabled: true,
            sourceObjectsEnabled: true, sceneServicesEnabled: true);
    }

    private static IEnumerable<SourceMapScriptDefinition> ReadCampaignScripts()
    {
        foreach (string file in MapScriptFiles)
        {
            string json = Godot.FileAccess.GetFileAsString("res://Events/" + file);
            var scripts = JsonSerializer.Deserialize<SourceMapScriptDefinition[]>(json)
                ?? throw new InvalidDataException($"Missing map scripts: {file}");
            foreach (var script in scripts)
                yield return script;
        }
    }

    private static SourceDoorCatalog ReadCampaignDoors() =>
        JsonSerializer.Deserialize<SourceDoorCatalog>(Godot.FileAccess.GetFileAsString("res://Doors066/door-assets.json"))
        ?? throw new InvalidDataException("Missing campaign door assets.");

    private static readonly string[] CampaignEventFiles =
    [
        "source-events.json",
        "interior-events-054.json",
        "movement-events-057.json",
        "new-game-events-065.json",
        "town-transition-events-065.json",
        "mother-events-066.json",
        "clock-events-066.json",
        "story-events-066.json",
        "rescue-events-066.json",
        "lab-start-events-001.json",
        "post-rival-lab-006-r2.json",
        "whiteout-events-067.json",
        "route103-events-001.json",
        "mom-heal-001.json",
        "campaign-services-001.json",
        "oldale-healing-005.json",
        "pc-opening-005-r3.json",
        "opening-accessible008.json",
        "oldale-employee008.json",
        "opening-source-npcs008.json",
        "opening-boundaries008.json",
        "opening-furniture008.json",
        "opening-region-map008.json",
        "walda-events-005.json",
        "rustboro-center-pc-events-005.json",
        "opening-vigoroth008.json",
        "running-shoes-002.json",
        "route102-trainers-002.json",
        "petalburg-center-002.json",
        "petalburg-mart-002.json",
        "repel-events-002.json",
        "center-resume-002.json",
        "petalburg-world-002.json",
        "norman-early-002.json",
        "petalburg-gym-entry-002.json",
        "wally-tutorial-002.json",
        "berry-tree-002.json",
        "wally-house-002.json",
        "surf-002.json",
        "petalburg-profile-002.json",
        "route102-accessible-002.json",
        "item-balls-002.json",
        "petalburg-gym-early-002.json",
        "key-item-field-003.json",
        "petalburg-furniture-002.json",
        "petalburg-tv-002.json",
        "questionnaire-002.json",
        "project-world.json"
    ];

    private static readonly string[] MapScriptFiles =
    [
        "lifecycle-066.json",
        "lab-lifecycle-001.json",
        "route103-lifecycle-001.json",
        "oldale-center-lifecycle-005.json",
        "petalburg-center-lifecycle-002.json",
        "petalburg-lifecycle-002.json",
        "petalburg-gym-lifecycle-002.json",
        "wally-house-lifecycle-002.json"
    ];
}
