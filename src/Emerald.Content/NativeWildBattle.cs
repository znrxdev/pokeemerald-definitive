namespace Emerald.Content;

public sealed record WildBattleAction(ushort Species, byte Level, bool AllowEscape = true, bool AllowCapture = false,
    NativeAction[]? OnWin = null, NativeAction[]? OnLoss = null, NativeAction[]? OnEscape = null,
    NativeAction[]? OnCapture = null, NativeAction[]? OnOpponentFlee = null,
    bool AllowBag = true, bool AllowPartySwitch = true, bool FleeOnLowPlayerHp = false, bool FirstBattle = false) : NativeAction;
