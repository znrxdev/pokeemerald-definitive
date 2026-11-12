using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignMailPreviewView002(ItemId Item, int BackgroundFade, int SpriteFade, bool Ready,
    WrittenMail002? Letter = null);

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
    private WrittenMail002? _mailPreviewLetter002;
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

    private void BeginMailPreview002(ItemId item, string returnPage, WrittenMail002? letter)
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

        var initial = Enumerable.Repeat(SourceEasyChatCatalog002.EmptyWord, WrittenMail002.WordCount).ToArray();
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
}
