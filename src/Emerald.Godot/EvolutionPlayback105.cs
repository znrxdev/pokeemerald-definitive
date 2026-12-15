using Emerald.Application;
using Godot;

/// <summary>Routes input and audio through the current evolution scene.</summary>
internal sealed class EvolutionPlayback105
{
    private readonly HashSet<Key> _held = [];

    public bool HandleInput(TraversalSession session, bool battleBusy, InputEventKey key, Key code)
    {
        if (battleBusy || !session.EvolutionOwnsInput) return false;
        if (session.CurrentEvolution is not { } scene) return true;
        if (key.Pressed) _held.Add(code);
        else _held.Remove(code);
        if (!key.Pressed || key.Echo) return true;
        CampaignMenuCommand? command = code switch
        {
            Key.Up or Key.W => CampaignMenuCommand.Up,
            Key.Down or Key.S => CampaignMenuCommand.Down,
            Key.Left or Key.A => CampaignMenuCommand.Left,
            Key.Right or Key.D => CampaignMenuCommand.Right,
            Key.Z or Key.Enter or Key.Space => CampaignMenuCommand.Confirm,
            Key.X or Key.Escape => CampaignMenuCommand.Cancel,
            _ => null
        };
        if (command is { } action) scene.Handle(action);
        return true;
    }

    public bool Advance(TraversalSession session, OriginalCampaignSound005? sound)
    {
        if (!session.EvolutionOwnsInput)
        {
            _held.Clear();
            return false;
        }
        session.StartEvolutionScene();
        if (session.CurrentEvolution is not { } scene)
        {
            if (session.EvolutionOwnsInput)
                throw new InvalidDataException("Evolution owns input without a scene.");
            _held.Clear();
            return true;
        }
        if (sound is null) throw new InvalidDataException("Evolution audio service is unavailable.");
        session.TickEvolution(sound.ObserveEvolution105(scene), _held.Contains(Key.X), _held.Any(key => key != Key.X));
        sound.ObserveEvolution105(scene);
        if (!ReferenceEquals(scene, session.CurrentEvolution)) _held.Clear();
        return true;
    }
}
