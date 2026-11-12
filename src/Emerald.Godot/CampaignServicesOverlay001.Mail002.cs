using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay001
{
    private readonly Dictionary<PlayerAvatar, Texture2D> _orangeMail002 = [];
    private static readonly Color MailInk002 = new("525252"), MailShadow002 = new("cecece");
    private long _mailboxEpoch002;

    private void DrawMailPreview002(CampaignMenuView001 view)
    {
        if (view.MailPreview002?.Item != ItemId.OrangeMail)
            throw new InvalidOperationException("Orange Mail artwork requires the matching source item.");
        if (!_orangeMail002.TryGetValue(view.Avatar, out var paper))
        {
            string avatar = view.Avatar == PlayerAvatar.May ? "may" : "brendan";
            paper = GD.Load<Texture2D>($"res://MailOriginal002/orange-{avatar}.png")
                ?? throw new InvalidDataException("The source Orange Mail paper is missing.");
            _orangeMail002.Add(view.Avatar, paper);
        }
        DrawTexture(paper, Vector2.Zero);
        if (view.MailPreview002.Letter is not { } letter) return;

        var clip = new Rect2(16, 24, 208, 120);
        int y = 35;
        for (int i = 0; i < letter.Words.Count; i += 2)
        {
            string first = EasyChatDisplayText002.Word(letter.Words[i]);
            string second = i + 1 < letter.Words.Count ? EasyChatDisplayText002.Word(letter.Words[i + 1]) : "";
            string line = first.Length == 0 ? second : second.Length == 0 ? first : first + " " + second;
            if (line.Length == 0) continue;
            _source.Text(this, line, 46, y, "normal", MailInk002, MailShadow002, clip);
            y += 16;
        }
        string signature = "From " + letter.Author;
        int x = 120 + Math.Max(0, (88 - _source.Measure(signature)) / 2);
        _source.Text(this, signature, x, 119, "normal", MailInk002, MailShadow002, clip);
    }

    private bool DrawSourceMailbox002(CampaignMenuView001 view)
    {
        if (view.Page == "Mailbox002")
        {
            const string title = "MAILBOX";
            _source.Window(this, new(8, 8, 64, 16), WindowFrame);
            SourceText(title, 8 + (64 - _source.Measure(title)) / 2, 9, standard: true);
            _source.Window(this, new(168, 8, 64, 144), WindowFrame);
            int start = view.MailboxScroll002;
            for (int index = start; index < Math.Min(start + 8, view.Entries.Count); index++)
                SourceText(view.Entries[index], 176, 17 + (index - start) * 16, standard: true);
            SourceCursor(168, 17 + (view.Selection - start) * 16, true);
            int offset = _source.ScrollOffset(_sourceTicks - _mailboxEpoch002);
            if (start > 0)
                DrawObjTexture005(_source.Texture("source-scroll-up"), new(192, 4 - offset));
            if (start + 8 < view.Entries.Count)
                DrawObjTexture005(_source.Texture("source-scroll-down"), new(192, 140 + offset));
            return true;
        }

        if (view.Page is not ("MailboxAction002" or "MailboxErase002")) return false;
        _source.Window(this, new(8, 120, 224, 32), WindowFrame);
        SourceText(view.SourcePcMessage!, 8, 121, standard: true);
        bool yesNo = view.Page == "MailboxErase002";
        int x = yesNo ? 168 : 8, y = yesNo ? 72 : 8;
        int width = yesNo ? 40 : (view.Entries.Max(label => _source.Measure(label)) + 15) / 8 * 8;
        _source.Window(this, new(x, y, width, view.Entries.Count * 16), WindowFrame);
        for (int i = 0; i < view.Entries.Count; i++)
            SourceText(view.Entries[i], x + 8, y + 1 + i * 16, standard: true);
        SourceCursor(x, y + 1 + view.Selection * 16, true);
        return true;
    }
}
