using Emerald.Core;

namespace Emerald.Content;

public sealed record ContentDiagnostic(string Code, string Location, string Message);

public static partial class NativeContentValidation
{
    public const int MaxTilesets = 64;
    public const int MaxMapExtent = 128;
    public const int MaxAssetBytes = 16 * 1024 * 1024;
    public const int MaxDocumentBytes = 16 * 1024 * 1024;

    public static IReadOnlyList<ContentDiagnostic> Validate(NativeProject project, Func<string, byte[]> readAsset)
    {
        var errors = new List<ContentDiagnostic>();
        void Error(string code, string at, string message) => errors.Add(new(code, at, message));
        if (project.SchemaVersion != NativeContentJson.SchemaVersion)
            Error("schema-version", "project", $"Expected schema version {NativeContentJson.SchemaVersion}.");
        if (!IsId(project.Id) || !IsText(project.Name, 90))
            Error("project-identity", "project", "Provide a stable project ID and a display name.");
        if (project.Maps is not { Length: > 0 and <= 64 })
            Error("map-count", "project", "Provide 1 to 64 maps.");
        if (project.Tilesets is not { Length: > 0 and <= MaxTilesets })
            Error("tileset-count", "project", $"Provide 1 to {MaxTilesets} tilesets.");
        if (errors.Count > 0) return errors;

        var tilesets = Index(project.Tilesets, x => x.Id, "tilesets", Error);
        var maps = Index(project.Maps, x => x.Id, "maps", Error);
        var trainers = ValidateTrainers(project.Trainers, Error);
        var tileIds = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var imageSizes = new Dictionary<string, (int Width, int Height)>(StringComparer.Ordinal);
        var imagePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tileset in tilesets.Values)
        {
            string at = $"tilesets/{tileset.Id}";
            if (!IsText(tileset.Provenance, 300))
                Error("asset-provenance", at, "Record the asset's origin and permission or license.");
            if (!NativeContentFiles.IsImagePath(tileset.Image))
            {
                Error("asset-path", at, "Use a relative .png path with simple file and folder names.");
                continue;
            }
            if (tileset.Tiles is not { Length: > 0 and <= 4096 })
            {
                Error("tile-count", at, "Provide 1 to 4096 atlas tiles.");
                continue;
            }
            if (!imageSizes.TryGetValue(tileset.Image, out var size))
            {
                if (!imagePaths.Add(tileset.Image))
                {
                    Error("asset-path-case", at, "Use identical spelling for shared image paths.");
                    continue;
                }
                try
                {
                    var bytes = readAsset(tileset.Image);
                    if (bytes.Length > MaxAssetBytes) throw new InvalidDataException("Asset exceeds the 16 MiB limit.");
                    var image = ForgePng.Read(bytes);
                    size = (image.Width, image.Height);
                    imageSizes.Add(tileset.Image, size);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    Error("asset-unreadable", at, $"{tileset.Image}: {exception.Message}");
                    continue;
                }
            }
            var tiles = Index(tileset.Tiles, x => x.Id, at, Error);
            tileIds.Add(tileset.Id, tiles.Keys.ToHashSet(StringComparer.Ordinal));
            var animations = new HashSet<NativePoint>();
            var starts = tiles.Values.Select(tile => new NativePoint(tile.X, tile.Y)).ToHashSet();
            foreach (var tile in tiles.Values)
            {
                int cell = NativeContentJson.CellSize;
                if (tile.X < 0 || tile.Y < 0 || tile.X % cell != 0 || tile.Y % cell != 0 ||
                    tile.X > size.Width - cell || tile.Y > size.Height - cell)
                    Error("atlas-coordinates", $"{at}/{tile.Id}", "Tiles must be 16-pixel cells within the atlas.");
                if (tile.Animation is not { } animation) continue;
                if (animation.Frames is < 2 or > 16 || animation.TicksPerFrame is < 1 or > 180 ||
                    (long)tile.X + animation.Frames * cell > size.Width)
                {
                    Error("tile-animation", $"{at}/{tile.Id}", "Provide 2 to 16 horizontal frames inside the atlas and a period of 1 to 180 ticks.");
                    continue;
                }
                for (int frame = 1; frame < animation.Frames; frame++)
                {
                    var point = new NativePoint(tile.X + frame * cell, tile.Y);
                    if (starts.Contains(point) || !animations.Add(point))
                        Error("tile-animation-overlap", $"{at}/{tile.Id}", "Animation frames must occupy unused atlas cells.");
                }
            }
        }

        var usableMaps = new Dictionary<string, NativeMap>(StringComparer.Ordinal);
        foreach (var map in maps.Values)
        {
            string at = $"maps/{map.Id}";
            if (map.Shop is { } shop)
            {
                if (map.CampaignBase is null)
                    Error("shop-map", at + "/shop", "Select a registered campaign shop.");
                else if (shop.Validate(map.Id) is { } problem)
                    Error("shop-stock", at + "/shop/stock", problem);
            }
            if (!IsText(map.Name, 90)) Error("map-name", at, "Provide a display name.");
            if (map.CampaignBase is { } source && !IsId(source))
                Error("campaign-base", at, "Use the registered name of the imported map.");
            if (map.CampaignMusic is { } music && !IsCatalogId(music, "MUS_"))
                Error("music-id", at, "Use a music ID from the game catalog.");
            if (map.Width is < 3 or > MaxMapExtent || map.Height is < 3 or > MaxMapExtent ||
                map.Terrain?.Length != map.Width * map.Height ||
                map.Elevations is { } elevations && elevations.Length != map.Width * map.Height)
            {
                Error("map-size", at, $"Use dimensions 3 to {MaxMapExtent} and one terrain and elevation value per cell.");
                continue;
            }
            usableMaps.Add(map.Id, map);
            if (map.Terrain.Any(t => !Enum.IsDefined(t)) || map.Elevations?.Any(e => e > 15) == true)
                Error("navigation-value", at, "Terrain must be recognized and elevation must be between 0 and 15.");
            ValidateNavigation(map, at, Error);
            if (!IsWalkable(map, map.Spawn))
                Error("unsafe-spawn", at, "Spawn must be on a walkable cell.");
            if (map.Tileset is null || !tileIds.TryGetValue(map.Tileset, out var tiles))
            {
                Error("unknown-tileset", at, $"Tileset '{map.Tileset}' is missing or invalid.");
                continue;
            }
            ValidateCellVariants(map, tiles, at, Error);
            if (map.Layers is not { Length: > 0 and <= 12 })
                Error("layer-count", at, "Provide 1 to 12 map layers.");
            else
            {
                var layers = Index(map.Layers, x => x.Id, $"{at}/layers", Error);
                if (layers.Count == 0 || layers.Values.All(x => x.Foreground))
                    Error("background-layer", at, "Provide a layer below the actors.");
                foreach (var layer in layers.Values)
                {
                    if (layer.Tiles?.Length != map.Terrain.Length)
                        Error("layer-size", $"{at}/{layer.Id}", "Each layer needs one entry per cell.");
                    else
                    {
                        int cell = Array.FindIndex(layer.Tiles, tile => tile is not null && !tiles.Contains(tile));
                        if (cell >= 0)
                            Error("unknown-tile", $"{at}/{layer.Id}/{cell % map.Width},{cell / map.Width}",
                                $"Tile '{layer.Tiles[cell]}' is not defined in '{map.Tileset}'.");
                    }
                }
            }
            if (map.Lighting is { IsValid: false })
                Error("lighting", at + "/lighting", "Use a radius of 8–112 pixels and 0–64 extra pixels per trainer.");
            ValidateEncounters(map, at, Error);
            ValidateLocal(map, tiles, trainers, at, Error, project.Maps);
        }
        foreach (var map in usableMaps.Values) ValidateLinks(map, usableMaps, Error);
        if (errors.Count == 0)
        {
            try { NativeLayout.Place(project); }
            catch (InvalidDataException exception) { Error("connection-layout", "maps", exception.Message); }
        }
        return errors;
    }

    private static void ValidateLocal(NativeMap map, HashSet<string> tiles, IReadOnlyDictionary<string, NativeTrainerDefinition> trainers, string at,
        Action<string, string, string> error, NativeMap[] maps)
    {
        if (map.Actors is not { Length: <= 64 } || map.Events is not { Length: <= 64 } ||
            map.Warps is not { Length: <= 64 } || map.Connections is not { Length: <= 4 })
        {
            error("map-object-count", at, "Use at most 64 actors, events and portals per map, and one connection per edge.");
            return;
        }
        var actors = Index(map.Actors, x => x.Id, $"{at}/actors", error);
        if (map.OnTransition is not null && EntryError(map) is { } issue)
            error("map-entry", $"{at}/onTransition", issue);
        if (map.InheritedActors is { } retained)
        {
            string path = at + "/inheritedActors";
            if (map.CampaignBase is null || retained.Length > 64 - actors.Count)
                error("inherited-actors", path, "Only registered campaign maps can retain actors, up to 64 actors in total.");
            foreach (var actor in Index(retained, x => x.Id, path, error).Values)
                if (actor.Id.Equals("PLAYER", StringComparison.OrdinalIgnoreCase) || actors.ContainsKey(actor.Id) ||
                    actor.Script != "0x0" && !IsId(actor.Script) || !IsText(actor.Reason, 180))
                    error("inherited-actor", path + "/" + actor.Id, "Keep a distinct original actor, its script and the reason for retaining it.");
        }
        var eventActors = map.EventActorIds().ToHashSet(StringComparer.Ordinal);
        var events = Index(map.Events, x => x.Id, $"{at}/events", error);
        var warps = Index(map.Warps, x => x.Id, $"{at}/warps", error);
        var occupied = new HashSet<NativePoint> { map.Spawn };
        foreach (var actor in actors.Values)
        {
            string location = $"{at}/actors/{actor.Id}";
            if (actor.VisibleWhen is { } rule && actors.Values.Any(a =>
                a.VisibleWhen is { } other && rule.Flag == other.Flag && rule.ResetOnExit != other.ResetOnExit))
                error("actor-visibility-scope", location, "Use the same reset policy for actors sharing a visibility flag.");
            if (actor.VisibleWhen is { } visibility && !IsId(visibility.Flag))
                error("actor-visibility", location, "Use a stable flag ID in the actor's visibility condition.");
            if (actor.Id.Equals("PLAYER", StringComparison.OrdinalIgnoreCase) || !Enum.IsDefined(actor.Facing))
                error("actor-identity", location, "Use an actor ID other than PLAYER and a cardinal direction.");
            if (!IsWalkable(map, actor.At) || !occupied.Add(actor.At))
                error("unsafe-actor", location, "Place the actor on an unoccupied walkable cell.");
            if (actor.Tile is { } tile && !tiles.Contains(tile) || actor.Tile is null && actor.CampaignGraphics is null)
                error("unknown-actor-tile", location, $"Actor tile '{actor.Tile}' is not in the map's tileset.");
            if (actor.CampaignGraphics is { } graphics && !IsCatalogId(graphics, "OBJ_EVENT_GFX_"))
                error("actor-graphics-id", location, "Use an actor graphics ID from the game catalog.");
            if (actor.Event is null || !events.ContainsKey(actor.Event))
                error("unknown-event", location, $"Event '{actor.Event}' does not exist on this map.");
            if (map.CampaignBase is not null && actor.CampaignGraphics is null)
                error("campaign-graphics", location, "Use a campaign actor graphic on a registered map.");
            if (actor.TrainerSight is not null && actor.Event is not null &&
                events.TryGetValue(actor.Event, out var revisit) && revisit.CampaignScript is not null)
                error("campaign-sight", location, "Trainer sight requires a native interaction event.");
            if (actor.TrainerSight is { } sight)
                ValidateTrainerSight(sight, $"{location}/trainerSight", trainers, error);
            if (actor.Movement is { } movement)
                ValidateActorMovement(movement, $"{location}/movement", error);
        }
        var portalCells = new HashSet<NativePoint>();
        foreach (var warp in warps.Values)
        {
            if (!map.Contains(warp.At) || map.Terrain[map.Index(warp.At)] != NativeTerrain.Portal || !portalCells.Add(warp.At))
                error("unsafe-portal", $"{at}/warps/{warp.Id}", "Each warp needs its own in-bounds portal terrain cell.");
            else if (!PortalHasExit(map, warp.At, occupied))
                error("unwalkable-portal", $"{at}/warps/{warp.Id}", "Provide a neighboring walkable cell at a compatible elevation.");
        }
        if (map.Terrain.Count(t => t == NativeTerrain.Portal) != portalCells.Count)
            error("orphan-portal", at, "Each portal terrain cell needs a warp.");
        ValidateStepTriggers(map, events, actors.Values.Select(actor => actor.At).ToHashSet(), at, error);
        var interactCells = new HashSet<NativePoint>();
        foreach (var point in Index(map.InteractPoints ?? [], point => point.Id, $"{at}/interactPoints", error).Values)
        {
            string location = $"{at}/interactPoints/{point.Id}";
            bool readableObstacle = TryReadCell(map, point.At, out var terrain, out byte elevation) &&
                terrain is NativeTerrain.Blocked or NativeTerrain.Counter && elevation < 15;
            if ((!readableObstacle && !IsWalkable(map, point.At)) || !interactCells.Add(point.At) || occupied.Contains(point.At))
                error("unsafe-interact-point", location, "Choose a unique ground or obstacle cell without an actor.");
            if (point.Event is null || !events.TryGetValue(point.Event, out var program) ||
                program.CampaignScript is not null || program.Story is not null)
                error("unknown-interact-event", location, "Choose a native event on this map.");
            if (point.HideWhenFlag is { } flag && !IsId(flag))
                error("interact-point-flag", location, "Provide a valid world flag.");
            if (point.DetectableHiddenItem && (point.HideWhenFlag is null || !IsWalkable(map, point.At)))
                error("detectable-hidden-item", location, "Choose walkable ground and a flag set when the item is collected.");
        }
        var directions = new HashSet<NativeFacing>();
        foreach (var connection in map.Connections)
        {
            if (connection is null || !Enum.IsDefined(connection.Direction) || !directions.Add(connection.Direction))
                error("connection-edge", at, "Use a single connection for each cardinal edge.");
        }
        var activations = new HashSet<StoryActivation>();
        foreach (var entry in events.Values)
        {
            if (entry.Story is not null && (entry.CampaignScript is not null || entry.CampaignDialogue is not null ||
                entry.Scene is not null || entry.ConditionalDialogue is not null || entry.PokemonCenter is not null))
                error("story-owner", $"{at}/events/{entry.Id}", "Choose either native story actions or a linked program.");
            if (entry.Scene is { } scene)
            {
                string location = $"{at}/events/{entry.Id}/scene";
                if (map.CampaignBase is null || entry.CampaignScript != entry.Id ||
                    entry.PokemonCenter is not null || entry.ConditionalDialogue is not null ||
                    entry.CampaignDialogue is not null ||
                    !actors.Values.Any(actor => actor.Event == entry.Id))
                    error("scene-binding", location, "Keep the original scene and actor binding.");
                if (entry.Actions is not { Length: 0 } &&
                    !(ChooseStarterAction.CanUseInLinkedScene(map, entry) && entry.Actions is [ChooseStarterAction]))
                    error("scene-actions", location, "Use the original linked program or the supported starter selection binding.");
                if (scene.Lines is not { Count: > 0 and <= 64 } || scene.Walks is not { Count: > 0 and <= 64 })
                    error("scene-data", location, "Keep the scene's dialogue and movement definitions.");
                else
                {
                    foreach (var (id, text) in scene.Lines)
                        if (!IsId(id) || !IsText(text, 512))
                            error("scene-text", $"{location}/lines/{id}", "Use a dialogue ID and escaped line breaks.");
                    foreach (var (id, path) in scene.Walks)
                        if (!IsId(id) || path is null || MoveActorAction.FromPath("PLAYER", path).ValidatePath() is not null)
                            error("scene-walk", $"{location}/walks/{id}", "Use an existing walk and 1 to 64 cardinal steps.");
                }
                continue;
            }
            if (entry.ConditionalDialogue is { } dialogue)
            {
                string branch = $"{at}/events/{entry.Id}/conditionalDialogue";
                if (map.CampaignBase is null || !IsId(entry.CampaignScript) || entry.PokemonCenter is not null ||
                    entry.CampaignDialogue is not null || entry.Actions is not { Length: 0 } ||
                    !actors.Values.Any(actor => actor.Event == entry.Id))
                    error("conditional-event", branch, "Bind one conditional conversation to its original campaign actor.");
                if (!NativeConditionalDialogue.Supports(dialogue.Flag))
                    error("conditional-flag", branch + "/flag", "Use FLAG_ADVENTURE_STARTED or FLAG_SYS_POKEDEX_GET.");
                if (!IsText(dialogue.Before, 512) || !IsText(dialogue.After, 512))
                    error("conditional-text", branch, "Provide both responses using escaped line breaks.");
                continue;
            }
            if (entry.PokemonCenter is { } center)
            {
                string service = $"{at}/events/{entry.Id}/pokemonCenter";
                if (map.CampaignBase is null || !IsId(entry.CampaignScript) ||
                    entry.CampaignDialogue is not null || entry.Actions is not { Length: 0 })
                    error("center-event", service, "Bind the Center service to a registered nurse without extra actions.");
                var nurses = actors.Values.Where(actor => actor.Event == entry.Id).ToArray();
                if (nurses is not [{ CampaignGraphics: "OBJ_EVENT_GFX_NURSE", Facing: NativeFacing.Down,
                    VisibleWhen: null, TrainerSight: null, Movement: null }])
                    error("center-actor", service, "Use one stationary, permanently visible nurse facing down.");
                if (!IsText(center.Prompt, 512) || center.Prompt.Contains('{') || center.Prompt.Contains('}') ||
                    System.Text.RegularExpressions.Regex.IsMatch(center.Prompt, @"\\(?![npl])"))
                    error("center-prompt", service + "/prompt", @"Use a Center question with \n, \p or \l controls and no placeholders.");
                continue;
            }
            if (entry.CampaignScript is not null || entry.CampaignDialogue is not null)
            {
                string location = $"{at}/events/{entry.Id}";
                if (map.CampaignBase is null || !IsId(entry.CampaignScript))
                    error("campaign-script", location, "A linked script requires a registered campaign map and script ID.");
                if (!actors.Values.Any(actor => actor.Event == entry.Id))
                    error("campaign-owner", location, "A linked campaign event needs its original actor.");
                if (entry.CampaignDialogue is null)
                {
                    if (entry.Actions is not { Length: 0 })
                        error("campaign-actions", location, "A linked scene runs its existing program. Use a separate event for new actions.");
                }
                else if (!IsId(entry.CampaignDialogue) || entry.Actions is not [SayAction { Text: var text }] ||
                    !IsText(text, 512))
                    error("campaign-dialogue", location, "Use one say action with its original dialogue ID and escaped line breaks.");
                continue;
            }
            if (entry.Story?.Activation is { } activation &&
                (entry.Story.Step is not null || !Enum.IsDefined(activation.Phase) ||
                 entry.Story.Variables?.Contains(activation.Variable) != true || !activations.Add(activation)))
                error("story-activation", $"{at}/events/{entry.Id}/story/activation",
                    "Choose a unique phase, campaign variable and value without a coordinate binding.");
            // A native actor may share declared campaign flags without adopting historical callbacks.
            if (entry.Story is { } story && (map.CampaignBase is null &&
                (story.Step is not null || story.Activation is not null || story.Variables?.Length > 0) ||
                (story.Activation is null && story.Step is null && !actors.Values.Any(actor => actor.Event == entry.Id)) ||
                (story.Step is { } step && (step.Tiles().Any(tile => !map.Contains(tile)) ||
                    step.Tiles().Distinct().Count() != step.Tiles().Count() || story.Variables?.Contains(step.Variable) != true)) ||
                story.Variables?.Any(id => !IsCatalogId(id ?? "", "VAR_")) == true ||
                story.Flags is null || story.Flags.Any(flag => !IsCatalogId(flag ?? "", "FLAG_"))))
                error("story", $"{at}/events/{entry.Id}", "Bind a campaign actor, step or automatic activation with valid campaign flag and variable IDs.");
            int budget = 128;
            ValidateActions(entry.Actions, $"{at}/events/{entry.Id}", eventActors, trainers, error, 1, ref budget,
                entry.Story is not null, starterContext: ChooseStarterAction.CanUse(map, entry), map, maps);
        }
    }

    private static void ValidateStepTriggers(NativeMap map, Dictionary<string, NativeEvent> events, HashSet<NativePoint> actorCells,
        string location, Action<string, string, string> error)
    {
        if (map.StepTriggers is not { } triggers) return;
        string at = $"{location}/stepTriggers";
        if (triggers.Length > 64)
        {
            error("step-trigger-count", at, "Use at most 64 step triggers per map.");
            return;
        }
        var conditions = new Dictionary<NativePoint, (string Variable, HashSet<ushort> Values)>();
        foreach (var trigger in Index(triggers, trigger => trigger.Id, at, error).Values)
        {
            string entry = $"{at}/{trigger.Id}";
            if (!IsWalkable(map, trigger.At) || actorCells.Contains(trigger.At))
                error("unsafe-step-trigger", entry, "Choose a walkable step trigger cell without an actor.");
            if (trigger.Event is null || !events.ContainsKey(trigger.Event))
                error("unknown-event", entry, $"Event '{trigger.Event}' does not exist on this map.");
            else if (events[trigger.Event].CampaignScript is not null)
                error("campaign-trigger", entry, "A step trigger cannot call an actor's linked campaign script.");
            if (!IsId(trigger.Variable))
                error("step-trigger-variable", entry, "Provide a valid world variable for the step condition.");
            else if (!conditions.TryGetValue(trigger.At, out var condition))
                conditions[trigger.At] = (trigger.Variable, [trigger.Value]);
            else if (condition.Variable != trigger.Variable || !condition.Values.Add(trigger.Value))
                error("ambiguous-step-trigger", entry, "Triggers on one cell must test distinct values of the same variable.");
        }
    }

    private static void ValidateLinks(NativeMap map, Dictionary<string, NativeMap> maps,
        Action<string, string, string> error)
    {
        string at = $"maps/{map.Id}";
        var occupiedDrops = new HashSet<NativePoint>();
        foreach (var drop in map.FloorDrops ?? [])
        {
            string location = $"{at}/floorDrops";
            if (drop is null || !occupiedDrops.Add(drop.At) || !IsWalkable(map, drop.At) ||
                map.Spawn == drop.At || (map.Actors ?? []).Any(actor => actor is not null && actor.At == drop.At) ||
                (map.Warps ?? []).Any(warp => warp is not null && warp.At == drop.At) ||
                (map.StepTriggers ?? []).Any(trigger => trigger is not null && trigger.At == drop.At))
            {
                error("floor-drop-source", location, "Use a unique walkable cell without a spawn, actor, portal or step trigger.");
                continue;
            }
            if (!drop.HasValidCrossing)
                error("floor-drop-crossing", location, "Choose a valid movement mode, compatible bicycle and speed from 1 to 3. Do not mix crossing and the historical running rule.");
            if (drop.Map is null || !maps.TryGetValue(drop.Map, out var lower) || lower.Id == map.Id ||
                !IsWalkable(lower, drop.Arrival) ||
                (lower.Actors ?? []).Any(actor => actor is not null && actor.At == drop.Arrival) ||
                (lower.Warps ?? []).Any(warp => warp is not null && warp.At == drop.Arrival) ||
                (lower.StepTriggers ?? []).Any(trigger => trigger is not null && trigger.At == drop.Arrival) ||
                (lower.FloorDrops ?? []).Any(next => next is not null && next.At == drop.Arrival))
                error("floor-drop-arrival", location, "Choose a safe arrival cell on another map.");
        }
        foreach (var warp in map.Warps ?? [])
        {
            if (warp is null) continue;
            string location = $"{at}/warps/{warp.Id}";
            if (warp.Map is null || !maps.TryGetValue(warp.Map, out var target) ||
                target.Warps?.FirstOrDefault(w => w is not null && w.Id == warp.Destination) is not { } destination ||
                (target.Id == map.Id && warp.Id == destination.Id))
                error("missing-warp-destination", location, "Choose a different, existing destination warp.");
            else if (!warp.OneWay && (destination.Map != map.Id || destination.Destination != warp.Id))
                error("warp-return", location, "The destination needs a return warp, or this warp must be explicitly one-way.");
        }
        foreach (var connection in map.Connections ?? [])
        {
            if (connection is null || !Enum.IsDefined(connection.Direction)) continue;
            string location = $"{at}/connections/{connection.Direction}";
            if (connection.Map is null || !maps.TryGetValue(connection.Map, out var target) || map.Id == target.Id)
                error("missing-connection-map", location, "Choose a different, existing connection map.");
            else if (!EdgesMeet(map, target, connection))
                error("unwalkable-connection", location, "Align walkable cells or a navigable water channel on the connected edges.");
            else if (!connection.OneWay && !HasReturn(map, target, connection))
                error("connection-return", location, "The destination needs the opposite edge and offset, or this link must be explicitly one-way.");
        }
    }

    private static bool HasReturn(NativeMap map, NativeMap target, NativeConnection connection)
    {
        var opposite = NativeLayout.Opposite(connection.Direction);
        return target.Connections?.Any(x => x is not null && x.Map == map.Id && x.Direction == opposite &&
            (long)x.Offset == -(long)connection.Offset) == true;
    }

    private static bool IsWater(NativeMap map, NativePoint point) =>
        TryReadCell(map, point, out var terrain, out _) &&
        terrain is NativeTerrain.Water or NativeTerrain.OceanWater or NativeTerrain.DeepWater;

    public static bool EdgesMeet(NativeMap source, NativeMap target, NativeConnection connection)
    {
        bool horizontal = connection.Direction is NativeFacing.Left or NativeFacing.Right;
        int from = connection.Direction is NativeFacing.Right or NativeFacing.Down
            ? (horizontal ? source.Width : source.Height) - 1 : 0;
        int to = connection.Direction is NativeFacing.Left or NativeFacing.Up
            ? (horizontal ? target.Width : target.Height) - 1 : 0;
        int extent = horizontal ? source.Height : source.Width;
        int targetExtent = horizontal ? target.Height : target.Width;
        for (int position = 0; position < extent; position++)
        {
            long projected = (long)position - connection.Offset;
            if (projected < 0 || projected >= targetExtent) continue;
            var sourcePoint = horizontal ? new NativePoint(from, position) : new(position, from);
            var targetPoint = horizontal ? new NativePoint(to, (int)projected) : new((int)projected, to);
            if (!(IsWalkable(source, sourcePoint) && IsWalkable(target, targetPoint)) &&
                !(IsWater(source, sourcePoint) && IsWater(target, targetPoint))) continue;
            if (source.Actors?.Any(actor => actor?.At == sourcePoint) == true ||
                target.Actors?.Any(actor => actor?.At == targetPoint) == true) continue;
            int a = source.ElevationAt(source.Index(sourcePoint)), b = target.ElevationAt(target.Index(targetPoint));
            if (a == 0 || b == 0 || a == b) return true;
        }
        return false;
    }

    public static bool PortalHasExit(NativeMap map, NativePoint portal, IReadOnlySet<NativePoint> occupied)
    {
        NativePoint[] neighbors =
            [new(portal.X + 1, portal.Y), new(portal.X - 1, portal.Y), new(portal.X, portal.Y + 1), new(portal.X, portal.Y - 1)];
        int height = map.ElevationAt(map.Index(portal));
        return neighbors.Any(neighbor =>
        {
            if (!IsWalkable(map, neighbor) || (occupied.Contains(neighbor) && neighbor != map.Spawn)) return false;
            int other = map.ElevationAt(map.Index(neighbor));
            return height == 0 || other == 0 || height == other;
        });
    }

    private static void ValidateActions(NativeAction[]? actions, string at, IReadOnlySet<string> actors,
        IReadOnlyDictionary<string, NativeTrainerDefinition> trainers,
        Action<string, string, string> error, int depth, ref int budget, bool story, bool starterContext, NativeMap map, NativeMap[] maps)
    {
        void CheckWalk(MoveActorAction? move, string location)
        {
            if (move?.Actor is null || move.Actor != "PLAYER" && !actors.Contains(move.Actor))
                error("movement-actor", location, "Choose PLAYER or an actor on this map.");
            if (move?.ValidatePath() is { } issue)
                error("movement-path", location, issue);
        }

        if (actions is null || actions.Length > budget || depth > 8)
        {
            error("event-budget", at, "Provide an action list with at most 128 total actions and 8 levels of branching.");
            budget = 0;
            return;
        }
        for (int index = 0; index < actions.Length; index++)
        {
            if (--budget < 0)
            {
                error("event-budget", at, "The event exceeds 128 total actions.");
                return;
            }
            string location = $"{at}/{index}";
            switch (actions[index])
            {
                case CameraMoveAction pan:
                    if (pan.SubjectGraphics is { } subject && !IsCatalogId(subject, "OBJ_EVENT_GFX_"))
                        error("camera-graphics", location, "Choose an actor graphics ID from the game catalog.");
                    bool destinationValid = pan.ConnectedMap is { } cameraNeighbor
                        ? CameraTileAvailable(map, maps, cameraNeighbor, pan.Position)
                        : map.Contains(pan.Position);
                    if (!destinationValid || pan.DurationTicks is < 0 or > CameraMoveAction.MaxDurationTicks)
                        error("camera-move", location, "Choose a tile on the current map or a connected map, and a duration from 0 to 3600 ticks.");
                    break;
                case CameraFocusAction focus:
                    if ((focus.Actor != "PLAYER" && (focus.Actor is null || !actors.Contains(focus.Actor))) ||
                        focus.DurationTicks is < 0 or > CameraMoveAction.MaxDurationTicks)
                        error("camera-focus", location, "Choose an actor on this map and a duration from 0 to 3600 ticks.");
                    break;
                case CameraRestoreAction:
                    break;
                case SetActorPositionAction place:
                    if (place.Actor != "PLAYER" && (place.Actor is null || !actors.Contains(place.Actor)) ||
                        !IsActorPlacementValid(place, map, maps) ||
                        place.Facing is { } facing && !Enum.IsDefined(facing))
                        error("actor-position", location, "Choose a known actor, a valid map cell and a facing. The player requires walkable terrain. Connected placement requires an NPC within seven tiles of a walkable edge.");
                    break;
                case DoorAction door:
                    if (map.CampaignBase is null || !map.Contains(door.At) ||
                        map.Terrain[map.Index(door.At)] != NativeTerrain.Portal)
                        error("door-position", location, "Choose an integrated animated doorway.");
                    break;
                case FadeScreenAction:
                    break;
                case CampaignWarpAction exit:
                    if (!story || depth != 1 || index != actions.Length - 1 || !IsCatalogId(exit.Map ?? "", "MAP_") ||
                        exit.Position.X is < 0 or > ushort.MaxValue || exit.Position.Y is < 0 or > ushort.MaxValue)
                        error("campaign-warp", location, "End the campaign event with a valid map ID and coordinates.");
                    break;
                case WarpAction warp:
                    var destination = maps.FirstOrDefault(candidate => candidate is not null && candidate.Id == warp.Map);
                    if (index != actions.Length - 1 || destination is null || destination.Id == map.Id ||
                        !Enum.IsDefined(warp.Facing) || !IsWalkable(destination, warp.Position))
                    {
                        error("world-transfer", location, "Place the transfer last and choose a walkable arrival on another map in this project.");
                        break;
                    }
                    var arrivalActors = destination.EventActorIds().ToHashSet(StringComparer.Ordinal);
                    ValidateActions(warp.Arrival, location + "/arrival", arrivalActors, trainers, error, depth + 1,
                        ref budget, story, false, destination, maps);
                    break;
                case ChoosePokemonAction selection:
                    if (selection.Options is not { Length: >= ChoosePokemonAction.MinOptions and <= ChoosePokemonAction.MaxOptions })
                    {
                        error("pokemon-selection-options", location + "/options", "Provide one to three Pokémon options.");
                        break;
                    }
                    if ((uint)selection.InitialSelection >= selection.Options.Length)
                        error("pokemon-selection-index", location, "Select an initial candidate from the list.");
                    var candidateIds = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < selection.Options.Length; i++)
                    {
                        string optionPath = $"{location}/options/{i}";
                        var candidate = selection.Options[i];
                        if (candidate is null || !IsId(candidate.Id) || !candidateIds.Add(candidate.Id))
                        {
                            error("pokemon-selection-id", optionPath, "Provide a unique Pokémon option ID.");
                            continue;
                        }
                        if (candidate.Level is < 1 or > 100 || !Emerald.Core.SpeciesCatalog.TryGetMetadata(candidate.Species, out _))
                            error("pokemon-selection-candidate", optionPath, "Choose a known species and a level from 1 to 100.");
                        ValidateActions(candidate.Actions, optionPath + "/actions", actors, trainers, error, depth + 1,
                            ref budget, story, starterContext, map, maps);
                    }
                    if (selection.IfCancelled is { } cancelled)
                        ValidateActions(cancelled, location + "/ifCancelled", actors, trainers, error, depth + 1,
                            ref budget, story, starterContext, map, maps);
                    break;
                case ChoiceAction choice:
                    bool ValidPromptId(string id) => story && IsCampaignId(id) &&
                        id.StartsWith(map.CampaignBase + "_Text_", StringComparison.Ordinal);
                    if (choice.TextId is { } promptId)
                    {
                        if (!ValidPromptId(promptId) || !string.IsNullOrEmpty(choice.Prompt))
                            error("choice-text", location, "Use a campaign text ID from this map without an inline prompt.");
                    }
                    else if (!IsText(choice.Prompt, 84) || choice.Prompt.Any(char.IsControl))
                        error("choice-prompt", location + "/prompt", "Use a single prompt of at most 84 characters.");
                    if (choice.Options is not { Length: >= ChoiceAction.MinOptions and <= ChoiceAction.MaxOptions })
                    {
                        error("choice-options", location + "/options", "Provide two to five options.");
                        break;
                    }
                    var optionIds = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < choice.Options.Length; i++)
                    {
                        var option = choice.Options[i];
                        string optionPath = $"{location}/options/{i}";
                        if (option is null || !IsId(option.Id) || !optionIds.Add(option.Id))
                        {
                            error("choice-option-id", optionPath, "Use a unique option ID.");
                            continue;
                        }
                        if (!IsText(option.Text, ChoiceAction.MaxOptionText) || option.Text.Any(char.IsControl))
                            error("choice-option-text", optionPath + "/text", "Provide a label of at most 18 characters.");
                        ValidateActions(option.Actions, optionPath + "/actions", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    }
                    if (choice.YesNo && (!story || choice.CancelOption != "no" ||
                        choice.Options is not [{ Id: "yes", Text: "Yes" }, { Id: "no", Text: "No" }]))
                        error("choice-yes-no", location, "Campaign yes/no requires Yes and No in order and cancellation to No.");
                    if (choice.RepeatOption is not null && !optionIds.Contains(choice.RepeatOption))
                        error("choice-repeat", location, "Choose an existing option to repeat the question.");
                    if (choice.RepeatTextId is { } repeatId && (choice.RepeatOption is null || !ValidPromptId(repeatId)))
                        error("choice-repeat-text", location, "Choose a repeat option and a campaign text ID from this map.");
                    if (choice.CancelOption is not null && !optionIds.Contains(choice.CancelOption))
                        error("choice-cancel", location + "/cancelOption", "Choose the ID of an existing option.");
                    break;
                case IfAction test:
                    ValidateCondition(test.Condition, location + "/condition", trainers, error);
                    ValidateActions(test.Then, location + "/then", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (test.Otherwise is { } alternate)
                        ValidateActions(alternate, location + "/otherwise", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case TradePokemonAction trade:
                    ValidateTrade(trade, location, error);
                    if (trade.IfUnavailable is { } rejected)
                        ValidateActions(rejected, location + "/ifUnavailable", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (trade.IfCancelled is { } declined)
                        ValidateActions(declined, location + "/ifCancelled", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case GivePokemonAction pokemon:
                    if (!CanCreatePokemon(pokemon.Species, pokemon.Level))
                        error("give-pokemon", location, "Choose a species with supported acquisition data and a level from 1 to 100.");
                    if (!IsId(pokemon.Receipt))
                        error("pokemon-receipt", location + "/receipt", "Provide a stable receipt ID for this Pokémon gift within the package.");
                    if (pokemon.IfUnavailable is { } unavailable)
                        ValidateActions(unavailable, location + "/ifUnavailable", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case NicknamePokemonAction nickname:
                    if (!IsPokemonReceipt(nickname.Receipt))
                        error("pokemon-receipt", location + "/receipt", "Choose the stable receipt ID of a Pokémon gift within the package.");
                    if (nickname.IfUnavailable is { } missing)
                        ValidateActions(missing, location + "/ifUnavailable", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case ExchangeItemAction exchange:
                    if (exchange.OutgoingItem == 0 || !ItemCatalog.IsDefined((ItemId)exchange.OutgoingItem) ||
                        exchange.IncomingItem == 0 || !ItemCatalog.IsDefined((ItemId)exchange.IncomingItem) ||
                        exchange.OutgoingItem == exchange.IncomingItem || exchange.OutgoingQuantity == 0 || exchange.IncomingQuantity == 0)
                        error("exchange-item", location, "Choose two different valid items and positive quantities.");
                    if (exchange.IfUnavailable is { } unavailableExchange)
                        ValidateActions(unavailableExchange, location + "/ifUnavailable", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case PayMoneyAction payment:
                    if (payment.Amount is 0 or > WalletState.MaxMoney)
                        error("pay-money", location, $"Choose a price from 1 to {WalletState.MaxMoney}.");
                    if (payment.IfInsufficient is { } insufficientFunds)
                        ValidateActions(insufficientFunds, location + "/ifInsufficient", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case RemoveItemAction removal:
                    if (removal.Item == 0 || !ItemCatalog.IsDefined((ItemId)removal.Item) || removal.Quantity == 0)
                        error("remove-item", location, "Choose a valid item and a positive quantity.");
                    if (removal.IfInsufficient is { } failed)
                        ValidateActions(failed, location + "/ifInsufficient", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case EmoteAction emote:
                    if (emote.Actor != "PLAYER" && (emote.Actor is null || !actors.Contains(emote.Actor)))
                        error("emote-actor", location + "/actor", $"Unknown expression target '{emote.Actor}'. Choose PLAYER or an actor on this map.");
                    if (emote.Expression != EmoteExpression.Exclamation)
                        error("emote-expression", location + "/expression", "Only the exclamation expression is supported.");
                    break;
                case FacePlayerAction face when face.Actor is not null && actors.Contains(face.Actor):
                case RestoreFacingAction restore when restore.Actor is not null && actors.Contains(restore.Actor):
                case EndEventAction:
                case CloseDialogueAction:
                case JumpLedgeAction jump when Enum.IsDefined(jump.Direction) &&
                    (jump.Actor == "PLAYER" ? jump.TurnPlayerAfterTicks is null :
                        jump.Actor is not null && actors.Contains(jump.Actor) &&
                        jump.TurnPlayerAfterTicks is null or <= WaitAction.MaxTicks):
                case SceneMusicAction music when music.Track is null || IsCatalogId(music.Track, "MUS_"):
                case CampaignMessageAction message when story && IsCampaignId(message.TextId) &&
                    (message.SpeciesReceipt is null ? !message.RecoverSoleMember : IsPokemonReceipt(message.SpeciesReceipt)):
                case SayAction { TextId: null, Text: var text } when IsDialogue(text):
                case SayAction say when story && IsId(say.TextId) && IsText(say.Text, 512):
                case SetFlagAction { Flag: var flag } when IsId(flag):
                case SetVariableAction { Variable: var variable } when IsId(variable):
                case FaceActorAction { Actor: var actor, Direction: var direction }
                    when actor is not null && (actor == "PLAYER" || actors.Contains(actor)) && Enum.IsDefined(direction):
                case SetActorVisibleAction { Actor: var visible } when visible == "PLAYER" || visible is not null && actors.Contains(visible):
                case UnlockPokedexAction:
                case FanfareAction fanfare when FanfareCatalog.Supports(fanfare.Track):
                case WaitFanfareAction:
                case EditTrendAction trend when IsId(trend.ResultVariable):
                case DayCareAction:
                case HealPartyAction { Nurse: null }:
                    break;
                case HealPartyAction heal:
                    if (!map.Actors.Any(actor => actor.Id == heal.Nurse &&
                        actor.CampaignGraphics == "OBJ_EVENT_GFX_NURSE" && actor.At.Y + 2 < map.Height))
                        error("healing-nurse", location + "/nurse", "Choose a nurse actor with room for the counter on this map.");
                    break;
                case WaitAction wait:
                    if (wait.Ticks is < 1 or > WaitAction.MaxTicks)
                        error("wait-duration", location, $"Wait from 1 to {WaitAction.MaxTicks} ticks.");
                    break;
                case ParallelMovementAction group:
                    if (group.Movements is not { Length: >= 2 and <= ParallelMovementAction.MaxActors })
                    {
                        error("movement-group", location, $"Choose 2 to {ParallelMovementAction.MaxActors} actors.");
                        break;
                    }
                    var participants = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < group.Movements.Length; i++)
                    {
                        string participant = $"{location}/movements/{i}";
                        var walk = group.Movements[i];
                        CheckWalk(walk, participant);
                        if (walk?.Actor is { } id && !participants.Add(id))
                            error("movement-duplicate", participant, $"Actor '{id}' already has a walk in this group.");
                    }
                    break;
                case MoveActorAction move:
                    CheckWalk(move, location);
                    break;
                case ChooseStarterAction:
                    if (!starterContext)
                        error("starter-rescue-context", location, "Use starter selection in the bound Route 101 bag story event.");
                    break;
                case WildBattleAction wild:
                    if (!CanCreatePokemon(wild.Species, wild.Level))
                        error("wild-battle-opponent", location, "Choose a supported species and level from 1 to 100.");
                    if (!wild.AllowBag && wild.AllowCapture)
                        error("wild-battle-capture", location, "Enable the bag before allowing capture.");
                    if (wild.OnOpponentFlee is { } fled)
                        ValidateActions(fled, location + "/onOpponentFlee", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (wild.OnWin is { } won)
                        ValidateActions(won, location + "/onWin", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (wild.OnLoss is { } lost)
                        ValidateActions(lost, location + "/onLoss", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (wild.OnEscape is { } escaped)
                        ValidateActions(escaped, location + "/onEscape", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (wild.OnCapture is { } captured)
                        ValidateActions(captured, location + "/onCapture", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case CampaignBattleAction encounter:
                    if (!story || !Emerald.Battle.SourceTrainerParties.Symbols.Contains(encounter.Trainer) ||
                        !IsId(encounter.Defeat))
                        error("campaign-battle", location, "Choose a known campaign trainer and defeat message in a story event.");
                    break;
                case TrainerBattleAction battle:
                    if (battle.Trainer is null || !trainers.ContainsKey(battle.Trainer))
                        error("unknown-trainer", location, "Choose a trainer defined in this package.");
                    if (!IsDialogue(battle.Defeat) || battle.Intro is { } intro && !IsDialogue(intro))
                        error("trainer-dialogue", location, "Provide defeat dialogue and optional introduction. Limit each page to 84 characters.");
                    break;
                case IfTrainerDefeatedAction battle:
                    if (battle.Trainer is null || !trainers.ContainsKey(battle.Trainer))
                        error("unknown-trainer", location, "Choose a trainer defined in this package.");
                    ValidateActions(battle.Then, $"{location}/then", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (battle.Otherwise is { } unbeaten)
                        ValidateActions(unbeaten, $"{location}/otherwise", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case AwardBadgeAction badge:
                    if (badge.Trainer is null || !trainers.ContainsKey(badge.Trainer))
                        error("unknown-trainer", location, "Choose a trainer defined in this package.");
                    if (badge.Badge is < 1 or > 8)
                        error("badge-number", location, "Choose a badge number from 1 through 8.");
                    break;
                case IfFlagAction branch when IsId(branch.Flag):
                    ValidateActions(branch.Then, $"{location}/then", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (branch.Otherwise is { } other)
                        ValidateActions(other, $"{location}/otherwise", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case IfVariableAction branch when IsId(branch.Variable) ||
                    branch is { Variable: "$playerGender", Value: <= 1 } ||
                    branch is { Variable: "$starterChoice", Value: <= 2 } ||
                    branch is { Variable: "$playerFacing", Value: >= 1 and <= 4 }:
                    ValidateActions(branch.Then, $"{location}/then", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    if (branch.Otherwise is { } fallback)
                        ValidateActions(fallback, $"{location}/otherwise", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                case GiveItemAction gift when gift.Item != 0 && gift.Quantity > 0 && ItemCatalog.IsDefined((ItemId)gift.Item):
                    if (gift.Receipt is not null && (!story || !IsId(gift.Receipt) ||
                        gift.Quantity > 1 && GiftItemNames.Plural((ItemId)gift.Item, "") is null))
                        error("receipt", location, "Use a campaign receipt ID and an item with a supported name for this quantity.");
                    if (gift.IfFull is { } full)
                        ValidateActions(full, $"{location}/ifFull", actors, trainers, error, depth + 1, ref budget, story, starterContext, map, maps);
                    break;
                default:
                    error("invalid-action", location, "Check the event text, actor, variable, flag or runtime item ID and quantity. Limit dialogue pages to 84 characters.");
                    break;
            }
        }
    }

    private static Dictionary<string, T> Index<T>(T[] entries, Func<T, string> id, string at,
        Action<string, string, string> error) where T : class
    {
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < entries.Length; index++)
        {
            if (entries[index] is not { } entry || !(entry is NativeEvent { Story: not null } ? IsCampaignId(id(entry)) : IsId(id(entry))))
                error("invalid-id", $"{at}/{index}", "Use 1 to 64 ASCII letters, digits, underscores or hyphens, starting with a letter.");
            else if (!unique.Add(id(entry)))
                error("duplicate-id", $"{at}/{id(entry)}", "IDs must be unique within this list, including differences in case.");
            else result.Add(id(entry), entry);
        }
        return result;
    }

    // Gifts are issued locally. A reader may qualify a receipt with its issuing project.
    public static bool IsPokemonReceipt(string? value) => value?.Split(':') switch
    {
        [var local] => IsId(local),
        [var project, var receipt] => IsId(project) && IsId(receipt),
        _ => false
    };

    public static bool IsId(string? value) => value is { Length: <= 64 } && IsCampaignId(value);

    public static bool IsCampaignId(string? value) => value is { Length: > 0 and <= 128 } &&
        char.IsAsciiLetter(value[0]) && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    private static bool IsCatalogId(string value, string prefix) => value.Length > prefix.Length && IsId(value) &&
        value.StartsWith(prefix, StringComparison.Ordinal) &&
        value.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_');

    private static bool IsActorPlacementValid(SetActorPositionAction place, NativeMap map, NativeMap[] maps)
    {
        if (place.AtDoor)
            return place.ConnectedMap is null && map.CampaignBase is not null && map.Contains(place.Position) &&
                map.Terrain[map.Index(place.Position)] == NativeTerrain.Portal;
        if (place.ConnectedMap is not { } neighbor)
            return place.Actor == "PLAYER" ? IsWalkable(map, place.Position) : IsNpcSceneCell(map, place.Position);
        if (place.Actor == "PLAYER" || ConnectedTile(map, maps, neighbor, place.Position) is not { } destination)
            return false;

        var (target, tile) = destination;
        return IsWalkable(target, tile) && !(target.Warps ?? []).Any(warp => warp is not null && warp.At == tile);
    }

    private static bool CameraTileAvailable(NativeMap root, NativeMap[] maps, string targetId, NativePoint point)
    {
        if (root.Id == targetId || string.IsNullOrEmpty(targetId)) return false;

        // The renderer follows outgoing connections. Incoming one-way links only describe geometry.
        var reachable = new Dictionary<string, NativeMap>(StringComparer.Ordinal) { [root.Id] = root };
        var pending = new Queue<NativeMap>();
        pending.Enqueue(root);
        while (pending.TryDequeue(out var current))
        {
            if (current.Connections is null) return false;
            foreach (var edge in current.Connections)
            {
                if (edge is null || string.IsNullOrEmpty(edge.Map)) return false;
                var next = maps.FirstOrDefault(m => m?.Id == edge.Map);
                if (next is null || next.Width <= 0 || next.Height <= 0) return false;
                if (reachable.TryAdd(next.Id, next)) pending.Enqueue(next);
            }
        }
        if (!reachable.TryGetValue(targetId, out var target)) return false;
        try
        {
            var layout = NativeLayout.Place(reachable.Values.Select(m =>
                new NativeLayoutMap(m.Id, m.Width, m.Height, m.Connections)))[0];
            long x = (long)point.X + layout[root.Id].X - layout[targetId].X;
            long y = (long)point.Y + layout[root.Id].Y - layout[targetId].Y;
            return x >= 0 && x < target.Width && y >= 0 && y < target.Height;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static (NativeMap Map, NativePoint Tile)? ConnectedTile(NativeMap map, NativeMap[] maps, string neighbor, NativePoint point)
    {
        if (neighbor == map.Id || !SetActorPositionAction.IsInConnectedStrip(map.Width, map.Height, point))
            return null;

        var (x, y) = point;
        var direction = x < 0 ? NativeFacing.Left : x >= map.Width ? NativeFacing.Right :
            y < 0 ? NativeFacing.Up : NativeFacing.Down;
        var connection = (map.Connections ?? []).FirstOrDefault(edge => edge is not null &&
            edge.Direction == direction && edge.Map == neighbor);
        var target = maps.FirstOrDefault(candidate => candidate is not null && candidate.Id == neighbor);
        if (connection is null || target is null)
            return null;
        var tile = direction switch
        {
            NativeFacing.Left => new NativePoint(target.Width + x, y - connection.Offset),
            NativeFacing.Right => new NativePoint(x - map.Width, y - connection.Offset),
            NativeFacing.Up => new NativePoint(x - connection.Offset, target.Height + y),
            _ => new NativePoint(x - connection.Offset, y - map.Height)
        };
        return target.Contains(tile) ? (target, tile) : null;
    }

    private static bool IsNpcSceneCell(NativeMap map, NativePoint point) =>
        TryReadCell(map, point, out var terrain, out byte elevation) && Enum.IsDefined(terrain) &&
        terrain != NativeTerrain.Portal && elevation < 15 &&
        !(map.Warps ?? []).Any(warp => warp is not null && warp.At == point);

    public static bool IsWalkable(NativeMap map, NativePoint point)
    {
        if (!TryReadCell(map, point, out var terrain, out byte elevation))
            return false;
        return terrain switch
        {
            NativeTerrain.Walk or NativeTerrain.Grass or NativeTerrain.EncounterGround => elevation != 15,
            NativeTerrain.BridgeDeck => elevation == BridgeDeckElevation,
            _ => false
        };
    }

    private static bool TryReadCell(NativeMap map, NativePoint point, out NativeTerrain terrain, out byte elevation)
    {
        terrain = default;
        elevation = 0;
        if (!map.Contains(point))
            return false;
        int index = map.Index(point);
        // La rama de llegada puede referirse a un mapa que aún no se ha validado.
        if (index < 0 || map.Terrain is not { } cells || index >= cells.Length ||
            map.Elevations is { } heights && index >= heights.Length)
            return false;
        terrain = cells[index];
        elevation = map.ElevationAt(index);
        return true;
    }

    private static bool IsText(string? text, int max) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= max && !text.Any(char.IsControl);

    private static bool IsDialogue(string? text) => text is { Length: > 0 and <= 300 } &&
        text.Split('\f').All(page => !string.IsNullOrWhiteSpace(page) && page.Length <= 84 &&
            page.Count(c => c == '\n') <= 3 && page.All(c => !char.IsControl(c) || c == '\n'));
}
