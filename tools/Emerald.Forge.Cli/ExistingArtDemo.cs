using Emerald.Content;
using Emerald.Battle;
using Emerald.Core;
using Emerald.Forge.Core;

/// <summary>Constructs a new local authoring demonstration with the game's existing terrain and actor art.</summary>
internal static class ExistingArtDemo
{
    private const string Creek = "MAP_FORGE_CREEK";
    private const string Orchard = "MAP_FORGE_ORCHARD";
    private const string Workshop = "MAP_FORGE_WORKSHOP";

    public static ForgeProjectFile Create(string checkout, string output, bool rangerTrial = false)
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
        var project = new NativeProject(NativeContentJson.SchemaVersion, "forge-creekside-composition", "Creekside Survey",
            [outdoors.Tileset, route.Tileset, indoors.Tileset], []);
        project = ForgeWorkspace.WithResources(project, [.. LegacyWorkspace.Prefabs(outdoorMap, outdoors), .. LegacyWorkspace.Prefabs(orchardMap, route)],
            [.. LegacyWorkspace.TerrainBrushes(outdoorMap, outdoors), .. LegacyWorkspace.TerrainBrushes(orchardMap, route)]);
        project = ForgeWorkspace.CreateMap(project, Creek, "Creekside Survey", 18, 14, outdoors.Tileset.Id);
        project = ForgeWorkspace.CreateMap(project, Orchard, "Orchard Lookout", 14, 12, route.Tileset.Id);
        project = ForgeWorkspace.CreateMap(project, Workshop, "Survey Workshop", 10, 8, indoors.Tileset.Id);

        var creek = new Drawing(18, 14, 1);
        project = ForgeWorkspace.Apply(project, Creek, creek.Edits(new(2, 4)) with
        {
            Actors = [new("guide", new(2, 3), NativeFacing.Down, null, "guide") { CampaignGraphics = "OBJ_EVENT_GFX_BOY_1" }],
            Events = [new("guide", [new IfFlagAction("met-guide", true, [new SayAction("Keep east for the orchard.")],
                [new SayAction("The footpath is open."), new SetFlagAction("met-guide")])])]
        });
        project = PaintPath(project, Creek, "survey-path", new(1, 4, 2, 4), new(1, 6, 8, 2), new(6, 3, 2, 5),
            new(7, 4, 11, 2), new(7, 4, 2, 4));
        project = ForgeWorkspace.PaintTerrain(project, Creek, "pond-water", new(10, 7), new(15, 9));
        foreach (var cell in new NativePoint[] { new(2, 8), new(4, 8), new(5, 8), new(7, 8), new(9, 3), new(15, 3), new(15, 10) })
            project = ForgeWorkspace.PaintTerrain(project, Creek, "wildflowers", cell, cell);
        project = PlaceForestRow(project, Creek, "hoenn", 0, 4, 0);
        project = PlaceForestRow(project, Creek, "hoenn", 10, 18, 0);
        project = PlaceForestRow(project, Creek, "hoenn", 0, 18, 11);
        project = ForgeWorkspace.PlacePrefab(project, Creek, "hoenn-tree", "footpath-tree", new(3, 3));
        project = ForgeWorkspace.PlacePrefab(project, Creek, "petalburg-house", "workshop-house", new(6, 3));

        var orchard = new Drawing(14, 12, 1);
        orchard.SprinkleFlowers((2, 3), (3, 3), (10, 4), (11, 8));
        project = ForgeWorkspace.Apply(project, Orchard, orchard.Edits(new(2, 5)) with
        {
            Events = [new("trail-notice", [new SetVariableAction("read-trail-notice", 1), new SayAction("Stay on the path near the tall grass.")])],
            StepTriggers = [new("orchard-entry", new(1, 5), "trail-notice", "read-trail-notice", 0)]
        });
        project = PaintPath(project, Orchard, "orchard-path", new(0, 4, 7, 2), new(5, 4, 2, 4),
            new(5, 6, 5, 2), new(8, 6, 2, 3));
        project = ForgeWorkspace.PaintTerrain(project, Orchard, "tall-grass", new(2, 7), new(4, 8));
        project = PlaceForestRow(project, Orchard, "route", 0, 14, 0);
        project = PlaceForestRow(project, Orchard, "route", 0, 14, 9);
        project = ForgeWorkspace.PlacePrefab(project, Orchard, "route-tree", "lookout-tree", new(10, 5));

        var workshop = new Drawing(10, 8, 547);
        workshop.Fill(0, 0, 9, 0, 517, NativeTerrain.Blocked);
        workshop.Fill(0, 1, 9, 1, 525, NativeTerrain.Blocked);
        workshop.Fill(3, 3, 5, 5, 738);
        workshop.Row(1, 3, NativeTerrain.Blocked, 584, 585);
        workshop.Row(1, 4, NativeTerrain.Blocked, 592, 593);
        workshop.Fill(3, 5, 3, 5, 520);
        project = ForgeWorkspace.Apply(project, Workshop, workshop.Edits(new(3, 4)) with
        {
            Actors = [new("keeper", new(5, 3), NativeFacing.Down, null, "supplies") { CampaignGraphics = "OBJ_EVENT_GFX_LASS" }],
            Events = [new("supplies", [new IfVariableAction("visitor-kit", 1,
                [new SayAction("The workshop is yours to explore.")],
                [new SayAction("A Potion for your walk."), new SetVariableAction("visitor-kit", 1),
                    new GiveItemAction((ushort)Emerald.Core.ItemId.Potion, 1,
                        [new SetVariableAction("visitor-kit", 0), new SayAction("Your Bag is full.")])])])]
        });
        project = ForgeWorkspace.ConnectMaps(project, Creek, Orchard, NativeFacing.Right, 0);
        var house = ForgeWorkspace.Map(project, Creek).PrefabInstances.Single(instance => instance.Id == "workshop-house");
        var door = ForgeWorkspace.AttachmentAt(ForgeWorkspace.Prefab(project, house.Prefab), house, "door-1");
        project = ForgeWorkspace.LinkWarps(project, Creek, "workshop-door", door, Workshop, "creek-door", new(3, 5));
        project = project with
        {
            Maps = project.Maps.Select(map => map with { CampaignMusic = map.Id == Workshop ? "MUS_OLDALE" : "MUS_ROUTE101" }).ToArray()
        };
        if (rangerTrial) project = AddRangerTrial(project);

        var assets = new[] { outdoors, route, indoors }.ToDictionary(palette => palette.Tileset.Image, palette => ForgePng.Write(palette.Image));
        var diagnostics = NativeContentValidation.Validate(ForgeWorkspace.Compile(project), asset => assets[asset]);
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

    private static NativeProject AddRangerTrial(NativeProject project)
    {
        var creek = ForgeWorkspace.Map(project, Creek);
        var orchard = ForgeWorkspace.Map(project, Orchard);
        var guide = creek.Events.Single(entry => entry.Id == "guide");
        var trial = new NativeEvent("ranger-trial",
        [
            new MoveActorAction("trail-keeper", [NativeFacing.Right, NativeFacing.Up]),
            new MoveActorAction("PLAYER", [NativeFacing.Up]),
            new SayAction("Wait here by the path. Ranger Vale is coming."),
            new SetActorVisibleAction("ranger-vale", true),
            new MoveActorAction("ranger-vale",
                [NativeFacing.Left, NativeFacing.Left, NativeFacing.Left, NativeFacing.Left, NativeFacing.Down]),
            new FaceActorAction("ranger-vale", NativeFacing.Left),
            new TrainerBattleAction("ranger-vale", "Well done, trainer.", "Let's test your team."),
            new MoveActorAction("ranger-vale",
                [NativeFacing.Up, NativeFacing.Right, NativeFacing.Right, NativeFacing.Right, NativeFacing.Right]),
            new SetActorVisibleAction("ranger-vale", false),
            new GiveItemAction((ushort)ItemId.GreatBall, 1, [new SayAction("Your Bag is full. You can still explore the orchard.")]),
            new MoveActorAction("trail-keeper", [NativeFacing.Down, NativeFacing.Left]),
            new SetFlagAction("creekside-trial-finished"),
            new SetVariableAction("creekside-trial-stage", 1),
            new SayAction("Follow the creek east to practice in the tall grass.")
        ]);
        var guideAfterTrial = guide with
        {
            Actions = [new IfTrainerDefeatedAction("ranger-vale",
                [new SayAction("Vale recorded your win. The orchard is to the east.")], guide.Actions)]
        };
        creek = creek with
        {
            Spawn = new(8, 7),
            Actors =
            [
                .. creek.Actors,
                new("trail-keeper", new(5, 6), NativeFacing.Right, null, "guide")
                {
                    CampaignGraphics = "OBJ_EVENT_GFX_LASS",
                    VisibleWhen = new("creekside-trial-finished", false)
                },
                new("ranger-vale", new(13, 4), NativeFacing.Left, null, "guide")
                {
                    CampaignGraphics = "OBJ_EVENT_GFX_MAN_2",
                    VisibleWhen = new("ranger-on-duty")
                }
            ],
            Events = [guideAfterTrial, trial],
            StepTriggers =
            [
                new("ranger-west", new(7, 6), trial.Id, "creekside-trial-stage", 0),
                new("ranger-east", new(8, 6), trial.Id, "creekside-trial-stage", 0)
            ]
        };
        orchard = orchard with
        {
            Encounters = [new(NativeEncounterMethod.Land, 40,
                [new((ushort)SpeciesId.Poochyena, 4, 5, 70), new((ushort)SpeciesId.Zigzagoon, 4, 5, 30)])]
        };
        return project with
        {
            Id = "forge-creekside-ranger",
            Name = "Creekside Ranger Trial",
            Maps = project.Maps.Select(map => map.Id == Creek ? creek : map.Id == Orchard ? orchard : map).ToArray(),
            Trainers = [new("ranger-vale", "Vale", "Ranger",
                [new((ushort)SpeciesId.Poochyena, 8, [(ushort)MoveId.Tackle])], RewardMoney: 120)]
        };
    }

    private static NativeProject PlaceForestRow(NativeProject project, string map, string palette, int start, int end, int y)
    {
        for (int x = start; x < end; x += 2)
        {
            string segment = x == start ? "left" : x == end - 2 ? "right" : "middle";
            project = ForgeWorkspace.PlacePrefab(project, map, $"{palette}-forest-{segment}", $"forest-{x}-{y}", new(x, y));
        }
        return project;
    }

    private static NativeProject PaintPath(NativeProject project, string map, string brush, params NativeRegion[] sections)
    {
        var cells = sections.SelectMany(area => Enumerable.Range(area.Y, area.Height)
            .SelectMany(y => Enumerable.Range(area.X, area.Width).Select(x => new NativePoint(x, y))));
        return ForgeWorkspace.PaintTerrainCells(project, map, brush, cells, erase: false);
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
