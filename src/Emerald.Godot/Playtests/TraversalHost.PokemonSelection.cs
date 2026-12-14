using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProvePokemonSelection()
    {
        var session = _session.Events!;
        var start = _session.WorldSnapshot.Position;
        var selectionTile = start with { Y = checked((ushort)(start.Y + 1)) };
        var random = _session.GameState.RandomState;
        int partyCount = _session.Party.Count;

        async Task OpenSelection()
        {
            Inject(nameof(Facing.Down));
            await WaitForge(() => session.PokemonSelection is not null, "open the authored Pokémon selection");
            Inject(null);
            await WaitForge(() => _trainerOverlay?.StarterFrame008 is { Phase: "SelectingStarter", InputLocked: false },
                "reveal the existing Pokémon picker");
        }

        await OpenSelection();
        if (session.PokemonSelection is not { Candidates.Count: 2, Candidate.Id: "woodland" } ||
            _session.WorldSnapshot.Position != selectionTile || !session.Snapshot.InputLocked)
            throw new InvalidOperationException("The authored picker did not lock field input on the expected tile.");
        await CaptureForgeViewport("pokemon-selection-list");
        TrainerProofKey(Key.Right);
        await WaitForge(() => session.PokemonSelection?.Candidate.Id == "pond", "highlight the second Pokémon candidate");
        TrainerProofKey(Key.Z);
        await WaitForge(() => _trainerOverlay?.StarterFrame008 is { Phase: "ConfirmStarter", InputLocked: false },
            "show the selected Pokémon in the existing confirmation");
        await CaptureForgeViewport("pokemon-selection-confirm");
        TrainerProofKey(Key.Z);
        await AcknowledgeForgeDialogue("You chose the pond route.", "pokemon-selection-choice");
        if (!_session.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey("pond-selected")))
            throw new InvalidOperationException("The branch for the confirmed Pokémon candidate did not run.");

        await ForgeStep(Facing.Up);
        await OpenSelection();
        TrainerProofKey(Key.X);
        await AcknowledgeForgeDialogue("You can choose another time.", "pokemon-selection-cancel");
        if (_session.WorldSnapshot.Position != selectionTile || session.PokemonSelection is not null ||
            session.IsActive || _session.Party.Count != partyCount || _session.GameState.RandomState != random ||
            _session.WildMenu is not null || session.StarterBattle?.Snapshot is not null)
            throw new InvalidOperationException("Pokémon selection mutated gameplay or failed to return control.");

        await ForgeStep(Facing.Up);
        await CaptureForgeViewport("pokemon-selection-return");
        GD.Print("FORGE_POKEMON_SELECTION PASS");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}
