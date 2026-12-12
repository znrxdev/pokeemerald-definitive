using Emerald.World;

namespace Emerald.Application;

public sealed record MovementReplayStart(string Map, ushort X, ushort Y, Facing Facing);

public sealed record MovementReplayDefinition(
    int TotalTicks, MovementReplayStart Start, EventReplayInput[] Inputs, string Description);

public sealed record MovementReplayFrame(
    TraversalSnapshot World, EventSessionSnapshot Event, IReadOnlyList<ActorSnapshot> Actors,
    IReadOnlyList<TimedMovementPose> Movement, int ProgramCounter);
