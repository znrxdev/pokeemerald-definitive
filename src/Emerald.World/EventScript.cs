
namespace Emerald.World;

public enum EventOpCode : byte { LockAll, PlayBgm, PlaySe, PlayFanfare, WaitFanfare, Special, SpecialVar, FadeScreen, Message, CloseMessage, SetObjectPosition, SetObjectPermanentPosition, SetObjectMovementType, AddObject, RemoveObject, SetObjectHidden, RemoveItem, CheckItem, SetMetatile, Face, FacePlayer, ApplyMovement, AnimateInPlace, MovementDelay, Delay, WaitMovement, WaitMovementAll, SetVar, CopyVar, AddVar, SubVar, SetFlag, ClearFlag, GiveItem, GrantMoney, GrantPokedex, ChooseStarter, Choice, BranchIf, BranchIfNot, BranchIfFlagSet, BranchIfFlagUnset, Jump, Compare, BranchIfComparison, Call, CallIfComparison, CallIfFlagSet, CallIfFlagUnset, Return, StartBattle, StartTrainerBattle, WaitState, Warp, WarpSilent, WarpToPosition, OpenDoor, CloseDoor, WaitDoorAnimation, HidePlayer, ShowPlayer, ReleaseAll, End, SetDynamicWarp, SetRespawn, InitializeBerryTree, SetGraphicsVariable, SaveBgm, FadeDefaultBgm, SourceNoOp, WaitMessagePrinted, WaitMessageButton, WaitSe, PlayMonCry, WaitMonCry, AuthoredGiveItem, AuthoredHealParty, AuthoredMove, AuthoredActorVisibility, Emote, BranchUnless, AuthoredRemoveItem, AuthoredActorPosition, AuthoredTransfer, CameraMove, CameraFocus, CameraRestore, AuthoredGivePokemon, AuthoredNicknamePokemon, AuthoredWildBattle, AuthoredChoosePokemon }
public enum SourceComparisonOperator : byte { LessThan, Equal, GreaterThan, LessThanOrEqual, GreaterThanOrEqual, NotEqual }
public sealed record EventChoiceOption(string Label, int Target);
public sealed record EventChoiceMenu(EventChoiceOption[] Options, int? CancelIndex);

public readonly record struct EventOperation(EventOpCode Code, string Argument = "", int Value = 0, string Target = "PLAYER", int Value2 = 0, string Argument2 = "")
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Emerald.Content.NativeCondition? Condition { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventChoiceMenu? Menu { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventWildBattlePlan? WildBattle { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventPokemonMenu? PokemonMenu { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventSpeciesBinding? SpeciesBinding { get; init; }
}
public readonly record struct EventTrace(int Pc, EventOpCode Code, string Argument, WorldEventPhase Phase);
public enum WorldEventPhase : byte { Ready, Running, SuspendedForStarter, SuspendedForBattle, SuspendedForChoice, SuspendedForMovement, SuspendedForDelay, SuspendedForFanfare, Completed, Failed, Cancelled, SuspendedForDoor, SuspendedForWarp, SuspendedForSpecial, SuspendedForText, SuspendedForSound, SuspendedForEmote, SuspendedForCamera, SuspendedForPokemonSelection, SuspendedForWildBattle }

public sealed class EventContext
{
    public Dictionary<string, int> Vars { get; } = new(StringComparer.Ordinal);
    /// <summary>Source event variables which carry object identifiers rather
    /// than numeric state (for example VAR_0x8004).</summary>
    public Dictionary<string, string> ObjectVars { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Flags { get; } = new(StringComparer.Ordinal);
    public List<EventTrace> Trace { get; } = [];
    public WorldEventPhase Phase { get; internal set; } = WorldEventPhase.Ready;
    public EventChoiceMenu? PendingChoiceMenu { get; internal set; }
    public string? PendingChoiceVariable {get;internal set;}
    public string? SelectedStarter { get; internal set; }
    public string? CancellationReason { get; internal set; }
    public int? ComparisonResult { get; internal set; }
    public string? MovementToken { get; internal set; }
    internal string? LastMovementObjectId { get; set; }
    internal Dictionary<string, string> MovementTokens { get; } = new(StringComparer.Ordinal);
    public IReadOnlyList<string> MovementActors002 => MovementTokens.Keys.ToArray();
    public int DelayRemaining { get; internal set; }
    public string? DelayKind { get; internal set; }
    public string? PendingTrainerBattleIntro { get; internal set; }
    public string? PendingTrainerBattleDefeat { get; internal set; }
    public string? PendingTrainerBattleFlag { get; internal set; }
    /// <summary>Source object selected by the world interaction router. This
    /// scope is per event execution and is cleared when the interaction ends;
    /// it is never a process-wide trainer registry.</summary>
    public SourceObjectEvent? SelectedObject { get; private set; }

    public void SelectObject(SourceObjectEvent selected)
    {
        SelectedObject = selected;
    }

    public void ClearSelectedObject()
    {
        SelectedObject = null;
    }
}

/// <summary>Small source-ordered event executor. Unsupported commands fail explicitly.</summary>
public sealed class EventScriptExecutor
{
    private readonly IReadOnlyList<EventOperation> _operations;
    private int _pc;
    private int? _soundWaitPc;
    private string? _waitingEmote;
    public EventContext Context { get; } = new();
    public string ExecutionId { get; }
    private readonly bool _externalMovementClock;
    private readonly Stack<int> _callStack = new();
    private const int MaxCallDepth = 32;
    private (string Map,bool Hidden)? _visibilityBefore;
    private bool _authoredTransferPending;
    private bool _cinematicPresentation;
    public EventScriptExecutor(IReadOnlyList<EventOperation> operations, string? executionId = null, bool externalMovementClock = false, int entryPoint = 0)
    {
        if (entryPoint < 0 || entryPoint > 0 && entryPoint >= operations.Count)
            throw new ArgumentOutOfRangeException(nameof(entryPoint));
        _pc = entryPoint;
        _externalMovementClock=externalMovementClock;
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
        if (Context.Phase == WorldEventPhase.SuspendedForChoice && confirmationProvider is not null && services?.Dialogue.IsOpen == true)
        {
            if (!confirmationProvider()) return;
            if (_pc >= _operations.Count || !RetainsAcknowledgedMessage(_operations[_pc]))
                services.Dialogue.Close();
            Context.Phase = WorldEventPhase.Running;
        }
        if (_waitingEmote is { } actor)
        {
            if (services?.Emotes is null) throw new InvalidOperationException("Emote service unavailable.");
            if (services.Emotes.IsActive(ExecutionId, actor)) return;
            _waitingEmote = null;
        }
        if (Context.Phase == WorldEventPhase.SuspendedForCamera &&
            services?.Camera?.IsMoving(ExecutionId) == true)
            return;
        if (Context.Phase == WorldEventPhase.SuspendedForDelay && Context.DelayRemaining > 0)
        {
            Context.DelayRemaining--;
            if (Context.DelayRemaining > 0) return;
            Context.DelayKind = null; Context.Phase = WorldEventPhase.Running;
        }
        Context.Phase = WorldEventPhase.Running;
        int instructionBudget = 4096;
        while (_pc < _operations.Count)
        {
            // Un programa inválido no puede bloquear el hilo del producto indefinidamente.
            if (--instructionBudget == 0) throw new InvalidOperationException("Event instruction budget exceeded.");
            var op = _operations[_pc]; Context.Trace.Add(new EventTrace(_pc, op.Code, op.Argument, Context.Phase));
            switch (op.Code)
            {
                case EventOpCode.SourceNoOp:
                    if(op.Argument is not("TextColorUnused" or "FollowingPokemonDisabled" or "NormalContextRematchScanInactive002" or "SourceItemDescriptionsDisabled002"))throw new NotSupportedException("Unreviewed source no-op.");_pc++;break;
                case EventOpCode.AuthoredWildBattle:
                    var wildPlan = op.WildBattle ?? throw new InvalidDataException("Missing authored wild encounter.");
                    var wildBattles = services?.WildBattles ?? throw new NotSupportedException("Wild encounter service unavailable.");
                    var wildOutcome = wildBattles.Update(ExecutionId, wildPlan.Request);
                    if (wildOutcome == EventWildBattleOutcome.Pending)
                    {
                        services!.Camera?.Restore(ExecutionId);
                        if (!services.Host.InputLocked)
                            services.Host.LockAll();
                        Context.Phase = WorldEventPhase.SuspendedForWildBattle;
                        return;
                    }
                    if (wildOutcome == EventWildBattleOutcome.Interrupted)
                        throw new InvalidOperationException("The wild encounter could not complete.");
                    int wildContinuation = wildPlan.ContinueAt(wildOutcome);
                    if (wildContinuation <= _pc || wildContinuation >= _operations.Count)
                        throw new InvalidDataException("Invalid authored wild encounter continuation.");
                    _pc = wildContinuation;
                    break;
                case EventOpCode.StartTrainerBattle:
                    var trainerService=services?.TrainerBattles??throw new NotSupportedException("Verified trainer battle context/service unavailable; no battle committed.");
                    TrainerBattleEntry.Validate(op, _operations.Count);
                    var trainerProgress = trainerService.Update(new(ExecutionId, op.Argument, op.Target, op.Argument2, Context.SelectedObject)
                    {
                        NoIntroContinue131 = op.Value == TrainerBattleEntry.NoIntro,
                        AuthoredNoIntro = op.Value == TrainerBattleEntry.AuthoredNoIntro,
                        Instruction = _pc
                    });
                    // The native normal-trainer entry locks before its defeated check;
                    // the post-battle AUTOCLOSE message releases that same owner.
                    if(!services!.Host.InputLocked)services.Host.LockAll();
                    if(trainerProgress == NativeTrainerBattleProgress.Pending)
                    {
                        services.Camera?.Restore(ExecutionId);
                        Context.PendingTrainerBattleIntro=op.Target;Context.PendingTrainerBattleDefeat=op.Argument2;
                        Context.Phase=WorldEventPhase.SuspendedForBattle;return;
                    }
                    Context.PendingTrainerBattleIntro = null;
                    Context.PendingTrainerBattleDefeat = null;
                    _pc = op.Value == TrainerBattleEntry.WithVictoryScript && trainerProgress == NativeTrainerBattleProgress.Won
                        ? op.Value2 : _pc + 1;
                    break;
                case EventOpCode.PlayFanfare:
                    (services?.Fanfare??throw new NotSupportedException("Source fanfare service missing.")).Play(ExecutionId,op.Argument);_pc++;break;
                case EventOpCode.WaitFanfare:
                    if(services?.Fanfare is null)throw new NotSupportedException("Source fanfare wait missing.");
                    if(!services.Fanfare.Complete(ExecutionId)){Context.Phase=WorldEventPhase.SuspendedForFanfare;return;}_pc++;break;
                case EventOpCode.PlaySe:
                    (services?.Sounds??throw new NotSupportedException("Sound request service unavailable.")).Play(ExecutionId,op.Argument);_pc++;break;
                case EventOpCode.PlayMonCry:
                    (services?.Sounds ?? throw new NotSupportedException("Source cry service unavailable."))
                        .PlayCry(ExecutionId, op.Argument, op.Argument2);
                    _pc++;
                    break;
                case EventOpCode.WaitSe:
                case EventOpCode.WaitMonCry:
                    var playback = (services?.Sounds ?? throw new NotSupportedException("Source sound wait unavailable.")).Playback();
                    // Native scripts return after setting the callback and again after it reports completion.
                    if (_soundWaitPc == _pc && !(op.Code == EventOpCode.WaitSe ? playback.EffectsBusy : playback.CryBusy))
                    {
                        _soundWaitPc = null;
                        _pc++;
                    }
                    else _soundWaitPc = _pc;
                    Context.Phase = WorldEventPhase.SuspendedForSound;
                    return;
                case EventOpCode.PlayBgm:
                    if(op.Value!=0)(world??throw new InvalidOperationException("Music requires world.")).SaveMusic(op.Argument);
                    (services?.Sounds??throw new NotSupportedException("Music request service unavailable.")).Music(ExecutionId,op.Argument,"BGM_START");_pc++;break;
                case EventOpCode.SaveBgm:
                    (world??throw new InvalidOperationException("Saved music requires world.")).SaveMusic(op.Argument);_pc++;break;
                case EventOpCode.FadeDefaultBgm:
                    (services?.Sounds??throw new NotSupportedException("Music request service unavailable.")).Music(ExecutionId,(world??throw new InvalidOperationException("Default music requires world.")).MapDefaultMusic002,"BGM_FADE_TO_DEFAULT");_pc++;break;
                case EventOpCode.HidePlayer:
                case EventOpCode.ShowPlayer:
                    if(world is null)throw new InvalidOperationException("Player visibility requires world.");
                    _visibilityBefore??=(world.CurrentMap,world.IsPlayerHidden);
                    world.SetPlayerHidden(op.Code==EventOpCode.HidePlayer);_pc++;break;
                case EventOpCode.OpenDoor:
                case EventOpCode.CloseDoor:
                    var coordinates=op.Argument.Split(',',StringSplitOptions.TrimEntries);
                    if(coordinates.Length!=2)throw new InvalidDataException("Invalid source door coordinate operands.");
                    int doorX = ReadSourceValue(coordinates[0], services, world);
                    int doorY = ReadSourceValue(coordinates[1], services, world);
                    (services?.Doors ?? throw new NotSupportedException("Door service unavailable."))
                        .Start(ExecutionId, doorX, doorY, op.Code == EventOpCode.OpenDoor, authored: op.Value2 == 1);
                    if(op.Code==EventOpCode.OpenDoor)services.Sounds?.Play(ExecutionId,"SE_DOOR");
                    _pc++;break;
                case EventOpCode.WaitDoorAnimation:
                    if(services?.Doors is null)throw new NotSupportedException("Door service unavailable.");
                    if(services.Doors.IsActive){Context.Phase=WorldEventPhase.SuspendedForDoor;return;}_pc++;break;
                case EventOpCode.AuthoredTransfer:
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
                    break;
                case EventOpCode.WarpSilent:
                case EventOpCode.WarpToPosition:
                    services?.Camera?.Restore(ExecutionId);
                    var warp=op.Argument.Split(':');
                    if(warp.Length!=3||!ushort.TryParse(warp[1],out var wx)||!ushort.TryParse(warp[2],out var wy))throw new InvalidDataException("Invalid source warp operands.");
                    (services?.Warps??throw new NotSupportedException("Script warp service unavailable.")).Request(ExecutionId,warp[0],wx,wy,op.Code==EventOpCode.WarpSilent);_pc++;break;
                case EventOpCode.SpecialVar when services?.Specials is not null:
                    int queryResult = services.Specials.Query(ExecutionId, op.Argument);
                    ApplyVariableArithmetic(op.Target, queryResult, world, services);
                    if (services.Specials.ResolveObjectResult(op.Argument, queryResult) is { } objectResult)
                        Context.ObjectVars[op.Target] = objectResult;
                    else Context.ObjectVars.Remove(op.Target);
                    _pc++;
                    break;
                case EventOpCode.Special when op.Argument=="CheckPlayerGender":
                    if(world is null)throw new InvalidOperationException("Source gender query requires world identity.");
                    Context.Vars["VAR_RESULT"]=world.PlayerGender;world.SetVar("VAR_RESULT",world.PlayerGender);_pc++;break;
                case EventOpCode.Special when services?.Specials is not null:
                    if (op.Argument is "ChooseStarter" or "StartWallyTutorialBattle")
                        services.Camera?.Restore(ExecutionId);
                    if(!services.Specials.Execute(ExecutionId,op.Argument,op.Argument2)){Context.Phase=WorldEventPhase.SuspendedForSpecial;return;}
                    if(services.Specials.TakeCompletedResult(ExecutionId,op.Argument) is {} specialResult)
                        ApplyVariableArithmetic(string.IsNullOrEmpty(op.Argument2) ? "VAR_RESULT" : op.Argument2,
                            specialResult,world,services);
                    _pc++;break;
                case EventOpCode.FadeScreen when services?.Specials is not null:
                    _cinematicPresentation |= op.Value2 == 1;
                    if(!services.Specials.Execute(ExecutionId,"Fade:"+op.Argument)){Context.Phase=WorldEventPhase.SuspendedForSpecial;return;}_pc++;break;
                case EventOpCode.InitializeBerryTree:
                    if(world is null)throw new InvalidOperationException("Berry initialization requires world state.");
                    world.InitializeBerryTree(op.Argument,op.Target,op.Value,op.Value2);_pc++;break;
                case EventOpCode.SetRespawn:
                    if(world is null)throw new InvalidOperationException("Respawn requires world.");
                    world.SetRespawn(op.Argument);_pc++;break;
                case EventOpCode.SetDynamicWarp:
                    if(world is null)throw new InvalidOperationException("Dynamic warp requires world.");
                    world.SetDynamicWarp(op.Argument,checked((ushort)op.Value),checked((ushort)op.Value2));_pc++;break;
                case EventOpCode.SetGraphicsVariable:
                    if(world is null)throw new InvalidOperationException("Graphics variable requires world.");
                    Context.Vars[op.Argument]=op.Value;world.SetSourceGraphics(op.Argument,op.Value,op.Argument2);_pc++;break;
                case EventOpCode.SetVar:
                    Context.Vars[op.Argument] = op.Value;
                    if (!string.IsNullOrWhiteSpace(op.Target) && !string.Equals(op.Target, "PLAYER", StringComparison.Ordinal))
                        Context.ObjectVars[op.Argument] = op.Target;
                    else Context.ObjectVars.Remove(op.Argument);
                    if (services?.State is { } stateForVar) stateForVar.SetVariable(op.Argument, op.Value);
                    else world?.SetVar(op.Argument, op.Value);
                    _pc++;
                    break;
                case EventOpCode.CopyVar:
                    var copiedValue = services?.State?.ReadVariable(op.Target) ?? Context.Vars.GetValueOrDefault(op.Target);
                    Context.Vars[op.Argument] = copiedValue;
                    if (services?.State is { } copyState) copyState.SetVariable(op.Argument, copiedValue);
                    else world?.SetVar(op.Argument, copiedValue);
                    _pc++;
                    break;
                case EventOpCode.AddVar:
                    if(op.Argument.StartsWith("GAME_STAT_GAME_STAT_",StringComparison.Ordinal))
                    {
                        int count=Context.Vars.GetValueOrDefault(op.Argument);if(op.Value!=1||count==int.MaxValue)throw new NotSupportedException("Unrepresented source statistic increment.");
                        ApplyVariableArithmetic(op.Argument,count+1,world,services);
                    }
                    else ApplyVariableArithmetic(op.Argument, (Context.Vars.GetValueOrDefault(op.Argument) + op.Value) & 0xFFFF, world, services);
                    _pc++;
                    break;
                case EventOpCode.SubVar:
                    var subtrahend = Context.Vars.GetValueOrDefault(op.Target);
                    ApplyVariableArithmetic(op.Argument, (Context.Vars.GetValueOrDefault(op.Argument) - subtrahend) & 0xFFFF, world, services);
                    _pc++;
                    break;
                case EventOpCode.SetFlag:
                    if (world is not null && op.Argument.StartsWith("FLAG_FORGE_", StringComparison.Ordinal))
                        services?.Objects?.ValidateAuthoredVisibilityChange(world, op.Argument, true);
                    Context.Flags.Add(op.Argument);
                    if (services?.State is { } stateForFlag) stateForFlag.SetFlag(op.Argument);
                    else world?.SetFlag(op.Argument);
                    if (world is not null && (services?.Doors is not null || op.Argument.StartsWith("FLAG_FORGE_", StringComparison.Ordinal)))
                        services?.Objects?.RefreshVisibility(world);
                    _pc++;
                    break;
                case EventOpCode.SetMetatile:
                    if(world is null||!TryParseMetatile(op.Argument,out var mx,out var my,out _,out var collision))throw new InvalidDataException("Invalid source metatile operands.");
                    world.ApplySourceMetatile(mx,my,op.Value,collision);_pc++;break;
                case EventOpCode.ClearFlag:
                    if (world is not null && op.Argument.StartsWith("FLAG_FORGE_", StringComparison.Ordinal))
                        services?.Objects?.ValidateAuthoredVisibilityChange(world, op.Argument, false);
                    Context.Flags.Remove(op.Argument);
                    if (services?.State is { } stateForClear) stateForClear.ClearFlag(op.Argument);
                    else world?.ClearFlag(op.Argument);
                    if (world is not null) services?.Objects?.RefreshVisibility(world);
                    _pc++;
                    break;
                case EventOpCode.SetObjectPosition:
                    if(world is null||services?.Objects is null||op.Value is <0 or >ushort.MaxValue||op.Value2 is <0 or >ushort.MaxValue||services.Movement is NativeMovementScheduler positionScheduler&&positionScheduler.HasActive(ExecutionId)||!services.Objects.SetObjectPosition(world,ResolveObjectTarget(op.Target),(ushort)op.Value,(ushort)op.Value2))throw new InvalidOperationException("Unable to set current source object position.");
                    _pc++;break;
                case EventOpCode.SetObjectPermanentPosition:
                    if (world is null || services?.Objects is null || string.IsNullOrWhiteSpace(op.Target) || op.Value < 0 || op.Value > ushort.MaxValue || op.Value2 < 0 || op.Value2 > ushort.MaxValue ||
                        !services.Objects.SetObjectPermanentPosition(world, op.Target, (ushort)op.Value, (ushort)op.Value2))
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException($"Unable to set permanent position for source object '{op.Target}'.");
                    }
                    _pc++;
                    break;
                case EventOpCode.SetObjectMovementType:
                    if (world is null || services?.Objects is null || string.IsNullOrWhiteSpace(op.Target) ||
                        string.IsNullOrWhiteSpace(op.Argument) ||
                        !services.Objects.SetObjectMovementType(world, op.Target, op.Argument))
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException($"Unable to set movement type '{op.Argument}' for source object '{op.Target}'.");
                    }
                    _pc++;
                    break;
                case EventOpCode.RemoveObject:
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
                    break;
                case EventOpCode.SetObjectHidden:
                    if (services?.Objects is { } objects && world is not null)
                    {
                        string visibleObject = ResolveObjectTarget(op.Target);
                        if (op.Argument.Length == 0) world.HideDynamicObject($"{world.CurrentMap}:{visibleObject}");
                        else if (op.Argument == world.CurrentMap) objects.Find(visibleObject)?.SetInvisible(op.Value != 0);
                    }
                    _pc++;
                    break;
                case EventOpCode.AddObject:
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
                    break;
                case EventOpCode.AuthoredChoosePokemon when op.PokemonMenu is { } pokemonMenu:
                {
                    var picker = services?.PokemonSelection ?? throw new NotSupportedException("Pokémon selection unavailable.");
                    if (picker.Continue(ExecutionId, pokemonMenu) is not { } chosenPokemon)
                    {
                        Context.Phase = WorldEventPhase.SuspendedForPokemonSelection;
                        return;
                    }
                    int? destination = chosenPokemon.Index is int index && (uint)index < pokemonMenu.Options.Length
                        ? pokemonMenu.Options[index].Target
                        : chosenPokemon.Index is null ? pokemonMenu.CancelTarget : null;
                    if (destination is null || (uint)destination.Value >= _operations.Count)
                        throw new InvalidDataException("Invalid Pokémon selection continuation.");
                    _pc = destination.Value;
                    break;
                }
                case EventOpCode.Choice when op.Menu is { } menu:
                    Context.PendingChoiceMenu = menu;
                    var selected = choiceProvider?.Invoke(op.Argument);
                    if (selected is null)
                    {
                        Context.Phase = WorldEventPhase.SuspendedForChoice;
                        return;
                    }
                    if (selected.Value < 0 || selected.Value >= menu.Options.Length ||
                        menu.Options[selected.Value].Target < 0 || menu.Options[selected.Value].Target >= _operations.Count)
                        throw new InvalidDataException("Invalid authored choice continuation.");
                    Context.PendingChoiceMenu = null;
                    services?.Dialogue.Close();
                    _pc = menu.Options[selected.Value].Target;
                    break;
                case EventOpCode.Choice:
                    Context.PendingChoiceVariable=op.Argument;
                    var choice = choiceProvider?.Invoke(op.Argument);
                    if (choice is null) { Context.Phase = WorldEventPhase.SuspendedForChoice; return; }
                    Context.PendingChoiceVariable=null;
                    Context.Vars[op.Argument] = choice.Value;
                    if (services?.State is { } choiceState) choiceState.SetVariable(op.Argument, choice.Value);
                    _pc++;
                    break;
                case EventOpCode.BranchIf:
                    if ((services?.State?.ReadVariable(op.Argument) ?? Context.Vars.GetValueOrDefault(op.Argument)) == op.Value)
                    {
                        if (!int.TryParse(op.Target, out var branchPc) || branchPc < 0 || branchPc >= _operations.Count)
                            throw new InvalidOperationException($"Branch target '{op.Target}' is invalid.");
                        _pc = branchPc;
                    }
                    else _pc++;
                    break;
                case EventOpCode.BranchIfNot:
                    if ((services?.State?.ReadVariable(op.Argument) ?? Context.Vars.GetValueOrDefault(op.Argument)) != op.Value)
                    {
                        if (!int.TryParse(op.Target, out var notBranchPc) || notBranchPc < 0 || notBranchPc >= _operations.Count)
                            throw new InvalidOperationException($"Branch target '{op.Target}' is invalid.");
                        _pc = notBranchPc;
                    }
                    else _pc++;
                    break;
                case EventOpCode.BranchIfFlagSet:
                    var flagSet = services?.State?.ReadFlag(op.Argument) ?? world?.HasFlag(op.Argument) ?? false;
                    if (flagSet)
                    {
                        if (!int.TryParse(op.Target, out var flagBranchPc) || flagBranchPc < 0 || flagBranchPc >= _operations.Count)
                            throw new InvalidOperationException($"Flag branch target '{op.Target}' is invalid.");
                        _pc = flagBranchPc;
                    }
                    else _pc++;
                    break;
                case EventOpCode.BranchIfFlagUnset:
                    var flagUnset = !(services?.State?.ReadFlag(op.Argument) ?? world?.HasFlag(op.Argument) ?? false);
                    if (flagUnset)
                    {
                        if (!int.TryParse(op.Target, out var unsetPc) || unsetPc < 0 || unsetPc >= _operations.Count)
                            throw new InvalidOperationException($"Unset-flag branch target '{op.Target}' is invalid.");
                        _pc = unsetPc;
                    }
                    else _pc++;
                    break;
                case EventOpCode.Compare:
                    try
                    {
                        var left = ReadSourceValue(op.Argument, services, world);
                        var right = ReadSourceValue(op.Target, services, world);
                        Context.ComparisonResult = Math.Sign(left.CompareTo(right));
                        _pc++;
                        break;
                    }
                    catch (InvalidOperationException)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw;
                    }
                case EventOpCode.BranchIfComparison:
                    if (!Enum.IsDefined(typeof(SourceComparisonOperator), (byte)op.Value) || Context.ComparisonResult is null)
                        throw new InvalidOperationException("BranchIfComparison requires a prior valid Compare operation.");
                    var comparison = (SourceComparisonOperator)op.Value;
                    var result = Context.ComparisonResult.Value;
                    var take = comparison switch
                    {
                        SourceComparisonOperator.LessThan => result < 0,
                        SourceComparisonOperator.Equal => result == 0,
                        SourceComparisonOperator.GreaterThan => result > 0,
                        SourceComparisonOperator.LessThanOrEqual => result <= 0,
                        SourceComparisonOperator.GreaterThanOrEqual => result >= 0,
                        SourceComparisonOperator.NotEqual => result != 0,
                        _ => false
                    };
                    if (take)
                    {
                        if (!int.TryParse(op.Target, out var comparisonPc) || comparisonPc < 0 || comparisonPc >= _operations.Count)
                        {
                            Context.Phase = WorldEventPhase.Failed;
                            throw new InvalidOperationException($"Comparison branch target '{op.Target}' is invalid.");
                        }
                        _pc = comparisonPc;
                    }
                    else _pc++;
                    break;
                case EventOpCode.Call:
                    if (!int.TryParse(op.Argument, out var callPc) || callPc < 0 || callPc >= _operations.Count)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException($"Call target '{op.Argument}' is invalid.");
                    }
                    if (_callStack.Count >= MaxCallDepth)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException($"Call stack exceeded bounded depth {MaxCallDepth}.");
                    }
                    _callStack.Push(_pc + 1);
                    _pc = callPc;
                    break;
                case EventOpCode.CallIfComparison:
                    if (!Enum.IsDefined(typeof(SourceComparisonOperator), (byte)op.Value) || Context.ComparisonResult is null)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException("CallIfComparison requires a prior valid Compare operation.");
                    }
                    var comparisonResult = Context.ComparisonResult.Value;
                    var callCondition = (SourceComparisonOperator)op.Value switch
                    {
                        SourceComparisonOperator.LessThan => comparisonResult < 0,
                        SourceComparisonOperator.Equal => comparisonResult == 0,
                        SourceComparisonOperator.GreaterThan => comparisonResult > 0,
                        SourceComparisonOperator.LessThanOrEqual => comparisonResult <= 0,
                        SourceComparisonOperator.GreaterThanOrEqual => comparisonResult >= 0,
                        SourceComparisonOperator.NotEqual => comparisonResult != 0,
                        _ => false
                    };
                    if (!callCondition) { _pc++; break; }
                    if (!int.TryParse(op.Target, out var conditionalCallPc) || conditionalCallPc < 0 || conditionalCallPc >= _operations.Count)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException($"Conditional call target '{op.Target}' is invalid.");
                    }
                    if (_callStack.Count >= MaxCallDepth)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException($"Call stack exceeded bounded depth {MaxCallDepth}.");
                    }
                    _callStack.Push(_pc + 1);
                    _pc = conditionalCallPc;
                    break;
                case EventOpCode.CallIfFlagSet:
                case EventOpCode.CallIfFlagUnset:
                    var callFlag = services?.State?.ReadFlag(op.Argument) ?? world?.HasFlag(op.Argument) ?? false;
                    var shouldCall = op.Code == EventOpCode.CallIfFlagSet ? callFlag : !callFlag;
                    if (!shouldCall) { _pc++; break; }
                    if (!int.TryParse(op.Target, out var flagCallPc) || flagCallPc < 0 || flagCallPc >= _operations.Count)
                        throw new InvalidOperationException($"Conditional call target '{op.Target}' is invalid.");
                    if (_callStack.Count >= MaxCallDepth)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException($"Conditional call stack exceeded {MaxCallDepth} frames.");
                    }
                    _callStack.Push(_pc + 1);
                    _pc = flagCallPc;
                    break;
                case EventOpCode.Return:
                    if (_callStack.Count == 0)
                    {
                        Context.Phase = WorldEventPhase.Failed;
                        throw new InvalidOperationException("Return executed with an empty call stack.");
                    }
                    _pc = _callStack.Pop();
                    break;
                case EventOpCode.WaitState:
                    if(services?.Warps is {} warps)
                    {
                        if(!warps.Complete(ExecutionId)){Context.Phase=WorldEventPhase.SuspendedForWarp;return;}
                        _pc++;break;
                    }
                    if (waitState is not null && waitState(op.Argument)) { _pc++; break; }
                    Context.Phase = WorldEventPhase.SuspendedForChoice; return;
                case EventOpCode.WaitMovement:
                    var requestedTarget = ResolveMovementTarget(op.Target, world, services?.Objects);
                    var waitsForLastMoved = string.Equals(requestedTarget, "LAST_MOVED", StringComparison.Ordinal);
                    var movementTarget = waitsForLastMoved
                        ? _externalMovementClock?Context.LastMovementObjectId??"PLAYER":Context.MovementTokens.FirstOrDefault(pair => pair.Value == Context.MovementToken).Key ?? "PLAYER"
                        : (string.IsNullOrWhiteSpace(requestedTarget) ? "PLAYER" : requestedTarget);
                    var movementToken = waitsForLastMoved ? Context.MovementToken :
                        Context.MovementTokens.TryGetValue(movementTarget, out var targetToken) ? targetToken : (_externalMovementClock?null:Context.MovementToken);
                    if (services?.Movement is null || movementToken is null)
                    {
                        _pc++;
                        break;
                    }
                    if (_externalMovementClock && !services.Movement.IsComplete(ExecutionId,movementToken))
                    {Context.Phase=WorldEventPhase.SuspendedForMovement;return;}
                    if (!services.Movement.IsComplete(ExecutionId, movementToken))
                    {
                        try
                        {
                            if (waitsForLastMoved) services.Movement.TickAll(ExecutionId);
                            else services.Movement.Tick(ExecutionId, movementToken);
                        }
                        catch (InvalidOperationException)
                        {
                            if (services.Host.InputLocked) services.Host.ReleaseAll();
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
                    if(!_externalMovementClock)Context.MovementToken = Context.MovementTokens.Values.LastOrDefault();
                    _pc++;
                    break;
                case EventOpCode.WaitMovementAll:
                    if (services?.Movement is null || Context.MovementTokens.Count == 0)
                    {
                        _pc++;
                        break;
                    }
                    if(_externalMovementClock && !Context.MovementTokens.Values.All(token=>services.Movement.IsComplete(ExecutionId,token)))
                    {Context.Phase=WorldEventPhase.SuspendedForMovement;return;}
                    if (!Context.MovementTokens.Values.All(token => services.Movement.IsComplete(ExecutionId, token)))
                    {
                        try { services.Movement.TickAll(ExecutionId); }
                        catch (InvalidOperationException)
                        {
                            if (services.Host.InputLocked) services.Host.ReleaseAll();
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
                    if(!_externalMovementClock)Context.MovementToken = null;
                    _pc++;
                    break;
                case EventOpCode.ApplyMovement when services?.Movement is not null && !string.IsNullOrEmpty(op.Argument2):
                    var program = services.MovementProgram(op.Argument2);
                    var target = ResolveMovementTarget(op.Target, world, services.Objects);
                    var request = services.Movement.ApplyScriptedProgram(ExecutionId, target, program);
                    Context.MovementToken = request.Token;
                    Context.LastMovementObjectId = target;
                    Context.MovementTokens[target] = request.Token;
                    _pc++;
                    break;
                case EventOpCode.AuthoredMove when services?.Movement is NativeMovementScheduler authoredScheduler:
                    var authoredMovement = authoredScheduler.ApplyAuthoredProgram(ExecutionId, op.Target,
                        services.MovementProgram(op.Argument2));
                    Context.MovementTokens[op.Target] = authoredMovement.Token;
                    Context.MovementToken = authoredMovement.Token;
                    Context.LastMovementObjectId = op.Target;
                    _pc++;
                    break;
                case EventOpCode.AuthoredActorPosition when services?.Movement is NativeMovementScheduler placement:
                    placement.PlaceActor(ExecutionId, op.Target, op.Value, op.Value2,
                        op.Argument.Length == 0 ? null : ParseFacing(op.Argument), op.Argument2);
                    _pc++;
                    break;
                case EventOpCode.AuthoredActorVisibility when world is not null && op.Target == "PLAYER":
                    _cinematicPresentation = true;
                    world.SetPlayerHidden(op.Value == 0);
                    _pc++;
                    break;
                case EventOpCode.AuthoredActorVisibility when services?.Movement is NativeMovementScheduler sceneMovement:
                    sceneMovement.SetAuthoredVisibility(ExecutionId, op.Target, op.Value != 0);
                    _pc++;
                    break;
                case EventOpCode.AuthoredActorVisibility when world is not null && services?.Objects is { } sceneObjects:
                    sceneObjects.SetSceneVisibility(world, ExecutionId, op.Target, op.Value != 0);
                    _pc++;
                    break;
                case EventOpCode.ApplyMovement when services?.Movement is not null:
                    var movementDirection = ParseFacing(op.Argument);
                    var scriptedTarget = ResolveObjectTarget(op.Target);
                    var movement = services.Movement.ApplyScripted(ExecutionId, scriptedTarget, movementDirection, op.Value <= 0 ? 1 : op.Value);
                    Context.LastMovementObjectId=scriptedTarget;
                    Context.MovementToken = movement.Token;
                    Context.MovementTokens[scriptedTarget] = movement.Token;
                    _pc++;
                    break;
                case EventOpCode.AnimateInPlace when services?.Movement is not null:
                    var inPlaceDirection = ParseFacing(op.Argument);
                    var inPlaceTarget = ResolveObjectTarget(op.Target);
                    var inPlace = services.Movement.ApplyInPlace(ExecutionId, inPlaceTarget, inPlaceDirection, op.Value <= 0 ? 4 : op.Value);
                    Context.LastMovementObjectId=inPlaceTarget;
                    Context.MovementToken = inPlace.Token;
                    Context.MovementTokens[inPlaceTarget] = inPlace.Token;
                    _pc++;
                    break;
                case EventOpCode.MovementDelay when services?.Movement is not null:
                    var delayTarget = ResolveObjectTarget(op.Target);
                    var movementDelay = services.Movement.ApplyDelay(ExecutionId, delayTarget, op.Value);
                    Context.LastMovementObjectId=delayTarget;
                    Context.MovementToken = movementDelay.Token;
                    Context.MovementTokens[delayTarget] = movementDelay.Token;
                    _pc++;
                    break;
                case EventOpCode.CameraMove:
                case EventOpCode.CameraFocus:
                    var camera = services?.Camera ?? throw new NotSupportedException("Event camera unavailable.");
                    int cameraDuration = op.Value;
                    if (op.Code == EventOpCode.CameraMove)
                    {
                        if (!int.TryParse(op.Argument, System.Globalization.NumberStyles.None,
                                System.Globalization.CultureInfo.InvariantCulture, out cameraDuration))
                            throw new InvalidDataException("Invalid camera movement duration.");
                        camera.Move(ExecutionId, op.Value, op.Value2, cameraDuration, op.Argument2);
                    }
                    else
                        camera.Focus(ExecutionId, ResolveObjectTarget(op.Target), cameraDuration, follow: op.Value2 == 1);
                    _pc++;
                    if (cameraDuration == 0)
                        break;
                    Context.Phase = WorldEventPhase.SuspendedForCamera;
                    return;
                case EventOpCode.CameraRestore:
                    services?.Camera?.Restore(ExecutionId);
                    _pc++;
                    break;
                case EventOpCode.Delay:
                    if (op.Value < 0 || op.Value > 65535) throw new ArgumentOutOfRangeException(nameof(op.Value));
                    if (op.Value == 0) { _pc++; break; }
                    Context.DelayRemaining = op.Value;
                    Context.DelayKind = "event-script";
                    Context.Phase = WorldEventPhase.SuspendedForDelay;
                    _pc++;
                    return;
                case EventOpCode.Face:
                    if (world is null || services?.Movement is null) throw new InvalidOperationException("Face operation requires world and movement services.");
                    var faceTarget = ResolveObjectTarget(op.Target);
                    var faceDirection = string.Equals(op.Argument, "ORIGINAL", StringComparison.Ordinal)
                        ? services.Objects?.Find(faceTarget)?.OriginalFacing ?? world.Facing
                        : ParseFacing(op.Argument);
                    services.Movement.Face(ExecutionId, faceTarget, faceDirection);
                    _pc++;
                    break;
                case EventOpCode.Emote:
                    if (services?.Emotes is null) throw new InvalidOperationException("Emote service unavailable.");
                    string targetActor = ResolveObjectTarget(op.Target);
                    services.Emotes.Show(ExecutionId, targetActor, op.Argument);
                    _pc++;
                    if (op.Value == 0) break;
                    _waitingEmote = targetActor;
                    Context.Phase = WorldEventPhase.SuspendedForEmote;
                    return;
                case EventOpCode.FacePlayer:
                    if (world is null || services?.Movement is null || services.Objects is null)
                        throw new InvalidOperationException("FacePlayer requires world, movement and object services.");
                    var facePlayerTarget = ResolveObjectTarget(op.Target);
                    if (facePlayerTarget == "PLAYER")
                    {
                        var opposite = world.Facing switch { Facing.Up => Facing.Down, Facing.Down => Facing.Up,
                            Facing.Left => Facing.Right, _ => Facing.Left };
                        services.Movement.Face(ExecutionId, "PLAYER", opposite);
                        _pc++;
                        break;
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
                    break;
                case EventOpCode.Jump:
                    if (!int.TryParse(op.Argument, out var jumpPc) || jumpPc < 0 || jumpPc >= _operations.Count)
                        throw new InvalidOperationException($"Jump target '{op.Argument}' is invalid.");
                    _pc = jumpPc;
                    break;
                case EventOpCode.End:
                    // Source may wait for the last actor while an earlier player step finishes later.
                    // Keep Application ownership until that already-started action lands.
                    if(_externalMovementClock&&services?.Doors is not null&&services.Movement?.HasActive(ExecutionId)==true){Context.Phase=WorldEventPhase.SuspendedForMovement;return;}
                    if(_externalMovementClock && services?.Movement?.HasActive(ExecutionId)==true)throw new InvalidOperationException("Event ended with required movement still active.");
                    if (_cinematicPresentation)
                    {
                        if (world?.IsPlayerHidden == true)
                            throw new InvalidOperationException("Reveal the player before ending the cinematic.");
                        ResetCinematicPresentation(services);
                    }
                    services?.Camera?.Restore(ExecutionId);
                    Context.Phase = WorldEventPhase.Completed; _pc++; return;
                case EventOpCode.WaitMessagePrinted:
                    if (services?.Dialogue is { IsFullyPrinted: false })
                    {
                        Context.Phase = WorldEventPhase.SuspendedForText;
                        return;
                    }
                    _pc++;
                    break;
                case EventOpCode.WaitMessageButton:
                    _pc++;
                    if (confirmationProvider is not null && services?.Dialogue.IsOpen == true)
                    {
                        Context.Phase = WorldEventPhase.SuspendedForChoice;
                        return;
                    }
                    break;
                case EventOpCode.Message:
                    if (op.SpeciesBinding is { } binding)
                        (services?.Authored ?? throw new InvalidOperationException("Missing campaign party.")).BufferSpecies(binding);
                    // Native message/msgbox replaces the existing field printer.
                    // PC menus intentionally keep their prompt open across a special.
                    if (services?.Dialogue.IsOpen == true) services.Dialogue.Close();
                    services?.Dialogue.Show(op.Argument);
                    _pc++;
                    if (op.Value == 0 && confirmationProvider is not null)
                    {
                        Context.Phase = WorldEventPhase.SuspendedForChoice;
                        return;
                    }
                    break;
                case EventOpCode.CloseMessage:
                    services?.Dialogue.Close();
                    _pc++;
                    break;
                case EventOpCode.BranchUnless:
                    if (world is null || op.Condition is null)
                        throw new InvalidDataException("Missing world or native condition.");
                    _pc = NativeConditionEvaluator.Matches(op.Condition, world, services?.Authored)
                        ? _pc + 1 : NativeTarget(op.Target);
                    break;
                case EventOpCode.AuthoredRemoveItem:
                    if (services?.Authored is not { } bag) throw new NotSupportedException("Authored bag unavailable.");
                    int success = NativeTarget(op.Target);
                    _pc = bag.TryRemoveItem(checked((ushort)op.Value), checked((ushort)op.Value2)) ? success : _pc + 1;
                    break;
                case EventOpCode.AuthoredGivePokemon:
                    if (services?.Authored is not { } party) throw new NotSupportedException("Authored party unavailable.");
                    int granted = NativeTarget(op.Target);
                    _pc = party.TryGivePokemon(checked((ushort)op.Value), checked((byte)op.Value2), op.Argument)
                        ? granted : _pc + 1;
                    break;
                case EventOpCode.AuthoredNicknamePokemon:
                    if (services?.Authored is not { } naming) throw new NotSupportedException("Authored party unavailable.");
                    var nickname = naming.NamePokemon(ExecutionId, op.Argument);
                    if (nickname == EventPokemonNamingStatus.Waiting)
                    {
                        if (services.Dialogue.IsOpen) services.Dialogue.Close();
                        Context.Phase = WorldEventPhase.SuspendedForSpecial;
                        return;
                    }
                    _pc = nickname == EventPokemonNamingStatus.Complete ? NativeTarget(op.Target) : _pc + 1;
                    break;
                case EventOpCode.AuthoredGiveItem:
                    if (services?.Authored is not { } inventory) throw new NotSupportedException("Authored party service unavailable.");
                    if (inventory.TryGiveItem(checked((ushort)op.Value), checked((ushort)op.Value2),
                        string.IsNullOrEmpty(op.Argument) ? null : op.Argument)) _pc++;
                    else if (int.TryParse(op.Target, out var full) && full >= 0 && full < _operations.Count) _pc = full;
                    else throw new InvalidDataException("Invalid authored item-full continuation.");
                    break;
                case EventOpCode.GrantPokedex:
                    (services?.Authored ?? throw new NotSupportedException("Campaign service unavailable.")).UnlockPokedex();
                    _pc++;
                    break;
                case EventOpCode.AuthoredHealParty:
                    (services?.Authored ?? throw new NotSupportedException("Authored party service unavailable.")).HealParty();
                    _pc++;
                    break;
                case EventOpCode.LockAll:
                    if(services?.Host is {InputLocked:false} locking)locking.LockAll();
                    _pc++;
                    break;
                case EventOpCode.ReleaseAll:
                    if(services?.Host is {InputLocked:true} releasing)releasing.ReleaseAll();
                    _pc++;
                    break;
                default: Context.Phase = WorldEventPhase.Failed; throw new NotSupportedException($"Unsupported event opcode {op.Code}.");
            }
        }
        services?.Camera?.Restore(ExecutionId);
        Context.Phase = WorldEventPhase.Completed;
    }

    private int NativeTarget(string target) =>
        int.TryParse(target, out int offset) && offset >= 0 && offset < _operations.Count
            ? offset : throw new InvalidDataException($"Invalid native continuation '{target}'.");

    private static bool RetainsAcknowledgedMessage(EventOperation next) =>
        next.Code is EventOpCode.CloseMessage or EventOpCode.WaitSe or EventOpCode.WaitMonCry ||
        next is { Code: EventOpCode.Special, Argument: SourceCampaignServiceLowering001.YesNoInfo002 } or
            { Code: EventOpCode.Choice, Menu: not null };

    public void Fail(string reason,NativeEventServices? services=null)
    {
        int failedPc=_pc;
        if(Context.Phase is not(WorldEventPhase.Completed or WorldEventPhase.Failed or WorldEventPhase.Cancelled))Cancel(reason,services);
        services?.Movement?.CancelExecution(ExecutionId);
        CleanupScene(services);
        if(services?.Dialogue.IsOpen==true)services.Dialogue.Close();
        if(services?.Host.InputLocked==true)services.Host.ReleaseAll();
        Context.MovementTokens.Clear();Context.MovementToken=null;Context.LastMovementObjectId=null;Context.DelayRemaining=0;
        Context.Phase=WorldEventPhase.Failed;_pc=failedPc;
    }

    public void Cancel(string reason, NativeEventServices? services = null)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A cancellation reason is required.", nameof(reason));
        if (Context.Phase is WorldEventPhase.Completed or WorldEventPhase.Failed or WorldEventPhase.Cancelled)
            throw new InvalidOperationException("Event is no longer cancellable.");
        if (services?.Dialogue.IsOpen == true) services.Dialogue.Close();
        if (services?.Host.InputLocked == true) services.Host.ReleaseAll();
        if(services?.Movement is not null)
        {
            services.Movement.CancelExecution(ExecutionId);
            Context.MovementTokens.Clear();Context.MovementToken=null;Context.LastMovementObjectId=null;
        }
        Context.DelayRemaining = 0;
        CleanupScene(services);
        Context.DelayKind = null;
        Context.CancellationReason = reason;
        _callStack.Clear();
        Context.Phase = WorldEventPhase.Cancelled;
        _pc = _operations.Count;
    }

    private static Facing ParseFacing(string value) => value.Trim().ToUpperInvariant() switch
    {
        "UP" or "NORTH" => Facing.Up,
        "DOWN" or "SOUTH" => Facing.Down,
        "LEFT" or "WEST" => Facing.Left,
        "RIGHT" or "EAST" => Facing.Right,
        _ => throw new ArgumentException($"Unknown movement direction '{value}'.", nameof(value))
    };

    private void ResetCinematicPresentation(NativeEventServices? services)
    {
        services?.State?.RevealCinematicPlayer();
        services?.Specials?.Cancel(ExecutionId);
    }

    private void CleanupScene(NativeEventServices? services)
    {
        services?.Camera?.Restore(ExecutionId);
        services?.Authored?.CancelNaming(ExecutionId);
        services?.WildBattles?.Cancel(ExecutionId);
        services?.PokemonSelection?.Close(ExecutionId);
        services?.Sounds?.CancelCry(ExecutionId);
        services?.TrainerBattles?.Cancel(ExecutionId);services?.Fanfare?.Cancel(ExecutionId);
        services?.Doors?.ClearExecution(ExecutionId);services?.Warps?.Cancel(ExecutionId);services?.Specials?.Cancel(ExecutionId);
        if(_visibilityBefore is {} before&&services?.State is {} state)state.RestorePlayerVisibility(before.Map,before.Hidden);
        _visibilityBefore=null;
        if (_cinematicPresentation) ResetCinematicPresentation(services);
    }

    private static bool TryParseMetatile(string value, out ushort x, out ushort y, out string name, out bool collision)
    {
        x = y = 0; name = string.Empty; collision = false;
        var parts = value.Split(':', 4, StringSplitOptions.TrimEntries);
        if (parts.Length != 4 || !ushort.TryParse(parts[0], out x) || !ushort.TryParse(parts[1], out y) || string.IsNullOrWhiteSpace(parts[2])) return false;
        if (!bool.TryParse(parts[3], out collision)) return false;
        name = parts[2];
        return true;
    }

    private string ResolveObjectTarget(string token)
        => token=="SELECTED" ? Context.SelectedObject?.LocalId ?? throw new InvalidOperationException("No selected source object.")
            : Context.ObjectVars.TryGetValue(token, out var resolved) ? resolved : token;

    private string ResolveMovementTarget(string token, WorldState? world, NativeObjectRegistry? objects)
    {
        int separator = token.IndexOf(':');
        if (separator < 0) return ResolveObjectTarget(token);
        string expected = token[..separator];
        string localId=ResolveObjectTarget(token[(separator + 1)..]);
        bool retained=objects?.RetainedConnectedActors002.Contains(expected+":"+localId)==true &&
            objects.FindScoped002(expected,localId) is not null;
        if (world?.CurrentMap != expected && !retained)
            throw new NotSupportedException($"Source movement requires loaded map {expected}.");
        if(objects is not null && localId!="PLAYER" && objects.FindScoped002(expected,localId) is null)
            throw new NotSupportedException($"Source movement identity {expected}:{localId} is unavailable.");
        return localId;
    }

    private void ApplyVariableArithmetic(string variable, int value, WorldState? world, NativeEventServices? services)
    {
        Context.Vars[variable] = value;
        if (services?.State is { } state) state.SetVariable(variable, value);
        else world?.SetVar(variable, value);
    }

    private static int ReadSourceValue(string token, NativeEventServices? services, WorldState? world)
    {
        if (int.TryParse(token, out var literal)) return literal;
        var normalized = token.Trim().ToUpperInvariant();
        if (normalized is "TRUE" or "YES" or "FEMALE") return 1;
        if (normalized is "FALSE" or "NO" or "MALE") return 0;
        if(normalized.StartsWith("FLAG_",StringComparison.Ordinal))
            return services?.State is {} flagState?flagState.ReadFlag(token.Trim())?1:0:world is not null?world.HasFlag(token.Trim())?1:0:
                throw new InvalidOperationException("Comparison flag has no world owner.");
        if (!normalized.StartsWith("VAR_", StringComparison.Ordinal))
            throw new InvalidOperationException($"Unsupported source comparison value '{token}'.");
        if (services?.State is { } state) return state.ReadVariable(token.Trim());
        if (world is not null) return world.GetVar(token.Trim());
        throw new InvalidOperationException($"Comparison variable '{token}' has no world state.");
    }

}
