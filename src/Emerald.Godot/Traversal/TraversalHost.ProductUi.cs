using Godot;
using Emerald.Application;

public partial class TraversalHost
{
    private CampaignOverlay? _campaignOverlay;
    private int _pauseSelection;
    private bool _productPause => _fieldOptions is not null || _sourceSave != SourceSavePhase.Closed ||
        _session?.Events?.Menus is { IsOpen: true, EventOwned: false } || _campaignOverlay?.MenuVisible == true;
    private CampaignServicesOverlay? _servicesOverlay;
    private void SetupProductUi()
    {
        var layer=new CanvasLayer{Layer=95};_viewport.AddChild(layer);_campaignOverlay=new(){Options=_productOptions??new(),Bindings=_productBindings};layer.AddChild(_campaignOverlay);
        var servicesLayer=new CanvasLayer{Layer=96};_viewport.AddChild(servicesLayer);_servicesOverlay=new();servicesLayer.AddChild(_servicesOverlay);
    }
    private bool HandleProductPause(Key key,bool pressed)
    {
        if(!_normalCampaign||_campaignOverlay is null)return false;
        if(_productPause&&_campaignOverlay.ShowControls)
        {
            if(pressed&&key is Key.Z or Key.X or Key.Enter)CloseProductPause();
            return true;
        }
        if(_session.Events?.Menus is {} menus)
        {
            if (menus.Page == "Pokedex" && key is Key.Up or Key.Down)
            {
                if (key == Key.Up) _pokedexUpHeld = pressed;
                else _pokedexDownHeld = pressed;
                menus.SetPokedexHeldInput(_pokedexUpHeld, _pokedexDownHeld);
                if (menus.Snapshot.Pokedex?.Page is PokedexPage.List or PokedexPage.Results)
                    return true; // The 60Hz UI task samples vertical keys, not OS echo.
            }
            if(!menus.IsOpen)
            {
                if(pressed && key==Key.Shift)
                {
                    bool accepted=_session.UseRegisteredKeyItem().Accepted;
                    if(accepted)_held.Clear();
                    return true;
                }
                if(!pressed||key!=Key.Enter||_session.SaveBlockedReason is not null)return false;
                menus.OpenField(ShowFieldDeveloperOptions);_held.Clear();
                _sourceSounds?.PlayUiCue("SE_WIN_OPEN");
            }
            else if(pressed)
            {
                CampaignMenuCommand? command=key switch{Key.Up=>CampaignMenuCommand.Up,Key.Down=>CampaignMenuCommand.Down,Key.Left=>CampaignMenuCommand.Left,Key.Right=>CampaignMenuCommand.Right,Key.Z=>CampaignMenuCommand.Confirm,Key.X=>CampaignMenuCommand.Cancel,Key.Enter when menus.Page is "Bag" or "Summary" or "Storage" or "Pokedex"=>CampaignMenuCommand.Start,Key.Enter=>CampaignMenuCommand.Cancel,Key.Shift=>CampaignMenuCommand.Select,_=>null};
                if(command is{} c)
                {
                    bool fieldMenu=!menus.EventOwned;
                    long revision=menus.Snapshot.Revision;
                    int cues=_session.Events.Sounds?.Requests.Count??0;
                    bool screenOwnsAudio = menus.Page is "Pokedex" or "MailRead002";
                    if(menus.Handle(revision,c) && fieldMenu && !screenOwnsAudio && menus.Snapshot.Revision!=revision &&
                        cues==(_session.Events.Sounds?.Requests.Count??0) &&
                        c is not CampaignMenuCommand.ConfirmReleased)
                        _sourceSounds?.PlayUiCue("SE_SELECT");
                }
            }
            else if(key==Key.Z&&menus.StorageGroupSelecting)
                menus.Handle(menus.Snapshot.Revision,CampaignMenuCommand.ConfirmReleased);
            UpdateServicesOverlay();
            if(!menus.IsOpen)
            {
                _held.Clear();
                if(menus.SaveRequested)OpenSourceSave();
                if(menus.OptionsRequested)OpenFieldOptions();
                if(menus.TakeDeveloperOptionsRequest())OpenFieldDeveloperOptions();
                if(menus.ControlsRequested){_campaignOverlay.ShowControls=true;_campaignOverlay.MenuVisible=true;}
            }
            return true;
        }
        if(!_productPause)
        {
            if(!pressed||key!=Key.Enter||_session.SaveBlockedReason is not null)return false;
            _held.Clear();_pauseSelection=0;_campaignOverlay.MenuVisible=true;_campaignOverlay.QueueRedraw();
            _sourceSounds?.PlayUiCue("SE_WIN_OPEN");return true;
        }
        if(!pressed)return true;
        if(key is Key.Up or Key.Down or Key.Z or Key.X or Key.Enter)_sourceSounds?.PlayUiCue("SE_SELECT");
        if(key is Key.Enter or Key.X){if(_campaignOverlay.ShowControls)_campaignOverlay.ShowControls=false;else CloseProductPause();}
        else if(_campaignOverlay.ShowControls){if(key==Key.Z)_campaignOverlay.ShowControls=false;}
        else if(key==Key.Up)_pauseSelection=(_pauseSelection+2)%3;
        else if(key==Key.Down)_pauseSelection=(_pauseSelection+1)%3;
        else if(key==Key.Z)
        {
            if(_pauseSelection==0)CloseProductPause();
            else if(_pauseSelection==1){CloseProductPause();OpenSourceSave();}
            else _campaignOverlay.ShowControls=true;
        }
        _campaignOverlay.Selection=_pauseSelection;_campaignOverlay.QueueRedraw();return true;
    }
    private void CloseProductPause(){_held.Clear();_campaignOverlay!.MenuVisible=false;_campaignOverlay.ShowControls=false;}
    private void UpdateNativeCampaignDialogue()
    {
        if(_campaignOverlay is null)return;
        if (PresentSourceSave()) return;
        _campaignOverlay.DialogueVisible=_dialoguePanel.Visible;_campaignOverlay.Dialogue=_dialogueText.Text;_campaignOverlay.DialogueLayoutText=_session.Events?.Snapshot.Dialogue?.Text??_dialogueText.Text;_campaignOverlay.ChoiceYes=_session.Events?.Choice?.Yes;
        _campaignOverlay.AuthoredChoice = _session.Events?.AuthoredChoice;
        if (_campaignOverlay.AuthoredChoice is { } choice)
        {
            _campaignOverlay.DialogueVisible = true;
            _campaignOverlay.Dialogue = _campaignOverlay.DialogueLayoutText = choice.Prompt;
        }
        _campaignOverlay.SourceRecoveryNarration = _session.Events?.Snapshot.Dialogue?.MessageId is
            "sText_PlayerScurriedToCenter" or "sText_PlayerScurriedBackHome";
        _campaignOverlay.QueueRedraw();_dialoguePanel.Visible=false;
        UpdateServicesOverlay();
    }
    private void UpdateServicesOverlay()
    {
        UpdateEasyChat();
        UpdateFieldRegionMap();
        var menu=_session.Events?.Menus;
        if(_servicesOverlay is null)return;
        _servicesOverlay.WindowFrame=_productOptions?.WindowFrame??0;
        var nickname=_session.Events?.Nickname;
        var nicknameView=nickname is null?null:nickname.Editor.IsWaldaPhrase
            ?nickname.Editor.WaldaSnapshot():nickname.Editor.Snapshot(_session.Party.Slots[nickname.Slot]!);
        var view=menu?.IsOpen==true?menu.Snapshot:null;
        PresentPokedexField(view);
        PresentPokedex(menu,view?.Pokedex);
        _servicesOverlay.Present(view,nicknameView);
        if(menu?.IsOpen==true||nicknameView is not null)_campaignOverlay!.DialogueVisible=false;
    }
}
