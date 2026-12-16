namespace Emerald.World;

public sealed partial class EventScriptExecutor
{
    private void WaitMovement(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        var requestedTarget = ResolveMovementTarget(op.Target, world, services?.Objects);
        var waitsForLastMoved = string.Equals(requestedTarget, "LAST_MOVED", StringComparison.Ordinal);
        var movementTarget = waitsForLastMoved
            ? _externalMovementClock ? Context.LastMovementObjectId ?? "PLAYER" : Context.MovementTokens.FirstOrDefault(pair => pair.Value == Context.MovementToken).Key ?? "PLAYER"
            : (string.IsNullOrWhiteSpace(requestedTarget) ? "PLAYER" : requestedTarget);
        var movementToken = waitsForLastMoved ? Context.MovementToken :
            Context.MovementTokens.TryGetValue(movementTarget, out var targetToken) ? targetToken : (_externalMovementClock ? null : Context.MovementToken);
        if (services?.Movement is null || movementToken is null)
        {
            _pc++;
            return;
        }
        if (_externalMovementClock && !services.Movement.IsComplete(ExecutionId, movementToken))
        {
            Context.Phase = WorldEventPhase.SuspendedForMovement;
            return;
        }

        if (!services.Movement.IsComplete(ExecutionId, movementToken))
        {
            try
            {
                if (waitsForLastMoved)
                    services.Movement.TickAll(ExecutionId);
                else
                    services.Movement.Tick(ExecutionId, movementToken);
            }
            catch (InvalidOperationException)
            {
                if (services.Host.InputLocked)
                    services.Host.ReleaseAll();
                Context.Phase = WorldEventPhase.Failed;
                throw;
            }
            if (!services.Movement.IsComplete(ExecutionId, movementToken))
            {
                Context.Phase = WorldEventPhase.SuspendedForMovement;
                return;
            }
        }
        Context.MovementTokens.Remove(movementTarget);
        if (!_externalMovementClock)
            Context.MovementToken = Context.MovementTokens.Values.LastOrDefault();
        _pc++;
    }

    private void WaitMovementAll(NativeEventServices? services)
    {
        if (services?.Movement is null || Context.MovementTokens.Count == 0)
        {
            _pc++;
            return;
        }
        if (_externalMovementClock && !Context.MovementTokens.Values.All(token => services.Movement.IsComplete(ExecutionId, token)))
        {
            Context.Phase = WorldEventPhase.SuspendedForMovement;
            return;
        }

        if (!Context.MovementTokens.Values.All(token => services.Movement.IsComplete(ExecutionId, token)))
        {
            try
            {
                services.Movement.TickAll(ExecutionId);
            }
            catch (InvalidOperationException)
            {
                if (services.Host.InputLocked)
                    services.Host.ReleaseAll();
                Context.Phase = WorldEventPhase.Failed;
                throw;
            }
            if (!Context.MovementTokens.Values.All(token => services.Movement.IsComplete(ExecutionId, token)))
            {
                Context.Phase = WorldEventPhase.SuspendedForMovement;
                return;
            }
        }
        Context.MovementTokens.Clear();
        if (!_externalMovementClock)
            Context.MovementToken = null;
        _pc++;
    }

    private void ApplyMovementProgram(IMovementScheduler scheduler, EventOperation op, WorldState? world, NativeEventServices services)
    {
        var program = services.MovementProgram(op.Argument2);
        var target = ResolveMovementTarget(op.Target, world, services.Objects);
        var request = scheduler.ApplyScriptedProgram(ExecutionId, target, program);
        TrackMovement(target, request.Token);
    }

    private void ApplyAuthoredMovement(NativeMovementScheduler authoredScheduler, EventOperation op, NativeEventServices services)
    {
        var authoredMovement = authoredScheduler.ApplyAuthoredProgram(ExecutionId, op.Target,
            services.MovementProgram(op.Argument2));
        TrackMovement(op.Target, authoredMovement.Token);
    }

    private void AuthoredActorPosition(NativeMovementScheduler placement, EventOperation op)
    {
        placement.PlaceActor(ExecutionId, op.Target, op.Value, op.Value2,
            op.Argument.Length == 0 ? null : ParseFacing(op.Argument), op.Argument2);
        _pc++;
    }

    private void SetPlayerSceneVisibility(EventOperation op, WorldState world)
    {
        _cinematicPresentation = true;
        world.SetPlayerHidden(op.Value == 0);
        _pc++;
    }

    private void SetActorVisibility(NativeMovementScheduler sceneMovement, EventOperation op)
    {
        sceneMovement.SetAuthoredVisibility(ExecutionId, op.Target, op.Value != 0);
        _pc++;
    }

    private void SetObjectVisibility(NativeObjectRegistry sceneObjects, EventOperation op, WorldState world)
    {
        sceneObjects.SetSceneVisibility(world, ExecutionId, op.Target, op.Value != 0);
        _pc++;
    }

    private void ApplyMovement(IMovementScheduler scheduler, EventOperation op)
    {
        var movementDirection = ParseFacing(op.Argument);
        var scriptedTarget = ResolveObjectTarget(op.Target);
        var movement = scheduler.ApplyScripted(ExecutionId, scriptedTarget, movementDirection, op.Value <= 0 ? 1 : op.Value);
        TrackMovement(scriptedTarget, movement.Token);
    }

    private void AnimateInPlace(IMovementScheduler scheduler, EventOperation op)
    {
        var inPlaceDirection = ParseFacing(op.Argument);
        var inPlaceTarget = ResolveObjectTarget(op.Target);
        var inPlace = scheduler.ApplyInPlace(ExecutionId, inPlaceTarget, inPlaceDirection, op.Value <= 0 ? 4 : op.Value);
        TrackMovement(inPlaceTarget, inPlace.Token);
    }

    private void MovementDelay(IMovementScheduler scheduler, EventOperation op)
    {
        var delayTarget = ResolveObjectTarget(op.Target);
        var movementDelay = scheduler.ApplyDelay(ExecutionId, delayTarget, op.Value);
        TrackMovement(delayTarget, movementDelay.Token);
    }

    private void TrackMovement(string actor, string token)
    {
        Context.LastMovementObjectId = actor;
        Context.MovementToken = token;
        Context.MovementTokens[actor] = token;
        _pc++;
    }

    private string ResolveMovementTarget(string token, WorldState? world, NativeObjectRegistry? objects)
    {
        int separator = token.IndexOf(':');
        if (separator < 0)
            return ResolveObjectTarget(token);
        string expected = token[..separator];
        string localId = ResolveObjectTarget(token[(separator + 1)..]);
        bool retained = objects?.RetainedConnectedActors.Contains(expected + ":" + localId) == true &&
            objects.FindScoped(expected, localId) is not null;
        if (world?.CurrentMap != expected && !retained)
            throw new NotSupportedException($"Source movement requires loaded map {expected}.");
        if (objects is not null && localId != "PLAYER" && objects.FindScoped(expected, localId) is null)
            throw new NotSupportedException($"Source movement identity {expected}:{localId} is unavailable.");
        return localId;
    }
}
