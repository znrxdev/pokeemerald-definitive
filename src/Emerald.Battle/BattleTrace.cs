using System.Text.Json;
using Emerald.Core;

namespace Emerald.Battle;

public sealed record BattleTracePokemon(
    string Species,
    byte Level,
    ushort Hp,
    ushort MaxHp,
    ushort Attack,
    ushort Defense,
    ushort Speed,
    ushort SpecialAttack,
    ushort SpecialDefense,
    IReadOnlyDictionary<string, byte> Pp,
    string Status,
    IReadOnlyDictionary<string, byte> Stages);

public sealed record BattleTraceAction(
    string Actor,
    string Move,
    bool Executed,
    bool Hit,
    byte? EffectiveAccuracy,
    byte? AccuracyRoll,
    uint? Damage,
    byte? DamageRollPercent,
    double? TypeMultiplier,
    IReadOnlyList<string> OrderedEvents,
    IReadOnlyList<SecondaryEffectResult> SecondaryEffects,
    BattleTraceRandomState? RandomState);

public sealed record BattleTraceRandomState(uint A, uint B, uint C, uint Counter);

public sealed record BattleTurnTrace(
    string Schema,
    string SourceConfig,
    uint Seed,
    BattleTraceRandomState InitialRandomState,
    BattleTracePokemon InitialPlayer,
    BattleTracePokemon InitialOpponent,
    IReadOnlyList<BattleTraceAction> Actions,
    BattleTracePokemon FinalPlayer,
    BattleTracePokemon FinalOpponent,
    string TerminalStatus,
    ushort PlayerHp,
    ushort OpponentHp,
    BattleTraceRandomState FinalRandomState);

/// <summary>
/// Produces one deterministic, complete single-battle turn for C/C# parity.
/// The scenario deliberately uses two legal damaging moves from the active
/// Expansion configuration. Tackle is currently configured as power 40 and
/// accuracy 100, so the trace also protects the no-RNG 100% accuracy path.
/// </summary>
public static class BattleTraceScenario
{
    public const uint DefaultSeed = 0x12345678;

    public static BattleTurnTrace Run(uint seed = DefaultSeed)
    {
        var player = new PersistentPokemon(SpeciesId.Treecko, 20, ExperienceTables.MediumSlow(20), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 65);
        var opponent = new PersistentPokemon(SpeciesId.Zigzagoon, 20, ExperienceTables.MediumFast(20), NatureId.Hardy, IndividualValues.Max, new(0, 0, 0, 0, 0, 0), 53);
        var battle = new BattleState(player, opponent, [MoveId.Tackle], [MoveId.Tackle]);
        var random = new Sfc32Random(seed);
        var initial = random.State;
        var initialPlayer = DescribePokemon(player, battle.PlayerHp, battle.PlayerPp, battle.PlayerStatus, battle.PlayerStages);
        var initialOpponent = DescribePokemon(opponent, battle.OpponentHp, battle.OpponentPp, battle.OpponentStatus, battle.OpponentStages);
        var turn = battle.ResolveTurn(MoveId.Tackle, random);
        var actions = new[]
        {
            DescribeAction("player", turn.Player),
            DescribeAction("opponent", turn.Opponent),
        };
        return new(
            "emerald-battle-turn/v1",
            "pokeemerald-expansion:CalculateBaseDamage+RandomUniform+RandomPercentage; C# BattleState.ResolveTurn",
            seed,
            ToTraceState(initial),
            initialPlayer,
            initialOpponent,
            actions,
            DescribePokemon(battle.Player, battle.PlayerHp, battle.PlayerPp, battle.PlayerStatus, battle.PlayerStages),
            DescribePokemon(battle.Opponent, battle.OpponentHp, battle.OpponentPp, battle.OpponentStatus, battle.OpponentStages),
            battle.Status.ToString(),
            turn.PlayerHp,
            turn.OpponentHp,
            ToTraceState(turn.RandomState));
    }

    public static string RunJson(uint seed = DefaultSeed) => JsonSerializer.Serialize(Run(seed), new JsonSerializerOptions { WriteIndented = false });

    private static BattleTracePokemon DescribePokemon(PersistentPokemon pokemon, ushort hp, IReadOnlyDictionary<MoveId, byte> pp, BattleStatusState status, IReadOnlyDictionary<Stat, byte> stages)
    {
        var stats = pokemon.CalculateStats();
        return new(
            pokemon.Species.ToString(), pokemon.Level, hp, stats.Hp, stats.Attack, stats.Defense, stats.Speed,
            stats.SpecialAttack, stats.SpecialDefense,
            pp.ToDictionary(x => x.Key.ToString(), x => x.Value),
            status.Condition.ToString(),
            stages.ToDictionary(x => x.Key.ToString(), x => x.Value));
    }

    private static BattleTraceAction DescribeAction(string actor, ActionResult result)
    {
        var events = new List<string>();
        if (result.Accuracy is { } accuracy)
        {
            events.Add("accuracy");
            if (accuracy.Hit && result.Damage is not null) events.Add("damage");
            if (result.SecondaryEffects is { Count: > 0 }) events.Add("secondary");
        }
        return new(
            actor,
            result.Move?.ToString() ?? "None",
            result.Executed,
            result.Hit,
            result.Accuracy?.EffectiveAccuracy,
            result.Accuracy?.Roll,
            result.Damage?.Damage,
            result.Damage?.RollPercent,
            result.Damage?.TypeMultiplier,
            events,
            result.SecondaryEffects ?? [],
            result.Damage is { } damage ? ToTraceState(damage.RandomState) : result.Accuracy is { } accuracyState ? ToTraceState(accuracyState.RandomState) : null);
    }

    private static BattleTraceRandomState ToTraceState((uint A, uint B, uint C, uint Counter) state) => new(state.A, state.B, state.C, state.Counter);
}
