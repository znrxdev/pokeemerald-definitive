using Emerald.Core;

namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    /// <summary>Null means an older save did not record this field. Zero is a known source ITEM_NONE.</summary>
    public ItemId? RegisteredKeyItem {get;private set;}

    internal static void ValidateRegisteredKeyItem(ItemId? item)
    {
        if(item is null || (ushort)item.Value==0)return;
        if(CampaignItemServices.Describe(item.Value).Pocket!="POCKET_KEY_ITEMS")
            throw new InvalidDataException("The registered identity is not a source Key Item.");
    }

    internal void RestoreRegisteredKeyItem(ItemId? item)
    {
        ValidateRegisteredKeyItem(item);
        RegisteredKeyItem=item;
    }

    internal void ToggleRegisteredKeyItem(ItemId item)
    {
        ValidateRegisteredKeyItem(item);
        if((ushort)item==0 || Inventory.Count(item)==0)
            throw new InvalidOperationException("Register requires the selected owned Key Item.");
        RegisteredKeyItem=RegisteredKeyItem==item?(ItemId)0:item;
    }
}
