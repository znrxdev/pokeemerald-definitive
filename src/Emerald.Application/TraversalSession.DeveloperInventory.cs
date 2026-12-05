using Emerald.Core;

namespace Emerald.Application;

public sealed partial class TraversalSession
{
    private static readonly ItemId[] DeveloperKeyItems = [ItemId.MegaRing, ItemId.WailmerPail, ItemId.EscapeRope];

    public IReadOnlyList<CampaignItemDefinition001> DeveloperBagItems() => Enum.GetValues<ItemId>()
        .Where(IsDeveloperBagItem).Select(CampaignItemServices001.Describe)
        .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    public static bool CanDeveloperHoldItem(ItemId item)
    {
        if (!Enum.IsDefined(item) || SourceStorageReleaseRules005.IsMail(item)) return false;
        try
        {
            return CampaignItemServices001.Describe(item) is { OrdinaryTransferReviewed: true, Important: false,
                Pocket: "POCKET_ITEMS" or "POCKET_BERRIES" };
        }
        catch (KeyNotFoundException) { return false; }
    }

    private bool IsDeveloperBagItem(ItemId item)
    {
        if (!Enum.IsDefined(item)) return false;
        try
        {
            var definition = CampaignItemServices001.Describe(item);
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
        if (GameState.RegisteredKeyItem002 == item && GameState.Inventory.Count(item) == 0)
            GameState.RestoreRegisteredKeyItem002((ItemId)0);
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
