using Emerald.Core;

namespace Emerald.Application;

public sealed record CampaignMailPreviewView002(ItemId Item, int BackgroundFade, int SpriteFade, bool Ready);

public sealed partial class CampaignMenuSession001
{
    private enum MailPreviewPhase002 { Closed, LeaveBag, EnterReader, Ready, LeaveReader, ReturnBag }
    private MailPreviewPhase002 _mailPreviewPhase002;
    private SourcePaletteFade005? _mailPreviewFade002;

    private CampaignMailPreviewView002? MailPreviewSnapshot002() =>
        _mailPreviewPhase002 == MailPreviewPhase002.Closed ? null : new(
            _item, _mailPreviewFade002?.Background ?? 0, _mailPreviewFade002?.Sprites ?? 0,
            _mailPreviewPhase002 == MailPreviewPhase002.Ready);

    private void BeginMailPreview002()
    {
        // CHECK passes the item identity and SPECIES_NONE to ReadMail with hasText=FALSE.
        Set("Bag");
        _mailPreviewPhase002 = MailPreviewPhase002.LeaveBag;
        _mailPreviewFade002 = new(0, 16);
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
            case MailPreviewPhase002.LeaveBag:
                Set("MailRead002");
                _mailPreviewPhase002 = MailPreviewPhase002.EnterReader;
                _mailPreviewFade002 = new(16, 0);
                break;
            case MailPreviewPhase002.EnterReader:
                _mailPreviewPhase002 = MailPreviewPhase002.Ready;
                _mailPreviewFade002 = null;
                break;
            case MailPreviewPhase002.LeaveReader:
                Set("Bag");
                _mailPreviewPhase002 = MailPreviewPhase002.ReturnBag;
                _mailPreviewFade002 = new(16, 0);
                break;
            case MailPreviewPhase002.ReturnBag:
                _mailPreviewPhase002 = MailPreviewPhase002.Closed;
                _mailPreviewFade002 = null;
                break;
        }
        return true;
    }
}
