using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveBikeShop(bool reload)
    {
        var events = _session.Events!;
        var state = _session.GameState;
        const string shop = "MAP_MAUVILLE_CITY_BIKE_SHOP";
        var counter = new MapPosition(shop, 3, 5);
        if (_session.WorldSnapshot.Position != counter)
            throw new InvalidOperationException("Start beside the bicycle shop counter.");

        if (!reload)
        {
            int steps = _session.Snapshot.CompletedSteps;
            Inject(nameof(Facing.Left));
            await WaitForge(() => _session.Snapshot.Facing == Facing.Left, "face the shopkeeper");
            Inject(null);
            if (_session.Snapshot.CompletedSteps != steps)
                throw new InvalidOperationException("The shopkeeper did not block movement.");

            TrainerProofKey(Key.Z);
            await Choose("Yes");
            await Choose("Mach Bike");
            await DismissUntil(() => !events.IsActive && !events.RequiresNeutralInput, "receive the Mach Bike");
            if (state.Inventory.Count(ItemCatalog.MachBike) != 1 || state.Inventory.Count(ItemCatalog.AcroBike) != 0)
                throw new InvalidOperationException("The shop did not grant the chosen bicycle.");
            await ForgePauseEntry("BAG");
            var menus = events.Menus!;
            for (int i = 0; i < 5 && menus.Snapshot.Pocket != 4; i++) TrainerProofKey(Key.Right);
            string item = menus.Snapshot.Entries.First(label => label.Contains("Mach Bike", StringComparison.OrdinalIgnoreCase));
            await ChoosePokenavEntry(menus, item);
            await WaitForge(() => menus.Page == "BagAction", "open the bicycle actions");
            for (int i = 0; i < 4 && menus.Snapshot.Entries[menus.Snapshot.Selection] != "REGISTER"; i++)
                TrainerProofKey(Key.Right);
            if (menus.Snapshot.Entries[menus.Snapshot.Selection] != "REGISTER")
                throw new InvalidOperationException("The bicycle has no Bag registration action.");
            TrainerProofKey(Key.Z);
            for (int i = 0; i < 5 && menus.IsOpen; i++) TrainerProofKey(Key.X);
            await WaitForge(() => !menus.IsOpen, "close the Bag after registering");

            TrainerProofKey(Key.Z);
            await Choose("Yes");
            await DismissUntil(() => !events.IsActive && !events.RequiresNeutralInput, "finish the bicycle exchange");
            await SaveForgeCampaignProof();
        }

        if (state.Inventory.Count(ItemCatalog.AcroBike) != 1 || state.Inventory.Count(ItemCatalog.MachBike) != 0 ||
            state.RegisteredKeyItem != ItemCatalog.AcroBike ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_RECEIVED_BIKE"))
            throw new InvalidOperationException("The shop did not preserve the exchange, registration and gift flag.");
        await ForgeStep(Facing.Right);
        await CaptureForgeViewport(reload ? "bike-shop-reload" : "bike-shop-exchange");
        GD.Print($"FORGE_PLAYTEST PASS bike-shop{(reload ? "-reload" : "")}");
        GetTree().Quit();

        async Task Choose(string label)
        {
            await DismissUntil(() => events.AuthoredChoice is not null &&
                events.Snapshot.Dialogue?.TextComplete == true, $"show {label} in the shop menu");
            var choice = events.AuthoredChoice!;
            if (choice.Options[choice.Selection].Label != label)
                throw new InvalidOperationException($"The expected shop choice is missing: {label}.");
            await CaptureForgeViewport($"bike-shop-choice-{label.Replace(' ', '-')}");
            TrainerProofKey(Key.Z);
            await WaitForge(() => events.AuthoredChoice?.Revision != choice.Revision, "confirm the shop choice");
        }

        async Task DismissUntil(Func<bool> ready, string description)
        {
            for (int page = 0; page < 16; page++)
            {
                await WaitForge(() => ready() || events.CanConfirmDialogue &&
                    events.Snapshot.Dialogue?.TextComplete == true, description, frameLimit: 600);
                if (ready()) return;
                var line = events.Snapshot.Dialogue;
                TrainerProofKey(Key.Z);
                await WaitForge(() => ready() || events.Snapshot.Dialogue != line, "advance the shop dialogue");
            }
            throw new InvalidOperationException(description);
        }
    }
}
