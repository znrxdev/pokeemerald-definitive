namespace Emerald.Content;

public static partial class NativeContentValidation
{
    private static void ValidateActorMovement(NativeActorMovement movement, string at, Action<string, string, string> error)
    {
        if (!Enum.IsDefined(movement.Kind))
        {
            error("actor-movement-kind", at, "Choose a supported ambient movement pattern.");
            return;
        }
        if (movement.RangeX is < 0 or > 15 || movement.RangeY is < 0 or > 15)
        {
            error("actor-movement-range", at, "Use a movement range from 0 to 15 tiles on each axis.");
            return;
        }
        bool valid = movement.Kind switch
        {
            NativeActorMovementKind.WanderAround => movement.RangeX > 0 || movement.RangeY > 0,
            NativeActorMovementKind.WanderHorizontal => movement.RangeX > 0,
            NativeActorMovementKind.WanderVertical => movement.RangeY > 0,
            NativeActorMovementKind.WalkSequenceDownRightUpLeft or NativeActorMovementKind.WalkSequenceDownLeftUpRight =>
                movement.RangeX > 0 && movement.RangeY > 0,
            _ => movement.RangeX == 0 && movement.RangeY == 0
        };
        if (!valid)
            error("actor-movement-range", at, "Give a walking pattern room on its movement axes. Facing-only patterns use zero range.");
    }
}
