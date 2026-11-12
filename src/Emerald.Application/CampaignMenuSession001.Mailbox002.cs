using Emerald.Core;

namespace Emerald.Application;

public sealed partial class CampaignMenuSession001
{
    private int _mailboxSelection002, _mailboxScroll002, _mailboxSlot002;
    private WrittenMail002? _mailboxLetter002;

    private WrittenMail002?[] Mailbox002 => state.CampaignServices005?.Mailbox002 ?? [];
    private int[] MailboxSlots002() => Enumerable.Range(0, Mailbox002.Length)
        .Where(index => Mailbox002[index] is not null).ToArray();
    private string[] MailboxEntries002() => Mailbox002.OfType<WrittenMail002>()
        .Select(letter => letter.Author).Append("CANCEL").ToArray();

    private void OpenMailbox002()
    {
        if (!Mailbox002.Any(letter => letter is not null))
        {
            PcNotice005(SourcePcUi005.Text("gText_NoMailHere"), _page);
            return;
        }

        _mailboxSelection002 = _mailboxScroll002 = 0;
        _mailboxLetter002 = null;
        Set("Mailbox002");
    }

    private void ReturnMailbox002()
    {
        _mailboxLetter002 = null;
        int count = MailboxEntries002().Length;
        Set("Mailbox002");
        _selected = Math.Min(_mailboxSelection002, count - 1);
        _mailboxScroll002 = Math.Clamp(_mailboxScroll002, Math.Max(0, _selected - 7),
            Math.Min(_selected, Math.Max(0, count - 8)));
    }

    private bool HandleMailbox002(CampaignMenuCommand001 command)
    {
        if (_page is not ("Mailbox002" or "MailboxAction002" or "MailboxErase002")) return false;
        if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            bool down = command == CampaignMenuCommand001.Down;
            int old = _selected;
            if (_page == "Mailbox002")
                (_selected, _mailboxScroll002) = CampaignSourceUi001.BagListStep(
                    _selected, _mailboxScroll002, Entries.Length, down);
            else if (_page == "MailboxErase002")
                _selected = down ? 1 : 0;
            else _selected = (_selected + (down ? 1 : 3)) % 4;
            if (_selected == old) return true;
        }
        else if (command is CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel)
        {
            bool confirmed = command == CampaignMenuCommand001.Confirm;
            if (_page == "Mailbox002") SelectMailboxLetter002(confirmed);
            else if (_page == "MailboxAction002") SelectMailboxAction002(confirmed ? _selected : 3);
            else if (confirmed && _selected == 0)
            {
                var result = _items.MoveMailboxMailToBag002(_mailboxSlot002, _mailboxLetter002!);
                PcNotice005(result.Reason, "Mailbox002");
            }
            else ReturnMailbox002();
        }
        else return true;

        SourceSounds005?.Play(_eventOwner ?? "MAILBOX", "SE_SELECT");
        _revision++;
        return true;
    }

    private void SelectMailboxLetter002(bool confirmed)
    {
        var slots = MailboxSlots002();
        if (!confirmed || _selected == slots.Length)
        {
            _mailboxLetter002 = null;
            Set(_origin);
            return;
        }
        _mailboxSelection002 = _selected;
        _mailboxSlot002 = slots[_selected];
        _mailboxLetter002 = Mailbox002[_mailboxSlot002];
        Set("MailboxAction002");
    }

    private void SelectMailboxAction002(int selection)
    {
        var letter = _mailboxLetter002!;
        switch (selection)
        {
            case 0: BeginMailPreview002(letter.Item, "Mailbox002", letter); break;
            case 1: Set("MailboxErase002"); break;
            case 2:
                if (state.Party.Count == 0) PcNotice005("There is no\nPOKéMON.", "Mailbox002");
                else Set("MailboxGive002");
                break;
            case 3: ReturnMailbox002(); break;
        }
    }

    private void GiveMailboxLetter002(int recipient)
    {
        _partySlot = recipient;
        var result = _items.GiveMailboxMail002(_mailboxSlot002, _mailboxLetter002!, recipient);
        PartyNotice(result.Reason, "Mailbox002");
    }
}
