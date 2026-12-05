using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class SourceBackedTrainerActionPolicy
{
    // Exact bad-move deductions from the source are projected onto the retained
    // bounded scorer (whose full damage/viability scores remain edition-specific).
    private static int StatusBadMovePenalty(BattleState b,MoveData move)
    {
        string target = BattleSourceRules.Target(move.Id);
        if (target == "TARGET_ALLY" || SourceDirectMoveCatalog067.IsTargetedHpRecovery(move.Id)) return -10;
        if (target is "TARGET_SELECTED" or "TARGET_BOTH" && SourceTargetAbilityRules067.Blocks(move, b.Player.AbilityId))
            return -10;
        if (SourceMoveSupplement107.Flag(move.Id, "powderMove") &&
            SourcePrimaryStatusRules067.PowderFailure(b.Player, b.PlayerHeldItem, b.PlayerTypes) != StatusApplicationFailure.None)
            return -10;
        if (move.Id == MoveId.Haze && b.PlayerStages.Values.Concat(b.PlayerAccuracyStages.Values)
            .Concat(b.OpponentStages.Values).Concat(b.OpponentAccuracyStages.Values).All(stage => stage == BattleStages.Default))
            return -10;
        if(move.Id==MoveId.FocusEnergy&&b.OpponentVolatile.FocusEnergy)return -10;
        if(move.Id is MoveId.ConfuseRay or MoveId.Supersonic)
            return b.PlayerVolatile.ConfusionTurns>0||b.Player.AbilityId==20||move.Id==MoveId.Supersonic&&b.Player.AbilityId==43?-10:0;
        if(move.Effect is{} condition)
        {
            var types=b.PlayerTypes;
            if(b.PlayerStatus.CheckApplication(condition,types[0],types.Count>1?types[1]:null,
                SourceSecondaryRules067.StatusImmune(condition,b.Player.AbilityId))!=StatusApplicationFailure.None)return -10;
            if(SourcePrimaryStatusRules067.Contains(move.Id)&&SourcePrimaryStatusRules067.TargetFailure(move.Id,b.Player,b.PlayerHeldItem,b.PlayerTypes)!=StatusApplicationFailure.None)return -10;
        }
        if(SourceDirectMoveCatalog067.IsHpRecovery(move.Id)&&b.OpponentHp==b.Opponent.CalculateStats().Hp)return -10;
        if(move.SecondaryEffects is{} effects&&effects.All(e=>e.Kind is SecondaryEffectKind.StatStage or SecondaryEffectKind.StatGroup or SecondaryEffectKind.AccuracyStage))
        {
            bool any=false;
            foreach(var e in effects)
            {
                var mon=e.Self?b.Opponent:b.Player;var held=e.Self?b.OpponentHeldItem:b.PlayerHeldItem;
                var stats=e.Self?b.OpponentStages:b.PlayerStages;var accuracy=e.Self?b.OpponentAccuracyStages:b.PlayerAccuracyStages;
                IReadOnlyList<SecondaryStatModifier> changes=e.Kind==SecondaryEffectKind.StatGroup?e.Changes!:
                    e.Kind==SecondaryEffectKind.StatStage?[new(e.Stat,e.Delta)]:[new(null,e.Delta,AccuracyStat.Accuracy)];
                foreach(var c in changes)
                {
                    byte before=c.Stat is{} stat?stats[stat]:accuracy[c.Accuracy!.Value];
                    var r=SourceStatRules067.Resolve(c,before,mon.AbilityId,held,e.Self,availabilityCheck:true);
                    any|=r.Before!=r.After;
                }
            }
            if(!any)return -10;
        }
        return 0;
    }

    /// <summary>Versioned edition choice contract: source-shaped uniform best
    /// selection, one Random16 even for one best candidate. This does not emulate
    /// the native AI setup prefix, prediction, switching or all scoring flags.</summary>
    public TrainerAiDecision SelectWithOwnedRandom(BattleState battle,ref Sfc32Random random)
    {
        var preview=Decide(battle);
        if(preview.Move is null||preview.Move==MoveId.Struggle)return preview;
        var best=preview.CandidateScores.Where(p=>p.Value==preview.Score).ToArray();
        int index=(int)(((uint)best.Length*random.Next16())>>16);
        return preview with{Move=best[index].Key,Reason=(SourceCheckBadMoveV2?"source-bad-move-known-state-v2:":SourceTryToFaintV3?"source-try-to-faint-known-state-v3:":"edition-uniform-best-v1:")+preview.Reason};
    }
}
