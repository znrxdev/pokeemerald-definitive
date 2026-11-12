using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class WorldEventSession
{
    private const string PailEvent002 = "BerryTree_EventScript_ItemUseWailmerPail";
    private const string NoRegisteredItemEvent002 = "EventScript_SelectWithoutRegisteredItem";
    private const string DadsAdviceEvent002 = "ItemUseOnField_DadsAdvice003";
    private ApplicationGameState? _keyItemState002;
    private (SourceObjectEvent Object, int Plot, BerryTreeState002 Before, BerryTreeState002 Watered)? _preparedPail002;

    private void BindKeyItemUse002(ApplicationGameState? state)
    {
        _keyItemState002 = state;
        if (Menus001 is not { } menu) return;
        menu.PrepareKeyItemUse002 = PrepareKeyItemUse002;
        menu.FinishKeyItemUse002 = FinishKeyItemUse002;
    }

    private EventCommandResult PrepareKeyItemUse002(ItemId item)
    {
        if (IsActive || _preparedPail002 is not null) return Result(false, "KeyItemBusy");
        if (_keyItemState002 is null || _keyItemState002.Inventory.Count(item) == 0)
            return Result(false, "KeyItemNotOwned");
        if (item != ItemId.WailmerPail) return Result(false, "UnsupportedKeyItemFieldUse");
        int x = _world.Position.X + (_world.Facing == Facing.Left ? -1 : _world.Facing == Facing.Right ? 1 : 0);
        int y = _world.Position.Y + (_world.Facing == Facing.Up ? -1 : _world.Facing == Facing.Down ? 1 : 0);
        var actor = _objects.ActiveObjects.FirstOrDefault(o => !o.IsInvisible && o.X == x && o.Y == y);
        var definition = actor is null ? null : _world.Maps.Find(_world.CurrentMap)!.Objects
            .Single(o => o.LocalId == actor.Definition.LocalId);
        if (definition is not null && !TerrainRules.ElevationsMeet(_world.Elevation, definition.Elevation))
            return Result(false, "CannotUseHere");
        if (actor?.Definition.GraphicsId == "OBJ_EVENT_GFX_SUDOWOODO")
            return Result(false, "UnsupportedSudowoodoFieldUse");
        if (!_world.IsFreshNewGame || !_keyItemState002.Inventory.UsesSourcePockets133 ||
            actor is null || actor.Definition.ScriptSymbol != "BerryTreeScript" || definition?.BerryPlotId002 is not { } plot)
            return Result(false, "CannotUseHere");
        var before = _world.BerryPlot002(plot);
        var water = BerryGrowthRules002.Water(before);
        if (!water.Applied) return Result(false, "CannotUseHere");
        // Validate the complete original callback and its messages before
        // TryToWaterBerryTree's pre-callback mutation.
        if (CheckKeyItemProgram002(PailEvent002) is { } unsupported) return unsupported;
        _world.SetBerryPlot002(plot, water.Tree);
        _preparedPail002 = (actor.Definition, plot, before, water.Tree);
        return Result(true, "WailmerPailPrepared");
    }

    private EventCommandResult FinishKeyItemUse002()
    {
        var prepared = _preparedPail002 ?? throw new InvalidOperationException("No prepared field item callback.");
        _preparedPail002 = null;
        var result = Begin(PailEvent002, prepared.Object, "Berry tree");
        if (!result.Accepted)
        {
            if (_world.BerryPlot002(prepared.Plot) == prepared.Watered)
                _world.SetBerryPlot002(prepared.Plot, prepared.Before);
        }
        return result;
    }

    private EventCommandResult? CheckKeyItemProgram002(string id)
    {
        try
        {
            _content.GetExecutable(id, _world);
            return null;
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidDataException)
        {
            _signals.Add(new(_tick, "EventBlocked", id, "", ex.Message));
            return Result(false, "UnsupportedKeyItemCallback: " + ex.Message);
        }
    }

    internal EventCommandResult UseRegisteredKeyItem002(bool busy)
    {
        if (busy || IsActive || Menus001?.IsOpen == true || RequiresNeutralInput)
            return Result(false, "FieldInputBusy");
        if (_keyItemState002 is null) return Result(false, "CampaignKeyItemsUnavailable");
        var item = _keyItemState002.RegisteredKeyItem002;
        if (item is null || item == 0 || _keyItemState002.Inventory.Count(item.Value) == 0)
        {
            // Source checks possession at use time. A legacy unknown is not
            // retroactively assigned ITEM_NONE; only a removed known item is.
            if (CheckKeyItemProgram002(NoRegisteredItemEvent002) is { } unsupported) return unsupported;
            if (item is not null && item != 0) _keyItemState002.RestoreRegisteredKeyItem002((ItemId)0);
            return Begin(NoRegisteredItemEvent002, null, "SELECT");
        }
        var prepared = PrepareKeyItemUse002(item.Value);
        if (!prepared.Accepted)
            return prepared.Reason == "CannotUseHere" ? Begin(DadsAdviceEvent002, null, "Item") : prepared;
        return FinishKeyItemUse002();
    }
}
