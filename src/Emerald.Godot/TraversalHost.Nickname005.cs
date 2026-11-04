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
        var menus=_session.Events?.Menus001;
        var story=_session.Events?.Nickname;
        var wild=_session.WildMenu;
        var editor=wild?.NicknameEditor006??menus?.BoxNameEditor005??menus?.NicknameEditor005??story?.Editor005;
        if(editor is null)return false;
        _held.Clear();
        if(!key.Pressed||editor.Complete)return true;
        Key physical=key.PhysicalKeycode!=Key.None?key.PhysicalKeycode:key.Keycode;
        Key command=ProductControls001.Normalize(_productBindings,physical,_productOptions);
        bool pokemonName = wild?.NicknameEditor006 == editor || menus?.NicknameEditor005 == editor
            || story?.Editor005 == editor && !editor.IsWaldaPhrase;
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
            CampaignMenuCommand001? action=command switch
            {
                Key.Up=>CampaignMenuCommand001.Up,Key.Down=>CampaignMenuCommand001.Down,
                Key.Left=>CampaignMenuCommand001.Left,Key.Right=>CampaignMenuCommand001.Right,
                Key.Z=>CampaignMenuCommand001.Confirm,Key.X=>CampaignMenuCommand001.Cancel,
                Key.Shift=>CampaignMenuCommand001.Select,_=>null
            };
            if(action is {} value)editor.Handle(value);
        }
        if(editor.Complete)
        {
            if(wild?.NicknameEditor006==editor)wild.SubmitCaptureNickname006(wild.Snapshot.ExecutionId,wild.Snapshot.Revision);
            else if(menus?.BoxNameEditor005==editor)menus.SubmitBoxName005(menus.Snapshot.Revision);
            else if(menus?.NicknameEditor005==editor)menus.SubmitSummaryNickname005(menus.Snapshot.Revision);
            else if(story is not null)_session.Events!.SubmitNickname(story.ExecutionId,editor.Result);
        }
        _inputEvents.Add(new{tick=_session.Snapshot.Tick+1,key=command.ToString(),physical=physical.ToString(),
            key.Unicode,key.CtrlPressed,origin="normal nickname keyboard → Application editor"});
        if(wild is not null)PresentBattle003();
        else UpdateServicesOverlay001();
        return true;
    }
}
