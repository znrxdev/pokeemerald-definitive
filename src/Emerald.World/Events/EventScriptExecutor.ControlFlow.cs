namespace Emerald.World;

public sealed partial class EventScriptExecutor
{
    private void TradePokemon(EventOperation op, NativeEventServices? services, Func<string, int?>? choiceProvider)
    {
        var party = services?.Authored ?? throw new NotSupportedException("Authored party unavailable.");
        var offer = op.TradeOffer ?? throw new InvalidDataException("Missing NPC trade offer.");
        int success = NativeTarget(op.Target);
        int cancel = NativeTarget(op.Argument2);
        var result = party.TradePokemon(ExecutionId, op.Argument, offer, choiceProvider?.Invoke("tradePokemon"));
        Context.PendingChoiceMenu = result.Menu;
        if (result.Status == EventTradeStatus.Waiting && result.Menu is not null)
        {
            Context.Phase = WorldEventPhase.SuspendedForChoice;
            return;
        }
        _pc = result.Status switch
        {
            EventTradeStatus.Complete => success,
            EventTradeStatus.Cancelled => cancel,
            EventTradeStatus.Unavailable => _pc + 1,
            _ => throw new InvalidDataException("Invalid NPC trade result.")
        };
    }

    private void OpenDayCare(NativeEventServices? services, Func<string, int?>? choiceProvider)
    {
        var dayCare = services?.DayCare ?? throw new InvalidOperationException("The Day Care needs a campaign party.");
        Context.PendingChoiceMenu = dayCare.Continue(ExecutionId, choiceProvider?.Invoke("dayCare"));
        if (Context.PendingChoiceMenu is not null)
        {
            Context.Phase = WorldEventPhase.SuspendedForChoice;
            return;
        }
        _pc++;
    }

    private void ChoosePokemon(EventPokemonMenu pokemonMenu, NativeEventServices? services)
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
    }

    private void ChooseBranch(EventChoiceMenu menu, EventOperation op, NativeEventServices? services, Func<string, int?>? choiceProvider)
    {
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
    }

    private void ChooseVariable(EventOperation op, NativeEventServices? services, Func<string, int?>? choiceProvider)
    {
        Context.PendingChoiceVariable = op.Argument;
        var choice = choiceProvider?.Invoke(op.Argument);
        if (choice is null)
        {
            Context.Phase = WorldEventPhase.SuspendedForChoice;
            return;
        }
        Context.PendingChoiceVariable = null;
        Context.Vars[op.Argument] = choice.Value;
        if (services?.State is { } choiceState)
            choiceState.SetVariable(op.Argument, choice.Value);
        _pc++;
    }

    private void BranchOnVariable(EventOperation op, NativeEventServices? services)
    {
        var actual = services?.State?.ReadVariable(op.Argument) ?? Context.Vars.GetValueOrDefault(op.Argument);
        Branch(op.Target, (actual == op.Value) == (op.Code == EventOpCode.BranchIf), "Branch");
    }

    private void BranchOnFlag(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        bool set = services?.State?.ReadFlag(op.Argument) ?? world?.HasFlag(op.Argument) ?? false;
        bool expected = op.Code == EventOpCode.BranchIfFlagSet;
        Branch(op.Target, set == expected, expected ? "Flag branch" : "Unset-flag branch");
    }

    private void Branch(string target, bool take, string description)
    {
        if (!take)
        {
            _pc++;
            return;
        }
        if (!int.TryParse(target, out int destination) || (uint)destination >= _operations.Count)
            throw new InvalidOperationException($"{description} target '{target}' is invalid.");
        _pc = destination;
    }

    private void Compare(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        try
        {
            var left = ReadSourceValue(op.Argument, services, world);
            var right = ReadSourceValue(op.Target, services, world);
            Context.ComparisonResult = Math.Sign(left.CompareTo(right));
            _pc++;
            return;
        }
        catch (InvalidOperationException)
        {
            Context.Phase = WorldEventPhase.Failed;
            throw;
        }
    }

    private bool MatchesComparison(EventOperation op)
    {
        if (!Enum.IsDefined(typeof(SourceComparisonOperator), (byte)op.Value) || Context.ComparisonResult is not int result)
        {
            if (op.Code == EventOpCode.CallIfComparison)
                Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException($"{op.Code} requires a prior valid Compare operation.");
        }
        return (SourceComparisonOperator)op.Value switch
        {
            SourceComparisonOperator.LessThan => result < 0,
            SourceComparisonOperator.Equal => result == 0,
            SourceComparisonOperator.GreaterThan => result > 0,
            SourceComparisonOperator.LessThanOrEqual => result <= 0,
            SourceComparisonOperator.GreaterThanOrEqual => result >= 0,
            SourceComparisonOperator.NotEqual => result != 0,
            _ => false
        };
    }

    private void BranchIfComparison(EventOperation op)
    {
        if (!MatchesComparison(op))
        {
            _pc++;
            return;
        }
        if (!int.TryParse(op.Target, out int destination) || (uint)destination >= _operations.Count)
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException($"Comparison branch target '{op.Target}' is invalid.");
        }
        _pc = destination;
    }

    private void Call(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        bool byFlag = op.Code is EventOpCode.CallIfFlagSet or EventOpCode.CallIfFlagUnset;
        if (byFlag)
        {
            bool set = services?.State?.ReadFlag(op.Argument) ?? world?.HasFlag(op.Argument) ?? false;
            if (set != (op.Code == EventOpCode.CallIfFlagSet))
            {
                _pc++;
                return;
            }
        }
        else if (op.Code == EventOpCode.CallIfComparison && !MatchesComparison(op))
        {
            _pc++;
            return;
        }

        string target = op.Code == EventOpCode.Call ? op.Argument : op.Target;
        if (!int.TryParse(target, out int destination) || (uint)destination >= _operations.Count)
        {
            if (!byFlag)
                Context.Phase = WorldEventPhase.Failed;
            string description = op.Code == EventOpCode.Call ? "Call" : "Conditional call";
            throw new InvalidOperationException($"{description} target '{target}' is invalid.");
        }
        if (_callStack.Count >= MaxCallDepth)
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException(byFlag
                ? $"Conditional call stack exceeded {MaxCallDepth} frames."
                : $"Call stack exceeded bounded depth {MaxCallDepth}.");
        }
        _callStack.Push(_pc + 1);
        _pc = destination;
    }

    private void Return()
    {
        if (_callStack.Count == 0)
        {
            Context.Phase = WorldEventPhase.Failed;
            throw new InvalidOperationException("Return executed with an empty call stack.");
        }
        _pc = _callStack.Pop();
    }

    private void Jump(EventOperation op)
    {
        if (!int.TryParse(op.Argument, out var jumpPc) || jumpPc < 0 || jumpPc >= _operations.Count)
            throw new InvalidOperationException($"Jump target '{op.Argument}' is invalid.");
        _pc = jumpPc;
    }

    private void BranchUnless(EventOperation op, WorldState? world, NativeEventServices? services)
    {
        if (world is null || op.Condition is null)
            throw new InvalidDataException("Missing world or native condition.");
        _pc = NativeConditionEvaluator.Matches(op.Condition, world, services?.Authored)
            ? _pc + 1 : NativeTarget(op.Target);
    }

    private static int ReadSourceValue(string token, NativeEventServices? services, WorldState? world)
    {
        if (int.TryParse(token, out var literal))
            return literal;
        var normalized = token.Trim().ToUpperInvariant();
        if (normalized is "TRUE" or "YES" or "FEMALE")
            return 1;
        if (normalized is "FALSE" or "NO" or "MALE")
            return 0;
        if (normalized.StartsWith("FLAG_", StringComparison.Ordinal))
        {
            bool set = services?.State?.ReadFlag(token.Trim()) ?? world?.HasFlag(token.Trim())
                ?? throw new InvalidOperationException("Comparison flag has no world owner.");
            return set ? 1 : 0;
        }
        if (!normalized.StartsWith("VAR_", StringComparison.Ordinal))
            throw new InvalidOperationException($"Unsupported source comparison value '{token}'.");
        if (services?.State is { } state)
            return state.ReadVariable(token.Trim());
        if (world is not null)
            return world.GetVar(token.Trim());
        throw new InvalidOperationException($"Comparison variable '{token}' has no world state.");
    }
}
