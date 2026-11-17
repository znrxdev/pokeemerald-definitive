using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private EvolutionOverlay105? _evolutionOverlay105;
    private readonly HashSet<Key> _evolutionHeld105 = [];
    private void EnsureEvolutionOverlay105()
    {
        if (_evolutionOverlay105 is not null) return;
        var layer = new CanvasLayer { Layer = 115, Name = "SourceEvolution105" };
        _viewport.AddChild(layer);
        _evolutionOverlay105 = new();
        layer.AddChild(_evolutionOverlay105);
    }

    private bool HandleEvolutionInput105(InputEventKey key, Key code)
    {
        if (!_session.EvolutionOwnsInput105) return false;
        if (key.Pressed) _evolutionHeld105.Add(code);
        else _evolutionHeld105.Remove(code);
        if (!key.Pressed || key.Echo) return true;
        CampaignMenuCommand001? command = code switch
        {
            Key.Up or Key.W => CampaignMenuCommand001.Up,
            Key.Down or Key.S => CampaignMenuCommand001.Down,
            Key.Left or Key.A => CampaignMenuCommand001.Left,
            Key.Right or Key.D => CampaignMenuCommand001.Right,
            Key.Z or Key.Enter or Key.Space => CampaignMenuCommand001.Confirm,
            Key.X or Key.Escape => CampaignMenuCommand001.Cancel,
            _ => null
        };
        if (command is { } action) _session.Evolution105?.Handle(action);
        return true;
    }

    private bool AdvanceEvolution105()
    {
        if (!_session.EvolutionOwnsInput105)
        {
            _evolutionOverlay105?.Present(null);
            _evolutionHeld105.Clear();
            return false;
        }
        _held.Clear();
        _session.StartEvolutionScene105();
        if (!_session.EvolutionOwnsInput105)
        {
            _evolutionOverlay105?.Present(null);
            _evolutionHeld105.Clear();
            return true;
        }
        if (_session.Evolution105 is not { } scene)
            throw new InvalidDataException(_session.EvolutionFailure105 ?? "Evolution source continuation is unavailable.");
        EnsureEvolutionOverlay105();
        var feedback = _sourceSounds005?.ObserveEvolution105(scene)
            ?? throw new InvalidDataException("Evolution requires its shared original audio service.");
        _session.TickEvolution105(feedback, _evolutionHeld105.Contains(Key.X),
            _evolutionHeld105.Any(key => key != Key.X));
        _sourceSounds005.ObserveEvolution105(scene);
        _evolutionOverlay105!.Present(_session.Evolution105);
        return true;
    }
}
