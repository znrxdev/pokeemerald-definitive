using System.Globalization;
using System.Numerics;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    private sealed record BerryPlotBinding002(string ExecutionId,string Map,string LocalId,int PlotId);
    private BerryPlotBinding002? _berryPlot002;
    private ItemId? _preparedPlant002;
    private bool _pickedBerry002;
    private (string Owner,string MovementToken)? _berryWatering002;
    internal Func<int,bool>? BerryIsSparkling002 {get;set;}
    internal Action<int>? BerryJustPicked002 {get;set;}
    internal bool BerryWateringActive002=>_berryWatering002.HasValue;

    internal void BindBerryPlot002(string execution,SourceObjectEvent selected)
    {
        if(_berryPlot002 is not null) throw new InvalidOperationException("A berry plot already belongs to an event.");
        if(!world.IsFreshNewGame || !state.Inventory.UsesSourcePockets133 || selected.Map!=world.CurrentMap ||
            world.Maps.Find(selected.Map)?.Objects.SingleOrDefault(o=>o.LocalId==selected.LocalId)?.BerryPlotId002 is not {} id)
            throw new NotSupportedException("A source berry event needs its original plot and campaign bag.");
        _berryPlot002=new(execution,selected.Map,selected.LocalId,id);
        _preparedPlant002=null; _pickedBerry002=false;
    }

    internal void ReleaseBerryPlot002(string execution)
    {
        if(_berryPlot002?.ExecutionId!=execution) return;
        _berryPlot002=null; _preparedPlant002=null; _pickedBerry002=false; _berryWatering002=null;
    }

    private BerryPlotBinding002 RequireBerryPlot002(string execution)
    {
        if(_berryPlot002 is not {} plot || plot.ExecutionId!=execution || plot.Map!=world.CurrentMap)
            throw new InvalidOperationException("The berry plot continuation no longer owns this actor.");
        return plot;
    }

    private int QueryBerryPlot002(string execution,string special)
    {
        var plot=RequireBerryPlot002(execution);
        return special switch
        {
            "PlayerHasBerries"=>state.Inventory.PocketStacks008("POCKET_BERRIES").Count>0?1:0,
            "PlayerHasMulch"=>0, // Effective OW_BERRY_MULCH_USAGE is FALSE.
            "CanWaterBerryPlot"=>world.BerryPlot002(plot.PlotId).Stage is >=BerryStage002.Planted and <=BerryStage002.Flowering?1:0,
            _=>throw new NotSupportedException("Unknown source berry query: "+special)
        };
    }

    private static bool IsBerryPlotSpecial002(string special)=>
        special.StartsWith("ObjectEventInteraction",StringComparison.Ordinal) ||
        special is "Bag_ChooseBerry" or "PrepareBerryPlant002" or "BufferBerryCare002" or "BufferBerryYield002" or
        "IncrementDailyPickedBerries" or "IncrementDailyPlantedBerries" or "DoWateringBerryTreeAnim";

    private bool ExecuteBerryPlot002(string execution,string special,string argument)
    {
        var plot=RequireBerryPlot002(execution);
        var tree=world.BerryPlot002(plot.PlotId);
        switch(special)
        {
            case "ObjectEventInteractionGetBerryTreeData":
                ReadBerryPlot002(plot,tree);
                return true;
            case "ObjectEventInteractionGetBerryName":
                world.SetTextVariable("STR_VAR_1",SourceBerryCatalog002.Get(tree.Berry).Name);
                return true;
            case "ObjectEventInteractionGetBerryCountString":
                var item=BerryItem002(tree);
                world.SetVar("VAR_0x8006",item.Id);
                world.SetVar("VAR_RESULT",0);
                world.SetTextVariable("STR_VAR_1",tree.Stage==BerryStage002.Ripe && tree.Yield!=1?item.Plural:item.Name);
                return true;
            case "BufferBerryCare002":
                if(string.IsNullOrWhiteSpace(argument) || argument.Any(c=>!char.IsAsciiLetter(c) && c!=' '))
                    throw new InvalidDataException("Invalid original berry care text.");
                world.SetTextVariable("STR_VAR_2",argument);
                return true;
            case "BufferBerryYield002":
                world.SetTextVariable("STR_VAR_2",world.GetVar("VAR_0x8006").ToString(CultureInfo.InvariantCulture));
                return true;
            case "ObjectEventInteractionPickBerryTree":
                PickBerryPlot002(execution,plot,tree);
                return true;
            case "IncrementDailyPickedBerries":
                if(!_pickedBerry002) throw new InvalidOperationException("Harvest did not commit.");
                // The source adds gSpecialVar_0x8006 here. The preceding
                // GetBerryCountString changed that scratch from yield to item ID.
                AddBerryDaily002("VAR_DAILY_PICKED_BERRIES",world.GetVar("VAR_0x8006"));
                return true;
            case "ObjectEventInteractionRemoveBerryTree":
                if(!_pickedBerry002 || tree!=BerryTreeState002.Empty) throw new InvalidOperationException("Harvest did not empty this plot.");
                _pickedBerry002=false;
                BerryJustPicked002?.Invoke(plot.PlotId);
                return true;
            case "Bag_ChooseBerry":
                if(tree.Stage!=BerryStage002.Empty) throw new InvalidOperationException("Planting requires empty soil.");
                if(!Menus001.Execute(execution,"BerryPlantBag002")) return false;
                _completedMenu005=(execution,special,Menus001.SourceMenuResult005);
                return true;
            case "PrepareBerryPlant002":
                var selected=(ItemId)checked((ushort)world.GetVar("VAR_ITEM_ID"));
                if(tree.Stage!=BerryStage002.Empty || SourceBerryCatalog002.ForItem(selected) is null || state.Inventory.Count(selected)==0)
                    throw new InvalidOperationException("The chosen berry is not available for this empty plot.");
                if(world.GetVar("GAME_STAT_GAME_STAT_PLANTED_BERRIES")==int.MaxValue)
                    throw new InvalidOperationException("The planting statistic is out of range.");
                _preparedPlant002=selected;
                return true;
            case "ObjectEventInteractionPlantBerryTree":
                PlantBerryPlot002(plot,tree);
                return true;
            case "IncrementDailyPlantedBerries":
                AddBerryDaily002("VAR_DAILY_PLANTED_BERRIES",1);
                return true;
            case "ObjectEventInteractionWaterBerryTree":
                if(state.Inventory.Count(ItemId.WailmerPail)==0)
                    throw new InvalidOperationException("Watering requires the owned Wailmer Pail.");
                var watering=BerryGrowthRules002.Water(tree);
                if(!watering.Applied) throw new InvalidOperationException("The current berry stage cannot be watered.");
                world.SetBerryPlot002(plot.PlotId,watering.Tree);
                return true;
            case "DoWateringBerryTreeAnim":
                return AnimateWatering002(execution);
            default:
                throw new NotSupportedException("Unknown source berry special: "+special);
        }
    }

    private static SourceBerryItem002 BerryItem002(BerryTreeState002 tree)=>
        SourceBerryItemCatalog002.Get((ItemId)SourceBerryCatalog002.Get(tree.Berry).ItemId);

    private void ReadBerryPlot002(BerryPlotBinding002 plot,BerryTreeState002 tree)
    {
        if(tree.StopGrowth) world.SetBerryPlot002(plot.PlotId,BerryGrowthRules002.Seen(tree));
        world.SetVar("VAR_0x8004",BerryIsSparkling002?.Invoke(plot.PlotId)==true?255:(int)tree.Stage);
        world.SetVar("VAR_0x8005",BitOperations.PopCount(tree.Watered));
        world.SetVar("VAR_0x8006",tree.Yield);
        var item=tree.Berry==0?null:BerryItem002(tree);
        world.SetTextVariable("STR_VAR_1",item is null?"":tree.Yield==1?item.Name:item.Plural);
    }

    private void PickBerryPlot002(string execution,BerryPlotBinding002 plot,BerryTreeState002 tree)
    {
        if(tree.Stage!=BerryStage002.Ripe) throw new InvalidOperationException("The selected berry tree is no longer ripe.");
        if(fanfare.Snapshot is {TaskActive:true} pending && pending.ExecutionId!=execution)
            throw new InvalidOperationException("Another event still owns the fanfare.");
        var item=(ItemId)BerryItem002(tree).Id;
        if(!state.Inventory.TryAdd(item,tree.Yield))
        {
            world.SetVar("VAR_0x8004",0);
            return;
        }
        // The source success branch removes the tree before its first
        // suspension. Commit capacity, full yield and soil together.
        world.SetBerryPlot002(plot.PlotId,BerryTreeState002.Empty);
        _pickedBerry002=true;
        world.SetVar("VAR_0x8004",1);
    }

    private void PlantBerryPlot002(BerryPlotBinding002 plot,BerryTreeState002 tree)
    {
        if(_preparedPlant002 is not {} item || tree.Stage!=BerryStage002.Empty ||
            world.GetVar("VAR_ITEM_ID")!=(ushort)item || SourceBerryCatalog002.ForItem(item) is not {} berry)
            throw new InvalidOperationException("The planting transaction no longer matches this plot.");
        var planted=BerryGrowthRules002.Plant(berry.Id);
        // BagPocket_RemoveItem starts at the first matching pile, even if the
        // planting selector highlighted a later pile of the same berry.
        if(!state.Inventory.TryRemove(item,1))
            throw new InvalidOperationException("The planting berry is no longer in the bag.");
        world.SetBerryPlot002(plot.PlotId,planted);
        _preparedPlant002=null;
        ReadBerryPlot002(plot,planted);
    }

    private void AddBerryDaily002(string variable,int amount)=>
        world.SetVar(variable,unchecked((ushort)(world.GetVar(variable)+amount)));

    private bool AnimateWatering002(string execution)
    {
        var scheduler=movement??throw new InvalidOperationException("Watering needs the existing timed movement owner.");
        if(_berryWatering002 is {} running)
        {
            if(running.Owner!=execution) throw new InvalidOperationException("Stale watering animation owner.");
            if(!scheduler.IsComplete(execution,running.MovementToken)) return false;
            _berryWatering002=null;
            return true;
        }
        // fldeff_misc.c starts one walk-in-place and then holds it ten more
        // times. The original movement scheduler owns each 16-tick action.
        var instruction=NativeSourceMovementCompiler.DecodeTimed("walk_in_place_normal_"+world.Facing.ToString().ToLowerInvariant());
        var program=new TimedMovementProgram("Task_WateringBerryTreeAnim","src/fldeff_misc.c",
            "3F338E9CA99CE1C660B3C58D4188FC385980D32DB8D9B106FBF4846D9C109E37",
            Enumerable.Repeat(instruction,11).ToArray());
        var request=scheduler.ApplyScriptedProgram(execution,"PLAYER",program);
        _berryWatering002=(execution,request.Token);
        return false;
    }
}
