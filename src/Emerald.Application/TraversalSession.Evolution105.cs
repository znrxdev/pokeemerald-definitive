using Emerald.Core;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private BattleEvolutionBatch105? _evolutionBatch105;
    private Action? _afterEvolution105;
    public EvolutionScene105? Evolution105 { get; private set; }
    public bool EvolutionOwnsInput105 => _evolutionBatch105 is not null;
    public string? EvolutionFailure105 => _evolutionBatch105?.Failure;

    private bool QueueEvolution105(BattleEvolutionBatch105 batch, Action after)
    {
        if (batch.Complete) return false;
        if (_evolutionBatch105 is not null)
            throw new InvalidOperationException("A postbattle evolution already owns World.");
        _evolutionBatch105 = batch;
        _afterEvolution105 = after;
        return true;
    }

    public void StartEvolutionScene105()
    {
        if (Evolution105 is not null || _evolutionBatch105?.Current is null) return;
        Evolution105 = new(GameState, _evolutionBatch105, EffectiveOptions008, PlayerName, (PlayerAvatar)PlayerGender);
    }

    public void TickEvolution105(EvolutionAudioFeedback105 audio, bool cancelHeld = false, bool otherHeld = false)
    {
        if (Evolution105 is not { } scene) return;
        scene.Tick(audio, cancelHeld, otherHeld);
        if (!scene.Complete) return;
        Evolution105 = null;
        if (_evolutionBatch105!.Complete)
        {
            var after = _afterEvolution105!;
            _evolutionBatch105 = null;
            _afterEvolution105 = null;
            after();
        }
        else StartEvolutionScene105();
    }
}
