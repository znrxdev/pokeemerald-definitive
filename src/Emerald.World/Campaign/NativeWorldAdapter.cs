using System.Globalization;
using System.Text.Json;
using Emerald.Content;
using Emerald.Core;

namespace Emerald.World;

public sealed record NativeTraversalContent(WorldMapCatalogue Maps, EventContentCatalog Events);

/// <summary>Projects validated Forge maps and authored event operations onto the shared world runtime.</summary>
public static partial class NativeWorldAdapter
{
    public static NativeTraversalContent Adapt(NativeProject project, string packageFingerprint,
        IEnumerable<WorldMap>? historicalMaps = null, EventContentCatalog? campaign = null,
        Func<string, string>? formatDialogue = null, bool scopeProgressToPackage = false)
    {
        var maps = project.Maps.ToDictionary(map => map.Id, StringComparer.Ordinal);
        string progressPrefix = scopeProgressToPackage ? project.Id + ":" : "";
        var integrated = (historicalMaps ?? []).ToDictionary(map => map.Id, StringComparer.Ordinal);
        var revisions = new Dictionary<string, string>(StringComparer.Ordinal);
        var programs = new List<UnifiedSourceProgram>();
        var dialogues = new List<SourceDialogueEntry>();
        foreach (var map in project.Maps)
        {
            var authored = AdaptMap(project, map, maps, progressPrefix);
            if (map.CampaignBase is null)
                integrated.Add(map.Id, authored with { AuthoredLifecycle = CompileLifecycle(map, project.Id, packageFingerprint) });
            else
            {
                var source = integrated.GetValueOrDefault(map.Id);
                integrated[map.Id] = AdaptCampaignMap(source, map, authored,
                    campaign, revisions, maps) with
                {
                    Lighting = authored.Lighting,
                    LightingTrainerFlags = authored.LightingTrainerFlags,
                    AuthoredLifecycle = CompileLifecycle(map, project.Id, packageFingerprint)
                };
                foreach (var center in map.Events.Where(entry => entry.PokemonCenter is not null))
                    BindPokemonCenter(source!, map, center, campaign!, programs, dialogues, project.Id, packageFingerprint);
                foreach (var conversation in map.Events.Where(entry => entry.ConditionalDialogue is not null))
                    BindConversation(map.Id, conversation, campaign!, programs, revisions, project.Id, packageFingerprint);
                foreach (var entry in map.Events.Where(entry => entry.Scene is not null))
                    BindScene(map, entry, campaign!, programs, revisions, project.Id, packageFingerprint);
            }
            if (map.OnTransition is { } entryRules)
                programs.Add(CompileEntry(map, entryRules, project.Id, packageFingerprint));
        }
        var catalogue = new WorldMapCatalogue(integrated.Values);
        foreach (var map in project.Maps)
        {
            foreach (var entry in map.Events.Where(entry => entry.CampaignScript is null))
                AddProgram(map, entry.Story is null || map.CampaignBase is null ? EventKey(map.Id, entry.Id) : entry.Id,
                    entry.Id, entry.Actions, story: entry.Story);
            foreach (var actor in map.Actors.Where(actor => actor.TrainerSight is not null))
            {
                var revisit = map.Events.Single(entry => entry.Id == actor.Event);
                AddProgram(map, TrainerSightEventKey(map.Id, actor.Id), $"actors/{actor.Id}", revisit.Actions, actor, revisit.Story);
            }
        }
        if (revisions.Count > 0)
            campaign = campaign!.WithDialogueText(revisions, packageFingerprint);
        var trainers = (project.Trainers ?? []).ToDictionary(
            definition => AuthoredTrainerKey(project.Id, definition.Id),
            definition => new WorldAuthoredTrainer(definition, TrainerDefeatFlag(project.Id, definition.Id)), StringComparer.Ordinal);
        return new(catalogue, new(campaign, programs, dialogues, trainers));

        void AddProgram(NativeMap map, string key, string path, NativeAction[] actions, NativeActor? trainer = null, StoryBindings? story = null)
        {
            string location = $"forge://{project.Id}/{map.Id}/{path}";
            var operations = new List<EventOperation> { new(EventOpCode.LockAll) };
            var sources = new List<string?>();
            string interaction = location;
            if (trainer?.TrainerSight is { } sight)
            {
                operations.Add(new(EventOpCode.FacePlayer, Target: trainer.Id));
                int firstGuard = operations.Count;
                if (sight.StopAfterBadge is int stop)
                    operations.Add(new(EventOpCode.BranchIfFlagSet, $"FLAG_BADGE0{stop}_GET"));
                int defeated = operations.Count;
                operations.Add(new(EventOpCode.BranchIfFlagSet, TrainerDefeatFlag(project.Id, sight.Trainer)));
                Lower([new TrainerBattleAction(sight.Trainer, sight.Defeat, sight.Intro)], operations, dialogues,
                    project.Id, key, location, packageFingerprint, map, formatDialogue, progressPrefix, sources, trainerSight: true, projectMaps: maps);
                interaction = $"forge://{project.Id}/{map.Id}/{trainer.Event}";
                if (!sight.RunInteractionAfterVictory)
                {
                    operations.Add(new(EventOpCode.ReleaseAll));
                    operations.Add(new(EventOpCode.End));
                }
                for (int guard = firstGuard; guard <= defeated; guard++)
                    operations[guard] = operations[guard] with { Target = Address(operations.Count) };
            }
            Lower(actions, operations, dialogues, project.Id, key, interaction, packageFingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: maps);
            operations.Add(new(EventOpCode.ReleaseAll));
            operations.Add(new(EventOpCode.End));
            foreach (var op in operations)
                if (op.Code == EventOpCode.Message && op.Argument.StartsWith(map.CampaignBase + "_Text_", StringComparison.Ordinal)
                    && !revisions.ContainsKey(op.Argument))
                    _ = campaign!.Dialogue(op.Argument);
                else if (op is { Code: EventOpCode.StartTrainerBattle, Value: TrainerBattleEntry.NoIntro })
                {
                    if (campaign is null || !op.Argument2.StartsWith(map.CampaignBase + "_Text_", StringComparison.Ordinal))
                        throw new InvalidDataException($"{location}: choose a defeat message from this campaign map.");
                    _ = campaign.Dialogue(op.Argument2);
                }
            if (operations.Count >= 4096) throw new InvalidDataException($"Authored event {key} exceeds the execution budget.");
            programs.Add(new(key, "forge-native-v1", location, 0, packageFingerprint, operations.AsReadOnly(), [])
            {
                ActionSources = sources.AsReadOnly()
            });
        }
    }

    internal const string VisitFlagPrefix = "FLAG_FORGE_@visit:";
    private static string MapFlag(NativeMap map, string prefix, string id) =>
        map.Actors.Any(a => a.VisibleWhen is { ResetOnExit: true } visibility && visibility.Flag == id)
            ? VisitFlagPrefix + prefix + map.Id + ":" + id
            : FlagKey(prefix + id);

    public static string FlagKey(string id) => "FLAG_FORGE_" + id;
    private static string PokemonGiftKey(string package, string receipt) =>
        receipt.Contains(':') ? $"forge:pokemon:{receipt}" : $"forge:pokemon:{package}:{receipt}";
    public static string VariableKey(string id) => "VAR_FORGE_" + id;
    public static string AuthoredTrainerKey(string package, string id) => $"forge:{package}:trainer:{id}";
    private static string TrainerDefeatFlag(string package, string id) => $"FLAG_FORGE_TRAINER_{package}:{id}";

    private static WorldMap AdaptMap(NativeProject project, NativeMap map, IReadOnlyDictionary<string, NativeMap> maps,
        string progressPrefix)
    {
        var cells = map.Terrain.Select((terrain, index) =>
        {
            // Native terrain is independent of the rendered tiles. Translate it only at the shared traversal boundary.
            (int collision, int behavior) = terrain switch
            {
                NativeTerrain.Counter => (1, CounterBehavior),
                NativeTerrain.Walk => (0, 0), NativeTerrain.Blocked => (1, 0), NativeTerrain.Grass => (0, 2),
                NativeTerrain.Water => (0, 0x10), NativeTerrain.Portal => (0, 0x61),
                NativeTerrain.LedgeRight => (1, 0x38), NativeTerrain.LedgeLeft => (1, 0x39),
                NativeTerrain.LedgeUp => (1, 0x3A), NativeTerrain.LedgeDown => (1, 0x3B),
                NativeTerrain.OceanWater => (0, 0x15), NativeTerrain.DeepWater => (0, 0x12),
                NativeTerrain.BridgeDeck => (0, TerrainRules.BridgeDeckBehavior),
                NativeTerrain.EncounterGround => (0, TerrainRules.EncounterGroundBehavior),
                NativeTerrain.BumpySlope => (0, BikeTravelRules.BumpySlope),
                NativeTerrain.VerticalBikeRail => (0, BikeTravelRules.VerticalRail),
                NativeTerrain.HorizontalBikeRail => (0, BikeTravelRules.HorizontalRail),
                NativeTerrain.IsolatedVerticalBikeRail => (0, BikeTravelRules.IsolatedVerticalRail),
                NativeTerrain.IsolatedHorizontalBikeRail => (0, BikeTravelRules.IsolatedHorizontalRail),
                _ => throw new InvalidDataException("Unknown Forge terrain.")
            };
            byte elevation = map.ElevationAt(index);
            ushort raw = checked((ushort)((elevation << 12) | (collision << 10)));
            return new WorldCell(index % map.Width, index / map.Width, raw, 0, (byte)collision, elevation, behavior, (ushort)behavior);
        }).ToArray();
        var connections = map.Connections.Select(connection =>
            new WorldConnection(connection.Map, ToFacing(connection.Direction), connection.Offset)).ToArray();
        // Only an entry requirement can opt an interaction into the party menu.
        // Optional branches inside dialogue must not turn arbitrary NPCs into field targets.
        static FieldMove? RequiredMove(NativeCondition condition) => condition switch
        {
            FieldMoveCondition move => move.Move,
            AllCondition all => all.Conditions.Select(RequiredMove).FirstOrDefault(move => move.HasValue),
            _ => null
        };
        var fieldTargets = map.Events.Where(e => e.Actions is [IfAction, ..])
            .ToDictionary(e => e.Id, e => RequiredMove(((IfAction)e.Actions[0]).Condition), StringComparer.Ordinal);
        var objects = map.Actors.Select(actor => new WorldObject(actor.Id, actor.CampaignGraphics ?? actor.Tile!,
            (ushort)actor.At.X, (ushort)actor.At.Y, map.ElevationAt(map.Index(actor.At)),
            AmbientMovementType(actor), "0", "{}")
        {
            RequiredFieldMove = actor.TrainerSight is null ? fieldTargets.GetValueOrDefault(actor.Event) : null,
            AuthoredFacing = ToFacing(actor.Facing),
            AuthoredScript = actor.TrainerSight is null ? EventKey(map.Id, actor.Event) : TrainerSightEventKey(map.Id, actor.Id),
            AuthoredStillTile = actor.CampaignGraphics is null ? actor.Tile : null,
            AuthoredVisibility = actor.VisibleWhen is { } visibility ? new(MapFlag(map, progressPrefix, visibility.Flag), visibility.Value) : null,
            MovementRangeX = checked((byte)(actor.Movement?.RangeX ?? 0)),
            MovementRangeY = checked((byte)(actor.Movement?.RangeY ?? 0)),
            NormalTrainerSightRange = actor.TrainerSight?.Range ?? 0,
            SightDisabledFlag = actor.TrainerSight?.StopAfterBadge is int stop ? $"FLAG_BADGE0{stop}_GET" : null,
            AuthoredSightTrainer = actor.TrainerSight is { } sight ? AuthoredTrainerKey(project.Id, sight.Trainer) : null
        }).ToArray();
        var warps = map.Warps.Select(warp => new WorldWarp(warp.At.X, warp.At.Y, warp.Map,
            Array.FindIndex(maps[warp.Map].Warps, candidate => candidate.Id == warp.Destination), "{}")
        { AuthoredElevation = map.ElevationAt(map.Index(warp.At)) }).ToArray();
        var triggers = (map.StepTriggers ?? []).Select((trigger, index) =>
            new WorldCoordEvent(index, trigger.At.X, trigger.At.Y, map.ElevationAt(map.Index(trigger.At)),
                VariableKey(progressPrefix + trigger.Variable), trigger.Value, EventKey(map.Id, trigger.Event), "{}")).ToArray();
        var header = new Dictionary<string, string>();
        if (map.CampaignRegion is { } region) header.Add("region_map_section", region);
        if (map.CampaignMapType is { } mapType)
            header.Add("map_type", mapType switch
            {
                NativeCampaignMapType.Town => "MAP_TYPE_TOWN",
                NativeCampaignMapType.City => "MAP_TYPE_CITY",
                NativeCampaignMapType.Route => "MAP_TYPE_ROUTE",
                _ => throw new InvalidDataException("Unknown Forge campaign map type.")
            });
        return new(map.Id, map.Name, map.Width, map.Height, Array.AsReadOnly(cells), Array.AsReadOnly(connections),
            Array.AsReadOnly(objects), Array.AsReadOnly(warps), Array.AsReadOnly(triggers), JsonSerializer.Serialize(header),
            "{}", JsonSerializer.Serialize(new { package = project.Id }))
        {
            CellVariants = AdaptCellVariants(map, progressPrefix),
            Lighting = map.Lighting,
            FloorDrops = map.FloorDrops ?? [],
            AllowCycling = map.AllowCycling,
            InteractPoints = (map.InteractPoints ?? []).Select(point =>
                new WorldInteractPoint(point.At.X, point.At.Y, map.ElevationAt(map.Index(point.At)),
                    EventKey(map.Id, point.Event), point.HideWhenFlag is { } flag ? MapFlag(map, progressPrefix, flag) : null)
                    { DetectableHiddenItem = point.DetectableHiddenItem })
                .ToArray(),
            LightingTrainerFlags = map.Lighting is { PixelsPerVictory: > 0 }
                ? map.Actors.Where(actor => actor.TrainerSight != null)
                    .Select(actor => TrainerDefeatFlag(project.Id, actor.TrainerSight!.Trainer)).Distinct().ToArray()
                : [],
            AuthoredPackageId = project.Id, AuthoredMusic = map.CampaignMusic,
            LandEncounters = WorldEncounterTable.For(map, NativeEncounterMethod.Land),
            OldRodEncounters = WorldEncounterTable.For(map, NativeEncounterMethod.OldRod),
            WaterEncounters = WorldEncounterTable.For(map, NativeEncounterMethod.Water)
        };
    }

    private static string AmbientMovementType(NativeActor actor) => actor.Movement?.Kind switch
    {
        null or NativeActorMovementKind.Stationary => "MOVEMENT_TYPE_FACE_" + ToFacing(actor.Facing).ToString().ToUpperInvariant(),
        NativeActorMovementKind.LookAround => "MOVEMENT_TYPE_LOOK_AROUND",
        NativeActorMovementKind.FaceDownAndUp => "MOVEMENT_TYPE_FACE_DOWN_AND_UP",
        NativeActorMovementKind.FaceLeftAndRight => "MOVEMENT_TYPE_FACE_LEFT_AND_RIGHT",
        NativeActorMovementKind.FaceUpAndLeft => "MOVEMENT_TYPE_FACE_UP_AND_LEFT",
        NativeActorMovementKind.FaceUpAndRight => "MOVEMENT_TYPE_FACE_UP_AND_RIGHT",
        NativeActorMovementKind.FaceDownAndLeft => "MOVEMENT_TYPE_FACE_DOWN_AND_LEFT",
        NativeActorMovementKind.FaceDownAndRight => "MOVEMENT_TYPE_FACE_DOWN_AND_RIGHT",
        NativeActorMovementKind.FaceDownLeftAndRight => "MOVEMENT_TYPE_FACE_DOWN_LEFT_AND_RIGHT",
        NativeActorMovementKind.FaceDownUpAndRight => "MOVEMENT_TYPE_FACE_DOWN_UP_AND_RIGHT",
        NativeActorMovementKind.RotateClockwise => "MOVEMENT_TYPE_ROTATE_CLOCKWISE",
        NativeActorMovementKind.RotateCounterclockwise => "MOVEMENT_TYPE_ROTATE_COUNTERCLOCKWISE",
        NativeActorMovementKind.WanderAround => "MOVEMENT_TYPE_WANDER_AROUND",
        NativeActorMovementKind.WanderHorizontal => "MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT",
        NativeActorMovementKind.WanderVertical => "MOVEMENT_TYPE_WANDER_DOWN_AND_UP",
        NativeActorMovementKind.WalkSequenceDownRightUpLeft => "MOVEMENT_TYPE_WALK_SEQUENCE_DOWN_RIGHT_UP_LEFT",
        NativeActorMovementKind.WalkSequenceDownLeftUpRight => "MOVEMENT_TYPE_WALK_SEQUENCE_DOWN_LEFT_UP_RIGHT",
        _ => throw new InvalidDataException("Unknown Forge ambient movement pattern.")
    };

    private static Facing ToFacing(NativeFacing facing) => facing switch
    {
        NativeFacing.Down => Facing.Down, NativeFacing.Up => Facing.Up,
        NativeFacing.Left => Facing.Left, NativeFacing.Right => Facing.Right,
        _ => throw new InvalidDataException("Unknown Forge facing direction.")
    };

    private static string EventKey(string map, string id) => $"forge:{map}:{id}";
    private static string TrainerSightEventKey(string map, string actor) => $"forge:{map}:trainer-sight:{actor}";

    private static void Lower(NativeAction[] actions, List<EventOperation> operations, List<SourceDialogueEntry> dialogues,
        string package, string eventKey, string location, string fingerprint, NativeMap map, Func<string, string>? formatDialogue,
        string progressPrefix, List<string?> sources, bool trainerSight = false,
        StoryBindings? story = null, Dictionary<string, string>? revisions = null, IReadOnlyDictionary<string, NativeMap>? projectMaps = null)
    {
        string Variable(string id) => story?.Variables?.Contains(id) == true ? id : VariableKey(progressPrefix + id);
        string Flag(string id) => story?.Flags.Contains(id) == true ? id : MapFlag(map, progressPrefix, id);
        string origin = location;
        for (int index = 0; index < actions.Length; index++)
        {
            int first = operations.Count;
            origin = trainerSight ? $"{location}/trainerSight" : $"{location}/{Address(index)}";
            switch (actions[index])
            {
                case CameraMoveAction pan:
                    operations.Add(new(EventOpCode.CameraMove, Address(pan.DurationTicks), pan.Position.X,
                        Target: pan.SubjectGraphics ?? "PLAYER", Value2: pan.Position.Y, Argument2: pan.ConnectedMap ?? ""));
                    break;
                case CameraFocusAction focus:
                    operations.Add(new(EventOpCode.CameraFocus, Value: focus.DurationTicks,
                        Target: focus.Actor, Value2: focus.Follow ? 1 : 0));
                    break;
                case CameraRestoreAction:
                    operations.Add(new(EventOpCode.CameraRestore));
                    break;
                case SetActorPositionAction place:
                    operations.Add(new(EventOpCode.AuthoredActorPosition,
                        place.Facing is { } standing ? ToFacing(standing).ToString() : "",
                        place.Position.X, place.Actor, place.Position.Y, place.AtDoor ? ":door" : place.ConnectedMap ?? ""));
                    break;
                case DoorAction door:
                    operations.Add(new(door.Open ? EventOpCode.OpenDoor : EventOpCode.CloseDoor,
                        FormattableString.Invariant($"{door.At.X},{door.At.Y}"), Value2: 1));
                    operations.Add(new(EventOpCode.WaitDoorAnimation));
                    break;
                case FadeScreenAction fade:
                    operations.Add(new(EventOpCode.FadeScreen, fade.Out ? "FADE_TO_BLACK" : "FADE_FROM_BLACK", Value2: 1));
                    break;
                case CampaignWarpAction exit when story is not null:
                    operations.Add(new(EventOpCode.WarpToPosition, $"{exit.Map}:{exit.Position.X}:{exit.Position.Y}"));
                    operations.Add(new(EventOpCode.WaitState, "MAP_TRANSITION"));
                    break;
                case WarpAction warp when projectMaps is not null && projectMaps.TryGetValue(warp.Map, out var destination):
                    operations.Add(new(EventOpCode.AuthoredTransfer, warp.Map, warp.Position.X, ToFacing(warp.Facing).ToString(), warp.Position.Y));
                    Lower(warp.Arrival, operations, dialogues, package, eventKey, origin + "/arrival", fingerprint,
                        destination, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
                    operations.Add(new(EventOpCode.ReleaseAll));
                    operations.Add(new(EventOpCode.End));
                    break;
                case ChoosePokemonAction selection:
                    LowerPokemonSelection(selection);
                    break;
                case ChoiceAction choice:
                    LowerChoice(choice);
                    break;
                case IfAction test:
                    Branch(new(EventOpCode.BranchUnless) { Condition = Bind(test.Condition) }, test.Then, test.Otherwise);
                    break;
                case TradePokemonAction trade when NativeContentValidation.IsId(trade.Receipt):
                    LowerActionWithUnavailableBranch(new EventOperation(EventOpCode.AuthoredTradePokemon,
                        PokemonGiftKey(package, trade.Receipt)) { TradeOffer = trade.Offer }, trade.IfUnavailable, trade.IfCancelled);
                    break;
                case GivePokemonAction pokemon when NativeContentValidation.IsId(pokemon.Receipt):
                    LowerActionWithUnavailableBranch(new(EventOpCode.AuthoredGivePokemon, PokemonGiftKey(package, pokemon.Receipt),
                        pokemon.Species, Value2: pokemon.Level), pokemon.IfUnavailable);
                    break;
                case NicknamePokemonAction nickname when NativeContentValidation.IsPokemonReceipt(nickname.Receipt):
                    LowerActionWithUnavailableBranch(new(EventOpCode.AuthoredNicknamePokemon, PokemonGiftKey(package, nickname.Receipt)),
                        nickname.IfUnavailable);
                    break;
                case PayMoneyAction payment:
                    LowerActionWithUnavailableBranch(new(EventOpCode.AuthoredPayMoney, Value: checked((int)payment.Amount)),
                        payment.IfInsufficient);
                    break;
                case ExchangeItemAction exchange:
                    LowerActionWithUnavailableBranch(new EventOperation(EventOpCode.AuthoredExchangeItem)
                    {
                        ItemExchange = new(exchange.OutgoingItem, exchange.OutgoingQuantity, exchange.IncomingItem,
                            exchange.IncomingQuantity)
                    }, exchange.IfUnavailable);
                    break;
                case RemoveItemAction remove when remove.Item != 0 && ItemCatalog.IsDefined((ItemId)remove.Item) && remove.Quantity > 0:
                    int attempt = operations.Count;
                    operations.Add(new(EventOpCode.AuthoredRemoveItem, Value: remove.Item, Value2: remove.Quantity));
                    Lower(remove.IfInsufficient ?? [], operations, dialogues, package, eventKey, origin + "/ifInsufficient",
                        fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
                    // Un fallo siempre termina el evento antes de alcanzar la recompensa.
                    operations.Add(new(EventOpCode.ReleaseAll));
                    operations.Add(new(EventOpCode.End));
                    operations[attempt] = operations[attempt] with { Target = Address(operations.Count) };
                    break;
                case EmoteAction { Expression: EmoteExpression.Exclamation } emote:
                    operations.Add(new(EventOpCode.Emote, Argument: "exclamation", Target: emote.Actor,
                        Value: emote.WaitForCompletion ? 1 : 0));
                    break;
                case RestoreFacingAction restore:
                    operations.Add(new(EventOpCode.Face, "ORIGINAL", Target: restore.Actor));
                    break;
                case FacePlayerAction facePlayer:
                    operations.Add(new(EventOpCode.FacePlayer, Target: facePlayer.Actor));
                    break;
                case EndEventAction:
                    operations.Add(new(EventOpCode.ReleaseAll));
                    operations.Add(new(EventOpCode.End));
                    break;
                case CloseDialogueAction:
                    operations.Add(new(EventOpCode.CloseMessage));
                    break;
                case ChooseStarterAction when story is not null && ChooseStarterAction.IsBag(map, eventKey):
                    operations.Add(CompileStarterSelection());
                    break;
                case WildBattleAction wild:
                    LowerWildBattle(wild);
                    break;
                case CampaignBattleAction encounter when story is not null:
                    operations.Add(new(EventOpCode.StartTrainerBattle, encounter.Trainer, TrainerBattleEntry.NoIntro, "",
                        Argument2: encounter.Defeat));
                    break;
                case JumpLedgeAction jump:
                    operations.Add(new(EventOpCode.PlaySe, "SE_LEDGE"));
                    if (jump.TurnPlayerAfterTicks is { } delay)
                        StartWalk(new MoveActorAction("PLAYER") { Path = [], StartDelayTicks = delay, FinishFacing = jump.Direction },
                            origin + "/turnPlayerAfterTicks");
                    string command = "jump_2_" + ToFacing(jump.Direction).ToString().ToLowerInvariant();
                    var program = new TimedMovementProgram($"{eventKey}:jump:{Address(operations.Count)}", origin,
                        fingerprint, [NativeSourceMovementCompiler.DecodeTimed(command)]);
                    operations.Add(new(EventOpCode.AuthoredMove, Target: jump.Actor, Argument2: JsonSerializer.Serialize(program)));
                    operations.Add(new(EventOpCode.WaitMovementAll));
                    break;
                case SceneMusicAction music:
                    if (music.Track is null && music.Persist)
                        operations.Add(new(EventOpCode.SaveBgm, "MUS_DUMMY"));
                    operations.Add(music.Track is null ? new(EventOpCode.FadeDefaultBgm) :
                        new(EventOpCode.PlayBgm, music.Track, music.Persist ? 1 : 0));
                    break;
                case CampaignMessageAction message when story is not null:
                    if (!message.TextId.StartsWith(map.CampaignBase + "_Text_", StringComparison.Ordinal))
                        throw new InvalidDataException($"{origin}: invalid campaign text ID {message.TextId}.");
                    operations.Add(new(EventOpCode.Message, message.TextId)
                    {
                        SpeciesBinding = message.SpeciesReceipt is { } receiptId
                            ? new(PokemonGiftKey(package, receiptId), message.RecoverSoleMember) : null
                    });
                    break;
                case SayAction { TextId: { } id } line when story is not null:
                    if (!id.StartsWith(map.CampaignBase + "_Text_", StringComparison.Ordinal))
                        throw new InvalidDataException($"{origin}: invalid campaign text ID {id}.");
                    if (!revisions!.TryAdd(id, line.Text) && revisions[id] != line.Text)
                    {
                        id = $"{id}:{Address(operations.Count)}";
                        revisions.Add(id, line.Text);
                    }
                    operations.Add(new(EventOpCode.Message, id));
                    break;
                case SayAction say:
                    operations.Add(new(EventOpCode.Message, AddDialogue(say.Text, "text")));
                    break;
                case SetFlagAction setFlag:
                    operations.Add(new(setFlag.Value ? EventOpCode.SetFlag : EventOpCode.ClearFlag, Flag(setFlag.Flag)));
                    break;
                case SetVariableAction setVariable:
                    operations.Add(new(EventOpCode.SetVar, Variable(setVariable.Variable), setVariable.Value));
                    break;
                case IfFlagAction flag:
                    Branch(new(flag.Value ? EventOpCode.BranchIfFlagUnset : EventOpCode.BranchIfFlagSet, Flag(flag.Flag)),
                        flag.Then, flag.Otherwise);
                    break;
                case IfVariableAction variable:
                    if (variable.Variable == "$playerGender")
                        operations.Add(new(EventOpCode.Special, "CheckPlayerGender"));
                    string variableId = variable.Variable switch
                    {
                        "$playerFacing" => "VAR_FACING",
                        "$playerGender" => "VAR_RESULT",
                        "$starterChoice" => "VAR_STARTER_MON",
                        _ => Variable(variable.Variable)
                    };
                    Branch(new(EventOpCode.BranchIfNot, variableId, variable.Value), variable.Then, variable.Otherwise);
                    break;
                case FaceActorAction face when face.Actor == "PLAYER" || map.Actors.Any(actor => actor.Id == face.Actor):
                    operations.Add(new(EventOpCode.Face, ToFacing(face.Direction).ToString(), Target: face.Actor));
                    break;
                case WaitAction { Ticks: >= 1 and <= WaitAction.MaxTicks } wait:
                    operations.Add(new(EventOpCode.Delay, Value: wait.Ticks));
                    break;
                case ParallelMovementAction { Movements.Length: >= 2 and <= ParallelMovementAction.MaxActors } group:
                    for (int i = 0; i < group.Movements.Length; i++)
                        StartWalk(group.Movements[i], $"{origin}/movements/{i}");
                    operations.Add(new(EventOpCode.WaitMovementAll));
                    break;
                case MoveActorAction move:
                    StartWalk(move, origin);
                    operations.Add(new(EventOpCode.WaitMovementAll));
                    break;
                case SetActorVisibleAction show:
                    operations.Add(new(EventOpCode.AuthoredActorVisibility, Target: show.Actor, Value: show.Visible ? 1 : 0));
                    break;
                case TrainerBattleAction battle:
                    string intro = battle.Intro is { } text ? AddDialogue(text, "intro") : "";
                    string defeat = AddDialogue(battle.Defeat, "defeat");
                    operations.Add(new(EventOpCode.StartTrainerBattle, AuthoredTrainerKey(package, battle.Trainer),
                        battle.Intro is null ? TrainerBattleEntry.AuthoredNoIntro : TrainerBattleEntry.Normal, intro, Argument2: defeat));
                    break;
                case IfTrainerDefeatedAction trainer:
                    Branch(new(EventOpCode.BranchIfFlagUnset, TrainerDefeatFlag(package, trainer.Trainer)),
                        trainer.Then, trainer.Otherwise);
                    break;
                case AwardBadgeAction badge when NativeContentValidation.IsId(badge.Trainer) && badge.Badge is >= 1 and <= 8:
                    string badgeFlag = $"FLAG_BADGE{badge.Badge.ToString("D2", CultureInfo.InvariantCulture)}_GET";
                    string afterAward = Address(operations.Count + 3);
                    operations.Add(new(EventOpCode.BranchIfFlagUnset, TrainerDefeatFlag(package, badge.Trainer), Target: afterAward));
                    operations.Add(new(EventOpCode.BranchIfFlagSet, badgeFlag, Target: afterAward));
                    operations.Add(new(EventOpCode.SetFlag, badgeFlag));
                    break;
                case GiveItemAction item when item.Item != 0 && ItemCatalog.IsDefined((ItemId)item.Item) && item.Quantity != 0:
                    int give = operations.Count;
                    operations.Add(new(EventOpCode.AuthoredGiveItem, item.Receipt is null ? "" : "story:" + item.Receipt,
                        Value: item.Item, Value2: item.Quantity));
                    if (item.Receipt is not null)
                    {
                        operations.Add(new(EventOpCode.PlayFanfare, "MUS_OBTAIN_ITEM"));
                        operations.Add(new(EventOpCode.Message, item.Quantity == 1 ? "gText_ObtainedTheItem" : "gText_ObtainedTheItems", 1));
                        operations.Add(new(EventOpCode.Delay, Value: 10));
                        operations.Add(new(EventOpCode.WaitFanfare));
                        operations.Add(new(EventOpCode.Message, "gText_PutItemInPocket"));
                    }
                    int skipFull = operations.Count;
                    operations.Add(new(EventOpCode.Jump));
                    operations[give] = operations[give] with { Target = Address(operations.Count) };
                    if (item.Receipt is not null && item.IfFull is not [CampaignMessageAction, ..])
                        operations.Add(new(EventOpCode.Message, "gText_TooBadBagIsFull"));
                    Lower(item.IfFull ?? [], operations, dialogues, package, eventKey, origin + "/ifFull", fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
                    operations[skipFull] = new(EventOpCode.Jump, Address(operations.Count));
                    break;
                case UnlockPokedexAction:
                    operations.Add(new(EventOpCode.GrantPokedex));
                    break;
                case FanfareAction fanfare:
                    operations.Add(new(EventOpCode.PlayFanfare, fanfare.Track));
                    break;
                case WaitFanfareAction:
                    operations.Add(new(EventOpCode.WaitFanfare));
                    break;
                case EditTrendAction trend:
                    operations.Add(new(EventOpCode.Special, "EditDewfordTrend", Argument2: Variable(trend.ResultVariable)));
                    break;
                case HealPartyAction heal:
                    if (heal.Nurse is { } nurse)
                    {
                        operations.Add(new(EventOpCode.Special, "StartAuthoredCenterHeal", Argument2: nurse));
                        operations.Add(new(EventOpCode.Special, "WaitAuthoredCenterHeal"));
                    }
                    operations.Add(new(EventOpCode.AuthoredHealParty));
                    break;
                case DayCareAction:
                    operations.Add(new(EventOpCode.AuthoredDayCare));
                    break;
                default:
                    throw new InvalidDataException($"Invalid or unsupported action at {origin}.");
            }

            // Una acción puede emitir varios pasos. Las ramas internas ya tienen su propia ruta.
            while (sources.Count < operations.Count)
                sources.Add(null);
            for (int pc = first; pc < operations.Count; pc++)
                sources[pc] ??= origin;
        }

        void LowerWildBattle(WildBattleAction wild)
        {
            int battle = operations.Count;
            operations.Add(new(EventOpCode.AuthoredWildBattle));
            var exits = new List<int>();
            int? win = LowerOutcome("onWin", wild.OnWin);
            int? loss = LowerOutcome("onLoss", wild.OnLoss);
            int? escape = LowerOutcome("onEscape", wild.OnEscape);
            int? opponentFlee = LowerOutcome("onOpponentFlee", wild.OnOpponentFlee);
            int? capture = LowerOutcome("onCapture", wild.OnCapture);
            int resume = operations.Count;
            operations[battle] = operations[battle] with
            {
                WildBattle = new(
                    new(wild.Species, wild.Level, wild.AllowEscape, wild.AllowCapture, loss.HasValue,
                        wild.AllowBag, wild.AllowPartySwitch, wild.FleeOnLowPlayerHp, wild.FirstBattle),
                    win ?? resume, loss, escape ?? resume, capture ?? resume, opponentFlee)
            };
            foreach (int jump in exits)
                operations[jump] = new(EventOpCode.Jump, Address(resume));

            int? LowerOutcome(string branch, NativeAction[]? actions)
            {
                if (actions is null)
                    return null;
                int start = operations.Count;
                Lower(actions, operations, dialogues, package, eventKey, origin + "/" + branch,
                    fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
                exits.Add(operations.Count);
                operations.Add(new(EventOpCode.Jump));
                return start;
            }
        }

        void LowerActionWithUnavailableBranch(EventOperation operation, NativeAction[]? unavailable, NativeAction[]? cancelled = null)
        {
            int attempt = operations.Count;
            operations.Add(operation);
            Lower(unavailable ?? [], operations, dialogues, package, eventKey, origin + "/ifUnavailable",
                fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
            operations.Add(new(EventOpCode.ReleaseAll));
            operations.Add(new(EventOpCode.End));
            if (operation.Code == EventOpCode.AuthoredTradePokemon)
            {
                operation = operation with { Argument2 = Address(operations.Count) };
                Lower(cancelled ?? [], operations, dialogues, package, eventKey, origin + "/ifCancelled",
                    fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
                operations.Add(new(EventOpCode.ReleaseAll));
                operations.Add(new(EventOpCode.End));
            }
            operations[attempt] = operation with { Target = Address(operations.Count) };
        }

        NativeCondition Bind(NativeCondition condition) => condition switch
        {
            FlagCondition flag => new FlagCondition(Flag(flag.Flag)),
            TrainerDefeatedCondition trainer => new FlagCondition(TrainerDefeatFlag(package, trainer.Trainer)),
            VariableCondition variable => variable with { Variable = Variable(variable.Variable) },
            NotCondition not => new NotCondition(Bind(not.Condition)),
            HasReceivedPokemonCondition gift => new HasReceivedPokemonCondition(PokemonGiftKey(package, gift.Receipt)),
            AllCondition all => new AllCondition(all.Conditions.Select(Bind).ToArray()),
            AnyCondition any => new AnyCondition(any.Conditions.Select(Bind).ToArray()),
            _ => condition
        };

        void StartWalk(MoveActorAction move, string at)
        {
            var movement = CompileWalk(move, $"{eventKey}:move:{Address(operations.Count)}", at, fingerprint);
            operations.Add(new(EventOpCode.AuthoredMove, Target: move.Actor, Argument2: JsonSerializer.Serialize(movement)));
        }

        void LowerPokemonSelection(ChoosePokemonAction selection)
        {
            int input = operations.Count;
            operations.Add(new(EventOpCode.AuthoredChoosePokemon));
            var options = new List<EventPokemonOption>(selection.Options.Length);
            var exits = new List<int>(selection.Options.Length);
            foreach (var option in selection.Options)
            {
                options.Add(new(new(option.Id, option.Species, option.Level), operations.Count));
                Lower(option.Actions, operations, dialogues, package, eventKey, origin + "/option:" + option.Id,
                    fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
                exits.Add(operations.Count);
                operations.Add(new(EventOpCode.Jump));
            }

            int? cancel = null;
            if (selection.IfCancelled is { } cancelled)
            {
                cancel = operations.Count;
                Lower(cancelled, operations, dialogues, package, eventKey, origin + "/ifCancelled",
                    fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
            }

            operations[input] = operations[input] with { PokemonMenu = new(options.ToArray(), cancel, selection.InitialSelection) };
            foreach (int exit in exits)
                operations[exit] = new(EventOpCode.Jump, Address(operations.Count));
        }

        void LowerChoice(ChoiceAction choice)
        {
            int question = operations.Count;
            operations.Add(new(EventOpCode.Message, choice.TextId ?? AddDialogue(choice.Prompt, "choice")));
            int input = ReserveInput();
            int? repeatInput = null;
            var options = new List<EventChoiceOption>(choice.Options.Length);
            var exits = new List<int>(choice.Options.Length);
            int? cancel = null;
            foreach (var option in choice.Options)
            {
                if (choice.CancelOption == option.Id) cancel = options.Count;
                options.Add(new(option.Text, operations.Count));
                Lower(option.Actions, operations, dialogues, package, eventKey, origin + "/option:" + option.Id,
                    fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
                // A repeat always suspends for a new answer. The branches are compiled only once.
                if (option.Id == choice.RepeatOption)
                {
                    if (choice.RepeatTextId is { } repeat)
                    {
                        operations.Add(new(EventOpCode.Message, repeat));
                        repeatInput = ReserveInput();
                    }
                    else operations.Add(new(EventOpCode.Jump, Address(question)));
                    continue;
                }
                exits.Add(operations.Count);
                operations.Add(new(EventOpCode.Jump));
            }
            BindInput(input);
            if (repeatInput is { } second) BindInput(second);

            int ReserveInput()
            {
                int offset = operations.Count;
                operations.Add(new(EventOpCode.Choice, choice.YesNo ? "VAR_RESULT" : ""));
                if (choice.YesNo)
                {
                    operations.Add(new(EventOpCode.BranchIf));
                    operations.Add(new(EventOpCode.Jump));
                }
                return offset;
            }

            void BindInput(int offset)
            {
                if (choice.YesNo)
                {
                    operations[offset + 1] = new(EventOpCode.BranchIf, "VAR_RESULT", 1, Address(options[0].Target));
                    operations[offset + 2] = new(EventOpCode.Jump, Address(options[1].Target));
                }
                else operations[offset] = operations[offset] with { Menu = new(options.ToArray(), cancel) };
            }

            foreach (int exit in exits)
                operations[exit] = new(EventOpCode.Jump, Address(operations.Count));
        }

        void Branch(EventOperation whenFalse, NativeAction[] then, NativeAction[]? otherwise)
        {
            int branch = operations.Count;
            operations.Add(whenFalse);
            Lower(then, operations, dialogues, package, eventKey, origin + "/then", fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
            int done = operations.Count;
            operations.Add(new(EventOpCode.Jump));
            operations[branch] = whenFalse with { Target = Address(operations.Count) };
            Lower(otherwise ?? [], operations, dialogues, package, eventKey, origin + "/otherwise", fingerprint, map, formatDialogue, progressPrefix, sources, story: story, revisions: revisions, projectMaps: projectMaps);
            operations[done] = new(EventOpCode.Jump, Address(operations.Count));
        }

        string AddDialogue(string text, string kind)
        {
            string id = $"{eventKey}:{kind}:{Address(operations.Count)}";
            dialogues.Add(new(1, id, origin, 0, fingerprint, text, formatDialogue?.Invoke(text) ?? text, []));
            return id;
        }
    }

    private static TimedMovementProgram CompileWalk(MoveActorAction move, string label, string origin, string fingerprint)
    {
        if (move.ValidatePath() is { } error)
            throw new InvalidDataException($"{origin}: {error}");
        var segments = move.Segments;
        // Los comandos del reloj existente solo representan esperas de 1, 2, 4, 8 o 16 ticks.
        var instructions = new List<SourceMovementInstruction>(segments.Sum(segment => segment.Tiles));
        int delay = move.StartDelayTicks;
        for (int ticks = 16; ticks > 0; ticks /= 2)
            while (delay >= ticks)
            {
                instructions.Add(NativeSourceMovementCompiler.DecodeTimed($"delay_{ticks}"));
                delay -= ticks;
            }
        int prefix = instructions.Count;
        string speed = move.Speed switch
        {
            NativeWalkSpeed.Faster => "faster_",
            NativeWalkSpeed.Fast => "fast_",
            NativeWalkSpeed.Slow => "slow_",
            _ => ""
        };
        foreach (var segment in segments)
        {
            // Un walk cambia la mirada y desplaza una casilla. El giro manual del jugador es independiente.
            string command = $"walk_{speed}{ToFacing(segment.Direction).ToString().ToLowerInvariant()}";
            var step = NativeSourceMovementCompiler.DecodeTimed(command);
            for (int i = 0; i < segment.Tiles; i++)
                instructions.Add(step);
        }
        if (move.FinishFacing is { } facing)
        {
            string turnSpeed = move.FinishSpeed == NativeWalkSpeed.Fast ? "fast" : "faster";
            var turn = NativeSourceMovementCompiler.DecodeTimed(
                $"walk_in_place_{turnSpeed}_{ToFacing(facing).ToString().ToLowerInvariant()}");
            for (int i = 0; i < (move.FinishCount ?? 1); i++)
                instructions.Add(turn);
        }
        return new TimedMovementProgram(label, origin, fingerprint, instructions.ToArray())
        {
            ConnectedMap = move.ConnectedMap,
            EnterDoor = move.EnterDoor,
            InitialDelayCommands = prefix,
            SegmentLengths = move.Path?.Select(segment => segment.Tiles).ToArray()
        };
    }

    private static string Address(int index) => index.ToString(CultureInfo.InvariantCulture);
}
