using Emerald.Core;

namespace Emerald.Application;

public sealed partial class ApplicationGameState
{
    /// <summary>Null means an older save did not record this field. Zero is a known source ITEM_NONE.</summary>
    public ItemId? RegisteredKeyItem002 {get;private set;}

    internal static void ValidateRegisteredKeyItem002(ItemId? item)
    {
        if(item is null || (ushort)item.Value==0)return;
        if(CampaignItemServices001.Describe(item.Value).Pocket!="POCKET_KEY_ITEMS")
            throw new InvalidDataException("The registered identity is not a source Key Item.");
    }

    internal void RestoreRegisteredKeyItem002(ItemId? item)
    {
        ValidateRegisteredKeyItem002(item);
        RegisteredKeyItem002=item;
    }

    internal void ToggleRegisteredKeyItem002(ItemId item)
    {
        ValidateRegisteredKeyItem002(item);
        if((ushort)item==0 || Inventory.Count(item)==0)
            throw new InvalidOperationException("Register requires the selected owned Key Item.");
        RegisteredKeyItem002=RegisteredKeyItem002==item?(ItemId)0:item;
    }
}
