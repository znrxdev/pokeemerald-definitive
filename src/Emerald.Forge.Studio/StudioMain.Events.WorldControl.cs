using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private NativeMap EventMap
    {
        get
        {
            var map = ActiveMap!;
            var actions = _eventDraft;
            foreach (var branch in _eventBranches)
            {
                var action = actions[branch.Action];
                if (branch.Kind == EventBranchKind.Arrival && action is WarpAction transfer &&
                    _source!.Project.Maps.FirstOrDefault(item => item.Id == transfer.Map) is { } destination)
                    map = destination;
                actions = ForgeWorkspace.EventBranchActions(action, branch.Kind, branch.OptionId) ?? [];
            }
            return map;
        }
    }

    private static NativePoint FirstDoorTile(NativeMap map)
    {
        int index = Array.IndexOf(map.Terrain, NativeTerrain.Portal);
        return index >= 0 ? new(index % map.Width, index / map.Width) : map.Spawn;
    }

    private WarpAction NewTransfer()
    {
        var target = _source!.Project.Maps.FirstOrDefault(map => map.Id != EventMap.Id);
        return new(target?.Id ?? "", target?.Spawn ?? default, NativeFacing.Up, []);
    }

    private void EventPosition(NativePoint position, Action<NativePoint> edit)
    {
        var point = position;
        EventNumber("X", checked((ushort)position.X), 0, x => { point = point with { X = x }; edit(point); }, 255);
        EventNumber("Y", checked((ushort)position.Y), 0, y => { point = point with { Y = y }; edit(point); }, 255);
    }

    private void BuildPositionEditor(int index, SetActorPositionAction position)
    {
        var actor = EventActorPicker(position.Actor, "PlacementActor");
        actor.ItemSelected += selected => UpdateEventAction<SetActorPositionAction>(index,
            action => action with { Actor = actor.GetItemText((int)selected) });
        AddField(_eventProperties, "Actor", actor);
        if (EventMap.CampaignBase is not null)
            EventBoolean("At open doorway", position.AtDoor,
                enabled => UpdateEventAction<SetActorPositionAction>(index, action => action with { AtDoor = enabled }));
        EventPosition(position.Position, at => UpdateEventAction<SetActorPositionAction>(index, action => action with { Position = at }));
        (NativeFacing? Value, string Label)[] facings =
            [(null, Tr("Keep facing")), .. Enum.GetValues<NativeFacing>().Select(facing => ((NativeFacing?)facing, Tr(facing.ToString())))];
        EventChoice("Facing", facings, position.Facing,
            facing => UpdateEventAction<SetActorPositionAction>(index, action => action with { Facing = facing }));
    }

    private void BuildTransferEditor(int index, WarpAction transfer)
    {
        var maps = _source!.Project.Maps.Where(map => map.Id != EventMap.Id).ToArray();
        EventChoice("Destination", maps.Select(map => (map.Id, map.Name)).ToArray(), transfer.Map, mapId =>
        {
            var map = maps.Single(item => item.Id == mapId);
            UpdateEventAction<WarpAction>(index, action => action with { Map = mapId, Position = map.Spawn });
            ShowEventActionForm(index);
        });
        EventPosition(transfer.Position, at => UpdateEventAction<WarpAction>(index, action => action with { Position = at }));
        EventChoice("Facing", Enum.GetValues<NativeFacing>().Select(facing => (facing, Tr(facing.ToString()))).ToArray(),
            transfer.Facing, facing => UpdateEventAction<WarpAction>(index, action => action with { Facing = facing }));
        AddEventBranches(index, EventBranchKind.Arrival);
    }
}
