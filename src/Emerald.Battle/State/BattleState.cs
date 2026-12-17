using Emerald.Core;

namespace Emerald.Battle;

public sealed partial class BattleState
{
    private int? _nextTieIndex;
    private long _actionEpoch;
    private bool _effortAwarded;
    private readonly BattleCriticalOptions _criticalOptions;
    public int? CurrentTurnTieIndex
    {
        get; private set;
    }
    public int? NextTurnTieIndex => _nextTieIndex;
    public IReadOnlyList<OrderPreparation> LastOrderPreparation { get; private set; } = [];
    /// <summary>Source FIRST_TURN_EVENTS_GET_DATA prepares the initial tie
    /// order before controllers choose moves. Subsequent turns already retain
    /// their next tie index from the shared end-of-turn boundary.</summary>
    public int PrepareInitialActionOrder(ref Sfc32Random random)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction || CurrentTurnTieIndex is not null || RequiresEntryEvents)
            throw new InvalidOperationException("Initial order preparation requires settled entries before the first action.");
        return _nextTieIndex ??= ActionOrderResolver.DrawTieIndex(ref random);
    }
    private readonly BattleParticipant[] _participants;
    private int _attackerIndex, _defenderIndex = 1;
    private BattleParticipant Acting => _participants[_attackerIndex];
    private BattleParticipant Target => _participants[_defenderIndex];
    public bool IsDoubleBattle => _participants.Length == 4;
    public PersistentPokemon Player => Acting.Pokemon;
    public PersistentPokemon Opponent => Target.Pokemon;
    public bool PlayerAirborne => Acting.Volatile.ChargedMove == MoveId.Bounce;
    public bool OpponentAirborne => Target.Volatile.ChargedMove == MoveId.Bounce;
    public IReadOnlyList<PokemonType> PlayerTypes => Acting.Types;
    public IReadOnlyList<PokemonType> OpponentTypes => Target.Types;
    internal PersistentPokemon OwnedPlayer => Acting.OwnedPokemon;
    internal PersistentPokemon OwnedOpponent => Target.OwnedPokemon;
    public ItemId? PlayerHeldItem
    {
        get => Acting.HeldItem; private set => Acting.HeldItem = value;
    }
    public ItemId? OpponentHeldItem
    {
        get => Target.HeldItem; private set => Target.HeldItem = value;
    }
    public ushort PlayerHp
    {
        get => Acting.Hp; private set => Acting.Hp = value;
    }
    public ushort OpponentHp
    {
        get => Target.Hp; private set => Target.Hp = value;
    }
    internal uint PlayerPersonality => Acting.Personality;
    internal uint OpponentPersonality => Target.Personality;
    public Dictionary<MoveId, byte> PlayerPp => Acting.Pp;
    public Dictionary<MoveId, byte> OpponentPp => Target.Pp;
    public IReadOnlyList<MoveId> PlayerMoves => _playerMoves;
    public IReadOnlyList<MoveId> PlayerActionMoves => RequiredMove(true) is { } locked ? [locked]
        : RequiresStruggle(true) ? [MoveId.Struggle] : _playerMoves;
    public MoveId? RequiredMove(bool player) => RequiredMove(player ? Acting : Target);

    private static MoveId? RequiredMove(BattleParticipant participant)
    {
        if (participant.Hp == 0)
            return null;
        if (participant.Volatile.Bide is not null)
            return MoveId.Bide;
        return participant.Volatile.RechargeMove ?? participant.Volatile.ChargedMove
            ?? (participant.Volatile.RolloutHits != 0 ? MoveId.Rollout : null);
    }

    public bool CanSelectMove(MoveId move, bool player)
        => RequiredMove(player) is { } required ? move == required
          : (player ? PlayerPp : OpponentPp).TryGetValue(move, out var pp) && pp > 0
          && (player ? PlayerVolatile : OpponentVolatile).DisabledMove != move
          && ((player ? PlayerVolatile : OpponentVolatile).EncoredMove is not { } encore || encore == move)
          && !((player ? PlayerVolatile : OpponentVolatile).Tormented && (player ? PlayerVolatile : OpponentVolatile).LastMove == move)
          && !((player ? PlayerVolatile : OpponentVolatile).TauntTurns > 0 && MoveCatalog.Get(move).Category == MoveCategory.Status);
    public bool RequiresStruggle(bool player) => !(player ? PlayerPp : OpponentPp).Keys.Any(m => CanSelectMove(m, player));
    public MoveLearningSession? MoveLearning
    {
        get; private set;
    }
    public BattleStatus Status { get; private set; } = BattleStatus.AwaitingAction;
    public Dictionary<Stat, byte> PlayerStages => Acting.Stages;
    public Dictionary<Stat, byte> OpponentStages => Target.Stages;
    public Dictionary<AccuracyStat, byte> PlayerAccuracyStages => Acting.AccuracyStages;
    public Dictionary<AccuracyStat, byte> OpponentAccuracyStages => Target.AccuracyStages;
    public BattleStatusState PlayerStatus => Acting.Status;
    public BattleStatusState OpponentStatus => Target.Status;
    public BattleVolatileState PlayerVolatile => Acting.Volatile;
    public BattleVolatileState OpponentVolatile => Target.Volatile;
    public PersistentStatus PlayerPersistentStatus => PlayerStatus.Persistent;
    public PersistentStatus OpponentPersistentStatus => OpponentStatus.Persistent;
    public uint ExperienceGained
    {
        get; private set;
    }
    public bool LevelUpOccurred
    {
        get; private set;
    }
    public string LastMessage { get; private set; } = "Awaiting action";
    public bool DeferVictoryRewards
    {
        get;
    }
    // Read-only team availability from the existing party owner. Standalone
    // BattleState has no reserves; a faint can end the battle immediately.
    internal Func<bool, bool>? ReserveAvailable
    {
        get; set;
    }
    public bool CurrentOpponentRewarded
    {
        get; private set;
    }
    public StatusApplicationResult? LastStatusEffect
    {
        get; private set;
    }
    public IReadOnlyList<SecondaryEffectResult> LastSecondaryEffects { get; private set; } = [];
    private List<MoveId> _playerMoves => Acting.Moves;
    private readonly IReadOnlyList<LevelUpMove>? _levelUpLearnset;

    public BattleState(PersistentPokemon player, PersistentPokemon opponent, IEnumerable<MoveId> moves, IEnumerable<MoveId>? opponentMoves = null, IEnumerable<LevelUpMove>? levelUpLearnset = null, bool deferVictoryRewards = false, BattleCriticalOptions? criticalOptions = null)
    {
        _criticalOptions = criticalOptions ?? new();
        static PartyPokemon Member(PersistentPokemon pokemon, IEnumerable<MoveId> source)
        {
            var moves = source.Distinct().Select(m => new MoveState((int)m, MoveCatalog.Get(m).Pp, MoveCatalog.Get(m).Pp));
            return PartyPokemon.Create(0, pokemon, moves);
        }
        _participants = [new(Member(player, moves)), new(Member(opponent, opponentMoves ?? [MoveId.Tackle]))];
        _pendingEntries.UnionWith([0, 1]);
        _levelUpLearnset = levelUpLearnset?.ToArray();
        DeferVictoryRewards = deferVictoryRewards;
    }

    /// <summary>Compatibility single-action adapter. Uses the same validation, cancelers and PP boundary as ResolveTurn.</summary>
    public DamageResult UseMove(MoveId move, Sfc32Random? random = null)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Battle is not awaiting an action.");
        ValidateSelectedMove(move, true);
        var rng = random ?? new Sfc32Random(0);
        ResolveEntryEvents(ref rng);
        if (Status != BattleStatus.AwaitingAction)
            return new(0, 100, false, 1, rng.State);
        _actionEpoch++;
        Status = BattleStatus.ResolvingTurn;
        var action = Execute(move, true, ref rng, false);
        if (Status == BattleStatus.ResolvingTurn)
        {
            ApplyEndTurnResiduals(ref rng, out _, out _, out _, out _);
            Status = CurrentHpOutcome();
        }
        if (Status == BattleStatus.Won && !DeferVictoryRewards)
            FinalizeVictory();
        // The legacy adapter exposes total actual HP loss for a multistrike;
        // ResolveTurn retains every individual roll in FixedStrikes.Strikes.
        return action.Damage is { } damage ? damage with
        {
            RandomState = rng.State
        }
            : new((uint)(action.FixedStrikes?.HpDamage ?? 0), 100, action.FixedStrikes?.Strikes.Any(h => h.Result.Critical?.IsCritical == true) ?? false, 1, rng.State);
    }
    private void ValidateSelectedMove(MoveId move, bool player, PartyPokemon? incomingPlayer = null)
    {
        if (incomingPlayer is not null)
        {
            // Every shared preflight must inspect the proposed target, not only
            // the final semantic guard. No domain state, logs or RNG commit.
            var outgoing = _participants[0];
            _participants[0] = CreateBattleParticipant(0, incomingPlayer);
            try
            {
                ValidateSelectedMove(move, player);
            }
            finally { _participants[0] = outgoing; }
            return;
        }
        if (move == MoveId.Struggle)
        {
            if (!RequiresStruggle(player))
                throw new InvalidOperationException("Struggle is only available when all move PP are exhausted.");
        }
        else if (!CanSelectMove(move, player))
            throw new InvalidOperationException("Move unavailable, restricted or out of PP.");
        if (!HasPrimaryHandler(move))
            throw new NotSupportedException("Primary effect requires a source-complete handler: " + move);
        PreflightHpItems(_participants);
        PreflightHazardMove(player ? 0 : 1, move);
        PreflightContact(move);
        PreflightPrimaryStatus(move);
        PreflightAccuracyContext(_participants);
        PreflightRecovery(player ? 0 : 1, move);
        PreflightFixedStrikes(player ? 0 : 1, move);
        PreflightProtection(move);
        PreflightNonlethal(player ? 0 : 1, move);
        PreflightRecoil(player ? 0 : 1, move);
        if (move != MoveId.Bide)
            PreflightPower(player ? 0 : 1, move);
        ValidateHpDrainTurn(player ? 0 : 1, move);
        PreflightConditionalPower(player ? 0 : 1, move);
        PreflightWeightPower(player ? 0 : 1, move);
        var semanticParticipants = (BattleParticipant[])_participants.Clone();
        PreflightSemanticMove(player ? 0 : 1, move, player ? 1 : 0, semanticParticipants);
        if (RequiredMove(player) is null && move != MoveId.Struggle && (player ? PlayerVolatile : OpponentVolatile).EncoredMove is { } forced)
            PreflightSemanticMove(player ? 0 : 1, forced, player ? 1 : 0, semanticParticipants);
        _ = BattleSourceRules.Priority(move);
        _ = SourceCriticalRules.Move(move);
    }
    private void PreflightEncoreSemantic(MoveId playerMove, MoveId opponentMove)
    {
        // A faster Encore can replace the chosen action after order preparation.
        // Validate that legal alternative before either participant commits.
        void Check(int actor, MoveId chosen, MoveId other)
        {
            var p = _participants[actor];
            if (RequiredMove(actor == 0) is null && chosen != MoveId.Struggle && other == MoveId.Encore && p.Volatile.EncoredMove is null
                && p.Volatile.LastMove is { } last && !SourcePpRules.EncoreBanned(last)
                && p.Pp.TryGetValue(last, out var pp) && pp > 0)
                PreflightSemanticMove(actor, last, actor ^ 1);
        }
        Check(0, playerMove, opponentMove);
        Check(1, opponentMove, playerMove);
    }
    /// <summary>Executable primary boundary only; this does not certify secondary effects, abilities or source parity.</summary>
    public static bool HasPrimaryHandler(MoveId move)
    {
        if (!MoveCatalog.TryGet(move, out var data))
            return false;
        if (move == MoveId.Bide)
            return true;
        if (data.Category == MoveCategory.Status && data.Effect is null && data.SecondaryEffects is null && move is not (MoveId.Taunt or MoveId.Disable or MoveId.Torment or MoveId.Encore or MoveId.FocusEnergy or MoveId.AquaRing or MoveId.RainDance or MoveId.Stockpile or MoveId.Swallow or MoveId.Soak or MoveId.HelpingHand or MoveId.Haze or MoveId.Yawn or MoveId.Splash) && !IsEntryHazardMove(move) && !SourceDirectMoveCatalog.IsHpRecovery(move) && !SourceProtectionRules.Contains(move))
            return false;
        return move is not (MoveId.SelfDestruct or MoveId.Rage);
    }
    /// <summary>Resolves one legal single battle turn. Wild policy chooses its first damaging move; this is not full trainer AI.</summary>
    public TurnResult ResolveTurn(MoveId playerMove, Sfc32Random random, MoveId? selectedOpponentMove = null)
    {
        return ResolveTurn(playerMove, ref random, selectedOpponentMove);
    }

    /// <summary>Resolves a turn while preserving the caller-owned SFC32 stream.
    /// World sessions use this boundary so rendering or a later turn cannot
    /// silently restart the battle RNG from a copied value.</summary>
    public TurnResult ResolveTurn(MoveId playerMove, ref Sfc32Random random, MoveId? selectedOpponentMove = null,
        BattleFormRule? playerForm = null)
        => ResolveTurn(playerMove, ref random, selectedOpponentMove, playerForm, reportRejectedAction: false);

    internal TurnResult ResolveTurn(MoveId playerMove, ref Sfc32Random random, MoveId? selectedOpponentMove,
        BattleFormRule? playerForm, bool reportRejectedAction)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Battle is not awaiting an action.");
        var opponentMove = selectedOpponentMove ?? DefaultOpponentMove();
        PreparedBattleForm? preparedForm;
        try
        {
            preparedForm = PrepareSinglesTurn(playerMove, opponentMove, playerForm);
        }
        catch (NotSupportedException exception) when (reportRejectedAction)
        {
            throw new BattleMoveRejectedException(exception);
        }
        ResolveEntryEvents(ref random);
        if (Status != BattleStatus.AwaitingAction)
            return new(new(false, false, null, null, null), new(false, false, null, null, null), Status, PlayerHp, OpponentHp, random.State);
        var formChange = preparedForm is not null ? CommitBattleForm(preparedForm) : null;
        _actionEpoch++;
        CurrentTurnTieIndex = _nextTieIndex ?? ActionOrderResolver.DrawTieIndex(ref random);
        _nextTieIndex = null;
        LastOrderPreparation = Array.AsReadOnly(new[]{
            SourceTurnOrderRules.Prepare(0,Player.AbilityId,PlayerHeldItem,playerMove,ref random),
            SourceTurnOrderRules.Prepare(1,Opponent.AbilityId,OpponentHeldItem,opponentMove,ref random)});
        var playerSpeed = EffectiveSpeed(true);
        var opponentSpeed = EffectiveSpeed(false);
        bool playerFirst = ActionOrderResolver.PlayerFirst(BattleSourceRules.Priority(playerMove), BattleSourceRules.Priority(opponentMove), playerSpeed, opponentSpeed, CurrentTurnTieIndex.Value, playerQuick: LastOrderPreparation[0].Quick, opponentQuick: LastOrderPreparation[1].Quick);
        Status = BattleStatus.ResolvingTurn;
        var first = playerFirst ? Execute(playerMove, true, ref random, false) : Execute(opponentMove, false, ref random, false);
        var second = Status is BattleStatus.Won or BattleStatus.Lost or BattleStatus.Draw
            ? new ActionResult(false, false, null, null, null)
            : (playerFirst ? Execute(opponentMove, false, ref random, true) : Execute(playerMove, true, ref random, true));
        var playerResult = playerFirst ? first : second;
        var opponentResult = playerFirst ? second : first;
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
        return new(playerResult, opponentResult, Status, PlayerHp, OpponentHp, random.State)
        {
            PlayerActionOrder = Array.AsReadOnly(new[] { playerFirst, !playerFirst }),
            AquaRingRecovery = aquaRingRecovery,
            BindingResiduals = bindingResiduals,
            RainEndTurn = rainEndTurn,
            EndTurnAbilities = endTurnAbilities,
            PlayerFormChange = formChange,
            YawnSleepTargets = yawnSleep
        };
    }

    private MoveId DefaultOpponentMove()
    {
        if (RequiresStruggle(false))
            return MoveId.Struggle;
        return OpponentPp.Where(x => CanSelectMove(x.Key, false)).OrderBy(x => MoveCatalog.Get(x.Key).Category == MoveCategory.Status).First().Key;
    }

    private BattleStatus CurrentHpOutcome() => IsDoubleBattle ? DoublesHpOutcome() : PlayerHp == 0 && OpponentHp == 0 ? BattleStatus.Draw
        : OpponentHp == 0 ? BattleStatus.Won : PlayerHp == 0 ? BattleStatus.Lost : BattleStatus.AwaitingAction;
}
