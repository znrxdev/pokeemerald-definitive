using Emerald.Core;

namespace Emerald.Battle;

/// <summary>
/// The subset of Expansion trainer AI flags that this migration can reproduce
/// without a native battle context. The numeric values mirror constants/battle_ai.h.
/// </summary>
[Flags]
public enum TrainerAiFlags : ulong
{
    CheckBadMove = 1UL << 0,
    TryToFaint = 1UL << 1,
    ForceSetupFirstTurn = 1UL << 3,
    CheckViability = 1UL << 2,
    PreferHighestDamageMove = 1UL << 22,
    BasicTrainer = CheckBadMove | TryToFaint | CheckViability,
}

public readonly record struct TrainerAiDecision(
    MoveId? Move,
    TrainerAiFlags Flags,
    int Score,
    bool CanFaint,
    string Reason,
    IReadOnlyDictionary<MoveId, int> CandidateScores);

/// <summary>
/// Bounded source-backed projection of Expansion's basic move scoring.
/// It follows the documented CHECK_BAD_MOVE, TRY_TO_FAINT and CHECK_VIABILITY
/// stages for the migrated move/species subset. It is deliberately not claimed
/// to implement the full native AI (items, switching, prediction or RNG policy).
/// </summary>
public sealed partial class SourceBackedTrainerActionPolicy : ITrainerActionPolicy
{
    public TrainerAiFlags Flags { get; }
    public bool EditionUniformBestV1 {get;}
    public bool SourceCheckBadMoveV2 {get;}
    public bool SourceTryToFaintV3 {get;}

    public SourceBackedTrainerActionPolicy(TrainerAiFlags flags = TrainerAiFlags.BasicTrainer,bool editionUniformBestV1=false,bool sourceCheckBadMoveV2=false,bool sourceTryToFaintV3=false)
    {
        if(new[]{editionUniformBestV1,sourceCheckBadMoveV2,sourceTryToFaintV3}.Count(v=>v)>1)throw new ArgumentException("Choose one explicit trainer evaluation contract.");
        Flags = flags;EditionUniformBestV1=editionUniformBestV1;SourceCheckBadMoveV2=sourceCheckBadMoveV2;
        SourceTryToFaintV3=sourceTryToFaintV3;
    }

    public MoveId SelectMove(BattleState battle) => Decide(battle).Move
        ?? throw new InvalidOperationException("Trainer has no usable move.");

    // Only the explicitly versioned policies sample the best candidates.
    // Ordinary scoring and diagnostic previews must not advance the turn stream.
    internal TrainerAiDecision SelectForTurn(BattleState battle, ref Sfc32Random random) =>
        EditionUniformBestV1 || SourceCheckBadMoveV2 || SourceTryToFaintV3
            ? SelectWithOwnedRandom(battle, ref random)
            : Decide(battle);

    private bool UsesUnverifiedSetup(BattleState battle) =>
        (Flags & TrainerAiFlags.ForceSetupFirstTurn) != 0 &&
        battle.OpponentPp.Keys.Any(move => move is not (MoveId.Scratch or MoveId.Growl or MoveId.Ember));

    public TrainerAiDecision Decide(BattleState battle)
    {
        if(SourceCheckBadMoveV2)return DecideSourceBadMove(battle);
        if(SourceTryToFaintV3)return DecideSourceTryToFaint(battle);
        if (UsesUnverifiedSetup(battle))
            throw new NotSupportedException("ForceSetupFirstTurn only verified inert for this source early-Torchic move family.");
        var candidates = new Dictionary<MoveId, int>();
        if(battle.RequiresStruggle(false))return new(MoveId.Struggle,Flags,0,false,"all-pp-exhausted-struggle",candidates);
        foreach (var pair in battle.OpponentPp)
        {
            if (!battle.CanSelectMove(pair.Key,false)) continue;
            var move = MoveCatalog.Get(pair.Key);
            if (move.Category == MoveCategory.Status)
            {
                candidates[pair.Key] = (Flags&TrainerAiFlags.CheckBadMove)!=0?StatusBadMovePenalty(battle,move):0;
                continue;
            }

            // Legacy edition heuristic, retained for its explicit compatibility
            // contract. Unrandomized100% damage is not the native AI median93%.
            var estimate = DamageCalculator.Calculate(
                new DamageInput(battle.Opponent, battle.Player, pair.Key, Randomize: false,CurrentHp:battle.OpponentHp,Burned:battle.OpponentStatus.Condition==PrimaryStatusCondition.Burn,HeldItem:battle.OpponentHeldItem,AttackerStatus:battle.OpponentStatus.Condition,DefenderStatus:battle.PlayerStatus.Condition,DefenderHp:battle.PlayerHp,AttackerPositiveStages:BattleStages.CountPositive(battle.OpponentStages.Values,battle.OpponentAccuracyStages.Values),DefenderPositiveCombatStages:BattleStages.CountPositive(battle.PlayerStages.Values),AttackerSpeed:battle.EffectiveSpeed(false),DefenderSpeed:battle.EffectiveSpeed(true),Rain:battle.RainAffectsBattle,AttackerTypes:battle.OpponentTypes,DefenderTypes:battle.PlayerTypes,DefenderAirborne:battle.PlayerVolatile.ChargedMove==MoveId.Bounce,
                    AttackerPersonality:battle.OpponentPersonality,DefenderPersonality:battle.PlayerPersonality),
                (SourceDirectMoveCatalog.UsesTargetAttack(move.Id)?battle.PlayerStages:battle.OpponentStages)[SourceDirectMoveCatalog.AttackingStat(move)],
                battle.PlayerStages[SourceDirectMoveCatalog.DefendingStat(move)],
                random: new Sfc32Random(0));
            var score = checked((int)Math.Min(9000, estimate.Damage));
            bool blocked = estimate.TypeMultiplier == 0.0 || SourceTargetAbilityRules.Blocks(move,battle.Player.AbilityId);
            bool canFaint = !blocked && estimate.Damage >= battle.PlayerHp;
            if (move.RequiresRecharge && !canFaint)
                score /= 2;
            if (blocked)
                score = -1000;
            else if (estimate.TypeMultiplier > 1.0)
                score += 100;
            if ((Flags & TrainerAiFlags.CheckViability) != 0)
                score += move.Accuracy;
            if (canFaint && (Flags & TrainerAiFlags.TryToFaint) != 0)
                score += 10000;
            candidates[pair.Key] = score;
        }

        // A low utility score is not a command restriction. Native final
        // selection still chooses among scored moves; only CanSelectMove/PP
        // determines legality in this bounded projection.
        var usable = candidates.ToArray();
        if (usable.Length == 0)
            return new(null, Flags, int.MinValue, false, "no-legal-move", candidates);

        // Dictionary insertion order is the move order produced by TrainerPartyFactory.
        var best = usable.OrderByDescending(pair => pair.Value).First();
        var bestCanFaint = best.Value >= 10000;
        return new(best.Key, Flags, best.Value, bestCanFaint,
            bestCanFaint ? "try-to-faint" : best.Value<=-1000?"highest-legal-score":"highest-viable-score", candidates);
    }
}
