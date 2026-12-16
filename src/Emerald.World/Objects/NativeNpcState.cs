namespace Emerald.World;

public sealed partial class NativeNpcState
{
    // Object-event runtime bit, reset by the original map/object lifetime.
    // Kept independently of an executor so successive held actions agree.
    internal bool LandingEffectDisabled {get;set;}

    private static readonly Facing[] WanderCycle = [Facing.Right, Facing.Left, Facing.Down, Facing.Up];
    private int _cycleIndex;
    public SourceObjectEvent Definition { get; }
    public string MovementType { get; private set; }
    public ushort X { get; private set; }
    public ushort Y { get; private set; }
    public Facing Facing { get; private set; }
    public bool MovementLocked { get; private set; }
    public bool IsInvisible {get;private set;}
    public void SetInvisible(bool invisible)=>IsInvisible=invisible;
    public int AcceptedMoves { get; private set; }
    public NativeNpcState(SourceObjectEvent definition)
    {
        Definition = definition;
        MovementType = definition.MovementType;
        X = definition.X; Y = definition.Y; Facing = definition.Facing;
    }
    public void SetMovementLocked(bool locked)
    {
        // Clearing held movement resets the source sprite callback; freezeall
        // instead pauses it at the Application event-owner boundary.
        if (MovementLocked && !locked) ResetFacingCallback();
        MovementLocked = locked;
    }
    public void SetFacing(Facing direction) => Facing = direction;
    // MovementAction_FaceOriginalDirection indexes the current movement type,
    // including setobjectmovementtype changes made by a map/event callback.
    public Facing OriginalFacing => Definition.IsAuthored && MovementType == Definition.MovementType ? Definition.Facing : MovementType switch
    {
        "MOVEMENT_TYPE_FACE_UP" => Facing.Up,
        "MOVEMENT_TYPE_FACE_DOWN" or "MOVEMENT_TYPE_LOOK_AROUND" or "MOVEMENT_TYPE_WANDER_AROUND" => Facing.Down,
        "MOVEMENT_TYPE_FACE_LEFT" => Facing.Left,
        "MOVEMENT_TYPE_FACE_RIGHT" => Facing.Right,
        _ => SourceNpcFacing.InitialFacing(MovementType, Definition.Facing)
    };
    public void SetPosition(ushort x, ushort y) { X = x; Y = y; }
    public void SetMovementType(string movementType)
    {
        if (!IsSupportedMovementType(movementType)) throw new ArgumentException($"Unsupported movement type '{movementType}'.", nameof(movementType));
        MovementType = movementType;
        ResetFacingCallback();
        Facing = movementType switch
        {
            "MOVEMENT_TYPE_FACE_UP" => Facing.Up,
            "MOVEMENT_TYPE_FACE_DOWN" => Facing.Down,
            "MOVEMENT_TYPE_FACE_LEFT" => Facing.Left,
            "MOVEMENT_TYPE_FACE_RIGHT" => Facing.Right,
            _ => SourceNpcFacing.InitialFacing(movementType, Facing)
        };
    }
    public static bool IsSupportedMovementType(string movementType)
        => movementType is "MOVEMENT_TYPE_FACE_UP" or "MOVEMENT_TYPE_FACE_DOWN" or "MOVEMENT_TYPE_FACE_LEFT" or "MOVEMENT_TYPE_FACE_RIGHT"
            or "MOVEMENT_TYPE_WANDER_AROUND" or "MOVEMENT_TYPE_LOOK_AROUND" or "MOVEMENT_TYPE_INVISIBLE"
            || SourceNpcFacing.HasFacingCallback(movementType) || SourceNpcFacing.IsWander(movementType)
            || SourceNpcFacing.IsWalkSequence(movementType);
    public bool TryMove(WorldState world, Facing direction)
    {
        if (MovementLocked || world.CurrentMap != Definition.Map) return false;
        var (_, nx, ny) = ((MapFramePoint)Position).Offset(direction);
        if (!world.CanMoveObject(Definition.Map, X, Y, nx, ny, direction)) return false;
        Facing = direction;
        X = (ushort)nx; Y = (ushort)ny;
        world.SetDynamicObjectPosition($"{Definition.Map}:{Definition.LocalId}", Definition.Map, X, Y);
        return true;
    }
    public bool Tick(WorldState world, MapPosition? playerFrom = null, ushort? ambientDirection = null)
    {
        if (MovementLocked || !SourceNpcFacing.IsWander(MovementType) &&
            MovementType != "MOVEMENT_TYPE_LOOK_AROUND" && !SourceNpcFacing.IsWalkSequence(MovementType)) return false;
        Facing direction = AmbientDirection(ambientDirection);
        Facing = direction;
        if(MovementType=="MOVEMENT_TYPE_LOOK_AROUND")return false;
        var (_, nx, ny) = ((MapFramePoint)Position).Offset(direction);
        var minX = Definition.X - Definition.MovementRangeX;
        var maxX = Definition.X + Definition.MovementRangeX;
        var minY = Definition.Y - Definition.MovementRangeY;
        var maxY = Definition.Y + Definition.MovementRangeY;
        if (nx < minX || nx > maxX || ny < minY || ny > maxY || nx < 0 || ny < 0 ||
            (nx, ny) == (world.Position.X, world.Position.Y) ||
            (playerFrom is {} from && (nx, ny) == (from.X, from.Y)) ||
            world.IsDynamicObjectBlocked(Definition.Map,(ushort)nx,(ushort)ny) ||
            !TryMove(world,direction)) return false;
        AcceptedMoves++;
        return true;
    }

    private Facing AmbientDirection(ushort? draw)
    {
        if (SourceNpcFacing.IsWalkSequence(MovementType))
        {
            bool rightFirst = MovementType == "MOVEMENT_TYPE_WALK_SEQUENCE_DOWN_RIGHT_UP_LEFT";
            if (_cycleIndex == 3 && X == Definition.X && Y == Definition.Y) _cycleIndex = 0;
            if (_cycleIndex == 0 && Y >= Definition.Y + Definition.MovementRangeY) _cycleIndex = 1;
            int corner = Definition.X + (rightFirst ? Definition.MovementRangeX : -Definition.MovementRangeX);
            if (_cycleIndex == 1 && X == corner) _cycleIndex = 2;
            if (_cycleIndex == 2 && Y == Definition.Y) _cycleIndex = 3;
            return _cycleIndex switch
            {
                0 => Facing.Down,
                1 => rightFirst ? Facing.Right : Facing.Left,
                2 => Facing.Up,
                _ => rightFirst ? Facing.Left : Facing.Right
            };
        }
        if (draw is { } randomPick)
        {
            // The native North/South table begins with South.
            if (MovementType == "MOVEMENT_TYPE_WANDER_DOWN_AND_UP")
                return (randomPick & 1) == 0 ? Facing.Down : Facing.Up;
            return SourceNpcFacing.Direction(MovementType, randomPick);
        }
        // Preserve the existing deterministic legacy wandering cadence.
        return MovementType == "MOVEMENT_TYPE_WANDER_AROUND"
            ? WanderCycle[_cycleIndex++ % WanderCycle.Length]
            : SourceNpcFacing.Direction(MovementType, unchecked((ushort)_cycleIndex++));
    }
    public MapPosition Position => new(Definition.Map, X, Y);
}
