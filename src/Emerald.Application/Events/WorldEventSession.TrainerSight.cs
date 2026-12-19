using System.Text.Json;
using Emerald.Battle;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class WorldEventSession
{
    private readonly HashSet<string> _attemptedAuthoredSight = new(StringComparer.Ordinal);
    private string? _lastTrainerSightMap;

    internal bool TryTrainerSight(Predicate<string>? ambientActorWalking = null)
    {
        if (IsActive || RequiresNeutralInput || TrainerBattles is null)
            return false;
        var map = _world.Maps.Find(_world.CurrentMap)!;
        if (map.Id != _lastTrainerSightMap)
        {
            _attemptedAuthoredSight.Clear();
            _lastTrainerSightMap = map.Id;
        }
        foreach (var definition in map.Objects)
        {
            bool authored = definition.AuthoredSightTrainer is not null;
            if (definition.NormalTrainerSightRange == 0 || !TrainerBattles.CanStartFromSight(authored) ||
                !authored && (!_content.SceneServicesEnabled || !_content.MovementEnabled) ||
                _objects.Find(definition.LocalId) is not { IsInvisible: false, MovementLocked: false } actor)
            {
                if (authored) _attemptedAuthoredSight.Remove(definition.LocalId);
                continue;
            }
            // The actor's logical destination is reserved before its field animation settles.
            if (authored && ambientActorWalking?.Invoke(definition.LocalId) == true) continue;
            int distance = TrainerSightDistance(_world, _objects, definition, actor);
            if (distance == 0)
            {
                if (authored) _attemptedAuthoredSight.Remove(definition.LocalId);
                continue;
            }
            string id = actor.Definition.ScriptSymbol;
            EventOperation[] prelude;
            if (definition.AuthoredSightTrainer is { } trainer)
            {
                if (_content.AuthoredTrainer(trainer) is not { } entry || _world.HasFlag(entry.DefeatFlag) ||
                    definition.SightDisabledFlag is { } stop && _world.HasFlag(stop))
                    continue;
                // Cancellation or a start failure must leave room to leave
                // the ray and try again instead of starting every field tick.
                if (!_attemptedAuthoredSight.Add(definition.LocalId)) continue;
                var cue = Sounds is null ? (EventOperation?)null : new(EventOpCode.PlaySe, "SE_PIN");
                prelude = TrainerApproach(actor, distance, cue, authored: true);
            }
            else
            {
                if (SourceTrainerEncounterCue(id) is not { } cue) continue;
                prelude = TrainerApproach(actor, distance, cue, authored: false);
            }
            var result = Begin(id, actor.Definition, actor.Definition.LocalId, prelude: prelude);
            if (!result.Accepted) return false;
            _signals.Add(new(_tick, "TrainerSight", id, _executor!.ExecutionId, $"{actor.Definition.LocalId}:{distance}"));
            return true;
        }
        return false;
    }

    private EventOperation? SourceTrainerEncounterCue(string id)
    {
        UnifiedSourceProgram program;
        try { program = _content.GetExecutable(id, _world); }
        catch (NotSupportedException) { return null; }
        // The normalized program starts with lock, defeated branch, and
        // encounter cue. Legacy fixtures have different continuations.
        var operations = program.Operations;
        if (operations.Count < 6 || operations[0].Code != EventOpCode.LockAll ||
            operations[1].Code != EventOpCode.BranchIfFlagSet || operations[2].Code != EventOpCode.PlayBgm ||
            operations[3].Code != EventOpCode.FacePlayer ||
            operations[4].Code != EventOpCode.StartTrainerBattle ||
            operations[4].Value is not (TrainerBattleEntry.Normal or TrainerBattleEntry.WithVictoryScript)) return null;
        string defeated = SourceTrainerRewards.GetNormalSingle(operations[4].Argument).DefeatFlag;
        return operations[1].Argument == defeated && !_world.HasFlag(defeated) ? operations[2] : null;
    }

    internal static int TrainerSightDistance(WorldState world, NativeObjectRegistry objects, WorldObject definition, NativeNpcState actor)
    {
        if (!TerrainRules.ElevationsMeet(world.Elevation, definition.Elevation)) return 0;
        var (dx, dy) = actor.Facing switch
        {
            Facing.Up => (0, -1), Facing.Down => (0, 1), Facing.Left => (-1, 0), _ => (1, 0)
        };
        int x = actor.X, y = actor.Y;
        int deltaX = world.Position.X - x, deltaY = world.Position.Y - y;
        int distance = deltaX * dx + deltaY * dy;
        if (distance < 1 || distance > definition.NormalTrainerSightRange ||
            deltaX != dx * distance || deltaY != dy * distance) return 0;
        for (int step = 0; step < distance; step++)
        {
            var source = world.EffectiveCell(world.CurrentMap, x, y);
            x += dx; y += dy;
            var target = world.EffectiveCell(world.CurrentMap, x, y);
            if (source is null || target is null ||
                TerrainRules.Check(source, target, actor.Facing, definition.Elevation) != WorldMovementBlockReason.None ||
                world.IsDynamicObjectStepOriginReserved(new(world.CurrentMap, (ushort)x, (ushort)y)) ||
                objects.IsOccupied(world.CurrentMap, (ushort)x, (ushort)y, actor.Definition.LocalId)) return 0;
        }
        return distance;
    }

    private static EventOperation[] TrainerApproach(NativeNpcState actor, int distance, EventOperation? cue, bool authored)
    {
        string walk = "walk_" + actor.Facing.ToString().ToLowerInvariant();
        string id = actor.Definition.LocalId;
        var commands = new List<string> { "emote_exclamation_mark", "delay_16", "delay_16", "delay_16", "delay_8", "delay_4" };
        commands.AddRange(Enumerable.Repeat(walk, distance - 1));
        var movement = new TimedMovementProgram("TrainerApproach", "src/trainer_see.c",
            "06227C0EE2F2D400F9F8D7ED60C9374A3055E79340B95914B2EDD98BDD1D2918",
            commands.Select(NativeSourceMovementCompiler.DecodeTimed).ToArray());
        var approach = new List<EventOperation> { new(EventOpCode.LockAll) };
        if (cue is { } sound) approach.Add(sound);
        approach.Add(new(authored ? EventOpCode.AuthoredMove : EventOpCode.ApplyMovement, movement.Label,
            Target: id, Argument2: JsonSerializer.Serialize(movement)));
        approach.Add(new(EventOpCode.WaitMovement, Target: id));
        int dx = actor.Facing == Facing.Right ? 1 : actor.Facing == Facing.Left ? -1 : 0;
        int dy = actor.Facing == Facing.Down ? 1 : actor.Facing == Facing.Up ? -1 : 0;
        if (!authored)
        {
            // TrainerMoveToPlayer fixes the final facing and overrides the
            // source template after approaching. Do not restart an ambient
            // two-direction callback behind the completed encounter.
            approach.Add(new(EventOpCode.SetObjectMovementType,
                "MOVEMENT_TYPE_FACE_" + actor.Facing.ToString().ToUpperInvariant(), Target: id));
            approach.Add(new(EventOpCode.SetObjectPermanentPosition, Value: actor.X + dx * (distance - 1),
                Value2: actor.Y + dy * (distance - 1), Target: id));
        }
        approach.Add(new(EventOpCode.Face, TerrainRules.Opposite(actor.Facing).ToString()));
        // Native trainers enter the shared battle program from the beginning.
        // Source trainers already handled the defeated check and cue.
        approach.Add(new(EventOpCode.Jump, authored ? "0" : "3"));
        return approach.ToArray();
    }
}
