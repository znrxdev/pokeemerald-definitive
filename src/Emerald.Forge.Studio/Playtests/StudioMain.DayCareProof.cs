using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartDayCareProof(string path, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            const string map = "MAP_ROUTE117_POKEMON_DAY_CARE";
            const string attendant = "day-care-attendant";
            LoadNative(copy, map);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Events);
            ShowEvent(attendant);
            await NextFrame();
            var actions = CurrentEventActions();
            int index = Array.FindIndex(actions, action => action is DayCareAction);
            Require(index == actions.Length - 1, "The imported counter must end with an editable Day Care action.");
            SetEventActions(actions[..index]);
            RefreshEventActions(index - 1);
            _eventActionType.Select(_eventActionType.GetItemIndex((int)EventActionKind.DayCare));
            AddEventAction();
            Require(CurrentEventActions()[index] is DayCareAction, "Studio did not create a Day Care action.");
            await Capture(Path.Combine(evidence, "day-care-action.png"));
            ApplyEventDraft();
            Save();
            LoadNative(copy, map);
            var reopened = ForgeWorkspace.Open(copy);
            var output = Path.Combine(evidence, "day-care-package");
            ForgeWorkspace.Build(reopened, output);
            var built = NativePackage.Open(Path.Combine(output, NativeContentJson.PackageFileName));
            var clinic = ForgeWorkspace.Map(built.Project, map);
            Require(clinic.Events.Single(item => item.Id == attendant).Actions[index] is DayCareAction &&
                clinic.OnTransition?.VisitedFlag == "FLAG_LANDMARK_POKEMON_DAYCARE", "The package lost its service or landmark.");
            GD.Print("STUDIO_DAY_CARE PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Studio Day Care proof failed: {error}");
            GetTree().Quit(1);
        }
    }
}
