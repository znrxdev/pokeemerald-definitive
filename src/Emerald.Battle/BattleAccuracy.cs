using Emerald.Core;

namespace Emerald.Battle;

public readonly record struct AccuracyResult(byte EffectiveAccuracy, byte Roll, bool Hit, (uint A, uint B, uint C, uint Counter) RandomState);

/// <summary>Subset of GetTotalAccuracy/RandomPercentage used by the migrated single-target battle path.</summary>
public static class AccuracyCalculator
{
    public static byte Effective(byte baseAccuracy, sbyte accuracyStage = 0, sbyte evasionStage = 0,
        int targetAccuracyPercent = 100, bool compoundEyes = false)
    {
        if(targetAccuracyPercent is <0 or >100)throw new ArgumentOutOfRangeException(nameof(targetAccuracyPercent));
        var stage = Math.Clamp(accuracyStage - evasionStage, -6, 6);
        var numerator = stage >= 0 ? 3 + stage : 3;
        var denominator = stage >= 0 ? 3 : 3 - stage;
        int staged = baseAccuracy * numerator / denominator;
        if (compoundEyes) staged = staged * 130 / 100;
        return (byte)Math.Clamp(staged * targetAccuracyPercent / 100, 0, 100);
    }

    public static AccuracyResult Roll(MoveData move, ref Sfc32Random random, sbyte accuracyStage = 0,
        sbyte evasionStage = 0, int targetAccuracyPercent = 100, bool compoundEyes = false)
    {
        if(move.Accuracy==0)return new(100,0,true,random.State);
        var effective = Effective(move.Accuracy, accuracyStage, evasionStage, targetAccuracyPercent, compoundEyes);
        // Expansion's RandomPercentage uses weights [failure, success]. A
        // 0/100% result is deterministic and does not consume RNG.
        if (effective == 0) return new(effective, 0, false, random.State);
        if (effective >= 100) return new(effective, 0, true, random.State);
        var roll = (byte)((100u * random.Next16()) >> 16);
        return new(effective, roll, roll >= 100 - effective, random.State);
    }
}
