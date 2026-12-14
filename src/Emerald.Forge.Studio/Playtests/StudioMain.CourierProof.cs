using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartCourierProof(string path, string[] args)
    {
        const string town = "MAP_OLDALE_TOWN";
        const string pursuit = "courier-practice";
        const int editedTicks = 34;
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            LoadNative(copy, town);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            ShowEvent(pursuit);
            await NextFrame();

            int pan = Array.FindIndex(CurrentEventActions(), action => action is CameraMoveAction);
            ShowEventActionForm(pan);
            await Capture(Path.Combine(evidence, "courier-camera.png"));
            var fields = _eventProperties.GetChildren().SelectMany(child => child.GetChildren()).OfType<SpinBox>();
            fields.Single(field => field.MaxValue == CameraMoveAction.MaxDurationTicks).Value = editedTicks;
            int movement = Array.FindIndex(CurrentEventActions(), action => action is ParallelMovementAction);
            var group = (ParallelMovementAction)CurrentEventActions()[movement];
            int courier = Array.FindIndex(group.Movements, move => move.Actor == "LOCALID_1");
            Require(courier >= 0, "The courier's movement is missing.");
            ShowEventActionForm(movement, courier);
            Require(EventProofControls<OptionButton>().Single(field => field.Name == "RouteActor").Text == "LOCALID_1",
                "The route editor could not select the courier from the map.");
            await Capture(Path.Combine(evidence, "courier-movement.png"));
            int choice = Array.FindIndex(CurrentEventActions(), action => action is ChoiceAction);
            EnterEventBranch(choice, EventBranchKind.Option, "accept");
            int gift = Array.FindIndex(CurrentEventActions(), action => action is GivePokemonAction);
            ShowEventActionForm(gift);
            await Capture(Path.Combine(evidence, "courier-pokemon-gift.png"));
            int nicknameChoice = Array.FindIndex(CurrentEventActions(), action => action is ChoiceAction);
            EnterEventBranch(nicknameChoice, EventBranchKind.Option, "name");
            ShowEventActionForm(0);
            Require(CurrentEventActions()[0] is NicknamePokemonAction, "The gift's naming action was not available.");
            await Capture(Path.Combine(evidence, "courier-nickname.png"));
            ApplyEventDraft();
            Require(!_eventDialog.Visible && Duration() == editedTicks, "The camera edit did not apply.");

            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Require(Duration() == 30, "Undo did not restore camera timing.");
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            Require(Duration() == editedTicks, "Redo did not restore the edit.");
            await Click(_save.GetGlobalRect().GetCenter());
            LoadNative(copy, town);
            await NextFrame();
            Require(Duration() == editedTicks, "The saved draft lost the camera.");
            Require(ActiveMap!.Actors.Any(actor => actor.CampaignGraphics == "OBJ_EVENT_GFX_ZIGZAGOON_1"),
                "The saved map lost the Pokémon actor.");
            Require(ForgeWorkspace.Validate(_source!).Count == 0, "Courier validation failed.");
            ForgeWorkspace.Build(_source!, Path.Combine(evidence, "courier-package"));
            GD.Print("STUDIO_COURIER PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Studio courier proof failed: {error}");
            GetTree().Quit(1);
        }

        int Duration() => ActiveMap!.Events.Single(entry => entry.Id == pursuit).Actions.OfType<CameraMoveAction>().Single().DurationTicks;
    }
}
