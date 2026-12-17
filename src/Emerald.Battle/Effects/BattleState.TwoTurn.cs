using Emerald.Core;

namespace Emerald.Battle;

public sealed record TwoTurnAction(bool Charging, bool UsedPowerHerb = false);

public sealed partial class BattleState
{
    private static void PreflightTwoTurn(int actor, MoveId move,
        IReadOnlyList<BattleParticipant> members)
    {
        if (move != MoveId.Bounce && !members.Any(p => p.Volatile.ChargedMove is not null)) return;
        // Ordinary single continuation; additional attack/priority and suppression
        // callbacks remain explicit until their source contracts are represented.
        if (move == MoveId.Bounce && members[actor].Pokemon.AbilityId is 54 or 100 or 177 or 185
            || members.Any(p => p.Hp > 0 && p.Pokemon.AbilityId == 256))
            throw new NotSupportedException("Bounce ability, order or suppression requires source review; no command committed.");
    }

    private ActionResult? BeginTwoTurn(bool player)
    {
        var participant=player?Acting:Target;
        if (participant.Volatile.ChargedMove is not null)
        {
            participant.Volatile.ChargedMove=null;
            return null;
        }
        if (participant.HeldItem == ItemId.PowerHerb
            && SourceEntryItemRules.Active(participant.Pokemon.AbilityId))
        {
            participant.HeldItem=null;
            return null;
        }
        participant.Volatile.ChargedMove=MoveId.Bounce;
        return new(true,true,MoveId.Bounce,null,null,TwoTurn:new(true));
    }

    private ActionResult CompleteTwoTurn(ActionResult result,int actor,
        bool chargedBefore,bool activeHerbBefore)
    {
        var participant=_participants[actor];
        if (result.Move != MoveId.Bounce) return result;
        if (!result.Executed || participant.Hp == 0) participant.Volatile.ChargedMove=null;
        if (!result.Executed && !chargedBefore) return result;
        return result with { TwoTurn = new(participant.Volatile.ChargedMove is not null,
            !chargedBefore && activeHerbBefore && participant.HeldItem != ItemId.PowerHerb) };
    }

    private bool AvoidsAirborne(MoveId move,int actor,int target)
    {
        if (BattleSourceRules.Target(move) == "TARGET_USER"
            || _participants[target].Volatile.ChargedMove != MoveId.Bounce) return false;
        var user=_participants[actor];var defender=_participants[target];
        if (SourceAccuracyRules.Bypasses(user.Pokemon.AbilityId,defender.Pokemon.AbilityId)) return false;
        if (SourcePrimaryStatusRules.Contains(move)
            && SourcePrimaryStatusRules.AlwaysHits(move,user.Pokemon,user.Types)) return false;
        if (SourceMoveSupplement.Flag(move, "damagesAirborne") ||
            SourceMoveSupplement.Flag(move, "damagesAirborneDoubleDamage")) return false;
        // The remaining reviewed moves do not carry the airborne exception.
        // The source projection records that intersection; always-hit Aerial Ace
        // still fails here, before accuracy, just as the native target canceler.
        return true;
    }
}
