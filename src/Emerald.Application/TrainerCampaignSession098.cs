using Emerald.Battle;
using Emerald.Core;
using Emerald.World;

namespace Emerald.Application;

public enum TrainerCampaignPhase098 { Idle, Intro, Active, DefeatText, Completed, Lost, Cancelled, Evolving105 }

/// <summary>Explicit source-team inputs. This does not claim native CRC/OTID seed generation.</summary>
public sealed record TrainerCampaignConfiguration098(Func<string, Sfc32State>? LocalPartyState,
    ITrainerActionPolicy? ActionPolicy = null,bool EditionSemanticV1=false)
{
    public static TrainerCampaignConfiguration098 SemanticV1()=>new(null,null,true);
}

/// <summary>Selective integration of the M98–M135 trainer lifecycle, retaining its
/// Battle engine, party projection, action policy, item effects and progression.
/// Campaign/replay/checkpoint/clock services outside this vertical are not promoted.</summary>
public sealed class TrainerCampaignSession098 : INativeTrainerBattleService098
{
    private readonly ApplicationGameState _state;
    private readonly WorldState _world;
    private readonly IDialogueService _dialogue;
    private readonly TrainerCampaignConfiguration098 _configuration;
    private readonly Func<string, WorldAuthoredTrainer?>? _authoredTrainer;
    private NativeTrainerBattleRequest098? _request;
    private (string DefeatFlag, uint Money) _reward;
    private BattleRollback? _rollback;
    private string? _sceneRewardKey;
    private IReadOnlyList<EvolutionEntry105> _evolutionEntry105 = [];
    public BattleEvolutionBatch105? Evolutions105 { get; private set; }
    public IReadOnlyList<EvolutionEntry105> EvolutionEntry105 => _evolutionEntry105;

    public TrainerCampaignSession098(ApplicationGameState state, WorldState world, IDialogueService dialogue,
        TrainerCampaignConfiguration098 configuration, Func<string, WorldAuthoredTrainer?>? authoredTrainer = null)
    { _state = state; _world = world; _dialogue = dialogue; _configuration = configuration; _authoredTrainer = authoredTrainer; }

    public PartyState Party => _state.Party;
    internal ItemId? RegisteredKeyItem002 => _state.RegisteredKeyItem002;
    public WalletState Wallet => _state.Wallet;
    public InventoryState Inventory => _state.Inventory;
    public Sfc32State RandomState => _state.RandomState;
    public SemanticTrainerTraceV1? GenerationTrace {get;private set;}
    public TrainerBattleSession? ActiveSession { get; private set; }
    public NativeTrainerBattleRequest098? Request => _request;
    public TrainerCampaignPhase098 Phase { get; private set; }
    internal bool CanStartFromSight(bool authored) => Party.Active is { IsFainted: false } &&
        (authored || !_configuration.EditionSemanticV1 || _state.PlayerIdentity is not null);
    public static string DefeatFlagKey(ushort index) => $"FLAG_NATIVE_BIT_{index}";

    public bool Update(NativeTrainerBattleRequest098 request) => UpdateBattle(request) != NativeTrainerBattleProgress.Pending;

    NativeTrainerBattleProgress INativeTrainerBattleService098.Update(NativeTrainerBattleRequest098 request) => UpdateBattle(request);

    private NativeTrainerBattleProgress UpdateBattle(NativeTrainerBattleRequest098 request)
    {
        if (_request?.ExecutionId == request.ExecutionId && _request.Instruction == request.Instruction)
        {
            if (_request != request) throw new InvalidDataException("Trainer continuation identity changed.");
            return Phase == TrainerCampaignPhase098.Completed ? NativeTrainerBattleProgress.Won : NativeTrainerBattleProgress.Pending;
        }
        if (Phase is TrainerCampaignPhase098.Intro or TrainerCampaignPhase098.Active or TrainerCampaignPhase098.DefeatText or TrainerCampaignPhase098.Evolving105)
            throw new InvalidOperationException("A different event already owns trainer Battle.");
        bool skipIntro = request.NoIntroContinue131 || request.AuthoredNoIntro;
        if (skipIntro && !string.IsNullOrEmpty(request.IntroText) || string.IsNullOrWhiteSpace(request.DefeatText))
            throw new InvalidDataException("Trainer entry text profile differs.");
        var authored = _authoredTrainer?.Invoke(request.TrainerSymbol);
        if (request.AuthoredNoIntro && authored is null || request.NoIntroContinue131 && authored is not null)
            throw new InvalidDataException("Trainer entry does not match its definition.");
        var reward = authored is { } native ? (native.DefeatFlag, native.Definition.RewardMoney) : SourceReward(request.TrainerSymbol);
        if (!request.NoIntroContinue131 && _world.HasFlag(reward.DefeatFlag)) return NativeTrainerBattleProgress.Skipped;
        if (Party.Active is null || Party.Active.IsFainted) throw new NotSupportedException("A usable owned party is required; no starter or team is invented.");
        if (_dialogue.IsOpen) throw new InvalidOperationException("A trainer cannot replace an open dialogue.");
        var rollback=_state.CaptureBattleRollback();var candidateRandom=_state.Random;
        SemanticTrainerTraceV1? generation = null;
        TrainerBattleSession session;
        if (authored is { } custom)
        {
            var party = AuthoredTrainerParty.Build(request.TrainerSymbol, custom.Definition);
            session = new(Party, party.Definition, party.Party,
                _configuration.ActionPolicy ?? new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove));
        }
        else session = BuildSourceBattle(request.TrainerSymbol, ref candidateRandom, out generation);
        if(skipIntro)session.Battle.ValidatePendingEntry131();
        // Construction/preflight precedes ownership and does not consume the world stream.
        _rollback = rollback;_state.Random=candidateRandom;GenerationTrace=generation;
        _reward = reward; _request = request; ActiveSession = session;
        _evolutionEntry105 = BattleEvolutionBatch105.Capture(Party);
        Evolutions105 = null;
        _sceneRewardKey=request.NoIntroContinue131?"trainer-scene:"+reward.DefeatFlag+":"+rollback.Random.A+":"+rollback.Random.B+":"+rollback.Random.C+":"+rollback.Random.Counter:null;
        if(skipIntro){ActiveSession.PrepareEntryEvents109(ref _state.Random);Phase=TrainerCampaignPhase098.Active;ObserveOutcome();}
        else{_dialogue.Show(request.IntroText); Phase = TrainerCampaignPhase098.Intro;}
        return NativeTrainerBattleProgress.Pending;
    }

    private static (string DefeatFlag, uint Money) SourceReward(string symbol)
    {
        var reward = SourceTrainerRewards098.GetNormalSingle(symbol);
        return (reward.DefeatFlag, reward.NormalSinglePayout);
    }

    private TrainerBattleSession BuildSourceBattle(string symbol, ref Sfc32Random random, out SemanticTrainerTraceV1? generation)
    {
        TrainerPartyProjection projection;
        generation = null;
        if (_configuration.EditionSemanticV1)
        {
            if (_configuration.LocalPartyState is not null) throw new InvalidDataException("Do not mix semantic-v1 and directed local state.");
            uint otid = _state.PlayerIdentity?.OriginalTrainerId ??
                throw new NotSupportedException("Semantic-v1 requires an owned player OTID; legacy V1 does not invent identity.");
            (projection, generation) = TrainerSeedContractV1.Generate(symbol, otid, ref random);
        }
        else projection = SourceTrainerParties099.GenerateFromVerifiedLocalState(symbol,
            (_configuration.LocalPartyState ?? throw new NotSupportedException("No directed local state or semantic contract."))(symbol));
        var aiFlags = _configuration.EditionSemanticV1 ? SourceTrainerParties099.CampaignAiFlags(symbol) : TrainerAiFlags.CheckBadMove;
        bool sourceBadMove = _configuration.EditionSemanticV1 && aiFlags == TrainerAiFlags.CheckBadMove;
        bool sourceFaint = _configuration.EditionSemanticV1 &&
            aiFlags == (TrainerAiFlags.CheckBadMove | TrainerAiFlags.TryToFaint | TrainerAiFlags.ForceSetupFirstTurn);
        return new(Party, symbol, projection, _configuration.ActionPolicy ?? new SourceBackedTrainerActionPolicy(aiFlags,
            editionUniformBestV1: _configuration.EditionSemanticV1 && !sourceBadMove && !sourceFaint,
            sourceCheckBadMoveV2: sourceBadMove, sourceTryToFaintV3: sourceFaint));
    }

    public void ConfirmDialogue(string execution)
    {
        Require(execution, TrainerCampaignPhase098.Intro, TrainerCampaignPhase098.DefeatText);
        if (Phase == TrainerCampaignPhase098.Intro)
        {
            ActiveSession!.PrepareEntryEvents109(ref _state.Random);
            _dialogue.Close(); Phase = TrainerCampaignPhase098.Active; ObserveOutcome();
            return;
        }
        if (ActiveSession!.Phase != TrainerBattlePhase.Won) throw new InvalidOperationException("Unconfirmed trainer outcome.");
        CommitConfirmedReward();
        _dialogue.Close(); _rollback = null;
        var evolutions = Evolutions105 ?? throw new InvalidOperationException("The trainer evolution result is unavailable.");
        Phase = evolutions.Complete && evolutions.Deferred107.Count == 0
            ? TrainerCampaignPhase098.Completed : TrainerCampaignPhase098.Evolving105;
    }

    public void CompleteEvolutions105()
    {
        if (Phase != TrainerCampaignPhase098.Evolving105 || Evolutions105?.Complete != true)
            throw new InvalidOperationException("Trainer evolution is unsettled.");
        Phase = TrainerCampaignPhase098.Completed;
    }

    public bool CanChooseBattleForm => Phase == TrainerCampaignPhase098.Active &&
        ActiveSession is { } session && _state.AvailableBattleForm(session.Battle) is { } rule && session.CanChooseBattleForm(rule);

    public TurnResult SubmitMove(string execution, MoveId move, bool activateForm = false)
    {
        Require(execution, TrainerCampaignPhase098.Active);
        var rule = activateForm ? _state.AvailableBattleForm(ActiveSession!.Battle)
            ?? throw new InvalidOperationException("Mega Evolution is unavailable.") : null;
        var result = ActiveSession!.ResolveTurn(move, ref _state.Random, rule, reportRejectedAction: true);
        ActiveSession.PrepareEntryEvents109(ref _state.Random); ObserveOutcome();
        return result;
    }

    public void SwitchPlayer(string execution, int slot, bool forced = false)
    {
        Require(execution, TrainerCampaignPhase098.Active);
        if (forced) ActiveSession!.ForceSwitchPlayer(slot);
        else ActiveSession!.SwitchPlayer(slot, ref _state.Random);
        ActiveSession.PrepareEntryEvents109(ref _state.Random); ObserveOutcome();
    }

    public TrainerItemTurn103 SubmitItem(string execution, ItemId item, int slot, int moveSlot = -1)
    {
        Require(execution, TrainerCampaignPhase098.Active);
        ushort? section = BattleItemEffects.StatBoost(item) is not null
            ? CampaignSummaryMetadata005.Instance.LocationId(_world.Maps.Find(_world.CurrentMap)) : null;
        var result = ActiveSession!.UsePlayerItem(Inventory, item, slot, moveSlot, ref _state.Random, section);
        if (result.Accepted) { ActiveSession.PrepareEntryEvents109(ref _state.Random); ObserveOutcome(); }
        return result;
    }

    public void ResolveLearning(string execution, int? inactiveSlot = null, int? replacementSlot = null, bool decline = false)
    {
        Require(execution, TrainerCampaignPhase098.Active);
        var session = ActiveSession!;
        if (inactiveSlot is { } slot)
        { if (decline) session.CancelInactiveMoveLearning(slot); else session.ResolveInactiveMoveLearning(slot, replacementSlot); }
        else { if (decline) session.CancelMoveLearning(); else session.ResolveMoveLearning(replacementSlot); }
        session.PrepareEntryEvents109(ref _state.Random); ObserveOutcome();
    }

    private void ObserveOutcome()
    {
        var session = ActiveSession!;
        _state.CampaignServices005?.Acquisition006?.Pokedex?.RegisterSeen(session.Battle.Opponent.Species);
        if (session.Phase is TrainerBattlePhase.Won or TrainerBattlePhase.Lost or TrainerBattlePhase.Draw)
            Evolutions105 = new(_state, _evolutionEntry105);
        if (session.Phase == TrainerBattlePhase.Won)
        { _dialogue.Show(_request!.DefeatText); Phase = TrainerCampaignPhase098.DefeatText; }
        else if (session.Phase is TrainerBattlePhase.Lost or TrainerBattlePhase.Draw)
        { Phase = TrainerCampaignPhase098.Lost; _rollback = null; }
    }

    private void CommitConfirmedReward()
    {
        string flag = _reward.DefeatFlag, key = _sceneRewardKey??"trainer:" + flag;
        if (_sceneRewardKey is null&&_world.HasFlag(flag) || _world.HasCommittedReward(key)) return;
        // No fallible bag operation occurs after claiming a reward key. Normal-trainer
        // payout is a saturating wallet update; this callback-free, single-writer commit
        // validates its complete inputs first and marks the ledger last.
        uint previous = Wallet.Money;
        try
        {
            Wallet.AddCapped(_reward.Money);
            _world.SetFlag(flag);
            if (!_world.TryCommitReward(key)) throw new InvalidOperationException("Unexpected concurrent reward claim.");
        }
        catch
        {
            Wallet.RemoveCapped(Wallet.Money - previous); _world.ClearFlag(flag);
            throw;
        }
    }

    public void Cancel(string executionId)
    {
        if (_request?.ExecutionId != executionId || Phase is TrainerCampaignPhase098.Completed or TrainerCampaignPhase098.Cancelled or TrainerCampaignPhase098.Lost) return;
        if (_dialogue.IsOpen) _dialogue.Close();
        if (ActiveSession?.Battle.Status == BattleStatus.AwaitingAction) ActiveSession.Battle.Interrupt();
        if (_rollback is not null) _state.RestoreBattleRollback(_rollback);
        _rollback = null; Phase = TrainerCampaignPhase098.Cancelled;
    }

    private void Require(string execution, params TrainerCampaignPhase098[] phases)
    {
        if (_request?.ExecutionId != execution || !phases.Contains(Phase))
            throw new InvalidOperationException("Stale or unavailable trainer command.");
    }
}
