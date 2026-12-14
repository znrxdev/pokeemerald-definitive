using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartStarterProof(string path, string[] args)
    {
        const string mapId = "MAP_ROUTE101";
        const string eventId = "Route101_EventScript_BirchsBag";
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            LoadNative(copy, mapId);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            ShowEvent(eventId);
            await NextFrame();
            Verify(ActiveMap!, edited: false);
            Require(_eventActionType.IsItemDisabled(_eventActionType.GetItemIndex((int)EventActionKind.ChooseStarter)),
                "The old starter action is still available.");

            await Inspect<CampaignWarpAction>();
            Require(_eventUp.Disabled && _eventDown.Disabled, "Campaign warp must stay last.");
            await Inspect<ChoosePokemonAction>();
            var initial = EventProofControls<OptionButton>().Single(field => field.Name == "InitialCandidate");
            Require(initial.Selected == 1, "Unexpected initial candidate.");
            await Capture(Path.Combine(evidence, "starter-selection.png"));
            initial.Select(0);
            initial.EmitSignal(OptionButton.SignalName.ItemSelected, 0);

            await Inspect<WildBattleAction>();
            var switching = EventProofControls<CheckButton>().Single(field => field.Text == Tr("Allow party switching"));
            Require(!switching.ButtonPressed, "Switching should be unavailable.");
            await Capture(Path.Combine(evidence, "starter-encounter.png"));
            switching.ButtonPressed = true;
            ApplyEventDraft();
            Require(Dirty && !EventDialogOpen, $"Could not apply the encounter. {_eventNotice.Text}");
            Verify(ActiveMap!, edited: true);
            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Verify(ActiveMap!, edited: false);
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            Verify(ActiveMap!, edited: true);
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, "Failed to save the starter encounter.");
            LoadNative(copy, mapId);
            await NextFrame();
            Verify(ActiveMap!, edited: true);
            Require(ForgeWorkspace.Validate(_source!).Count == 0, "The encounter failed project validation.");
            string output = Path.Combine(evidence, "starter-package");
            ForgeWorkspace.Build(_source!, output);
            var package = NativePackage.Open(Path.Combine(output, NativeContentJson.PackageFileName));
            Verify(ForgeWorkspace.Map(package.Project, mapId), edited: true);
            GD.Print("STUDIO_STARTER PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Studio starter proof failed: {error}");
            GetTree().Quit(1);
        }

        async Task Inspect<T>() where T : NativeAction
        {
            int index = Array.FindIndex(CurrentEventActions(), action => action is T);
            Require(index >= 0, $"Missing {typeof(T).Name}.");
            _eventActionList.Select(index);
            _eventActionList.EnsureCurrentIsVisible();
            _eventActionList.EmitSignal(ItemList.SignalName.ItemSelected, index);
            await NextFrame();
        }

        void Verify(NativeMap map, bool edited)
        {
            var entry = map.Events.Single(item => item.Id == eventId);
            var selection = entry.Actions.OfType<ChoosePokemonAction>().Single();
            var encounter = entry.Actions.OfType<WildBattleAction>().Single();
            Require(entry.CampaignScript is null && selection.Options.Length == 3 && selection.IfCancelled is null &&
                selection.InitialSelection == (edited ? 0 : 1), "The native candidate configuration changed.");
            Require(encounter.AllowPartySwitch == edited && !encounter.AllowBag && !encounter.AllowEscape &&
                !encounter.AllowCapture && encounter.FleeOnLowPlayerHp && encounter.FirstBattle,
                "The encounter rules differ from the applied edit.");
        }
    }
}
