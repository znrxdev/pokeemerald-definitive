namespace Emerald.Content;

public sealed record SetActorPositionAction(string Actor, [property: System.Text.Json.Serialization.JsonRequired] NativePoint Position, NativeFacing? Facing = null) : NativeAction
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool AtDoor { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectedMap { get; init; }
    public const int MaxConnectedDepth = 7;

    public static bool IsInConnectedStrip(int width, int height, NativePoint position)
    {
        bool acrossX = position.X < 0 || position.X >= width;
        bool acrossY = position.Y < 0 || position.Y >= height;
        return acrossX != acrossY &&
            position.X >= -MaxConnectedDepth && position.X < width + MaxConnectedDepth &&
            position.Y >= -MaxConnectedDepth && position.Y < height + MaxConnectedDepth;
    }
}
public sealed record DoorAction([property: System.Text.Json.Serialization.JsonRequired] NativePoint At, [property: System.Text.Json.Serialization.JsonRequired] bool Open) : NativeAction;
public sealed record FadeScreenAction([property: System.Text.Json.Serialization.JsonRequired] bool Out) : NativeAction;
public sealed record CampaignWarpAction(string Map, [property: System.Text.Json.Serialization.JsonRequired] NativePoint Position) : NativeAction;
public sealed record WarpAction(string Map, [property: System.Text.Json.Serialization.JsonRequired] NativePoint Position, NativeFacing Facing, NativeAction[] Arrival) : NativeAction;

public sealed record CameraMoveAction(NativePoint Position, int DurationTicks = 30) : NativeAction
{
    public const int MaxDurationTicks = 3600;

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SubjectGraphics { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ConnectedMap { get; init; }
}

public sealed record CameraFocusAction(string Actor, int DurationTicks = 30, bool Follow = false) : NativeAction;
public sealed record CameraRestoreAction : NativeAction;
