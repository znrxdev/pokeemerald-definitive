using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class SourceBackedTrainerActionPolicy
{
    // Explicit known-state projection of source CHECK_BAD_MOVE + TRY_TO_FAINT.
    // It is not native AI setup, prediction, knowledge sampling or viability.
    // Effective config AI_ROLL_ATTACKING=MAX; median93% belongs to other contexts.
    private TrainerAiDecision DecideSourceTryToFaint003(BattleState battle)
    {
        const TrainerAiFlags basic=TrainerAiFlags.CheckBadMove|TrainerAiFlags.TryToFaint;
        if(Flags!=basic&&Flags!=(basic|TrainerAiFlags.ForceSetupFirstTurn))
            throw new NotSupportedException("Known-state TRY_TO_FAINT v3 requires flags3 or11; CHECK_VIABILITY retains its separate contract.");
        if(battle.IsDoubleBattle||battle.PlayerHeldItem is not null||battle.OpponentHeldItem is not null)
            throw new NotSupportedException("Known-state TRY_TO_FAINT v3 supports ordinary item-free singles only.");
        if(battle.Player.AbilityId is not(0 or 65 or 66 or 67)||battle.Opponent.AbilityId is not(0 or 65 or 66 or 67)
            ||battle.PlayerVolatile.Endured)
            throw new NotSupportedException("AI knowledge, endurance or ability damage/speed context requires a separate source contract.");
        if((Flags&TrainerAiFlags.ForceSetupFirstTurn)!=0
            &&battle.OpponentPp.Keys.Any(move=>move is not(MoveId.Scratch or MoveId.Growl or MoveId.Ember)))
            throw new NotSupportedException("FORCE_SETUP_FIRST_TURN is verified inert only for the early Torchic family.");

        Dictionary<MoveId,int> scores=[];
        Dictionary<MoveId,bool> faint=[];
        if(battle.RequiresStruggle(false))return new(MoveId.Struggle,Flags,0,false,"all-pp-exhausted-struggle",scores);
        ushort playerSpeed=battle.EffectiveSpeed067(true);
        ushort trainerSpeed=battle.EffectiveSpeed067(false);
        // Source AI_WhoStrikesFirst deliberately treats equal speed as AI faster.
        // Actual turn-order RNG remains owned by the existing Battle resolver.
        bool aiFaster=trainerSpeed>=playerSpeed;
        foreach(MoveId move in battle.OpponentPp.Keys)
        {
            if(!battle.CanSelectMove(move,false))continue;
            if(move is not(MoveId.Pound or MoveId.Scratch or MoveId.Tackle or MoveId.Leafage or MoveId.Ember or MoveId.WaterGun or MoveId.Growl or MoveId.Leer))
                throw new NotSupportedException("Move outside the verified early TRY_TO_FAINT family: "+move);
            if(BattleSourceRules.Priority(move)!=0)
                throw new NotSupportedException("Priority last-chance scoring needs its own prediction and RNG contract.");
            var data=MoveCatalog.Get(move);int score=100;bool canFaint=false;
            if(data.Category==MoveCategory.Status)score+=StatusBadMovePenalty(battle,data);
            else
            {
                // Reuse the authoritative deterministic damage phases and stages.
                // The AI considers MAX damage here, not a sampled battle roll.
                var estimate=DamageCalculator.Calculate(new DamageInput(
                    battle.Opponent,battle.Player,move,Randomize:false,
                    CurrentHp:battle.OpponentHp,
                    Burned:battle.OpponentStatus.Condition==PrimaryStatusCondition.Burn,
                    AttackerStatus:battle.OpponentStatus.Condition,
                    DefenderStatus:battle.PlayerStatus.Condition,DefenderHp:battle.PlayerHp,Rain:battle.RainAffectsBattle067,AttackerTypes:battle.OpponentTypes,DefenderTypes:battle.PlayerTypes,DefenderAirborne107:battle.PlayerVolatile.ChargedMove==MoveId.Bounce,
                    AttackerPersonality:battle.OpponentPersonality,DefenderPersonality:battle.PlayerPersonality),
                    battle.OpponentStages[SourceDirectMoveCatalog067.AttackingStat(data)],
                    battle.PlayerStages[SourceDirectMoveCatalog067.DefendingStat(data)]);
                if(estimate.TypeMultiplier==0)score-=20;
                canFaint=estimate.Damage>0&&estimate.Damage>=battle.PlayerHp;
                if(canFaint)score+=aiFaster?6:4;
            }
            scores.Add(move,score);faint.Add(move,canFaint);
        }
        if(scores.Count==0)return new(null,Flags,int.MinValue,false,"no-legal-move",scores);
        var best=scores.MaxBy(pair=>pair.Value);
        return new(best.Key,Flags,best.Value,faint[best.Key],
            faint[best.Key]?(aiFaster?"source-fast-kill":"source-slow-kill"):"source-no-ko-bonus",scores);
    }
}
