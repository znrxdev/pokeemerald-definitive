using Emerald.Core;
namespace Emerald.Battle;

public sealed partial class BattleState
{
    private static bool IsPrimaryConfusion(MoveId move)=>move is MoveId.ConfuseRay or MoveId.Supersonic;
    private SecondaryEffectFailure? ConfusionFailure(int target,MoveId move)
    {
        var p=_participants[target];
        if(p.Hp==0)return SecondaryEffectFailure.RecipientFainted;
        if(p.Pokemon.AbilityId==20||move==MoveId.Supersonic&&p.Pokemon.AbilityId==43)return SecondaryEffectFailure.AbilityBlocked;
        return p.Volatile.ConfusionTurns>0?SecondaryEffectFailure.AlreadyAffected:null;
    }
    // 4730 CancelerConfused: decrement before chance, after Taunt/Disable and
    // before paralysis/PP. Confusion is volatile and resets on replacement.
    private ActionResult? ResolveConfusionAction(bool player,MoveId move,ref Sfc32Random random)
    {
        var p=player?Acting:Target;
        if(!p.Volatile.AdvanceConfusion())return null;
        if(!SecondaryEffectRules.ChancePasses(33,ref random,out _))return null;
        var stats=p.Pokemon.CalculateStats();
        var selfMove=new MoveData((MoveId)0,"Confusion self-hit",40,0,0,PokemonType.Normal,MoveCategory.Physical);
        // Source isSelfInflicted/randomFactor=false exits before burn, STAB,
        // types and post-roll modifiers; no crit or damage-variance draw.
        var damage=DamageCalculator.CalculateRaw(p.Pokemon.Level,BattleStages.Apply(stats.Attack,p.Stages[Stat.Attack]),
            BattleStages.Apply(stats.Defense,p.Stages[Stat.Defense]),selfMove,false,false,1,random,randomize:false);
        ushort lost=(ushort)Math.Min(p.Hp,damage.Damage);p.Hp-=lost;
        var outcome=CurrentHpOutcome();if(outcome!=BattleStatus.AwaitingAction)Status=outcome;
        LastMessage=$"{p.Pokemon.Species} hurt itself in confusion";
        return new(false,false,move,null,null,PreventedByConfusion:true,ConfusionDamage:lost);
    }
}
