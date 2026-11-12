using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignItemServices001
{
    /// <summary>The same party/BAG transaction also serves the existing boxed owner.
    /// The preview inventory is never published as a second live owner.</summary>
    public CampaignItemResult001 ChangeHeld005(int? partySlot,StorageSlot067? boxSlot,ItemId? item)
        => ChangeHeldItem005(partySlot, boxSlot, item, null);

    private CampaignItemResult001 ChangeHeldItem005(int? partySlot, StorageSlot067? boxSlot, ItemId? item,
        WrittenMail002? written)
    {
        if(partySlot.HasValue==boxSlot.HasValue)throw new ArgumentException("Select one existing Pokémon owner.");
        PartyPokemon member;
        if(partySlot is {} slot)
        {
            if(slot is <0 or >=PartyState.MaxPartySize||state.Party.Slots[slot] is not {} party)
                return new(false,"Select a POKéMON.");
            member=party;
        }
        else member=state.CampaignServices005?.Storage.Get(boxSlot!.Value)
            ??throw new InvalidOperationException("No Pokémon at the selected box slot.");
        if (member.HeldItem is { } equipped && SourceStorageReleaseRules005.IsMail(equipped))
            return new(false, "MAIL must be removed before\nholding an item.");
        if(item is {} give && written is null && (!Describe(give).OrdinaryTransferReviewed || SourceStorageReleaseRules005.IsMail(give)))
            return new(false,"That item can't be held.");
        if(item is null&&member.HeldItem is null)return new(false,"No item is held.");
        var candidate=InventoryState.FromCheckpoint104(state.Inventory.CaptureCheckpoint104());
        if(item is {} selected&&!candidate.TryRemove(selected,1))return new(false,"The item is no longer in the BAG.");
        if(member.HeldItem is {} old)
        {
            bool fits;
            try{fits=candidate.TryAdd(old,1);}catch(NotSupportedException){fits=false;}
            if(!fits)return new(false,"There is no room in the BAG.");
        }
        var updated=(member with{HeldItem=item, HeldMail002=written}).Validate();
        // No async boundary or second writer exists between preflight and publication.
        if(item is {} remove&&!state.Inventory.TryRemove(remove,1))throw new InvalidOperationException("BAG changed after held-item preflight.");
        if(member.HeldItem is {} prior&&!state.Inventory.TryAdd(prior,1))throw new InvalidOperationException("BAG changed after held-item preflight.");
        if(partySlot is {} target)state.Party.UpdateSlot(target,_=>updated);
        else state.CampaignServices005!.Storage.ReplaceFromPc005(boxSlot!.Value,member,updated);
        string name=member.Nickname??SpeciesCatalog.Get(member.Pokemon.Species).Name;
        string message=item is {} newItem?member.HeldItem is {} replaced
            ?$"The {Describe(replaced).Name} was taken and\nreplaced with the {Describe(newItem).Name}."
            :$"{name} was given the\n{Describe(newItem).Name} to hold."
            :$"Received the {Describe(member.HeldItem!.Value).Name}\nfrom {name}.";
        return new(true,message);
    }
}
