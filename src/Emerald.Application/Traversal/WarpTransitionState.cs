using Emerald.World;

namespace Emerald.Application;

public sealed record WarpResourceStatus(bool Ready, string Reason)
{
    public static WarpResourceStatus Available { get; } = new(true, "ResourcesReady");
}

public enum FloorDropStage { Collapse, Landing }

public readonly record struct FloorDropAnimation(FloorDropStage Stage, int ElapsedTicks, int DurationTicks);

public sealed record WarpTransitionSnapshot(string Phase, bool InputLocked, bool RequiresNeutralInput,
    long Sequence, string LastResult, ResolvedWorldWarp? Destination);
