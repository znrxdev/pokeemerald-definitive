using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartServicesProof(string path, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            const string mart = "MAP_OLDALE_TOWN_MART";
            LoadNative(copy, mart);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Services);
            await Capture(Path.Combine(evidence, "workspace-shop.png"));
            await Click(_servicesButton.GetGlobalRect().GetCenter());
            var dialog = _servicesDialog ?? throw new InvalidOperationException("Shop editor missing.");
            var field = (TextEdit)dialog.FindChild("StockItems", owned: false);
            var tiers = (OptionButton)dialog.FindChild("StockConditions", owned: false);
            Require(tiers.ItemCount == 2, "Expected basic and expanded inventories.");
            field.Text += "\nITEM_REPEL";
            tiers.Select(1);
            tiers.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
            field.Text += "\nITEM_REPEL";
            await NextFrame();
            await Capture(Path.Combine(evidence, "shop-editor.png"));
            dialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
            Require(Dirty && !dialog.Visible, "Could not apply stock.");
            await NextFrame();
            await Click(_save.GetGlobalRect().GetCenter());
            LoadNative(copy, "MAP_OLDALE_TOWN_POKEMON_CENTER_1F");
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Services);
            await Click(_servicesButton.GetGlobalRect().GetCenter());
            var center = _servicesDialog ?? throw new InvalidOperationException("Nurse editor missing.");
            await Capture(Path.Combine(evidence, "center-editor.png"));
            center.Hide();
            LoadNative(copy, "MAP_OLDALE_TOWN");
            await NextFrame();
            if (args.Contains("--edit-lighting"))
            {
                EditLighting();
                await NextFrame();
                var form = _lightingDialog!.GetChildren().OfType<VBoxContainer>().Single();
                form.GetChildren().OfType<CheckButton>().First().ButtonPressed = true;
                form.GetChildren().OfType<SpinBox>().First().Value = 36;
                await NextFrame();
                await Capture(Path.Combine(evidence, "lighting.png"));
                _lightingDialog.GetOkButton().EmitSignal(BaseButton.SignalName.Pressed);
                await NextFrame();
                Require(Dirty, "Could not set map lighting.");
                await Click(_save.GetGlobalRect().GetCenter());
                LoadNative(copy, "MAP_OLDALE_TOWN");
                await NextFrame();
                Require(ActiveMap!.Lighting is { Radius: 36, AllowFlash: true }, "Lighting did not survive save.");
                GD.Print("STUDIO_LIGHTING PASS");
            }
            if (args.Contains("--place-cut-tree"))
            {
                _inspected = new NativePoint(11, 12);
                ShowActor();
                await NextFrame();
                _actorId.Text = "proof-tree";
                Require(_placeTree.Visible, "The tree prefab is missing from the empty tile.");
                _placeTree.EmitSignal(BaseButton.SignalName.Pressed);
                await NextFrame();
                Require(Dirty && !_actorDialog.Visible, "Could not apply the tree prefab. " + _actorError.Text);
                await Capture(Path.Combine(evidence, "cut-tree.png"));
                await Click(_save.GetGlobalRect().GetCenter());
                LoadNative(copy, "MAP_OLDALE_TOWN");
                await NextFrame();
                var tree = ActiveMap!.Actors.Single(a => a.Id == "proof-tree");
                Require(tree.VisibleWhen is { ResetOnExit: true } &&
                    ActiveMap.Events.Single(e => e.Id == tree.Event).Actions is
                    [IfAction { Condition: AllCondition { Conditions: [HasBadgeCondition, FieldMoveCondition] } }],
                    "The saved tree lost its visibility or requirements.");
                GD.Print("STUDIO_CUT_TREE PASS");
            }
            await SelectWorkspaceProof(Workspace.Events);
            ShowEvent(EscortScript);
            await NextFrame();
            Require(_eventOriginal?.Story is not null && !_eventAddAction.Disabled, "The escort is not editable.");
            await Capture(Path.Combine(evidence, "oldale-scenes.png"));
            if (args.Contains("--edit-escort"))
                await EditEscortProof(evidence);
            var saved = ForgeWorkspace.Open(copy);
            Require(ForgeWorkspace.Map(saved.Project, mart).Shop!.Stock.All(tier => tier.Items[^1] == "ITEM_REPEL"),
                "An inventory was lost on reload.");
            ForgeWorkspace.Build(saved, Path.Combine(evidence, "shop-package"));
            if (args.Contains("--edit-escort"))
            {
                var package = NativePackage.Open(Path.Combine(evidence, "shop-package", NativeContentJson.PackageFileName));
                var employee = ForgeWorkspace.Map(package.Project, "MAP_OLDALE_TOWN").Events.Single(entry => entry.Id == EscortScript);
                Require(employee.Story is not null && employee.Actions.OfType<SayAction>().Any(line =>
                    line.TextId == GreetingId && line.Text.StartsWith(@"Welcome!\n", StringComparison.Ordinal)),
                    "The package lost the edited campaign text or its stable ID.");
                Require(employee.Actions.OfType<IfVariableAction>().Single(check => check.Variable == "$playerFacing" && check.Value == 2)
                    .Then.OfType<ParallelMovementAction>().Single().Movements is
                    [{ StartDelayTicks: 8, FinishFacing: NativeFacing.Down }, { Actor: "PLAYER", StartDelayTicks: 8 }],
                    "The package lost movement timing or orientation.");
                GD.Print("STUDIO_ESCORT PASS");
            }
            GD.Print("STUDIO_SERVICES PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private const string EscortScript = "OldaleTown_EventScript_MartEmployee";
    private const string GreetingId = "OldaleTown_Text_IWorkAtPokemonMart";

    private async Task EditEscortProof(string evidence)
    {
        void SelectAction(int index)
        {
            Require(index >= 0, "Missing escort action.");
            _eventActionList.Select(index);
            _eventActionList.EnsureCurrentIsVisible();
            _eventActionList.EmitSignal(ItemList.SignalName.ItemSelected, index);
        }
        SelectAction(Array.FindIndex(CurrentEventActions(), action => action is SayAction { TextId: GreetingId }));
        var greeting = EventProofControls<TextEdit>().Single();
        greeting.Text = "Welcome!\nI work at a POKéMON MART.\n\nCan I get you to come with me?";
        greeting.EmitSignal(TextEdit.SignalName.TextChanged);
        await NextFrame();
        await Capture(Path.Combine(evidence, "escort-greeting.png"));

        SelectAction(Array.FindIndex(CurrentEventActions(), action => action is IfVariableAction { Variable: "$playerFacing", Value: 2 }));
        await NextFrame();
        Require(EventProofControls<OptionButton>().Single().Text == Tr("Up"), "Wrong facing condition.");
        _eventProperties.GetChildren().OfType<HBoxContainer>().Last().GetChild<Button>(0).EmitSignal(Button.SignalName.Pressed);
        await NextFrame();
        SelectAction(Array.FindIndex(CurrentEventActions(), action => action is ParallelMovementAction));
        void EditDelay() => EventProofControls<SpinBox>().Single(input => input.Name == "RouteDelay").Value = 8;
        EditDelay();
        EventProofControls<SpinBox>().Single(input => input.Name == "PreviewY").Value = 14;
        await NextFrame();
        await Capture(Path.Combine(evidence, "escort-group.png"));
        var picker = EventProofControls<OptionButton>().Single(input => input.Name == "Participants");
        picker.Select(1);
        picker.EmitSignal(OptionButton.SignalName.ItemSelected, 1);
        EditDelay();
        _eventBack.EmitSignal(Button.SignalName.Pressed);
        await NextFrame();
        _eventDialog.GetOkButton().EmitSignal(Button.SignalName.Pressed);
        Require(Dirty && !EventDialogOpen, $"Could not apply the escort. {_eventNotice.Text}");
        await NextFrame();
        await Click(_save.GetGlobalRect().GetCenter());
        Require(!Dirty, "Could not save the escort.");
    }
}
