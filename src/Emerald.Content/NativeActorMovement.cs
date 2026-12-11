namespace Emerald.Content;

public enum NativeActorMovementKind
{
    Stationary,
    LookAround,
    FaceDownAndUp,
    FaceLeftAndRight,
    FaceUpAndLeft,
    FaceUpAndRight,
    FaceDownAndLeft,
    FaceDownAndRight,
    FaceDownLeftAndRight,
    FaceDownUpAndRight,
    RotateClockwise,
    RotateCounterclockwise,
    WanderAround,
    WanderHorizontal,
    WanderVertical,
    WalkSequenceDownRightUpLeft,
    WalkSequenceDownLeftUpRight
}

public sealed record NativeActorMovement(NativeActorMovementKind Kind, int RangeX = 0, int RangeY = 0);
