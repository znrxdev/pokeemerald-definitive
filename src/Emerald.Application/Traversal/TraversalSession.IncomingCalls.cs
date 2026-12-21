using System.Text.Json;
using Emerald.World;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    // The threshold represents a queued call. World variables already survive
    // save/Continue, so there is no second queue or new save shape to reconcile.
    private sealed record IncomingCall(string EventId, string RequiredFlag, string ReceivedFlag,
        string StepVariable, int OutdoorSteps);

    private readonly Dictionary<string, long> _incomingCallAttempts = new(StringComparer.Ordinal);

    private static readonly IncomingCall[] IncomingCalls =
    [
        new("RustboroCity_Gym_EventScript_RegisterRoxanne", "FLAG_BADGE02_GET",
            "FLAG_ENABLE_ROXANNE_MATCH_CALL", "VAR_ROXANNE_CALL_STEP_COUNTER", 250)
    ];

    private bool IsOutdoorCallLocation()
    {
        using var header = JsonDocument.Parse(Catalogue.Find(_world.CurrentMap)!.OriginalHeaderJson);
        return header.RootElement.TryGetProperty("map_type", out var type) && type.GetString() is
            "MAP_TYPE_TOWN" or "MAP_TYPE_CITY" or "MAP_TYPE_ROUTE" or "MAP_TYPE_OCEAN_ROUTE";
    }

    private bool CanQueueIncomingCall(WorldEventSession events, IncomingCall call)
        => _world.HasFlag("FLAG_HAS_MATCH_CALL") && _world.HasFlag(call.RequiredFlag) &&
            !_world.HasFlag(call.ReceivedFlag) && events.HasFieldProgram(call.EventId);

    private void RecordIncomingCallStep()
    {
        if (Events is not { } events)
            return;
        foreach (var call in IncomingCalls)
        {
            int steps = Math.Clamp(_world.GetVar(call.StepVariable), 0, call.OutdoorSteps);
            if (steps < call.OutdoorSteps && CanQueueIncomingCall(events, call) && IsOutdoorCallLocation())
                _world.SetVar(call.StepVariable, steps + 1);
        }
    }

    private bool TryDeliverIncomingCall()
    {
        if (FieldInputBlocked() || Events is not { IsActive: false, RequiresNeutralInput: false } events)
            return false;
        foreach (var call in IncomingCalls)
        {
            if (_incomingCallAttempts.GetValueOrDefault(call.EventId, -1) == _step ||
                _world.GetVar(call.StepVariable) < call.OutdoorSteps ||
                !CanQueueIncomingCall(events, call) || !IsOutdoorCallLocation())
                continue;
            // A missing or aborted continuation stays queued. Retry after the
            // next player step or reload rather than taking input every tick.
            _incomingCallAttempts[call.EventId] = _step;
            return events.RunMapCallback(_world.CurrentMap, call.EventId).Accepted;
        }
        return false;
    }
}
