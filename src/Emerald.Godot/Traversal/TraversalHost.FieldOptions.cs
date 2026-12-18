using Emerald.Application;
using Godot;
using System.Text.Json;

public partial class TraversalHost
{
    private FrontendSession? _fieldOptions;
    private FrontendCanvas? _fieldOptionsCanvas;
    private ColorRect? _fieldOptionsBackdrop;
    private FrontendPreferencesStore? _fieldPreferences;
    private GameKeyBindings _fieldBindings=new();
    private bool _fieldControls,_fieldCapture;
    private int _fieldControlSelection;

    private void OpenFieldOptions()
    {
        if(_session.SaveBlockedReason is not null)throw new InvalidOperationException("Field options boundary is unsettled.");
        _fieldPreferences=new(_launchStorage.PreferencesDirectory);
        try{_fieldPreferences.Load();}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
        {GD.Print("FIELD_OPTIONS_CONFIG_REJECTED; existing file kept: "+ex.Message);return;}
        _fieldOptions=FrontendSession.ForFieldOptions(
            JsonSerializer.Deserialize<FrontendContent>(Godot.FileAccess.GetFileAsString("res://Frontend/content.json"))!,
            _productOptions??_session.EffectiveOptions);
        _fieldBindings=_productBindings;_fieldControls=_fieldCapture=false;_fieldControlSelection=0;
        _fieldOptionsCanvas??=CreateFieldOptionsCanvas();
        _fieldOptionsCanvas.Session=_fieldOptions;_fieldOptionsCanvas.Notice="";
        _held.Clear();RenderFieldOptions();
    }

    private FrontendCanvas CreateFieldOptionsCanvas()
    {
        var layer=new CanvasLayer{Layer=101};AddChild(layer);
        _fieldOptionsBackdrop=new(){Size=Size,Color=Colors.Black,MouseFilter=MouseFilterEnum.Ignore};
        layer.AddChild(_fieldOptionsBackdrop);
        var canvas=new FrontendCanvas();layer.AddChild(canvas);
        void Layout()
        {
            _fieldOptionsBackdrop.Size=Size;
            canvas.Scale=Size/FrontendCanvas.LogicalSize;canvas.Position=Vector2.Zero;
        }
        Resized+=Layout;Layout();
        // Reuse the approved frontend at its own logical resolution, not a
        // resampled image in the smaller world SubViewport.
        return canvas;
    }

    private bool HandleFieldOptions(InputEventKey key,Key physical)
    {
        if(_fieldOptions is not {} editor)return false;
        if(!key.Pressed||key.Echo)return true;
        var canvas=_fieldOptionsCanvas!;
        if(_fieldCapture)
        {
            if(physical==Key.Escape){_fieldCapture=false;canvas.Notice="CANCELLED";}
            else try{_fieldBindings=_fieldBindings.Rebind((GameAction)_fieldControlSelection,physical.ToString());_fieldCapture=false;canvas.Notice="KEY UPDATED";}
            catch(InvalidDataException){canvas.Notice="KEY IN USE / RESERVED";}
            if(!_fieldCapture)_sourceSounds?.PlayUiCue("SE_SELECT");
            RenderFieldOptions();return true;
        }
        var action=_fieldBindings.Resolve(physical.ToString());
        if(action==GameAction.L&&editor.Options.ButtonMode==ButtonMode.LEqualsA)action=GameAction.A;
        else if(editor.Options.ButtonMode==ButtonMode.LR)
        {if(action==GameAction.L)action=GameAction.Left;else if(action==GameAction.R)action=GameAction.Right;}
        if(action is GameAction.Up or GameAction.Down or GameAction.Left or GameAction.Right
            or GameAction.A or GameAction.B or GameAction.Start)
            _sourceSounds?.PlayUiCue("SE_SELECT");
        if (editor.ControlResetPending)
        {
            if (action is GameAction.A or GameAction.Start)
            {
                _fieldBindings = editor.FinishControlReset(true, _fieldBindings);
                canvas.Notice = "CONTROLS RESET";
            }
            else if (action == GameAction.B)
            {
                _fieldBindings = editor.FinishControlReset(false, _fieldBindings);
                canvas.Notice = "RESET CANCELLED";
            }
            RenderFieldOptions();
            return true;
        }
        if(_fieldControls)
        {
            if(action==GameAction.Up)_fieldControlSelection=(_fieldControlSelection+9)%10;
            else if(action==GameAction.Down)_fieldControlSelection=(_fieldControlSelection+1)%10;
            else if(action is GameAction.A or GameAction.Start){_fieldCapture=true;canvas.Notice="";}
            else if(action==GameAction.B){_fieldControls=false;canvas.Notice="";}
        }
        else
        {
            canvas.Notice = "";
            if(action==GameAction.Select)editor.MoveOptionTab();
            else if(action==GameAction.Up)editor.MoveOptionRow(-1);
            else if(action==GameAction.Down)editor.MoveOptionRow(1);
            else if(action==GameAction.Left)editor.ChangeOption(-1);
            else if(action==GameAction.Right)editor.ChangeOption(1);
            else if(action is GameAction.A or GameAction.Start)
            {
                if(editor.OptionSelection==FrontendSession.ControlsOptionIndex){_fieldControls=true;_fieldControlSelection=0;}
                else if(editor.OptionSelection==FrontendSession.ResetControlsOptionIndex)editor.BeginControlReset();
                else if(editor.EnterCodeSelected)OpenFieldDeveloperCode();
                else if(editor.OptionSelection==FrontendSession.SaveOptionIndex){CloseFieldOptions();return true;}
                else editor.ChangeOption(1);
            }
            else if(action==GameAction.B){CloseFieldOptions();return true;}
        }
        RenderFieldOptions();return true;
    }

    private void RenderFieldOptions()
    {
        GameAudioVolume.Apply(_fieldOptions!.Options);
        var canvas=_fieldOptionsCanvas!;
        canvas.Visible=true;canvas.Controls=_fieldControls;canvas.ControlSelection=_fieldControlSelection;
        _fieldOptionsBackdrop!.Visible=true;
        canvas.CapturingBinding=_fieldCapture;canvas.Bindings=_fieldBindings;canvas.QueueRedraw();
    }

    private void CloseFieldOptions()
    {
        FrontendPreferences value;
        try
        {
            value=_fieldPreferences!.Load() with { Options = _fieldOptions!.Options, Bindings = _fieldBindings };
            _fieldPreferences.Save(value);
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or NotSupportedException)
        {_fieldOptionsCanvas!.Notice="COULD NOT SAVE OPTIONS";_fieldOptionsCanvas.QueueRedraw();GD.Print("FIELD_OPTIONS_SAVE_FAILED "+ex.Message);return;}
        _session.ApplyFieldOptions(value.EffectiveOptions);
        _productOptions=value.EffectiveOptions;_productBindings=value.EffectiveBindings;
        if(GetTree().Root.GetNodeOrNull<OverworldSessionOwner>("OverworldSessionOwner") is {} owner)
        {owner.Options=_productOptions;owner.Bindings=_productBindings;}
        _campaignOverlay!.Options=_productOptions;_campaignOverlay.Bindings=_productBindings;
        _fieldOptions=null;_fieldOptionsCanvas!.Visible=false;
        _fieldOptionsBackdrop!.Visible=false;
        _session.Events!.Menus!.ReturnFromFieldOptions(ShowFieldDeveloperOptions);
        _held.Clear();UpdateServicesOverlay();
    }
}
