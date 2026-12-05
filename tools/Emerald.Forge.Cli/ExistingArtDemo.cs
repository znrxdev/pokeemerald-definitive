using Emerald.Content;
using Emerald.Forge.Core;

/// <summary>Constructs a new local authoring demonstration with the game's existing terrain and actor art.</summary>
internal static class ExistingArtDemo
{
    private const string Creek = "MAP_FORGE_CREEK";
    private const string Orchard = "MAP_FORGE_ORCHARD";
    private const string Workshop = "MAP_FORGE_WORKSHOP";

    public static ForgeProjectFile Create(string checkout, string output)
    {
        string root = Path.GetFullPath(output);
        var outdoorMap = LegacyWorkspace.Open(checkout, "MAP_PETALBURG_CITY");
        var orchardMap = LegacyWorkspace.Open(checkout, "MAP_ROUTE102");
        var indoorMap = LegacyWorkspace.Open(checkout, "MAP_OLDALE_TOWN_HOUSE1");
        string legacy = Path.GetFullPath(checkout);
        string game = File.Exists(Path.Combine(legacy, "project.godot")) ? legacy : Path.Combine(legacy, "src", "Emerald.Godot");
        string relative = Path.GetRelativePath(game, root);
        if (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Choose an output folder outside the integrated game content.");
        for (DirectoryInfo? directory = new(root); directory is not null; directory = directory.Parent)
            NativeContentFiles.CheckRegularPath(directory.FullName);
        var outdoors = LegacyWorkspace.TilePalette(outdoorMap);
        var route = LegacyWorkspace.TilePalette(orchardMap);
        var indoors = LegacyWorkspace.TilePalette(indoorMap);
        var project = new NativeProject(NativeContentJson.SchemaVersion, "forge-creekside", "Creekside Survey",
            [outdoors.Tileset, route.Tileset, indoors.Tileset], []);
        project = ForgeWorkspace.CreateMap(project, Creek, "Creekside Survey", 18, 12, outdoors.Tileset.Id);
        project = ForgeWorkspace.CreateMap(project, Orchard, "Orchard Lookout", 14, 12, route.Tileset.Id);
        project = ForgeWorkspace.CreateMap(project, Workshop, "Survey Workshop", 10, 8, indoors.Tileset.Id);

        var creek = new Drawing(18, 12, 1);
        creek.Trees();
        creek.Fill(1, 4, 17, 4, 289);
        creek.Fill(1, 5, 6, 5, 289);
        creek.Fill(3, 4, 3, 4, 477, NativeTerrain.Blocked);
        creek.Fill(6, 3, 6, 4, 289);
        creek.Row(4, 0, NativeTerrain.Blocked, 597, 590, 589, 590, 598);
        creek.Row(4, 1, NativeTerrain.Blocked, 580, 8, 9, 10, 582);
        creek.Row(4, 2, NativeTerrain.Blocked, 596, 32, 33, 34, 588);
        creek.Fill(6, 2, 6, 2, 33, NativeTerrain.Portal);
        creek.Pond(10, 7, 15, 9);
        creek.SprinkleFlowers((2, 6), (4, 7), (5, 8), (7, 6), (9, 3), (12, 2), (15, 3), (15, 10));
        project = ForgeWorkspace.Apply(project, Creek, creek.Edits(new(2, 4)) with
        {
            Actors = [new("guide", new(2, 3), NativeFacing.Down, null, "guide") { CampaignGraphics = "OBJ_EVENT_GFX_BOY_1" }],
            Events = [new("guide", [new IfFlagAction("met-guide", true, [new SayAction("Keep east for the orchard.")],
                [new SayAction("The footpath is open."), new SetFlagAction("met-guide")])])],
            Connections = [new(NativeFacing.Right, Orchard)],
            Warps = [new("workshop-door", new(6, 2), Workshop, "creek-door")]
        });

        var orchard = new Drawing(14, 12, 1);
        orchard.Trees();
        orchard.Fill(0, 4, 9, 4, 2);
        orchard.Fill(8, 4, 9, 8, 2);
        orchard.Fill(3, 6, 6, 8, 13, NativeTerrain.Grass);
        orchard.Pond(2, 2, 6, 3);
        orchard.SprinkleFlowers((2, 5), (3, 5), (10, 4), (11, 5), (11, 7), (11, 8));
        project = ForgeWorkspace.Apply(project, Orchard, orchard.Edits(new(2, 4)) with
        {
            Connections = [new(NativeFacing.Left, Creek)]
        });

        var workshop = new Drawing(10, 8, 547);
        workshop.Fill(0, 0, 9, 0, 517, NativeTerrain.Blocked);
        workshop.Fill(0, 1, 9, 1, 525, NativeTerrain.Blocked);
        workshop.Fill(3, 3, 5, 5, 738);
        workshop.Row(1, 3, NativeTerrain.Blocked, 584, 585);
        workshop.Row(1, 4, NativeTerrain.Blocked, 592, 593);
        workshop.Fill(3, 5, 3, 5, 520, NativeTerrain.Portal);
        project = ForgeWorkspace.Apply(project, Workshop, workshop.Edits(new(3, 4)) with
        {
            Actors = [new("keeper", new(5, 3), NativeFacing.Down, null, "supplies") { CampaignGraphics = "OBJ_EVENT_GFX_LASS" }],
            Events = [new("supplies", [new IfVariableAction("visitor-kit", 1,
                [new SayAction("The workshop is yours to explore.")],
                [new SayAction("A Potion for your walk."), new SetVariableAction("visitor-kit", 1),
                    new GiveItemAction((ushort)Emerald.Core.ItemId.Potion, 1,
                        [new SetVariableAction("visitor-kit", 0), new SayAction("Your Bag is full.")])])])],
            Warps = [new("creek-door", new(3, 5), Creek, "workshop-door")]
        });
        project = project with
        {
            Maps = project.Maps.Select(map => map with { CampaignMusic = map.Id == Workshop ? "MUS_OLDALE" : "MUS_ROUTE101" }).ToArray()
        };

        var assets = new[] { outdoors, route, indoors }.ToDictionary(palette => palette.Tileset.Image, palette => ForgePng.Write(palette.Image));
        var diagnostics = NativeContentValidation.Validate(project, asset => assets[asset]);
        if (diagnostics.Count > 0) throw new NativeContentException(diagnostics);
        string file = Path.Combine(root, "project.json");
        return NativeContentFiles.InExclusiveWrite(file, () =>
        {
            if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any())
                throw new IOException("Choose a new or empty folder for the demonstrator.");
            Directory.CreateDirectory(root);
            var written = new List<string>();
            try
            {
                foreach (var asset in assets)
                {
                    string path = Path.Combine(root, asset.Key);
                    NativeContentFiles.ReplaceFile(path, asset.Value, overwrite: false);
                    written.Add(path);
                }
                return ForgeWorkspace.Save(file, project, "");
            }
            catch
            {
                foreach (string path in written) File.Delete(path);
                throw;
            }
        });
    }

    private sealed class Drawing(int width, int height, int baseTile)
    {
        private readonly string?[] _tiles = Enumerable.Repeat<string?>(TileId(baseTile), width * height).ToArray();
        private readonly Dictionary<NativePoint, NativeTerrain> _surfaces = [];

        private static string TileId(int id) => FormattableString.Invariant($"metatile-{id:0000}");

        public void Fill(int left, int top, int right, int bottom, int tile, NativeTerrain surface = NativeTerrain.Walk)
        {
            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
            {
                _tiles[y * width + x] = TileId(tile);
                _surfaces[new(x, y)] = surface;
            }
        }

        public void Row(int x, int y, NativeTerrain surface, params int[] ids)
        {
            for (int i = 0; i < ids.Length; i++) Fill(x + i, y, x + i, y, ids[i], surface);
        }

        public void Trees()
        {
            for (int x = 0; x < width; x += 2)
            {
                Row(x, 0, NativeTerrain.Blocked, 468, 469);
                Row(x, 1, NativeTerrain.Blocked, 476, 477);
                Row(x, height - 2, NativeTerrain.Blocked, 468, 469);
                Row(x, height - 1, NativeTerrain.Blocked, 476, 477);
            }
        }

        public void Pond(int left, int top, int right, int bottom)
        {
            Fill(left, top, right, bottom, 161, NativeTerrain.Water);
            Fill(left, top, right, top, 177, NativeTerrain.Water);
            Fill(left, top + 1, left, bottom, 184, NativeTerrain.Water);
            Fill(right, top + 1, right, bottom, 186, NativeTerrain.Water);
            Fill(left, top, left, top, 176, NativeTerrain.Water);
            Fill(right, top, right, top, 178, NativeTerrain.Water);
        }

        public void SprinkleFlowers(params (int X, int Y)[] cells)
        {
            foreach (var (x, y) in cells) Fill(x, y, x, y, 4);
        }

        public ForgeChanges Edits(NativePoint spawn) => new(
            Paint: _surfaces.Where(entry => entry.Value != NativeTerrain.Walk)
                .Select(entry => new ForgePaint(entry.Key, entry.Key, Terrain: entry.Value)).ToArray(),
            Spawn: spawn, Layers: [new("ground", false, _tiles)]);
    }
}
