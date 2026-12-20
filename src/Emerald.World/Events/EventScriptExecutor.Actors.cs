namespace Emerald.World;

public sealed partial class EventScriptExecutor
{
    private void SetObjectPosition(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (world is null || services?.Objects is null || op.Value is < 0 or > ushort.MaxValue || op.Value2 is < 0 or > ushort.MaxValue || services.Movement is NativeMovementScheduler positionScheduler && positionScheduler.HasActive(ExecutionId) || !services.Objects.SetObjectPosition(world, ResolveObjectTarget(op.Target), (ushort)op.Value, (ushort)op.Value2))
            throw new InvalidOperationException("Unable to set current source object position.");
        _pc++;
    }

    private void SetObjectPermanentPosition(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (op.Argument == "current")
        {
            var actor = services?.Objects?.Find(op.Target) ??
                throw new InvalidOperationException($"Cannot retain position of absent actor '{op.Target}'.");
            op = op with { Value = actor.X, Value2 = actor.Y };
        }
        if (world is null || services?.Objects is null || string.IsNullOrWhiteSpace(op.Target) || op.Value < 0 || op.Value > ushort.MaxValue || op.Value2 < 0 || op.Value2 > ushort.MaxValue ||
            !services.Objects.SetObjectPermanentPosition(world, op.Target, (ushort)op.Value, (ushort)op.Value2))
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException($"Unable to set permanent position for source object '{op.Target}'.");
        }
        _pc++;
    }

    private void SetObjectMovementType(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (world is null || services?.Objects is null || string.IsNullOrWhiteSpace(op.Target) ||
            string.IsNullOrWhiteSpace(op.Argument) ||
            !services.Objects.SetObjectMovementType(world, op.Target, op.Argument))
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException($"Unable to set movement type '{op.Argument}' for source object '{op.Target}'.");
        }
        _pc++;
    }

    private void RemoveObject(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        var objectId = string.Equals(op.Target, "PLAYER", StringComparison.Ordinal) ? op.Argument : ResolveObjectTarget(op.Target);
        if (world is null)
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException($"Unable to remove source object '{objectId}'.");
        }
        if (services?.Objects is not null && !services.Objects.RemoveObject(world, objectId))
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException($"Unable to remove source object '{objectId}'.");
        }
        world.RemoveDynamicObject(objectId);
        world.RemoveSourceObject(objectId);
        if (services?.Movement is IObjectMovementInvalidation invalidation)
            invalidation.InvalidateObject(op.Target);
        _pc++;
    }

    private void SetObjectHidden(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (services?.Objects is { } objects && world is not null)
        {
            string visibleObject = ResolveObjectTarget(op.Target);
            if (op.Argument.Length == 0)
                world.HideDynamicObject($"{world.CurrentMap}:{visibleObject}");
            else if (op.Argument == world.CurrentMap)
                objects.Find(visibleObject)?.SetInvisible(op.Value != 0);
        }
        _pc++;
    }

    private void AddObject(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        // Source `addobject VAR_0x8008` may carry the resolved
        // LOCALID in Target when the compiler preserved a C
        // object variable. Prefer that identity and retain the
        // argument fallback for direct local IDs.
        var addObjectToken = !string.IsNullOrWhiteSpace(op.Target) && !string.Equals(op.Target, "PLAYER", StringComparison.Ordinal)
            ? op.Target : op.Argument;
        var addedObject = world is not null && (services?.Objects?.AddObject(world, ResolveObjectTarget(addObjectToken)) ?? world.AddDynamicObject(ResolveObjectTarget(addObjectToken)));
        if (!addedObject)
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException($"Unable to add source object '{op.Argument}'.");
        }
        _pc++;
    }

    private void Face(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (world is null || services?.Movement is null)
            throw new InvalidOperationException("Face operation requires world and movement services.");
        var faceTarget = ResolveObjectTarget(op.Target);
        var faceDirection = string.Equals(op.Argument, "ORIGINAL", StringComparison.Ordinal)
            ? services.Objects?.Find(faceTarget)?.OriginalFacing ?? world.Facing
            : ParseFacing(op.Argument);
        services.Movement.Face(ExecutionId, faceTarget, faceDirection);
        _pc++;
    }

    private void FacePlayer(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (world is null || services?.Movement is null || services.Objects is null)
            throw new InvalidOperationException("FacePlayer requires world, movement and object services.");
        var facePlayerTarget = ResolveObjectTarget(op.Target);
        if (facePlayerTarget == "PLAYER")
        {
            var opposite = world.Facing switch
            {
                Facing.Up => Facing.Down,
                Facing.Down => Facing.Up,
                Facing.Left => Facing.Right,
                _ => Facing.Left
            };
            services.Movement.Face(ExecutionId, "PLAYER", opposite);
            _pc++;
            return;
        }
        if (services.Objects.Find(facePlayerTarget) is not { } npc)
            throw new InvalidOperationException($"Object '{facePlayerTarget}' is not registered for FacePlayer.");
        var dx = world.Position.X - npc.X;
        var dy = world.Position.Y - npc.Y;
        var face = Math.Abs(dx) >= Math.Abs(dy)
            ? (dx < 0 ? Facing.Left : Facing.Right)
            : (dy < 0 ? Facing.Up : Facing.Down);
        services.Movement.Face(ExecutionId, facePlayerTarget, face);
        _pc++;
    }

    private static Facing ParseFacing(string value) => value.Trim().ToUpperInvariant() switch
    {
        "UP" or "NORTH" => Facing.Up,
        "DOWN" or "SOUTH" => Facing.Down,
        "LEFT" or "WEST" => Facing.Left,
        "RIGHT" or "EAST" => Facing.Right,
        _ => throw new ArgumentException($"Unknown movement direction '{value}'.", nameof(value))
    };

    private string ResolveObjectTarget(string token)
    {
        if (token != "SELECTED" && Context.ObjectVars.TryGetValue(token, out var resolved))
            return resolved;
        if (token is "SELECTED" or "VAR_LAST_TALKED")
            return Context.SelectedObject?.LocalId ?? throw new InvalidOperationException("No selected source object.");
        return token;
    }
}
