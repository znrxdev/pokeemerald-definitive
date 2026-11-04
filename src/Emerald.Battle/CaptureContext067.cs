using Emerald.Core;
namespace Emerald.Battle;

public sealed record CaptureContext(int BadgeCount,int CaughtCount,bool CatchingCharm=false,bool SpeciesAlreadyCaught=false)
{
    public void Validate()
    {
        if(BadgeCount is <0 or >8||CaughtCount<0)throw new ArgumentOutOfRangeException(nameof(BadgeCount));
    }
}
public readonly record struct ActiveCaptureResult(bool Eligible,bool Success,byte Checks,uint Odds,uint ShakeThreshold,bool CriticalRoll,bool CriticalAnimation,Sfc32State Before,Sfc32State After,string Reason);

public static partial class CaptureMechanics
{
    public static bool IsActiveBall(ItemId item) => item is ItemId.PokeBall or ItemId.GreatBall
        or ItemId.UltraBall or ItemId.MasterBall or ItemId.PremierBall;

    /// <summary>Active source ordinary single-battle calculation. Inventory and captured identity are owned by Application.</summary>
    public static ActiveCaptureResult AttemptActive(PersistentPokemon wild,ushort currentHp,PersistentStatus status,ItemId ball,CaptureContext context,ref Sfc32Random random)
    {
        context.Validate();var before=random.Capture();var maxHp=wild.CalculateStats().Hp;
        if(currentHp==0||currentHp>maxHp)return new(false,false,0,0,0,false,false,before,before,"Target HP is not capturable");
        if(ball==ItemId.MasterBall)return new(true,true,0,uint.MaxValue,0,false,context.SpeciesAlreadyCaught,before,before,"Guaranteed Master Ball capture");
        uint multiplier=ball switch{ItemId.PokeBall or ItemId.PremierBall=>100,ItemId.GreatBall=>150,ItemId.UltraBall=>200,_=>0};
        if(multiplier==0)return new(false,false,0,0,0,false,false,before,before,"Ball effect is not implemented");
        uint odds=(uint)(((long)maxHp*3-currentHp*2)*SpeciesCatalog.Get(wild.Species).CatchRate/(maxHp*3));
        odds=odds*multiplier/100;
        for(int i=context.BadgeCount;i<8&&wild.Level>BattleConfiguration067.BadgeLevels[i];i++)odds=odds*4/5;
        if(wild.Level<=13)odds=odds*(36u-wild.Level*2u)/10;
        odds=status.Condition switch{PrimaryStatusCondition.Sleep or PrimaryStatusCondition.Freeze=>odds*25/10,PrimaryStatusCondition.None=>odds,_=>odds*15/10};
        uint? criticalOdds=CriticalOdds(odds,context.CaughtCount,context.CatchingCharm);
        bool critical=criticalOdds.HasValue&&((256u*random.Next16())>>16)<criticalOdds.Value;
        if(odds>254)return new(true,true,0,odds,0,critical,critical||context.SpeciesAlreadyCaught,before,random.Capture(),"Capture odds exceed source threshold");
        // Source divides by odds in this path. Fail closed on its undefined zero-odds edge.
        if(odds==0)return new(true,false,0,0,0,critical,false,before,random.Capture(),"Zero odds: source division boundary has no defined successful capture");
        uint threshold=ComputeBallShakeOdds(odds);byte limit=critical?BattleConfiguration067.CriticalCaptureChecks:BattleConfiguration067.NormalCaptureChecks;
        byte checks=0;while(checks<limit&&random.Next16()<threshold)checks++;
        bool success=checks==limit;
        return new(true,success,checks,odds,threshold,critical,success&&(critical||context.SpeciesAlreadyCaught),before,random.Capture(),success?"Captured":"Broke free");
    }

    private static uint? CriticalOdds(uint odds,int caught,bool charm)
    {
        uint total=(uint)BattleConfiguration067.RegionalDexCount;
        uint percentage=(uint)caught>total*600/650?250u:(uint)caught>total*450/650?200u:(uint)caught>total*300/650?150u:(uint)caught>total*150/650?100u:(uint)caught>total*30/650?50u:0u;
        if(percentage==0)return null;
        uint scaled=odds*percentage*(charm?2u:1u)/100;
        return Math.Min(scaled,255u)/6;
    }
}
