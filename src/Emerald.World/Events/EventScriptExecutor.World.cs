namespace Emerald.World;

public sealed partial class EventScriptExecutor
{
    private void SetPlayerVisibility(EventOperation op, WorldState? world)
    {
        if (world is null)
            throw new InvalidOperationException("Player visibility requires world.");
        _visibilityBefore ??= (world.CurrentMap, world.IsPlayerHidden);
        world.SetPlayerHidden(op.Code == EventOpCode.HidePlayer);
        _pc++;
    }

    private void AnimateDoor(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        var coordinates = op.Argument.Split(',', StringSplitOptions.TrimEntries);
        if (coordinates.Length != 2)
            throw new InvalidDataException("Invalid source door coordinate operands.");
        int doorX = ReadSourceValue(coordinates[0], services, world);
        int doorY = ReadSourceValue(coordinates[1], services, world);
        (services?.Doors ?? throw new NotSupportedException("Door service unavailable."))
            .Start(ExecutionId, doorX, doorY, op.Code == EventOpCode.OpenDoor, authored: op.Value2 == 1);
        if (op.Code == EventOpCode.OpenDoor)
            services.Sounds?.Play(ExecutionId, "SE_DOOR");
        _pc++;
    }

    private void WaitDoorAnimation(NativeEventServices? services)
    {
        if (services?.Doors is null)
            throw new NotSupportedException("Door service unavailable.");
        if (services.Doors.IsActive)
        {
            Context.Phase = WorldEventPhase.SuspendedForDoor;
            return;
        }
        _pc++;
    }

    private void UpdateTransfer(EventOperation op, NativeEventServices? services)
    {
        var transfer = services?.Warps ?? throw new NotSupportedException("Transfer service unavailable.");
        if (!_authoredTransferPending)
        {
            services?.Camera?.Restore(ExecutionId);
            transfer.RequestTransfer(ExecutionId, op.Argument, checked((ushort)op.Value),
                checked((ushort)op.Value2), ParseFacing(op.Target));
            _authoredTransferPending = true;
        }
        if (!transfer.Complete(ExecutionId))
        {
            Context.Phase = WorldEventPhase.SuspendedForWarp;
            return;
        }
        _authoredTransferPending = false;
        Context.ClearSelectedObject();
        _pc++;
    }

    private void RequestWarp(EventOperation op, NativeEventServices? services)
    {
        services?.Camera?.Restore(ExecutionId);
        var warp = op.Argument.Split(':');
        if (warp.Length != 3 || !ushort.TryParse(warp[1], out var wx) || !ushort.TryParse(warp[2], out var wy))
            throw new InvalidDataException("Invalid source warp operands.");
        (services?.Warps ?? throw new NotSupportedException("Script warp service unavailable.")).Request(ExecutionId, warp[0], wx, wy, op.Code == EventOpCode.WarpSilent);
        _pc++;
    }

    private void InitializeBerryTree(EventOperation op, WorldState? world)
    {
        if (world is null)
            throw new InvalidOperationException("Berry initialization requires world state.");
        world.InitializeBerryTree(op.Argument, op.Target, op.Value, op.Value2);
        _pc++;
    }

    private void SetRespawn(EventOperation op, WorldState? world)
    {
        if (world is null)
            throw new InvalidOperationException("Respawn requires world.");
        world.SetRespawn(op.Argument);
        _pc++;
    }

    private void SetDynamicWarp(EventOperation op, WorldState? world)
    {
        if (world is null)
            throw new InvalidOperationException("Dynamic warp requires world.");
        world.SetDynamicWarp(op.Argument, checked((ushort)op.Value), checked((ushort)op.Value2));
        _pc++;
    }

    private void SetGraphicsVariable(EventOperation op, WorldState? world)
    {
        if (world is null)
            throw new InvalidOperationException("Graphics variable requires world.");
        Context.Vars[op.Argument] = op.Value;
        world.SetSourceGraphics(op.Argument, op.Value, op.Argument2);
        _pc++;
    }

    private void SetVar(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        Context.Vars[op.Argument] = op.Value;
        if (!string.IsNullOrWhiteSpace(op.Target) && !string.Equals(op.Target, "PLAYER", StringComparison.Ordinal))
            Context.ObjectVars[op.Argument] = op.Target;
        else
            Context.ObjectVars.Remove(op.Argument);
        if (services?.State is { } stateForVar)
            stateForVar.SetVariable(op.Argument, op.Value);
        else
            world?.SetVar(op.Argument, op.Value);
        _pc++;
    }

    private void CopyVar(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        var copiedValue = services?.State?.ReadVariable(op.Target) ?? Context.Vars.GetValueOrDefault(op.Target);
        Context.Vars[op.Argument] = copiedValue;
        if (services?.State is { } copyState)
            copyState.SetVariable(op.Argument, copiedValue);
        else
            world?.SetVar(op.Argument, copiedValue);
        _pc++;
    }

    private void AddVar(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (op.Argument.StartsWith("GAME_STAT_GAME_STAT_", StringComparison.Ordinal))
        {
            int count = Context.Vars.GetValueOrDefault(op.Argument);
            if (op.Value != 1 || count == int.MaxValue)
                throw new NotSupportedException("Unrepresented source statistic increment.");
            ApplyVariableArithmetic(op.Argument, count + 1, world, services);
        }
        else
            ApplyVariableArithmetic(op.Argument, (Context.Vars.GetValueOrDefault(op.Argument) + op.Value) & 0xFFFF, world, services);
        _pc++;
    }

    private void SubVar(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        var subtrahend = Context.Vars.GetValueOrDefault(op.Target);
        ApplyVariableArithmetic(op.Argument, (Context.Vars.GetValueOrDefault(op.Argument) - subtrahend) & 0xFFFF, world, services);
        _pc++;
    }

    private void SetFlag(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (world is not null && op.Argument.StartsWith("FLAG_FORGE_", StringComparison.Ordinal))
            services?.Objects?.ValidateAuthoredVisibilityChange(world, op.Argument, true);
        Context.Flags.Add(op.Argument);
        if (services?.State is { } stateForFlag)
            stateForFlag.SetFlag(op.Argument);
        else
            world?.SetFlag(op.Argument);
        if (world is not null && (services?.Doors is not null || op.Argument.StartsWith("FLAG_FORGE_", StringComparison.Ordinal)))
            services?.Objects?.RefreshVisibility(world);
        _pc++;
    }

    private void SetMetatile(EventOperation op, WorldState? world)
    {
        if (world is null || !TryParseMetatile(op.Argument, out var mx, out var my, out _, out var collision))
            throw new InvalidDataException("Invalid source metatile operands.");
        world.ApplySourceMetatile(mx, my, op.Value, collision);
        _pc++;
    }

    private void ClearFlag(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (world is not null && op.Argument.StartsWith("FLAG_FORGE_", StringComparison.Ordinal))
            services?.Objects?.ValidateAuthoredVisibilityChange(world, op.Argument, false);
        Context.Flags.Remove(op.Argument);
        if (services?.State is { } stateForClear)
            stateForClear.ClearFlag(op.Argument);
        else
            world?.ClearFlag(op.Argument);
        if (world is not null)
            services?.Objects?.RefreshVisibility(world);
        _pc++;
    }

    private void WaitState(EventOperation op, NativeEventServices? services, Func<string, bool>? waitState)
    {
        if (services?.Warps is { } warps)
        {
            if (!warps.Complete(ExecutionId))
            {
                Context.Phase = WorldEventPhase.SuspendedForWarp;
                return;
            }

            _pc++;
            return;
        }
        if (waitState is not null && waitState(op.Argument))
        {
            _pc++;
            return;
        }
        Context.Phase = WorldEventPhase.SuspendedForChoice;
        return;
    }

    private static bool TryParseMetatile(string value, out ushort x, out ushort y, out string name, out bool collision)
    {
        x = y = 0;
        name = string.Empty;
        collision = false;
        var parts = value.Split(':', 4, StringSplitOptions.TrimEntries);
        if (parts.Length != 4 || !ushort.TryParse(parts[0], out x) || !ushort.TryParse(parts[1], out y) || string.IsNullOrWhiteSpace(parts[2]))
            return false;
        if (!bool.TryParse(parts[3], out collision))
            return false;
        name = parts[2];
        return true;
    }

    private void ApplyVariableArithmetic(string variable, int value, WorldState? world, NativeEventServices? services)
    {
        Context.Vars[variable] = value;
        if (services?.State is { } state)
            state.SetVariable(variable, value);
        else
            world?.SetVar(variable, value);
    }
}
