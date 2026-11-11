using Emerald.Core;
namespace Emerald.Battle;

public readonly record struct EscapeAttempt(bool Success,bool ConsumedTurn,int Attempts,byte? Threshold,byte? Sample,Sfc32State Before,Sfc32State After,string Reason);
public static class EscapeMechanics
{
    public static EscapeAttempt Attempt(BattleState battle,int attempts,bool allowed,ref Sfc32Random random)
    {
        if(attempts is <0 or >255)throw new ArgumentOutOfRangeException(nameof(attempts));
        if(battle.Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Battle is not awaiting an action.");
        var before=random.Capture();
        if(!allowed)return new(false,false,attempts,null,null,before,before,"Escape prohibited by encounter");
        if (battle.RequiredMove(true) is not null)
            return new(false,false,attempts,null,null,before,before,"The current move must finish before escaping.");
        if(SpeciesCatalog.Get(battle.Player.Species).Types.Contains(PokemonType.Ghost)
            ||battle.Player.AbilityId==BattleConfiguration067.Ability("ABILITY_RUN_AWAY"))
            return new(true,true,attempts,null,null,before,before,"Source type or Run Away ability");
        if (battle.PlayerVolatile.Binding is not null)
            return new(false,false,attempts,null,null,before,before,"Can't escape!");
        int player=battle.Player.CalculateStats().Speed,opponent=battle.Opponent.CalculateStats().Speed;
        if(player>=opponent)return new(true,true,unchecked((byte)(attempts+1)),null,null,before,before,"Equal or faster source speed");
        // Native speedVar is u8, so this cast intentionally retains modulo-256 overflow.
        byte threshold=unchecked((byte)(player*128/opponent+attempts*30));
        byte sample=(byte)(random.Next16()&0xff);bool success=threshold>sample;
        return new(success,true,unchecked((byte)(attempts+1)),threshold,sample,before,random.Capture(),success?"Escaped":"Could not escape");
    }
}
