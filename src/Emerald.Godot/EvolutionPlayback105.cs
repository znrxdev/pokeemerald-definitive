using Emerald.Application;
using Godot;

/// <summary>Routes input and audio through the current evolution scene.</summary>
internal sealed class EvolutionPlayback105
{
    private readonly HashSet<Key> _held = [];

    public bool HandleInput(TraversalSession session, bool battleBusy, InputEventKey key, Key code)
    {
        if (battleBusy || !session.EvolutionOwnsInput105) return false;
        if (session.Evolution105 is not { } scene) return true;
        if (key.Pressed) _held.Add(code);
        else _held.Remove(code);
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
        if (command is { } action) scene.Handle(action);
        return true;
    }

    public bool Advance(TraversalSession session, OriginalCampaignSound005? sound)
    {
        if (!session.EvolutionOwnsInput105)
        {
            _held.Clear();
            return false;
        }
        session.StartEvolutionScene105();
        if (session.Evolution105 is not { } scene)
        {
            if (session.EvolutionOwnsInput105)
                throw new InvalidDataException("Evolution owns input without a scene.");
            _held.Clear();
            return true;
        }
        if (sound is null) throw new InvalidDataException("Evolution audio service is unavailable.");
        session.TickEvolution105(sound.ObserveEvolution105(scene), _held.Contains(Key.X), _held.Any(key => key != Key.X));
        sound.ObserveEvolution105(scene);
        if (!ReferenceEquals(scene, session.Evolution105)) _held.Clear();
        return true;
    }
}
