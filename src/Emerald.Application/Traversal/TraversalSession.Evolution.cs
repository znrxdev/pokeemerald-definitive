namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private sealed record EvolutionTransition(
        BattleEvolutionBatch Batch, Action Resume, bool FromBattle, CampaignBattleSnapshot? WildResult);

    private EvolutionTransition? _pendingEvolution;
    private IReadOnlyList<EvolutionDeferred> _lastEvolutionDeferred = [];
    public EvolutionScene? CurrentEvolution { get; private set; }
    public bool EvolutionOwnsInput => _pendingEvolution is not null || _developerLevelUp is not null;
    public bool BattleEvolutionOwnsInput => _pendingEvolution?.FromBattle == true;
    public CampaignBattleSnapshot? WildEvolutionResult => _pendingEvolution?.WildResult;
    public string? EvolutionFailure => EvolutionDeferred.LastOrDefault()?.Reason;
    public IReadOnlyList<EvolutionDeferred> EvolutionDeferred => _pendingEvolution?.Batch.Deferred
        ?? _lastEvolutionDeferred;

    private bool QueueEvolution(BattleEvolutionBatch batch, Action after,
        bool fromBattle = false, CampaignBattleSnapshot? wildResult = null)
    {
        if (EvolutionOwnsInput)
            throw new InvalidOperationException("A postbattle evolution already owns World.");
        if (batch.Complete)
        {
            _lastEvolutionDeferred = batch.Deferred;
            return false;
        }
        _pendingEvolution = new(batch, after, fromBattle || wildResult is not null, wildResult);
        return true;
    }

    public void StartEvolutionScene()
    {
        if (CurrentEvolution is not null) return;
        if (_developerLevelUp is { } levelUp)
        {
            CurrentEvolution = new(GameState, levelUp.Learning, EffectiveOptions, PlayerName, (PlayerAvatar)PlayerGender);
            return;
        }
        if (_pendingEvolution is not { } transition) return;
        var batch = transition.Batch;
        if (batch.Current is not null)
        {
            CurrentEvolution = new(GameState, batch, EffectiveOptions, PlayerName, (PlayerAvatar)PlayerGender);
            return;
        }
        FinishEvolutionQueue(transition);
    }

    public void TickEvolution(EvolutionAudioFeedback audio, bool cancelHeld = false, bool otherHeld = false)
    {
        if (CurrentEvolution is not { } scene) return;
        scene.Tick(audio, cancelHeld, otherHeld);
        if (!scene.Complete) return;
        CurrentEvolution = null;
        FinishDeveloperLevelUp();
        StartEvolutionScene();
    }

    private void FinishEvolutionQueue(EvolutionTransition transition)
    {
        if (!transition.Batch.Complete)
            throw new InvalidOperationException("The postbattle continuation is unsettled.");
        _lastEvolutionDeferred = transition.Batch.Deferred;
        // La continuación puede iniciar otra transición y debe encontrar la entrada libre.
        ReleaseEvolutionControl();
        transition.Resume();
    }

    private void ReleaseEvolutionControl()
    {
        _pendingEvolution = null;
        CurrentEvolution = null;
    }
}
