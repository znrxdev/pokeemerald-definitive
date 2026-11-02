using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class SourceBackedTrainerActionPolicy
{
    // Source100 baseline and CHECK_BAD_MOVE deductions for the early campaign
    // family. Known current battle state is an explicit edition input: native
    // knowledge/prediction setup and its RNG are NOT reproduced by this profile.
    private TrainerAiDecision DecideSourceBadMove002(BattleState battle)
    {
        if(Flags!=TrainerAiFlags.CheckBadMove)throw new NotSupportedException("Source bad-move v2 requires exactly CHECK_BAD_MOVE; other scoring stages retain their explicit legacy contract.");
        if(battle.IsDoubleBattle)throw new NotSupportedException("Source bad-move v2 is a singles known-state profile.");
        if(battle.Player.AbilityId is 43 or 256 or 283||battle.Opponent.AbilityId is 104 or 163 or 164 or 256)
            throw new NotSupportedException("Unreviewed ability block/bypass/suppression in trainer evaluation; no AI choice committed.");
        Dictionary<MoveId,int> scores=[];
        if(battle.RequiresStruggle(false))return new(MoveId.Struggle,Flags,0,false,"all-pp-exhausted-struggle",scores);
        foreach(var move in battle.OpponentPp.Keys)
        {
            if(!battle.CanSelectMove(move,false))continue;
            if(move is not(MoveId.Tackle or MoveId.StringShot or MoveId.Growl or MoveId.SandAttack or MoveId.Peck or MoveId.Absorb or MoveId.Howl or MoveId.Bite or MoveId.WaterGun or MoveId.MudShot))
                throw new NotSupportedException("Move outside the verified CHECK_BAD_MOVE family: "+move);
            var data=MoveCatalog.Get(move);int score=100;
            if(data.Category!=MoveCategory.Status)
            {
                if(TypeEffectiveness.Multiplier(data.Type,SpeciesCatalog.Get(battle.Player.Species).Types)==0||SourceTargetAbilityRules067.Blocks(data,battle.Player.AbilityId))score-=20;
            }
            else if(move!=MoveId.Howl&&battle.Player.AbilityId==126)score-=20;
            else score+=StatusBadMovePenalty(battle,data);
            scores.Add(move,score);
        }
        if(scores.Count==0)return new(null,Flags,int.MinValue,false,"no-legal-move",scores);
        var best=scores.MaxBy(pair=>pair.Value);
        return new(best.Key,Flags,best.Value,false,"check-bad-move-only-known-state",scores);
    }
}
