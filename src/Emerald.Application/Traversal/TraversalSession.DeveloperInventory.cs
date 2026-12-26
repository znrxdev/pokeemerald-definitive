using Emerald.Core;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private static readonly ItemId[] DeveloperKeyItems =
        [ItemId.MegaRing, ItemId.WailmerPail, ItemId.EscapeRope, ItemId.DowsingMachine, ItemCatalog.MachBike, ItemCatalog.AcroBike];

    public IReadOnlyList<CampaignItemDefinition> DeveloperBagItems() => ItemCatalog.DefinedItems
        .Where(IsDeveloperBagItem).Select(CampaignItemServices.Describe)
        .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    public static bool CanDeveloperHoldItem(ItemId item)
    {
        if (!Enum.IsDefined(item) || SourceStorageReleaseRules.IsMail(item)) return false;
        try
        {
            return CampaignItemServices.Describe(item) is { OrdinaryTransferReviewed: true, Important: false,
                Pocket: "POCKET_ITEMS" or "POCKET_BERRIES" };
        }
        catch (KeyNotFoundException) { return false; }
    }

    private bool IsDeveloperBagItem(ItemId item)
    {
        if (!ItemCatalog.IsDefined(item)) return false;
        try
        {
            var definition = CampaignItemServices.Describe(item);
            return (definition.Pocket != "POCKET_KEY_ITEMS" || DeveloperKeyItems.Contains(item)) &&
                GameState.Inventory.CanAdd(item, 0);
        }
        catch (Exception error) when (error is NotSupportedException or KeyNotFoundException) { return false; }
    }

    public void AddDeveloperBagItem(ItemId item, ushort quantity)
    {
        RequireDeveloperField();
        if (!IsDeveloperBagItem(item) || quantity == 0)
            throw new InvalidOperationException(DeveloperText.ItemUnavailable);
        var bag = GameState.Inventory;
        if (DeveloperKeyItems.Contains(item) && (quantity != 1 || bag.Count(item) > 0))
            throw new InvalidOperationException(DeveloperText.KeyItemLimit);
        if (!bag.TryAdd(item, quantity)) throw new InvalidOperationException(DeveloperText.NeedBagSpace);
    }

    public void RemoveDeveloperBagItem(ItemId item, ushort quantity)
    {
        RequireDeveloperField();
        if (!IsDeveloperBagItem(item) || quantity == 0 || !GameState.Inventory.TryRemove(item, quantity))
            throw new InvalidOperationException(DeveloperText.CannotRemoveItem);
        if (GameState.RegisteredKeyItem == item && GameState.Inventory.Count(item) == 0)
            GameState.RestoreRegisteredKeyItem((ItemId)0);
        if (MountedBike is { } mounted && BikeKindOf(item) == mounted)
            ReconcileBikeMount();
    }

    public void SetDeveloperMoney(uint amount)
    {
        RequireDeveloperField();
        if (amount > WalletState.MaxMoney) throw new ArgumentOutOfRangeException(nameof(amount));
        var wallet = GameState.Wallet;
        if (amount > wallet.Money) wallet.TryAdd(amount - wallet.Money);
        else wallet.RemoveCapped(wallet.Money - amount);
    }
}
