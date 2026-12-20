using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private async Task ProveDevonLetterReward()
    {
        const string receipt = "FLAG_FORGE_legacy-route104:delivered-steven-letter";
        var devon = new MapPosition("MAP_RUSTBORO_CITY_DEVON_CORP_3F", 18, 5);
        var steven = new MapPosition("MAP_GRANITE_CAVE_STEVENS_ROOM", 7, 9);
        var events = _session.Events!;
        var bag = _session.GameState.Inventory;
        await WaitForge(() => _session.SaveBlockedReason is null, "settle Continue");

        await Relocate(new MapPosition("MAP_RUSTBORO_CITY_DEVON_CORP_2F", 2, 2));
        long before = _session.Snapshot.StepId;
        Inject(nameof(Facing.Up));
        await WaitForge(() => _session.Snapshot.StepId > before, "take the stairs to Devon's president");
        Inject(null);
        await Talk("devon-audience", interact: false);
        if (bag.Count(ItemId.Letter) != 1 || _session.WorldSnapshot.Position.Map != devon.Map)
            throw new InvalidOperationException("Devon's campaign audience did not grant the letter.");
        await WalkForgeRoute(_session.Catalogue.Find(devon.Map)!, 18, 7);
        await ForgeStep(Facing.Up);
        await ForgeStep(Facing.Up);
        await FacePresident();
        await Talk("devon-before-letter");
        if (bag.Count(ItemId.ExpShare) != 0)
            throw new InvalidOperationException("Devon rewarded the player before Steven received the letter.");

        await Prepare(steven);
        await Talk("steven-letter");
        if (bag.Count(ItemId.Letter) != 0 || bag.Count(ItemId.SteelWingTm) != 1 ||
            !_session.WorldSnapshot.Flags.Contains(receipt))
            throw new InvalidOperationException("Steven's authored event did not complete the letter delivery.");

        await Relocate(devon);
        await FacePresident();
        await Talk("devon-letter-reward");
        await Talk("devon-letter-repeat");
        if (bag.Count(ItemId.ExpShare) != 1 || !_session.WorldSnapshot.Flags.Contains("FLAG_RECEIVED_EXP_SHARE"))
            throw new InvalidOperationException($"Devon left {bag.Count(ItemId.ExpShare)} Exp. Share. {events.Snapshot.LastResult}");
        var transfer = new Emerald.Application.CampaignItemServices(_session.GameState);
        if (!transfer.ChangeHeld(_session.Party.ActiveSlot, null, ItemId.ExpShare).Accepted ||
            _session.Party.Active?.HeldItem != ItemId.ExpShare)
            throw new InvalidOperationException("The reward could not be equipped as a held item.");
        await ForgeStep(Facing.Down);

        async Task FacePresident()
        {
            Inject(nameof(Facing.Left));
            await WaitForge(() => _session.Snapshot.Facing == Facing.Left, "face the Devon president");
            Inject(null);
            await WaitForge(() => _session.SaveBlockedReason is null, "settle the president interaction");
        }

        async Task Prepare(MapPosition position)
        {
            await Relocate(position);
            await ForgeCollision("Up", "Object");
        }

        async Task Relocate(MapPosition position)
        {
            _overworldOwner!.EnableDeveloperAccess();
            try { _session.TravelForDevelopment(position); }
            finally { _overworldOwner.DisableDeveloperAccess(); }
            await WaitForge(() => _session.SaveBlockedReason is null, "settle the prepared field position");
        }

        async Task Talk(string evidence, bool interact = true)
        {
            if (interact) TrainerProofKey(Key.Z);
            int messages = 0;
            do
            {
                await WaitForge(() => events.Snapshot.Dialogue is not null || _session.SaveBlockedReason is null,
                    "advance " + evidence, frameLimit: 600);
                if (events.Snapshot.Dialogue is not { } dialogue) break;
                await AcknowledgeForgeDialogue(dialogue.RawText, evidence + "-" + messages, settle: false);
                messages++;
                await WaitForge(() => events.Snapshot.Dialogue?.RawText != dialogue.RawText || _session.SaveBlockedReason is null,
                    "dismiss the acknowledged message in " + evidence, frameLimit: 900);
            } while (messages < 36);
            if (messages is 0 or >= 36)
                throw new InvalidOperationException("Unexpected dialogue count for " + evidence);
            await WaitForge(() => _session.SaveBlockedReason is null, "finish " + evidence);
            if (events.Snapshot.LastResult.StartsWith("EventFailed", StringComparison.Ordinal))
                throw new InvalidOperationException(events.Snapshot.LastResult);
        }
    }
}
