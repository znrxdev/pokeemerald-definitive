using System.Text.Json;
using Emerald.Application;
using Emerald.Content;
using Emerald.World;

namespace Emerald.Forge.Core;

public sealed record CampaignConversion(string Project, int Actors, int EditableDialogues,
    string[] LinkedScenes, int RetainedTriggers, int RetainedSigns, int ExternalWarps, int ExternalConnections,
    string[] Shops, string[] Centers, string[] ConditionalDialogues, string[] InheritedActors);

public static partial class LegacyWorkspace
{
    // Recupera los atlas locales de un checkout limpio sin regenerar project.json. La huella
    // del nombre y la paleta impiden mezclar las coordenadas de dos revisiones distintas.
    internal static void PrepareCampaign(string checkout, ForgeProjectFile source)
    {
        var maps = new List<WorldMap>();
        string directory = Path.GetDirectoryName(source.Path)!;
        foreach (var map in source.Project.Maps.Where(map => map.CampaignBase is not null))
        {
            var origin = Open(checkout, map.CampaignBase!);
            maps.Add(PokemonCenterMaintenance001.Apply(origin.World));
            var tileset = ForgeWorkspace.Tileset(source.Project, map.Tileset);
            string image = NativeContentFiles.Inside(directory, tileset.Image);
            if (File.Exists(image))
                continue;

            var palette = TilePalette(origin);
            byte[] png = ForgePng.Write(palette.Image);
            string hash = NativeContentFiles.Fingerprint(png);
            if (!tileset.Image.EndsWith($"-{hash[..12]}.png", StringComparison.Ordinal) ||
                !palette.Tileset.Tiles.SequenceEqual(tileset.Tiles))
                throw new InvalidDataException($"{map.Id}: missing local artwork '{tileset.Image}' does not match '{origin.Name}'.");
            NativeContentFiles.ReplaceFile(image, png, overwrite: false);
        }
        var errors = ForgeWorkspace.Validate(source);
        if (errors.Count > 0)
            throw new NativeContentException(errors);

        // La edición de los vínculos se comprueba antes de publicar el paquete. El montaje del
        // juego repetirá estas comprobaciones sobre el catálogo realmente instalado.
        string events = Path.Combine(checkout, "src", "Emerald.Godot", "Events");
        var history = HistoricalCampaign.Load(name => File.ReadAllBytes(Path.Combine(events, name)));
        NativeWorldAdapter.Adapt(ForgeWorkspace.Compile(source.Project), source.Fingerprint,
            maps, history.CreateCatalog(), scopeProgressToPackage: true);
    }

    /// <summary>Convierte un conjunto conectado conservando los enlaces del mundo que quedan fuera de la selección.</summary>
    public static CampaignConversion AdaptCampaign(string checkout, string[] names, string output)
    {
        if (names.Length == 0)
            throw new ArgumentException("Select the registered campaign maps to convert.");
        var sources = names.Select(name => Open(checkout, name)).ToArray();
        string directory = Path.Combine(sources[0].HostDirectory, "Events");
        var history = HistoricalCampaign.Load(name => File.ReadAllBytes(Path.Combine(directory, name)));
        var imported = InitializeMapProject(sources, output, history.CreateCatalog(), history.CenterBindings);
        var maps = imported.Project.Project.Maps;
        var events = maps.SelectMany(map => map.Events).ToArray();
        return new(imported.Project.Path, maps.Sum(map => map.Actors.Length),
            events.Count(entry => entry.CampaignDialogue is not null),
            events.Where(entry => entry.CampaignDialogue is null && entry.PokemonCenter is null &&
                entry.ConditionalDialogue is null).Select(entry => entry.CampaignScript!).ToArray(),
            imported.Maps.Sum(map => map.OmittedCoordinateEvents), imported.Maps.Sum(map => map.OmittedBackgroundEvents),
            imported.Maps.Sum(map => map.OmittedWarps), imported.Maps.Sum(map => map.OmittedConnections),
            maps.Where(map => map.Shop is not null).Select(map => map.Id).ToArray(),
            events.Where(entry => entry.PokemonCenter is not null).Select(entry => entry.Id).ToArray(),
            events.Where(entry => entry.ConditionalDialogue is not null).Select(entry => entry.Id).ToArray(),
            maps.SelectMany(map => (map.InheritedActors ?? []).Select(actor =>
                $"{map.Id}/{actor.Id}/{actor.Script}: {actor.Reason}")).ToArray());
    }

    private static NativeMap LinkActors(LegacyMapFile source, NativeMap map, EventContentCatalog campaign, string centers)
    {
        var events = new Dictionary<string, NativeEvent>(StringComparer.Ordinal);
        var actors = new List<NativeActor>();
        var inherited = new List<InheritedCampaignActor>();
        foreach (var actor in source.World.Objects)
        {
            using var raw = JsonDocument.Parse(actor.RawJson);
            string script = raw.RootElement.GetProperty("script").GetString()!;
            try
            {
                if (ProjectPokemonCenters.IsRegisteredNurse(centers, source.World, actor))
                {
                    events.Add(script, new(script, [])
                    {
                        CampaignScript = script,
                        PokemonCenter = new(campaign.Dialogue(NativeWorldAdapter.NursePrompt).RawText)
                    });
                    actors.Add(ConvertActor(actor, script));
                    continue;
                }
                // Mantener el objeto completo conserva las referencias de escena, la visión y los cultivos.
                // El informe distingue los guiones ausentes de los actores sin interacción.
                if (script == "0x0")
                {
                    inherited.Add(new(actor.LocalId, script, "Scene actor without an interaction script."));
                    continue;
                }
                UnifiedSourceProgram program;
                try { program = campaign.PrepareScript(script); }
                catch (NotSupportedException error)
                {
                    inherited.Add(new(actor.LocalId, script, "Unavailable event: " + error.Message));
                    continue;
                }
                if (actor.BerryPlotId002 is not null || actor.NormalTrainerSightRange > 0 ||
                    actor.GraphicsId is "OBJ_EVENT_GFX_ITEM_BALL" or "OBJ_EVENT_GFX_CUTTABLE_TREE")
                {
                    inherited.Add(new(actor.LocalId, script, "Campaign-managed field or trainer interaction."));
                    continue;
                }
                string? dialogue = NativeWorldAdapter.SingleConversation(program);
                NativeAction[] actions = dialogue is null ? [] : [new SayAction(campaign.Dialogue(dialogue).RawText)];
                bool nurse = actor.GraphicsId == "OBJ_EVENT_GFX_NURSE" &&
                    NativeWorldAdapter.IsStandardNurse(program, actor.LocalId) &&
                    program.Operations.Skip(1).SequenceEqual(campaign.PrepareScript(NativeWorldAdapter.NurseTemplate).Operations.Skip(1));
                events.TryAdd(script, new(script, actions)
                {
                    CampaignScript = script, CampaignDialogue = dialogue,
                    PokemonCenter = nurse ? new(campaign.Dialogue(NativeWorldAdapter.NursePrompt).RawText) : null,
                    ConditionalDialogue = NativeWorldAdapter.ConditionalConversation(program, campaign),
                    Scene = nurse ? null : NativeWorldAdapter.CampaignScene(program, campaign, source.Name)
                });
                actors.Add(ConvertActor(actor, script));
            }
            catch (Exception error) when (error is NotSupportedException or InvalidDataException)
            {
                throw new InvalidDataException($"{map.Id}/actors/{actor.LocalId}/events/{script}: {error.Message}", error);
            }
        }
        return map with
        {
            CampaignBase = source.Name, Actors = actors.ToArray(), Events = events.Values.ToArray(),
            InheritedActors = inherited.Count == 0 ? null : inherited.ToArray(),
            Shop = NativeShop.FromCampaign(map.Id)
        };
    }

    private static NativeActor ConvertActor(WorldObject actor, string script)
    {
        var kind = actor.MovementType switch
        {
            "MOVEMENT_TYPE_FACE_DOWN" or "MOVEMENT_TYPE_FACE_UP" or
                "MOVEMENT_TYPE_FACE_LEFT" or "MOVEMENT_TYPE_FACE_RIGHT" => NativeActorMovementKind.Stationary,
            "MOVEMENT_TYPE_WANDER_AROUND" => NativeActorMovementKind.WanderAround,
            "MOVEMENT_TYPE_WANDER_UP_AND_DOWN" or "MOVEMENT_TYPE_WANDER_DOWN_AND_UP" => NativeActorMovementKind.WanderVertical,
            "MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT" or "MOVEMENT_TYPE_WANDER_RIGHT_AND_LEFT" => NativeActorMovementKind.WanderHorizontal,
            "MOVEMENT_TYPE_LOOK_AROUND" => NativeActorMovementKind.LookAround,
            _ => throw new NotSupportedException($"Unmapped movement '{actor.MovementType}'.")
        };
        var facing = SourceNpcFacing002.InitialFacing(actor.MovementType);
        return new(actor.LocalId, new(actor.X, actor.Y), ToNativeFacing(facing), null, script)
        {
            CampaignGraphics = actor.GraphicsId,
            Movement = kind == NativeActorMovementKind.Stationary ? null :
                kind == NativeActorMovementKind.LookAround ? new(kind, 0, 0) :
                new(kind, actor.MovementRangeX, actor.MovementRangeY)
        };
    }
}
