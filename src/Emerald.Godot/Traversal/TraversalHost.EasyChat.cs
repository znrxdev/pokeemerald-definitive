using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private EasyChatOverlay? _easyChatOverlay;

    private bool HandleEasyChatInput(InputEventKey key, Key logical)
    {
        var events = _session.Events;
        var menu = events?.Menus;
        bool writingMail = menu?.IsWritingMail == true;
        string? owner = events?.EasyChatEditor?.Owner ?? events?.EasyChatChoice?.Owner;
        if (!writingMail && owner is null) return false;
        _held.Clear();
        if (key.Echo) return true;
        CampaignMenuCommand? command = logical switch
        {
            Key.Up => CampaignMenuCommand.Up,
            Key.Down => CampaignMenuCommand.Down,
            Key.Left => CampaignMenuCommand.Left,
            Key.Right => CampaignMenuCommand.Right,
            Key.Z => CampaignMenuCommand.Confirm,
            Key.X => CampaignMenuCommand.Cancel,
            Key.Enter => CampaignMenuCommand.Start,
            Key.Shift => CampaignMenuCommand.Select,
            _ => null
        };
        if (command is { } input)
        {
            if (writingMail) menu!.HandleMailEditor(input, key.Pressed);
            else events!.HandleEasyChat(owner!, input, key.Pressed);
        }
        return true;
    }

    private void UpdateEasyChat()
    {
        var choice = _session.Events?.EasyChatChoice;
        var editor = _session.Events?.Menus?.MailEditor ?? _session.Events?.EasyChatEditor;
        if (choice is not null || editor is not null)
        {
            _held.Clear();
            if (_easyChatOverlay is null)
            {
                var layer = new CanvasLayer { Layer = 97 };
                _viewport.AddChild(layer);
                _easyChatOverlay = new();
                layer.AddChild(_easyChatOverlay);
            }
        }
        _easyChatOverlay?.Present(choice, editor, _productOptions?.WindowFrame ?? 0);
    }
}
