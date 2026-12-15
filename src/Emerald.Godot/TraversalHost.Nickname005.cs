using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private static void NicknamePhysicalKey005(Key physical,bool control=false)
    {
        Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=physical,Keycode=physical,CtrlPressed=control,Pressed=true});
        Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=physical,Keycode=physical,CtrlPressed=control,Pressed=false});
        Input.FlushBufferedEvents();
    }
    private bool HandleNicknameKey005(InputEventKey key)
    {
        var menus=_session.Events?.Menus;
        var story=_session.Events?.Nickname;
        var wild=_session.WildMenu;
        var editor=wild?.CaptureNicknameEditor??menus?.BoxNameEditor??menus?.NicknameEditor??story?.Editor;
        if(editor is null)return false;
        _held.Clear();
        if(!key.Pressed||editor.Complete)return true;
        Key physical=key.PhysicalKeycode!=Key.None?key.PhysicalKeycode:key.Keycode;
        Key command=ProductControls001.Normalize(_productBindings,physical,_productOptions);
        bool pokemonName = wild?.CaptureNicknameEditor == editor || menus?.NicknameEditor == editor
            || story?.Editor == editor && !editor.IsWaldaPhrase;
        if(pokemonName)
        {
            if(physical==Key.Escape)editor.Abandon();
            else if(physical is Key.Enter or Key.KpEnter)
            {
                if(!key.CtrlPressed&&!key.AltPressed&&!key.MetaPressed)editor.Submit();
            }
            else if(physical==Key.Backspace)editor.Delete();
            else if(!key.CtrlPressed&&!key.AltPressed&&!key.MetaPressed&&key.Unicode is >0 and <=65535)
                editor.Type((char)key.Unicode);
        }
        else if(physical==Key.Escape)editor.Abandon();
        else if(physical is Key.Enter or Key.KpEnter)
        {
            if(key.CtrlPressed)editor.Activate();
            else editor.Submit();
        }
        else if(physical==Key.Backspace)editor.Delete();
        else if(physical==Key.Tab)editor.ChangePage();
        else if(key.Unicode is >0 and <=65535)editor.Type((char)key.Unicode);
        else
        {
            CampaignMenuCommand? action=command switch
            {
                Key.Up=>CampaignMenuCommand.Up,Key.Down=>CampaignMenuCommand.Down,
                Key.Left=>CampaignMenuCommand.Left,Key.Right=>CampaignMenuCommand.Right,
                Key.Z=>CampaignMenuCommand.Confirm,Key.X=>CampaignMenuCommand.Cancel,
                Key.Shift=>CampaignMenuCommand.Select,_=>null
            };
            if(action is {} value)editor.Handle(value);
        }
        if(editor.Complete)
        {
            if(wild?.CaptureNicknameEditor==editor)wild.SubmitCaptureNickname(wild.Snapshot.ExecutionId,wild.Snapshot.Revision);
            else if(menus?.BoxNameEditor==editor)menus.SubmitBoxName(menus.Snapshot.Revision);
            else if(menus?.NicknameEditor==editor)menus.SubmitSummaryNickname(menus.Snapshot.Revision);
            else if(story is not null)_session.Events!.SubmitNickname(story.ExecutionId,editor.Result);
        }
        RecordNicknameKey(key, command, physical);
        if(wild is not null)PresentBattle();
        else UpdateServicesOverlay001();
        return true;
    }
}
