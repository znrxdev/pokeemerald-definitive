using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    private ItemId ResolveSourceItem002(string operand)
    {
        if(operand.StartsWith("VAR_",StringComparison.Ordinal))
            return (ItemId)checked((ushort)world.GetVar(operand));
        if(ushort.TryParse(operand,out var number))return (ItemId)number;
        return ItemCatalog.ResolveRuntimeId(operand);
    }

    private int SourceBagQuery002(string operation)
    {
        var args=operation.Split(':');
        if(args.Length!=3 || !ushort.TryParse(args[2],out var count) || count==0)
            throw new InvalidDataException("Invalid source item query.");
        ItemId item=ResolveSourceItem002(args[1]);
        return args[0] switch
        {
            "CheckSourceItem002"=>state.Inventory.Count(item)>=count?1:0,
            "RemoveSourceItem002"=>state.Inventory.TryRemove(item,count)?1:0,
            _=>throw new NotSupportedException("Unavailable inventory operation.")
        };
    }

    private ItemId[] AvailableSprays002()
    {
        if(world.GetVar("VAR_REPEL_STEP_COUNT") is <0 or >=0x8000)
            throw new NotSupportedException("Lure state requires its own verified field encounter contract.");
        return Enumerable.Range(114,3).Select(id=>(ItemId)id)
            .Where(item=>state.Inventory.Count(item)>0).ToArray();
    }

    private bool DrawSprayMenu002(string execution)
    {
        var items=AvailableSprays002();
        if(items.Length<2)throw new InvalidOperationException("No source multiple-spray choice is pending.");
        if(!Menus001.EventOwned)
        {
            world.SetVar("VAR_0x8003",items.Length);
            for(int index=0;index<items.Length;index++)world.SetVar($"VAR_0x{0x8004+index:X4}",(ushort)items[index]);
        }
        bool complete=Menus001.Execute(execution,"Sprays",items);
        if(complete)_completedMenu005=(execution,"DrawSprayMenu002",Menus001.SourceMenuResult005);
        return complete;
    }

    private void HandleSprayMenuChoice002()
    {
        int choice=world.GetVar("VAR_RESULT");
        if(choice is <0 or >2)throw new InvalidDataException("Invalid source spray selection.");
        ItemId item=(ItemId)checked((ushort)world.GetVar($"VAR_0x{0x8004+choice:X4}"));
        int duration=(ushort)item switch{114=>100,115=>200,116=>250,_=>throw new InvalidDataException("Invalid source spray.")};
        if(state.Inventory.Count(item)==0)throw new InvalidOperationException("The selected spray changed.");
        world.SetVar("VAR_0x8004",(ushort)item);
        world.SetVar("VAR_REPEL_STEP_COUNT",duration);
    }
}
