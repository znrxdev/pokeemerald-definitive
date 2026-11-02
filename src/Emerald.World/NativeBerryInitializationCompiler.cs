using System.Text.RegularExpressions;
namespace Emerald.World;
public sealed record InitialBerryTree(string TreeId,string BerryId,int Stage,int Yield,int MinutesUntilNextStage,int Moisture,bool StopGrowth);
/// <summary>Original fresh-tree initialization only. Growth/harvest remain separate capabilities.</summary>
public static class NativeBerryInitializationCompiler
{
    public static EventOperation Lower(string args,string root)
    {
        var a=args.Split(',',StringSplitOptions.TrimEntries);
        if(a.Length!=3||!Regex.IsMatch(a[0],@"^BERRY_TREE_[A-Z0-9_]+$")||!Regex.IsMatch(a[1],@"^BERRY_ID_[A-Z0-9_]+$")||a[2]!="BERRY_STAGE_BERRIES")throw new NotSupportedException("Only original fresh ripe-tree initialization is supported.");
        string config=File.ReadAllText(Path.Combine(root,"include/config/overworld.h"));
        foreach(var row in new[]{("OW_BERRY_GROWTH_RATE","GEN_3"),("OW_BERRY_YIELD_RATE","GEN_3"),("OW_BERRY_MOISTURE","FALSE"),("OW_BERRY_ALWAYS_WATERABLE","FALSE"),("OW_BERRY_MULCH_USAGE","FALSE"),("OW_BERRY_SIX_STAGES","FALSE")})
            if(!Regex.IsMatch(config,@"(?m)^#define\s+"+row.Item1+@"\s+"+row.Item2+@"\b"))throw new NotSupportedException("Unreviewed berry configuration: "+row.Item1);
        string constants=File.ReadAllText(Path.Combine(root,"include/constants/berry.h"));
        if(!Regex.IsMatch(constants,@"(?m)^#define\s+"+a[0]+@"\s+\d+\b"))throw new InvalidDataException("Unknown original berry tree identity.");
        string table=File.ReadAllText(Path.Combine(root,"src/berry.c"));
        var block=Regex.Match(table,@"\["+a[1]+@"\]\s*=\s*\{(?<body>.*?)(?=\[BERRY_ID_|\Z)",RegexOptions.Singleline);
        if(!block.Success)throw new InvalidDataException("Unknown original berry identity.");
        int Value(string field,string macro)
        {var m=Regex.Match(block.Groups["body"].Value,@"\."+field+@"\s*=\s*"+macro+@"\((\d+),");return m.Success?int.Parse(m.Groups[1].Value):throw new InvalidDataException("Unsupported original berry field: "+field);}
        int min=Value("minYield","YIELD_RATE"),duration=Value("growthDuration","GROWTH_DURATION");
        // Fresh tree: water=0, no mulch, no yield bonus => CalcBerryYieldInternal returns min without RNG.
        // Stage5 lasts four times growthDuration*60/4 for GEN3 and four growth stages.
        return new(EventOpCode.InitializeBerryTree,a[0],min,a[1],checked(duration*60));
    }
}
