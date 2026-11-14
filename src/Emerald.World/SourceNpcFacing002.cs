using Emerald.Core;

namespace Emerald.World;

/// <summary>The six stationary two-direction movement tables in
/// event_object_movement.c. Sprite callback state is deliberately transient.</summary>
public static class SourceNpcFacing002
{
    public static bool IsWander(string type) => type is "MOVEMENT_TYPE_WANDER_AROUND" or
        "MOVEMENT_TYPE_WANDER_UP_AND_DOWN" or "MOVEMENT_TYPE_WANDER_DOWN_AND_UP" or
        "MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT" or "MOVEMENT_TYPE_WANDER_RIGHT_AND_LEFT";
    public static bool IsPair(string type) => type is
        "MOVEMENT_TYPE_FACE_DOWN_AND_UP" or "MOVEMENT_TYPE_FACE_LEFT_AND_RIGHT" or
        "MOVEMENT_TYPE_FACE_UP_AND_LEFT" or "MOVEMENT_TYPE_FACE_UP_AND_RIGHT" or
        "MOVEMENT_TYPE_FACE_DOWN_AND_LEFT" or "MOVEMENT_TYPE_FACE_DOWN_AND_RIGHT";

    public static Facing InitialFacing(string type, Facing fallback = Facing.Down) => type switch
    {
        "MOVEMENT_TYPE_FACE_DOWN" or "MOVEMENT_TYPE_FACE_DOWN_AND_UP" or
        "MOVEMENT_TYPE_FACE_DOWN_AND_LEFT" or "MOVEMENT_TYPE_FACE_DOWN_AND_RIGHT" => Facing.Down,
        "MOVEMENT_TYPE_FACE_UP" or "MOVEMENT_TYPE_FACE_UP_AND_LEFT" or "MOVEMENT_TYPE_FACE_UP_AND_RIGHT" => Facing.Up,
        "MOVEMENT_TYPE_FACE_LEFT" or "MOVEMENT_TYPE_FACE_LEFT_AND_RIGHT" => Facing.Left,
        "MOVEMENT_TYPE_FACE_RIGHT" => Facing.Right,
        _ => fallback
    };

    public static int Delay(string type, ushort draw)
    {
        if (!IsPair(type)) throw new ArgumentException("Not a two-direction source movement.", nameof(type));
        // Axis pairs use Medium; diagonal pairs use Short, not the wander table.
        return type is "MOVEMENT_TYPE_FACE_DOWN_AND_UP" or "MOVEMENT_TYPE_FACE_LEFT_AND_RIGHT"
            ? 32 * (1 + draw % 4) : 32 + 16 * (draw % 4);
    }

    public static Facing Direction(string type, ushort draw) => (type, draw & 1) switch
    {
        ("MOVEMENT_TYPE_LOOK_AROUND" or "MOVEMENT_TYPE_WANDER_AROUND", _) =>
            (draw&3) switch { 0=>Facing.Down,1=>Facing.Up,2=>Facing.Left,_=>Facing.Right },
        ("MOVEMENT_TYPE_WANDER_UP_AND_DOWN" or "MOVEMENT_TYPE_WANDER_DOWN_AND_UP",0)=>Facing.Up,
        ("MOVEMENT_TYPE_WANDER_UP_AND_DOWN" or "MOVEMENT_TYPE_WANDER_DOWN_AND_UP",_)=>Facing.Down,
        ("MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT" or "MOVEMENT_TYPE_WANDER_RIGHT_AND_LEFT",0)=>Facing.Left,
        ("MOVEMENT_TYPE_WANDER_LEFT_AND_RIGHT" or "MOVEMENT_TYPE_WANDER_RIGHT_AND_LEFT",_)=>Facing.Right,
        ("MOVEMENT_TYPE_FACE_DOWN_AND_UP", 0) => Facing.Down,
        ("MOVEMENT_TYPE_FACE_DOWN_AND_UP", _) => Facing.Up,
        ("MOVEMENT_TYPE_FACE_LEFT_AND_RIGHT", 0) => Facing.Left,
        ("MOVEMENT_TYPE_FACE_LEFT_AND_RIGHT", _) => Facing.Right,
        ("MOVEMENT_TYPE_FACE_UP_AND_LEFT" or "MOVEMENT_TYPE_FACE_UP_AND_RIGHT", 0) => Facing.Up,
        ("MOVEMENT_TYPE_FACE_DOWN_AND_LEFT" or "MOVEMENT_TYPE_FACE_DOWN_AND_RIGHT", 0) => Facing.Down,
        ("MOVEMENT_TYPE_FACE_UP_AND_LEFT" or "MOVEMENT_TYPE_FACE_DOWN_AND_LEFT", _) => Facing.Left,
        ("MOVEMENT_TYPE_FACE_UP_AND_RIGHT" or "MOVEMENT_TYPE_FACE_DOWN_AND_RIGHT", _) => Facing.Right,
        _ => throw new ArgumentException("Not a two-direction source movement.", nameof(type))
    };

    // GetLimitedVectorDirection*: vertical wins abs(dx)==abs(dy), then an
    // excluded direction falls back to the other axis and finally the pair.
    public static Facing FollowDirection(string type, int dx, int dy)
    {
        if (!IsPair(type)) throw new ArgumentException("Not a two-direction source movement.", nameof(type));
        if (type == "MOVEMENT_TYPE_FACE_DOWN_AND_UP") return dy < 0 ? Facing.Up : Facing.Down;
        if (type == "MOVEMENT_TYPE_FACE_LEFT_AND_RIGHT") return dx < 0 ? Facing.Left : Facing.Right;
        Facing vertical = type.Contains("_UP_AND_", StringComparison.Ordinal) ? Facing.Up : Facing.Down;
        Facing horizontal = type.EndsWith("_LEFT", StringComparison.Ordinal) ? Facing.Left : Facing.Right;
        Facing byX = dx < 0 ? Facing.Left : Facing.Right, byY = dy < 0 ? Facing.Up : Facing.Down;
        Facing chosen = Math.Abs(dx) > Math.Abs(dy) ? byX : byY;
        if (chosen == vertical || chosen == horizontal) return chosen;
        Facing other = chosen is Facing.Down or Facing.Up ? byX : byY;
        return other == vertical || other == horizontal ? other : vertical;
    }

    // TrySpawnObjectEvents: map coordinates after removing MAP_OFFSET=7.
    // The Application adapter supplies its logical camera focus, not pixels.
    public static bool InView(int x, int y, int focusX, int focusY) =>
        x >= focusX - 9 && x <= focusX + 10 && y >= focusY - 7 && y <= focusY + 9;
}

public sealed partial class NativeNpcState
{
    private bool _facingDelayReady002;
    private int _facingDelay002;

    internal void ResetFacingCallback002()
    {
        _facingDelayReady002=false;_facingDelay002=0;
    }

    public void ResetFacingForRespawn002()
    {
        Facing = OriginalFacing;
        ResetFacingCallback002();
    }

    /// <summary>One source sprite callback, borrowing Application STREAM1.
    /// The caller owns visibility, frozen/held movement and field timing.</summary>
    public bool TickFacing002(ref Sfc32Random random, MapPosition playerDestination, bool playerDashing, int trainerRange)
    {
        if (!SourceNpcFacing002.IsPair(MovementType) || MovementLocked || Definition.Map != playerDestination.Map)
            return false;
        if (!_facingDelayReady002)
        {
            // Step0 -> Step1 -> Step2, whose FALSE postpones Step3 to next tick.
            _facingDelay002 = SourceNpcFacing002.Delay(MovementType, random.Next16());
            _facingDelayReady002 = true;
            return false;
        }
        int dx = playerDestination.X - X, dy = playerDestination.Y - Y;
        bool close = playerDashing && trainerRange > 0 && Math.Abs(dx) <= trainerRange && Math.Abs(dy) <= trainerRange;
        if (--_facingDelay002 > 0 && !close) return false;
        Facing previous = Facing;
        // A nearby running player suppresses the random direction draw only.
        Facing = close ? SourceNpcFacing002.FollowDirection(MovementType, dx, dy)
            : SourceNpcFacing002.Direction(MovementType, random.Next16());
        _facingDelay002 = SourceNpcFacing002.Delay(MovementType, random.Next16());
        return Facing != previous;
    }
}
