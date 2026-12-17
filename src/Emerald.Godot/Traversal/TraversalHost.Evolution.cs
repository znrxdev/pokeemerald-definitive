using Godot;

public partial class TraversalHost
{
    private EvolutionOverlay? _evolutionOverlay;
    private readonly EvolutionPlayback _evolutionPlayback = new();
    private void EnsureEvolutionOverlay()
    {
        if (_evolutionOverlay is not null) return;
        var layer = new CanvasLayer { Layer = 115, Name = "SourceEvolution105" };
        _viewport.AddChild(layer);
        _evolutionOverlay = new()
        {
            BattleFront = _trainerOverlay is { } battle ? battle.EvolutionFront : null
        };
        layer.AddChild(_evolutionOverlay);
    }

    private bool AdvanceEvolution()
    {
        bool fromBattle = _session.BattleEvolutionOwnsInput;
        bool advanced = _evolutionPlayback.Advance(_session, _sourceSounds);
        if (advanced) _held.Clear();
        if (_session.CurrentEvolution is not null) EnsureEvolutionOverlay();
        if (fromBattle && !_session.EvolutionOwnsInput)
        {
            // The evolution fade already closed the battle. A second return
            // clip here would reopen the settled battle over its continuation.
            _battleVisual.Cancel();
            PresentBattle();
        }
        if (advanced || _evolutionOverlay?.Visible == true)
            _evolutionOverlay?.Present(_session.CurrentEvolution);
        return advanced;
    }
}
