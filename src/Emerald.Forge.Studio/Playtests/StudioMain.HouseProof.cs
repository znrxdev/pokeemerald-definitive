using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartHouseProof(string path, string[] args)
    {
        const string town = "MAP_OLDALE_TOWN";
        const string line = "Welcome inside. Please join us.";
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            LoadNative(copy, town);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            ShowEvent("visit-house");
            await NextFrame();

            int index = Array.FindIndex(CurrentEventActions(), action => action is WarpAction);
            ShowEventActionForm(index);
            await Capture(Path.Combine(evidence, "transfer-inspector.png"));
            EnterEventBranch(index, EventBranchKind.Arrival);
            Require(EventMap.Id == "MAP_OLDALE_TOWN_HOUSE1", "The arrival editor is showing the origin's actors.");
            ShowEventActionForm(0);
            await Capture(Path.Combine(evidence, "arrival-inspector.png"));
            int speech = Array.FindIndex(CurrentEventActions(), action => action is SayAction);
            UpdateEventAction<SayAction>(speech, action => action with { Text = line });
            ApplyEventDraft();
            Require(!_eventDialog.Visible, "Could not apply arrival changes.");

            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Require(!HasLine(), "Undo retained the edited line.");
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            Require(HasLine(), "Redo lost the edited line.");
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, "Could not save the visit.");
            LoadNative(copy, town);
            await NextFrame();
            Require(HasLine(), "The reopened event lost the arrival.");
            Require(ForgeWorkspace.Validate(_source!).Count == 0, "Visit validation failed.");
            ForgeWorkspace.Build(_source!, Path.Combine(evidence, "house-package"));
            GD.Print("STUDIO_HOUSE PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Studio house proof failed: {error}");
            GetTree().Quit(1);
        }

        bool HasLine() => ActiveMap!.Events.Single(entry => entry.Id == "visit-house").Actions.OfType<WarpAction>()
            .Single().Arrival.OfType<SayAction>().Any(action => action.Text == line);
    }
}
