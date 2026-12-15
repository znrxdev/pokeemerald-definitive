using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignMailPreviewView(ItemId Item, int BackgroundFade, int SpriteFade, bool Ready,
    WrittenMail? Letter = null);

public sealed partial class CampaignMenuSession
{
    private const string MailEditorOwner = "FieldMail002";
    private const string RemoveMailFirst = "MAIL must be removed before\nholding an item.";
    private enum MailPreviewPhase { Closed, LeaveMenu, EnterReader, Ready, LeaveReader, ReturnMenu }
    private sealed record MailDraft(EasyChatPhraseEditor Editor, PartyPokemon Recipient, int PartySlot,
        int BagSlot, string Author, string ReturnPage);

    private MailPreviewPhase _mailPreviewPhase;
    private SourcePaletteFade? _mailPreviewFade;
    private ItemId _mailPreviewItem;
    private WrittenMail? _mailPreviewLetter;
    private string? _mailPreviewReturn;
    private MailDraft? _mailDraft;

    public EasyChatEditorView? MailEditor => _mailDraft?.Editor.Snapshot;
    public bool IsWritingMail => _mailDraft is not null;

    private CampaignMailPreviewView? MailPreviewSnapshot() =>
        _mailPreviewPhase == MailPreviewPhase.Closed ? null : new(
            _mailPreviewItem, _mailPreviewFade?.Background ?? 0, _mailPreviewFade?.Sprites ?? 0,
            _mailPreviewPhase == MailPreviewPhase.Ready, _mailPreviewLetter);

    private void BeginMailPreview()
    {
        // CHECK passes the item identity and SPECIES_NONE to ReadMail with hasText=FALSE.
        Set("Bag");
        BeginMailPreview(_item, "Bag", null);
    }

    private void BeginMailPreview(ItemId item, string returnPage, WrittenMail? letter)
    {
        _mailPreviewItem = item;
        _mailPreviewLetter = letter;
        _mailPreviewReturn = returnPage;
        _mailPreviewPhase = MailPreviewPhase.LeaveMenu;
        _mailPreviewFade = new(0, 16);
    }

    private void BeginMailEditor()
    {
        string destination = _givingFromParty ? "Party" : "Bag";
        if (state.CampaignServices is not { } services || state.PlayerIdentity is null ||
            playerName?.Invoke() is not { Length: > 0 } author || state.Party.Slots[_partySlot] is not { } member ||
            member.Origin005?.IsEgg == true)
        {
            PartyNotice("That MAIL can't be given.", destination);
            return;
        }

        var initial = Enumerable.Repeat(EasyChatCatalog.EmptyWord, WrittenMail.WordCount).ToArray();
        var editor = new EasyChatPhraseEditor(MailEditorOwner, EasyChatPurpose.Mail, initial,
            SourceSceneSpecials.EasyChatUnlocksFor(services, hasFlag));
        _mailDraft = new(editor, member, _partySlot, _bagItemSlot, author, destination);
        Set("MailWrite002");
    }

    public bool HandleMailEditor(CampaignMenuCommand command, bool pressed)
    {
        if (_mailDraft?.Editor.Input(command, pressed) != true) return false;
        SourceSounds?.Play(MailEditorOwner, "SE_SELECT");
        return true;
    }

    private bool TickMailEditor()
    {
        if (_mailDraft is not { } draft) return false;
        if (draft.Editor.Tick()) SourceSounds?.Play(MailEditorOwner, "SE_SELECT");
        if (!draft.Editor.Finished) return true;

        _mailDraft = null;
        if (draft.Editor.Result == 1)
        {
            var result = _items.WriteHeldMail(draft.PartySlot, draft.Recipient, draft.BagSlot,
                draft.Author, draft.Editor.ConfirmedPhrase);
            PartyNotice(result.Reason, draft.ReturnPage);
        }
        else if (draft.ReturnPage == "Party") ReturnToPartySlot(draft.PartySlot);
        else Set(draft.ReturnPage);
        return true;
    }

    private void OpenPartyMail()
    {
        if (state.Party.Slots[_partySlot]?.HeldMail002 is null)
            PartyNotice("There is no written MAIL.", "Party");
        else Set("PartyMail002");
    }

    private void SelectPartyMail(string action)
    {
        var letter = state.Party.Slots[_partySlot]!.HeldMail002!;
        if (action == "READ") BeginMailPreview(letter.Item, "PartyAction", letter);
        else
        {
            _notice = "Send the removed MAIL to\nyour PC?";
            Set("MailSend002");
        }
    }

    private void ResolveTakeMail(bool confirmed)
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

        var result = _items.TakeHeldMail(_partySlot, toMailbox: _page == "MailSend002");
        PartyNotice(result.Reason, "Party");
    }

    private bool HandleMailPreview(CampaignMenuCommand command)
    {
        if (_mailPreviewPhase != MailPreviewPhase.Ready ||
            command is not (CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel))
            return false;
        _mailPreviewPhase = MailPreviewPhase.LeaveReader;
        _mailPreviewFade = new(0, 16);
        _revision++;
        return true;
    }

    private bool TickMailPreview()
    {
        if (_mailPreviewPhase == MailPreviewPhase.Closed) return false;
        if (_mailPreviewFade is not { } fade) return true;
        fade.Tick();
        _revision++;
        if (fade.Active) return true;

        switch (_mailPreviewPhase)
        {
            case MailPreviewPhase.LeaveMenu:
                Set("MailRead002");
                _mailPreviewPhase = MailPreviewPhase.EnterReader;
                _mailPreviewFade = new(16, 0);
                break;
            case MailPreviewPhase.EnterReader:
                _mailPreviewPhase = MailPreviewPhase.Ready;
                _mailPreviewFade = null;
                break;
            case MailPreviewPhase.LeaveReader:
                if (_mailPreviewReturn == "Mailbox002") ReturnMailbox();
                else Set(_mailPreviewReturn!);
                _mailPreviewPhase = MailPreviewPhase.ReturnMenu;
                _mailPreviewFade = new(16, 0);
                break;
            case MailPreviewPhase.ReturnMenu:
                EndMailUi();
                break;
        }
        return true;
    }

    private void EndMailUi()
    {
        _mailPreviewPhase = MailPreviewPhase.Closed;
        _mailPreviewFade = null;
        _mailPreviewLetter = null;
        _mailPreviewReturn = null;
        _mailDraft = null;
    }

    private int _mailboxSelection, _mailboxScroll, _mailboxSlot;
    private WrittenMail? _mailboxLetter;

    private WrittenMail?[] Mailbox => state.CampaignServices?.Mailbox ?? [];
    private int[] MailboxSlots() => Enumerable.Range(0, Mailbox.Length)
        .Where(index => Mailbox[index] is not null).ToArray();
    private string[] MailboxEntries() => Mailbox.OfType<WrittenMail>()
        .Select(letter => letter.Author).Append("CANCEL").ToArray();

    private void OpenMailbox()
    {
        if (!Mailbox.Any(letter => letter is not null))
        {
            PcNotice(SourcePcUi.Text("gText_NoMailHere"), _page);
            return;
        }

        _mailboxSelection = _mailboxScroll = 0;
        _mailboxLetter = null;
        Set("Mailbox002");
    }

    private void ReturnMailbox()
    {
        _mailboxLetter = null;
        int count = MailboxEntries().Length;
        Set("Mailbox002");
        _selected = Math.Min(_mailboxSelection, count - 1);
        _mailboxScroll = Math.Clamp(_mailboxScroll, Math.Max(0, _selected - 7),
            Math.Min(_selected, Math.Max(0, count - 8)));
    }

    private bool HandleMailbox(CampaignMenuCommand command)
    {
        if (_page is not ("Mailbox002" or "MailboxAction002" or "MailboxErase002")) return false;
        if (command is CampaignMenuCommand.Up or CampaignMenuCommand.Down)
        {
            bool down = command == CampaignMenuCommand.Down;
            int old = _selected;
            if (_page == "Mailbox002")
                (_selected, _mailboxScroll) = CampaignSourceUi.BagListStep(
                    _selected, _mailboxScroll, Entries.Length, down);
            else if (_page == "MailboxErase002")
                _selected = down ? 1 : 0;
            else _selected = (_selected + (down ? 1 : 3)) % 4;
            if (_selected == old) return true;
        }
        else if (command is CampaignMenuCommand.Confirm or CampaignMenuCommand.Cancel)
        {
            bool confirmed = command == CampaignMenuCommand.Confirm;
            if (_page == "Mailbox002") SelectMailboxLetter(confirmed);
            else if (_page == "MailboxAction002") SelectMailboxAction(confirmed ? _selected : 3);
            else if (confirmed && _selected == 0)
            {
                var result = _items.MoveMailboxMailToBag(_mailboxSlot, _mailboxLetter!);
                PcNotice(result.Reason, "Mailbox002");
            }
            else ReturnMailbox();
        }
        else return true;

        SourceSounds?.Play(_eventOwner ?? "MAILBOX", "SE_SELECT");
        _revision++;
        return true;
    }

    private void SelectMailboxLetter(bool confirmed)
    {
        var slots = MailboxSlots();
        if (!confirmed || _selected == slots.Length)
        {
            _mailboxLetter = null;
            Set(_origin);
            return;
        }
        _mailboxSelection = _selected;
        _mailboxSlot = slots[_selected];
        _mailboxLetter = Mailbox[_mailboxSlot];
        Set("MailboxAction002");
    }

    private void SelectMailboxAction(int selection)
    {
        var letter = _mailboxLetter!;
        switch (selection)
        {
            case 0: BeginMailPreview(letter.Item, "Mailbox002", letter); break;
            case 1: Set("MailboxErase002"); break;
            case 2:
                if (state.Party.Count == 0) PcNotice("There is no\nPOKéMON.", "Mailbox002");
                else Set("MailboxGive002");
                break;
            case 3: ReturnMailbox(); break;
        }
    }

    private void GiveMailboxLetter(int recipient)
    {
        _partySlot = recipient;
        var result = _items.GiveMailboxMail(_mailboxSlot, _mailboxLetter!, recipient);
        PartyNotice(result.Reason, "Mailbox002");
    }
}
