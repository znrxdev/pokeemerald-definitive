namespace Emerald.Content;

public sealed record SetActorPositionAction(string Actor, [property: System.Text.Json.Serialization.JsonRequired] NativePoint Position, NativeFacing? Facing = null) : NativeAction
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool AtDoor { get; init; }
}
public sealed record DoorAction([property: System.Text.Json.Serialization.JsonRequired] NativePoint At, [property: System.Text.Json.Serialization.JsonRequired] bool Open) : NativeAction;
public sealed record FadeScreenAction([property: System.Text.Json.Serialization.JsonRequired] bool Out) : NativeAction;
public sealed record WarpAction(string Map, [property: System.Text.Json.Serialization.JsonRequired] NativePoint Position, NativeFacing Facing, NativeAction[] Arrival) : NativeAction;
