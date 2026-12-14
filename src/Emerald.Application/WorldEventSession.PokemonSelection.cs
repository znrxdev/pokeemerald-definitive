namespace Emerald.Application;

public sealed partial class WorldEventSession
{
    private readonly EventPokemonSelectionSession _pokemonSelection = new();

    public EventPokemonSelectionView? PokemonSelection =>
        IsActive && _executor?.Context.Phase == Emerald.World.WorldEventPhase.SuspendedForPokemonSelection
            ? _pokemonSelection.View
            : null;

    public EventCommandResult SubmitPokemonSelection(string execution, long revision, CampaignBattleCommand command)
    {
        if (PokemonSelection?.ExecutionId != execution || !_pokemonSelection.Submit(execution, revision, command))
            return Result(false, "StalePokemonSelection");

        if (_pokemonSelection.View is not null)
            return Result(true, "PokemonSelectionUpdated");

        try
        {
            Resume(acknowledged: false);
            return AcceptedContinuation();
        }
        catch (Exception ex)
        {
            return Result(false, "EventFailed: " + Recover(ex));
        }
    }
}
