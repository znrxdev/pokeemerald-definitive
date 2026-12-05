using System.Text.Json;
using Emerald.Battle;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class WorldEventSession
{
    internal bool TryTrainerSight002()
    {
        if (!_content.SceneServicesEnabled || !_content.MovementEnabled || IsActive || RequiresNeutralInput ||
            TrainerBattles?.HasAutomaticEntryOwner != true)
            return false;
        var map = _world.Maps.Find(_world.CurrentMap)!;
        foreach (var definition in map.Objects)
        {
            if (definition.NormalTrainerSightRange == 0 ||
                _objects.Find(definition.LocalId) is not { IsInvisible: false, MovementLocked: false } actor)
                continue;
            int distance = TrainerSightDistance002(_world, _objects, definition, actor);
            if (distance == 0) continue;
            string id = actor.Definition.ScriptSymbol;
            UnifiedSourceProgram program;
            try { program = _content.GetExecutable(id, _world); }
            catch (NotSupportedException) { continue; }
            // The normalized program starts with lock, defeated branch, and
            // encounter cue. Legacy fixtures have different continuations.
            var operations = program.Operations;
            if (operations.Count < 6 || operations[0].Code != EventOpCode.LockAll ||
                operations[1].Code != EventOpCode.BranchIfFlagSet || operations[2].Code != EventOpCode.PlayBgm ||
                operations[3].Code != EventOpCode.FacePlayer ||
                operations[4].Code != EventOpCode.StartTrainerBattle ||
                operations[4].Value is not (TrainerBattleEntry.Normal or TrainerBattleEntry.WithVictoryScript)) continue;
            var start = operations[4];
            var reward = SourceTrainerRewards098.GetNormalSingle(start.Argument);
            string defeated = reward.DefeatFlag;
            if (operations[1].Argument != defeated || _world.HasFlag(defeated)) continue;
            var result = Begin(id, actor.Definition, actor.Definition.LocalId,
                prelude: TrainerApproach002(actor, distance, operations[2]));
            if (!result.Accepted) return false;
            _signals.Add(new(_tick, "TrainerSight", id, _executor!.ExecutionId, $"{actor.Definition.LocalId}:{distance}"));
            return true;
        }
        return false;
    }

    internal static int TrainerSightDistance002(WorldState world, NativeObjectRegistry objects, WorldObject definition, NativeNpcState actor)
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
                objects.IsOccupied(world.CurrentMap, (ushort)x, (ushort)y, actor.Definition.LocalId)) return 0;
        }
        return distance;
    }

    private static EventOperation[] TrainerApproach002(NativeNpcState actor, int distance, EventOperation cue)
    {
        string walk = "walk_" + actor.Facing.ToString().ToLowerInvariant();
        string id = actor.Definition.LocalId;
        var commands = new List<string> { "emote_exclamation_mark", "delay_16", "delay_16", "delay_16", "delay_8", "delay_4" };
        commands.AddRange(Enumerable.Repeat(walk, distance - 1));
        var movement = new TimedMovementProgram("TrainerApproach", "src/trainer_see.c",
            "06227C0EE2F2D400F9F8D7ED60C9374A3055E79340B95914B2EDD98BDD1D2918",
            commands.Select(NativeSourceMovementCompiler.DecodeTimed).ToArray());
        int dx = actor.Facing == Facing.Right ? 1 : actor.Facing == Facing.Left ? -1 : 0;
        int dy = actor.Facing == Facing.Down ? 1 : actor.Facing == Facing.Up ? -1 : 0;
        return
        [
            new(EventOpCode.LockAll), cue,
            new(EventOpCode.ApplyMovement, movement.Label, Target: id, Argument2: JsonSerializer.Serialize(movement)),
            new(EventOpCode.WaitMovement, Target: id),
            // TrainerMoveToPlayer fixes the final facing and overrides the
            // source template after approaching. Do not restart an ambient
            // two-direction callback behind the completed encounter.
            new(EventOpCode.SetObjectMovementType, "MOVEMENT_TYPE_FACE_" + actor.Facing.ToString().ToUpperInvariant(), Target: id),
            new(EventOpCode.SetObjectPermanentPosition, Value: actor.X + dx * (distance - 1),
                Value2: actor.Y + dy * (distance - 1), Target: id),
            new(EventOpCode.Face, TerrainRules.Opposite(actor.Facing).ToString()),
            // Enter the facing and battle sequence after the cue.
            new(EventOpCode.Jump, "3"),
        ];
    }
}
