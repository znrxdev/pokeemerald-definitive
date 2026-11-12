using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private EasyChatOverlay002? _easyChatOverlay002;

    private bool HandleEasyChatInput002(InputEventKey key, Key logical)
    {
        var events = _session.Events;
        var menu = events?.Menus001;
        bool writingMail = menu?.IsWritingMail002 == true;
        string? owner = events?.EasyChatEditor002?.Owner ?? events?.EasyChatChoice002?.Owner;
        if (!writingMail && owner is null) return false;
        _held.Clear();
        if (key.Echo) return true;
        CampaignMenuCommand001? command = logical switch
        {
            Key.Up => CampaignMenuCommand001.Up,
            Key.Down => CampaignMenuCommand001.Down,
            Key.Left => CampaignMenuCommand001.Left,
            Key.Right => CampaignMenuCommand001.Right,
            Key.Z => CampaignMenuCommand001.Confirm,
            Key.X => CampaignMenuCommand001.Cancel,
            Key.Enter => CampaignMenuCommand001.Start,
            Key.Shift => CampaignMenuCommand001.Select,
            _ => null
        };
        if (command is { } input)
        {
            if (writingMail) menu!.HandleMailEditor002(input, key.Pressed);
            else events!.HandleEasyChat002(owner!, input, key.Pressed);
        }
        return true;
    }

    private void UpdateEasyChat002()
    {
        var choice = _session.Events?.EasyChatChoice002;
        var editor = _session.Events?.Menus001?.MailEditor002 ?? _session.Events?.EasyChatEditor002;
        if (choice is not null || editor is not null)
        {
            _held.Clear();
            if (_easyChatOverlay002 is null)
            {
                var layer = new CanvasLayer { Layer = 97 };
                _viewport.AddChild(layer);
                _easyChatOverlay002 = new();
                layer.AddChild(_easyChatOverlay002);
            }
        }
        _easyChatOverlay002?.Present(choice, editor, _productOptions?.WindowFrame ?? 0);
    }
}
