using Emerald.Core;

namespace Emerald.Battle;

public enum StatusApplicationFailure : byte
{
    None = 0,
    AlreadyAffected,
    TypeImmune,
    AbilityImmune,
    Unsupported,
    ItemImmune,
}

public readonly record struct StatusApplicationResult(
    bool Applied,
    PrimaryStatusCondition Condition,
    StatusApplicationFailure Failure,
    byte SleepTurns);

public readonly record struct StatusTurnResult(
    bool CanAct,
    bool Recovered,
    ushort ResidualDamage,
    PrimaryStatusCondition Condition,
    byte RemainingSleepTurns);

/// <summary>
/// Battle-local state for one battler's primary status. The rules mirror the active
/// Expansion configuration (B_PARALYSIS_SPEED, B_BURN_DAMAGE, B_SLEEP_TURNS and
/// B_FREEZE_TURNS); save-facing status is represented by PersistentStatus while
/// freeze-attempt bookkeeping remains battle-local.
/// </summary>
public sealed class BattleStatusState
{
    public PrimaryStatusCondition Condition { get; private set; }
    public byte SleepTurns { get; private set; }
    public byte ToxicCounter { get; private set; }
    public byte FreezeChecks { get; private set; }

    public PersistentStatus Persistent => new(Condition, ToxicCounter, SleepTurns);

    /// <summary>Native switch data restores poison but not the escalating battle counter.</summary>
    public void RestoreOnEntry002(PersistentStatus persistent)=>Restore(persistent with{ToxicCounter=0});

    public void Restore(PersistentStatus persistent)
    {
        Condition = persistent.Condition;
        ToxicCounter = persistent.Condition == PrimaryStatusCondition.ToxicPoison
            ? (byte)Math.Min(15, (int)persistent.ToxicCounter)
            : (byte)0;
        SleepTurns = persistent.Condition == PrimaryStatusCondition.Sleep ? persistent.SleepTurns : (byte)0;
        FreezeChecks = 0;
    }

    public StatusApplicationResult TryApply(
        PrimaryStatusCondition requested,
        PokemonType primaryType,
        PokemonType? secondaryType = null,
        bool abilityImmune = false,
        Sfc32Random? random = null,
        bool bypassPoisonType = false)
    {
        var rng=random??new Sfc32Random(0);
        return TryApply(requested,primaryType,ref rng,secondaryType,abilityImmune,bypassPoisonType);
    }
    public StatusApplicationResult TryApply(PrimaryStatusCondition requested,PokemonType primaryType,ref Sfc32Random random,PokemonType? secondaryType=null,bool abilityImmune=false,bool bypassPoisonType=false)
    {
        var failure=CheckApplication(requested,primaryType,secondaryType,abilityImmune,bypassPoisonType);
        if(failure!=StatusApplicationFailure.None)return new(false,requested,failure,failure==StatusApplicationFailure.AlreadyAffected?SleepTurns:(byte)0);
        Condition = requested;
        ToxicCounter = 0;
        SleepTurns = requested == PrimaryStatusCondition.Sleep
            ? (byte)(2 + ((3u * random.Next16()) >> 16))
            : (byte)0;
        FreezeChecks = 0;
        return new(true, requested, StatusApplicationFailure.None, SleepTurns);
    }

    /// <summary>Read-only eligibility for source phases that test status before drawing RNG.</summary>
    public StatusApplicationFailure CheckApplication(PrimaryStatusCondition requested,PokemonType primaryType,PokemonType? secondaryType=null,bool abilityImmune=false,bool bypassPoisonType=false)
    {
        if (requested is PrimaryStatusCondition.None)
            return StatusApplicationFailure.Unsupported;
        if(requested is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison)
        {
            // Native poison-specific checks precede generic status eligibility.
            if(Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison)return StatusApplicationFailure.AlreadyAffected;
            if(!bypassPoisonType&&IsTypeImmune(requested,primaryType,secondaryType))return StatusApplicationFailure.TypeImmune;
            if(abilityImmune)return StatusApplicationFailure.AbilityImmune;
            return Condition==PrimaryStatusCondition.None?StatusApplicationFailure.None:StatusApplicationFailure.AlreadyAffected;
        }
        if (Condition is not PrimaryStatusCondition.None)
            return StatusApplicationFailure.AlreadyAffected;
        if (abilityImmune)
            return StatusApplicationFailure.AbilityImmune;
        if (IsTypeImmune(requested, primaryType, secondaryType))
            return StatusApplicationFailure.TypeImmune;
        return StatusApplicationFailure.None;
    }

    public StatusTurnResult ResolveTurnStart(Sfc32Random? random = null)
    {
        var rng = random ?? new Sfc32Random(0);
        return ResolveTurnStart(ref rng);
    }

    public StatusTurnResult ResolveTurnStart(ref Sfc32Random random)
    {
        switch (Condition)
        {
            case PrimaryStatusCondition.Sleep:
                if (SleepTurns == 0)
                {
                    Condition = PrimaryStatusCondition.None;
                    return new(true, true, 0, Condition, 0);
                }
                SleepTurns--;
                if (SleepTurns == 0)
                {
                    Condition = PrimaryStatusCondition.None;
                    return new(true, true, 0, Condition, 0);
                }
                return new(false, false, 0, Condition, SleepTurns);
            case PrimaryStatusCondition.Freeze:
                FreezeChecks++;
                // Verified GEN_LATEST=GEN9: RandomPercentage(20), not Champions25.
                if (((100u * random.Next16()) >> 16) >= 80)
                {
                    Condition = PrimaryStatusCondition.None;
                    return new(true, true, 0, Condition, 0);
                }
                return new(false, false, 0, Condition, 0);
            case PrimaryStatusCondition.Paralysis:
                // Verified GEN9: RandomWeighted(3,1); index1 cancels the action.
                return new(((4u * random.Next16()) >> 16) != 3, false, 0, Condition, 0);
            default:
                return new(true, false, 0, Condition, 0);
        }
    }

    public ushort ProcessEndTurn(ushort maxHp) => ResidualDamage(maxHp);

    public ushort ProcessEndTurnAndAdvance(ushort maxHp)
    {
        var damage = ResidualDamage(maxHp);
        if (Condition == PrimaryStatusCondition.ToxicPoison && ToxicCounter < 15)
            ToxicCounter++;
        return damage;
    }

    public ushort ResidualDamage(ushort maxHp)
    {
        if (maxHp == 0) return 0;
        var divisor = Condition switch
        {
            PrimaryStatusCondition.Poison => 8,
            PrimaryStatusCondition.Burn => 16,
            PrimaryStatusCondition.ToxicPoison => 16,
            _ => 0,
        };
        if (divisor == 0) return 0;
        var baseDamage = Math.Max(1, maxHp / divisor);
        var multiplier = Condition == PrimaryStatusCondition.ToxicPoison ? Math.Min(15, ToxicCounter + 1) : 1;
        return (ushort)Math.Min(ushort.MaxValue, baseDamage * multiplier);
    }

    public static ushort ApplyBurnAttackPenalty(ushort attack) => (ushort)(attack / 2);

    public void Clear()
    {
        Condition = PrimaryStatusCondition.None;
        SleepTurns = 0;
        ToxicCounter = 0;
        FreezeChecks = 0;
    }

    public void ResetBattleCounters() => FreezeChecks = 0;

    private static bool IsTypeImmune(PrimaryStatusCondition status, PokemonType primary, PokemonType? secondary)
    {
        bool Has(PokemonType type) => primary == type || secondary == type;
        return status switch
        {
            PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison => Has(PokemonType.Poison) || Has(PokemonType.Steel),
            PrimaryStatusCondition.Burn => Has(PokemonType.Fire),
            PrimaryStatusCondition.Paralysis => Has(PokemonType.Electric),
            PrimaryStatusCondition.Freeze => Has(PokemonType.Ice),
            _ => false,
        };
    }
}

public static class BattleStatusRules
{
    public static ushort ApplyResidualDamage(PrimaryStatusCondition condition, ushort maxHp)
    {
        var state = new BattleStatusState();
        _ = state.TryApply(condition, PokemonType.Normal);
        return state.ResidualDamage(maxHp);
    }
}
