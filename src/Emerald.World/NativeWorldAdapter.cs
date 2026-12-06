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
        Func<string, string>? formatDialogue = null)
    {
        var maps = project.Maps.ToDictionary(map => map.Id, StringComparer.Ordinal);
        var catalogue = new WorldMapCatalogue((historicalMaps ?? []).Concat(project.Maps.Select(map => AdaptMap(project, map, maps))));
        var programs = new List<UnifiedSourceProgram>();
        var dialogues = new List<SourceDialogueEntry>();
        foreach (var map in project.Maps)
        foreach (var entry in map.Events)
        {
            string key = EventKey(map.Id, entry.Id);
            string location = $"forge://{project.Id}/{map.Id}/{entry.Id}";
            var operations = new List<EventOperation> { new(EventOpCode.LockAll) };
            Lower(entry.Actions, operations, dialogues, project.Id, key, location, packageFingerprint, map, formatDialogue);
            operations.Add(new(EventOpCode.ReleaseAll));
            operations.Add(new(EventOpCode.End));
            if (operations.Count >= 4096) throw new InvalidDataException($"Authored event {key} exceeds the execution budget.");
            programs.Add(new(key, "forge-native-v1", location, 0, packageFingerprint, operations.AsReadOnly(), []));
        }
        var trainers = (project.Trainers ?? []).ToDictionary(
            definition => AuthoredTrainerKey(project.Id, definition.Id),
            definition => new WorldAuthoredTrainer(definition, TrainerDefeatFlag(project.Id, definition.Id)), StringComparer.Ordinal);
        return new(catalogue, new(campaign, programs, dialogues, trainers));
    }

    public static string FlagKey(string id) => "FLAG_FORGE_" + id;
    public static string VariableKey(string id) => "VAR_FORGE_" + id;
    public static string AuthoredTrainerKey(string package, string id) => $"forge:{package}:trainer:{id}";
    private static string TrainerDefeatFlag(string package, string id) => $"FLAG_FORGE_TRAINER_{package}:{id}";

    private static WorldMap AdaptMap(NativeProject project, NativeMap map, IReadOnlyDictionary<string, NativeMap> maps)
    {
        var cells = map.Terrain.Select((terrain, index) =>
        {
            // Native terrain is independent of the rendered tiles. Translate it only at the shared traversal boundary.
            (int collision, int behavior) = terrain switch
            {
                NativeTerrain.Walk => (0, 0), NativeTerrain.Blocked => (1, 0), NativeTerrain.Grass => (0, 2),
                NativeTerrain.Water => (0, 0x10), NativeTerrain.Portal => (0, 0x61),
                _ => throw new InvalidDataException("Unknown Forge terrain.")
            };
            byte elevation = map.ElevationAt(index);
            ushort raw = checked((ushort)((elevation << 12) | (collision << 10)));
            return new WorldCell(index % map.Width, index / map.Width, raw, 0, (byte)collision, elevation, behavior, (ushort)behavior);
        }).ToArray();
        var connections = map.Connections.Select(connection =>
            new WorldConnection(connection.Map, ToFacing(connection.Direction), connection.Offset)).ToArray();
        var objects = map.Actors.Select(actor => new WorldObject(actor.Id, actor.CampaignGraphics ?? actor.Tile!,
            (ushort)actor.At.X, (ushort)actor.At.Y, map.ElevationAt(map.Index(actor.At)),
            "MOVEMENT_TYPE_FACE_" + ToFacing(actor.Facing).ToString().ToUpperInvariant(), "0", "{}")
        {
            AuthoredScript = EventKey(map.Id, actor.Event),
            AuthoredStillTile = actor.CampaignGraphics is null ? actor.Tile : null,
            AuthoredVisibility = actor.VisibleWhen is { } visibility ? new(FlagKey(visibility.Flag), visibility.Value) : null
        }).ToArray();
        var warps = map.Warps.Select(warp => new WorldWarp(warp.At.X, warp.At.Y, warp.Map,
            Array.FindIndex(maps[warp.Map].Warps, candidate => candidate.Id == warp.Destination), "{}")
        { AuthoredElevation = map.ElevationAt(map.Index(warp.At)) }).ToArray();
        var triggers = (map.StepTriggers ?? []).Select((trigger, index) =>
            new WorldCoordEvent(index, trigger.At.X, trigger.At.Y, map.ElevationAt(map.Index(trigger.At)),
                VariableKey(trigger.Variable), trigger.Value, EventKey(map.Id, trigger.Event), "{}")).ToArray();
        var header = map.CampaignRegion is { } region ? JsonSerializer.Serialize(new { region_map_section = region }) : "{}";
        return new(map.Id, map.Name, map.Width, map.Height, Array.AsReadOnly(cells), Array.AsReadOnly(connections),
            Array.AsReadOnly(objects), Array.AsReadOnly(warps), Array.AsReadOnly(triggers), header, "{}", JsonSerializer.Serialize(new { package = project.Id }))
        { AuthoredPackageId = project.Id, AuthoredMusic = map.CampaignMusic, LandEncounters = WorldEncounterTable.LandFor(map) };
    }

    private static Facing ToFacing(NativeFacing facing) => facing switch
    {
        NativeFacing.Down => Facing.Down, NativeFacing.Up => Facing.Up,
        NativeFacing.Left => Facing.Left, NativeFacing.Right => Facing.Right,
        _ => throw new InvalidDataException("Unknown Forge facing direction.")
    };

    private static string EventKey(string map, string id) => $"forge:{map}:{id}";

    private static void Lower(NativeAction[] actions, List<EventOperation> operations, List<SourceDialogueEntry> dialogues,
        string package, string eventKey, string location, string fingerprint, NativeMap map, Func<string, string>? formatDialogue)
    {
        foreach (var action in actions)
        {
            switch (action)
            {
                case SayAction say:
                    operations.Add(new(EventOpCode.Message, AddDialogue(say.Text, "text")));
                    break;
                case SetFlagAction setFlag:
                    operations.Add(new(setFlag.Value ? EventOpCode.SetFlag : EventOpCode.ClearFlag, FlagKey(setFlag.Flag)));
                    break;
                case SetVariableAction setVariable:
                    operations.Add(new(EventOpCode.SetVar, VariableKey(setVariable.Variable), setVariable.Value));
                    break;
                case IfFlagAction flag:
                    Branch(new(flag.Value ? EventOpCode.BranchIfFlagUnset : EventOpCode.BranchIfFlagSet, FlagKey(flag.Flag)),
                        flag.Then, flag.Otherwise);
                    break;
                case IfVariableAction variable:
                    Branch(new(EventOpCode.BranchIfNot, VariableKey(variable.Variable), variable.Value), variable.Then, variable.Otherwise);
                    break;
                case FaceActorAction face when face.Actor == "PLAYER" || map.Actors.Any(actor => actor.Id == face.Actor):
                    operations.Add(new(EventOpCode.Face, ToFacing(face.Direction).ToString(), Target: face.Actor));
                    break;
                case MoveActorAction move:
                    var instructions = move.Steps.Select(step => NativeSourceMovementCompiler.DecodeTimed(
                        $"walk_{ToFacing(step).ToString().ToLowerInvariant()}")).ToArray();
                    var movement = new TimedMovementProgram($"{eventKey}:move:{Address(operations.Count)}", location, fingerprint, instructions);
                    operations.Add(new(EventOpCode.AuthoredMove, Target: move.Actor, Argument2: JsonSerializer.Serialize(movement)));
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
                case GiveItemAction item when item.Item != 0 && Enum.IsDefined((ItemId)item.Item) && item.Quantity != 0:
                    int give = operations.Count;
                    operations.Add(new(EventOpCode.AuthoredGiveItem, Value: item.Item, Value2: item.Quantity));
                    int skipFull = operations.Count;
                    operations.Add(new(EventOpCode.Jump));
                    operations[give] = operations[give] with { Target = Address(operations.Count) };
                    Lower(item.IfFull ?? [], operations, dialogues, package, eventKey, location, fingerprint, map, formatDialogue);
                    operations[skipFull] = new(EventOpCode.Jump, Address(operations.Count));
                    break;
                case HealPartyAction:
                    operations.Add(new(EventOpCode.AuthoredHealParty));
                    break;
                default:
                    throw new InvalidDataException($"Invalid or unsupported action in authored event {eventKey}.");
            }
        }

        void Branch(EventOperation whenFalse, NativeAction[] then, NativeAction[]? otherwise)
        {
            int branch = operations.Count;
            operations.Add(whenFalse);
            Lower(then, operations, dialogues, package, eventKey, location, fingerprint, map, formatDialogue);
            int done = operations.Count;
            operations.Add(new(EventOpCode.Jump));
            operations[branch] = whenFalse with { Target = Address(operations.Count) };
            Lower(otherwise ?? [], operations, dialogues, package, eventKey, location, fingerprint, map, formatDialogue);
            operations[done] = new(EventOpCode.Jump, Address(operations.Count));
        }

        string AddDialogue(string text, string kind)
        {
            string id = $"{eventKey}:{kind}:{Address(operations.Count)}";
            dialogues.Add(new(1, id, location, 0, fingerprint, text, formatDialogue?.Invoke(text) ?? text, []));
            return id;
        }
    }

    private static string Address(int index) => index.ToString(CultureInfo.InvariantCulture);
}
