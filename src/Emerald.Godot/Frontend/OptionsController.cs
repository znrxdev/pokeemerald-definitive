using Emerald.Application;
using Godot;

internal static class OptionsController
{
    public static InputEventKey? Translate(InputEvent input, GameKeyBindings bindings, bool capturing)
    {
        if (input is not InputEventJoypadButton { Pressed: true } button)
            return null;
        if (capturing)
            return button.ButtonIndex == JoyButton.B
                ? new InputEventKey { Pressed = true, PhysicalKeycode = Key.Escape }
                : null;

        GameAction? action = button.ButtonIndex switch
        {
            JoyButton.DpadUp => GameAction.Up,
            JoyButton.DpadDown => GameAction.Down,
            JoyButton.DpadLeft => GameAction.Left,
            JoyButton.DpadRight => GameAction.Right,
            JoyButton.A => GameAction.A,
            JoyButton.B => GameAction.B,
            JoyButton.LeftShoulder => GameAction.Select,
            _ => null
        };

        return action is { } mapped && Enum.TryParse(bindings.KeyFor(mapped), true, out Key key)
            ? new InputEventKey { Pressed = true, PhysicalKeycode = key }
            : null;
    }
}
