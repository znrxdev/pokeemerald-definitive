using Emerald.Core;

namespace Emerald.Battle;

/// <summary>HP after the interception, while both original combatants still occupy their positions.</summary>
public sealed record PursuitInterception(int Target, ushort TargetHp, ushort AttackerHp);

public sealed partial class BattleState
{
    internal ActionResult? BeginPursuitSwitch(MoveId response, bool player, ref Sfc32Random random)
    {
        if (response != MoveId.Pursuit) return null;
        if (!PrepareSingleActionResponse002(response, player, ref random))
            return new(false, false, null, null, null);

        Status = BattleStatus.ResolvingTurn;
        var action = ExecutePursuitInterception(player, ref random);
        // The replacement is still owed when the departing Pokémon survives,
        // even when a contact reaction knocks out the pursuer.
        if (action.SwitchInterception!.TargetHp > 0) Status = BattleStatus.AwaitingAction;
        return action;
    }

    internal TurnResult FinishPursuitSwitch(ActionResult response, bool player, ref Sfc32Random random)
    {
        if (Status == BattleStatus.AwaitingAction)
        {
            ResolveEntryEvents067(ref random);
            if (Status == BattleStatus.AwaitingAction) Status = BattleStatus.ResolvingTurn;
        }
        return FinishSingleActionResponse002(response, player, ref random);
    }

    private ActionResult ExecutePursuitInterception(bool player, ref Sfc32Random random, IReadOnlySet<int>? acted = null)
    {
        int target = player ? _defenderIndex : _attackerIndex;
        int attacker = player ? _attackerIndex : _defenderIndex;
        var action = Execute(MoveId.Pursuit, player, ref random, targetHasActed: true, acted, interceptsSwitch: true);
        return action with { SwitchInterception = new(target, _participants[target].Hp, _participants[attacker].Hp) };
    }

    private void InterceptDoublesSwitch(int target, DoublesContinuation067 turn, ref Sfc32Random random)
    {
        var pursuers = turn.Pending.Where(choice => choice.Move == MoveId.Pursuit
            && (choice.Actor & 1) != (target & 1) && _participants[choice.Actor].Hp > 0).ToList();
        pursuers.Sort((first, second) => ComparePending(first, second, CurrentTurnTieIndex!.Value));

        foreach (var pursuit in pursuers)
        {
            if (_participants[target].Hp == 0) break;
            turn.Pending.Remove(pursuit);
            _attackerIndex = pursuit.Actor;
            _defenderIndex = target;
            Status = BattleStatus.ResolvingTurn;
            try
            {
                var action = ExecutePursuitInterception(true, ref random, turn.Acted);
                turn.Acted.Add(pursuit.Actor);
                turn.Results.Add(new(pursuit.Actor, pursuit.Target, target, action, "Pursuit intercepted a switch"));
            }
            finally
            {
                _attackerIndex = 0;
                _defenderIndex = 1;
            }
            Status = DoublesHpOutcome();
        }
    }
}
