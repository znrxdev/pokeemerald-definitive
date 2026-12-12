namespace Emerald.Application;

public sealed record EventReplayInput(int Tick, string Key, bool Pressed);

public sealed record EventReplayDefinition(int TotalTicks, EventReplayInput[] Inputs, string Description);

public sealed record EventReplayFrame(TraversalSnapshot World, EventSessionSnapshot Event);
