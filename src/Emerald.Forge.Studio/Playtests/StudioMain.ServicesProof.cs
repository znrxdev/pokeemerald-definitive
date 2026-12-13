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
            await SelectWorkspaceProof(Workspace.Services);
            await Click(_servicesButton.GetGlobalRect().GetCenter());
            await NextFrame();
            await Capture(Path.Combine(evidence, "oldale-scenes.png"));
            _servicesDialog!.Hide();
            var saved = ForgeWorkspace.Open(copy);
            Require(ForgeWorkspace.Map(saved.Project, mart).Shop!.Stock.All(tier => tier.Items[^1] == "ITEM_REPEL"),
                "An inventory was lost on reload.");
            ForgeWorkspace.Build(saved, Path.Combine(evidence, "shop-package"));
            GD.Print("STUDIO_SERVICES PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }
}
