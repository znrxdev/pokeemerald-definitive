using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartPathProof(string projectPath, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(projectPath, evidence);
            const string mapId = "MAP_FORGE_CREEK";
            LoadNative(copy, mapId);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            await Click(_editEvents.GetGlobalRect().GetCenter());
            Require(EventDialogOpen, "Could not open Events.");
            int row = Enumerable.Range(0, _eventPicker.ItemCount).Single(i => _eventPicker.GetItemText(i) == "ranger-trial");
            await Click(EventItem(_eventPicker, row));
            await Click(EventItem(_eventActionList, 4));
            await NextFrame();
            var inputs = EventProofControls<OptionButton>();
            var tiles = EventProofControls<SpinBox>().Single(input => input.Name == "RouteTiles");
            Require(inputs.Length == 4 && inputs[0].Text == "ranger-vale" && tiles.Value == 4, "Expected Vale's four-tile approach.");
            var direction = inputs[1];
            tiles.Value = 3;
            Require(CurrentMove().Segments[0].Tiles == 3, "Distance edit was ignored.");
            tiles.Value = 4;

            // Reconstruye el último tramo desde el editor y conserva la escena de combate original.
            await PressPathButton("↓");
            Require(CurrentMove().Segments[0].Direction == NativeFacing.Down, "Failed to reorder segments.");
            await PressPathButton("↑");
            await PressPathButton("Add segment");
            Require(CurrentMove().Segments.Length == 3, "Failed to add a segment.");
            await PressPathButton("Remove");
            Require(CurrentMove().Segments.Length == 2, "Failed to remove a segment.");
            SetDirection(NativeFacing.Right);
            Require(CurrentMove().Segments[1].Direction == NativeFacing.Right, "Direction edit was ignored.");
            SetDirection(NativeFacing.Down);
            var list = EventProofControls<ItemList>().Single();
            list.Select(0);
            list.EmitSignal(ItemList.SignalName.ItemSelected, 0);
            await NextFrame();
            await Capture(Path.Combine(evidence, "path-editor.png"));
            bool coordinated = args.Contains("--coordinate-paths");
            if (coordinated)
                await VerifyGroupAuthoring(evidence);
            await Click((Vector2)_eventDialog.Position + _eventDialog.GetOkButton().GetGlobalRect().GetCenter());
            Require(Dirty && !EventDialogOpen, $"Could not apply the route. {_eventNotice.Text}");
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, "Saving the path failed.");
            LoadNative(copy, mapId);
            await NextFrame();
            await Click(_validate.GetGlobalRect().GetCenter());
            Require(_diagnosticsPanel.Visible && ForgeWorkspace.Validate(_source!).Count == 0, "Validation failed.");
            string output = Path.Combine(evidence, "path-package");
            if (Argument(args, "--game=") is { } game)
            {
                _playtestProofDirectory = output;
                _playtestGame = game;
                await Click(_play.GetGlobalRect().GetCenter());
                Require(_preparedPlaytest?.Map == mapId, $"Build & Play failed. {_status.Text}");
                File.WriteAllText(Path.Combine(evidence, "playtest-arguments.json"),
                    System.Text.Json.JsonSerializer.Serialize(_preparedPlaytest!.GameArguments));
            }
            else
                ForgeWorkspace.Build(_source!, output);
            var built = NativePackage.Open(Path.Combine(output, NativeContentJson.PackageFileName));
            var trial = ForgeWorkspace.Map(built.Project, mapId).Events.Single(entry => entry.Id == "ranger-trial");
            Require(trial.Actions[4] is MoveActorAction { Steps: null, Actor: "ranger-vale",
                Path: [{ Direction: NativeFacing.Left, Tiles: 4 }, { Direction: NativeFacing.Down, Tiles: 1 }] },
                "The package did not preserve the edited route.");
            if (coordinated)
                Require(trial.Actions is [ParallelMovementAction { Movements: [
                    { Actor: "trail-keeper", Segments: [{ Direction: NativeFacing.Right, Tiles: 1 }, { Direction: NativeFacing.Up, Tiles: 1 }] },
                    { Actor: "PLAYER", StartDelayTicks: 4, Segments: [{ Direction: NativeFacing.Up, Tiles: 1 }] }
                ] }, WaitAction { Ticks: 12 }, SayAction, ..], "The edited group or wait did not survive packaging.");
            GD.Print("STUDIO_PATH PASS");
            GetTree().Quit();

            MoveActorAction CurrentMove() => (MoveActorAction)CurrentEventActions()[4];
            Vector2 EventItem(ItemList items, int i) =>
                (Vector2)_eventDialog.Position + items.GetGlobalRect().Position + items.GetItemRect(i).GetCenter();
            Task PressPathButton(string label)
            {
                var button = EventProofControls<Button>().Single(button => button.Text == Tr(label));
                return Click((Vector2)_eventDialog.Position + button.GetGlobalRect().GetCenter());
            }

            void SetDirection(NativeFacing facing)
            {
                direction.Select(direction.GetItemIndex((int)facing));
                direction.EmitSignal(OptionButton.SignalName.ItemSelected, direction.Selected);
            }
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task VerifyGroupAuthoring(string evidence)
    {
        void SelectAction(int index)
        {
            _eventActionList.Select(index);
            _eventActionList.EmitSignal(ItemList.SignalName.ItemSelected, index);
        }

        async Task Press(string caption)
        {
            var button = EventProofControls<Button>().Single(item => item.Text == Tr(caption));
            await Click((Vector2)_eventDialog.Position + button.GetGlobalRect().GetCenter());
            await NextFrame();
        }

        SelectAction(0);
        await NextFrame();
        await Press("Group next move");
        Require(CurrentEventActions()[0] is ParallelMovementAction { Movements.Length: 2 }, "The first walks were not grouped.");
        await Press("Add actor");
        Require(CurrentEventActions()[0] is ParallelMovementAction { Movements.Length: 3 }, "No new actor.");
        await Press("Remove actor");
        var picker = EventProofControls<OptionButton>().Single(input => input.Name == "Participants");
        picker.Select(1);
        picker.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
        await NextFrame();
        var actor = EventProofControls<OptionButton>().Single(input => input.Name == "RouteActor");
        Require(actor.Text == "PLAYER" && actor.IsItemDisabled(Enumerable.Range(0, actor.ItemCount)
            .Single(i => actor.GetItemText(i) == "trail-keeper")), "A participant could be selected twice.");
        var delay = EventProofControls<SpinBox>().Single(input => input.Name == "RouteDelay");
        delay.Value = 4;
        var tiles = EventProofControls<SpinBox>().Single(input => input.Name == "RouteTiles");
        tiles.Value = 2;
        Require(CurrentEventActions()[0] is ParallelMovementAction { Movements: [_, { Segments: [{ Tiles: 2 }] }] },
            "Could not edit a participant's path.");
        tiles.Value = 1;
        SelectAction(0);
        await NextFrame();
        await Capture(Path.Combine(evidence, "coordinated-paths.png"));

        _eventActionType.Select(_eventActionType.GetItemIndex((int)EventActionKind.Wait));
        _eventAddAction.EmitSignal(Button.SignalName.Pressed);
        EventProofControls<SpinBox>().Single().Value = 12;
        int last = CurrentEventActions().Length - 1;
        for (int index = last; index > 1; index--)
            _eventUp.EmitSignal(Button.SignalName.Pressed);
        Require(CurrentEventActions()[1] is WaitAction { Ticks: 12 }, "Could not reorder the delay.");
        await NextFrame();
        await Capture(Path.Combine(evidence, "wait-editor.png"));
    }
}
