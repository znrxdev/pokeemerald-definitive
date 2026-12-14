namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private BattleEvolutionBatch105? _evolutionBatch105;
    private Action? _afterEvolution105;
    private IReadOnlyList<EvolutionDeferred107> _lastEvolutionDeferred107 = [];
    public EvolutionScene105? Evolution105 { get; private set; }
    public bool EvolutionOwnsInput105 => _evolutionBatch105 is not null || _developerLevelUp is not null;
    public bool BattleEvolutionOwnsInput105 { get; private set; }
    public CampaignBattleSnapshot? WildEvolutionResult105 { get; private set; }
    public string? EvolutionFailure105 => EvolutionDeferred107.LastOrDefault()?.Reason;
    public IReadOnlyList<EvolutionDeferred107> EvolutionDeferred107 => _evolutionBatch105?.Deferred107
        ?? _lastEvolutionDeferred107;

    private bool QueueEvolution105(BattleEvolutionBatch105 batch, Action after, bool fromBattle = false)
    {
        if (EvolutionOwnsInput105)
            throw new InvalidOperationException("A postbattle evolution already owns World.");
        if (batch.Complete)
        {
            _lastEvolutionDeferred107 = batch.Deferred107;
            return false;
        }
        _evolutionBatch105 = batch;
        _afterEvolution105 = after;
        BattleEvolutionOwnsInput105 = fromBattle;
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
        if (_evolutionBatch105 is not { } batch) return;
        if (batch.Current is not null)
        {
            Evolution105 = new(GameState, batch, EffectiveOptions008, PlayerName, (PlayerAvatar)PlayerGender);
            return;
        }
        FinishEvolutionQueue107(batch);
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

    private void FinishEvolutionQueue107(BattleEvolutionBatch105 batch)
    {
        if (!batch.Complete || _afterEvolution105 is not { } resume)
            throw new InvalidOperationException("The postbattle continuation is unsettled.");
        _lastEvolutionDeferred107 = batch.Deferred107;
        ReleaseEvolutionControl();
        resume();
    }

    private void ReleaseEvolutionControl()
    {
        _evolutionBatch105 = null;
        _afterEvolution105 = null;
        Evolution105 = null;
        BattleEvolutionOwnsInput105 = false;
        WildEvolutionResult105 = null;
    }
}
