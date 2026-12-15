namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private sealed record EvolutionTransition(
        BattleEvolutionBatch105 Batch, Action Resume, bool FromBattle, CampaignBattleSnapshot? WildResult);

    private EvolutionTransition? _pendingEvolution;
    private IReadOnlyList<EvolutionDeferred107> _lastEvolutionDeferred107 = [];
    public EvolutionScene105? Evolution105 { get; private set; }
    public bool EvolutionOwnsInput105 => _pendingEvolution is not null || _developerLevelUp is not null;
    public bool BattleEvolutionOwnsInput105 => _pendingEvolution?.FromBattle == true;
    public CampaignBattleSnapshot? WildEvolutionResult105 => _pendingEvolution?.WildResult;
    public string? EvolutionFailure105 => EvolutionDeferred107.LastOrDefault()?.Reason;
    public IReadOnlyList<EvolutionDeferred107> EvolutionDeferred107 => _pendingEvolution?.Batch.Deferred107
        ?? _lastEvolutionDeferred107;

    private bool QueueEvolution105(BattleEvolutionBatch105 batch, Action after,
        bool fromBattle = false, CampaignBattleSnapshot? wildResult = null)
    {
        if (EvolutionOwnsInput105)
            throw new InvalidOperationException("A postbattle evolution already owns World.");
        if (batch.Complete)
        {
            _lastEvolutionDeferred107 = batch.Deferred107;
            return false;
        }
        _pendingEvolution = new(batch, after, fromBattle || wildResult is not null, wildResult);
        return true;
    }

    public void StartEvolutionScene105()
    {
        if (Evolution105 is not null) return;
        if (_developerLevelUp is { } levelUp)
        {
            Evolution105 = new(GameState, levelUp.Learning, EffectiveOptions008, PlayerName, (PlayerAvatar)PlayerGender);
            return;
        }
        if (_pendingEvolution is not { } transition) return;
        var batch = transition.Batch;
        if (batch.Current is not null)
        {
            Evolution105 = new(GameState, batch, EffectiveOptions008, PlayerName, (PlayerAvatar)PlayerGender);
            return;
        }
        FinishEvolutionQueue107(transition);
    }

    public void TickEvolution105(EvolutionAudioFeedback105 audio, bool cancelHeld = false, bool otherHeld = false)
    {
        if (Evolution105 is not { } scene) return;
        scene.Tick(audio, cancelHeld, otherHeld);
        if (!scene.Complete) return;
        Evolution105 = null;
        FinishDeveloperLevelUp();
        StartEvolutionScene105();
    }

    private void FinishEvolutionQueue107(EvolutionTransition transition)
    {
        if (!transition.Batch.Complete)
            throw new InvalidOperationException("The postbattle continuation is unsettled.");
        _lastEvolutionDeferred107 = transition.Batch.Deferred107;
        // La continuación puede iniciar otra transición y debe encontrar la entrada libre.
        ReleaseEvolutionControl();
        transition.Resume();
    }

    private void ReleaseEvolutionControl()
    {
        _pendingEvolution = null;
        Evolution105 = null;
    }
}
