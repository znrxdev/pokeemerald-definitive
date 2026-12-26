using System.Text.Json.Serialization;

namespace Emerald.Content;

public enum NativeTrainerBattleType { Single }

public sealed record NativeTrainerDefinition(string Id, string Name, string ClassName, NativeTrainerMember[] Party,
    uint RewardMoney = 0, NativeTrainerBattleType BattleType = NativeTrainerBattleType.Single)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeTrainerContact? MatchCall { get; init; }
}

/// <summary>Una bandera de historia permite aplazar el registro más allá de la victoria.</summary>
public sealed record NativeTrainerContact(string Location, string[] Pages, string? RegistrationFlag = null);

public sealed record NativeTrainerMember(ushort Species, byte Level, ushort[]? Moves = null, ushort? HeldItem = null, ushort? Ability = null);

public sealed record NativeTrainerSight(string Trainer, byte Range, string Defeat, string? Intro = null,
    int? StopAfterBadge = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool RunInteractionAfterVictory = false);
