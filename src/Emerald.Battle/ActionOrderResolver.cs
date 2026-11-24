using Emerald.Core;
namespace Emerald.Battle;
public static class ActionOrderResolver
{
    public static bool PlayerFirst(int playerPriority,int opponentPriority,ushort playerSpeed,ushort opponentSpeed,int tieIndex,bool trickRoom=false,bool playerQuick=false,bool opponentQuick=false)
    {
        return Compare(playerPriority,opponentPriority,playerSpeed,opponentSpeed,BattleSourceRules.TieRank(tieIndex,0),BattleSourceRules.TieRank(tieIndex,1),trickRoom,playerQuick,opponentQuick)<0;
    }
    public static int Compare(int firstPriority,int secondPriority,ushort firstSpeed,ushort secondSpeed,int firstRank,int secondRank,bool trickRoom=false,bool firstQuick=false,bool secondQuick=false)
    {
        if(firstPriority!=secondPriority)return secondPriority.CompareTo(firstPriority);
        if(firstQuick!=secondQuick)return firstQuick?-1:1;
        if(firstSpeed!=secondSpeed)return trickRoom?firstSpeed.CompareTo(secondSpeed):secondSpeed.CompareTo(firstSpeed);
        return firstRank.CompareTo(secondRank);
    }
    public static int DrawTieIndex(ref Sfc32Random random)=>(int)((24u*random.Next16())>>16);
    public static ushort EffectiveSpeed(ushort speed,byte stage,bool paralyzed)
        => EffectiveSpeed(speed, stage, paralyzed ? PrimaryStatusCondition.Paralysis : PrimaryStatusCondition.None, 0);

    internal static ushort EffectiveSpeed(ushort speed, byte stage, PrimaryStatusCondition status, ushort ability,
        bool weatherDoublesSpeed = false)
    {
        int effective = BattleStages.Apply(speed, stage);
        if (weatherDoublesSpeed) effective *= 2;
        if (ability == SourceSpeciesAbilityRules110.QuickFeet && status != PrimaryStatusCondition.None)
            effective = effective * 3 / 2;
        else if (status == PrimaryStatusCondition.Paralysis)
            effective /= 2;
        return checked((ushort)effective);
    }
}
