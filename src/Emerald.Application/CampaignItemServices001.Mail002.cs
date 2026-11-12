using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignItemServices001
{
    internal CampaignItemResult001 WriteHeldMail002(int slot, PartyPokemon expected, int bagSlot,
        string author, IReadOnlyList<ushort> words)
    {
        if (state.CampaignServices005 is null || state.PlayerIdentity is not { } identity ||
            slot is < 0 or >= PartyState.MaxPartySize || !ReferenceEquals(state.Party.Slots[slot], expected) ||
            expected.Origin005?.IsEgg == true || !SelectedStackFits008(ItemId.OrangeMail, 1, bagSlot))
            return new(false, "That MAIL can't be given.");
        var letter = new WrittenMail002(ItemId.OrangeMail, WrittenMail002.SpeciesOf(expected), author,
            identity.OriginalTrainerId, words);
        // The selected stack must still match, then source GIVE uses RemoveBagItem by identity.
        return ChangeHeldItem005(slot, null, letter.Item, letter);
    }

    internal CampaignItemResult001 TakeHeldMail002(int slot, bool toMailbox)
    {
        if (state.CampaignServices005 is not { } owner || slot is < 0 or >= PartyState.MaxPartySize ||
            state.Party.Slots[slot]?.HeldMail002 is not { } letter)
            return new(false, "There is no written MAIL.");
        int destination = -1;
        if (toMailbox)
        {
            destination = Array.FindIndex(owner.Mailbox002, row => row is null);
            if (destination < 0) return new(false, "Your PC's MAILBOX is full.");
        }
        else
        {
            if (!CanReturnMailPaper002(letter.Item)) return new(false, "There is no room in the BAG.");
        }
        if (destination >= 0) owner.Mailbox002[destination] = letter;
        else if (!state.Inventory.TryAdd(letter.Item, 1))
            throw new InvalidOperationException("BAG changed after mail preflight.");
        state.Party.UpdateSlot(slot, member => member with { HeldItem = null, HeldMail002 = null });
        return new(true, destination >= 0 ? "The MAIL was sent to your PC." : "MAIL was taken from the\nPOKéMON.");
    }

    internal CampaignItemResult001 MoveMailboxMailToBag002(int slot, WrittenMail002 expected)
    {
        if (MailboxFor002(slot, expected) is not { } mailbox)
            return new(false, "There is no written MAIL.");
        if (!CanReturnMailPaper002(expected.Item)) return new(false, "The BAG is full.");
        if (!state.Inventory.TryAdd(expected.Item, 1))
            throw new InvalidOperationException("BAG changed after mail preflight.");
        RemoveMailboxLetter002(mailbox, slot);
        return new(true, "The MAIL was returned to the BAG\nwith its message erased.");
    }

    internal CampaignItemResult001 GiveMailboxMail002(int slot, WrittenMail002 expected, int recipient)
    {
        if (MailboxFor002(slot, expected) is not { } mailbox)
            return new(false, "There is no written MAIL.");
        if (recipient is < 0 or >= PartyState.MaxPartySize || state.Party.Slots[recipient] is not { } member ||
            member.Origin005?.IsEgg == true)
            return new(false, "That MAIL can't be given.");
        if (member.HeldItem is not null)
            return new(false, "This POKéMON is holding an\nitem. It cannot hold MAIL.");

        var equipped = (member with { HeldItem = expected.Item, HeldMail002 = expected }).Validate();
        state.Party.UpdateSlot(recipient, _ => equipped);
        RemoveMailboxLetter002(mailbox, slot);
        return new(true, "MAIL was transferred from\nthe MAILBOX.");
    }

    private WrittenMail002?[]? MailboxFor002(int slot, WrittenMail002 expected)
    {
        var mailbox = state.CampaignServices005?.Mailbox002;
        return mailbox is not null && slot >= 0 && slot < mailbox.Length &&
            ReferenceEquals(mailbox[slot], expected) ? mailbox : null;
    }

    private bool CanReturnMailPaper002(ItemId item)
    {
        try { return state.Inventory.CanAdd(item, 1); }
        catch (NotSupportedException) { return false; }
    }

    private static void RemoveMailboxLetter002(WrittenMail002?[] mailbox, int slot)
    {
        mailbox[slot] = null;
        int destination = 0;
        for (int i = 0; i < mailbox.Length; i++)
            if (mailbox[i] is { } letter) mailbox[destination++] = letter;
        Array.Clear(mailbox, destination, mailbox.Length - destination);
    }
}
