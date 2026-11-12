#if DEBUG
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;
using System.Text.Json;

public partial class TraversalHost
{
    private int _orangeMailProofStep002, _orangeMailBagSlot002;
    private string? _orangeMailSeed002;

    private void DriveOrangeMailProof002()
    {
        var events = _session.Events!;
        var view = _session.Snapshot;
        if (view.Map != "MAP_PETALBURG_CITY_MART")
            throw new InvalidOperationException("Orange Mail proof expects the legal Petalburg Mart save.");
        _orangeMailSeed002 ??= ProfileProofSaveHash002();
        if (_route102ProofFrames % 8 != 0) return;

        if (events.Menus001 is { IsOpen: true, EventOwned: true } commerce)
        {
            DrivePetalburgShop002(commerce, ItemId.OrangeMail, 50);
            return;
        }
        if (events.IsActive)
        {
            if (events.CanConfirmDialogue) TrainerProofKey(Key.Z);
            return;
        }
        if (events.RequiresNeutralInput || _session.Lifecycle?.InputLocked == true) return;
        if (_petalburgShopStage002 == 0)
        {
            if (view is not { X: 1, Y: 5 }) throw new InvalidOperationException("Unexpected legal clerk approach.");
            InteractPetalburgProof002(Facing.Up);
            return;
        }
        if (_petalburgShopStage002 != 8) throw new InvalidOperationException("Purchase exited before the real transaction.");

        var menu = events.Menus001!;
        var bag = menu.Snapshot;
        switch (_orangeMailProofStep002)
        {
            case 0:
                if (!menu.IsOpen) { TrainerProofKey(Key.Enter); return; }
                if (bag.Page != "Pause") throw new InvalidOperationException("Expected the source field menu.");
                if (bag.Entries[bag.Selection] != "BAG") { TrainerProofKey(Key.Down); return; }
                TrainerProofKey(Key.Z);
                _orangeMailProofStep002++;
                break;
            case 1 when bag.Page == "Bag":
                if (bag.Pocket != 0) { TrainerProofKey(Key.Right); return; }
                if (bag.Selection >= bag.Items.Count || bag.Items[bag.Selection].Id != ItemId.OrangeMail)
                { TrainerProofKey(Key.Down); return; }
                _orangeMailBagSlot002 = bag.Selection;
                TrainerProofKey(Key.Z);
                _orangeMailProofStep002++;
                break;
            case 2 when bag.Page == "BagAction":
                if (bag.Entries[bag.Selection] != "CHECK") throw new InvalidOperationException("Source CHECK action is missing.");
                Capture("orange-mail-check");
                _orangeMailProofStep002++;
                break;
            case 3 when bag.Page == "BagAction":
                TrainerProofKey(Key.Z);
                _orangeMailProofStep002++;
                break;
            case 4:
                if (bag is not { Page: "MailRead002", MailPreview002.Ready: true }) return;
                Capture("orange-mail-paper");
                _orangeMailProofStep002++;
                break;
            case 5 when bag.Page == "MailRead002":
                TrainerProofKey(Key.X);
                _orangeMailProofStep002++;
                break;
            case 6 when bag.Page == "Bag":
                if (bag.MailPreview002 is not null) return;
                if (bag.Selection != _orangeMailBagSlot002 || bag.Items[bag.Selection].Id != ItemId.OrangeMail)
                    throw new InvalidOperationException("CHECK did not restore the selected source Bag row.");
                Capture("orange-mail-returned");
                _orangeMailProofStep002++;
                break;
            case 6: return; // The reader's fade still owns input.
            case 7:
                if (menu.IsOpen) { TrainerProofKey(Key.X); return; }
                FinishOrangeMailProof002();
                break;
            default: throw new InvalidOperationException($"Unexpected Orange Mail page {bag.Page}, step {_orangeMailProofStep002}");
        }
    }

    private void FinishOrangeMailProof002()
    {
        var state = _session.GameState;
        if (state.Inventory.Count(ItemId.OrangeMail) != _petalburgPurchaseCount002 + 1 ||
            state.Wallet.Money != _petalburgPurchaseMoney002 - 50 || state.RandomState != _petalburgPurchaseRandom002 ||
            ProfileProofSaveHash002() != _orangeMailSeed002)
            throw new InvalidOperationException("CHECK consumed mail, other resources or RNG, or changed the input save.");
        using var file = System.IO.File.Open(Path.Combine(_evidence!, "orange-mail-preview-result002.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, new
        {
            Status = "PASS_DIRECTED", Price = 50, Count = state.Inventory.Count(ItemId.OrangeMail),
            MoneyBefore = _petalburgPurchaseMoney002, MoneyAfter = state.Wallet.Money, state.RandomState,
            _session.GameState.PlayerIdentity, _session.Snapshot.Map, BagSelectionRestored = _orangeMailBagSlot002,
            CappedFps = Engine.MaxFps, SaveSha256 = _orangeMailSeed002, GameplayAutonomy = "NOT_TESTED"
        }, new JsonSerializerOptions { WriteIndented = true });
        GD.Print("ORANGE_MAIL_CHECK002 PASS");
        if (_route102ProofMode == "written-mail") _orangeMailProofStep002++;
        else FinishPokedexProcess002();
    }
}
#endif
