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
            if (args.Contains("--campaign-turns"))
            {
                await VerifyCampaignTurns(copy, evidence);
                GetTree().Quit();
                return;
            }
            const string mapId = "MAP_FORGE_CREEK";
            LoadNative(copy, mapId);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            await Click(_editEvents.GetGlobalRect().GetCenter());
            Require(EventDialogOpen, "Could not open Events.");
            int row = Enumerable.Range(0, _eventPicker.ItemCount).Single(i => _eventPicker.GetItemText(i) == "ranger-trial");
            await Click(EventItem(_eventPicker, row));
            _eventActionList.Select(4);
            _eventActionList.EnsureCurrentIsVisible();
            _eventActionList.EmitSignal(ItemList.SignalName.ItemSelected, 4);
            await NextFrame();
            var inputs = EventProofControls<OptionButton>();
            var tiles = EventProofControls<SpinBox>().Single(input => input.Name == "RouteTiles");
            Require(inputs.Single(input => input.Name == "RouteActor").Text == "ranger-vale" && tiles.Value == 4,
                $"Expected Vale's four-tile approach, got action {SelectedEventAction()}, distance {tiles.Value}.");
            var direction = inputs.Single(input => input.Name == "RouteDirection");
            if (args.Contains("--actor-expression"))
            {
                var link = inputs.Single(input => input.Name == "RouteConnection");
                link.Select(1);
                link.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
                tiles.Value = 3;
                Require(CurrentMove().ConnectedMap == "MAP_FORGE_ORCHARD", "Distance editing dropped the NPC connection.");
                link.Select(0);
                link.EmitSignal(OptionButton.SignalName.ItemSelected, 0);
                Require(CurrentMove().ConnectedMap is null, "Could not clear the NPC connection.");
            }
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
            bool expression = args.Contains("--actor-expression");
            bool coordinated = expression || args.Contains("--coordinate-paths");
            if (coordinated)
                await VerifyGroupAuthoring(evidence);
            if (expression)
                await VerifyEmoteAuthoring(evidence);
            await Click((Vector2)_eventDialog.Position + _eventDialog.GetOkButton().GetGlobalRect().GetCenter());
            Require(Dirty && !EventDialogOpen, $"Could not apply the route. {_eventNotice.Text}");
            if (expression)
            {
                NativeAction[] Draft() => ActiveMap!.Events.Single(entry => entry.Id == "ranger-trial").Actions;
                await Click(_undoCommand.GetGlobalRect().GetCenter());
                Require(Draft() is [MoveActorAction, MoveActorAction, ..], "Undo did not restore the original route.");
                await Click(_redoCommand.GetGlobalRect().GetCenter());
                Require(Draft() is [FacePlayerAction, EmoteAction, ..], "Redo did not restore the expression.");
            }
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
            if (expression)
                Require(trial.Actions is [FacePlayerAction { Actor: "trail-keeper" },
                    EmoteAction { Actor: "trail-keeper", Expression: EmoteExpression.Exclamation, WaitForCompletion: true },
                    SayAction { Text: "Stay close!" }, CloseDialogueAction, ParallelMovementAction, WaitAction,
                    EmoteAction { Actor: "PLAYER", WaitForCompletion: true }, SayAction, ..],
                    "The cinematic sequence did not survive packaging.");
            Require(trial.Actions.OfType<MoveActorAction>().First(move => move.Actor == "ranger-vale") is { Steps: null,
                Path: [{ Direction: NativeFacing.Left, Tiles: 4 }, { Direction: NativeFacing.Down, Tiles: 1 }] },
                "The package did not preserve the edited route.");
            if (coordinated)
                Require(trial.Actions[(expression ? 4 : 0)..] is [ParallelMovementAction { Movements: [
                    { Actor: "trail-keeper", Segments: [{ Direction: NativeFacing.Right, Tiles: 1 }, { Direction: NativeFacing.Up, Tiles: 1 }] },
                    { Actor: "PLAYER", StartDelayTicks: 4, Segments: [{ Direction: NativeFacing.Up, Tiles: 1 }] }
                ] }, WaitAction { Ticks: 12 }, ..], "The edited group or wait did not survive packaging.");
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

    private async Task VerifyCampaignTurns(string copy, string evidence)
    {
        const string id = "Route101_EventScript_StartBirchRescue";
        LoadNative(copy, "MAP_ROUTE101");
        await NextFrame();
        await SelectWorkspaceProof(Workspace.Events);
        await Click(_editEvents.GetGlobalRect().GetCenter());
        int row = Enumerable.Range(0, _eventPicker.ItemCount).Single(i => _eventPicker.GetItemText(i) == id);
        await Click((Vector2)_eventDialog.Position + _eventPicker.GetGlobalRect().Position + _eventPicker.GetItemRect(row).GetCenter());
        Require(_eventRemove.Disabled, "Campaign trigger lost its event.");
        int group = Array.FindLastIndex(CurrentEventActions(), action => action is ParallelMovementAction);
        _eventActionList.Select(group);
        _eventActionList.EnsureCurrentIsVisible();
        _eventActionList.EmitSignal(ItemList.SignalName.ItemSelected, group);
        await NextFrame();
        var repeats = EventProofControls<SpinBox>().Single(input => input.Name == "RouteFinishCount");
        Require(repeats.Value == 4, "Could not inspect repeated turns.");
        await Capture(Path.Combine(evidence, "campaign-turns.png"));
        repeats.Value = 3;
        await Click((Vector2)_eventDialog.Position + _eventDialog.GetOkButton().GetGlobalRect().GetCenter());
        Require(Dirty && !EventDialogOpen, $"Could not apply turns. {_eventNotice.Text}");
        await Click(_save.GetGlobalRect().GetCenter());
        Require(!Dirty, "Failed to save turns.");
        LoadNative(copy, "MAP_ROUTE101");
        await NextFrame();
        var entry = ActiveMap!.Events.Single(item => item.Id == id);
        Require(entry.Actions[group] is ParallelMovementAction parallel &&
            parallel.Movements.Any(move => move is { FinishCount: 3, DurationTicks: 24 }) &&
            entry.Actions.OfType<CampaignMessageAction>().Count() == 2 &&
            entry.Story?.Step?.Tiles().Count() == 2, "Reopened event differs.");
        ForgeWorkspace.Build(_source!, Path.Combine(evidence, "turns-package"));
        GD.Print("STUDIO_CAMPAIGN_TURNS PASS");
    }

    private async Task VerifyEmoteAuthoring(string evidence)
    {
        void Add(EventActionKind kind)
        {
            _eventActionType.Select(_eventActionType.GetItemIndex((int)kind));
            _eventAddAction.EmitSignal(Button.SignalName.Pressed);
        }

        void MoveLastTo(int destination)
        {
            for (int index = CurrentEventActions().Length - 1; index > destination; index--)
                _eventUp.EmitSignal(Button.SignalName.Pressed);
        }

        static void ChooseKeeper(OptionButton actor)
        {
            actor.Select(Enumerable.Range(0, actor.ItemCount).Single(i => actor.GetItemText(i) == "trail-keeper"));
            actor.EmitSignal(OptionButton.SignalName.ItemSelected, actor.Selected);
        }

        Add(EventActionKind.MoveActor);
        var facing = EventProofControls<OptionButton>().Single(input => input.Name == "RouteFacing");
        var turn = EventProofControls<OptionButton>().Single(input => input.Name == "RouteFinishSpeed");
        Require(!turn.IsVisibleInTree(), "Turn speed requires an end facing.");
        facing.Select(facing.GetItemIndex((int)NativeFacing.Left + 1));
        facing.EmitSignal(OptionButton.SignalName.ItemSelected, facing.Selected);
        EventProofControls<Button>().Single(button => button.Text == Tr("Remove")).EmitSignal(Button.SignalName.Pressed);
        EventProofControls<SpinBox>().Single(input => input.Name == "RouteDelay").Value = 8;
        Require(CurrentEventActions()[^1] is MoveActorAction { Path.Length: 0, FinishFacing: NativeFacing.Left,
            DurationTicks: 12 }, "A timed turn in place must not add a step.");
        Require(turn.IsVisibleInTree() && turn.GetSelectedId() == (int)NativeWalkSpeed.Faster, "Expected a four-tick turn.");
        turn.Select(turn.GetItemIndex((int)NativeWalkSpeed.Fast));
        turn.EmitSignal(OptionButton.SignalName.ItemSelected, turn.Selected);
        Require(CurrentEventActions()[^1] is MoveActorAction { Path.Length: 0, FinishSpeed: NativeWalkSpeed.Fast,
            DurationTicks: 16 }, "Fast turns must add eight ticks without a step.");
        await NextFrame();
        await Capture(Path.Combine(evidence, "turn-in-place.png"));
        _eventDeleteAction.EmitSignal(Button.SignalName.Pressed);

        Add(EventActionKind.FacePlayer);
        ChooseKeeper(EventProofControls<OptionButton>().Single());
        MoveLastTo(0);
        Add(EventActionKind.Dialogue);
        var greeting = EventProofControls<TextEdit>().Single();
        greeting.Text = "Stay close!";
        greeting.EmitSignal(TextEdit.SignalName.TextChanged);
        MoveLastTo(1);
        Add(EventActionKind.CloseDialogue);
        MoveLastTo(2);
        Add(EventActionKind.Emote);
        Require(CurrentEventActions()[^1] is EmoteAction { Actor: "PLAYER", WaitForCompletion: true },
            "Expected a blocking player expression.");
        _eventDeleteAction.EmitSignal(Button.SignalName.Pressed);
        Require(!CurrentEventActions().OfType<EmoteAction>().Any(), "Remove left the expression in the draft.");
        Add(EventActionKind.Emote);
        MoveLastTo(5);
        Add(EventActionKind.Emote);
        ChooseKeeper(EventProofControls<OptionButton>().Single(input => input.Name == "EmoteActor"));
        var wait = EventProofControls<CheckButton>().Single();
        wait.ButtonPressed = false;
        Require(CurrentEventActions()[^1] is EmoteAction { Actor: "trail-keeper", WaitForCompletion: false },
            "The actor or wait setting did not update.");
        wait.ButtonPressed = true;
        MoveLastTo(1);
        Require(CurrentEventActions()[1] is EmoteAction { Actor: "trail-keeper", WaitForCompletion: true },
            "Could not move the expression before the coordinated walks.");
        await NextFrame();
        Require(EventProofControls<TextureRect>().Single(view => view.Name == "EmotePreview").Texture is not null,
            "Missing exclamation preview.");
        await Capture(Path.Combine(evidence, "emote-inspector.png"));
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
