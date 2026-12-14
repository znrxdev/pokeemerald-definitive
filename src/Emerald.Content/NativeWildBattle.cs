namespace Emerald.Content;

public sealed record WildBattleAction(ushort Species, byte Level, bool AllowEscape = true, bool AllowCapture = false,
    NativeAction[]? OnWin = null, NativeAction[]? OnLoss = null, NativeAction[]? OnEscape = null,
    NativeAction[]? OnCapture = null) : NativeAction;
