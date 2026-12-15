using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignMailPreviewView002(ItemId Item, int BackgroundFade, int SpriteFade, bool Ready,
    WrittenMail? Letter = null);

public sealed partial class CampaignMenuSession001
{
    private const string MailEditorOwner002 = "FieldMail002";
    private const string RemoveMailFirst002 = "MAIL must be removed before\nholding an item.";
    private enum MailPreviewPhase002 { Closed, LeaveMenu, EnterReader, Ready, LeaveReader, ReturnMenu }
    private sealed record MailDraft002(EasyChatPhraseEditor002 Editor, PartyPokemon Recipient, int PartySlot,
        int BagSlot, string Author, string ReturnPage);

    private MailPreviewPhase002 _mailPreviewPhase002;
    private SourcePaletteFade005? _mailPreviewFade002;
    private ItemId _mailPreviewItem002;
    private WrittenMail? _mailPreviewLetter002;
    private string? _mailPreviewReturn002;
    private MailDraft002? _mailDraft002;

    public EasyChatEditorView002? MailEditor002 => _mailDraft002?.Editor.Snapshot;
    public bool IsWritingMail002 => _mailDraft002 is not null;

    private CampaignMailPreviewView002? MailPreviewSnapshot002() =>
        _mailPreviewPhase002 == MailPreviewPhase002.Closed ? null : new(
            _mailPreviewItem002, _mailPreviewFade002?.Background ?? 0, _mailPreviewFade002?.Sprites ?? 0,
            _mailPreviewPhase002 == MailPreviewPhase002.Ready, _mailPreviewLetter002);

    private void BeginMailPreview002()
    {
        // CHECK passes the item identity and SPECIES_NONE to ReadMail with hasText=FALSE.
        Set("Bag");
        BeginMailPreview002(_item, "Bag", null);
    }

    private void BeginMailPreview002(ItemId item, string returnPage, WrittenMail? letter)
    {
        _mailPreviewItem002 = item;
        _mailPreviewLetter002 = letter;
        _mailPreviewReturn002 = returnPage;
        _mailPreviewPhase002 = MailPreviewPhase002.LeaveMenu;
        _mailPreviewFade002 = new(0, 16);
    }

    private void BeginMailEditor002()
    {
        string destination = _givingFromParty ? "Party" : "Bag";
        if (state.CampaignServices005 is not { } services || state.PlayerIdentity is null ||
            playerName?.Invoke() is not { Length: > 0 } author || state.Party.Slots[_partySlot] is not { } member ||
            member.Origin005?.IsEgg == true)
        {
            PartyNotice("That MAIL can't be given.", destination);
            return;
        }

        var initial = Enumerable.Repeat(EasyChatCatalog.EmptyWord, WrittenMail.WordCount).ToArray();
        var editor = new EasyChatPhraseEditor002(MailEditorOwner002, EasyChatPurpose002.Mail, initial,
            SourceSceneSpecials.EasyChatUnlocksFor(services, hasFlag));
        _mailDraft002 = new(editor, member, _partySlot, _bagItemSlot008, author, destination);
        Set("MailWrite002");
    }

    public bool HandleMailEditor002(CampaignMenuCommand001 command, bool pressed)
    {
        if (_mailDraft002?.Editor.Input(command, pressed) != true) return false;
        SourceSounds005?.Play(MailEditorOwner002, "SE_SELECT");
        return true;
    }

    private bool TickMailEditor002()
    {
        if (_mailDraft002 is not { } draft) return false;
        if (draft.Editor.Tick()) SourceSounds005?.Play(MailEditorOwner002, "SE_SELECT");
        if (!draft.Editor.Finished) return true;

        _mailDraft002 = null;
        if (draft.Editor.Result == 1)
        {
            var result = _items.WriteHeldMail002(draft.PartySlot, draft.Recipient, draft.BagSlot,
                draft.Author, draft.Editor.ConfirmedPhrase);
            PartyNotice(result.Reason, draft.ReturnPage);
        }
        else if (draft.ReturnPage == "Party") ReturnToPartySlot(draft.PartySlot);
        else Set(draft.ReturnPage);
        return true;
    }

    private void OpenPartyMail002()
    {
        if (state.Party.Slots[_partySlot]?.HeldMail002 is null)
            PartyNotice("There is no written MAIL.", "Party");
        else Set("PartyMail002");
    }

    private void SelectPartyMail002(string action)
    {
        var letter = state.Party.Slots[_partySlot]!.HeldMail002!;
        if (action == "READ") BeginMailPreview002(letter.Item, "PartyAction", letter);
        else
        {
            _notice = "Send the removed MAIL to\nyour PC?";
            Set("MailSend002");
        }
    }

    private void ResolveTakeMail002(bool confirmed)
    {
        if (!confirmed)
        {
            if (_page == "MailSend002")
            {
                _notice = "If the MAIL is removed, the\nmessage will be lost. Okay?";
                Set("MailDiscard002");
            }
            else ReturnToPartySlot(_partySlot);
            return;
        }

        var result = _items.TakeHeldMail002(_partySlot, toMailbox: _page == "MailSend002");
        PartyNotice(result.Reason, "Party");
    }

    private bool HandleMailPreview002(CampaignMenuCommand001 command)
    {
        if (_mailPreviewPhase002 != MailPreviewPhase002.Ready ||
            command is not (CampaignMenuCommand001.Confirm or CampaignMenuCommand001.Cancel))
            return false;
        _mailPreviewPhase002 = MailPreviewPhase002.LeaveReader;
        _mailPreviewFade002 = new(0, 16);
        _revision++;
        return true;
    }

    private bool TickMailPreview002()
    {
        if (_mailPreviewPhase002 == MailPreviewPhase002.Closed) return false;
        if (_mailPreviewFade002 is not { } fade) return true;
        fade.Tick();
        _revision++;
        if (fade.Active) return true;

        switch (_mailPreviewPhase002)
        {
            case MailPreviewPhase002.LeaveMenu:
                Set("MailRead002");
                _mailPreviewPhase002 = MailPreviewPhase002.EnterReader;
                _mailPreviewFade002 = new(16, 0);
                break;
            case MailPreviewPhase002.EnterReader:
                _mailPreviewPhase002 = MailPreviewPhase002.Ready;
                _mailPreviewFade002 = null;
                break;
            case MailPreviewPhase002.LeaveReader:
                if (_mailPreviewReturn002 == "Mailbox002") ReturnMailbox002();
                else Set(_mailPreviewReturn002!);
                _mailPreviewPhase002 = MailPreviewPhase002.ReturnMenu;
                _mailPreviewFade002 = new(16, 0);
                break;
            case MailPreviewPhase002.ReturnMenu:
                EndMailUi002();
                break;
        }
        return true;
    }

    private void EndMailUi002()
    {
        _mailPreviewPhase002 = MailPreviewPhase002.Closed;
        _mailPreviewFade002 = null;
        _mailPreviewLetter002 = null;
        _mailPreviewReturn002 = null;
        _mailDraft002 = null;
    }

    private int _mailboxSelection002, _mailboxScroll002, _mailboxSlot002;
    private WrittenMail? _mailboxLetter002;

    private WrittenMail?[] Mailbox002 => state.CampaignServices005?.Mailbox002 ?? [];
    private int[] MailboxSlots002() => Enumerable.Range(0, Mailbox002.Length)
        .Where(index => Mailbox002[index] is not null).ToArray();
    private string[] MailboxEntries002() => Mailbox002.OfType<WrittenMail>()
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
