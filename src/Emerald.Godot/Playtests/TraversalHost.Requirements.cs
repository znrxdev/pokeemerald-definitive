using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveRequirements(bool reload)
    {
        const string creek = "MAP_FORGE_CREEK";
        var field = _session.Catalogue.Find(creek)!;
        var bag = _session.GameState.Inventory;
        var events = _session.Events!;
        bool Delivered() => _session.WorldSnapshot.Flags.Contains(NativeWorldAdapter.FlagKey("delivered"));
        void CheckReward()
        {
            if (!Delivered() || bag.Count(ItemId.Potion) != 0 || bag.Count(ItemId.GreatBall) != 1)
                throw new InvalidOperationException("Incorrect delivery state or duplicate reward.");
        }

        async Task Denied(string image)
        {
            await WalkForgeRoute(field, 8, 7);
            Inject(nameof(Facing.Up));
            await WaitForge(() => events.IsActive, "activate the checkpoint");
            Inject(null);
            await WaitForge(() => events.Emotes.Any(p => p.ObjectId == "trail-keeper"), "show the guard reaction");
            await CaptureForgeViewport(image + "-reaction");
            await AcknowledgeForgeDialogue("Bring a badge and a GREAT BALL after helping me.", image);
            if (_session.Snapshot is not { X: 8, Y: 7 }) throw new InvalidOperationException("The gate failed to return the player.");
        }

        async Task Talk(string line, string image)
        {
            await WalkForgeRoute(field, 5, 7);
            await ForgeCollision("Up", "Object");
            await ForgeDialogue(line, image);
        }

        if (!reload)
        {
            if (Delivered()) throw new InvalidOperationException("Expected a fresh isolated project.");
            _session.RemoveDeveloperBagItem(ItemId.Potion, bag.Count(ItemId.Potion));
            _session.RemoveDeveloperBagItem(ItemId.GreatBall, bag.Count(ItemId.GreatBall));
            await Talk("I need a POTION.", "requirements-missing");
            await WalkForgeRoute(field, 6, 7);
            await WalkForgeRoute(field, 6, 3);
            var workshop = _session.Catalogue.Find("MAP_FORGE_WORKSHOP")!;
            await WalkForgeRoute(workshop, 5, 4);
            await ForgeCollision("Up", "Object");
            await ForgeDialogue("A Potion for your walk.", "requirements-supply");
            await WalkForgeRoute(workshop, 3, 5);
            await WalkForgeRoute(field, 6, 7);
            await Talk("A POTION! Thank you!", "requirements-delivery");
            CheckReward();
            _session.SetForgeTestBadge(5, false);
            await Denied("requirements-no-badge");
            _session.SetForgeTestBadge(5, true);
            _session.RemoveDeveloperBagItem(ItemId.GreatBall, 1);
            await Denied("requirements-no-ball");
            _session.AddDeveloperBagItem(ItemId.GreatBall, 1);
            CheckReward();
            await SaveForgeCampaignProof();
        }
        else
        {
            CheckReward();
            await Talk("Thank you again!", "requirements-repeat");
            CheckReward();
            await WalkForgeRoute(field, 8, 7);
            Inject(nameof(Facing.Up));
            await WaitForge(() => events.IsActive, "start the unlocked trial");
            Inject(null);
            await WaitForge(() => events.Snapshot.Dialogue?.RawText == "Wait here by the path. Ranger Vale is coming.",
                "reach the ranger introduction");
            if (_session.Snapshot.Y != 5) throw new InvalidOperationException("The gate did not open.");
            await CaptureForgeViewport("requirements-access");
            CheckReward();
        }
        GD.Print($"REQUIREMENTS PASS reload={reload}");
        _sourceSounds005?.PrepareProcessShutdown005();
        GetTree().Quit();
    }
}
