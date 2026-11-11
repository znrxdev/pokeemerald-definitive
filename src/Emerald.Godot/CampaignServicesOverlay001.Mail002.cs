using Emerald.Application;
using Emerald.Core;
using Godot;

public partial class CampaignServicesOverlay001
{
    private readonly Dictionary<PlayerAvatar, Texture2D> _orangeMail002 = [];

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
    }
}
