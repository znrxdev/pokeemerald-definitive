using Emerald.Core;
using Emerald.World;
using System.Text.Json;

namespace Emerald.Application;

public sealed partial class WorldEventSession
{
    internal Func<bool, bool>? CastOldRod { get; set; }
    internal Func<ItemId, bool>? CanUseBike { get; set; }
    internal Func<ItemId, bool>? ToggleBike { get; set; }
    private ItemId? _preparedBike;
    private bool _preparedCast;
    private bool _preparedItemfinder;
    private const string PailEvent = "BerryTree_EventScript_ItemUseWailmerPail";
    private const string NoRegisteredItemEvent = "EventScript_SelectWithoutRegisteredItem";
    private const string DadsAdviceEvent = "ItemUseOnField_DadsAdvice003";
    private const string ItemfinderEvent = "Field_Itemfinder";
    private ApplicationGameState? _keyItemState;
    private (SourceObjectEvent Object, int Plot, BerryTreeState Before, BerryTreeState Watered)? _preparedPail;

    private void BindKeyItemUse(ApplicationGameState? state)
    {
        _keyItemState = state;
        if (Menus is not { } menu) return;
        menu.PrepareKeyItemUse = PrepareKeyItemUse;
        menu.FinishKeyItemUse = FinishKeyItemUse;
    }

    private EventCommandResult PrepareKeyItemUse(ItemId item)
    {
        if (IsActive || _preparedCast || _preparedItemfinder || _preparedPail is not null || _preparedBike.HasValue) return Result(false, "KeyItemBusy");
        if (_keyItemState is null || _keyItemState.Inventory.Count(item) == 0)
            return Result(false, "KeyItemNotOwned");
        if (TraversalSession.BikeKindOf(item) is not null)
        {
            if (CanUseBike?.Invoke(item) != true) return Result(false, "CannotUseHere");
            _preparedBike = item;
            return Result(true, "BikePrepared");
        }
        if (item == ItemCatalog.ResolveRuntimeId("ITEM_OLD_ROD"))
        {
            _preparedCast = CastOldRod?.Invoke(false) == true;
            return Result(_preparedCast, _preparedCast ? "CastPrepared" : "CannotUseHere");
        }
        if (item == ItemId.DowsingMachine)
        {
            _preparedItemfinder = true;
            return Result(true, "ItemfinderPrepared");
        }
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
        if (!_world.IsFreshNewGame || !_keyItemState.Inventory.UsesSourcePockets ||
            actor is null || actor.Definition.ScriptSymbol != "BerryTreeScript" || definition?.BerryPlotId is not { } plot)
            return Result(false, "CannotUseHere");
        var before = _world.BerryPlot(plot);
        var water = BerryGrowthRules.Water(before);
        if (!water.Applied) return Result(false, "CannotUseHere");
        // Validate the complete original callback and its messages before
        // TryToWaterBerryTree's pre-callback mutation.
        if (CheckKeyItemProgram(PailEvent) is { } unsupported) return unsupported;
        _world.SetBerryPlot(plot, water.Tree);
        _preparedPail = (actor.Definition, plot, before, water.Tree);
        return Result(true, "WailmerPailPrepared");
    }

    private EventCommandResult FinishKeyItemUse()
    {
        if (_preparedItemfinder)
        {
            _preparedItemfinder = false;
            if (_keyItemState?.Inventory.Count(ItemId.DowsingMachine) == 0) return Result(false, "KeyItemNotOwned");
            return UseItemfinder();
        }
        if (_preparedBike is { } bike)
        {
            _preparedBike = null;
            bool toggled = ToggleBike?.Invoke(bike) == true;
            return Result(toggled, toggled ? "BikeToggled" : "CannotUseHere");
        }
        if (_preparedCast)
        {
            _preparedCast = false;
            bool started = CastOldRod?.Invoke(true) == true;
            return Result(started, started ? "FishingEncounter" : "CannotUseHere");
        }
        var prepared = _preparedPail ?? throw new InvalidOperationException("No prepared field item callback.");
        _preparedPail = null;
        var result = Begin(PailEvent, prepared.Object, "Berry tree");
        if (!result.Accepted)
        {
            if (_world.BerryPlot(prepared.Plot) == prepared.Watered)
                _world.SetBerryPlot(prepared.Plot, prepared.Before);
        }
        return result;
    }

    private EventCommandResult UseItemfinder()
    {
        const string id = ItemfinderEvent;
        var origin = _world.Position;
        var target = _world.FindNearbyHiddenItem();
        var steps = new List<EventOperation> { new(EventOpCode.LockAll) };
        string text = "The Itemfinder found nothing nearby.";
        if (target is { } found)
        {
            int dx = found.X - origin.X, dy = found.Y - origin.Y;
            if (dx == 0 && dy == 0)
            {
                // La reacción sobre el objeto gira al jugador en el sitio sin recogerlo.
                Facing[] clockwise = [Facing.Up, Facing.Right, Facing.Down, Facing.Left];
                int start = Array.IndexOf(clockwise, _world.Facing);
                var instructions = Enumerable.Range(1, clockwise.Length)
                    .Select(turn => clockwise[(start + turn) % clockwise.Length])
                    .Select(facing => NativeSourceMovementCompiler.DecodeTimed("walk_in_place_fast_" + facing.ToString().ToLowerInvariant()))
                    .ToArray();
                var movement = new TimedMovementProgram(id, "campaign://itemfinder", new string('0', 64), instructions);
                steps.Add(new(EventOpCode.ApplyMovement, Target: "PLAYER", Argument2: JsonSerializer.Serialize(movement)));
                steps.Add(new(EventOpCode.WaitMovement, Target: "PLAYER"));
                text = "The Itemfinder is reacting right beneath you!";
            }
            else
            {
                Facing direction = Math.Abs(dx) > Math.Abs(dy)
                    ? dx < 0 ? Facing.Left : Facing.Right
                    : dy < 0 ? Facing.Up : Facing.Down;
                steps.Add(new(EventOpCode.Face, direction.ToString()));
                text = "The Itemfinder detected something nearby!";
            }
        }
        _dialogue.FieldNotice = new(1, id, "campaign://itemfinder", 0, new string('0', 64), text, text, []);
        steps.AddRange([new(EventOpCode.Message, id), new(EventOpCode.CloseMessage), new(EventOpCode.ReleaseAll), new(EventOpCode.End)]);
        return Begin(id, null, "Itemfinder", fieldProgram: new(id, "campaign", "campaign://itemfinder", 0, new string('0', 64), steps, []));
    }

    private EventCommandResult? CheckKeyItemProgram(string id)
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

    internal EventCommandResult UseRegisteredKeyItem(bool busy)
    {
        if (busy || IsActive || Menus?.IsOpen == true || RequiresNeutralInput)
            return Result(false, "FieldInputBusy");
        if (_keyItemState is null) return Result(false, "CampaignKeyItemsUnavailable");
        var item = _keyItemState.RegisteredKeyItem;
        if (item is null || item == 0 || _keyItemState.Inventory.Count(item.Value) == 0)
        {
            // Source checks possession at use time. A legacy unknown is not
            // retroactively assigned ITEM_NONE; only a removed known item is.
            if (CheckKeyItemProgram(NoRegisteredItemEvent) is { } unsupported) return unsupported;
            if (item is not null && item != 0) _keyItemState.RestoreRegisteredKeyItem((ItemId)0);
            return Begin(NoRegisteredItemEvent, null, "SELECT");
        }
        var prepared = PrepareKeyItemUse(item.Value);
        if (!prepared.Accepted)
            return prepared.Reason == "CannotUseHere" ? Begin(DadsAdviceEvent, null, "Item") : prepared;
        return FinishKeyItemUse();
    }
}
