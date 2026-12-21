using System.Text.Json.Serialization;

namespace Emerald.Content;

public enum NativeTrainerBattleType { Single }

public sealed record NativeTrainerDefinition(string Id, string Name, string ClassName, NativeTrainerMember[] Party,
    uint RewardMoney = 0, NativeTrainerBattleType BattleType = NativeTrainerBattleType.Single);

public sealed record NativeTrainerMember(ushort Species, byte Level, ushort[]? Moves = null, ushort? HeldItem = null, ushort? Ability = null);

public sealed record NativeTrainerSight(string Trainer, byte Range, string Defeat, string? Intro = null,
    int? StopAfterBadge = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RunInteractionAfterVictory = false);
