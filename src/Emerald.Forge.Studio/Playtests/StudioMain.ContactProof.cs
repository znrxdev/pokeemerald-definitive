using Emerald.Content;
using Emerald.Forge.Core;
using Godot;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain
{
    private async void StartContactProof(string path, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(path, evidence);
            const string gym = "MAP_MAUVILLE_CITY_GYM";
            const string trainer = "gym-wattson";
            LoadNative(copy, gym);
            await NextFrame();
            await SelectWorkspaceProof(Workspace.Battles);
            ShowTrainerDefinitions();
            SelectTrainerById(trainer);
            await NextFrame();
            var original = Contact();
            Require(_matchCall.ButtonPressed && _contactLocation.Text == original.Location &&
                _contactFlag.Text == original.RegistrationFlag && _contactPages.Text.Split('\n').SequenceEqual(original.Pages),
                "The trainer form lost the contact's registration, location or pages.");
            await Capture(Path.Combine(evidence, "trainer-contact.png"));
            _matchCall.ButtonPressed = false;
            ApplyTrainerDraft();
            Require(!_trainerDialog.Visible && CurrentTrainer().MatchCall is null, "Removing the contact failed.");
            Undo();
            Require(Contact() == original, "Undo did not restore the contact.");
            Redo();
            Require(CurrentTrainer().MatchCall is null, "Redo did not remove the contact.");

            ShowTrainerDefinitions();
            SelectTrainerById(trainer);
            _matchCall.ButtonPressed = true;
            _contactLocation.Text = original.Location;
            _contactFlag.Text = original.RegistrationFlag ?? "";
            _contactPages.Text = string.Join('\n', original.Pages);
            ApplyTrainerDraft();
            Require(!_trainerDialog.Visible, "Editing the contact failed. " + _trainerNotice.Text);
            Save();
            LoadNative(copy, gym);
            var output = Path.Combine(evidence, "contact-package");
            ForgeWorkspace.Build(_source!, output);
            var package = NativePackage.Open(Path.Combine(output, NativeContentJson.PackageFileName));
            var saved = package.Project.Trainers!.Single(item => item.Id == trainer).MatchCall;
            Require(saved is not null && saved.RegistrationFlag == original.RegistrationFlag &&
                saved.Location == original.Location && saved.Pages.SequenceEqual(original.Pages),
                "The built package lost the edited contact.");
            GD.Print("STUDIO_CONTACT PASS");
            GetTree().Quit();

            NativeTrainerDefinition CurrentTrainer() => _source!.Project.Trainers!.Single(item => item.Id == trainer);
            NativeTrainerContact Contact() => CurrentTrainer().MatchCall ?? throw new InvalidDataException("Missing contact.");
        }
        catch (Exception error)
        {
            GD.PushError($"Studio contact proof failed: {error}");
            GetTree().Quit(1);
        }
    }
}
