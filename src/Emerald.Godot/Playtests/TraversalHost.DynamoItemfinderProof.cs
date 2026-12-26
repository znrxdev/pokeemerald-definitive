using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDynamoItemfinder()
    {
        const string route = "MAP_ROUTE109";
        var events = _session.Events!;
        var game = _session.GameState;
        await PositionOfflineInteriorFixture(new(route, 9, 9));
        _overworldOwner!.EnableDeveloperAccess();
        try
        {
            if (game.Inventory.Count(ItemId.DowsingMachine) == 0)
                _session.AddDeveloperBagItem(ItemId.DowsingMachine, 1);
        }
        finally { _overworldOwner.DisableDeveloperAccess(); }

        var menu = events.Menus!;
        TrainerProofKey(Key.Enter);
        for (int move = 0; move < 12 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "BAG"; move++)
            TrainerProofKey(Key.Down);
        TrainerProofKey(Key.Z);
        for (int move = 0; move < 5 && menu.Snapshot.Pocket != 4; move++)
            TrainerProofKey(Key.Right);
        for (int move = 0; move < 15 && menu.Snapshot.Items.ElementAtOrDefault(menu.Snapshot.Selection)?.Id != ItemId.DowsingMachine; move++)
            TrainerProofKey(Key.Down);
        if (menu.Snapshot.Items.ElementAtOrDefault(menu.Snapshot.Selection)?.Id != ItemId.DowsingMachine)
            throw new InvalidOperationException("The Itemfinder is missing from the key items pocket.");
        TrainerProofKey(Key.Z);
        if (menu.Page != "BagAction") throw new InvalidOperationException("No Itemfinder action.");
        for (int move = 0; move < 5 && menu.Snapshot.Entries[menu.Snapshot.Selection] != "REGISTER"; move++)
            TrainerProofKey(Key.Right);
        TrainerProofKey(Key.Z);
        if (game.RegisteredKeyItem != ItemId.DowsingMachine) throw new InvalidOperationException("Itemfinder registration failed.");
        for (int move = 0; move < 5 && menu.IsOpen; move++) TrainerProofKey(Key.X);
        int before = game.Inventory.Count(ItemId.GreatBall);
        await Search("detected", "itemfinder-nearby");
        if (_session.Snapshot.Facing != Facing.Down)
            throw new InvalidOperationException("The search did not point toward the hidden Great Ball.");

        await ForgeStep(Facing.Down);
        var position = _session.WorldSnapshot.Position;
        TrainerProofKey(Key.Shift);
        await WaitForge(() => events.MovementPoses.Any(pose => pose.ObjectId == "PLAYER"), "show detector spin");
        await CaptureForgeViewport("itemfinder-spin");
        await WaitForge(() => events.Snapshot.Dialogue?.Text.Contains("beneath") == true, "show on-top reaction");
        if (_session.WorldSnapshot.Position != position || _session.Snapshot.Facing != Facing.Down ||
            game.Inventory.Count(ItemId.GreatBall) != before)
            throw new InvalidOperationException("The reaction moved the player or collected the hidden item.");
        await CaptureForgeViewport("itemfinder-on-top");
        await AdvanceMuseumUntil(() => _session.SaveBlockedReason is null, "finish on-top search");

        await ForgeStep(Facing.Up);
        Inject(nameof(Facing.Down));
        await WaitForge(() => _session.Snapshot.Facing == Facing.Down, "face the hidden item");
        Inject(null);
        await WaitForge(() => _session.SaveBlockedReason is null, "settle before interaction");
        TrainerProofKey(Key.Z);
        await AdvanceMuseumUntil(() => game.Inventory.Count(ItemId.GreatBall) == before + 1 &&
            _session.SaveBlockedReason is null, "collect hidden Great Ball");
        await Search("nothing", "itemfinder-collected");
        await ForgeStep(Facing.Right);

        async Task Search(string expected, string capture)
        {
            await WaitForge(() => _session.SaveBlockedReason is null && !events.RequiresNeutralInput && !menu.IsOpen,
                "settle input before the search");
            TrainerProofKey(Key.Shift);
            await WaitForge(() => events.Snapshot.Dialogue?.Text.Contains(expected) == true, "show Itemfinder result");
            await CaptureForgeViewport(capture);
            await AdvanceMuseumUntil(() => _session.SaveBlockedReason is null, "finish Itemfinder search");
        }
    }
}
