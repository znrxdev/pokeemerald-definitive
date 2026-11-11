namespace Emerald.Battle;

public sealed record RolloutAction067(byte Attempt, ushort BasePower, bool Continues);

public sealed partial class BattleState
{
    private static ushort RolloutPower067(BattleVolatileState state, ushort basePower)
        => (ushort)(basePower << (state.RolloutHits + (state.DefenseCurl ? 1 : 0)));

    private ActionResult CompleteRollout067(ActionResult result, int actor)
    {
        var participant = _participants[actor];
        var state = participant.Volatile;
        // Source Defense Curl sets its volatile even if Defense is already capped.
        if (result.Move == MoveId.DefenseCurl && result.Executed && result.Hit)
            state.DefenseCurl = true;

        if (result.Move != MoveId.Rollout)
        {
            state.RolloutHits = 0;
            return result;
        }

        byte attempt = (byte)(state.RolloutHits + 1);
        ushort power = RolloutPower067(state, MoveCatalog.Get(MoveId.Rollout).Power);
        bool continues = result.Executed && result.Hit && result.Damage is { TypeMultiplier: > 0 }
            && participant.Hp > 0 && attempt < 5;
        state.RolloutHits = continues ? attempt : (byte)0;
        return result with { Rollout = new(attempt,power,continues) };
    }
}
