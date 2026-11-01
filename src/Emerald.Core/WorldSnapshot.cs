namespace Emerald.Core;

public readonly record struct MapPosition(int Group, int Number, int X, int Y);

public sealed record WorldStateSnapshot(
    long Frame,
    MapPosition Position,
    bool InBattle,
    IReadOnlySet<int> EventFlags);
