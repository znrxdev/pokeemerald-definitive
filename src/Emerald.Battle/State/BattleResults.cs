using Emerald.Core;

namespace Emerald.Battle;

public enum BattleStatus : byte
{
    AwaitingAction, ResolvingTurn, Won, Lost, Ran, Draw, OpponentFled, Captured, Interrupted
}
public readonly record struct ActionResult(
    bool Executed,
    bool Hit,
    MoveId? Move,
    DamageResult? Damage,
    AccuracyResult? Accuracy,
    StatusApplicationResult? StatusEffect = null,
    IReadOnlyList<SecondaryEffectResult>? SecondaryEffects = null,
    bool PreventedByFlinch = false,
    CriticalHitResult? Critical = null,
    ushort RecoilHp = 0,
    ushort DrainHealHp = 0,
    ushort DrainDamageHp = 0,
    bool TauntApplied = false,
    bool PreventedByTaunt = false,
    bool DisableApplied = false,
    bool TormentApplied = false,
    bool PreventedByDisable = false,
    bool EncoreApplied = false,
    IReadOnlyList<PrimaryStatTarget>? PrimaryStatTargets = null,
    IReadOnlyList<SpreadDamageTarget>? SpreadTargets = null,
    DamageSurvival? Survival = null,
    MoveRecoil? MoveRecoil = null,
    bool ThawedUser = false,
    IReadOnlyList<int>? ThawedTargets = null,
    CrashDamage? Crash = null,
    IReadOnlyList<SpreadEffectTarget>? SpreadEffects = null,
    IReadOnlyList<StatItemEvent>? StatItems = null,
    HazardPlacement? Hazard = null,
    IReadOnlyList<HazardRemoval>? RemovedHazards = null,
    IReadOnlyList<ContactReaction>? ContactReactions = null,
    IReadOnlyList<SynchronizeReaction>? SynchronizeReactions = null,
    MoveRecovery? Recovery = null,
    FixedStrikes? FixedStrikes = null,
    StrikeCount? StrikeCount = null,
    MoveEndStat? MoveEndStats = null,
    IReadOnlyList<HitStatReaction>? HitStats = null,
    Protection? Protection = null,
    bool BlockedByProtection = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<TargetAbilityBlock>? TargetAbilities = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<HpItemEvent>? HpItems = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool PreventedByConfusion = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] ushort ConfusionDamage = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? AquaRingStarted = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MoveId? BindingRemoved = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RolloutAction? Rollout = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? RainStarted = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] StockpileEffect? Stockpile = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? SoakApplied = null,
    [property: System.Text.Json.Serialization.JsonPropertyName("TwoTurn002")]
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TwoTurnAction? TwoTurn=null,
    [property: System.Text.Json.Serialization.JsonPropertyName("AvoidedAirborne002")]
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool AvoidedAirborne=false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public KnockoutAbilityBoost? KnockoutBoost
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BideAction? Bide
    {
        get; init;
    }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PursuitInterception? SwitchInterception
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Recharged
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool LoafedAround
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? YawnStarted
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoEffect
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PrimaryStatusTarget>? PrimaryStatusTargets
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? ResetStageTargets
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FailedHpRequirement
    {
        get; init;
    }
}
public readonly record struct TurnResult(ActionResult Player, ActionResult Opponent, BattleStatus Status, ushort PlayerHp, ushort OpponentHp, (uint A, uint B, uint C, uint Counter) RandomState)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("PlayerItem002")]
    public PlayerBagItem? PlayerItem
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<MoveRecovery>? AquaRingRecovery
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BindingTurn>? BindingResiduals
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RainEndTurn? RainEndTurn
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("EndTurnAbilities106")]
    public IReadOnlyList<EndTurnAbility>? EndTurnAbilities
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? YawnSleepTargets
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("PlayerActionOrder003")]
    public IReadOnlyList<bool>? PlayerActionOrder
    {
        get; init;
    }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BattleFormChange? PlayerFormChange
    {
        get; init;
    }
}
