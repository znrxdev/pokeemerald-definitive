namespace Emerald.Application;

public sealed record PokemonMarkingsView005(byte Draft, int Selection);

/// <summary>The native four-bit editor is transient. Only OK publishes its draft.</summary>
public sealed class PokemonMarkingsMenu005
{
    private readonly byte _original;
    private byte _draft;
    private int _selection;
    public bool IsComplete { get; private set; }
    public bool Accepted { get; private set; }
    public byte Result => IsComplete && Accepted ? _draft : _original;
    public PokemonMarkingsView005 Snapshot => new(_draft, _selection);

    public PokemonMarkingsMenu005(byte markings)
    {
        if (markings > 15) throw new ArgumentOutOfRangeException(nameof(markings));
        _original = _draft = markings;
    }

    public void Handle(CampaignMenuCommand001 command)
    {
        if (IsComplete) throw new InvalidOperationException("The markings menu has finished.");
        switch (command)
        {
            case CampaignMenuCommand001.Up: _selection = (_selection + 5) % 6; break;
            case CampaignMenuCommand001.Down: _selection = (_selection + 1) % 6; break;
            case CampaignMenuCommand001.Confirm:
                if (_selection < 4) _draft ^= (byte)(1 << _selection);
                else { Accepted = _selection == 4; IsComplete = true; }
                break;
            case CampaignMenuCommand001.Cancel: IsComplete = true; break;
        }
    }
}
