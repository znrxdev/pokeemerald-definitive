namespace Emerald.Core;

[Flags]
public enum InputButtons : ushort
{
    None = 0, A = 1 << 0, B = 1 << 1, Select = 1 << 2, Start = 1 << 3,
    Right = 1 << 4, Left = 1 << 5, Up = 1 << 6, Down = 1 << 7,
}

/// <summary>One immutable input sample, analogous to gMain's held/new key fields.</summary>
public readonly record struct InputSnapshot(InputButtons Held, InputButtons Pressed)
{
    public bool IsHeld(InputButtons button) => (Held & button) != 0;
    public bool WasPressed(InputButtons button) => (Pressed & button) != 0;
}
