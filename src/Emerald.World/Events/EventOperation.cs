namespace Emerald.World;

// Keep the byte values stable across compiled programs and traces.
public enum EventOpCode : byte
{
    LockAll = 0,
    PlayBgm = 1,
    PlaySe = 2,
    PlayFanfare = 3,
    WaitFanfare = 4,
    Special = 5,
    SpecialVar = 6,
    FadeScreen = 7,
    Message = 8,
    CloseMessage = 9,
    SetObjectPosition = 10,
    SetObjectPermanentPosition = 11,
    SetObjectMovementType = 12,
    AddObject = 13,
    RemoveObject = 14,
    SetObjectHidden = 15,
    RemoveItem = 16,
    CheckItem = 17,
    SetMetatile = 18,
    Face = 19,
    FacePlayer = 20,
    ApplyMovement = 21,
    AnimateInPlace = 22,
    MovementDelay = 23,
    Delay = 24,
    WaitMovement = 25,
    WaitMovementAll = 26,
    SetVar = 27,
    CopyVar = 28,
    AddVar = 29,
    SubVar = 30,
    SetFlag = 31,
    ClearFlag = 32,
    GiveItem = 33,
    GrantMoney = 34,
    GrantPokedex = 35,
    ChooseStarter = 36,
    Choice = 37,
    BranchIf = 38,
    BranchIfNot = 39,
    BranchIfFlagSet = 40,
    BranchIfFlagUnset = 41,
    Jump = 42,
    Compare = 43,
    BranchIfComparison = 44,
    Call = 45,
    CallIfComparison = 46,
    CallIfFlagSet = 47,
    CallIfFlagUnset = 48,
    Return = 49,
    StartBattle = 50,
    StartTrainerBattle = 51,
    WaitState = 52,
    Warp = 53,
    WarpSilent = 54,
    WarpToPosition = 55,
    OpenDoor = 56,
    CloseDoor = 57,
    WaitDoorAnimation = 58,
    HidePlayer = 59,
    ShowPlayer = 60,
    ReleaseAll = 61,
    End = 62,
    SetDynamicWarp = 63,
    SetRespawn = 64,
    InitializeBerryTree = 65,
    SetGraphicsVariable = 66,
    SaveBgm = 67,
    FadeDefaultBgm = 68,
    SourceNoOp = 69,
    WaitMessagePrinted = 70,
    WaitMessageButton = 71,
    WaitSe = 72,
    PlayMonCry = 73,
    WaitMonCry = 74,
    AuthoredGiveItem = 75,
    AuthoredHealParty = 76,
    AuthoredMove = 77,
    AuthoredActorVisibility = 78,
    Emote = 79,
    BranchUnless = 80,
    AuthoredRemoveItem = 81,
    AuthoredActorPosition = 82,
    AuthoredTransfer = 83,
    CameraMove = 84,
    CameraFocus = 85,
    CameraRestore = 86,
    AuthoredGivePokemon = 87,
    AuthoredNicknamePokemon = 88,
    AuthoredWildBattle = 89,
    AuthoredChoosePokemon = 90,
    AuthoredPayMoney = 92,
    AuthoredExchangeItem = 91,
    AuthoredDayCare = 93,
    AuthoredTradePokemon = 94,
}

public enum SourceComparisonOperator : byte
{
    LessThan = 0,
    Equal = 1,
    GreaterThan = 2,
    LessThanOrEqual = 3,
    GreaterThanOrEqual = 4,
    NotEqual = 5,
}

public sealed record EventChoiceOption(string Label, int Target);
public sealed record EventChoiceMenu(EventChoiceOption[] Options, int? CancelIndex)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Prompt { get; init; }
}

public sealed record EventItemExchange(ushort OutgoingItem, ushort OutgoingQuantity, ushort IncomingItem, ushort IncomingQuantity);

public readonly record struct EventOperation(EventOpCode Code, string Argument = "", int Value = 0, string Target = "PLAYER", int Value2 = 0, string Argument2 = "")
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Emerald.Content.NativeCondition? Condition { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventChoiceMenu? Menu { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventWildBattlePlan? WildBattle { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventPokemonMenu? PokemonMenu { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventSpeciesBinding? SpeciesBinding { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EventItemExchange? ItemExchange { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Emerald.Content.NativeTradeOffer? TradeOffer { get; init; }
}
