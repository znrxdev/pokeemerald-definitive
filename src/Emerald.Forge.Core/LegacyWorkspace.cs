using System.Globalization;
using System.Text.Json;
using Emerald.Application;
using Emerald.MapImport;
using Emerald.World;

namespace Emerald.Forge.Core;

public sealed record LegacyMapSummary(string Id, string Name, string DisplayName, int Width, int Height);

public sealed record LegacyMarker(string Kind, string Id, int X, int Y, int? Elevation, string Detail);

public sealed class LegacyMapFile
{
    internal LegacyMapFile(string hostDirectory, ImportedMap contract, WorldMap world, string atlasName)
    {
        HostDirectory = hostDirectory;
        Contract = contract;
        World = world;
        AtlasName = atlasName;
        DisplayName = LegacyWorkspace.DisplayName(contract.Header, contract.Name);
        Markers = Array.AsReadOnly(ReadMarkers().ToArray());
    }

    internal string HostDirectory { get; }
    internal ImportedMap Contract { get; }
    public WorldMap World { get; }
    public string Id => World.Id;
    public string Name => World.Name;
    public string DisplayName { get; }
    public int Width => World.Width;
    public int Height => World.Height;
    public string AtlasName { get; }
    public IReadOnlyList<LegacyMarker> Markers { get; }
    public WorldCell? Cell(int x, int y) => World.Cell(x, y);

    public IReadOnlyList<DrawCell> ArtworkAt(int x, int y) => Cell(x, y) is null ? [] :
        Contract.DrawCells.Where(cell => cell.X / 2 == x && cell.Y / 2 == y).ToArray();

    private IEnumerable<LegacyMarker> ReadMarkers()
    {
        foreach (var actor in World.Objects)
        {
            using var raw = JsonDocument.Parse(actor.RawJson);
            var script = raw.RootElement.GetProperty("script").GetString();
            yield return new("Actor", actor.LocalId, actor.X, actor.Y, actor.Elevation, $"{actor.GraphicsId} • {script} • {actor.Flag}");
        }

        foreach (var (warp, index) in World.Warps.Select((warp, index) => (warp, index)))
        {
            using var raw = JsonDocument.Parse(warp.RawJson);
            string destination = warp.DestinationWarpId == 0x7F ? "dynamic" : Index(warp.DestinationWarpId);
            yield return new("Warp", Index(index), warp.X, warp.Y, ReadOptionalElevation(raw.RootElement), $"{warp.DestinationMap} / {destination}");
        }

        foreach (var trigger in World.CoordEvents)
            yield return new("Trigger", Index(trigger.Index), trigger.X, trigger.Y, trigger.Elevation,
                $"{trigger.Script} • {trigger.Variable} = {Index(trigger.Value)}");

        if (!Contract.Header.TryGetProperty("bg_events", out var backgrounds) || backgrounds.ValueKind != JsonValueKind.Array)
            yield break;

        int entryIndex = 0;
        foreach (var entry in backgrounds.EnumerateArray())
        {
            string type = entry.GetProperty("type").GetString() ?? "event";
            var fields = new[] { "script", "item", "flag" };
            string detail = string.Join(" • ", fields.Where(field => entry.TryGetProperty(field, out _))
                .Select(field => entry.GetProperty(field).GetString()).Prepend(type));
            yield return new("Background", Index(entryIndex++), entry.GetProperty("x").GetInt32(),
                entry.GetProperty("y").GetInt32(), ReadOptionalElevation(entry), detail);
        }
    }

    private static int? ReadOptionalElevation(JsonElement element) =>
        element.TryGetProperty("elevation", out var elevation) ? elevation.GetInt32() : null;

    private static string Index(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Reads the integrated map catalogue and its existing artwork for read-only inspection.</summary>
public static partial class LegacyWorkspace
{
    public static IReadOnlyList<LegacyMapSummary> List(string repositoryRoot)
    {
        var catalogue = ReadCatalogue(repositoryRoot);
        return Array.AsReadOnly(catalogue.Names.Select(name => ReadSummary(catalogue.HostDirectory, name)).ToArray());
    }

    public static LegacyMapFile Open(string repositoryRoot, string mapIdOrName)
    {
        var catalogue = ReadCatalogue(repositoryRoot);
        string? name = catalogue.Names.FirstOrDefault(name => string.Equals(name, mapIdOrName, StringComparison.OrdinalIgnoreCase));
        name ??= catalogue.Names.Select(candidate => ReadSummary(catalogue.HostDirectory, candidate))
            .FirstOrDefault(map => string.Equals(map.Id, mapIdOrName, StringComparison.OrdinalIgnoreCase))?.Name;
        if (name is null)
            throw new InvalidDataException($"Integrated map '{mapIdOrName}' is unavailable.");

        var map = ReadContract(catalogue.HostDirectory, name);
        var world = ImportedWorldAdapter.Adapt(map, horizontalLinksOnly: true);
        var extensions = catalogue.Extensions;
        if (extensions is not null && (extensions.Links.Any(link => link.Source == world.Id) || extensions.Maps.Any(m => m.Id == world.Id)))
        {
            var originals = extensions.Links.Where(link => link.SecondaryAt.HasValue).Select(link => link.Replaces)
                .Concat(extensions.Maps.Select(m => m.ReplacesInterior)).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var mounted = catalogue.Names.Where(candidate => originals.Contains(ReadSummary(catalogue.HostDirectory, candidate).Id));
            var otherNames = extensions.Maps.Select(entry => entry.Name).Concat(extensions.Links.Select(link => link.SourceName))
                .Concat(mounted)
                .Where(other => other != name).Distinct(StringComparer.Ordinal);
            var others = otherNames.Select(other => ImportedWorldAdapter.Adapt(ReadContract(catalogue.HostDirectory, other), horizontalLinksOnly: true));
            world = extensions.Apply(others.Append(world)).Find(world.Id) ?? throw new InvalidDataException($"Integrated map '{world.Id}' is unavailable.");
        }

        string atlasName = ResolveAtlasName(map);
        if (atlasName != map.Name && ResolveAtlasName(ReadContract(catalogue.HostDirectory, atlasName)) != atlasName)
            throw new InvalidDataException($"Atlas provider '{atlasName}' must own its artwork.");
        return new(catalogue.HostDirectory, map, world, atlasName);
    }

    internal static string DisplayName(JsonElement header, string name) =>
        header.TryGetProperty("display_name", out var display) ? display.GetString() ?? name : name;

    private static LegacyMapSummary ReadSummary(string hostDirectory, string name)
    {
        using var stream = File.OpenRead(MapFile(hostDirectory, name));
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        var header = root.GetProperty("Header");
        string id = header.GetProperty("id").GetString() ?? throw new InvalidDataException($"Map '{name}' has no ID.");
        return new(id, name, DisplayName(header, name), root.GetProperty("Width").GetInt32(), root.GetProperty("Height").GetInt32());
    }

    private static ImportedMap ReadContract(string hostDirectory, string name)
    {
        using var file = File.OpenRead(MapFile(hostDirectory, name));
        var map = JsonSerializer.Deserialize<ImportedMap>(file);
        return map is not null && map.Name == name ? map : throw new InvalidDataException($"Map contract '{name}' has an invalid identity.");
    }

    private static string ResolveAtlasName(ImportedMap map)
    {
        if (!map.Header.TryGetProperty("project_atlas_map", out var atlas))
            return map.Name;
        string? owner = atlas.GetString();
        if (!IsMapName(owner) || owner == map.Name)
            throw new InvalidDataException($"Map '{map.Name}' has an invalid atlas provider.");
        return owner!;
    }

    private static string MapFile(string hostDirectory, string name)
    {
        if (!IsMapName(name))
            throw new InvalidDataException($"Invalid integrated map name '{name}'.");
        return Path.Combine(hostDirectory, "Imported", name, "map.json");
    }

    private static bool IsMapName(string? name) => name is { Length: > 0 } && char.IsAsciiLetterUpper(name[0]) &&
        name.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');

    private static (string HostDirectory, string[] Names, ProjectWorldExtensions? Extensions) ReadCatalogue(string repositoryRoot)
    {
        string root = Path.GetFullPath(repositoryRoot);
        string hostDirectory = File.Exists(Path.Combine(root, "WorldMaps.json")) ? root : Path.Combine(root, "src", "Emerald.Godot");
        string baseManifest = Path.Combine(hostDirectory, "WorldMaps.json");
        if (!File.Exists(baseManifest) || !Directory.Exists(Path.Combine(hostDirectory, "Imported")))
            throw new DirectoryNotFoundException("Select an Emerald game checkout or its src/Emerald.Godot directory with integrated maps.");

        var names = JsonSerializer.Deserialize<string[]>(File.ReadAllText(baseManifest)) ?? throw new InvalidDataException("Integrated map catalogue is empty.");
        string extensionManifest = Path.Combine(hostDirectory, "WorldExtensions.json");
        var extensions = File.Exists(extensionManifest) ? ProjectWorldExtensions.Read(File.ReadAllText(extensionManifest)) : null;
        if (extensions is not null)
            names = [.. names, .. extensions.Maps.Select(map => map.Name)];

        if (names.Length == 0 || !names.All(IsMapName) || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length)
            throw new InvalidDataException("Integrated map catalogue contains invalid or duplicate names.");
        return (hostDirectory, names, extensions);
    }
}
