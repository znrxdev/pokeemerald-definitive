using Emerald.Content;
using Emerald.World;

namespace Emerald.Forge.Core;

public sealed record LegacyMapImportSummary(
    string Map,
    int Width,
    int Height,
    int ImportedWarps,
    int OneWayWarps,
    int OmittedWarps,
    int OmittedConnections,
    int OmittedActors,
    int OmittedCoordinateEvents,
    int OmittedBackgroundEvents);

public sealed record LegacyProjectImportResult(ForgeProjectFile Project, LegacyMapImportSummary[] Maps);

public static partial class LegacyWorkspace
{
    public static LegacyProjectImportResult InitializeMapProject(
        IReadOnlyList<LegacyMapFile> sourceMaps, string outputDirectory, EventContentCatalog? campaign = null,
        string? centers = null)
    {
        if (sourceMaps is not { Count: > 0 and <= 64 } ||
            sourceMaps.Any(map => map is null) ||
            sourceMaps.Select(map => map.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != sourceMaps.Count)
            throw new ArgumentException("Select 1 to 64 distinct imported maps.", nameof(sourceMaps));

        string hostDirectory = Path.GetFullPath(sourceMaps[0].HostDirectory);
        if (sourceMaps.Any(map => !string.Equals(
            Path.GetFullPath(map.HostDirectory), hostDirectory, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("All maps must come from the same imported-map catalogue.");

        string directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
        string relativeToSource = Path.GetRelativePath(hostDirectory, directory);
        if (!Path.IsPathRooted(relativeToSource) && relativeToSource != ".." &&
            !relativeToSource.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            throw new InvalidDataException("Choose a project folder outside the imported source.");

        for (DirectoryInfo? ancestor = new(directory); ancestor is not null; ancestor = ancestor.Parent)
            NativeContentFiles.CheckRegularPath(ancestor.FullName);

        foreach (var map in sourceMaps)
            if (map.Contract.SourceGaps.Length > 0)
                throw new InvalidDataException($"Map '{map.Id}' has unresolved source artwork; import it without source gaps.");

        var palettes = sourceMaps.ToDictionary(map => map.Id, TilePalette, StringComparer.Ordinal);
        var tilesetsByPalette = new Dictionary<string, NativeTileset>(StringComparer.Ordinal);
        var imageBytesByPath = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var tilesetIdsByMap = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var map in sourceMaps)
        {
            var palette = palettes[map.Id];
            byte[] image = ForgePng.Write(palette.Image);
            string signature = string.Join("-", map.Contract.Tilesets.Select(tileset =>
                tileset.Id.StartsWith("gTileset_", StringComparison.Ordinal)
                    ? tileset.Id["gTileset_".Length..].ToLowerInvariant().Replace('_', '-')
                    : tileset.Id.ToLowerInvariant().Replace('_', '-')));
            string fingerprint = NativeContentFiles.Fingerprint(image).ToLowerInvariant();
            string id = $"legacy-{signature}-{fingerprint[..12]}";
            string imagePath = $"{id}.png";

            if (tilesetsByPalette.TryGetValue(id, out var existing))
            {
                if (!existing.Tiles.SequenceEqual(palette.Tileset.Tiles) ||
                    !imageBytesByPath[imagePath].AsSpan().SequenceEqual(image))
                    throw new InvalidDataException($"Palette fingerprint collision while importing '{map.Id}'.");
            }
            else
            {
                tilesetsByPalette.Add(id, palette.Tileset with { Id = id, Image = imagePath });
                imageBytesByPath.Add(imagePath, image);
            }
            tilesetIdsByMap.Add(map.Id, id);
        }

        var sourceById = sourceMaps.ToDictionary(map => map.Id, StringComparer.Ordinal);
        var sourceByName = sourceMaps.ToDictionary(map => map.Name, StringComparer.Ordinal);
        LegacyMapFile? ResolveMap(string idOrName) =>
            sourceById.GetValueOrDefault(idOrName) ?? sourceByName.GetValueOrDefault(idOrName);
        var warps = sourceMaps.ToDictionary(map => map.Id, _ => new List<NativeWarp>(), StringComparer.Ordinal);
        var portals = sourceMaps.ToDictionary(map => map.Id, _ => new HashSet<NativePoint>(), StringComparer.Ordinal);
        foreach (var source in sourceMaps)
        foreach (var (warp, index) in source.World.Warps.Select((warp, index) => (warp, index)))
        {
            var target = ResolveMap(warp.DestinationMap);
            int destinationIndex = warp.DestinationWarpId;
            if (target is null || destinationIndex < 0 || destinationIndex >= target.World.Warps.Count)
                continue;

            var destination = target.World.Warps[destinationIndex];
            bool reciprocal = ResolveMap(destination.DestinationMap)?.Id == source.Id &&
                destination.DestinationWarpId == index;
            var at = new NativePoint(warp.X, warp.Y);
            warps[source.Id].Add(new($"warp-{index}", at, target.Id, $"warp-{destinationIndex}", !reciprocal));
            portals[source.Id].Add(at);
        }

        var connections = sourceMaps.ToDictionary(map => map.Id, _ => new List<NativeConnection>(), StringComparer.Ordinal);
        foreach (var source in sourceMaps)
        foreach (var connection in source.World.Connections)
        {
            var target = ResolveMap(connection.DestinationMap);
            if (target is null) continue;
            bool reciprocal = target.World.Connections.Any(candidate =>
                ResolveMap(candidate.DestinationMap)?.Id == source.Id &&
                candidate.Direction == TerrainRules.Opposite(connection.Direction) &&
                candidate.Offset == -connection.Offset);
            connections[source.Id].Add(new(ToNativeFacing(connection.Direction), target.Id, connection.Offset, !reciprocal));
        }

        var maps = sourceMaps.Select(source => ImportMap(
            source, tilesetsByPalette[tilesetIdsByMap[source.Id]], warps[source.Id], portals[source.Id],
            connections[source.Id])).ToArray();
        string projectId = $"legacy-{Slug(sourceMaps[0].Name)}";
        string projectName = sourceMaps.Count == 1
            ? $"Imported {sourceMaps[0].DisplayName}"
            : $"Imported map set ({sourceMaps.Count})";
        var project = new NativeProject(NativeContentJson.SchemaVersion, projectId, projectName,
            tilesetsByPalette.Values.OrderBy(tileset => tileset.Id, StringComparer.Ordinal).ToArray(), maps);
        if (campaign is not null)
        {
            project = project with
            {
                Id = $"campaign-{Slug(sourceMaps[0].Name)}",
                Name = sourceMaps[0].DisplayName + " · Campaign",
                Maps = maps.Select(map => LinkActors(sourceById[map.Id], map, campaign, centers!)).ToArray()
            };
            // Prueba los enlaces antes de crear el directorio. Un guion no soportado debe
            // identificar al actor afectado, sin dejar un proyecto a medio convertir.
            NativeWorldAdapter.Adapt(project, new string('0', 64), sourceMaps.Select(source => source.World), campaign);
        }

        else
        {
            foreach (var source in sourceMaps)
            {
                if (!source.Contract.Header.TryGetProperty("object_events", out var objects) ||
                    objects.ValueKind != System.Text.Json.JsonValueKind.Array) continue;
                foreach (var obj in objects.EnumerateArray())
                {
                    if (!obj.TryGetProperty("graphics_id", out var graphic) || graphic.ToString() != "OBJ_EVENT_GFX_CUTTABLE_TREE" ||
                        !obj.TryGetProperty("script", out var script) || script.ToString() != "EventScript_CutTree" ||
                        !obj.TryGetProperty("flag", out var flag) || !flag.ToString().StartsWith("FLAG_TEMP_", StringComparison.Ordinal))
                        continue;
                    int x = obj.GetProperty("x").GetInt32(), y = obj.GetProperty("y").GetInt32();
                    project = ForgeWorkspace.PlaceCutTree(project, source.Id, $"tree-{x}-{y}", new(x, y));
                }
            }
        }

        bool createdDirectory = !Directory.Exists(directory);
        if (createdDirectory) Directory.CreateDirectory(directory);
        else if (Directory.EnumerateFileSystemEntries(directory).Any())
            throw new IOException("Choose a new or empty folder for the native Forge project.");

        var writtenImages = new List<string>();
        try
        {
            foreach (var (path, image) in imageBytesByPath)
            {
                string destination = Path.Combine(directory, path);
                NativeContentFiles.ReplaceFile(destination, image, overwrite: false);
                writtenImages.Add(destination);
            }
            var file = ForgeWorkspace.Save(Path.Combine(directory, "project.json"), project, expectedFingerprint: "");
            var summaries = sourceMaps.Select(source => new LegacyMapImportSummary(
                source.Id,
                source.Width,
                source.Height,
                warps[source.Id].Count,
                warps[source.Id].Count(warp => warp.OneWay),
                source.World.Warps.Count - warps[source.Id].Count,
                (source.Contract.Header.TryGetProperty("connections", out var links) &&
                    links.ValueKind == System.Text.Json.JsonValueKind.Array ? links.GetArrayLength() : 0) - connections[source.Id].Count,
                campaign is null ? source.World.Objects.Count - project.Maps.Single(map => map.Id == source.Id).Actors.Length : 0,
                source.World.CoordEvents.Count,
                BackgroundEventCount(source))).ToArray();
            return new(file, summaries);
        }
        catch
        {
            foreach (string image in writtenImages)
                if (File.Exists(image)) File.Delete(image);
            if (createdDirectory && Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
            throw;
        }
    }

    private static NativeMap ImportMap(
        LegacyMapFile source,
        NativeTileset tileset,
        IReadOnlyList<NativeWarp> warps,
        IReadOnlySet<NativePoint> portals,
        IReadOnlyList<NativeConnection> connections)
    {
        int size = checked(source.Width * source.Height);
        var ground = new string?[size];
        var foreground = new string?[size];
        var terrain = new NativeTerrain[size];
        var elevations = new byte[size];
        var tileIds = tileset.Tiles.Select(tile => tile.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var cell in source.World.Cells)
        {
            int index = cell.Y * source.Width + cell.X;
            string tile = MetatileId(cell.MetatileId);
            if (!tileIds.Contains(tile))
                throw new InvalidDataException($"Metatile '{tile}' is missing from the imported palette for '{source.Id}'.");
            if (tileIds.Contains(tile + "-base") && tileIds.Contains(tile + "-front"))
            {
                ground[index] = tile + "-base";
                foreground[index] = tile + "-front";
            }
            else
            {
                ground[index] = tile;
            }

            terrain[index] = NativeWorldAdapter.ProjectTerrain(cell);
            elevations[index] = cell.Elevation;
        }

        foreach (var portal in portals)
        {
            if (source.World.Cell(portal.X, portal.Y) is null)
                throw new InvalidDataException($"Warp in '{source.Id}' is outside its layout.");
            terrain[portal.Y * source.Width + portal.X] = NativeTerrain.Portal;
        }

        NativePoint spawn = source.World.Cells
            .Where(cell => !portals.Contains(new(cell.X, cell.Y)) &&
                terrain[cell.Y * source.Width + cell.X] is NativeTerrain.Walk or NativeTerrain.Grass or NativeTerrain.EncounterGround)
            .OrderBy(cell => Math.Abs(cell.X - source.Width / 2) + Math.Abs(cell.Y - source.Height / 2))
            .ThenBy(cell => cell.Y)
            .ThenBy(cell => cell.X)
            .Select(cell => new NativePoint(cell.X, cell.Y))
            .FirstOrDefault();
        int spawnIndex = spawn.Y * source.Width + spawn.X;
        if (source.World.Cells.Count == 0 || terrain[spawnIndex] is not (NativeTerrain.Walk or NativeTerrain.Grass or NativeTerrain.EncounterGround))
            throw new InvalidDataException($"Map '{source.Id}' has no safe native spawn cell.");

        var layers = new List<NativeLayer> { new("ground", false, ground) };
        if (foreground.Any(tile => tile is not null))
            layers.Add(new("canopy", true, foreground));
        string? music = source.Contract.Header.TryGetProperty("music", out var value) &&
            value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() : null;
        return new(source.Id, source.DisplayName, source.Width, source.Height, tileset.Id, spawn,
            terrain, layers.ToArray())
        {
            Elevations = elevations,
            CampaignMusic = music,
            Lighting = source.Contract.Header.TryGetProperty("requires_flash", out var flash) &&
                flash.ValueKind == System.Text.Json.JsonValueKind.True ? new NativeLighting(32) : null,
            Warps = [.. warps],
            Connections = [.. connections]
        };
    }

    private static NativeFacing ToNativeFacing(Facing direction) => direction switch
    {
        Facing.Up => NativeFacing.Up,
        Facing.Down => NativeFacing.Down,
        Facing.Left => NativeFacing.Left,
        Facing.Right => NativeFacing.Right,
        _ => throw new InvalidDataException("Unsupported connection direction.")
    };

    private static int BackgroundEventCount(LegacyMapFile source) =>
        source.Contract.Header.TryGetProperty("bg_events", out var events) &&
        events.ValueKind == System.Text.Json.JsonValueKind.Array ? events.GetArrayLength() : 0;

    private static string Slug(string value) =>
        string.Concat(value.Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();
}
