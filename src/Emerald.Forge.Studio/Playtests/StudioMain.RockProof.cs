using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartRockProof(string projectPath, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(projectPath, evidence);
            const string mapId = "MAP_FORGE_NATIVE_SEQUENCE";
            LoadNative(copy, mapId);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Actors);
            SelectTile("guide");
            _inspected = new NativePoint(2, 5);
            ShowActor();
            await NextFrame();
            _actorId.Text = "studio-rock";
            _rockUsesTile.ButtonPressed = true;
            Require(_rockUsesTile.Visible && _placeRock.Visible, "Rock placement is missing from the actor form.");
            await Capture(Path.Combine(evidence, "rock-editor.png"));
            _placeRock.EmitSignal(BaseButton.SignalName.Pressed);
            await NextFrame();
            Require(Dirty && !_actorDialog.Visible, $"Rock placement failed. {_actorError.Text}");
            Require(ActiveMap!.Actors.Any(actor => actor.Id == "studio-rock"), "Rock actor missing.");
            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Require(!Dirty && ActiveMap!.Actors.All(actor => actor.Id != "studio-rock"), "Undo did not remove the rock.");
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, $"Save failed. {_status.Text}");
            LoadNative(copy, mapId);
            var placed = ActiveMap!.Actors.Single(actor => actor.Id == "studio-rock");
            Require(placed.Tile == "guide" && placed.VisibleWhen is { ResetOnExit: true } &&
                ActiveMap.Events.Single(entry => entry.Id == placed.Event).Actions is
                    [IfAction { Condition: AllCondition { Conditions: [HasBadgeCondition { Badge: 3 }, FieldMoveCondition { Move: FieldMove.RockSmash }] } }],
                "Reopened project lost rock artwork, reset policy or movement prerequisites.");
            Require(ForgeWorkspace.Validate(_source!).Count == 0, "Rock project failed validation.");
            await NextFrame();
            await Capture(Path.Combine(evidence, "rock-reopened.png"));
            GD.Print("FORGE_STUDIO_ROCK PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Forge Studio rock proof failed: {error}");
            GetTree().Quit(1);
        }
    }
}
