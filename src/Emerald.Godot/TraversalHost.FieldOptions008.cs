using Emerald.Application;
using Godot;
using System.Text.Json;

public partial class TraversalHost
{
    private FrontendSession? _fieldOptions008;
    private FrontendCanvas001? _fieldOptionsCanvas008;
    private ColorRect? _fieldOptionsBackdrop008;
    private FrontendPreferencesStore001? _fieldPreferences008;
    private GameKeyBindings001 _fieldBindings008=new();
    private bool _fieldControls008,_fieldCapture008;
    private int _fieldControlSelection008;

    private void OpenFieldOptions008()
    {
        if(_session.SaveBlockedReason is not null)throw new InvalidOperationException("Field options boundary is unsettled.");
        _fieldPreferences008=new(_launchStorage.PreferencesDirectory);
        try{_fieldPreferences008.Load();}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
        {GD.Print("FIELD_OPTIONS_CONFIG_REJECTED; existing file kept: "+ex.Message);return;}
        _fieldOptions008=FrontendSession.ForFieldOptions008(
            JsonSerializer.Deserialize<FrontendContent>(Godot.FileAccess.GetFileAsString("res://Frontend/content.json"))!,
            _productOptions??_session.EffectiveOptions008, _launchStorage.DeveloperMode);
        _fieldBindings008=_productBindings;_fieldControls008=_fieldCapture008=false;_fieldControlSelection008=0;
        _fieldOptionsCanvas008??=CreateFieldOptionsCanvas008();
        _fieldOptionsCanvas008.Session=_fieldOptions008;_fieldOptionsCanvas008.Notice="";
        _productPause=true;_held.Clear();RenderFieldOptions008();
    }

    private FrontendCanvas001 CreateFieldOptionsCanvas008()
    {
        var layer=new CanvasLayer{Layer=101};AddChild(layer);
        _fieldOptionsBackdrop008=new(){Size=Size,Color=Colors.Black,MouseFilter=MouseFilterEnum.Ignore};
        layer.AddChild(_fieldOptionsBackdrop008);
        var canvas=new FrontendCanvas001();layer.AddChild(canvas);
        void Layout()
        {
            _fieldOptionsBackdrop008.Size=Size;
            canvas.Scale=Size/FrontendCanvas001.LogicalSize;canvas.Position=Vector2.Zero;
        }
        Resized+=Layout;Layout();
        // Reuse the approved frontend at its own logical resolution, not a
        // resampled image in the smaller world SubViewport.
        return canvas;
    }

    private bool HandleFieldOptions008(InputEventKey key,Key physical)
    {
        if(_fieldOptions008 is not {} editor)return false;
        if(!key.Pressed||key.Echo)return true;
        var canvas=_fieldOptionsCanvas008!;
        if(_fieldCapture008)
        {
            if(physical==Key.Escape){_fieldCapture008=false;canvas.Notice="CANCELLED";}
            else try{_fieldBindings008=_fieldBindings008.Rebind((GameAction001)_fieldControlSelection008,physical.ToString());_fieldCapture008=false;canvas.Notice="KEY UPDATED";}
            catch(InvalidDataException){canvas.Notice="KEY IN USE / RESERVED";}
            if(!_fieldCapture008)_sourceSounds005?.PlayUiCue013("SE_SELECT");
            RenderFieldOptions008();return true;
        }
        var action=_fieldBindings008.Resolve(physical.ToString());
        if(action==GameAction001.L&&editor.Options.ButtonMode==ButtonMode001.LEqualsA)action=GameAction001.A;
        else if(editor.Options.ButtonMode==ButtonMode001.LR)
        {if(action==GameAction001.L)action=GameAction001.Left;else if(action==GameAction001.R)action=GameAction001.Right;}
        if(action is GameAction001.Up or GameAction001.Down or GameAction001.Left or GameAction001.Right
            or GameAction001.A or GameAction001.B or GameAction001.Start)
            _sourceSounds005?.PlayUiCue013("SE_SELECT");
        if(_fieldControls008)
        {
            if(action==GameAction001.Up)_fieldControlSelection008=(_fieldControlSelection008+9)%10;
            else if(action==GameAction001.Down)_fieldControlSelection008=(_fieldControlSelection008+1)%10;
            else if(action is GameAction001.A or GameAction001.Start){_fieldCapture008=true;canvas.Notice="";}
            else if(action==GameAction001.B){_fieldControls008=false;canvas.Notice="";}
        }
        else
        {
            if(action==GameAction001.Up)editor.MoveOption(-1);
            else if(action==GameAction001.Down)editor.MoveOption(1);
            else if(action==GameAction001.Left)editor.ChangeOption(-1);
            else if(action==GameAction001.Right)editor.ChangeOption(1);
            else if(action is GameAction001.A or GameAction001.Start)
            {
                if(editor.OptionSelection==FrontendSession.ControlsOptionIndex){_fieldControls008=true;_fieldControlSelection008=0;}
                else if(editor.EnterCodeSelected)OpenFieldDeveloperCode();
                else if(editor.OptionSelection==editor.SaveOptionIndex){CloseFieldOptions008();return true;}
                else editor.ChangeOption(1);
            }
            else if(action==GameAction001.B){CloseFieldOptions008();return true;}
        }
        RenderFieldOptions008();return true;
    }

    private void RenderFieldOptions008()
    {
        var canvas=_fieldOptionsCanvas008!;
        canvas.Visible=true;canvas.Controls=_fieldControls008;canvas.ControlSelection=_fieldControlSelection008;
        _fieldOptionsBackdrop008!.Visible=true;
        canvas.CapturingBinding=_fieldCapture008;canvas.Bindings=_fieldBindings008;canvas.QueueRedraw();
    }

    private void CloseFieldOptions008()
    {
        FrontendPreferences001 value;
        try
        {
            value=_fieldPreferences008!.Load() with { Options = _fieldOptions008!.Options, Bindings = _fieldBindings008 };
            _fieldPreferences008.Save(value);
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
        {_fieldOptionsCanvas008!.Notice="COULD NOT SAVE OPTIONS";_fieldOptionsCanvas008.QueueRedraw();GD.Print("FIELD_OPTIONS_SAVE_FAILED "+ex.Message);return;}
        _session.ApplyFieldOptions008(value.EffectiveOptions);
        _productOptions=value.EffectiveOptions;_productBindings=value.EffectiveBindings;
        if(GetTree().Root.GetNodeOrNull<OverworldSessionOwner>("OverworldSessionOwner") is {} owner)
        {owner.Options=_productOptions;owner.Bindings=_productBindings;}
        _campaignOverlay!.Options=_productOptions;_campaignOverlay.Bindings=_productBindings;
        _fieldOptions008=null;_fieldOptionsCanvas008!.Visible=false;
        _fieldOptionsBackdrop008!.Visible=false;
        _session.Events!.Menus001!.ReturnFromFieldOptions008(ShowFieldDeveloperOptions);
        _held.Clear();_productPause=true;UpdateServicesOverlay001();
    }
}
