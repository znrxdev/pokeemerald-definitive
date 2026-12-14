using Emerald.World;

namespace Emerald.Application;

public sealed record EventPokemonSelectionView(string ExecutionId, long Revision,
    IReadOnlyList<EventPokemonCandidate> Candidates, int Selection, bool Confirming, bool Yes, bool CanCancel)
{
    public EventPokemonCandidate Candidate => Candidates[Selection];
    public string Phase => Confirming ? "ConfirmStarter" : "SelectingStarter";
}

/// <summary>La elección se mantiene en la ejecución activa hasta que el jugador responde.</summary>
internal sealed class EventPokemonSelectionSession : IEventPokemonSelection
{
    private EventPokemonSelectionView? _view;
    private EventPokemonSelectionResult? _result;
    private long _revision;

    public EventPokemonSelectionView? View => _result is null ? _view : null;

    public EventPokemonSelectionResult? Continue(string execution, EventPokemonMenu menu)
    {
        if (_view is null)
        {
            Start(execution, menu.Options.Select(option => option.Candidate).ToArray(), menu.CancelTarget is not null, menu.InitialSelection);
            return null;
        }
        return TakeResult(execution);
    }

    public void Start(string execution, EventPokemonCandidate[] candidates, bool canCancel, int initialSelection = 0)
    {
        if (_view is not null || candidates.Length == 0 || (uint)initialSelection >= candidates.Length)
            throw new InvalidOperationException("Invalid Pokémon selection request.");
        _view = new(execution, ++_revision, Array.AsReadOnly(candidates), initialSelection, false, true, canCancel);
    }

    public bool Submit(string execution, long revision, CampaignBattleCommand command)
    {
        if (View is not { } current || current.ExecutionId != execution || current.Revision != revision)
            return false;

        if (current.Confirming)
        {
            switch (command)
            {
                case CampaignBattleCommand.Up or CampaignBattleCommand.Down:
                    current = current with { Yes = !current.Yes };
                    break;
                case CampaignBattleCommand.Cancel:
                case CampaignBattleCommand.Confirm when !current.Yes:
                    current = current with { Confirming = false, Yes = true };
                    break;
                case CampaignBattleCommand.Confirm:
                    _result = new(current.Selection);
                    break;
            }
        }
        else
        {
            switch (command)
            {
                case CampaignBattleCommand.Left:
                    current = current with { Selection = Math.Max(0, current.Selection - 1) };
                    break;
                case CampaignBattleCommand.Right:
                    current = current with { Selection = Math.Min(current.Candidates.Count - 1, current.Selection + 1) };
                    break;
                case CampaignBattleCommand.Confirm:
                    current = current with { Confirming = true };
                    break;
                case CampaignBattleCommand.Cancel when current.CanCancel:
                    _result = new(null);
                    break;
            }
        }

        _view = current with { Revision = ++_revision };
        return true;
    }

    public EventPokemonSelectionResult? TakeResult(string execution)
    {
        if (_view?.ExecutionId != execution)
            throw new InvalidOperationException("Pokémon selection owner changed.");
        if (_result is not { } result)
            return null;
        Close(execution);
        return result;
    }

    public void Close(string execution)
    {
        if (_view?.ExecutionId != execution)
            return;

        _view = null;
        _result = null;
    }
}
