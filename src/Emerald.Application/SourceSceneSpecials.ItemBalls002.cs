using System.Globalization;
using System.Text.Json;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

internal sealed partial class SourceSceneSpecials
{
    private sealed record ItemBallBinding002(string Execution, string Map, string LocalId, string Flag,
        ItemId Item, ushort Amount, string Name, string Pocket, NativeObjectRegistry Objects)
    {
        public bool? HasSpace { get; set; }
        public bool Committed { get; set; }
    }
    private ItemBallBinding002? _itemBall002;

    internal void BindItemBall002(string execution, SourceObjectEvent selected, NativeObjectRegistry objects)
    {
        if (_itemBall002 is not null || selected.Map != world.CurrentMap ||
            selected.ScriptSymbol != SourceItemBallLowering002.Entry ||
            selected.GraphicsId != "OBJ_EVENT_GFX_ITEM_BALL" ||
            world.CurrentMap.StartsWith("MAP_BATTLE_PYRAMID",StringComparison.Ordinal) ||
            !state.Inventory.UsesSourcePockets133)
            throw new NotSupportedException("Ordinary source item balls require their original actor, map and source BAG.");
        var definition = world.Maps.Find(selected.Map)?.Objects.SingleOrDefault(o => o.LocalId == selected.LocalId)
            ?? throw new InvalidOperationException("Missing selected item-ball template.");
        if (definition.Flag == "0" || !definition.Flag.StartsWith("FLAG_",StringComparison.Ordinal) ||
            world.HasFlag(definition.Flag) || world.HasRemovedSourceObject(selected.LocalId) ||
            objects.Find(selected.LocalId) is null || world.HasCommittedItem(ItemBallKey002(selected.Map,selected.LocalId)))
            throw new InvalidOperationException("This item ball is absent, already claimed or has no persistent template flag.");
        using var raw = JsonDocument.Parse(definition.RawJson);
        var value = raw.RootElement.GetProperty("trainer_sight_or_berry_tree_id");
        ItemId item;
        if (value.ValueKind == JsonValueKind.Number) item = (ItemId)value.GetUInt16();
        else
        {
            string symbol = value.GetString() ?? throw new InvalidDataException("Missing item-ball identity.");
            if (ushort.TryParse(symbol,NumberStyles.None,CultureInfo.InvariantCulture,out ushort number)) item=(ItemId)number;
            else if (ItemCatalog.TryResolveRuntimeId(symbol,out var runtime)) item=runtime;
            else if (SourceBerryCatalog002.Berries.SingleOrDefault(berry=>berry.ItemSymbol==symbol) is { } berry) item=(ItemId)berry.ItemId;
            else throw new NotSupportedException("Item-ball identity has no reviewed catalog join: "+symbol);
        }
        var details=CampaignItemServices001.Describe(item);
        if (!CampaignItemServices001.CanTransferLooseItem002(item) ||
            details.Pocket is not ("POCKET_ITEMS" or "POCKET_POKE_BALLS" or "POCKET_BERRIES"))
            throw new NotSupportedException("This pickup requires another reviewed pocket or item contract.");
        ushort amount=(ushort)Math.Max(1,(int)definition.MovementRangeX);
        string name=details.Name;
        if (amount>1)
        {
            if (SourceBerryItemCatalog002.TryGet(item,out var berry)) name=berry.Plural;
            else if (item is ItemId.Potion or ItemId.PokeBall or ItemId.GreatBall or ItemId.PremierBall or
                ItemId.SuperPotion or ItemId.Repel or ItemId.ParalyzeHeal || (ushort)item is 43 or 47)
                name+="s"; // reviewed names have no gItemsInfo.pluralName override.
            else throw new NotSupportedException("The source plural item name has not been projected for this quantity.");
        }
        _=state.Inventory.CanAdd(item,amount); // validate projected pocket before locks, text or effects.
        _itemBall002=new(execution,selected.Map,selected.LocalId,definition.Flag,item,amount,name,details.Pocket,objects);
    }

    private static string ItemBallKey002(string map,string localId)=>"item-ball:"+map+":"+localId;
    private ItemBallBinding002 RequireItemBall002(string execution) =>
        _itemBall002 is { } item && item.Execution==execution && item.Map==world.CurrentMap ? item :
            throw new InvalidOperationException("The selected item-ball event no longer owns this continuation.");
    internal void ReleaseItemBall002(string execution)
    { if (_itemBall002?.Execution==execution) _itemBall002=null; }

    private int QueryItemBall002(string execution,string special)
    {
        var item=RequireItemBall002(execution);
        return special switch
        {
            "SourceItemBallId002"=>(ushort)item.Item,
            "SourceItemBallAmount002"=>item.Amount,
            "SourceItemBallPocket002"=>item.Pocket switch { "POCKET_ITEMS"=>1,"POCKET_POKE_BALLS"=>3,_=>5 },
            "SourceItemBallSpace002"=>(item.HasSpace=state.Inventory.CanAdd(item.Item,item.Amount)).Value?1:0,
            _=>throw new NotSupportedException("Unreviewed item-ball query: "+special)
        };
    }

    private void BufferItemBall002(string execution)
    {
        var item=RequireItemBall002(execution);
        if (item.Amount!=1) world.SetTextVariable("STR_VAR_1",item.Amount.ToString(CultureInfo.InvariantCulture));
        world.SetTextVariable("STR_VAR_2",item.Name);
        world.SetTextVariable("STR_VAR_3",item.Pocket switch
        { "POCKET_ITEMS"=>"ITEMS","POCKET_POKE_BALLS"=>"POKé BALLS",_=>"BERRIES" });
    }

    private void CommitItemBall002(string execution)
    {
        var item=RequireItemBall002(execution);
        if (item.Committed) return;
        string key=ItemBallKey002(item.Map,item.LocalId);
        var actor=item.Objects.Find(item.LocalId);
        if (item.HasSpace!=true || actor is null || world.HasFlag(item.Flag) || world.HasCommittedItem(key) ||
            !state.Inventory.CanAdd(item.Item,item.Amount))
            throw new InvalidOperationException("The source pickup changed after its capacity check; nothing was granted.");
        var before=state.Inventory.CaptureCheckpoint104();
        var facing=actor.Facing;
        if (!state.Inventory.TryAdd(item.Item,item.Amount))
            throw new InvalidOperationException("The source BAG changed before pickup commit.");
        if (!item.Objects.RemoveObject(world,item.LocalId))
        {
            state.Inventory.RestoreCheckpointInPlace008(before);
            throw new InvalidOperationException("The selected item actor changed; BAG restored.");
        }
        if (!world.TryCommitItem(key))
        {
            state.Inventory.RestoreCheckpointInPlace008(before);
            world.ClearFlag(item.Flag);
            if (!item.Objects.AddObject(world,item.LocalId)) throw new InvalidOperationException("Cannot restore the conflicting pickup actor.");
            item.Objects.Find(item.LocalId)!.SetFacing(facing);
            throw new InvalidOperationException("Conflicting source pickup claim; actor and BAG restored.");
        }
        world.RemoveSourceObject(item.LocalId);
        item.Committed=true;
    }
}
