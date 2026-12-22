using Emerald.Content;
using Emerald.Forge.Core;
using Godot;
using System.Text.Json;

namespace Emerald.Forge.Studio;

public sealed partial class StudioMain : Control
{
    private async void StartVariantsProof(string projectPath, string[] args)
    {
        try
        {
            string evidence = PrivateEvidence(args);
            string copy = CopyProofProject(projectPath, evidence);
            string mapId = Argument(args, "--map=") ?? throw new InvalidDataException("Select a map with cell variants.");
            LoadNative(copy, mapId);
            await NextFrame();
            var variants = ActiveMap!.CellVariants ?? throw new InvalidDataException("The map has no cell variants.");
            var expected = variants.Select(variant => variant with { WhenSet = !variant.WhenSet }).ToArray();
            EditCellVariants();
            await NextFrame();
            var dialog = GetNode<ConfirmationDialog>("CellVariantsDialog");
            var editor = (TextEdit)dialog.FindChild("CellVariantsEditor", true, false);
            editor.Text = JsonSerializer.Serialize(expected, NativeContentJson.Options);
            await Capture(Path.Combine(evidence, "cell-variants-editor.png"));
            dialog.EmitSignal(AcceptDialog.SignalName.Confirmed);
            await NextFrame();
            Require(Dirty && ActiveMap!.CellVariants![0].WhenSet == expected[0].WhenSet, "Studio did not apply the variant edit.");
            await Click(_save.GetGlobalRect().GetCenter());
            Require(!Dirty, "Studio did not save the variant edit.");
            LoadNative(copy, mapId);
            Require(ActiveMap!.CellVariants![0].WhenSet == expected[0].WhenSet, "The reopened map lost the variant edit.");
            Require(ForgeWorkspace.Validate(_source!).Count == 0, "Variant project failed validation.");
            string package = Path.Combine(evidence, "variant-package");
            Directory.CreateDirectory(package);
            await Click(_buildPackage.GetGlobalRect().GetCenter());
            Require(_packageChooser.Visible, "Studio did not offer a package folder.");
            _packageChooser.EmitSignal(FileDialog.SignalName.DirSelected, package);
            _packageChooser.Hide();
            var built = NativePackage.Open(Path.Combine(package, NativeContentJson.PackageFileName));
            Require(built.Project.Maps.Single(map => map.Id == mapId).CellVariants![0].WhenSet == expected[0].WhenSet,
                "The package lost the variant edit.");
            GD.Print("FORGE_STUDIO_VARIANTS PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError($"Forge Studio variants proof failed: {error}");
            GetTree().Quit(1);
        }
    }
}
