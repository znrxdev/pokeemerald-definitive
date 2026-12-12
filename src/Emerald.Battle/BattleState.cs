using Emerald.Core;

namespace Emerald.Battle;

public enum BattleStatus : byte { AwaitingAction, ResolvingTurn, Won, Lost, Ran, Draw, OpponentFled, Captured, Interrupted }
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
    IReadOnlyList<PrimaryStatTarget067>? PrimaryStatTargets = null,
    IReadOnlyList<SpreadDamageTarget067>? SpreadTargets = null,
    DamageSurvival067? Survival = null,
    MoveRecoil067? MoveRecoil = null,
    bool ThawedUser = false,
    IReadOnlyList<int>? ThawedTargets = null,
    CrashDamage067? Crash = null,
    IReadOnlyList<SpreadEffectTarget067>? SpreadEffects = null,
    IReadOnlyList<StatItemEvent067>? StatItems = null,
    HazardPlacement067? Hazard = null,
    IReadOnlyList<HazardRemoval067>? RemovedHazards = null,
    IReadOnlyList<ContactReaction067>? ContactReactions = null,
    IReadOnlyList<SynchronizeReaction067>? SynchronizeReactions = null,
    MoveRecovery067? Recovery = null,
    FixedStrikes067? FixedStrikes = null,
    StrikeCount067? StrikeCount = null,
    MoveEndStat067? MoveEndStats = null,
    IReadOnlyList<HitStatReaction067>? HitStats = null,
    Protection067? Protection = null,
    bool BlockedByProtection = false,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<TargetAbilityBlock067>? TargetAbilities = null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<HpItemEvent097>? HpItems = null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool PreventedByConfusion=false,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] ushort ConfusionDamage=0,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? AquaRingStarted=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MoveId? BindingRemoved=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RolloutAction067? Rollout=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? RainStarted=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] StockpileEffect067? Stockpile=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? SoakApplied=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TwoTurnAction002? TwoTurn002=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool AvoidedAirborne002=false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public KnockoutAbilityBoost? KnockoutBoost { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BideAction? Bide { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PursuitInterception? SwitchInterception { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Recharged { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool LoafedAround { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? YawnStarted { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoEffect { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PrimaryStatusTarget067>? PrimaryStatusTargets { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? ResetStageTargets { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FailedHpRequirement { get; init; }
}
public readonly record struct TurnResult(ActionResult Player, ActionResult Opponent, BattleStatus Status, ushort PlayerHp, ushort OpponentHp, (uint A, uint B, uint C, uint Counter) RandomState)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PlayerBagItem002? PlayerItem002 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<MoveRecovery067>? AquaRingRecovery { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<BindingTurn067>? BindingResiduals { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public RainEndTurn067? RainEndTurn { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<EndTurnAbility106>? EndTurnAbilities106 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? YawnSleepTargets { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<bool>? PlayerActionOrder003 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public BattleFormChange? PlayerFormChange { get; init; }
}

public sealed partial class BattleState
{
    private int? _nextTieIndex;
    private long _actionEpoch;
    private bool _effortAwarded;
    private readonly BattleCriticalOptions _criticalOptions;
    public int? CurrentTurnTieIndex { get; private set; }
    public int? NextTurnTieIndex=>_nextTieIndex;
    public IReadOnlyList<OrderPreparation067> LastOrderPreparation {get;private set;}=[];
    /// <summary>Source FIRST_TURN_EVENTS_GET_DATA prepares the initial tie
    /// order before controllers choose moves. Subsequent turns already retain
    /// their next tie index from the shared end-of-turn boundary.</summary>
    public int PrepareInitialActionOrder002(ref Sfc32Random random)
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction||CurrentTurnTieIndex is not null||RequiresEntryEvents067)
            throw new InvalidOperationException("Initial order preparation requires settled entries before the first action.");
        return _nextTieIndex??=ActionOrderResolver.DrawTieIndex(ref random);
    }
    private readonly BattleParticipant067[] _participants;
    private int _attackerIndex,_defenderIndex=1;
    private BattleParticipant067 Acting=>_participants[_attackerIndex];
    private BattleParticipant067 Target=>_participants[_defenderIndex];
    public bool IsDoubleBattle=>_participants.Length==4;
    public PersistentPokemon Player => Acting.Pokemon;
    public PersistentPokemon Opponent => Target.Pokemon;
    public bool PlayerAirborne002 => Acting.Volatile.ChargedMove == MoveId.Bounce;
    public bool OpponentAirborne002 => Target.Volatile.ChargedMove == MoveId.Bounce;
    public IReadOnlyList<PokemonType> PlayerTypes => Acting.Types;
    public IReadOnlyList<PokemonType> OpponentTypes => Target.Types;
    internal PersistentPokemon OwnedPlayer => Acting.OwnedPokemon;
    internal PersistentPokemon OwnedOpponent => Target.OwnedPokemon;
    public ItemId? PlayerHeldItem {get=>Acting.HeldItem;private set=>Acting.HeldItem=value;}
    public ItemId? OpponentHeldItem {get=>Target.HeldItem;private set=>Target.HeldItem=value;}
    public ushort PlayerHp {get=>Acting.Hp;private set=>Acting.Hp=value;}
    public ushort OpponentHp {get=>Target.Hp;private set=>Target.Hp=value;}
    internal uint PlayerPersonality => Acting.Personality;
    internal uint OpponentPersonality => Target.Personality;
    public Dictionary<MoveId,byte> PlayerPp=>Acting.Pp;
    public Dictionary<MoveId,byte> OpponentPp=>Target.Pp;
    public IReadOnlyList<MoveId> PlayerMoves => _playerMoves;
    public IReadOnlyList<MoveId> PlayerActionMoves => RequiredMove(true) is { } locked ? [locked]
        : RequiresStruggle(true) ? [MoveId.Struggle] : _playerMoves;
    public MoveId? RequiredMove(bool player) => RequiredMove(player ? Acting : Target);

    private static MoveId? RequiredMove(BattleParticipant067 participant)
    {
        if (participant.Hp == 0) return null;
        if (participant.Volatile.Bide is not null) return MoveId.Bide;
        return participant.Volatile.RechargeMove ?? participant.Volatile.ChargedMove
            ?? (participant.Volatile.RolloutHits != 0 ? MoveId.Rollout : null);
    }

    public bool CanSelectMove(MoveId move,bool player)
        => RequiredMove(player) is { } required ? move == required
          : (player?PlayerPp:OpponentPp).TryGetValue(move,out var pp)&&pp>0
          &&(player?PlayerVolatile:OpponentVolatile).DisabledMove!=move
          &&((player?PlayerVolatile:OpponentVolatile).EncoredMove is not {} encore||encore==move)
          &&!((player?PlayerVolatile:OpponentVolatile).Tormented&&(player?PlayerVolatile:OpponentVolatile).LastMove==move)
          &&!((player?PlayerVolatile:OpponentVolatile).TauntTurns>0&&MoveCatalog.Get(move).Category==MoveCategory.Status);
    public bool RequiresStruggle(bool player) => !(player ? PlayerPp : OpponentPp).Keys.Any(m=>CanSelectMove(m,player));
    public MoveLearningSession? MoveLearning { get; private set; }
    public BattleStatus Status { get; private set; } = BattleStatus.AwaitingAction;
    public Dictionary<Stat,byte> PlayerStages=>Acting.Stages;
    public Dictionary<Stat,byte> OpponentStages=>Target.Stages;
    public Dictionary<AccuracyStat,byte> PlayerAccuracyStages=>Acting.AccuracyStages;
    public Dictionary<AccuracyStat,byte> OpponentAccuracyStages=>Target.AccuracyStages;
    public BattleStatusState PlayerStatus=>Acting.Status;
    public BattleStatusState OpponentStatus=>Target.Status;
    public BattleVolatileState PlayerVolatile=>Acting.Volatile;
    public BattleVolatileState OpponentVolatile=>Target.Volatile;
    public PersistentStatus PlayerPersistentStatus => PlayerStatus.Persistent;
    public PersistentStatus OpponentPersistentStatus => OpponentStatus.Persistent;
    public uint ExperienceGained { get; private set; }
    public bool LevelUpOccurred { get; private set; }
    public string LastMessage { get; private set; } = "Awaiting action";
    public bool DeferVictoryRewards { get; }
    // Read-only team availability from the existing party owner. Standalone
    // BattleState has no reserves; a faint can end the battle immediately.
    internal Func<bool,bool>? ReserveAvailable002 {get;set;}
    public bool CurrentOpponentRewarded { get; private set; }
    public StatusApplicationResult? LastStatusEffect { get; private set; }
    public IReadOnlyList<SecondaryEffectResult> LastSecondaryEffects { get; private set; } = [];
    private List<MoveId> _playerMoves=>Acting.Moves;
    private readonly IReadOnlyList<LevelUpMove>? _levelUpLearnset;

    public BattleState(PersistentPokemon player, PersistentPokemon opponent, IEnumerable<MoveId> moves, IEnumerable<MoveId>? opponentMoves = null, IEnumerable<LevelUpMove>? levelUpLearnset = null, bool deferVictoryRewards = false, BattleCriticalOptions? criticalOptions = null)
    {
        _criticalOptions=criticalOptions??new();
        static PartyPokemon Member(PersistentPokemon pokemon,IEnumerable<MoveId> source)
        {
            var moves=source.Distinct().Select(m=>new MoveState((int)m,MoveCatalog.Get(m).Pp,MoveCatalog.Get(m).Pp));
            return PartyPokemon.Create(0,pokemon,moves);
        }
        _participants=[new(Member(player,moves)),new(Member(opponent,opponentMoves??[MoveId.Tackle]))];
        _pendingEntries.UnionWith([0,1]);
        _levelUpLearnset = levelUpLearnset?.ToArray();
        DeferVictoryRewards = deferVictoryRewards;
    }

    /// <summary>Compatibility single-action adapter. Uses the same validation, cancelers and PP boundary as ResolveTurn.</summary>
    public DamageResult UseMove(MoveId move,Sfc32Random? random=null)
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Battle is not awaiting an action.");
        ValidateSelectedMove(move,true);
        var rng=random??new Sfc32Random(0);ResolveEntryEvents067(ref rng);if(Status!=BattleStatus.AwaitingAction)return new(0,100,false,1,rng.State);_actionEpoch++;Status=BattleStatus.ResolvingTurn;
        var action=Execute(move,true,ref rng,false);
        if(Status==BattleStatus.ResolvingTurn){ApplyEndTurnResiduals(ref rng, out _, out _, out _, out _);Status=CurrentHpOutcome();}
        if(Status==BattleStatus.Won&&!DeferVictoryRewards)FinalizeVictory();
        // The legacy adapter exposes total actual HP loss for a multistrike;
        // ResolveTurn retains every individual roll in FixedStrikes.Strikes.
        return action.Damage is { } damage ? damage with { RandomState = rng.State }
            : new((uint)(action.FixedStrikes?.HpDamage??0),100,action.FixedStrikes?.Strikes.Any(h=>h.Result.Critical?.IsCritical==true)??false,1,rng.State);
    }
    private void ValidateSelectedMove(MoveId move,bool player,PartyPokemon? incomingPlayer=null)
    {
        if(incomingPlayer is not null)
        {
            // Every shared preflight must inspect the proposed target, not only
            // the final semantic guard. No domain state, logs or RNG commit.
            var outgoing=_participants[0];_participants[0]=CreateBattleParticipant(0,incomingPlayer);
            try{ValidateSelectedMove(move,player);}finally{_participants[0]=outgoing;}
            return;
        }
        if(move==MoveId.Struggle)
        {
            if(!RequiresStruggle(player))throw new InvalidOperationException("Struggle is only available when all move PP are exhausted.");
        }
        else if(!CanSelectMove(move,player))throw new InvalidOperationException("Move unavailable, restricted or out of PP.");
        if(!HasPrimaryHandler(move))
            throw new NotSupportedException("Primary effect requires a source-complete handler: "+move);
        PreflightHpItems097(_participants);
        PreflightHazardMove067(player?0:1,move);
        PreflightContact067(move);
        PreflightPrimaryStatus067(move);
        PreflightAccuracyContext067(_participants);
        PreflightRecovery067(player?0:1,move);
        PreflightFixedStrikes067(player?0:1,move);
        PreflightProtection067(move);
        PreflightNonlethal067(player?0:1,move);
        PreflightRecoil067(player?0:1,move);
        if (move != MoveId.Bide) PreflightPower067(player?0:1,move);
        ValidateHpDrainTurn(player?0:1,move);
        PreflightConditionalPower067(player?0:1,move);
        PreflightWeightPower067(player?0:1,move);
        var semanticParticipants=(BattleParticipant067[])_participants.Clone();
        PreflightSemanticMove067(player?0:1,move,player?1:0,semanticParticipants);
        if(RequiredMove(player) is null&&move!=MoveId.Struggle&&(player?PlayerVolatile:OpponentVolatile).EncoredMove is{} forced)
            PreflightSemanticMove067(player?0:1,forced,player?1:0,semanticParticipants);
        _=BattleSourceRules.Priority(move);_=SourceCriticalRules.Move(move);
    }
    private void PreflightEncoreSemantic067(MoveId playerMove,MoveId opponentMove)
    {
        // A faster Encore can replace the chosen action after order preparation.
        // Validate that legal alternative before either participant commits.
        void Check(int actor,MoveId chosen,MoveId other)
        {
            var p=_participants[actor];
            if(RequiredMove(actor==0) is null&&chosen!=MoveId.Struggle&&other==MoveId.Encore&&p.Volatile.EncoredMove is null
                &&p.Volatile.LastMove is{} last&&!SourcePpRules067.EncoreBanned(last)
                &&p.Pp.TryGetValue(last,out var pp)&&pp>0)
                PreflightSemanticMove067(actor,last,actor^1);
        }
        Check(0,playerMove,opponentMove);Check(1,opponentMove,playerMove);
    }
    /// <summary>Executable primary boundary only; this does not certify secondary effects, abilities or source parity.</summary>
    public static bool HasPrimaryHandler(MoveId move)
    {
        if(!MoveCatalog.TryGet(move,out var data))return false;
        if (move == MoveId.Bide) return true;
        if(data.Category==MoveCategory.Status&&data.Effect is null&&data.SecondaryEffects is null&&move is not(MoveId.Taunt or MoveId.Disable or MoveId.Torment or MoveId.Encore or MoveId.FocusEnergy or MoveId.AquaRing or MoveId.RainDance or MoveId.Stockpile or MoveId.Swallow or MoveId.Soak or MoveId.HelpingHand or MoveId.Haze or MoveId.Yawn or MoveId.Splash)&&!IsEntryHazardMove067(move)&&!SourceDirectMoveCatalog067.IsHpRecovery(move)&&!SourceProtectionRules067.Contains(move))return false;
        return move is not(MoveId.SelfDestruct or MoveId.Rage);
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
        if (Status != BattleStatus.AwaitingAction) throw new InvalidOperationException("Battle is not awaiting an action.");
        var opponentMove=selectedOpponentMove??DefaultOpponentMove();
        PreparedBattleForm? preparedForm;
        try { preparedForm = PrepareSinglesTurn(playerMove, opponentMove, playerForm); }
        catch (NotSupportedException exception) when (reportRejectedAction)
        {
            throw new BattleMoveRejectedException(exception);
        }
        ResolveEntryEvents067(ref random);
        if(Status!=BattleStatus.AwaitingAction)return new(new(false,false,null,null,null),new(false,false,null,null,null),Status,PlayerHp,OpponentHp,random.State);
        var formChange = preparedForm is not null ? CommitBattleForm(preparedForm) : null;
        _actionEpoch++;
        CurrentTurnTieIndex=_nextTieIndex??ActionOrderResolver.DrawTieIndex(ref random);_nextTieIndex=null;
        LastOrderPreparation=Array.AsReadOnly(new[]{
            SourceTurnOrderRules067.Prepare(0,Player.AbilityId,PlayerHeldItem,playerMove,ref random),
            SourceTurnOrderRules067.Prepare(1,Opponent.AbilityId,OpponentHeldItem,opponentMove,ref random)});
        var playerSpeed=EffectiveSpeed067(true);
        var opponentSpeed=EffectiveSpeed067(false);
        bool playerFirst=ActionOrderResolver.PlayerFirst(BattleSourceRules.Priority(playerMove),BattleSourceRules.Priority(opponentMove),playerSpeed,opponentSpeed,CurrentTurnTieIndex.Value,playerQuick:LastOrderPreparation[0].Quick,opponentQuick:LastOrderPreparation[1].Quick);
        Status=BattleStatus.ResolvingTurn;
        var first = playerFirst ? Execute(playerMove, true, ref random, false) : Execute(opponentMove, false, ref random, false);
        var second = Status is BattleStatus.Won or BattleStatus.Lost or BattleStatus.Draw
            ? new ActionResult(false, false, null, null, null)
            : (playerFirst ? Execute(opponentMove, false, ref random, true) : Execute(playerMove, true, ref random, true));
        var playerResult = playerFirst ? first : second;
        var opponentResult = playerFirst ? second : first;
        IReadOnlyList<MoveRecovery067>? aquaRingRecovery = null;
        IReadOnlyList<BindingTurn067>? bindingResiduals = null;
        RainEndTurn067? rainEndTurn = null;
        IReadOnlyList<EndTurnAbility106>? endTurnAbilities106 = null;
        IReadOnlyList<int>? yawnSleep = null;
        if (Status == BattleStatus.ResolvingTurn)
        {
            _nextTieIndex=ActionOrderResolver.DrawTieIndex(ref random);
            aquaRingRecovery = ApplyEndTurnResiduals(ref random, out bindingResiduals, out rainEndTurn, out endTurnAbilities106, out yawnSleep);
            Status = CurrentHpOutcome();
        }
        if (Status == BattleStatus.Won && !DeferVictoryRewards) FinalizeVictory();
        return new(playerResult, opponentResult, Status, PlayerHp, OpponentHp, random.State){PlayerActionOrder003=Array.AsReadOnly(new[]{playerFirst,!playerFirst}),AquaRingRecovery=aquaRingRecovery,BindingResiduals=bindingResiduals,RainEndTurn=rainEndTurn,EndTurnAbilities106=endTurnAbilities106,PlayerFormChange=formChange,YawnSleepTargets=yawnSleep};
    }

    /// <summary>Resolves the opponent's action after a voluntary switch. The switch itself consumes the player's action.</summary>
    public TurnResult ResolveSwitchTurn(Sfc32Random random)
    {
        return ResolveSwitchTurn(ref random);
    }

    public TurnResult ResolveSwitchTurn(ref Sfc32Random random)
        => ResolveOpponentResponse(PrepareOpponentMove(),ref random);

    public MoveId PrepareOpponentMove(MoveId? selected=null,PartyPokemon? incomingPlayer=null)
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Battle is not awaiting an action.");
        var move=selected??DefaultOpponentMove();
        if (incomingPlayer is not null) PreflightIncoming067((0, CreateBattleParticipant(0, incomingPlayer)));
        ValidateSelectedMove(move,false,move == MoveId.Pursuit ? null : incomingPlayer);return move;
    }

    /// <summary>One response to a player's non-move action; items, switching and failed escape share this turn boundary.</summary>
    public TurnResult ResolveOpponentResponse(MoveId opponentMove,ref Sfc32Random random)
        =>ResolveSingleActionResponse002(opponentMove,false,ref random);

    public MoveId PreparePlayerResponse002(MoveId move,PartyPokemon incomingOpponent)
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Battle is not awaiting an action.");
        var incoming = CreateBattleParticipant(1, incomingOpponent);
        PreflightIncoming067((1, incoming));
        if (move == MoveId.Pursuit)
        {
            ValidateSelectedMove(move, true);
            return move;
        }
        var outgoing=_participants[1];_participants[1]=incoming;
        try{ValidateSelectedMove(move,true);}finally{_participants[1]=outgoing;}
        return move;
    }

    public TurnResult ResolvePlayerResponse002(MoveId playerMove,ref Sfc32Random random)
        =>ResolveSingleActionResponse002(playerMove,true,ref random);

    private TurnResult ResolveSingleActionResponse002(MoveId move,bool player,ref Sfc32Random random)
    {
        if (!PrepareSingleActionResponse002(move, player, ref random))
            return new(new(false,false,null,null,null),new(false,false,null,null,null),Status,PlayerHp,OpponentHp,random.State);
        return ExecuteSingleActionResponse002(move, player, ref random);
    }

    private bool PrepareSingleActionResponse002(MoveId move, bool player, ref Sfc32Random random)
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction) throw new InvalidOperationException("Battle is not awaiting an action.");
        ValidateSelectedMove(move,player);
        foreach(var participant in _participants)_=SourceTurnOrderRules067.Parameter(participant.HeldItem);
        ResolveEntryEvents067(ref random);
        if (Status != BattleStatus.AwaitingAction) return false;
        _actionEpoch++;
        CurrentTurnTieIndex=_nextTieIndex??ActionOrderResolver.DrawTieIndex(ref random);_nextTieIndex=null;
        int actor=player?0:1;
        LastOrderPreparation=Array.AsReadOnly(new[]{SourceTurnOrderRules067.Prepare(actor,_participants[actor].Pokemon.AbilityId,_participants[actor].HeldItem,move,ref random)});
        return true;
    }

    private TurnResult ExecuteSingleActionResponse002(MoveId move, bool player, ref Sfc32Random random)
    {
        // Using an item, failing to flee or throwing a ball uses the other battler's action without an attack.
        _participants[player ? 1 : 0].Volatile.FuryCutterHits = 0;
        Status = BattleStatus.ResolvingTurn;
        var response = Execute(move, player, ref random, targetHasActed: true);
        return FinishSingleActionResponse002(response, player, ref random);
    }

    private TurnResult FinishSingleActionResponse002(ActionResult response, bool player, ref Sfc32Random random)
    {
        IReadOnlyList<MoveRecovery067>? aquaRingRecovery = null;
        IReadOnlyList<BindingTurn067>? bindingResiduals = null;
        RainEndTurn067? rainEndTurn = null;
        IReadOnlyList<EndTurnAbility106>? endTurnAbilities106 = null;
        IReadOnlyList<int>? yawnSleep = null;
        if (Status == BattleStatus.ResolvingTurn)
        {
            _nextTieIndex=ActionOrderResolver.DrawTieIndex(ref random);
            aquaRingRecovery = ApplyEndTurnResiduals(ref random, out bindingResiduals, out rainEndTurn, out endTurnAbilities106, out yawnSleep);
            Status = CurrentHpOutcome();
        }
        if (Status == BattleStatus.Won && !DeferVictoryRewards) FinalizeVictory();
        var skipped=new ActionResult(false,false,null,null,null);
        return new(player?response:skipped,player?skipped:response,Status,PlayerHp,OpponentHp,random.State){PlayerActionOrder003=Array.AsReadOnly(new[]{player}),AquaRingRecovery=aquaRingRecovery,BindingResiduals=bindingResiduals,RainEndTurn=rainEndTurn,EndTurnAbilities106=endTurnAbilities106,YawnSleepTargets=yawnSleep};
    }

    /// <summary>Executes the ordinary wild-battle Run action. It is a battle
    /// result, not a caller-side flag mutation, so world scripts can apply
    /// their source-defined RAN branch after the production action boundary.</summary>
    public void Run()
    {
        RequireSingles();
        if (Status != BattleStatus.AwaitingAction)
            throw new InvalidOperationException("Running is only legal while the battle awaits an action.");
        Status = BattleStatus.Ran;
        LastMessage = "The player ran from the battle";
    }

    /// <summary>Loads a party member into the active slot, resetting battle-local stages and volatiles.</summary>
    public void SwitchPlayer(PartyPokemon member, bool forced = false)
    {
        RequireSingles();
        if ((!forced && Status != BattleStatus.AwaitingAction) || (forced && Status != BattleStatus.Lost))
            throw new InvalidOperationException("Player switching is not legal in the current battle state.");
        member.Validate();
        if (!forced && RequiredMove(true) is not null)
            throw new InvalidOperationException("The current move must finish before switching.");
        if (!forced && BindingBlocksSwitch067(_participants[0]))
            throw new InvalidOperationException("Binding prevents this voluntary switch.");
        LoadPlayer(member);
        Status = BattleStatus.AwaitingAction;
        LastMessage = $"{Player.Species} entered battle";
    }

    private void LoadPlayer(PartyPokemon member,bool preflightEntry=true)
    {
        if(preflightEntry)PreflightIncoming067((0,CreateBattleParticipant(0,member)));
        ClearBindingOnExit067(0);
        _participants[0].UpdateOriginal(member, FindActivatedForm(0,member));
        _pendingEntries.Add(0);
        _actionEpoch++;
        PlayerHeldItem = member.HeldItem;
        _singlesHeldItemSeen |= member.HeldItem.HasValue;
        PlayerHp = member.CurrentHp;
        PlayerPp.Clear();
        _playerMoves.Clear();
        foreach (var move in member.Moves)
        {
            var moveId = (MoveId)move.MoveId;
            PlayerPp[moveId] = move.CurrentPp;
            _playerMoves.Add(moveId);
        }
        PlayerStatus.RestoreOnEntry002(member.Status);
        ResetPlayerBattleLocalState();
    }

    /// <summary>Loads a trainer reserve after its previous active member fainted.</summary>
    public void SwitchOpponent(PartyPokemon member, bool forced = false)
    {
        RequireSingles();
        if ((!forced && Status != BattleStatus.AwaitingAction) || (forced && Status != BattleStatus.Won))
            throw new InvalidOperationException("Opponent switching is not legal in the current battle state.");
        member.Validate();
        if (!forced && RequiredMove(false) is not null)
            throw new InvalidOperationException("The current move must finish before switching.");
        if (!forced && BindingBlocksSwitch067(_participants[1]))
            throw new InvalidOperationException("Binding prevents this voluntary switch.");
        LoadOpponent(member);
        Status = BattleStatus.AwaitingAction;
        LastMessage = $"{Opponent.Species} entered battle";
    }

    private void LoadOpponent(PartyPokemon member,bool preflightEntry=true)
    {
        if(preflightEntry)PreflightIncoming067((1,CreateBattleParticipant(1,member)));
        ClearBindingOnExit067(1);
        _participants[1].UpdateOriginal(member, FindActivatedForm(1,member));
        _pendingEntries.Add(1);
        _actionEpoch++;
        OpponentHeldItem = member.HeldItem;
        _singlesHeldItemSeen |= member.HeldItem.HasValue;
        OpponentHp = member.CurrentHp;
        OpponentPp.Clear();
        Target.Moves.Clear();
        foreach (var move in member.Moves)
        {
            var moveId = (MoveId)move.MoveId;
            OpponentPp[moveId] = move.CurrentPp;
            Target.Moves.Add(moveId);
        }
        OpponentStatus.RestoreOnEntry002(member.Status);
        ResetOpponentBattleLocalState();
        CurrentOpponentRewarded = false;
        _effortAwarded=false;
    }

    /// <summary>Both choices are committed before another action; no half-replaced active turn.</summary>
    public void ReplaceBothFainted(PartyPokemon player,PartyPokemon opponent)
    {
        RequireSingles();
        if(Status!=BattleStatus.Draw||PlayerHp!=0||OpponentHp!=0)throw new InvalidOperationException("Two fainted active participants are required.");
        player.Validate();opponent.Validate();
        if(player.IsFainted||opponent.IsFainted)throw new InvalidOperationException("Both replacements must be usable.");
        PreflightIncoming067((0,CreateBattleParticipant(0,player)),(1,CreateBattleParticipant(1,opponent)));
        LoadPlayer(player,false);LoadOpponent(opponent,false);Status=BattleStatus.AwaitingAction;
        LastMessage="Both parties sent out their replacements";
    }

    public void FinalizeDeferredVictory()
    {
        RequireSingles();
        if (Status != BattleStatus.Won) throw new InvalidOperationException("A deferred victory is not ready to finalize.");
        if (CurrentOpponentRewarded) return;
        AwardExperience(ExperienceReward.For(OwnedOpponent));
    }

    /// <summary>Applies one legitimate defeated-Pokémon reward to the active player.</summary>
    public void AwardExperience(uint reward,IEnumerable<LevelUpMove>? levelUpLearnset=null)
    {
        RequireSingles();
        if (Status is not(BattleStatus.Won or BattleStatus.Captured)) throw new InvalidOperationException("Experience requires a genuine victory or capture.");
        if (CurrentOpponentRewarded) throw new InvalidOperationException("The current defeated opponent has already paid its experience reward.");
        if (reward == 0) { CurrentOpponentRewarded=true;return; }
        ExperienceGained = checked(ExperienceGained + reward);
        var result = ExperienceProgression.Apply(OwnedPlayer, PlayerHp, _playerMoves, reward, levelUpLearnset??_levelUpLearnset);
        Acting.OwnedPokemon = result.Pokemon;
        PlayerHp = result.CurrentHp;
        _playerMoves.Clear();
        _playerMoves.AddRange(result.Moves);
        MoveLearning = result.MoveLearning;
        if (MoveLearning is not null) SyncLearnedMoves();
        LevelUpOccurred |= result.LevelUpOccurred;
        CurrentOpponentRewarded = true;
        LastMessage = result.LevelUpOccurred
            ? $"{Player.GetSpeciesFacts().Name} grew to level {result.NewLevel}"
            : $"{Player.GetSpeciesFacts().Name} gained {reward} EXP";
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

    public void ApplyPlayerRecovery(ushort hp,PersistentStatus status)
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction||PlayerHp==0||hp==0||hp>Player.CalculateStats().Hp)
            throw new InvalidOperationException("Active recovery is not legal in this battle state.");
        PlayerHp=hp;PlayerStatus.Restore(status);
    }
    public void ApplyPlayerPpRecovery(IReadOnlyList<MoveState> moves)
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction||moves.Count!=PlayerMoves.Count||moves.Where((m,i)=>m.MoveId!=(int)PlayerMoves[i]||m.CurrentPp<PlayerPp[PlayerMoves[i]]||m.CurrentPp>m.MaxPp).Any())
            throw new InvalidOperationException("PP recovery must preserve the active move slots and capacity.");
        foreach(var move in moves)PlayerPp[(MoveId)move.MoveId]=move.CurrentPp;
    }

    private ActionResult Execute(MoveId move, bool player, ref Sfc32Random random, bool targetHasActed,IReadOnlySet<int>? actedParticipants=null, bool interceptsSwitch = false)
    {
        int hpItemStart=_hpItemEvents097.Count;
        _synchronizeReactions067.Clear();
        int acting=player?_attackerIndex:_defenderIndex;
        int target=player?_defenderIndex:_attackerIndex;
        ushort targetHpBefore=_participants[target].Hp;
        bool frozenBefore=_participants[acting].Status.Condition==PrimaryStatusCondition.Freeze;
        bool chargedBefore=_participants[acting].Volatile.ChargedMove is not null;
        var conditionBefore = _participants[acting].Status.Condition;
        bool activeHerbBefore=_participants[acting].HeldItem==ItemId.PowerHerb
            && SourceEntryItemRules067.Active(_participants[acting].Pokemon.AbilityId);
        var result=ExecuteCore067(move,player,ref random,targetHasActed,actedParticipants,interceptsSwitch);
        result=CompleteTwoTurn002(result,acting,chargedBefore,activeHerbBefore);
        bool waitForBideStatus = conditionBefore is PrimaryStatusCondition.Sleep or PrimaryStatusCondition.Freeze
            && _participants[acting].Status.Condition == conditionBefore;
        if (!result.Executed && result.Move == MoveId.Bide && !waitForBideStatus)
            _participants[acting].Volatile.Bide = null;
        if(frozenBefore&&_participants[acting].Status.Condition==PrimaryStatusCondition.None&&result.Move is{} resolvedThaw&&SourceThawRules067.ThawsUser(resolvedThaw))result=result with{ThawedUser=true};
        result=CompleteContactPhase067(result,player,ref random);
        result=CompleteCrashPhase067(result,player);
        result=CompleteMoveStatPhase067(result,player);
        result=CompleteStockpile067(result,player);
        result=CompleteKnockoutAbility(result,acting,result.Bide?.Target ?? target,
            result.Bide?.TargetHpBefore ?? targetHpBefore);
        result=CompleteRollout067(result,acting);
        var volatileState = _participants[acting].Volatile;
        // SetSameMoveTurnValues resets the counter after the sixth hit in the pinned source.
        volatileState.FuryCutterHits = result is { Move: MoveId.FuryCutter, Executed: true, Hit: true, Damage.TypeMultiplier: > 0 }
            && volatileState.FuryCutterHits < 5 ? (byte)(volatileState.FuryCutterHits + 1) : (byte)0;
        if(!result.Executed||result.Move is not{} resolved||!SourceProtectionRules067.Contains(resolved))_participants[player?_attackerIndex:_defenderIndex].Volatile.ResetProtectionChain();
        var items=result.Executed?RestoreWhiteHerbs067(RawSpeedOrder067(),"MoveEnd"):[];
        ResolveHpItems097(Enumerable.Range(0,_participants.Length),"MoveEnd");
        if(_hpItemEvents097.Count>hpItemStart)result=result with{HpItems=_hpItemEvents097.Skip(hpItemStart).ToArray()};
        for (int id = 0; id < _participants.Length; id++)
        {
            if (_participants[id].Hp != 0) continue;
            _participants[id].ClearPrimaryStatusOnFaint();
            _participants[id].Volatile.RolloutHits = 0;
            _participants[id].Volatile.FuryCutterHits = 0;
            _participants[id].Volatile.ChargedMove = null;
            _participants[id].Volatile.RechargeMove = null;
            _participants[id].Volatile.Bide = null;
            ClearBindingOnExit067(id);
        }
        if(items.Count>0)result=result with{StatItems=(result.StatItems??[]).Concat(items).ToArray()};
        return _synchronizeReactions067.Count>0?result with{SynchronizeReactions=_synchronizeReactions067.ToArray()}:result;
    }
    private ActionResult ExecuteCore067(MoveId move, bool player, ref Sfc32Random random, bool targetHasActed,IReadOnlySet<int>? actedParticipants, bool interceptsSwitch)
    {
        var volatileState = player ? PlayerVolatile : OpponentVolatile;
        // GEN9 sorts the chosen move first; a newly received Encore replaces
        // the move only when this battler's action starts. A preselected
        // Struggle remains Struggle.
        var locked = RequiredMove(player);
        if (locked.HasValue) move = locked.Value;
        else if(move!=MoveId.Struggle&&volatileState.EncoredMove is {} forced)move=forced;
        var data = MoveCatalog.Get(move);
        interceptsSwitch &= move == MoveId.Pursuit;
        LastStatusEffect = null;
        LastSecondaryEffects = [];
        if (volatileState.RechargeMove is not null)
        {
            volatileState.RechargeMove = null;
            volatileState.LoafsOnNextMove = false;
            LastMessage = "The user must recharge";
            return new(false, false, move, null, null) { Recharged = true };
        }
        var primaryStatus=player?PlayerStatus:OpponentStatus;
        // Source cancellation order: sleep/freeze, Truant, flinch, Disable, Taunt,
        // then paralysis. Keep status recovery/RNG before the later cancelers.
        if((primaryStatus.Condition==PrimaryStatusCondition.Sleep||primaryStatus.Condition==PrimaryStatusCondition.Freeze&&!SourceThawRules067.ThawsUser(move))
            &&!primaryStatus.ResolveTurnStart(ref random).CanAct)
        {
            LastMessage=player?$"{Player.Species} could not move":$"{Opponent.Species} could not move";
            return new(false,false,move,null,null);
        }
        if (LoafsAround(player ? _attackerIndex : _defenderIndex))
        {
            LastMessage = $"{(player ? Player.Species : Opponent.Species)} is loafing around!";
            return new(false, false, move, null, null) { LoafedAround = true };
        }
        if (volatileState.ConsumeFlinch())
        {
            LastMessage = player ? $"{Player.Species} flinched" : $"{Opponent.Species} flinched";
            return new(false, false, move, null, null, PreventedByFlinch: true);
        }
        bool blockedByTaunt=volatileState.TauntTurns>0&&data.Category==MoveCategory.Status;
        bool blockedByDisable=volatileState.DisabledMove==move;
        if(blockedByDisable)
        {
            LastMessage="The selected move was disabled";
            return new(false,false,move,null,null,PreventedByDisable:true);
        }
        if(blockedByTaunt)
        {
            LastMessage="The selected status move was prevented by Taunt";
            return new(false,false,move,null,null,PreventedByTaunt:true);
        }
        if(ResolveConfusionAction(player,move,ref random) is{} confused)return confused;
        if(primaryStatus.Condition==PrimaryStatusCondition.Paralysis&&!primaryStatus.ResolveTurnStart(ref random).CanAct)
        {
            LastMessage=player?$"{Player.Species} could not move":$"{Opponent.Species} could not move";
            return new(false,false,move,null,null);
        }
        if(primaryStatus.Condition==PrimaryStatusCondition.Freeze&&SourceThawRules067.ThawsUser(move))primaryStatus.Clear();
        if(move!=MoveId.Struggle)
        {
            var pp=player?PlayerPp:OpponentPp;
            int cost=IsDoubleBattle&&((IsGroupStatMove(move)||IsGroupStatusMove(move)||IsSpreadDamageMove(move))&&BattleSourceRules.Target(move) is "TARGET_BOTH" or "TARGET_FOES_AND_ALLY"||IsEntryHazardMove067(move)||move is MoveId.RainDance or MoveId.Haze)
                ?1+_participants.Where((p,id)=>(id&1)!=(_attackerIndex&1)&&p.Hp>0).Sum(p=>SourcePpRules067.Cost(move,p.Pokemon.AbilityId)-1)
                :SourcePpRules067.Cost(move,(player?Opponent:Player).AbilityId);
            if (!locked.HasValue) pp[move]=(byte)Math.Max(0,pp[move]-cost);
            // Source gLastMoves is written at PP deduction, even on a miss.
            volatileState.RecordMove(move);
        }
        if (move == MoveId.Bide) return ResolveBide067(player, ref random);
        if (move == MoveId.Bounce && BeginTwoTurn002(player) is {} charging) return charging;
        if(move==MoveId.FocusEnergy){bool applied=volatileState.TryApplyFocusEnergy();LastMessage=applied?"The user is getting pumped":"Focus Energy failed";return new(true,true,move,null,null);}
        if(SourceProtectionRules067.Contains(move))return ExecuteProtection067(player,move,targetHasActed,actedParticipants,ref random);
        if(IsEntryHazardMove067(move))return PlaceEntryHazard067(player?_attackerIndex:_defenderIndex,move);
        if(move==MoveId.AquaRing)return ExecuteAquaRing067(player?_attackerIndex:_defenderIndex);
        if (move == MoveId.Haze) return ExecuteHaze();
        if (move == MoveId.Splash)
        {
            LastMessage = "But nothing happened!";
            return new(true, true, move, null, null) { NoEffect = true };
        }
        if (BattleSourceRules.Target(move) == "TARGET_ALLY" && (!IsDoubleBattle || OpponentHp == 0))
        {
            LastMessage = "But it failed!";
            return new(true, false, move, null, null);
        }
        if (move == MoveId.Stockpile) return ExecuteStockpile067(player);
        if (move == MoveId.Swallow) return ExecuteSwallow067(player);
        if (move == MoveId.SpitUp && volatileState.Stockpiles == 0)
            return new(true,false,move,null,null,Stockpile:new(0,0,false,false,[]));
        if(move==MoveId.RainDance)
        {
            bool started = TryStartRain067();
            LastMessage = started ? "It started to rain!" : "But it failed!";
            return new(true,started,move,null,null,RainStarted:started);
        }
        int userIndex = player ? _attackerIndex : _defenderIndex;
        int targetIndex = player ? _defenderIndex : _attackerIndex;
        if (SourceDirectMoveCatalog067.IsSelfRecovery(move)) return ExecuteRecovery067(userIndex, userIndex, move);
        bool primaryStat=SourceDirectMoveCatalog067.IsPrimaryStatChange(move);
        if(IsDoubleBattle&&IsGroupStatMove(move))return ExecuteGroupStatAction(data,ref random);
        if(IsDoubleBattle&&IsGroupStatusMove(move))return ExecuteGroupStatusAction(data,ref random);
        if(IsDoubleBattle&&IsSpreadDamageMove(move))return ExecuteSpreadDamageAction(data,actedParticipants!,ref random);
        if (AvoidsAirborne002(move, userIndex, targetIndex))
            return new(true,false,move,null,null,AvoidedAirborne002:true);
        if (IsProtectedTarget067(move, userIndex, targetIndex)) return new(true,false,move,null,null,BlockedByProtection:true);
        var targetAbility = ResolveTargetAbility067(userIndex, targetIndex, data);
        if(targetAbility is not null)
        {
            LastMessage=$"{data.Name} was blocked by target ability";
            return new(true,false,move,null,null,TargetAbilities:[targetAbility]);
        }
        if (SourceDirectMoveCatalog067.IsTargetedHpRecovery(move)) return ExecuteRecovery067(userIndex, targetIndex, move);
        if(IsPrimaryConfusion(move)&&ConfusionFailure(player?_defenderIndex:_attackerIndex,move) is{} blockedConfusion)
            return new(true,true,move,null,null,SecondaryEffects:[new(SecondaryEffectKind.Confusion,false,0,0,blockedConfusion,null,0,0)]);
        bool primaryNonvolatile=SourcePrimaryStatusRules067.Contains(move);
        if(primaryNonvolatile&&SourcePrimaryStatusRules067.TargetFailure(move,player?Opponent:Player,player?OpponentHeldItem:PlayerHeldItem,player?Target.Types:Acting.Types) is var failure&&failure!=StatusApplicationFailure.None)
        {
            var rejected=new StatusApplicationResult(false,data.Effect!.Value,failure,0);
            LastStatusEffect=rejected;LastMessage=$"{data.Name} was blocked: {failure}";
            return new(true,true,move,null,null,rejected);
        }
        // Target failure/type immunity precedes native accuracy and damage phases.
        if(data.Category!=MoveCategory.Status&&TypeEffectiveness.Multiplier(data.Type,player?Target.Types:Acting.Types)==0)
            return new(true,true,move,new DamageResult(0,100,false,0,random.State),null);
        if (FixedDamageRules.FailsOnHp(move, player ? PlayerHp : OpponentHp, player ? OpponentHp : PlayerHp))
        {
            LastMessage = "But it failed!";
            return new(true, false, move, null, null) { FailedHpRequirement = true };
        }
        if(primaryStat)
        {
            int recipient = player ? _defenderIndex : _attackerIndex;
            if (StatPowderFailure(move, recipient) is var powder && powder != StatusApplicationFailure.None)
            {
                LastMessage = $"{data.Name} was blocked: {powder}";
                return new(true, false, move, null, null, PrimaryStatTargets: [new(recipient, null, [], PowderFailure: powder)]);
            }
            // Source StatChangeCanAnyChange precedes StatChangeAccuracy. A move
            // blocked on every vector consumes PP, but never an accuracy draw.
            var preview=data.SecondaryEffects!.Select(e=>ResolveStatEffect(e,player,0,false)).ToArray();
            if(!preview.Any(e=>e.Applied))
            {
                LastSecondaryEffects=preview;LastMessage=$"{data.Name} failed";
                return new(true,true,move,null,null,null,preview);
            }
        }
        var strikeCount=SourceVariableStrikes067.Contains(move)?SourceVariableStrikes067.Roll(player?Player.AbilityId:Opponent.AbilityId,player?PlayerHeldItem:OpponentHeldItem,ref random):null;
        if(SourceFixedStrikes067.IsPopulation(move))strikeCount=SourceVariableStrikes067.RollPopulation(player?Player.AbilityId:Opponent.AbilityId,player?PlayerHeldItem:OpponentHeldItem,ref random);
        var accuracy = RollAccuracy067(data,player?_attackerIndex:_defenderIndex,player?_defenderIndex:_attackerIndex,ref random,
            interceptsSwitch || primaryStat&&data.SecondaryEffects!.All(e=>e.Self)||primaryNonvolatile&&SourcePrimaryStatusRules067.AlwaysHits(move,player?Player:Opponent,player?Acting.Types:Target.Types));
        if (!accuracy.Hit) return new(true, false, move, null, accuracy,StrikeCount:strikeCount);
        if (data.Category == MoveCategory.Status)
        {
            if (move == MoveId.Soak) return ExecuteSoak067(player,accuracy);
            if (move == MoveId.Yawn) return ExecuteYawn(targetIndex, accuracy);
            if(move==MoveId.Encore)
            {
                var target=player?OpponentVolatile:PlayerVolatile;
                bool applied=target.TryApplyEncore(player?OpponentPp:PlayerPp,player?OpponentPp.Keys.ToArray():PlayerMoves,targetHasActed);
                LastMessage=applied?"The target received an Encore":"Encore failed";
                return new(true,true,move,null,accuracy,EncoreApplied:applied);
            }
            if(move is MoveId.Disable or MoveId.Torment)
            {
                var target=player?OpponentVolatile:PlayerVolatile;
                bool applied=move==MoveId.Disable?target.TryApplyDisable(player?OpponentPp:PlayerPp):target.TryApplyTorment();
                LastMessage=applied?$"{data.Name} took effect":$"{data.Name} failed";
                return new(true,true,move,null,accuracy,DisableApplied:move==MoveId.Disable&&applied,TormentApplied:move==MoveId.Torment&&applied);
            }
            if(move==MoveId.Taunt)
            {
                var target=player?OpponentVolatile:PlayerVolatile;
                var tauntTarget=player?Opponent:Player;
                bool applied=tauntTarget.AbilityId!=BattleConfiguration067.Ability("ABILITY_OBLIVIOUS")&&target.TryApplyTaunt(targetHasActed);
                LastMessage=applied?"The target fell for the Taunt":"Taunt failed";
                return new(true,true,move,null,accuracy,TauntApplied:applied);
            }
            if (data.Effect is { } effect)
            {
                var status = ApplyNonvolatileStatus067(player?_attackerIndex:_defenderIndex,player?_defenderIndex:_attackerIndex,effect,ref random,"Primary");
                LastStatusEffect = status;
                LastMessage = status.Applied ? $"{(player ? "Opponent" : "Player")} became {effect}" : $"Status failed: {status.Failure}";
                var secondaryAfterStatus = ApplySecondaryEffects(data, player, ref random, targetHasActed);
                return new(true, true, move, null, accuracy, status, secondaryAfterStatus);
            }
            if (data.SecondaryEffects is null) throw new NotSupportedException($"Move effect {data.Name} is not implemented in CSHARP-011B.");
            var effects = ApplySecondaryEffects(data, player, ref random, targetHasActed);
            return new(true, true, move, null, accuracy, null, effects);
        }
        int planned=strikeCount?.Count??SourceFixedStrikes067.Count(move);
        ushort? power = move switch
        {
            MoveId.Pursuit when interceptsSwitch => (ushort)(2 * data.Power),
            MoveId.Rollout => RolloutPower067(volatileState, data.Power),
            MoveId.FuryCutter => (ushort)Math.Min(160, data.Power << volatileState.FuryCutterHits),
            MoveId.SpitUp => (ushort)(100 * volatileState.Stockpiles),
            _ => null
        };
        var result=planned>1?ExecuteStrikeSequence067(data,player,accuracy,targetHasActed,planned,ref random):ExecuteSelectedDamage067(data,player,accuracy,targetHasActed,ref random,power);
        return result with{StrikeCount=strikeCount};
    }

    // One strike is shared by ordinary single-hit and fixed-multihit moves.
    private ActionResult ExecuteSelectedDamage067(MoveData data,bool player,AccuracyResult? accuracy,bool targetHasActed,ref Sfc32Random random,ushort? powerOverride=null,bool multihit=false,uint? fixedDamage=null)
    {
        int hpItemStart=_hpItemEvents097.Count;
        var move=data.Id;var volatileState=player?PlayerVolatile:OpponentVolatile;
        var attacker=player?Player:Opponent;var defender=player?Opponent:Player;
        int contactActor=player?_attackerIndex:_defenderIndex,contactTarget=player?_defenderIndex:_attackerIndex;
        var prepared = fixedDamage is { } amount
            ? PrepareFixedBideDamage067(amount, contactTarget, ref random)
            : PrepareActionDamage(data,player,1,ref random,powerOverride);
        var damage=prepared.Damage;var critical=prepared.Critical;
        ushort targetHpBefore=player?OpponentHp:PlayerHp;
        ApplyDirectDamage067(contactActor, contactTarget, damage.Damage);
        var targetHp = player ? OpponentHp : PlayerHp;
        if (data.RequiresRecharge && targetHp < targetHpBefore)
            volatileState.RechargeMove = move;
        var secondaryEffects = ApplySecondaryEffects(data, player, ref random, targetHasActed);
        int[]? resetTargets = null;
        if (move == MoveId.ClearSmog && targetHp > 0 && HasChangedStatStages(_participants[contactTarget]))
        {
            ResetStatStages(_participants[contactTarget]);
            resetTargets = [contactTarget];
        }
        var (drainHeal,drainDamage)=ApplyHpDrain(data,player?_attackerIndex:_defenderIndex,player?_defenderIndex:_attackerIndex,targetHpBefore-targetHp);
        var hitStats=ApplyHitStatReaction067(contactActor,contactTarget,data,targetHpBefore,targetHp,damageHit:true);
        var contact=ApplyContactReaction067(contactActor,contactTarget,move,targetHpBefore,targetHp,ref random,damageHit:true);
        var hitItems=hitStats is null?null:RestoreWhiteHerbs067([contactTarget],"AfterHit");
        ResolveHpItem097(contactActor,"AfterHitAttacker");
        if(multihit)ResolveHpItem097(contactTarget,"BetweenHits");
        bool spun = move == MoveId.RapidSpin && targetHpBefore > targetHp && _participants[contactActor].Hp > 0;
        var bindingRemoved = spun ? _participants[contactActor].Volatile.Binding?.Move : null;
        if (bindingRemoved.HasValue) _participants[contactActor].Volatile.Binding = null;
        var removedHazards = spun ? RemoveSideHazards067(contactActor) : null;
        bool thawed=ApplyTargetThaw067(data,contactActor,contactTarget,damageHit:true);
        var moveRecoil=ApplyMoveRecoil067(move,contactActor,contactTarget,targetHpBefore-targetHp);
        ushort recoil=moveRecoil is null?(ushort)0:(ushort)(moveRecoil.HpBefore-moveRecoil.HpAfter);
        if(move==MoveId.Struggle)
        {
            ushort requested=(ushort)Math.Max(1,(attacker.CalculateStats().Hp+2)/4);
            recoil=(ushort)Math.Min(requested,player?PlayerHp:OpponentHp);
            if(player)PlayerHp-=recoil;else OpponentHp-=recoil;
        }
        var outcome=CurrentHpOutcome();
        if(move==MoveId.Struggle&&(player?PlayerHp:OpponentHp)>0)volatileState.RecordMove(move);
        if(outcome!=BattleStatus.AwaitingAction)Status=outcome;
        return new(true, true, move, damage, accuracy, null, secondaryEffects, Critical:critical,RecoilHp:recoil,DrainHealHp:drainHeal,DrainDamageHp:drainDamage,Survival:prepared.Survival,MoveRecoil:moveRecoil,ThawedTargets:thawed?[contactTarget]:null,RemovedHazards:removedHazards,ContactReactions:contact is null?null:Array.AsReadOnly(new[]{contact}),StatItems:hitItems?.Count>0?hitItems:null,HitStats:hitStats is null?null:[hitStats],HpItems:_hpItemEvents097.Count>hpItemStart?_hpItemEvents097.Skip(hpItemStart).ToArray():null,BindingRemoved:bindingRemoved)
        {
            ResetStageTargets = resetTargets
        };
    }

    private MoveId DefaultOpponentMove()
    {
        if(RequiresStruggle(false))return MoveId.Struggle;
        return OpponentPp.Where(x=>CanSelectMove(x.Key,false)).OrderBy(x=>MoveCatalog.Get(x.Key).Category==MoveCategory.Status).First().Key;
    }

    private BattleStatus CurrentHpOutcome() => IsDoubleBattle?DoublesHpOutcome():PlayerHp==0 && OpponentHp==0 ? BattleStatus.Draw
        : OpponentHp==0 ? BattleStatus.Won : PlayerHp==0 ? BattleStatus.Lost : BattleStatus.AwaitingAction;

    private SecondaryEffectResult ResolveStatEffect(SecondaryEffectData effect,bool player,byte roll,bool apply)
    {
        var recipient=effect.Self?(player?Player:Opponent):(player?Opponent:Player);
        var held=effect.Self?(player?PlayerHeldItem:OpponentHeldItem):(player?OpponentHeldItem:PlayerHeldItem);
        var stages=effect.Self?(player?PlayerStages:OpponentStages):(player?OpponentStages:PlayerStages);
        var accuracy=effect.Self?(player?PlayerAccuracyStages:OpponentAccuracyStages):(player?OpponentAccuracyStages:PlayerAccuracyStages);
        IReadOnlyList<SecondaryStatModifier> modifiers=effect.Kind switch
        {
            SecondaryEffectKind.StatGroup=>effect.Changes!,
            SecondaryEffectKind.StatStage=>[new(effect.Stat,effect.Delta)],
            _=>[new(null,effect.Delta,AccuracyStat.Accuracy)]
        };
        var changes=new List<SecondaryStatResult>();var reactions=new List<StatReaction067>();
        int actor=player?_attackerIndex:_defenderIndex;int target=effect.Self?actor:player?_defenderIndex:_attackerIndex;
        foreach(var change in modifiers)
        {
            byte before=change.Stat is{} stat?stages[stat]:accuracy[change.Accuracy!.Value];
            var result=SourceStatRules067.Resolve(change,before,recipient.AbilityId,held,effect.Self,availabilityCheck:!apply);changes.Add(result);
            if(apply)
            {
                if(change.Stat is{} changed)stages[changed]=result.After;
                else accuracy[change.Accuracy!.Value]=result.After;
                if(ResolveStatReaction067(actor,target,result) is{} response)reactions.AddRange(response);
            }
        }
        bool applied=changes.Any(c=>c.Before!=c.After);
        var failure=applied?SecondaryEffectFailure.None:changes.Select(c=>c.Failure).FirstOrDefault(f=>f!=SecondaryEffectFailure.StageAtLimit,SecondaryEffectFailure.StageAtLimit);
        return new(effect.Kind,applied,effect.Chance,roll,failure,effect.Kind==SecondaryEffectKind.StatStage?effect.Stat:null,
            effect.Kind==SecondaryEffectKind.StatGroup?(sbyte)0:changes[0].Delta,effect.Kind==SecondaryEffectKind.StatGroup?(byte)0:changes[0].After,changes.AsReadOnly(),reactions.Count==0?null:reactions.AsReadOnly());
    }

    private List<SecondaryEffectResult> ApplySecondaryEffects(MoveData data, bool player, ref Sfc32Random random, bool targetHasActed)
    {
        var results = new List<SecondaryEffectResult>();
        if (data.SecondaryEffects is null || AdditionalEffectMoves.SheerForceApplies(data.Id, (player ? Player : Opponent).AbilityId))
            return results;

        foreach (var effect in data.SecondaryEffects)
        {
            int chance=SourceSecondaryRules067.Chance(effect.Chance,(player?Player:Opponent).AbilityId);
            if (!SecondaryEffectRules.ChancePasses(chance, ref random, out var roll))
            {
                results.Add(new(effect.Kind, false, effect.Chance, roll, SecondaryEffectFailure.ChanceMiss, effect.Kind == SecondaryEffectKind.StatStage ? effect.Stat : null, effect.Delta, 0));
                continue;
            }
            var recipient=effect.Self?(player?Player:Opponent):(player?Opponent:Player);
            ItemId? held=effect.Self?(player?PlayerHeldItem:OpponentHeldItem):(player?OpponentHeldItem:PlayerHeldItem);
            SecondaryEffectFailure? blocked=null;
            if(effect.Chance!=0&&!effect.Self)
            {
                if(SourceSecondaryRules067.ShieldDust(recipient.AbilityId))blocked=SecondaryEffectFailure.AbilityBlocked;
                else if(SourceSecondaryRules067.CovertCloak(held)&&SourceEntryItemRules067.Active(recipient.AbilityId))blocked=SecondaryEffectFailure.ItemBlocked;
            }
            if(blocked is null&&(effect.Self?(player?PlayerHp:OpponentHp):(player?OpponentHp:PlayerHp))==0)blocked=SecondaryEffectFailure.RecipientFainted;
            if(blocked is null&&effect.Kind==SecondaryEffectKind.Flinch&&SourceSecondaryRules067.InnerFocus(recipient.AbilityId))blocked=SecondaryEffectFailure.AbilityBlocked;
            if(blocked is{} reason)
            {
                results.Add(new(effect.Kind,false,effect.Chance,roll,reason,effect.Kind==SecondaryEffectKind.StatStage?effect.Stat:null,effect.Delta,0));continue;
            }
            if(effect.Kind is SecondaryEffectKind.StatGroup or SecondaryEffectKind.StatStage or SecondaryEffectKind.AccuracyStage)
            {
                var result=ResolveStatEffect(effect,player,roll,true);
                if(result.Applied)LastMessage=$"{recipient.Species}'s stats changed";
                results.Add(result);continue;
            }

            if(effect.Kind==SecondaryEffectKind.Confusion)
            {
                int id=effect.Self?(player?_attackerIndex:_defenderIndex):(player?_defenderIndex:_attackerIndex);
                var confusionFailure=ConfusionFailure(id,data.Id);byte turns=0;
                if(confusionFailure is null){turns=(byte)(2+((4u*random.Next16())>>16));_participants[id].Volatile.TryApplyConfusion(turns);}
                results.Add(new(effect.Kind,confusionFailure is null,effect.Chance,roll,confusionFailure??SecondaryEffectFailure.None,null,0,turns));continue;
            }
            if (effect.Kind == SecondaryEffectKind.Binding)
            {
                int binder = player ? _attackerIndex : _defenderIndex;
                int bound = player ? _defenderIndex : _attackerIndex;
                results.Add(ApplyBinding067(binder, bound, data.Id, ref random));
                continue;
            }
            if (effect.Kind == SecondaryEffectKind.Flinch)
            {
                var targetVolatile = effect.Self
                    ? (player ? PlayerVolatile : OpponentVolatile)
                    : (player ? OpponentVolatile : PlayerVolatile);
                var applied = targetVolatile.TryApplyFlinch(targetHasActed);
                var flinchFailure = applied ? SecondaryEffectFailure.None
                    : targetHasActed ? SecondaryEffectFailure.TargetAlreadyActed : SecondaryEffectFailure.AlreadyAffected;
                if (applied) LastMessage = $"{(effect.Self ? (player ? Player : Opponent) : (player ? Opponent : Player)).Species} flinched";
                results.Add(new(effect.Kind, applied, effect.Chance, roll, flinchFailure, null, effect.Delta, 0));
                continue;
            }

            var requested = SecondaryEffectRules.ToPrimaryStatus(effect.Kind);
            if (requested is null)
            {
                results.Add(new(effect.Kind, false, effect.Chance, roll, SecondaryEffectFailure.Unsupported, null, effect.Delta, 0));
                continue;
            }

            var target = effect.Self ? (player ? Player : Opponent) : (player ? Opponent : Player);
            int source=player?_attackerIndex:_defenderIndex;int recipientId=effect.Self?source:player?_defenderIndex:_attackerIndex;
            var status = ApplyNonvolatileStatus067(source,recipientId,requested.Value,ref random,"Additional");
            var failure = status.Applied ? SecondaryEffectFailure.None : status.Failure switch
            {
                StatusApplicationFailure.AlreadyAffected => SecondaryEffectFailure.AlreadyAffected,
                StatusApplicationFailure.TypeImmune => SecondaryEffectFailure.TypeImmune,
                StatusApplicationFailure.AbilityImmune => SecondaryEffectFailure.AbilityBlocked,
                _ => SecondaryEffectFailure.Unsupported,
            };
            if (status.Applied) LastMessage = $"{target.Species} became {requested.Value}";
            results.Add(new(effect.Kind, status.Applied, effect.Chance, roll, failure, null, effect.Delta, 0));
        }

        LastSecondaryEffects = results;
        return results;
    }

    private IReadOnlyList<MoveRecovery067>? ApplyEndTurnResiduals(
        ref Sfc32Random random, out IReadOnlyList<BindingTurn067>? bindingResiduals,
        out RainEndTurn067? rainEndTurn, out IReadOnlyList<EndTurnAbility106>? endTurnAbilities106,
        out IReadOnlyList<int>? yawnSleep)
    {
        bool playerFirst=ActionOrderResolver.PlayerFirst(0,0,BattlerSpeed(0),BattlerSpeed(1),_nextTieIndex??CurrentTurnTieIndex??0);
        int[] order=playerFirst?[0,1]:[1,0];
        rainEndTurn = ApplyEndTurnRain067(order);
        endTurnAbilities106 = ApplyEndTurnAbilities106(ref random);
        var aquaRingRecovery = ApplyEndTurnAquaRing067(order);
        // Native residual dispatch is phase-first (poison then burn), and
        // speed-ordered inside each phase. A terminal team KO stops dispatch.
        bool terminal=false;
        foreach(bool poison in new[]{true,false})
        {
            foreach(int id in order)
            {
                var p=_participants[id];bool isPoison=p.Status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison;
                if(p.Hp==0||isPoison!=poison||!poison&&p.Status.Condition!=PrimaryStatusCondition.Burn)continue;
                ApplyStatusResidual067(id);
                if(IsTerminalKnockout067(id)){terminal=true;break;}
            }
            if(terminal)break;
        }
        bindingResiduals = terminal ? null : ApplyEndTurnBinding067(order);
        yawnSleep = CurrentHpOutcome() == BattleStatus.AwaitingAction ? ApplyEndTurnYawn(order, ref random) : null;
        PlayerVolatile.ClearTurnEnd(PlayerMoves,PlayerPp);
        OpponentVolatile.ClearTurnEnd(OpponentPp.Keys,OpponentPp);
        ClearProtectionTurn067();
        return aquaRingRecovery;
    }

    private void ApplyStatusResidual067(int actor)
    {
        var p = _participants[actor];
        ushort maxHp=p.Pokemon.CalculateStats().Hp;
        int damage=p.Status.ProcessEndTurnAndAdvance(maxHp);
        if(damage==0||p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_MAGIC_GUARD"))return;
        if(p.Status.Condition is PrimaryStatusCondition.Poison or PrimaryStatusCondition.ToxicPoison
            &&p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_POISON_HEAL"))
        {p.Hp=(ushort)Math.Min(maxHp,p.Hp+Math.Max(1,maxHp/8));return;}
        if(p.Status.Condition==PrimaryStatusCondition.Burn&&p.Pokemon.AbilityId==SourceHazardRules067.Ability("ABILITY_HEATPROOF"))damage=Math.Max(1,damage/2);
        p.Hp=(ushort)Math.Max(0,p.Hp-damage);
        p.ClearPrimaryStatusOnFaint();
        if (p.Hp == 0) ClearBindingOnExit067(actor);
        ResolveHpItem097(actor,"Residual");
    }

    private static Dictionary<Stat, byte> NewStages() => Enum.GetValues<Stat>().ToDictionary(x => x, _ => BattleStages.Default);
    private static Dictionary<AccuracyStat, byte> NewAccuracyStages() => Enum.GetValues<AccuracyStat>().ToDictionary(x => x, _ => BattleStages.Default);

    private void ResetPlayerBattleLocalState()
    {
        ResetStatStages(Acting);
        PlayerVolatile.Reset();
    }

    private void ResetOpponentBattleLocalState()
    {
        ResetStatStages(Target);
        OpponentVolatile.Reset();
    }

    private void FinalizeVictory()
    {
        AwardExperience(ExperienceReward.For(Opponent));
    }
    public void ConcludeOpponentFlee()
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Battle cannot accept an opponent flee action.");
        Status=BattleStatus.OpponentFled;LastMessage=$"Wild {Opponent.Species} fled!";
    }
    public void ConcludeCapture()
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction||OpponentHp==0)throw new InvalidOperationException("Capture is not legal in this battle state.");
        Status=BattleStatus.Captured;LastMessage=$"Wild {Opponent.Species} was caught!";
    }
    public void Interrupt()
    {
        RequireSingles();
        if(Status!=BattleStatus.AwaitingAction)throw new InvalidOperationException("Only an active battle can be interrupted.");
        Status=BattleStatus.Interrupted;LastMessage="Battle interrupted";
    }
    public void AwardEffort(EffortValues yield,int perStatCap)
    {
        RequireSingles();
        if(Status is not(BattleStatus.Won or BattleStatus.Captured)||_effortAwarded)throw new InvalidOperationException("Effort reward requires one genuine unrewarded victory or capture.");
        if(perStatCap is <1 or >255)throw new ArgumentOutOfRangeException(nameof(perStatCap));
        Acting.OwnedPokemon=OwnedPlayer with{EVs=SourceProgressionRules067.AddEffort(OwnedPlayer.EVs,yield,perStatCap)};_effortAwarded=true;
    }

    public MoveLearningStatus ResolveMoveLearning(int? replacementSlot = null)
    {
        RequireSingles();
        if (MoveLearning is null) throw new InvalidOperationException("No level-up move is pending.");
        var status = MoveLearning.Resolve(replacementSlot);
        SyncLearnedMoves();
        return status;
    }

    public MoveLearningStatus CancelMoveLearning()
    {
        RequireSingles();
        if (MoveLearning is null) throw new InvalidOperationException("No level-up move is pending.");
        var status = MoveLearning.CancelPendingMove();
        SyncLearnedMoves();
        return status;
    }

    private void ResolveAvailableMoveLearning()
    {
        while (MoveLearning is { Status: MoveLearningStatus.Pending, PendingMove: not null } && MoveLearning.Moves.Count < 4)
            MoveLearning.Resolve();
        SyncLearnedMoves();
    }

    private void SyncLearnedMoves()
    {
        if (MoveLearning is null) return;
        _playerMoves.Clear();
        _playerMoves.AddRange(MoveLearning.Moves);
        foreach (var move in _playerMoves)
            if (!PlayerPp.ContainsKey(move)) PlayerPp[move] = MoveCatalog.Get(move).Pp;
        foreach (var move in PlayerPp.Keys.Except(_playerMoves).ToArray()) PlayerPp.Remove(move);
    }
}
