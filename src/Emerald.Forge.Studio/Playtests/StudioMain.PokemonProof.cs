using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartPokemonProof(string path, string[] args)
    {
        const string map = "MAP_OLDALE_TOWN";
        const string eventId = "pokemon-selection-proof";
        const int editedLevel = 19;
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            LoadNative(copy, map);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            ShowEvent(eventId);
            await NextFrame();
            int chooser = Array.FindIndex(CurrentEventActions(), action => action is ChoosePokemonAction);
            ShowEventActionForm(chooser, 1);
            var level = _eventProperties.GetChildren().SelectMany(child => child.GetChildren()).OfType<SpinBox>().Single();
            double originalLevel = level.Value;
            level.Value = editedLevel;
            await Capture(Path.Combine(evidence, "pokemon-candidates.png"));
            EnterEventBranch(chooser, EventBranchKind.Option, "pond");
            Require(CurrentEventActions().OfType<SetFlagAction>().Any(flag => flag.Flag == "pond-selected"),
                "The candidate's stable branch was missing.");
            ApplyEventDraft();
            Require(Level() == editedLevel && !_eventDialog.Visible, "The candidate edit did not apply.");

            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Require(Level() == originalLevel, "Undo lost the original level.");
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            Require(Level() == editedLevel, "Redo lost the level edit.");
            await Click(_save.GetGlobalRect().GetCenter());
            LoadNative(copy, map);
            await NextFrame();
            Require(Level() == editedLevel && ForgeWorkspace.Validate(_source!).Count == 0, "Candidate validation failed.");
            ForgeWorkspace.Build(_source!, Path.Combine(evidence, "pokemon-package"));
            GD.Print("STUDIO_POKEMON PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Studio Pokémon proof failed: {error}");
            GetTree().Quit(1);
        }

        int Level() => ActiveMap!.Events.Single(entry => entry.Id == eventId).Actions.OfType<ChoosePokemonAction>()
            .Single().Options.Single(option => option.Id == "pond").Level;
    }
}
