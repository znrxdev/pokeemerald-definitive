using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

public sealed record BattleEffectTrace(
    uint Seed,
    byte MudSlapRoll,
    bool MudSlapApplied,
    byte MudSlapAccuracyStage,
    byte WaterfallRoll,
    bool WaterfallApplied,
    bool WaterfallOpponentPrevented,
    bool WaterfallVolatileAfterTurn);

/// <summary>
/// Deterministic component/integrated trace for the two CSHARP-013C effects.
/// The C counterpart consumes the same damage and secondary-effect RNG slots.
/// </summary>
public static class BattleEffectParityScenario
{
    public static IReadOnlyList<uint> Seeds { get; } = [0u, 1u, 6u, 0x1234u, 0xCAFEBABEu];

    public static BattleEffectTrace Run(uint seed)
    {
        var mudBattle = new BattleState(Mon(SpeciesId.Treecko, 50), Mon(SpeciesId.Zigzagoon, 50), [MoveId.MudSlap]);
        mudBattle.UseMove(MoveId.MudSlap, new Sfc32Random(seed));
        var mudEffect = SingleEffect(mudBattle.LastSecondaryEffects, SecondaryEffectKind.AccuracyStage);

        var waterfallBattle = new BattleState(Mon(SpeciesId.Treecko, 50), Mon(SpeciesId.Treecko, 50), [MoveId.Waterfall], [MoveId.Tackle]);
        var turn = waterfallBattle.ResolveTurn(MoveId.Waterfall, new Sfc32Random(seed));
        var waterfallEffect = SingleEffect(turn.Player.SecondaryEffects ?? [], SecondaryEffectKind.Flinch);

        return new(seed, mudEffect.Roll, mudEffect.Applied, mudBattle.OpponentAccuracyStages[AccuracyStat.Accuracy],
            waterfallEffect.Roll, waterfallEffect.Applied, turn.Opponent.PreventedByFlinch, waterfallBattle.OpponentVolatile.Flinched);
    }

    public static string RunJson() => JsonSerializer.Serialize(Seeds.Select(Run));

    private static SecondaryEffectResult SingleEffect(IReadOnlyList<SecondaryEffectResult> effects, SecondaryEffectKind kind)
        => effects.Single(x => x.Kind == kind);

    private static PersistentPokemon Mon(SpeciesId species, byte level) =>
        new(species, level, ExperienceTables.MediumSlow(level), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 65);
}
