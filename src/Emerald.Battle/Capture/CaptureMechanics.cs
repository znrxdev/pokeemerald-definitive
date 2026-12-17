using Emerald.Core;

namespace Emerald.Battle;

public readonly record struct CaptureAttempt(
    bool Eligible,
    bool Success,
    bool BallConsumed,
    byte Shakes,
    uint Odds,
    (uint A, uint B, uint C, uint Counter) RandomState,
    string Reason);

public readonly record struct CaptureReferenceResult(
    uint Odds,
    uint ShakeOdds,
    byte Shakes,
    bool Success,
    (uint A, uint B, uint C, uint Counter) RandomState);

/// <summary>
/// Bounded ordinary Poké Ball capture calculation matching the active
/// Expansion path in ComputeCaptureOdds/ComputeBallShakeOdds. The C runtime
/// remains authoritative; this is an independently testable managed contract.
/// </summary>
public static partial class CaptureMechanics
{
    public static CaptureAttempt Attempt(PersistentPokemon wild, ushort currentHp, PersistentStatus status,
        ItemId ball, ref Sfc32Random random, bool consumeBall)
    {
        if (ball == ItemId.MasterBall)
            return new(true, true, consumeBall, 3, uint.MaxValue, random.State, "Master Ball capture succeeded.");
        if (ball != ItemId.PokeBall)
            return new(false, false, false, 0, 0, random.State, "Unsupported capture ball in this bounded slice.");
        var maxHp = wild.CalculateStats().Hp;
        if (currentHp == 0 || currentHp > maxHp)
            return new(false, false, false, 0, 0, random.State, "Wild HP is outside a legal capture state.");

        var catchRate = SpeciesCatalog.Get(wild.Species).CatchRate;
        var reference = Calculate(catchRate, maxHp, currentHp, status.Condition, ref random);
        return new(true, reference.Success, consumeBall, reference.Shakes, reference.Odds, reference.RandomState,
            reference.Success ? "Wild Pokémon captured after three source-equivalent shakes." : "Wild Pokémon broke free.");
    }

    /// <summary>Exposes the arithmetic/RNG contract for comparison with the
    /// independent C reference. The wild-party lifecycle remains in World.</summary>
    public static CaptureReferenceResult Calculate(uint catchRate, ushort maxHp, ushort currentHp,
        PrimaryStatusCondition status, ref Sfc32Random random)
    {
        if (maxHp == 0 || currentHp == 0 || currentHp > maxHp)
            throw new ArgumentOutOfRangeException(nameof(currentHp));
        var odds = (uint)Math.Max(0, ((long)maxHp * 3 - (long)currentHp * 2) * catchRate / (maxHp * 3));
        odds = status switch
        {
            PrimaryStatusCondition.Sleep or PrimaryStatusCondition.Freeze => odds * 25 / 10,
            PrimaryStatusCondition.None => odds,
            _ => odds * 15 / 10,
        };
        if (odds > 255)
            return new(odds, 0, 3, true, random.State);
        if (odds == 0)
            return new(odds, 0, 0, false, random.State);
        var shakeOdds = ComputeBallShakeOdds(odds);
        byte shakes = 0;
        for (; shakes < 3; shakes++)
            if (random.Next16() >= shakeOdds) break;
        return new(odds, shakeOdds, shakes, shakes == 3, random.State);
    }

    private static uint ComputeBallShakeOdds(uint odds)
    {
        var root = IntegerSqrt(16711680u / odds);
        root = IntegerSqrt(root);
        return root == 0 ? uint.MaxValue : 1048560u / root;
    }

    private static uint IntegerSqrt(uint value)
    {
        uint result = 0;
        uint bit = 1u << 30;
        while (bit > value) bit >>= 2;
        while (bit != 0)
        {
            if (value >= result + bit)
            {
                value -= result + bit;
                result = (result >> 1) + bit;
            }
            else result >>= 1;
            bit >>= 2;
        }
        return result;
    }
}
