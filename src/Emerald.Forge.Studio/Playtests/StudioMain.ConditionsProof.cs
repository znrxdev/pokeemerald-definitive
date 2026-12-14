using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartConditionsProof(string projectPath, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(projectPath, evidence);
            bool lifecycle = ForgeWorkspace.Open(copy).Project.Maps.Any(m => m.Id == "MAP_OLDALE_TOWN");
            string mapId = lifecycle ? "MAP_OLDALE_TOWN" : "MAP_FORGE_CREEK";
            LoadNative(copy, mapId);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            if (lifecycle)
                await VerifyMapEntryEditor(evidence);
            else
                await VerifyConditionEditor(evidence);

            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, $"Could not save changes. {_status.Text}");
            LoadNative(copy, mapId);
            await NextFrame();
            await Click(_validate.GetGlobalRect().GetCenter());
            Require(_diagnosticsPanel.Visible && ForgeWorkspace.Validate(_source!).Count == 0, "Validation failed.");
            string output = Path.Combine(evidence, "conditions-package");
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
            var map = ForgeWorkspace.Map(built.Project, mapId);
            if (lifecycle)
                Require(map.OnTransition?.VisitedFlag == "FLAG_VISITED_OLDALE_TOWN", "Entry rule did not survive packaging.");
            else
            {
                var guide = map.Events.Single(item => item.Id == "guide");
                Require(guide.Actions[0] is IfAction { Otherwise: [IfAction { Condition: ItemCountCondition { Value: 1 } }, ..] },
                    "Delivery requirement did not survive packaging.");
                var delivery = ((IfAction)((IfAction)guide.Actions[0]).Otherwise![0]).Then;
                if (delivery.FirstOrDefault() is ChoiceAction choice)
                {
                    Require(choice is { CancelOption: "no", Options: [{ Id: "yes" }, { Id: "no", Actions: [SayAction { Text: "Perhaps another time." }] }] },
                        "Choice options or cancellation did not survive packaging.");
                    delivery = choice.Options[0].Actions;
                }
                Require(delivery is [EmoteAction, SayAction { Text: "A POTION! Thank you!" }, ..], "Delivery event did not survive packaging.");
                Require(BadgeMinimum(map) == 1, "Badge condition did not survive packaging.");
            }
            GD.Print($"STUDIO_CONDITIONS PASS {mapId}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Studio conditions proof failed: {error}");
            GetTree().Quit(1);
        }
    }

    private async Task VerifyMapEntryEditor(string evidence)
    {
        await Click(_mapEntryButton.GetGlobalRect().GetCenter());
        var dialog = _mapEntryDialog ?? throw new InvalidOperationException("Map entry editor did not open.");
        var field = (LineEdit)dialog.FindChild("EntryVisited", true, false);
        string original = field.Text;
        Require(original == "FLAG_VISITED_OLDALE_TOWN_DEMO", $"Unexpected CLI visit rule: {original}");
        field.Text = "FLAG_VISITED_OLDALE_TOWN";
        await Capture(Path.Combine(evidence, "entry-visit.png"));
        var tabs = dialog.FindChildren("*", nameof(TabContainer), true, false).OfType<TabContainer>().Single();
        tabs.CurrentTab = 1;
        await NextFrame();
        await Capture(Path.Combine(evidence, "entry-placements.png"));
        await Click((Vector2)dialog.Position + dialog.GetOkButton().GetGlobalRect().GetCenter());
        Require(Dirty && _mapEntryDialog is null, "Failed to apply the visit rule.");
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        Require(ActiveMap!.OnTransition?.VisitedFlag == original, "Undo did not restore the entry rule.");
        await Click(_redoCommand.GetGlobalRect().GetCenter());
        Require(ActiveMap!.OnTransition?.VisitedFlag == "FLAG_VISITED_OLDALE_TOWN", "Redo did not restore the entry rule.");
    }

    private static ushort BadgeMinimum(NativeMap map)
    {
        var guard = (IfAction)map.Events.Single(item => item.Id == "ranger-trial").Actions[0];
        return ((AllCondition)((NotCondition)guard.Condition).Condition).Conditions.OfType<BadgeCountCondition>().Single().Value;
    }

    private async Task VerifyDeliveryChoice(string evidence)
    {
        ChoiceAction CurrentChoice() => (ChoiceAction)CurrentEventActions()[0];
        T Field<T>(string id) where T : Control => (T)_eventProperties.FindChild(id, recursive: true, owned: false);

        async Task PressButton(string id)
        {
            await Click((Vector2)_eventDialog.Position + Field<Button>(id).GetGlobalRect().GetCenter());
        }

        async Task SelectOption(int position)
        {
            var options = Field<OptionButton>("ChoiceOption");
            options.Select(position);
            options.EmitSignal(OptionButton.SignalName.ItemSelected, position);
            await NextFrame();
        }

        async Task SelectCancel(int position)
        {
            var cancel = Field<OptionButton>("ChoiceCancellation");
            cancel.Select(position);
            cancel.EmitSignal(OptionButton.SignalName.ItemSelected, position);
            await NextFrame();
        }

        Require(CurrentChoice() is { CancelOption: "no", Options: [{ Id: "yes" }, { Id: "no" }] },
            "CLI choice did not reach the editor.");
        await PressButton("ChoiceAdd");
        Require(CurrentChoice().Options.Length == 3, "Could not add an option.");
        var field = Field<LineEdit>("ChoiceOptionLabel");
        field.Text = "Ask later";
        field.EmitSignal(LineEdit.SignalName.TextChanged, field.Text);
        await PressButton("ChoicePrevious");
        Require(CurrentChoice().Options[1].Text == "Ask later", "Moving an option lost its label.");
        await SelectCancel(2);
        Require(CurrentChoice().CancelOption == CurrentChoice().Options[1].Id, "Could not change cancellation.");
        await PressButton("ChoiceRemove");
        Require(CurrentChoice() is { CancelOption: null, Options.Length: 2 }, "Removing the cancellation target left an invalid result.");
        await SelectCancel(2);
        await SelectOption(1);
        await Capture(Path.Combine(evidence, "choice-inspector.png"));
        await PressButton("ChoiceActions");
        Require(CurrentEventActions() is [SayAction], "Could not open the No branch.");
        var line = EventProofControls<TextEdit>().Single();
        line.Text = "Perhaps another time.";
        line.EmitSignal(TextEdit.SignalName.TextChanged);
        await Click((Vector2)_eventDialog.Position + _eventBack.GetGlobalRect().GetCenter());
        await SelectOption(0);
        await PressButton("ChoiceActions");
        Require(CurrentEventActions().FirstOrDefault() is EmoteAction, "Could not open the Yes branch.");
    }

    private async Task VerifyConditionEditor(string evidence)
    {
        async Task Open(string id)
        {
            await Click(_editEvents.GetGlobalRect().GetCenter());
            Require(EventDialogOpen, "Could not open Events.");
            int row = Enumerable.Range(0, _eventPicker.ItemCount).Single(i => _eventPicker.GetItemText(i) == id);
            _eventPicker.Select(row);
            _eventPicker.EmitSignal(ItemList.SignalName.ItemSelected, row);
            await NextFrame();
        }

        async Task Press(string prefix)
        {
            var button = EventProofControls<Button>().Single(b => b.Text.StartsWith(prefix, StringComparison.Ordinal));
            await Click((Vector2)_eventDialog.Position + button.GetGlobalRect().GetCenter());
        }

        async Task Apply()
        {
            await Click((Vector2)_eventDialog.Position + _eventDialog.GetOkButton().GetGlobalRect().GetCenter());
            Require(Dirty && !EventDialogOpen, $"Could not apply event. {_eventNotice.Text}");
        }

        async Task Select(int action)
        {
            _eventActionList.Select(action);
            _eventActionList.EnsureCurrentIsVisible();
            _eventActionList.EmitSignal(ItemList.SignalName.ItemSelected, action);
            await NextFrame();
        }

        await Open("guide");
        await Press(Tr("Otherwise"));
        var amount = EventProofControls<SpinBox>().Single();
        Require(amount.Value == 2, "CLI delivery condition was not loaded.");
        amount.Value = 1;
        await Capture(Path.Combine(evidence, "condition-inventory.png"));
        await Press(Tr("Then"));
        if (CurrentEventActions().FirstOrDefault() is ChoiceAction)
            await VerifyDeliveryChoice(evidence);
        await Select(1);
        var text = EventProofControls<TextEdit>().Single();
        text.Text = "A POTION! Thank you!";
        text.EmitSignal(TextEdit.SignalName.TextChanged);
        await Select(Array.FindIndex(CurrentEventActions(), action => action is RemoveItemAction));
        await Capture(Path.Combine(evidence, "remove-item.png"));
        await Press(Tr("Not enough items"));
        Require(CurrentEventActions().OfType<SayAction>().Any(), "Could not inspect the insufficient branch.");
        await Apply();

        await Open("ranger-trial");
        await Press(Tr("All conditions"));
        await Capture(Path.Combine(evidence, "condition-group.png"));
        await Press(Tr("Badge count"));
        var count = EventProofControls<SpinBox>().Single();
        Require(count.Value == 2, "CLI badge requirement was not loaded.");
        count.Value = 1;
        await Capture(Path.Combine(evidence, "condition-badges.png"));
        await Apply();
        await Click(_undoCommand.GetGlobalRect().GetCenter());
        Require(BadgeMinimum(ActiveMap!) == 2, "Undo did not restore the previous badge requirement.");
        await Click(_redoCommand.GetGlobalRect().GetCenter());
        Require(BadgeMinimum(ActiveMap!) == 1, "Redo did not restore the new badge requirement.");
    }
}
