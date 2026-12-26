namespace Emerald.World;

/// <summary>Small source-ordered event executor. Unsupported commands fail explicitly.</summary>
public sealed partial class EventScriptExecutor
{
    private readonly IReadOnlyList<EventOperation> _operations;
    private int _pc;
    private int? _soundWaitPc;
    private string? _waitingEmote;
    public EventContext Context { get; } = new();
    public string ExecutionId
    {
        get;
    }
    private readonly bool _externalMovementClock;
    private readonly Stack<int> _callStack = new();
    private const int MaxCallDepth = 32;
    private (string Map, bool Hidden)? _visibilityBefore;
    private bool _authoredTransferPending;
    private bool _cinematicPresentation;

    public EventScriptExecutor(IReadOnlyList<EventOperation> operations, string? executionId = null, bool externalMovementClock = false, int entryPoint = 0)
    {
        if (entryPoint < 0 || entryPoint > 0 && entryPoint >= operations.Count)
            throw new ArgumentOutOfRangeException(nameof(entryPoint));
        _pc = entryPoint;
        _externalMovementClock = externalMovementClock;
        _operations = operations;
        ExecutionId = string.IsNullOrWhiteSpace(executionId) ? $"event-{Guid.NewGuid():N}" : executionId;
    }

    public int ProgramCounter => _pc;

    public void RunUntilSuspendedOrComplete(Func<string?> starterProvider, WorldState? world = null,
        Func<string, bool>? waitState = null, NativeEventServices? services = null,
        Func<string, int?>? choiceProvider = null, Func<bool>? confirmationProvider = null)
    {
        if (Context.Phase is WorldEventPhase.Completed or WorldEventPhase.Failed or WorldEventPhase.Cancelled)
            throw new InvalidOperationException("Event is no longer executable.");

        if (!ResumePresentation(services, confirmationProvider))
            return;
        Context.Phase = WorldEventPhase.Running;
        int instructionBudget = 4096;
        while (_pc < _operations.Count)
        {
            if (--instructionBudget == 0)
                throw new InvalidOperationException("Event instruction budget exceeded.");
            var op = _operations[_pc];
            Context.Trace.Add(new EventTrace(_pc, op.Code, op.Argument, Context.Phase));
            Execute(op, world, services, waitState, choiceProvider, confirmationProvider);
            if (Context.Phase != WorldEventPhase.Running)
                return;
        }
        services?.Camera?.Restore(ExecutionId);
        Context.Phase = WorldEventPhase.Completed;
    }

    // Presentation waits advance the PC before yielding. Service requests instead
    // retain their instruction until the owner reports a result.
    private bool ResumePresentation(NativeEventServices? services, Func<bool>? confirmationProvider)
    {
        if (Context.Phase == WorldEventPhase.SuspendedForChoice && confirmationProvider is not null && services?.Dialogue.IsOpen == true)
        {
            if (!confirmationProvider())
                return false;
            if (_pc >= _operations.Count || !RetainsAcknowledgedMessage(_operations[_pc]))
                services.Dialogue.Close();
            Context.Phase = WorldEventPhase.Running;
        }
        if (_waitingEmote is { } actor)
        {
            if (services?.Emotes is null)
                throw new InvalidOperationException("Emote service unavailable.");
            if (services.Emotes.IsActive(ExecutionId, actor))
                return false;
            _waitingEmote = null;
        }
        if (Context.Phase == WorldEventPhase.SuspendedForCamera &&
            services?.Camera?.IsMoving(ExecutionId) == true)
            return false;
        if (Context.Phase == WorldEventPhase.SuspendedForDelay && Context.DelayRemaining > 0)
        {
            Context.DelayRemaining--;
            if (Context.DelayRemaining > 0)
                return false;
            Context.DelayKind = null;
        }
        return true;
    }

    private void Execute(EventOperation op, WorldState? world, NativeEventServices? services,
        Func<string, bool>? waitState, Func<string, int?>? choiceProvider, Func<bool>? confirmationProvider)
    {
        switch (op.Code)
        {
            case EventOpCode.AuthoredTradePokemon:
                TradePokemon(op, services, choiceProvider);
                break;
            case EventOpCode.AuthoredDayCare:
                OpenDayCare(services, choiceProvider);
                break;
            case EventOpCode.AuthoredWildBattle:
                UpdateWildBattle(op, services);
                break;
            case EventOpCode.StartTrainerBattle:
                UpdateTrainerBattle(op, services);
                break;
            case EventOpCode.SpecialVar when services?.Specials is { } specials:
                QuerySpecial(specials, op, world, services);
                break;
            case EventOpCode.Special when op.Argument == "CheckPlayerGender":
                ReadGender(world);
                break;
            case EventOpCode.Special when services?.Specials is { } specials:
                ExecuteSpecial(specials, op, world, services);
                break;
            case EventOpCode.FadeScreen when services?.Specials is { } specials:
                FadeScreen(specials, op);
                break;
            case EventOpCode.AuthoredPayMoney:
                AuthoredPayMoney(op, services);
                break;
            case EventOpCode.AuthoredExchangeItem:
                AuthoredExchangeItem(op, services);
                break;
            case EventOpCode.AuthoredRemoveItem:
                AuthoredRemoveItem(op, services);
                break;
            case EventOpCode.AuthoredGivePokemon:
                AuthoredGivePokemon(op, services);
                break;
            case EventOpCode.AuthoredNicknamePokemon:
                AuthoredNicknamePokemon(op, services);
                break;
            case EventOpCode.AuthoredGiveItem:
                AuthoredGiveItem(op, services);
                break;
            case EventOpCode.GrantPokedex:
                GrantPokedex(services);
                break;
            case EventOpCode.AuthoredHealParty:
                AuthoredHealParty(services);
                break;
            case EventOpCode.PlayFanfare:
                PlayFanfare(op, services);
                break;
            case EventOpCode.WaitFanfare:
                WaitFanfare(services);
                break;
            case EventOpCode.PlaySe:
                PlaySe(op, services);
                break;
            case EventOpCode.PlayMonCry:
                PlayMonCry(op, services);
                break;
            case EventOpCode.WaitSe:
            case EventOpCode.WaitMonCry:
                WaitForSound(op, services);
                break;
            case EventOpCode.PlayBgm:
                PlayBgm(op, world, services);
                break;
            case EventOpCode.SaveBgm:
                SaveBgm(op, world);
                break;
            case EventOpCode.FadeDefaultBgm:
                FadeDefaultBgm(world, services);
                break;
            case EventOpCode.CameraMove:
            case EventOpCode.CameraFocus:
                MoveCamera(op, services);
                break;
            case EventOpCode.CameraRestore:
                CameraRestore(services);
                break;
            case EventOpCode.Delay:
                Delay(op);
                break;
            case EventOpCode.Emote:
                Emote(op, services);
                break;
            case EventOpCode.WaitMessagePrinted:
                WaitMessagePrinted(services);
                break;
            case EventOpCode.WaitMessageButton:
                WaitMessageButton(services, confirmationProvider);
                break;
            case EventOpCode.Message:
                Message(op, services, confirmationProvider);
                break;
            case EventOpCode.CloseMessage:
                CloseMessage(services);
                break;
            case EventOpCode.HidePlayer:
            case EventOpCode.ShowPlayer:
                SetPlayerVisibility(op, world);
                break;
            case EventOpCode.OpenDoor:
            case EventOpCode.CloseDoor:
                AnimateDoor(op, world, services);
                break;
            case EventOpCode.WaitDoorAnimation:
                WaitDoorAnimation(services);
                break;
            case EventOpCode.AuthoredTransfer:
                UpdateTransfer(op, services);
                break;
            case EventOpCode.WarpSilent:
            case EventOpCode.WarpToPosition:
                RequestWarp(op, services);
                break;
            case EventOpCode.InitializeBerryTree:
                InitializeBerryTree(op, world);
                break;
            case EventOpCode.SetRespawn:
                SetRespawn(op, world);
                break;
            case EventOpCode.SetDynamicWarp:
                SetDynamicWarp(op, world);
                break;
            case EventOpCode.SetGraphicsVariable:
                SetGraphicsVariable(op, world);
                break;
            case EventOpCode.SetVar:
                SetVar(op, world, services);
                break;
            case EventOpCode.CopyVar:
                CopyVar(op, world, services);
                break;
            case EventOpCode.AddVar:
                AddVar(op, world, services);
                break;
            case EventOpCode.SubVar:
                SubVar(op, world, services);
                break;
            case EventOpCode.SetFlag:
                SetFlag(op, world, services);
                break;
            case EventOpCode.SetMetatile:
                SetMetatile(op, world);
                break;
            case EventOpCode.ClearFlag:
                ClearFlag(op, world, services);
                break;
            case EventOpCode.WaitState:
                WaitState(op, services, waitState);
                break;
            case EventOpCode.SetObjectPosition:
                SetObjectPosition(op, world, services);
                break;
            case EventOpCode.SetObjectPermanentPosition:
                SetObjectPermanentPosition(op, world, services);
                break;
            case EventOpCode.SetObjectMovementType:
                SetObjectMovementType(op, world, services);
                break;
            case EventOpCode.RemoveObject:
                RemoveObject(op, world, services);
                break;
            case EventOpCode.SetObjectHidden:
                SetObjectHidden(op, world, services);
                break;
            case EventOpCode.AddObject:
                AddObject(op, world, services);
                break;
            case EventOpCode.Face:
                Face(op, world, services);
                break;
            case EventOpCode.FacePlayer:
                FacePlayer(op, world, services);
                break;
            case EventOpCode.AuthoredChoosePokemon when op.PokemonMenu is { } pokemonMenu:
                ChoosePokemon(pokemonMenu, services);
                break;
            case EventOpCode.Choice when op.Menu is { } menu:
                ChooseBranch(menu, op, services, choiceProvider);
                break;
            case EventOpCode.Choice:
                ChooseVariable(op, services, choiceProvider);
                break;
            case EventOpCode.BranchIf:
            case EventOpCode.BranchIfNot:
                BranchOnVariable(op, services);
                break;
            case EventOpCode.BranchIfFlagSet:
            case EventOpCode.BranchIfFlagUnset:
                BranchOnFlag(op, world, services);
                break;
            case EventOpCode.Compare:
                Compare(op, world, services);
                break;
            case EventOpCode.BranchIfComparison:
                BranchIfComparison(op);
                break;
            case EventOpCode.Call:
            case EventOpCode.CallIfComparison:
            case EventOpCode.CallIfFlagSet:
            case EventOpCode.CallIfFlagUnset:
                Call(op, world, services);
                break;
            case EventOpCode.Return:
                Return();
                break;
            case EventOpCode.Jump:
                Jump(op);
                break;
            case EventOpCode.BranchUnless:
                BranchUnless(op, world, services);
                break;
            case EventOpCode.WaitMovement:
                WaitMovement(op, world, services);
                break;
            case EventOpCode.WaitMovementAll:
                WaitMovementAll(services);
                break;
            case EventOpCode.ApplyMovement when services?.Movement is { } scheduler && !string.IsNullOrEmpty(op.Argument2):
                ApplyMovementProgram(scheduler, op, world, services);
                break;
            case EventOpCode.AuthoredMove when services?.Movement is NativeMovementScheduler authoredScheduler:
                ApplyAuthoredMovement(authoredScheduler, op, services);
                break;
            case EventOpCode.AuthoredActorPosition when services?.Movement is NativeMovementScheduler placement:
                AuthoredActorPosition(placement, op);
                break;
            case EventOpCode.AuthoredActorVisibility when world is not null && op.Target == "PLAYER":
                SetPlayerSceneVisibility(op, world);
                break;
            case EventOpCode.AuthoredActorVisibility when services?.Movement is NativeMovementScheduler sceneMovement:
                SetActorVisibility(sceneMovement, op);
                break;
            case EventOpCode.AuthoredActorVisibility when world is not null && services?.Objects is { } sceneObjects:
                SetObjectVisibility(sceneObjects, op, world);
                break;
            case EventOpCode.ApplyMovement when services?.Movement is { } scheduler:
                ApplyMovement(scheduler, op);
                break;
            case EventOpCode.AnimateInPlace when services?.Movement is { } scheduler:
                AnimateInPlace(scheduler, op);
                break;
            case EventOpCode.MovementDelay when services?.Movement is { } scheduler:
                MovementDelay(scheduler, op);
                break;
            case EventOpCode.SourceNoOp:
                if (op.Argument is not ("TextColorUnused" or "FollowingPokemonDisabled" or
                    "NormalContextRematchScanInactive002" or "SourceItemDescriptionsDisabled002"))
                    throw new NotSupportedException("Unreviewed source no-op.");
                _pc++;
                break;
            case EventOpCode.End:
                // Source may wait for the last actor while an earlier player step finishes later.
                // Keep Application ownership until that already-started action lands.
                if (_externalMovementClock && services?.Movement?.HasActive(ExecutionId) == true)
                {
                    if (services.Doors is null)
                        throw new InvalidOperationException("Event ended with required movement still active.");
                    Context.Phase = WorldEventPhase.SuspendedForMovement;
                    return;
                }
                if (_cinematicPresentation)
                {
                    if (world?.IsPlayerHidden == true)
                        throw new InvalidOperationException("Reveal the player before ending the cinematic.");
                    ResetCinematicPresentation(services);
                }
                services?.Camera?.Restore(ExecutionId);
                Context.Phase = WorldEventPhase.Completed;
                _pc++;
                return;
            case EventOpCode.LockAll:
                if (services?.Host is { InputLocked: false } locking)
                    locking.LockAll();
                _pc++;
                break;
            case EventOpCode.ReleaseAll:
                if (services?.Host is { InputLocked: true } releasing)
                    releasing.ReleaseAll();
                _pc++;
                break;
            default:
                Context.Phase = WorldEventPhase.Failed;
                throw new NotSupportedException($"Unsupported event opcode {op.Code}.");
        }
    }

    private int NativeTarget(string target) =>
        int.TryParse(target, out int offset) && offset >= 0 && offset < _operations.Count
            ? offset : throw new InvalidDataException($"Invalid native continuation '{target}'.");

    public void Fail(string reason, NativeEventServices? services = null)
    {
        if (Context.Phase is not (WorldEventPhase.Completed or WorldEventPhase.Failed or WorldEventPhase.Cancelled))
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(reason);
            Context.CancellationReason = reason;
        }
        // Keep the faulting instruction available to Application diagnostics.
        ReleaseExecution(services);
        Context.Phase = WorldEventPhase.Failed;
    }

    public void Cancel(string reason, NativeEventServices? services = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A cancellation reason is required.", nameof(reason));
        if (Context.Phase is WorldEventPhase.Completed or WorldEventPhase.Failed or WorldEventPhase.Cancelled)
            throw new InvalidOperationException("Event is no longer cancellable.");
        ReleaseExecution(services);
        Context.CancellationReason = reason;
        Context.Phase = WorldEventPhase.Cancelled;
        _pc = _operations.Count;
    }

    private void ReleaseExecution(NativeEventServices? services)
    {
        if (services?.Dialogue.IsOpen == true)
            services.Dialogue.Close();
        if (services?.Host.InputLocked == true)
            services.Host.ReleaseAll();
        services?.Movement?.CancelExecution(ExecutionId);
        Context.MovementTokens.Clear();
        Context.MovementToken = null;
        Context.LastMovementObjectId = null;
        Context.DelayRemaining = 0;
        Context.DelayKind = null;
        _callStack.Clear();
        services?.Camera?.Restore(ExecutionId);
        services?.Authored?.CancelNaming(ExecutionId);
        services?.Authored?.CancelTrade(ExecutionId);
        services?.WildBattles?.Cancel(ExecutionId);
        services?.PokemonSelection?.Close(ExecutionId);
        services?.DayCare?.Cancel(ExecutionId);
        services?.Sounds?.CancelCry(ExecutionId);
        services?.TrainerBattles?.Cancel(ExecutionId);
        services?.Fanfare?.Cancel(ExecutionId);
        services?.Doors?.ClearExecution(ExecutionId);
        services?.Warps?.Cancel(ExecutionId);
        services?.Specials?.Cancel(ExecutionId);
        if (_visibilityBefore is { } before && services?.State is { } state)
            state.RestorePlayerVisibility(before.Map, before.Hidden);
        _visibilityBefore = null;
        if (_cinematicPresentation)
            services?.State?.RevealCinematicPlayer();
    }

    private void ResetCinematicPresentation(NativeEventServices? services)
    {
        services?.State?.RevealCinematicPlayer();
        services?.Specials?.Cancel(ExecutionId);
    }
}
