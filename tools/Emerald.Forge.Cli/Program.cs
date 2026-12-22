using System.Globalization;
using System.Text;
using System.Text.Json;
using Emerald.Content;
using Emerald.Forge.Core;

return ForgeCli.Run(args);

internal static class ForgeCli
{
    private const string Help = """
        Emerald Forge

        Select a source with --project <project.json> or --legacy <checkout>. Add --json to any command.
          project init ID --tileset <tileset.json> --map ID --size WIDTHxHEIGHT [--name NAME]
          project from-legacy MAP --legacy CHECKOUT --output NEW_FOLDER
          project import-legacy MAP... --legacy CHECKOUT --output NEW_FOLDER
          project adapt-campaign MAP... --legacy CHECKOUT --output NEW_FOLDER
          campaign build --project RECIPE.json --output FOLDER [--legacy CHECKOUT]
          demo create --legacy CHECKOUT --output NEW_FOLDER
          demo ranger-trial --legacy CHECKOUT --output NEW_FOLDER
          catalog contracts                 # Action, condition and map-entry fields, comparisons and badges
          catalog trainers [SEARCH]          # Integrated campaign roster symbols (read only)
          catalog species [SEARCH]           # Find a valid species ID
          catalog items [SEARCH]             # Find the numeric item ID for a name or symbol
          project inspect                    # Maps, connections, actors, trainers and events
          project trainer ID                 # Inspect a local trainer and party
          project put-trainer TRAINER.json   # Create or replace by ID, preserving other trainers
          map list
          map inspect MAP
          map cell MAP X Y
          map create MAP --size WIDTHxHEIGHT [--name NAME] [--tileset ID]
          map lighting MAP LIGHTING.json|clear
          map music MAP MUS_ID|clear
          map shop MAP [SHOP.json]
          map encounters MAP land|water|old-rod TABLE.json|clear
          map apply MAP CHANGES.json [--dry-run] [--expected-hash SHA256]
          map place-prefab MAP PREFAB INSTANCE --at X,Y
          map move-prefab MAP INSTANCE --at X,Y
          map replace-prefab MAP INSTANCE PREFAB
          map remove-prefab MAP INSTANCE
          map paint-terrain MAP BRUSH --region X,Y,W,H [--erase]
          map override MAP CELL.json
          map clear-overrides MAP --at X,Y
          map connect MAP TARGET DIRECTION [--offset CELLS]
          map disconnect MAP DIRECTION
          map link-warps MAP WARP TARGET TARGET_WARP --at X,Y --to X,Y
          map unlink-warps MAP WARP
          map cell-variants MAP [JSON|clear]
          map cycling MAP allow|deny|inherit
          map place-floor-drop MAP TARGET --at X,Y --to X,Y [--crossing walking|running|cycling [--bike mach|acro] [--minimum-speed 1..3] [--continuous]]
          map remove-floor-drop MAP --at X,Y
          map place-cut-tree MAP ACTOR --at X,Y
          map place-rock MAP ACTOR --at X,Y (--graphics SPRITE | --tile TILE)
          map put-actor MAP ACTOR.json [--previous ID]
          map remove-actor MAP ACTOR
          map event MAP EVENT                 # Inspect one complete event, including nested actions
          map put-event MAP EVENT.json        # Create or replace, including movement and condition branches
          map entry MAP [ENTRY.json|clear]    # Inspect, replace or remove native onTransition
          # put-event, put-trainer and entry writes accept --dry-run and --expected-hash SHA256
          map set-dialogue MAP EVENT ACTION_PATH TEXT [--dry-run] [--expected-hash SHA256]
            Use zero-based action paths, e.g. 0/otherwise/1, 0/option:yes/1 or 0/onWin/1.
            See catalog contracts for branch names. Separate pages with a blank line.
          map remove-event MAP EVENT
          map render MAP --output FILE.png [--grid] [--collision] [--elevation] [--markers] [--crop X,Y,W,H] [--scale 1-8]
          world apply CHANGES.json [--dry-run] [--expected-hash SHA256]
          world validate
          tileset list
          tileset inspect TILESET [--output FILE.png]
          prefab list
          prefab inspect PREFAB [--output FILE.png] [--scale 1-8]
          prefab extract MAP PREFAB --legacy CHECKOUT --region X,Y,W,H --output FILE.json [--name NAME] [--category NAME] [--anchor X,Y]
          prefab add FILE.json
          terrain list
          terrain inspect BRUSH
          actors list --legacy CHECKOUT
          music list --legacy CHECKOUT [--game FILE.exe]
          content build --output DIRECTORY
          map playtest MAP [--spawn X,Y] [--game FILE.exe] [--output DIRECTORY]
        """;

    public static int Run(string[] args)
    {
        bool json = args.Contains("--json", StringComparer.Ordinal);
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            if (args.Length == 0 || args is ["--help"] or ["help"])
            {
                Console.WriteLine(Help);
                return 0;
            }
            var options = new Arguments(args);
            options.CheckForCommand();
            var result = Execute(options);
            Print(new { ok = true, result }, json);
            return 0;
        }
        catch (NativeContentException failure)
        {
            Print(new { ok = false, diagnostics = failure.Diagnostics }, json);
            return 2;
        }
        catch (Exception failure) when (failure is IOException or InvalidDataException or JsonException or
            ArgumentException or InvalidOperationException or NotSupportedException or OverflowException or KeyNotFoundException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            string code = failure switch
            {
                ForgeConflictException => "write-conflict",
                JsonException or NotSupportedException => "invalid-json",
                KeyNotFoundException => "unknown-id",
                _ => "forge-error"
            };
            Print(new { ok = false, diagnostics = new[] { new ContentDiagnostic(code, "forge", failure.Message) } }, json);
            return 2;
        }
    }

    private static object Execute(Arguments fields)
    {
        if (fields.Positionals is ["catalog", ..])
            return ForgeCatalog.Describe(fields.Positionals);

        if (fields.Positionals is ["campaign", "build"])
        {
            string manifest = CampaignBuild.Stage(fields.Require("project"), fields.Require("output"), fields.Get("legacy"));
            return new { manifest };
        }
        if (fields.Get("legacy") is { } legacy)
        {
            if (fields.Get("project") is not null) throw new ArgumentException("Choose one content source.");
            return Legacy(fields, legacy);
        }
        string path = fields.Require("project");
        var verb = fields.Positionals;
        if (verb is ["project", "init", var id])
        {
            var (width, height) = Size(fields.Require("size"));
            var tileset = NativeContentFiles.Parse<NativeTileset>(
                NativeContentFiles.Read(fields.Require("tileset"), NativeContentValidation.MaxDocumentBytes));
            var project = new NativeProject(NativeContentJson.SchemaVersion, id, fields.Get("name") ?? id, [tileset], []);
            project = ForgeWorkspace.CreateMap(project, fields.Require("map"), fields.Require("map"), width, height, tileset.Id);
            return Write(fields, new(Path.GetFullPath(path), project, ""), project, [fields.Require("map")]);
        }
        var source = ForgeWorkspace.Open(path);
        return verb switch
        {
            ["project", "inspect"] => ForgeCatalog.Summarize(source),
            ["project", "trainer", var trainer] =>
                source.Project.Trainers?.FirstOrDefault(entry => entry.Id == trainer)
                ?? throw new KeyNotFoundException($"Unknown project trainer '{trainer}'."),
            ["project", "put-trainer", var file] => Write(fields, source,
                ForgeWorkspace.PutTrainer(source.Project, Read<NativeTrainerDefinition>(file)), []),
            ["map", "event", var map, var idOfEvent] =>
                ForgeWorkspace.Map(source.Project, map).Events.FirstOrDefault(entry => entry.Id == idOfEvent)
                ?? throw new KeyNotFoundException($"Unknown event '{idOfEvent}' on map '{map}'."),
            ["map", "entry", var map] => new { source.Fingerprint, ForgeWorkspace.Map(source.Project, map).OnTransition },
            ["map", "entry", var map, var file] => Write(fields, source,
                ForgeWorkspace.SetMapEntry(source.Project, map, file == "clear" ? null : Read<NativeMapEntry>(file)), [map]),
            ["map", "list"] => source.Project.Maps.Select(m => new { m.Id, m.Name, m.Width, m.Height, m.Tileset, m.Spawn }),
            ["map", "inspect", var map] => new { source.Fingerprint, map = ForgeWorkspace.Map(source.Project, map) },
            ["map", "cell", var map, var x, var y] => Cell(source.Project, map, Int(x), Int(y)),
            ["map", "create", var map] => Create(fields, source, map),
            ["map", "shop", var map] => ForgeWorkspace.Map(source.Project, map).Shop
                ?? throw new ArgumentException($"maps/{map}/shop: no native shop configured."),
            ["map", "shop", var map, var file] => Write(fields, source,
                ForgeWorkspace.SetShop(source.Project, map, Read<NativeShop>(file)), [map]),
            ["map", "lighting", var map, var settings] => Write(fields, source,
                ForgeWorkspace.SetLighting(source.Project, map, settings == "clear" ? null : Read<NativeLighting>(settings)), [map]),
            ["map", "cell-variants", var map] => new { variants = ForgeWorkspace.Map(source.Project, map).CellVariants },
            ["map", "cell-variants", var map, var file] => Write(fields, source,
                ForgeWorkspace.SetCellVariants(source.Project, map, file == "clear" ? null : Read<NativeCellVariant[]>(file)), [map]),
            ["map", "cycling", var map, var setting] => Write(fields, source,
                ForgeWorkspace.SetCycling(source.Project, map, setting switch
                {
                    "allow" => true, "deny" => false, "inherit" => null,
                    _ => throw new ArgumentException("Choose allow, deny or inherit.")
                }), [map]),
            ["map", "music", var map, var track] => Write(fields, source,
                ForgeWorkspace.SetCampaignMusic(source.Project, map, track == "clear" ? null : track), [map]),
            ["map", "encounters", var map, var method, var table] => SetEncounterTable(fields, source, map, method, table),
            ["map", "apply", var map, var patch] =>
                Write(fields, source, ForgeWorkspace.Apply(source.Project, map, Read<ForgeChanges>(patch)), [map]),
            ["map", "place-cut-tree", var map, var actor] => Write(fields, source,
                ForgeWorkspace.PlaceCutTree(source.Project, map, actor, Point(fields.Require("at"))), [map]),
            ["map", "place-rock", var map, var actor] => Write(fields, source,
                ForgeWorkspace.PlaceRockObstacle(source.Project, map, actor, Point(fields.Require("at")),
                    graphics: fields.Get("graphics"), tile: fields.Get("tile")), [map]),
            ["map", "place-prefab", var map, var prefab, var instance] => Write(fields, source,
                ForgeWorkspace.PlacePrefab(source.Project, map, prefab, instance, Point(fields.Require("at"))), [map]),
            ["map", "move-prefab", var map, var instance] => Write(fields, source,
                ForgeWorkspace.MovePrefab(source.Project, map, instance, Point(fields.Require("at"))), [map]),
            ["map", "replace-prefab", var map, var instance, var prefab] => Write(fields, source,
                ForgeWorkspace.ReplacePrefab(source.Project, map, instance, prefab), [map]),
            ["map", "remove-prefab", var map, var instance] => Write(fields, source,
                ForgeWorkspace.RemovePrefab(source.Project, map, instance), [map]),
            ["map", "paint-terrain", var map, var brush] => PaintTerrain(fields, source, map, brush),
            ["map", "override", var map, var edit] => Write(fields, source,
                ForgeWorkspace.OverrideCell(source.Project, map, Read<NativeCellOverride>(edit)), [map]),
            ["map", "clear-overrides", var map] => Write(fields, source,
                ForgeWorkspace.ClearOverrides(source.Project, map, Point(fields.Require("at"))), [map]),
            ["map", "connect", var map, var target, var direction] => Write(fields, source,
                ForgeWorkspace.ConnectMaps(source.Project, map, target, Direction(direction), Int(fields.Get("offset") ?? "0")), [map, target]),
            ["map", "disconnect", var map, var direction] => Write(fields, source,
                ForgeWorkspace.DisconnectMaps(source.Project, map, Direction(direction)), [map]),
            ["map", "link-warps", var map, var warp, var target, var targetWarp] => Write(fields, source,
                ForgeWorkspace.LinkWarps(source.Project, map, warp, Point(fields.Require("at")), target, targetWarp, Point(fields.Require("to"))), [map, target]),
            ["map", "place-floor-drop", var map, var target] => Write(fields, source,
                ForgeWorkspace.SetFloorDrop(source.Project, map, FloorDrop(fields, target)), [map]),
            ["map", "remove-floor-drop", var map] => Write(fields, source,
                ForgeWorkspace.RemoveFloorDrop(source.Project, map, Point(fields.Require("at"))), [map]),
            ["map", "unlink-warps", var map, var warp] => Write(fields, source, ForgeWorkspace.UnlinkWarps(source.Project, map, warp),
                [map, ForgeWorkspace.Map(source.Project, map).Warps.Single(w => w.Id == warp).Map]),
            ["map", "put-actor", var map, var actor] => Write(fields, source,
                ForgeWorkspace.PutActor(source.Project, map, Read<NativeActor>(actor), fields.Get("previous")), [map]),
            ["map", "remove-actor", var map, var actor] => Write(fields, source, ForgeWorkspace.RemoveActor(source.Project, map, actor), [map]),
            ["map", "put-event", var map, var entry] => Write(fields, source, ForgeWorkspace.PutEvent(source.Project, map, Read<NativeEvent>(entry)), [map]),
            ["map", "set-dialogue", var map, var entry, var actionPath, var text] => Write(fields, source,
                ForgeWorkspace.SetDialogue(source.Project, map, entry, actionPath, text), [map]),
            ["map", "remove-event", var map, var entry] => Write(fields, source, ForgeWorkspace.RemoveEvent(source.Project, map, entry), [map]),
            ["world", "apply", var patch] => ApplyWorld(fields, source, Read<Dictionary<string, ForgeChanges>>(patch)),
            ["map", "render", var map] => Render(fields, ForgeWorkspace.Render(source, map, fields.Render), map),
            ["world", "validate"] => Verify(source),
            ["tileset", "list"] => source.Project.Tilesets.Select(t => new { t.Id, t.Image, t.Provenance, tiles = t.Tiles.Length }),
            ["tileset", "inspect", var tilesetId] => InspectTileset(fields, source, tilesetId),
            ["prefab", "list"] => source.Project.Prefabs.Select(p => new { p.Id, p.Name, p.Category, p.Tileset, p.Width, p.Height, p.Anchor }),
            ["prefab", "inspect", var prefab] => InspectPrefab(fields, source, prefab),
            ["prefab", "add", var file] => Write(fields, source,
                ForgeWorkspace.WithResources(source.Project, [Read<NativePrefab>(file)], []), []),
            ["terrain", "list"] => source.Project.TerrainBrushes.Select(t => new { t.Id, t.Name, t.Category, t.Tileset, t.Kind, t.Navigation }),
            ["terrain", "inspect", var brush] => ForgeWorkspace.TerrainBrush(source.Project, brush),
            ["content", "build"] => new { manifest = ForgeWorkspace.Build(source, fields.Require("output")) },
            ["map", "playtest", var map] => Playtest(fields, source, map),
            _ => throw new ArgumentException("Unknown command. Run forge --help for available commands.")
        };
    }

    private static object Legacy(Arguments fields, string root) => fields.Positionals switch
    {
        ["project", "from-legacy", var map] => new
        {
            LegacyWorkspace.InitializeProject(LegacyWorkspace.Open(root, map), fields.Require("output")).Path
        },
        ["project", "import-legacy", .. var maps] => ImportLegacyProject(fields, root, maps),
        ["project", "adapt-campaign", .. var maps] => LegacyWorkspace.AdaptCampaign(root, maps, fields.Require("output")),
        ["demo", "create"] => new { ExistingArtDemo.Create(root, fields.Require("output")).Path },
        ["demo", "ranger-trial"] => new { ExistingArtDemo.Create(root, fields.Require("output"), rangerTrial: true).Path },
        ["map", "list"] => LegacyWorkspace.List(root),
        ["map", "inspect", var map] => LegacyInformation(LegacyWorkspace.Open(root, map)),
        ["map", "cell", var map, var x, var y] => LegacyCell(LegacyWorkspace.Open(root, map), Int(x), Int(y)),
        ["map", "render", var map] => Render(fields, LegacyWorkspace.Render(LegacyWorkspace.Open(root, map), fields.Render), map),
        ["tileset", "list"] => LegacyWorkspace.List(root),
        ["tileset", "inspect", var map] => InspectLegacyTileset(fields, root, map),
        ["prefab", "extract", var map, var prefab] => ExtractPrefab(fields, root, map, prefab),
        ["prefab", "list", var map] => LegacyWorkspace.Prefabs(LegacyWorkspace.Open(root, map)),
        ["terrain", "list", var map] => LegacyWorkspace.TerrainBrushes(LegacyWorkspace.Open(root, map)),
        ["actors", "list"] => GameArtwork.ListActors(root).Select(actor => new { id = actor.GraphicsId, actor.Width, actor.Height, actor.Texture }),
        ["music", "list"] => GameMusic.ListTracks(root, fields.Get("game")),
        _ => throw new ArgumentException("This command is unavailable for a legacy checkout. Run forge --help for available commands.")
    };

    private static object ImportLegacyProject(Arguments fields, string root, string[] maps)
    {
        if (maps.Length == 0) throw new ArgumentException("Select at least one imported map.");
        var result = LegacyWorkspace.InitializeMapProject(
            maps.Select(map => LegacyWorkspace.Open(root, map)).ToArray(),
            fields.Require("output"));
        return new
        {
            project = result.Project.Path,
            maps = result.Maps,
            scope = "Exact imported layout, artwork, terrain, collision, elevation and internal warps. Non-reciprocal source entrances remain one-way; source actors, scripts, encounters and external links require native authoring."
        };
    }

    private static object InspectLegacyTileset(Arguments fields, string root, string id)
    {
        var palette = LegacyWorkspace.TilePalette(LegacyWorkspace.Open(root, id));
        var output = fields.Get("output");
        if (output is not null) WriteImage(output, palette.Image);
        return new { tileset = palette.Tileset, output };
    }

    private static object SetEncounterTable(Arguments fields, ForgeProjectFile source, string map, string method, string path)
    {
        NativeEncounterMethod encounterMethod = method switch
        {
            "land" => NativeEncounterMethod.Land,
            "water" => NativeEncounterMethod.Water,
            "old-rod" => NativeEncounterMethod.OldRod,
            _ => throw new ArgumentException("Encounter method must be land, water or old-rod.")
        };
        NativeWildEncounterTable? table = path == "clear" ? null : Read<NativeWildEncounterTable>(path);
        return Write(fields, source, ForgeWorkspace.SetEncounterTable(source.Project, map, encounterMethod, table), [map]);
    }

    private static object LegacyInformation(LegacyMapFile map) =>
        new { map.Id, map.Name, map.DisplayName, map.Width, map.Height, map.AtlasName, map.Markers, map.World.Connections };

    private static object LegacyCell(LegacyMapFile map, int x, int y) => new
    {
        map.Id,
        cell = map.Cell(x, y) ?? throw new ArgumentOutOfRangeException(nameof(x), "The cell is outside the map."),
        artwork = map.ArtworkAt(x, y),
        entities = map.Markers.Where(m => m.X == x && m.Y == y)
    };

    private static object Cell(NativeProject project, string id, int x, int y)
    {
        var source = ForgeWorkspace.Map(project, id);
        var map = ForgeWorkspace.MaterializeMap(project, id);
        var point = new NativePoint(x, y);
        if (!map.Contains(point)) throw new ArgumentOutOfRangeException(nameof(x), "The cell is outside the map.");
        int index = map.Index(point);
        return new { map.Id, x, y, terrain = map.Terrain[index], elevation = map.ElevationAt(index),
            layers = map.Layers.Select(l => new { l.Id, l.Foreground, tile = l.Tiles[index] }),
            prefabs = source.PrefabInstances.Where(p => ForgeWorkspace.Footprint(ForgeWorkspace.Prefab(project, p.Prefab), p.At).Contains(point)),
            brushes = source.Authoring?.Terrain.Where(t => t.Cells.Contains(point)).Select(t => t.Brush).ToArray() ?? [],
            actors = map.Actors.Where(a => a.At == point), warps = map.Warps.Where(w => w.At == point),
            stepTriggers = (map.StepTriggers ?? []).Where(trigger => trigger.At == point),
            interactPoints = (map.InteractPoints ?? []).Where(entry => entry.At == point) };
    }

    private static object InspectPrefab(Arguments fields, ForgeProjectFile source, string id)
    {
        var prefab = ForgeWorkspace.Prefab(source.Project, id);
        string? output = fields.Get("output");
        if (output is not null) output = WriteImage(output, ScalePreview(fields, ForgeWorkspace.RenderPrefab(source, prefab)));
        else if (fields.Has("scale")) throw new ArgumentException("Choose --output FILE.png when scaling a prefab preview.");
        return new { prefab, output };
    }

    private static object ExtractPrefab(Arguments fields, string root, string map, string id)
    {
        var prefab = LegacyWorkspace.ExtractPrefab(LegacyWorkspace.Open(root, map), id, fields.Get("name") ?? id,
            fields.Get("category") ?? "Structures", Region(fields.Require("region")),
            fields.Get("anchor") is { } anchor ? Point(anchor) : new(0, 0));
        string output = Path.GetFullPath(fields.Require("output"));
        NativeContentFiles.ReplaceFile(output, NativeContentFiles.Encode(prefab), overwrite: false);
        return new { prefab, output };
    }

    private static object PaintTerrain(Arguments fields, ForgeProjectFile source, string map, string brush)
    {
        var region = Region(fields.Require("region"));
        var project = ForgeWorkspace.PaintTerrain(source.Project, map, brush, new(region.X, region.Y),
            new(checked(region.X + region.Width - 1), checked(region.Y + region.Height - 1)), fields.Has("erase"));
        return Write(fields, source, project, [map]);
    }

    private static object Create(Arguments fields, ForgeProjectFile source, string id)
    {
        var (width, height) = Size(fields.Require("size"));
        string tileset = fields.Get("tileset") ?? source.Project.Tilesets.FirstOrDefault()?.Id ??
            throw new ArgumentException("Provide a tileset to create a map.");
        var project = ForgeWorkspace.CreateMap(source.Project, id, fields.Get("name") ?? id, width, height, tileset);
        return Write(fields, source, project, [id]);
    }

    private static object ApplyWorld(Arguments fields, ForgeProjectFile source, Dictionary<string, ForgeChanges> changes)
    {
        var project = source.Project;
        var ids = changes.Keys.Order(StringComparer.Ordinal).ToArray();
        if (ids.Length == 0) throw new ArgumentException("The world patch has no map edits.");
        foreach (string id in ids) project = ForgeWorkspace.Apply(project, id, changes[id]);
        return Write(fields, source, project, ids);
    }

    private static object Write(Arguments fields, ForgeProjectFile source, NativeProject project, string[] affected)
    {
        if (fields.Get("expected-hash") is { } expected &&
            !expected.Equals(source.Fingerprint, StringComparison.OrdinalIgnoreCase)) throw new ForgeConflictException();
        bool preview = fields.Has("dry-run");
        var changed = source with { Project = project };
        if (preview) Verify(changed);
        else changed = ForgeWorkspace.Save(source.Path, project, source.Fingerprint);
        return new { dryRun = preview, source.Path, fingerprint = changed.Fingerprint, maps = affected };
    }

    private static object Verify(ForgeProjectFile source)
    {
        var diagnostics = ForgeWorkspace.Validate(source);
        if (diagnostics.Count > 0) throw new NativeContentException(diagnostics);
        return new { project = source.Project.Id, maps = source.Project.Maps.Length, diagnostics };
    }

    private static object InspectTileset(Arguments fields, ForgeProjectFile source, string id)
    {
        var tileset = ForgeWorkspace.Tileset(source.Project, id);
        string? output = fields.Get("output");
        if (output is not null) WriteImage(output, ForgeWorkspace.Palette(source, id));
        return new { tileset, output };
    }

    private static object Render(Arguments fields, ForgeImage image, string map)
    {
        if (fields.Get("crop") is { } crop)
        {
            int[] values = crop.Split(',').Select(Int).ToArray();
            const int cell = NativeContentJson.CellSize;
            if (values.Length != 4 || values.Any(v => v is < 0 or > 4096))
                throw new ArgumentException("Use --crop X,Y,WIDTH,HEIGHT in map cells.");
            image = ForgeWorkspace.Crop(image, values[0] * cell, values[1] * cell, values[2] * cell, values[3] * cell);
        }
        image = ScalePreview(fields, image);
        string output = WriteImage(fields.Require("output"), image);
        return new { map, output, image.Width, image.Height };
    }

    private static ForgeImage ScalePreview(Arguments fields, ForgeImage image)
    {
        int scale = Int(fields.Get("scale") ?? "1");
        if (scale is < 1 or > 8) throw new ArgumentException("Choose an integer preview scale from 1 to 8.");
        if (scale == 1) return image;
        int width = image.Width * scale, height = image.Height * scale;
        if (width > 4096 || height > 4096) throw new ArgumentException("Crop the preview before scaling beyond 4096 pixels.");
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            image.Rgba.AsSpan((y / scale * image.Width + x / scale) * 4, 4).CopyTo(pixels.AsSpan((y * width + x) * 4, 4));
        return new(width, height, pixels);
    }

    private static string WriteImage(string path, ForgeImage image)
    {
        path = Path.GetFullPath(path);
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a .png output path.");
        NativeContentFiles.ReplaceFile(path, ForgePng.Write(image));
        return path;
    }

    private static object Playtest(Arguments fields, ForgeProjectFile source, string id)
    {
        NativePoint? spawn = fields.Get("spawn") is { } coordinates ? Point(coordinates) : null;
        string? root = Checkout();
        string game = fields.Get("game") ?? Path.Combine(root ?? "", "build", "windows-x64", "PokemonEmeraldDefinitive.exe");
        string directory = fields.Get("output") ?? Path.Combine(root ?? "", ".artifacts", "forge", source.Project.Id);
        var test = ForgeWorkspace.PreparePlaytest(source, id, game, directory, spawn);
        return new { test.Game, test.Manifest, test.Map, test.Spawn, process = test.Launch() };
    }

    private static string? Checkout()
    {
        for (var current = new DirectoryInfo(Environment.CurrentDirectory); current is not null; current = current.Parent)
            if (File.Exists(Path.Combine(current.FullName, "src", "Emerald.Godot", "project.godot"))) return current.FullName;
        return null;
    }

    private static T Read<T>(string path) where T : class =>
        NativeContentFiles.Parse<T>(NativeContentFiles.Read(path, NativeContentValidation.MaxDocumentBytes));

    private static (int Width, int Height) Size(string value)
    {
        var parts = value.Split('x');
        if (parts.Length != 2) throw new ArgumentException("Use --size WIDTHxHEIGHT.");
        return (Int(parts[0]), Int(parts[1]));
    }

    private static NativePoint Point(string value) => value.Split(',').Select(Int).ToArray() switch
    {
        [var x, var y] => new(x, y),
        _ => throw new ArgumentException("Specify coordinates as X,Y.")
    };

    private static NativeFacing Direction(string value) => Enum.TryParse<NativeFacing>(value, ignoreCase: true, out var direction) &&
        Enum.GetNames<NativeFacing>().Contains(value, StringComparer.OrdinalIgnoreCase) ? direction :
        throw new ArgumentException("Choose up, down, left or right.");

    private static NativeFloorDrop FloorDrop(Arguments fields, string target)
    {
        var drop = new NativeFloorDrop(Point(fields.Require("at")), target, Point(fields.Require("to")));
        if (fields.Get("crossing") is not { } mode)
        {
            if (fields.Has("bike") || fields.Has("minimum-speed") || fields.Has("continuous"))
                throw new ArgumentException("Provide --crossing before defining its movement requirements.");
            return fields.Has("allow-running") ? drop with { AllowRunningCrossing = true } : drop;
        }
        if (fields.Has("allow-running")) throw new ArgumentException("Choose a single crossing rule.");
        var kind = mode switch
        {
            "walking" => NativeCrossingMode.Walking,
            "running" => NativeCrossingMode.Running,
            "cycling" => NativeCrossingMode.Cycling,
            _ => throw new ArgumentException("Choose walking, running or cycling.")
        };
        NativeBikeKind? bicycle = fields.Get("bike") switch
        {
            "mach" => NativeBikeKind.Mach, "acro" => NativeBikeKind.Acro, null => null,
            _ => throw new ArgumentException("Choose mach or acro.")
        };
        int speed = fields.Get("minimum-speed") is { } minimum ? Int(minimum) : kind == NativeCrossingMode.Cycling ? 1 : 0;
        return drop with { Crossing = new NativeFloorCrossing(kind, bicycle, speed, fields.Has("continuous")) };
    }

    private static NativeRegion Region(string value) => value.Split(',').Select(Int).ToArray() switch
    {
        [var x, var y, > 0 and var width, > 0 and var height] => new(x, y, width, height),
        _ => throw new ArgumentException("Specify a region as X,Y,WIDTH,HEIGHT with positive dimensions.")
    };

    private static int Int(string value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
        ? number : throw new ArgumentException($"Expected an integer, received '{value}'.");

    private static void Print<T>(T data, bool json)
    {
        if (json)
        {
            Console.WriteLine(JsonSerializer.Serialize(data, NativeContentJson.Options));
            return;
        }
        var result = JsonSerializer.SerializeToElement(data, NativeContentJson.Options);
        if (result.TryGetProperty("diagnostics", out var issues))
            foreach (var issue in issues.EnumerateArray())
                Console.Error.WriteLine($"{issue.GetProperty("code").GetString()} · {issue.GetProperty("location").GetString()}: {issue.GetProperty("message").GetString()}");
        else if (result.GetProperty("result") is { ValueKind: JsonValueKind.Array } rows)
            foreach (var row in rows.EnumerateArray()) Console.WriteLine($"{row.GetProperty("id").GetString()}  {row}");
        else Console.WriteLine(JsonSerializer.Serialize(result.GetProperty("result"), NativeContentJson.Options));
    }

    private sealed class Arguments
    {
        private static readonly HashSet<string> Switches = ["json", "dry-run", "grid", "collision", "elevation", "markers", "erase", "allow-running", "continuous"];
        private static readonly HashSet<string> ValueOptions =
            ["project", "legacy", "tileset", "name", "map", "size", "expected-hash", "output", "crop", "spawn", "game", "at", "region", "anchor", "category", "offset", "to", "previous", "scale", "graphics", "tile", "crossing", "bike", "minimum-speed"];
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
        public string[] Positionals { get; }

        public Arguments(string[] arguments)
        {
            var positionals = new List<string>();
            for (int i = 0; i < arguments.Length; i++)
            {
                string token = arguments[i];
                if (!token.StartsWith("--", StringComparison.Ordinal))
                {
                    positionals.Add(token);
                    continue;
                }
                string key = token[2..];
                string value = "";
                if (!Switches.Contains(key))
                {
                    if (!ValueOptions.Contains(key)) throw new ArgumentException($"Unknown option '{token}'.");
                    if (++i == arguments.Length || arguments[i].StartsWith("--", StringComparison.Ordinal))
                        throw new ArgumentException($"Option '{token}' needs a value.");
                    value = arguments[i];
                }
                if (!_values.TryAdd(key, value)) throw new ArgumentException($"Option '{token}' was repeated.");
            }
            Positionals = positionals.ToArray();
        }

        public string? Get(string name) => _values.GetValueOrDefault(name);
        public string Require(string name) => Get(name) ?? throw new ArgumentException($"Provide --{name}.");
        public bool Has(string name) => _values.ContainsKey(name);
        public ForgeRenderOptions Render => new(Has("grid"), Has("collision"), Has("elevation"), Has("markers"));

        public void CheckForCommand()
        {
            string[] commandOptions = Positionals switch
            {
                ["project", "init", ..] => ["tileset", "name", "map", "size", "dry-run", "expected-hash"],
                ["project", "from-legacy" or "import-legacy" or "adapt-campaign", ..] or
                    ["campaign", "build"] or ["demo", "create" or "ranger-trial"] => ["output"],
                ["map", "create", ..] => ["tileset", "name", "size", "dry-run", "expected-hash"],
                ["map", "lighting" or "music" or "encounters" or "shop" or "cycling" or "cell-variants", ..] => ["dry-run", "expected-hash"],
                ["map", "apply", ..] or ["world", "apply", ..] => ["dry-run", "expected-hash"],
                ["map", "place-cut-tree" or "place-prefab" or "move-prefab" or "clear-overrides", ..] => ["at", "dry-run", "expected-hash"],
                ["map", "place-rock", ..] => ["at", "graphics", "tile", "dry-run", "expected-hash"],
                ["map", "replace-prefab" or "remove-prefab" or "override" or "unlink-warps", ..] or ["prefab", "add", ..] => ["dry-run", "expected-hash"],
                ["map", "paint-terrain", ..] => ["region", "erase", "dry-run", "expected-hash"],
                ["map", "connect", ..] => ["offset", "dry-run", "expected-hash"],
                ["map", "disconnect", ..] => ["dry-run", "expected-hash"],
                ["map", "link-warps", ..] => ["at", "to", "dry-run", "expected-hash"],
                ["map", "place-floor-drop", ..] => ["at", "to", "allow-running", "crossing", "bike", "minimum-speed", "continuous", "dry-run", "expected-hash"],
                ["map", "remove-floor-drop", ..] => ["at", "dry-run", "expected-hash"],
                ["map", "put-actor", ..] => ["previous", "dry-run", "expected-hash"],
                ["project", "put-trainer", _] or ["map", "entry", _, _] => ["dry-run", "expected-hash"],
                ["map", "put-event" or "set-dialogue" or "remove-actor" or "remove-event", ..] => ["dry-run", "expected-hash"],
                ["prefab", "extract", ..] => ["region", "output", "name", "category", "anchor"],
                ["map", "render", ..] => ["output", "crop", "grid", "collision", "elevation", "markers", "scale"],
                ["prefab", "inspect", ..] => ["output", "scale"],
                ["tileset", "inspect", ..] or ["content", "build", ..] => ["output"],
                ["map", "playtest", ..] => ["spawn", "game", "output"],
                ["music", "list"] => ["game"],
                _ => []
            };
            foreach (string option in _values.Keys)
                if (option is not ("project" or "legacy" or "json") && !commandOptions.Contains(option))
                    throw new ArgumentException($"Option '--{option}' is unavailable for this command.");
        }
    }
}
