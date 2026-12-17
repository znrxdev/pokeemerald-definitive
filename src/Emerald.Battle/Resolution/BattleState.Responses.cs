using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    /// <summary>Resolves the opponent's action after a voluntary switch. The switch itself consumes the player's action.</summary>
    public TurnResult ResolveSwitchTurn(Sfc32Random random)
    {
        return ResolveSwitchTurn(ref random);
    }

    public TurnResult ResolveSwitchTurn(ref Sfc32Random random)
        => ResolveOpponentResponse(PrepareOpponentMove(), ref random);

    public MoveId PrepareOpponentMove(MoveId? selected = null, PartyPokemon? incomingPlayer = null)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Battle is not awaiting an action.");
        var move = selected ?? DefaultOpponentMove();
        if (incomingPlayer is not null)
            PreflightIncoming((0, CreateBattleParticipant(0, incomingPlayer)));
        ValidateSelectedMove(move, false, move == MoveId.Pursuit ? null : incomingPlayer);
        return move;
    }

    /// <summary>One response to a player's non-move action; items, switching and failed escape share this turn boundary.</summary>
    public TurnResult ResolveOpponentResponse(MoveId opponentMove, ref Sfc32Random random)
        => ResolveSingleActionResponse(opponentMove, false, ref random);

    public MoveId PreparePlayerResponse(MoveId move, PartyPokemon incomingOpponent)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Battle is not awaiting an action.");
        var incoming = CreateBattleParticipant(1, incomingOpponent);
        PreflightIncoming((1, incoming));
        if (move == MoveId.Pursuit)
        {
            ValidateSelectedMove(move, true);
            return move;
        }
        var outgoing = _participants[1];
        _participants[1] = incoming;
        try
        {
            ValidateSelectedMove(move, true);
        }
        finally { _participants[1] = outgoing; }
        return move;
    }

    public TurnResult ResolvePlayerResponse(MoveId playerMove, ref Sfc32Random random)
        => ResolveSingleActionResponse(playerMove, true, ref random);

    private TurnResult ResolveSingleActionResponse(MoveId move, bool player, ref Sfc32Random random)
    {
        if (!PrepareSingleActionResponse(move, player, ref random))
            return new(new(false, false, null, null, null), new(false, false, null, null, null), Status, PlayerHp, OpponentHp, random.State);
        return ExecuteSingleActionResponse(move, player, ref random);
    }

    private bool PrepareSingleActionResponse(MoveId move, bool player, ref Sfc32Random random)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Battle is not awaiting an action.");
        ValidateSelectedMove(move, player);
        foreach (var participant in _participants)
            _ = SourceTurnOrderRules.Parameter(participant.HeldItem);
        ResolveEntryEvents(ref random);
        if (Status != BattleStatus.AwaitingAction)
            return false;
        _actionEpoch++;
        CurrentTurnTieIndex = _nextTieIndex ?? ActionOrderResolver.DrawTieIndex(ref random);
        _nextTieIndex = null;
        int actor = player ? 0 : 1;
        LastOrderPreparation = Array.AsReadOnly(new[] { SourceTurnOrderRules.Prepare(actor, _participants[actor].Pokemon.AbilityId, _participants[actor].HeldItem, move, ref random) });
        return true;
    }

    private TurnResult ExecuteSingleActionResponse(MoveId move, bool player, ref Sfc32Random random)
    {
        // Using an item, failing to flee or throwing a ball uses the other battler's action without an attack.
        _participants[player ? 1 : 0].Volatile.FuryCutterHits = 0;
        Status = BattleStatus.ResolvingTurn;
        var response = Execute(move, player, ref random, targetHasActed: true);
        return FinishSingleActionResponse(response, player, ref random);
    }

    private TurnResult FinishSingleActionResponse(ActionResult response, bool player, ref Sfc32Random random)
    {
        IReadOnlyList<MoveRecovery>? aquaRingRecovery = null;
        IReadOnlyList<BindingTurn>? bindingResiduals = null;
        RainEndTurn? rainEndTurn = null;
        IReadOnlyList<EndTurnAbility>? endTurnAbilities = null;
        IReadOnlyList<int>? yawnSleep = null;
        if (Status == BattleStatus.ResolvingTurn)
        {
            _nextTieIndex = ActionOrderResolver.DrawTieIndex(ref random);
            aquaRingRecovery = ApplyEndTurnResiduals(ref random, out bindingResiduals, out rainEndTurn, out endTurnAbilities, out yawnSleep);
            Status = CurrentHpOutcome();
        }
        if (Status == BattleStatus.Won && !DeferVictoryRewards)
            FinalizeVictory();
        var skipped = new ActionResult(false, false, null, null, null);
        return new(player ? response : skipped, player ? skipped : response, Status, PlayerHp, OpponentHp, random.State)
        {
            PlayerActionOrder = Array.AsReadOnly(new[] { player }),
            AquaRingRecovery = aquaRingRecovery,
            BindingResiduals = bindingResiduals,
            RainEndTurn = rainEndTurn,
            EndTurnAbilities = endTurnAbilities,
            YawnSleepTargets = yawnSleep
        };
    }

    /// <summary>Applies a battle-item recovery to the active opponent without
    /// changing its persistent identity. TrainerSession owns the source item
    /// consumption and calls this only at the production end-of-turn boundary.</summary>
    public ushort RestoreOpponentHp(ushort amount)
    {
        RequireSingles();
        if (Status is BattleStatus.Won or BattleStatus.Lost || OpponentHp == 0 || amount == 0)
            return 0;
        var before = OpponentHp;
        OpponentHp = (ushort)Math.Min(Opponent.CalculateStats().Hp, OpponentHp + amount);
        return (ushort)(OpponentHp - before);
    }

    public void ApplyPlayerRecovery(ushort hp, PersistentStatus status)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction || PlayerHp == 0 || hp == 0 || hp > Player.CalculateStats().Hp)
            throw new InvalidOperationException("Active recovery is not legal in this battle state.");
        PlayerHp = hp;
        PlayerStatus.Restore(status);
    }
    public void ApplyPlayerPpRecovery(IReadOnlyList<MoveState> moves)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction || moves.Count != PlayerMoves.Count || moves.Where((m, i) => m.MoveId != (int)PlayerMoves[i] || m.CurrentPp < PlayerPp[PlayerMoves[i]] || m.CurrentPp > m.MaxPp).Any())
            throw new InvalidOperationException("PP recovery must preserve the active move slots and capacity.");
        foreach (var move in moves)
            PlayerPp[(MoveId)move.MoveId] = move.CurrentPp;
    }
}
