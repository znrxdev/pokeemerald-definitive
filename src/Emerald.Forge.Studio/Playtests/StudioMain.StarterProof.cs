using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartStarterProof(string path, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            LoadNative(copy, ChooseStarterAction.MapId);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Services);
            await SetStarterSlot(explicitSelection: false);
            Require(HasExplicitStarter(ActiveMap!) == false, "The linked starter fallback was not restored.");
            await Click(_undoCommand.GetGlobalRect().GetCenter());
            Require(HasExplicitStarter(ActiveMap!), "Undo did not restore starter selection.");
            await Click(_redoCommand.GetGlobalRect().GetCenter());
            Require(!HasExplicitStarter(ActiveMap!), "Redo did not restore the linked fallback.");
            await SetStarterSlot(explicitSelection: true);
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, "Failed to save the starter action.");
            LoadNative(copy, ChooseStarterAction.MapId);
            await NextFrame();
            Require(HasExplicitStarter(ActiveMap!), "Reopened project lost its starter action.");
            Require(ForgeWorkspace.Validate(_source!).Count == 0, "The starter action failed project validation.");
            string output = Path.Combine(evidence, "starter-package");
            ForgeWorkspace.Build(_source!, output);
            var package = NativePackage.Open(Path.Combine(output, NativeContentJson.PackageFileName));
            Require(HasExplicitStarter(ForgeWorkspace.Map(package.Project, ChooseStarterAction.MapId)),
                "The package lost its starter action.");
            GD.Print("STUDIO_STARTER PASS");
            GetTree().Quit();

            async Task SetStarterSlot(bool explicitSelection)
            {
                await Click(_servicesButton.GetGlobalRect().GetCenter());
                var dialog = _servicesDialog ?? throw new InvalidOperationException("Route services did not open.");
                var control = (CheckButton)dialog.FindChild("ExplicitStarter", recursive: true, owned: false);
                Require(control is not null && control.ButtonPressed != explicitSelection, "Unexpected starter slot state.");
                await Capture(Path.Combine(evidence, explicitSelection ? "starter-linked.png" : "starter-explicit.png"));
                await Click((Vector2)dialog.Position + control!.GetGlobalRect().GetCenter());
                Require(control.ButtonPressed == explicitSelection, "Could not toggle the starter action.");
                dialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
                Require(!dialog.Visible, "Could not apply starter selection.");
                await NextFrame();
            }
        }
        catch (Exception error)
        {
            GD.PushError($"Studio starter proof failed: {error}");
            GetTree().Quit(1);
        }
    }

    private static bool HasExplicitStarter(NativeMap map) =>
        map.Events.Single(entry => entry.Id == ChooseStarterAction.EventId).Actions is [ChooseStarterAction];
}
