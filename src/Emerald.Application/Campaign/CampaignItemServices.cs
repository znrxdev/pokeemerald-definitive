using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignItemDefinition(ItemId Item, string Name, uint Price,
    string Pocket, string Description, bool OrdinaryTransferReviewed, string Source)
{
    public bool Important { get; init; }
    public bool SoldOut { get; init; }
}
public readonly record struct CampaignItemResult(bool Accepted, string Reason, uint MoneyChanged = 0)
{
    public ushort PendingPremierBonus { get; init; }
}

/// <summary>Transactions over existing Application owners. Menus and scripts
/// own their continuation; this service neither consumes RNG nor creates party,
/// bag or wallet snapshots as competing live state.</summary>
public sealed partial class CampaignItemServices(ApplicationGameState state)
{
    // Exact effective source projection: items.h Potion498/Antidote819/
    // ParalyzeHeal837/Awakening908, item.h I_PRICE=GEN_LATEST, general.h
    // GEN_LATEST=GEN_9. The old literal-price metadata importer excludes these
    // conditional rows, including Revive605 and Ether951.
    private static readonly CampaignItemDefinition[] EarlyMedicine =
    [
        new(ItemId.Potion, "Potion", 200, "POCKET_ITEMS", "Restores the HP of\na Pokémon by\n20 points.", true, "src/data/items.h:498; I_PRICE=GEN9"),
        new((ItemId)43, "Antidote", 200, "POCKET_ITEMS", "Heals a poisoned\nPokémon.", true, "src/data/items.h:819; I_PRICE=GEN9"),
        new(ItemId.ParalyzeHeal, "Paralyze Heal", 200, "POCKET_ITEMS", "Heals a paralyzed\nPokémon.", true, "src/data/items.h:837; I_PRICE=GEN9"),
        new((ItemId)47, "Awakening", 200, "POCKET_ITEMS", "Awakens a sleeping\nPokémon.", true, "src/data/items.h:908; I_PRICE=GEN9"),
        new(ItemId.Revive, "Revive", 2000, "POCKET_ITEMS", "Revives a fainted\nPokémon with half\nits HP.", true, "src/data/items.h:605; I_PRICE=GEN9"),
        new(ItemId.Ether, "Ether", 1200, "POCKET_ITEMS", "Restores the PP\nof a selected move\nby 10.", true, "src/data/items.h:951; I_PRICE=GEN9")
    ];

    // Effective Expansion configuration is GEN9. The source clerk retains its
    // original ordered list even when Escape Rope is a free, unique Key Item.
    private static readonly CampaignItemDefinition[] CampaignShopItems =
    [
        new(ItemId.GreatBall,"Great Ball",600,"POCKET_POKE_BALLS","A good Ball with a\nhigher catch rate\nthan a Poké Ball.",true,"src/data/items.h:71"),
        new(ItemId.SuperPotion,"Super Potion",700,"POCKET_ITEMS","Restores the HP of\na Pokémon by\n60 points.",true,"src/data/items.h:518; I_HEALTH_RECOVERY=GEN9"),
        new(ItemId.EscapeRope,"Escape Rope",0,"POCKET_KEY_ITEMS","Use to escape\ninstantly from a\ncave or a dungeon.",false,"src/data/items.h:2304; I_KEY_ESCAPE_ROPE=GEN9"){Important=true},
        new(ItemId.Repel,"Repel",400,"POCKET_ITEMS","Repels weak wild\nPokémon for 100\nsteps.",true,"src/data/items.h:2193; I_PRICE=GEN9"),
        new(ItemId.XSpeed,"X Speed",1000,"POCKET_ITEMS","Sharply raises the\nSpeed stat\nduring one battle.",true,"src/data/items.h:2433; B_X_ITEMS_BUFF=GEN9"),
        new(ItemId.XAttack,"X Attack",1000,"POCKET_ITEMS","Sharply raises the\nAttack stat\nduring one battle.",true,"src/data/items.h:2329; B_X_ITEMS_BUFF=GEN9"),
        new(ItemId.XDefense,"X Defense",2000,"POCKET_ITEMS","Sharply raises the\nDefense stat\nduring one battle.",true,"src/data/items.h:2355; B_X_ITEMS_BUFF=GEN9"),
        new(ItemId.OrangeMail,"Orange Mail",50,"POCKET_ITEMS","A Zigzagoon-print\nMail to be held by\na Pokémon.",false,"src/data/items.h:3876; Mail ownership requires its editor")
    ];

    public static CampaignItemDefinition Describe(ItemId item)
    {
        if (item == ItemId.PokeBall)
            return new(item, "Poké Ball", 200, "POCKET_POKE_BALLS",
                "A tool used for\ncatching wild\nPokémon.", true, "src/data/items.h:55");
        if (item == ItemId.PremierBall)
            return new(item, "Premier Ball", 20, "POCKET_POKE_BALLS",
                "A rare Ball made\nin commemoration\nof some event.", true, "src/data/items.h:119; I_PRICE=GEN9");
        if (item == MachineCatalog.CutHm)
            return new(item, "HM01 Cut", 0, "POCKET_TM_HM", "Teaches Cut to a\ncompatible Pokémon.",
                false, "include/constants/items.h:ITEM_HM01") { Important = true };
        if (item == MachineCatalog.FlashHm)
            return new(item, "HM05 Flash", 0, "POCKET_TM_HM", "Teaches Flash to a\ncompatible Pokémon.",
                false, "include/constants/items.h:ITEM_HM05") { Important = true };
        if (item == MachineCatalog.BulkUpTm)
            return new(item, "TM08 Bulk Up", 0, "POCKET_TM_HM", "Raises Attack and\nDefense.",
                false, "include/constants/items.h:ITEM_TM08");
        if (item == MachineCatalog.SludgeBombTm)
            return new(item, "TM36 Sludge Bomb", 0, "POCKET_TM_HM", "Teaches a poison-type attack.",
                false, "include/constants/tms_hms.h:SLUDGE_BOMB");
        if (item == ItemId.SteelWingTm)
            return new(item, "TM47 Steel Wing", 0, "POCKET_TM_HM", "A wing attack that\nmay raise Defense.",
                false, "include/constants/items.h:ITEM_TM47");
        if (item == ItemId.ShockWaveTm)
            return new(item, "TM34 Shock Wave", 0, "POCKET_TM_HM", "An electric attack\nthat never misses.",
                false, "include/constants/items.h:ITEM_TM34");
        if (item == ItemId.RockTombTm)
            return new(item, "TM39 Rock Tomb", 0, "POCKET_TM_HM", "Rock Tomb lowers\nthe target's Speed.",
                false, "include/constants/items.h:ITEM_TM39");
        if (item == ItemId.ExpShare)
            return new(item, "Exp. Share", 3000, "POCKET_ITEMS", "A held item that shares\nbattle experience.",
                true, "src/data/items.h:9794; I_EXP_SHARE_ITEM=GEN5; I_PRICE=GEN9");
        if (item == ItemId.RareCandy)
            return new(item, "Rare Candy", 0, "POCKET_ITEMS", "A candy for raising\na Pokémon's level.",
                false, "ITEM_RARE_CANDY");
        var early = EarlyMedicine.FirstOrDefault(row => row.Item == item);
        if (early is not null) return early;
        var shop = CampaignShopItems.FirstOrDefault(row => row.Item == item);
        if (shop is not null) return shop;
        if (BerryItemCatalog.TryGet(item,out var berry))
            return new(item,berry.Name,berry.Price,berry.Pocket,berry.Description,!berry.Important,$"src/data/items.h:{berry.SourceLine}")
            {Important=berry.Important};
        var metadata = ItemCatalog.Get((ushort)item);
        // Rows with reviewed ordinary transfer opt in explicitly. Metadata
        // alone grants no permission to discard or sell other items.
        return new(item, metadata.Name, metadata.Price, metadata.Pocket ?? "",
            metadata.Description ?? "", metadata.OrdinaryTransferReviewed, metadata.Source);
    }

    public static IReadOnlyList<CampaignItemDefinition> StockOldale(bool adventureStarted)
        => Array.AsReadOnly(SourceShopCatalog.Select("MAP_OLDALE_TOWN_MART",
            flag => adventureStarted && flag == "FLAG_ADVENTURE_STARTED")
            .Items.Select(ItemCatalog.ResolveRuntimeId).Select(Describe).ToArray());

    internal static bool CanTransferLooseItem(ItemId item)
    {
        // Bag and item PC contain unwritten stationery. Held mail uses a separate source callback.
        if (item == ItemId.OrangeMail) return true;
        try { return Describe(item).OrdinaryTransferReviewed; }
        catch (KeyNotFoundException) { return false; }
    }

    private static CampaignItemResult Rejected(string reason) => new(false, reason);

    public CampaignItemResult Deposit(ItemId item, ushort quantity, int? pocketSlot = null)
    {
        if (quantity == 0 || !CanTransferLooseItem(item)) return Rejected("Item transfer is not source-reviewed.");
        if (state.Inventory.Count(item) < quantity) return Rejected("Not enough items in the BAG.");
        if (!SelectedStackFits(item, quantity, pocketSlot)) return Rejected("Selected BAG stack changed.");
        if (!state.PcItems.CanAdd(item, quantity)) return Rejected("No room for items in the PC.");
        // All operations below are deterministic in this single-thread owner.
        if (!state.PcItems.TryAdd(item, quantity)) throw new InvalidOperationException("PC changed after transaction preflight.");
        if (!state.Inventory.TryRemove(item, quantity)) throw new InvalidOperationException("BAG changed after transaction preflight.");
        return new(true, "Items deposited.");
    }

    public CampaignItemResult Withdraw(int index, ushort quantity)
    {
        if (!state.PcItems.CanRemoveAt(index, quantity)) return Rejected("Invalid PC quantity or slot.");
        ItemId item = state.PcItems.Get(index).Item;
        bool fits;
        try { fits = state.Inventory.CanAdd(item, quantity); }
        catch (NotSupportedException) { return Rejected("This withdrawal requires unrepresented BAG stacks; nothing changed."); }
        if (!fits) return Rejected("There is no room in the BAG.");
        if (!state.Inventory.TryAdd(item, quantity)) throw new InvalidOperationException("BAG changed after transaction preflight.");
        if (!state.PcItems.TryRemoveAt(index, quantity)) throw new InvalidOperationException("PC changed after transaction preflight.");
        return new(true, "Items withdrawn.");
    }

    public CampaignItemResult Toss(int index, ushort quantity, bool confirmed)
    {
        if (!confirmed) return Rejected("Canceled.");
        if (!state.PcItems.CanRemoveAt(index, quantity)) return Rejected("Invalid PC quantity or slot.");
        if (!CanTransferLooseItem(state.PcItems.Get(index).Item)) return Rejected("This item cannot be discarded by the reviewed service.");
        _ = state.PcItems.TryRemoveAt(index, quantity);
        return new(true, "Items discarded.");
    }

    public CampaignItemResult BuyOldale(ItemId item, ushort quantity, bool adventureStarted)
        => Buy(StockOldale(adventureStarted).Select(row=>row.Item).ToArray(),item,quantity);

    public bool SoldOut(ItemId item) => Describe(item).Important &&
        (state.Inventory.Count(item)>0 || state.PcItems.Count(item)>0);

    public CampaignItemResult Buy(IReadOnlyList<ItemId> stock, ItemId item, ushort quantity)
    {
        if (!stock.Contains(item) || quantity == 0 || quantity > 999) return Rejected("The item is not in this shop's current stock.");
        var definition = Describe(item);
        if (SoldOut(item)) return Rejected("I'm sorry, but that item is sold out.");
        if (definition.Important && quantity != 1) return Rejected("An important item is sold one at a time.");
        uint price = definition.Price * quantity;
        if (price > state.Wallet.Money) return Rejected("You don't have enough money.");
        bool fits;
        try { fits = state.Inventory.CanAdd(item, quantity); }
        catch (NotSupportedException) { return Rejected("This purchase requires unrepresented BAG stacks; nothing changed."); }
        if (!fits) return Rejected("There is no room in the BAG.");
        ushort requestedBonus = definition.Pocket == "POCKET_POKE_BALLS" ? (ushort)(quantity / 10) : (ushort)0;
        if (requestedBonus > 0)
        {
            var candidate = InventoryState.FromCheckpoint(state.Inventory.CaptureCheckpoint());
            if (!candidate.TryAdd(item, quantity))
                throw new InvalidOperationException("Purchase preflight differs from the source BAG.");
            ushort bonus = (ushort)Math.Min(requestedBonus, candidate.FreeSpaceForItem(ItemId.PremierBall));
            if (!candidate.CanAdd(ItemId.PremierBall, bonus))
                throw new InvalidOperationException("Premier preflight differs from physical BAG space.");
        }
        if (!state.Inventory.TryAdd(item, quantity)) throw new InvalidOperationException("BAG changed after transaction preflight.");
        uint removed = state.Wallet.RemoveCapped(price);
        if (removed != price) throw new InvalidOperationException("Wallet changed after transaction preflight.");
        return new(true, "Here you are! Thank you!", price) { PendingPremierBonus = requestedBonus };
    }

    internal ushort AwardPremierBonus(ushort requested)
    {
        ushort amount = (ushort)Math.Min(requested, state.Inventory.FreeSpaceForItem(ItemId.PremierBall));
        if (amount > 0 && !state.Inventory.TryAdd(ItemId.PremierBall, amount))
            throw new InvalidOperationException("The BAG changed during the source mart continuation.");
        return amount;
    }

    private bool SelectedStackFits(ItemId item, ushort quantity, int? slot)
    {
        if (slot is null) return true;
        var stack = state.Inventory.PocketStacks(Describe(item).Pocket).ElementAtOrDefault(slot.Value);
        return stack is not null && stack.Item == item && stack.Quantity >= quantity;
    }

    // Source SELL and PC DEPOSIT call RemoveBagItem by identity; their selected
    // row limits the quantity picker, but removal starts at the first matching
    // pile. Only TOSS calls RemoveBagItemFromSlot directly.
    internal CampaignItemResult TossBag(string pocket, int slot, ItemId item, ushort quantity)
    {
        if (quantity == 0 || !CanTransferLooseItem(item) || Describe(item).Pocket != pocket ||
            !SelectedStackFits(item, quantity, slot) || !state.Inventory.TryRemovePocketStack(pocket, slot, quantity))
            return Rejected("This item cannot be discarded.");
        return new(true, "Items discarded.");
    }

    // include/constants/item.h ITEM_SELL_FACTOR=(GEN9?4:2), item.c958.
    internal static uint SalePrice(CampaignItemDefinition item, int quantity) => item.Price / 4 * (uint)quantity;

    public CampaignItemResult Sell(ItemId item, ushort quantity, int? pocketSlot = null)
    {
        if (quantity == 0 || !CanTransferLooseItem(item)) return Rejected("This item cannot be sold by the reviewed service.");
        var definition = Describe(item);
        if (definition.Price == 0 || state.Inventory.Count(item) < quantity ||
            !SelectedStackFits(item, quantity, pocketSlot)) return Rejected("Invalid sale quantity or unsellable item.");
        uint price = SalePrice(definition, quantity);
        if (!state.Inventory.TryRemove(item, quantity)) throw new InvalidOperationException("BAG changed after transaction preflight.");
        uint before = state.Wallet.Money;
        state.Wallet.AddCapped(price);
        return new(true, "Thank you!", state.Wallet.Money - before);
    }
}
