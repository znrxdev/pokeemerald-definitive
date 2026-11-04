using Emerald.Core;

namespace Emerald.Application;

public sealed record BattleExperienceStage008(byte Level,BattleExperienceView001 Before,
    BattleExperienceView001 After,int Duration,bool ReachesNextLevel);

/// <summary>Presentation of confirmed EXP using the existing growth tables.
/// This never awards EXP, learns moves, mutates a party or consumes RNG.</summary>
public static class BattleExperiencePlayback008
{
    public static IReadOnlyList<BattleExperienceStage008> Build(SpeciesId species,byte level,
        BattleExperienceView001 before,BattleExperienceView001 after)
    {
        if(after.Total<=before.Total || before.AtLevelCap)return [];
        if(level is <1 or >100)throw new ArgumentOutOfRangeException(nameof(level));
        var growth=SpeciesCatalog.Get(species).GrowthRate;
        uint cursor=before.Total;var result=new List<BattleExperienceStage008>();
        while(cursor<after.Total && level<100)
        {
            uint start=ExperienceTables.For(growth,level),next=ExperienceTables.For(growth,(uint)level+1);
            if(cursor>=next){level++;continue;}
            uint end=Math.Min(after.Total,next);
            int pixels=(int)(((ulong)(end-cursor)*64+(next-start)-1)/(next-start));
            result.Add(new(level,new(cursor,start,next,false),new(end,start,next,false),Math.Max(12,pixels),end==next));
            cursor=end;if(end==next)level++;
        }
        return result;
    }
    public static BattleExperienceView001 Sample(BattleExperienceStage008 stage,int tick)
    {
        if(tick<0||tick>stage.Duration)throw new ArgumentOutOfRangeException(nameof(tick));
        uint value=stage.Before.Total+(uint)((ulong)(stage.After.Total-stage.Before.Total)*(uint)tick/(uint)stage.Duration);
        return stage.Before with{Total=value};
    }
}

public static class BattleMessagePrompt008
{
    private static readonly int[] Offsets = [0, 1, 2, 1];

    // text.c decrements the counter for eight ticks before the next update.
    public static int ArrowOffset(long tick) => Offsets[(int)(Math.Max(0, tick) / 9 % Offsets.Length)];
}
