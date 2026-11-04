using Emerald.Core;

namespace Emerald.Application;

/// <summary>Source pixel geometry and visual clock, independent of rendering and battle RNG.</summary>
public static class CampaignSourceUi001
{
    public static int HpPixels(ushort hp,ushort maxHp)
    {
        if(maxHp==0||hp>maxHp)throw new ArgumentOutOfRangeException(nameof(hp));
        return hp==0?0:Math.Max(1,(int)(hp*48u/maxHp));
    }
    // Effective GEN9 thresholds, including the integer divisions used by GetHPBarLevel.
    public static int HpColor(ushort hp,ushort maxHp)=>hp>maxHp/2?0:hp>maxHp/5?1:2;
    public static (int Frame,int X,int Y) PartyIcon(ushort hp,ushort maxHp,bool selected,int slot,long tick)
    {
        if(maxHp==0||hp>maxHp||slot is <0 or >5||tick<0)throw new ArgumentOutOfRangeException(nameof(hp));
        int ticks=hp==maxHp?6:HpColor(hp,maxHp) switch{0=>8,1=>14,_=>22};
        int duration=hp==0?29:ticks,cycle=2*(duration+1)+1;
        int phase=tick%cycle<=duration?0:1,frame=hp==0?0:phase;
        return(frame,selected||slot==0?0:-4,selected?(phase==0?-3:1):slot==0?-4:0);
    }
    public static (int Selection,int Scroll) BagListStep(int selection,int scroll,int count,bool down)
        => ListStep(selection,scroll,count,down,8);
    public static (int Selection,int Scroll) ListStep(int selection,int scroll,int count,bool down,int visibleRows)
    {
        if(visibleRows<1||count<1||selection<0||selection>=count||scroll<0||scroll>Math.Max(0,count-visibleRows))throw new ArgumentOutOfRangeException(nameof(selection));
        int rows=Math.Min(visibleRows,count),row=selection-scroll;
        if(down)
        {
            if(selection==count-1)return(selection,scroll);
            if(scroll<count-rows&&row>=(rows+1)/2)scroll++;
            return(selection+1,scroll);
        }
        if(selection==0)return(selection,scroll);
        if(scroll>0&&row<=rows-(rows+1)/2-1)scroll--;
        return(selection-1,scroll);
    }
    public static int StatusIcon(ushort hp,PrimaryStatusCondition status)=>hp==0?6:status switch
    {
        PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison=>0,
        PrimaryStatusCondition.Paralysis=>1,PrimaryStatusCondition.Sleep=>2,
        PrimaryStatusCondition.Freeze=>3,PrimaryStatusCondition.Burn=>4,_=>-1
    };
}
