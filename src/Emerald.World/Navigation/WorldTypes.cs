using System.Diagnostics;

namespace Emerald.World;

public enum Facing : byte
{
    Down, Up, Left, Right
}
[DebuggerDisplay("{Map,nq} ({X}, {Y})")]
public readonly record struct MapPosition(string Map, ushort X, ushort Y);
public readonly record struct WarpTransition(
    string SourceMap, ushort SourceX, ushort SourceY,
    string DestinationMap, int DestinationWarpId, ushort DestinationX, ushort DestinationY);

public readonly record struct WorldStateSnapshot(
    string Map, MapPosition Position, Facing Facing,
    IReadOnlyDictionary<string, int> Vars, IReadOnlySet<string> Flags,
    WarpTransition? LastWarp, int WarpCount);

public readonly record struct DynamicObjectSnapshot(string LocalId, string Map, ushort X, ushort Y, bool Visible);
public readonly record struct MetatileOverrideSnapshot(ushort X, ushort Y, string Name, bool Collision);

public enum WorldMovementResult : byte
{
    Moved, Warped, BlockedByBoundary, JumpedLedge, AcroSideHop
}
public enum WorldMovementBlockReason : byte
{
    None, Boundary, Object, Terrain, Elevation, Directional, UnsupportedMetadata, UnsupportedMode, UnsupportedDestination, StoryGate, InvalidCommand
}

public enum SourceCollisionKind : byte
{
    Walkable, Blocked, OutsideMap
}

/// <summary>Source-derived collision facts for one logical world tile. The
/// metatile and packed attribute values are retained for diagnostics so a
/// movement decision can be traced back to Expansion's map.bin.</summary>
public readonly record struct SourceCollisionTile(
    string Map, ushort X, ushort Y, ushort MetatileId,
    byte Collision, byte Elevation, SourceCollisionKind Kind);

public readonly record struct SourceWarp(
    string SourceMap, ushort X, ushort Y, string DestinationMap, int DestinationWarpId, int WarpId);

public readonly record struct SourceConnection(
    string SourceMap, string DestinationMap, Facing Direction, short Offset);


public interface IObjectMovementInvalidation
{
    void InvalidateObject(string objectId);
}
