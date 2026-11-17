using Godot;

public partial class TraversalHost
{
    private EvolutionOverlay105? _evolutionOverlay105;
    private readonly EvolutionPlayback105 _evolutionPlayback105 = new();
    private void EnsureEvolutionOverlay105()
    {
        if (_evolutionOverlay105 is not null) return;
        var layer = new CanvasLayer { Layer = 115, Name = "SourceEvolution105" };
        _viewport.AddChild(layer);
        _evolutionOverlay105 = new();
        layer.AddChild(_evolutionOverlay105);
    }

    private bool AdvanceEvolution105()
    {
        bool advanced = _evolutionPlayback105.Advance(_session, _sourceSounds005);
        if (advanced) _held.Clear();
        if (_session.Evolution105 is not null) EnsureEvolutionOverlay105();
        if (advanced || _evolutionOverlay105?.Visible == true)
            _evolutionOverlay105?.Present(_session.Evolution105);
        return advanced;
    }
}
