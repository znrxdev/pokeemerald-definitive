namespace Emerald.Core;

/// <summary>
/// Primary, persistent status conditions represented by Expansion's status1 field.
/// Volatile conditions remain separate; Toxic poison is represented because
/// Expansion stores its primary flag and escalation counter in status1.
/// </summary>
public enum PrimaryStatusCondition : byte
{
    None = 0,
    Poison = 1,
    Burn = 2,
    Paralysis = 3,
    Sleep = 4,
    Freeze = 5,
    ToxicPoison = 6,
}

/// <summary>
/// Save-facing status value. Toxic escalation and the active sleep countdown are
/// part of the serialized status field; freeze-attempt bookkeeping is battle-local.
/// </summary>
public readonly record struct PersistentStatus(
    PrimaryStatusCondition Condition,
    byte ToxicCounter = 0,
    byte SleepTurns = 0)
{
    public static PersistentStatus Healthy => new(PrimaryStatusCondition.None);
}
