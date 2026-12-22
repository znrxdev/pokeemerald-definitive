using System.Text.Json;
using Emerald.Content;

namespace Emerald.World;

public static partial class NativeWorldAdapter
{
    private const int CounterBehavior = 0x80;

    public static NativeTerrain ProjectTerrain(WorldCell cell) =>
        cell.Collision != 0 && cell.Behavior == CounterBehavior ? NativeTerrain.Counter :
        cell.Collision != 0 ? NativeTerrain.Blocked :
        SourceSurfRules.IsSurfable(cell.Behavior) ? NativeTerrain.Water :
        cell.Behavior == 2 ? NativeTerrain.Grass :
        cell.Behavior == TerrainRules.EncounterGroundBehavior ? NativeTerrain.EncounterGround :
        TerrainRules.IsBridgeDeck(cell) ? NativeTerrain.BridgeDeck :
        BikeTravelRules.ProjectTerrain(cell.Behavior) is { } bikeTerrain ? bikeTerrain :
        TerrainRules.SupportedWalkBehavior(cell.Behavior) ? NativeTerrain.Walk : NativeTerrain.Blocked;

    public static string? SingleConversation(UnifiedSourceProgram program) =>
        program.Operations is [
            { Code: EventOpCode.LockAll }, { Code: EventOpCode.FacePlayer },
            { Code: EventOpCode.Message, Argument: var message }, { Code: EventOpCode.CloseMessage },
            { Code: EventOpCode.ReleaseAll }, { Code: EventOpCode.End }
        ] ? message : null;

    // El servicio conserva las elecciones, ramas de historia, sonido y esperas del programa común.
    public const string NurseTemplate = "PetalburgCity_PokemonCenter_1F_EventScript_Nurse";
    public const string NursePrompt = "gText_WouldYouLikeToRestYourPkmn";

    public static bool IsStandardNurse(UnifiedSourceProgram program, string actorId) =>
        program.Operations is [{ Code: EventOpCode.SetVar, Argument: "VAR_0x800B", Target: var target }, ..] &&
        target == actorId &&
        program.Operations.Any(op => op is { Code: EventOpCode.Message, Argument: NursePrompt }) &&
        program.Operations.Any(op => op is { Code: EventOpCode.Special, Argument: "StartPokemonCenterHeal" });

    private static void BindPokemonCenter(WorldMap source, NativeMap map, NativeEvent entry,
        EventContentCatalog campaign, List<UnifiedSourceProgram> programs, List<SourceDialogueEntry> dialogues,
        string package, string fingerprint)
    {
        string origin = $"forge://{package}/{map.Id}/{entry.Id}/pokemonCenter";
        using var header = JsonDocument.Parse(source.OriginalHeaderJson);
        var actors = map.Actors.Where(actor => actor.Event == entry.Id).ToArray();
        if (!header.RootElement.TryGetProperty("layout", out var layout) || layout.GetString() != "LAYOUT_POKEMON_CENTER_1F" ||
            actors is not [var actor] || actor.CampaignGraphics != "OBJ_EVENT_GFX_NURSE" ||
            source.Objects.SingleOrDefault(item => item.LocalId == actor.Id) is not
                { GraphicsId: "OBJ_EVENT_GFX_NURSE", Flag: "0" } original ||
            actor.At != new NativePoint(original.X, original.Y))
            throw new InvalidDataException($"{origin}: preserve the original Center nurse and her position at the counter.");

        var template = campaign.PrepareScript(NurseTemplate);
        if (!IsStandardNurse(template, "LOCALID_PETALBURG_NURSE"))
            throw new InvalidDataException($"{origin}: the shared nurse program has changed.");

        var operations = template.Operations.ToArray();
        operations[0] = operations[0] with { Target = actor.Id };
        var shared = campaign.Dialogue(NursePrompt);
        var question = SourceDialogueImporter.WithText(shared, entry.PokemonCenter!.Prompt);
        if (!ReferenceEquals(question, shared))
        {
            // El catálogo original se comparte entre ciudades. Una edición local necesita su propia clave.
            string key = $"{EventKey(map.Id, entry.Id)}:prompt";
            dialogues.Add(question with { Id = key, SourcePath = origin + "/prompt", SourceSha256 = fingerprint, SourceLine = 0 });
            int index = Array.FindIndex(operations, op => op is { Code: EventOpCode.Message, Argument: NursePrompt });
            operations[index] = operations[index] with { Argument = key };
        }

        programs.Add(template with
        {
            Label = entry.CampaignScript!, SourcePath = origin, SourceLine = 0, SourceSha256 = fingerprint,
            Operations = Array.AsReadOnly(operations),
            ActionSources = Array.AsReadOnly(Enumerable.Repeat(origin, operations.Length).ToArray())
        });
    }

    private static WorldMap AdaptCampaignMap(WorldMap? source, NativeMap map, WorldMap authored,
        EventContentCatalog? campaign, Dictionary<string, string> revisions,
        IReadOnlyDictionary<string, NativeMap> packageMaps)
    {
        string location = $"forge://{authored.AuthoredPackageId}/{map.Id}";
        if (campaign is null || source is null || source.Name != map.CampaignBase ||
            source.AdaptedByPackage is not null || source.AuthoredPackageId is not null ||
            source.Width != map.Width || source.Height != map.Height)
            throw new InvalidDataException($"{location}: expected the registered campaign map '{map.CampaignBase}' and its original dimensions.");

        ValidateLinks(source, map, packageMaps, location);
        var bindings = map.Events.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
        foreach (var entry in map.Events)
        {
            if (entry.CampaignScript is not { } script || entry.PokemonCenter is not null ||
                entry.ConditionalDialogue is not null || entry.Scene is not null)
                continue;
            try
            {
                var program = campaign.PrepareScript(script);
                if (entry.CampaignDialogue is not { } message)
                    continue;
                if (message != SingleConversation(program) || entry.Actions is not [SayAction say])
                    throw new InvalidDataException($"'{message}' is not the single conversation in '{script}'.");
                if (!revisions.TryAdd(message, say.Text) && revisions[message] != say.Text)
                    throw new InvalidDataException($"Conflicting text for '{message}'.");
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                throw new InvalidDataException($"{location}/events/{entry.Id}: {error.Message}", error);
            }
        }

        // Sustituir el programa conserva el disparador y su orden en la geometría original.
        foreach (var entry in map.Events)
            if (entry.Story?.Step is { } step && step.Tiles().Any(tile => !source.CoordEvents.Any(trigger =>
                trigger.Script == entry.Id && trigger.X == tile.X && trigger.Y == tile.Y &&
                trigger.Variable == step.Variable && trigger.Value == step.Value)))
                throw new InvalidDataException($"{location}/events/{entry.Id}: campaign step or condition does not match.");
        var objects = AdaptCampaignActors(source, map, authored, bindings, location);
        foreach (var trigger in authored.CoordEvents)
        {
            if (source.CoordEvents.Any(existing => existing.X == trigger.X && existing.Y == trigger.Y))
                throw new InvalidDataException($"{location}/stepTriggers/{trigger.Index}: occupied by a campaign trigger.");
        }
        // Una edición de diálogo o servicio conserva las casillas inmutables del mapa.
        WorldCell[]? cells = null;
        for (int index = 0; index < source.Cells.Count; index++)
        {
            var original = source.Cells[index];
            var edited = authored.Cells[index];
            if (map.Terrain[index] == NativeTerrain.Portal)
            {
                // Los índices, animaciones y direcciones de las puertas son parte del guardado.
                if (edited.Elevation != original.Elevation)
                    throw new InvalidDataException($"{location}: keep the elevation of portal ({edited.X},{edited.Y}).");
                continue;
            }
            // Older Forge projects grouped counters and walls under Blocked.
            var projected = ProjectTerrain(original);
            bool sameTerrain = map.Terrain[index] == projected ||
                projected == NativeTerrain.Counter && map.Terrain[index] == NativeTerrain.Blocked ||
                projected == NativeTerrain.EncounterGround && map.Terrain[index] == NativeTerrain.Walk;
            if (sameTerrain && edited.Elevation == original.Elevation)
                continue;
            if (source.Warps.Any(warp => warp.X == original.X && warp.Y == original.Y))
                throw new InvalidDataException($"{location}: cannot repaint a reserved campaign warp.");
            if (source.CoordEvents.Any(trigger => trigger.X == original.X && trigger.Y == original.Y))
                throw new InvalidDataException($"{location}: cannot repaint a reserved campaign trigger.");
            cells ??= source.Cells.ToArray();
            cells[index] = edited;
        }

        return source with
        {
            AdaptedByPackage = authored.AuthoredPackageId,
            CellVariants = authored.CellVariants,
            Shop = map.Shop,
            FloorDrops = authored.FloorDrops,
            AllowCycling = authored.AllowCycling ?? source.AllowCycling,
            InteractPoints = [.. source.InteractPoints, .. authored.InteractPoints],
            AuthoredMusic = map.CampaignMusic,
            Cells = cells is null ? source.Cells : Array.AsReadOnly(cells),
            Objects = objects,
            CoordEvents = [.. source.CoordEvents, .. authored.CoordEvents.Select((trigger, index) =>
                trigger with { Index = source.CoordEvents.Count + index })],
            LandEncounters = authored.LandEncounters ?? source.LandEncounters,
            OldRodEncounters = authored.OldRodEncounters ?? source.OldRodEncounters,
            WaterEncounters = authored.WaterEncounters ?? source.WaterEncounters
        };
    }

    private static IReadOnlyList<WorldObject> AdaptCampaignActors(WorldMap source, NativeMap map, WorldMap authored,
        Dictionary<string, NativeEvent> bindings, string location)
    {
        var originals = source.Objects.ToDictionary(actor => actor.LocalId, StringComparer.Ordinal);
        var inherited = (map.InheritedActors ?? []).ToDictionary(actor => actor.Id, StringComparer.Ordinal);
        foreach (var actor in inherited.Values)
        {
            if (!originals.TryGetValue(actor.Id, out var original) || actor.Id.StartsWith("EDITION_", StringComparison.Ordinal))
                throw new InvalidDataException($"{location}/inheritedActors/{actor.Id}: expected a registered campaign actor.");
            using var sourceJson = JsonDocument.Parse(original.RawJson);
            if (sourceJson.RootElement.GetProperty("script").GetString() != actor.Script)
                throw new InvalidDataException($"{location}/inheritedActors/{actor.Id}: script does not match the original actor.");
        }
        var revised = new Dictionary<string, WorldObject>(StringComparer.Ordinal);
        for (int index = 0; index < map.Actors.Length; index++)
        {
            var actor = map.Actors[index];
            var definition = authored.Objects[index];
            var entry = bindings[actor.Event];
            if (actor.Id.StartsWith("EDITION_", StringComparison.Ordinal))
                throw new InvalidDataException($"{location}/actors/{actor.Id}: reserved campaign service ID.");
            if (actor.CampaignGraphics is null || actor.TrainerSight is not null && entry.CampaignScript is not null)
                throw new InvalidDataException($"{location}/actors/{actor.Id}: use campaign graphics and a native event for sight battles.");
            if (!originals.TryGetValue(actor.Id, out var original))
            {
                if (actor.CampaignGraphics.StartsWith("OBJ_EVENT_GFX_VAR_", StringComparison.Ordinal))
                    throw new InvalidDataException($"{location}/actors/{actor.Id}: new actors require a concrete graphic.");
                if (entry.CampaignScript is not null)
                    throw new InvalidDataException($"{location}/actors/{actor.Id}: new actors require a native event.");
                revised.Add(actor.Id, definition);
                continue;
            }
            using var json = JsonDocument.Parse(original.RawJson);
            if (actor.CampaignGraphics.StartsWith("OBJ_EVENT_GFX_VAR_", StringComparison.Ordinal) &&
                original.GraphicsId != actor.CampaignGraphics)
                throw new InvalidDataException($"{location}/actors/{actor.Id}: unknown dynamic sprite binding.");
            var script = json.RootElement.GetProperty("script").GetString();
            if (entry.Story is not null && script != entry.Id)
                throw new InvalidDataException($"{location}/actors/{actor.Id}: preserve the campaign event ID.");
            if (entry.CampaignScript is not null && entry.CampaignScript != script)
                throw new InvalidDataException($"{location}/actors/{actor.Id}: script '{entry.CampaignScript}' does not belong to this actor.");

            // El orden inicial decide la primera dirección de paseo y el consumo de RNG.
            bool keepOrder = actor.Movement?.Kind switch
            {
                NativeActorMovementKind.WanderVertical => original.MovementType == "MOVEMENT_TYPE_WANDER_UP_AND_DOWN",
                NativeActorMovementKind.WanderHorizontal => original.MovementType == "MOVEMENT_TYPE_WANDER_RIGHT_AND_LEFT",
                _ => false
            };
            // Los mapas originales guardan rangos incluso para actores que solo giran.
            bool stationary = actor.Movement is null && original.MovementType.StartsWith("MOVEMENT_TYPE_FACE_", StringComparison.Ordinal)
                || actor.Movement?.Kind == NativeActorMovementKind.LookAround && original.MovementType == "MOVEMENT_TYPE_LOOK_AROUND";
            revised.Add(actor.Id, definition with
            {
                Flag = original.Flag,
                Elevation = original.X == definition.X && original.Y == definition.Y ? original.Elevation : definition.Elevation,
                RawJson = original.RawJson,
                AuthoredScript = actor.TrainerSight is not null ? definition.AuthoredScript :
                    entry.Story is not null ? entry.Id : entry.CampaignScript ?? definition.AuthoredScript,
                MovementType = keepOrder ? original.MovementType : definition.MovementType,
                MovementRangeX = stationary ? original.MovementRangeX : definition.MovementRangeX,
                MovementRangeY = stationary ? original.MovementRangeY : definition.MovementRangeY
            });
        }

        // Un servicio instalado puede añadir un actor propio (por ejemplo el técnico de las escaleras).
        // No lo reconstruimos desde el proyecto de autoría ni desplazamos los índices ya publicados.
        var result = new List<WorldObject>();
        foreach (var original in source.Objects)
        {
            if (revised.Remove(original.LocalId, out var actor))
                result.Add(actor);
            else if (inherited.ContainsKey(original.LocalId) || original.LocalId.StartsWith("EDITION_", StringComparison.Ordinal))
            {
                if (map.Actors.Any(item => item.At == new NativePoint(original.X, original.Y)))
                    throw new InvalidDataException($"{location}/actors: occupied by retained actor '{original.LocalId}'.");
                result.Add(original);
            }
            else
                throw new InvalidDataException($"{location}/actors/{original.LocalId}: missing persistent campaign actor.");
        }
        result.AddRange(revised.Values);
        return result.AsReadOnly();
    }

    private static void ValidateLinks(WorldMap source, NativeMap map,
        IReadOnlyDictionary<string, NativeMap> maps, string location)
    {
        var internalWarps = source.Warps.Select((warp, index) => (warp, index))
            .Where(item => maps.ContainsKey(item.warp.DestinationMap)).ToArray();
        if (map.Warps.Length != internalWarps.Length)
            throw new InvalidDataException($"{location}: keep the original internal warp IDs.");
        foreach (var (warp, index) in internalWarps)
        {
            var candidate = map.Warps.SingleOrDefault(entry => entry.Id == $"warp-{index}");
            if (candidate is null || candidate.At != new NativePoint(warp.X, warp.Y) ||
                candidate.Map != warp.DestinationMap || candidate.Destination != $"warp-{warp.DestinationWarpId}")
                throw new InvalidDataException($"{location}/warps/warp-{index}: changed a persistent warp.");
        }
        var links = source.Connections.Where(link => maps.ContainsKey(link.DestinationMap)).ToArray();
        if (map.Connections.Length != links.Length || map.Connections.Any(entry =>
            !links.Contains(new WorldConnection(entry.Map, ToFacing(entry.Direction), entry.Offset))))
            throw new InvalidDataException($"{location}: editing existing campaign edges requires a deployment change.");
    }
}
