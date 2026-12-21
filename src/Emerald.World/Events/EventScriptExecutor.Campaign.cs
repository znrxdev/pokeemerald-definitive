namespace Emerald.World;

public sealed partial class EventScriptExecutor
{
    private void UpdateWildBattle(EventOperation op, NativeEventServices? services)
    {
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
    }

    private void UpdateTrainerBattle(EventOperation op, NativeEventServices? services)
    {
        var trainerService = services?.TrainerBattles ?? throw new NotSupportedException("Verified trainer battle context/service unavailable; no battle committed.");
        TrainerBattleEntry.Validate(op, _operations.Count);
        var trainerProgress = trainerService.Update(new(ExecutionId, op.Argument, op.Target, op.Argument2, Context.SelectedObject)
        {
            NoIntroContinue = op.Value == TrainerBattleEntry.NoIntro,
            AuthoredNoIntro = op.Value == TrainerBattleEntry.AuthoredNoIntro,
            Instruction = _pc
        });
        // The native normal-trainer entry locks before its defeated check;
        // the post-battle AUTOCLOSE message releases that same owner.
        if (!services!.Host.InputLocked)
            services.Host.LockAll();
        if (trainerProgress == NativeTrainerBattleProgress.Pending)
        {
            services.Camera?.Restore(ExecutionId);
            Context.PendingTrainerBattleIntro = op.Target;
            Context.PendingTrainerBattleDefeat = op.Argument2;
            Context.Phase = WorldEventPhase.SuspendedForBattle;
            return;
        }
        Context.PendingTrainerBattleIntro = null;
        Context.PendingTrainerBattleDefeat = null;
        _pc = op.Value == TrainerBattleEntry.WithVictoryScript && trainerProgress == NativeTrainerBattleProgress.Won
            ? op.Value2 : _pc + 1;
    }

    private void QuerySpecial(ISourceSpecialService specials, EventOperation op, WorldState? world, NativeEventServices services)
    {
        int queryResult = specials.Query(ExecutionId, op.Argument);
        ApplyVariableArithmetic(op.Target, queryResult, world, services);
        if (specials.ResolveObjectResult(op.Argument, queryResult) is { } objectResult)
            Context.ObjectVars[op.Target] = objectResult;
        else
            Context.ObjectVars.Remove(op.Target);
        _pc++;
    }

    private void ReadGender(WorldState? world)
    {
        if (world is null)
            throw new InvalidOperationException("Source gender query requires world identity.");
        Context.Vars["VAR_RESULT"] = world.PlayerGender;
        world.SetVar("VAR_RESULT", world.PlayerGender);
        _pc++;
    }

    private void ExecuteSpecial(ISourceSpecialService specials, EventOperation op, WorldState? world, NativeEventServices services)
    {
        if (op.Argument is "ChooseStarter" or "StartWallyTutorialBattle")
            services.Camera?.Restore(ExecutionId);
        if (!specials.Execute(ExecutionId, op.Argument, op.Argument2))
        {
            Context.Phase = WorldEventPhase.SuspendedForSpecial;
            return;
        }

        if (specials.TakeCompletedResult(ExecutionId, op.Argument) is { } specialResult)
            ApplyVariableArithmetic(string.IsNullOrEmpty(op.Argument2) ? "VAR_RESULT" : op.Argument2,
                specialResult, world, services);
        _pc++;
    }

    private void FadeScreen(ISourceSpecialService specials, EventOperation op)
    {
        _cinematicPresentation |= op.Value2 == 1;
        if (!specials.Execute(ExecutionId, "Fade:" + op.Argument))
        {
            Context.Phase = WorldEventPhase.SuspendedForSpecial;
            return;
        }
        _pc++;
    }

    private void AuthoredPayMoney(EventOperation op, NativeEventServices? services)
    {
        var authored = services?.Authored ?? throw new NotSupportedException("Authored wallet unavailable.");
        int success = NativeTarget(op.Target);
        _pc = authored.TryPayMoney(checked((uint)op.Value)) ? success : _pc + 1;
    }

    private void AuthoredExchangeItem(EventOperation op, NativeEventServices? services)
    {
        var bag = services?.Authored ?? throw new NotSupportedException("Authored bag unavailable.");
        var exchange = op.ItemExchange ?? throw new InvalidDataException("Missing authored item exchange.");
        int success = NativeTarget(op.Target);
        _pc = bag.TryExchangeItem(exchange) ? success : _pc + 1;
    }

    private void AuthoredRemoveItem(EventOperation op, NativeEventServices? services)
    {
        if (services?.Authored is not { } bag)
            throw new NotSupportedException("Authored bag unavailable.");
        int success = NativeTarget(op.Target);
        _pc = bag.TryRemoveItem(checked((ushort)op.Value), checked((ushort)op.Value2)) ? success : _pc + 1;
    }

    private void AuthoredGivePokemon(EventOperation op, NativeEventServices? services)
    {
        if (services?.Authored is not { } party)
            throw new NotSupportedException("Authored party unavailable.");
        int granted = NativeTarget(op.Target);
        _pc = party.TryGivePokemon(checked((ushort)op.Value), checked((byte)op.Value2), op.Argument)
            ? granted : _pc + 1;
    }

    private void AuthoredNicknamePokemon(EventOperation op, NativeEventServices? services)
    {
        if (services?.Authored is not { } naming)
            throw new NotSupportedException("Authored party unavailable.");
        var nickname = naming.NamePokemon(ExecutionId, op.Argument);
        if (nickname == EventPokemonNamingStatus.Waiting)
        {
            if (services.Dialogue.IsOpen)
                services.Dialogue.Close();
            Context.Phase = WorldEventPhase.SuspendedForSpecial;
            return;
        }
        _pc = nickname == EventPokemonNamingStatus.Complete ? NativeTarget(op.Target) : _pc + 1;
    }

    private void AuthoredGiveItem(EventOperation op, NativeEventServices? services)
    {
        if (services?.Authored is not { } inventory)
            throw new NotSupportedException("Authored party service unavailable.");
        if (inventory.TryGiveItem(checked((ushort)op.Value), checked((ushort)op.Value2),
            string.IsNullOrEmpty(op.Argument) ? null : op.Argument, op.Argument2 == "source"))
            _pc++;
        else if (int.TryParse(op.Target, out var full) && full >= 0 && full < _operations.Count)
            _pc = full;
        else
            throw new InvalidDataException("Invalid authored item-full continuation.");
    }

    private void GrantPokedex(NativeEventServices? services)
    {
        (services?.Authored ?? throw new NotSupportedException("Campaign service unavailable.")).UnlockPokedex();
        _pc++;
    }

    private void AuthoredHealParty(NativeEventServices? services)
    {
        (services?.Authored ?? throw new NotSupportedException("Authored party service unavailable.")).HealParty();
        _pc++;
    }
}
