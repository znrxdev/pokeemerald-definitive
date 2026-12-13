using System.Text.Json;
using Emerald.Content;

namespace Emerald.World;

public static partial class NativeWorldAdapter
{
    // La importación y el montaje deben interpretar un terreno de la misma forma. Una mesa
    // y una pared se ven como Blocked en Forge, pero solo la mesa permite hablar con el vendedor.
    public static NativeTerrain ProjectTerrain(WorldCell cell) =>
        cell.Collision != 0 ? NativeTerrain.Blocked :
        SourceSurfRules002.IsSurfable(cell.Behavior) ? NativeTerrain.Water :
        cell.Behavior == 2 ? NativeTerrain.Grass :
        TerrainRules.IsBridgeDeck(cell) ? NativeTerrain.BridgeDeck :
        TerrainRules.SupportedWalkBehavior(cell.Behavior) ? NativeTerrain.Walk : NativeTerrain.Blocked;

    public static string? SingleConversation(UnifiedSourceProgram program) =>
        program.Operations is [
            { Code: EventOpCode.LockAll }, { Code: EventOpCode.FacePlayer },
            { Code: EventOpCode.Message, Argument: var message }, { Code: EventOpCode.CloseMessage },
            { Code: EventOpCode.ReleaseAll }, { Code: EventOpCode.End }
        ] ? message : null;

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
            if (entry.CampaignScript is not { } script)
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

        var objects = AdaptCampaignActors(source, map, authored, bindings, location);
        foreach (var trigger in authored.CoordEvents)
        {
            if (source.CoordEvents.Any(existing => existing.X == trigger.X && existing.Y == trigger.Y))
                throw new InvalidDataException($"{location}/stepTriggers/{trigger.Index}: occupied by a campaign trigger.");
        }
        var cells = source.Cells.ToArray();
        for (int index = 0; index < cells.Length; index++)
        {
            var original = cells[index];
            var edited = authored.Cells[index];
            if (map.Terrain[index] == NativeTerrain.Portal)
            {
                // Los índices, animaciones y direcciones de las puertas son parte del guardado.
                if (edited.Elevation != original.Elevation)
                    throw new InvalidDataException($"{location}: keep the elevation of portal ({edited.X},{edited.Y}).");
                continue;
            }
            if (map.Terrain[index] == ProjectTerrain(original) && edited.Elevation == original.Elevation)
                continue;
            if (source.Warps.Any(warp => warp.X == original.X && warp.Y == original.Y))
                throw new InvalidDataException($"{location}: cannot repaint a reserved campaign warp.");
            if (source.CoordEvents.Any(trigger => trigger.X == original.X && trigger.Y == original.Y))
                throw new InvalidDataException($"{location}: cannot repaint a reserved campaign trigger.");
            cells[index] = edited;
        }

        return source with
        {
            AdaptedByPackage = authored.AuthoredPackageId,
            AuthoredMusic = map.CampaignMusic,
            Cells = Array.AsReadOnly(cells),
            Objects = objects,
            CoordEvents = [.. source.CoordEvents, .. authored.CoordEvents.Select((trigger, index) =>
                trigger with { Index = source.CoordEvents.Count + index })],
            LandEncounters = authored.LandEncounters ?? source.LandEncounters,
            WaterEncounters = authored.WaterEncounters ?? source.WaterEncounters
        };
    }

    private static IReadOnlyList<WorldObject> AdaptCampaignActors(WorldMap source, NativeMap map, WorldMap authored,
        Dictionary<string, NativeEvent> bindings, string location)
    {
        var originals = source.Objects.ToDictionary(actor => actor.LocalId, StringComparer.Ordinal);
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
            if (entry.CampaignScript is not null && entry.CampaignScript != script)
                throw new InvalidDataException($"{location}/actors/{actor.Id}: script '{entry.CampaignScript}' does not belong to this actor.");

            // El orden inicial decide la primera dirección de paseo y el consumo de RNG.
            bool keepOrder = actor.Movement?.Kind switch
            {
                NativeActorMovementKind.WanderVertical => original.MovementType == "MOVEMENT_TYPE_WANDER_UP_AND_DOWN",
                NativeActorMovementKind.WanderHorizontal => original.MovementType == "MOVEMENT_TYPE_WANDER_RIGHT_AND_LEFT",
                _ => false
            };
            bool stationary = actor.Movement is null && original.MovementType.StartsWith("MOVEMENT_TYPE_FACE_", StringComparison.Ordinal);
            revised.Add(actor.Id, definition with
            {
                Flag = original.Flag,
                Elevation = original.X == definition.X && original.Y == definition.Y ? original.Elevation : definition.Elevation,
                RawJson = original.RawJson,
                AuthoredScript = entry.CampaignScript ?? definition.AuthoredScript,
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
            else if (original.LocalId.StartsWith("EDITION_", StringComparison.Ordinal))
            {
                if (map.Actors.Any(item => item.At == new NativePoint(original.X, original.Y)))
                    throw new InvalidDataException($"{location}/actors: occupied by service '{original.LocalId}'.");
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
