namespace Emerald.World;

/// <summary>Explicit stable domain state. No executor, movement token, trace or presentation state.</summary>
public sealed record WorldPersistentState(string Map, ushort X, ushort Y, Facing Facing, byte Elevation,
    string PlayerName, int PlayerGender, Dictionary<string, int> Variables, string[] Flags,
    string[] RewardLedger, string[] ItemLedger, string[] ConsumedItems, string[] ConsumedTriggers,
    string[] RemovedObjects, DynamicObjectSnapshot[] DynamicObjects, MetatileOverrideSnapshot[] Metatiles,
    bool SourceObjectsActive, bool InteriorWarpsEnabled, bool HistoricalRoute101Gate, bool PlayerHidden);

public sealed partial class WorldState
{
    public WorldPersistentState CapturePersistentState() => new(CurrentMap, Position.X, Position.Y, Facing, Elevation,
        PlayerName, PlayerGender, _vars.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(),
        _flags.Order(StringComparer.Ordinal).ToArray(), _committedRewardTransactions.Order(StringComparer.Ordinal).ToArray(),
        _committedItemTransactions.Order(StringComparer.Ordinal).ToArray(), _consumedItemTransactions.Order(StringComparer.Ordinal).ToArray(),
        _consumedSourceTriggers.Order(StringComparer.Ordinal).ToArray(), RemovedSourceObjects.ToArray(), DynamicObjects.ToArray(),
        MetatileOverrides.ToArray(), _sourceObjectsActive, EnableInteriorWarps, EnableHistoricalRoute101Gate, IsPlayerHidden);

    /// <summary>Restore only into an unpublished candidate owned by Application.</summary>
    public void RestorePersistentState(WorldPersistentState state)
    {
        SetPosition(state.Map, state.X, state.Y); Face(state.Facing); Elevation = state.Elevation;
        SetPlayerIdentity(state.PlayerName, state.PlayerGender);
        _vars.Clear(); foreach (var p in state.Variables) _vars.Add(p.Key, p.Value);
        RestoreSet(_flags, state.Flags); RestoreSet(_committedRewardTransactions, state.RewardLedger);
        RestoreSet(_committedItemTransactions, state.ItemLedger); RestoreSet(_consumedItemTransactions, state.ConsumedItems);
        RestoreSet(_consumedSourceTriggers, state.ConsumedTriggers); RestoreSet(_removedSourceObjects, state.RemovedObjects);
        _dynamicObjects.Clear(); _hiddenDynamicObjects.Clear();
        foreach (var actor in state.DynamicObjects) RestoreDynamicObject(actor.LocalId, actor.Map, actor.X, actor.Y, actor.Visible);
        _metatileOverrides.Clear();
        foreach (var tile in state.Metatiles) SetMetatileOverride(tile.X, tile.Y, tile.Name, tile.Collision);
        _sourceObjectsActive = state.SourceObjectsActive; EnableInteriorWarps = state.InteriorWarpsEnabled;
        EnableHistoricalRoute101Gate = state.HistoricalRoute101Gate; IsPlayerHidden = state.PlayerHidden;
    }

    private static void RestoreSet(HashSet<string> target, IEnumerable<string> values)
    { target.Clear(); foreach (string value in values) target.Add(value); }
}
