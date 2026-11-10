namespace Emerald.Application;

public sealed partial class CampaignMenuSession001
{
    private SourceTextPlayback? _fieldNoticeText002;

    private void FieldItemNotice002(string text)
    {
        Notice(text,"Bag");
        _fieldNoticeText002=new();
        _fieldNoticeText002.Load(text);
    }

    private string VisibleNotice002()
    {
        if(_fieldNoticeText002 is not {} playback || _page!="Notice")return _notice;
        // Original \l continues by scrolling the two-line bag message window.
        // Reuse the source text clock; never draw a third row over the frame.
        string[] lines=playback.Text[..playback.VisibleCharacters].Split('\n');
        return string.Join('\n',lines.Skip(Math.Max(0,lines.Length-2)));
    }
}
