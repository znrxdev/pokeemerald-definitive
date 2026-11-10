using System.Globalization;
using System.Text.RegularExpressions;

namespace Emerald.World;

internal static class SourceBerryLowering002
{
    internal const string PathInSource="data/scripts/berry_tree.inc";
    private static readonly HashSet<string> DisabledConditions=new(StringComparer.Ordinal)
    {"OW_BERRY_MUTATIONS","OW_BERRY_MULCH_USAGE","OW_BERRY_PESTS","OW_BERRY_WEEDS","OW_BERRY_SIX_STAGES"};

    internal static bool IsEntry(string label)=>label=="BerryTreeScript" || label.StartsWith("BerryTree_EventScript_",StringComparison.Ordinal);
    internal static void Project(string root,string[] lines)
    {
        string configuration=File.ReadAllText(Path.Combine(root,"include/config/overworld.h"));
        foreach(string symbol in DisabledConditions) VerifySetting(configuration,symbol,"FALSE");
        var stack=new Stack<(bool ParentActive,bool ElseSeen)>();
        bool active=true;
        for(int i=0;i<lines.Length;i++)
        {
            string text=lines[i].Trim();
            if(!SourceCampaignServiceLowering001.IsConditionalDirective(text))
            {
                if(!active) lines[i]="";
                else if(text=="removeitem VAR_ITEM_ID")
                {
                    // Source immediately calls PlantBerry. Keep both mutations
                    // in one prepared transaction.
                    if(i+1==lines.Length || lines[i+1].Trim()!="call BerryTree_EventScript_PlantBerry")
                        throw new NotSupportedException("The source berry debit no longer immediately precedes planting.");
                    lines[i]="\tspecial PrepareBerryPlant002";
                }
                continue;
            }
            var condition=Regex.Match(text,@"^\.if\s+(OW_BERRY_[A-Z_]+)\s*==\s*TRUE$");
            if(condition.Success && DisabledConditions.Contains(condition.Groups[1].Value))
            {
                stack.Push((active,false)); active=false;
            }
            else if(text==".else" && stack.TryPop(out var previous) && !previous.ElseSeen)
            {
                stack.Push((previous.ParentActive,true)); active=previous.ParentActive;
            }
            else if(text==".endif" && stack.TryPop(out var closed)) active=closed.ParentActive;
            else throw new NotSupportedException("Unreviewed berry source condition: "+text);
            lines[i]="";
        }
        if(stack.Count!=0) throw new InvalidDataException("Unterminated berry source condition.");
    }
    internal static void VerifyDescriptionsOff(string root)=>VerifySetting(
        File.ReadAllText(Path.Combine(root,"include/config/overworld.h")),"OW_SHOW_ITEM_DESCRIPTIONS","OW_ITEM_DESCRIPTIONS_OFF");

    private static void VerifySetting(string configuration,string name,string expected)
    {
        var matches=Regex.Matches(configuration,@"(?m)^\s*#define\s+"+name+@"\s+(\w+)\b");
        if(matches.Count!=1 || matches[0].Groups[1].Value!=expected)
            throw new NotSupportedException("Unreviewed berry configuration: "+name);
    }
    internal static bool TryLiteral(string root,string token,out int value)
    {
        value=0;
        bool stage=Regex.IsMatch(token,@"^BERRY_STAGE_[A-Z0-9_]+$");
        if(!stage && token is not ("BERRY_NORMAL_BAG_FULL" or "BERRY_NORMAL_SPACE_IN_BAG")) return false;
        string file=stage?"include/constants/berry.h":PathInSource;
        string prefix=stage?@"#define\s+":@"\.set\s+";
        string separator=stage?@"\s+":@",\s*";
        var matches=Regex.Matches(File.ReadAllText(Path.Combine(root,file)),@"(?m)^\s*"+prefix+token+separator+@"(\d+)\b");
        if(matches.Count!=1) throw new InvalidDataException("Unresolved source berry literal: "+token);
        value=int.Parse(matches[0].Groups[1].Value,CultureInfo.InvariantCulture);
        return true;
    }
    internal static bool AllowsOperation(EventOperation operation)=>operation.Code switch
    {
        EventOpCode.Special=>operation.Argument is "ObjectEventInteractionGetBerryTreeData" or
            "ObjectEventInteractionGetBerryName" or "ObjectEventInteractionGetBerryCountString" or
            "ObjectEventInteractionPickBerryTree" or "ObjectEventInteractionRemoveBerryTree" or
            "ObjectEventInteractionPlantBerryTree" or "ObjectEventInteractionWaterBerryTree" or
            "IncrementDailyPickedBerries" or "IncrementDailyPlantedBerries" or "DoWateringBerryTreeAnim" or
            "Bag_ChooseBerry" or "PrepareBerryPlant002" or "BufferBerryCare002" or "BufferBerryYield002",
        EventOpCode.SpecialVar=>operation.Argument is "PlayerHasBerries" or "PlayerHasMulch" or "CanWaterBerryPlot",
        EventOpCode.SourceNoOp=>operation.Argument=="SourceItemDescriptionsDisabled002",
        _=>false
    };
}
