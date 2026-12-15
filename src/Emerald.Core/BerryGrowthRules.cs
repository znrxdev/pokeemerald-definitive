namespace Emerald.Core;

public enum BerryStage : byte { Empty,Planted,Sprouted,Taller,Flowering,Ripe }
public sealed record BerryTreeState(byte Berry,BerryStage Stage,ushort MinutesUntilNextStage,byte Yield,
    byte Watered,byte RegrowthCount,bool StopGrowth,byte Moisture,byte MoistureClock)
{
    public static BerryTreeState Empty {get;}=new(0,BerryStage.Empty,0,0,0,0,false,0,0);
}
public sealed record BerryWaterResult(bool Applied,BerryTreeState Tree);

/// <summary>Pure source berry transitions for the effective five-stage GEN3
/// configuration. Application supplies its existing random stream. This class
/// owns no clock, inventory, save schema, NPC or presentation.</summary>
public static class BerryGrowthRules
{
    public static void Validate(BerryTreeState tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        if(tree.Berry==0)
        {
            // BerryTreeGrow clears the entire tree at regrowth10. If update
            // still has time remaining, its next iteration sets the fallback
            // Cheri timer before discovering stage0. Preserve that source edge.
            if(tree with{MinutesUntilNextStage=0}!=BerryTreeState.Empty ||
                tree.MinutesUntilNextStage!=0 && tree.MinutesUntilNextStage!=BerryCatalog.Get(1).StageMinutes)
                throw new InvalidDataException("Noncanonical empty berry state.");
            return;
        }
        var definition=BerryCatalog.Get(tree.Berry);
        if(tree.Stage is <BerryStage.Planted or >BerryStage.Ripe || tree.MinutesUntilNextStage is 0 or >16383 ||
            tree.MinutesUntilNextStage>definition.StageMinutes*(tree.Stage==BerryStage.Ripe?4:1) ||
            tree.Watered>15 || tree.RegrowthCount>9 || tree.Moisture!=100 || tree.MoistureClock>119 ||
            tree.Yield>definition.MaximumYield || tree.Stage!=BerryStage.Ripe&&tree.Yield!=0 ||
            tree.Stage==BerryStage.Ripe&&tree.Yield<1)
            throw new InvalidDataException("Unsupported or malformed source berry state.");
    }
    public static BerryTreeState Plant(byte berry,bool allowGrowth=true,bool ripe=false)
    {
        var data=BerryCatalog.Get(berry);
        // Planting into source blank soil has no prior watering/yield and
        // consumes no random draw, including initial ripe world trees.
        return new(berry,ripe?BerryStage.Ripe:BerryStage.Planted,
            checked((ushort)(data.StageMinutes*(ripe?4:1))),ripe?data.MinimumYield:(byte)0,0,0,!allowGrowth,100,0);
    }
    public static BerryTreeState Seen(BerryTreeState tree)
    {Validate(tree);return tree.Berry==0?tree:tree with{StopGrowth=false};}
    public static BerryWaterResult Water(BerryTreeState tree)
    {
        Validate(tree);
        if(tree.Stage is <BerryStage.Planted or >BerryStage.Flowering)return new(false,tree);
        // Source allows watering a stage repeatedly; the bit is idempotent.
        return new(true,tree with{Watered=(byte)(tree.Watered|1<<((int)tree.Stage-1))});
    }
    public static byte YieldFromSourceRoll(byte berry,byte previousYield,byte watered,ushort? random16)
    {
        var data=BerryCatalog.Get(berry);
        if(watered>15 || previousYield>31)throw new ArgumentOutOfRangeException(nameof(watered));
        int minimum=previousYield+data.MinimumYield;
        if(minimum>=data.MaximumYield || watered==0)
        {
            if(random16 is not null)throw new ArgumentException("This source yield branch consumes no RNG.",nameof(random16));
            return (byte)Math.Min(minimum,data.MaximumYield);
        }
        if(random16 is null)throw new ArgumentException("The source watered-yield branch requires one existing stream draw.",nameof(random16));
        int count=System.Numerics.BitOperations.PopCount(watered),range=data.MaximumYield-minimum;
        int value=range*(count-1)+random16.Value%(range+1);
        return checked((byte)(minimum+value/4+(value%4>=2?1:0)));
    }
    private static byte Yield(BerryTreeState tree,ref Sfc32Random random)
    {
        var data=BerryCatalog.Get(tree.Berry);
        bool draw=tree.Watered!=0 && tree.Yield+data.MinimumYield<data.MaximumYield;
        return YieldFromSourceRoll(tree.Berry,tree.Yield,tree.Watered,draw?random.Next16():null);
    }
    public static BerryTreeState Advance(BerryTreeState tree,long minutes,ref Sfc32Random random)
    {
        Validate(tree);
        if(minutes<0)throw new ArgumentOutOfRangeException(nameof(minutes));
        if(minutes==0 || tree.Berry==0 || tree.StopGrowth)return tree;
        var data=BerryCatalog.Get(tree.Berry);
        if(minutes>=data.StageMinutes*71L)return BerryTreeState.Empty;
        var staged=random;
        // Native processes all moisture minutes BEFORE growth when the entry
        // stage is not ripe. Splitting a batch at ripening is NOT equivalent.
        if(tree.Stage!=BerryStage.Ripe)tree=tree with{MoistureClock=(byte)((tree.MoistureClock+minutes)%120)};
        long remaining=minutes;
        while(remaining!=0)
        {
            if(tree.MinutesUntilNextStage>remaining)
            {tree=tree with{MinutesUntilNextStage=(ushort)(tree.MinutesUntilNextStage-remaining)};break;}
            remaining-=tree.MinutesUntilNextStage;
            int duration=BerryCatalog.Get(tree.Berry==0?(byte)1:tree.Berry).StageMinutes;
            tree=tree with{MinutesUntilNextStage=(ushort)duration};
            if(tree.Stage==BerryStage.Empty)break;
            if(tree.Stage==BerryStage.Ripe)
            {
                tree=tree.RegrowthCount==9?BerryTreeState.Empty:tree with{Stage=BerryStage.Sprouted,
                    Yield=0,Watered=0,Moisture=100,RegrowthCount=(byte)(tree.RegrowthCount+1)};
            }
            else
            {
                if(tree.Stage==BerryStage.Flowering)tree=tree with{Yield=Yield(tree,ref staged)};
                tree=tree with{Stage=tree.Stage+1};
            }
            if(tree.Stage==BerryStage.Ripe)tree=tree with{MinutesUntilNextStage=checked((ushort)(duration*4))};
        }
        Validate(tree);random=staged;return tree;
    }
    public static IReadOnlyList<BerryTreeState> AdvanceAll(IReadOnlyList<BerryTreeState> trees,long minutes,ref Sfc32Random random)
    {
        if(trees.Count!=BerryCatalog.PlotCount)throw new ArgumentException("The source save owns exactly 128 plots.",nameof(trees));
        foreach(var tree in trees)Validate(tree);
        if(minutes<0)throw new ArgumentOutOfRangeException(nameof(minutes));
        var staged=random;var next=new BerryTreeState[trees.Count];
        for(int i=0;i<next.Length;i++)next[i]=Advance(trees[i],minutes,ref staged);
        random=staged;return Array.AsReadOnly(next);
    }
}
