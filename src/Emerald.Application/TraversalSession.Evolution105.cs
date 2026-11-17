namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private BattleEvolutionBatch105? _evolutionBatch105;
    private Action? _afterEvolution105;
    private IReadOnlyList<EvolutionDeferred107> _lastEvolutionDeferred107 = [];
    public EvolutionScene105? Evolution105 { get; private set; }
    public bool EvolutionOwnsInput105 => _evolutionBatch105 is not null;
    public string? EvolutionFailure105 => EvolutionDeferred107.LastOrDefault()?.Reason;
    public IReadOnlyList<EvolutionDeferred107> EvolutionDeferred107 => _evolutionBatch105?.Deferred107
        ?? _lastEvolutionDeferred107;

    private bool QueueEvolution105(BattleEvolutionBatch105 batch, Action after)
    {
        if (_evolutionBatch105 is not null)
            throw new InvalidOperationException("A postbattle evolution already owns World.");
        if (batch.Complete)
        {
            _lastEvolutionDeferred107 = batch.Deferred107;
            return false;
        }
        _evolutionBatch105 = batch;
        _afterEvolution105 = after;
        return true;
    }

    public void StartEvolutionScene105()
    {
        if (Evolution105 is not null || _evolutionBatch105 is not { } batch) return;
        while (batch.Current is { } proposal)
        {
            if (SourceBattleSpecies002.Find(proposal.After.Pokemon.Species) is null)
            {
                batch.DeferBeforeCommit107($"Evolution destination {(ushort)proposal.After.Pokemon.Species} lacks battle presentation resources.");
                continue;
            }
            try
            {
                Evolution105 = new(GameState, batch, EffectiveOptions008, PlayerName, (PlayerAvatar)PlayerGender);
                return;
            }
            catch (NotSupportedException error)
            {
                batch.DeferBeforeCommit107(error.Message);
            }
        }
        FinishEvolutionQueue107(batch);
    }

    public void TickEvolution105(EvolutionAudioFeedback105 audio, bool cancelHeld = false, bool otherHeld = false)
    {
        if (Evolution105 is not { } scene) return;
        scene.Tick(audio, cancelHeld, otherHeld);
        if (!scene.Complete) return;
        Evolution105 = null;
        StartEvolutionScene105();
    }

    private void FinishEvolutionQueue107(BattleEvolutionBatch105 batch)
    {
        if (!batch.Complete || _afterEvolution105 is not { } resume)
            throw new InvalidOperationException("The postbattle continuation is unsettled.");
        _lastEvolutionDeferred107 = batch.Deferred107;
        _evolutionBatch105 = null;
        _afterEvolution105 = null;
        resume();
    }
}
