using Godot;
using Emerald.Application;

public partial class TraversalHost
{
    private CampaignOverlay001? _campaignOverlay;
    private int _pauseSelection;
    private bool _productPause => _fieldOptions008 is not null || _sourceSave008 != SourceSavePhase.Closed ||
        _session?.Events?.Menus001 is { IsOpen: true, EventOwned: false } || _campaignOverlay?.MenuVisible == true;
    private CampaignServicesOverlay001? _servicesOverlay001;
    private void SetupProductUi()
    {
        var layer=new CanvasLayer{Layer=95};_viewport.AddChild(layer);_campaignOverlay=new(){Options=_productOptions??new(),Bindings=_productBindings};layer.AddChild(_campaignOverlay);
        var servicesLayer=new CanvasLayer{Layer=96};_viewport.AddChild(servicesLayer);_servicesOverlay001=new();servicesLayer.AddChild(_servicesOverlay001);
    }
    private bool HandleProductPause(Key key,bool pressed)
    {
        if(!_normalCampaign||_campaignOverlay is null)return false;
        if(_productPause&&_campaignOverlay.ShowControls)
        {
            if(pressed&&key is Key.Z or Key.X or Key.Enter)CloseProductPause();
            return true;
        }
        if(_session.Events?.Menus001 is {} menus)
        {
            if (menus.Page == "Pokedex" && key is Key.Up or Key.Down)
            {
                if (key == Key.Up) _pokedexUpHeld002 = pressed;
                else _pokedexDownHeld002 = pressed;
                menus.SetPokedexHeldInput002(_pokedexUpHeld002, _pokedexDownHeld002);
                if (menus.Snapshot.Pokedex?.Page is PokedexPage002.List or PokedexPage002.Results)
                    return true; // The 60Hz UI task samples vertical keys, not OS echo.
            }
            if(!menus.IsOpen)
            {
                if(pressed && key==Key.Shift)
                {
                    bool accepted=_session.UseRegisteredKeyItem002().Accepted;
                    if(accepted)_held.Clear();
                    return true;
                }
                if(!pressed||key!=Key.Enter||_session.SaveBlockedReason is not null)return false;
                menus.OpenField(ShowFieldDeveloperOptions);_held.Clear();
                _sourceSounds005?.PlayUiCue013("SE_WIN_OPEN");
            }
            else if(pressed)
            {
                CampaignMenuCommand001? command=key switch{Key.Up=>CampaignMenuCommand001.Up,Key.Down=>CampaignMenuCommand001.Down,Key.Left=>CampaignMenuCommand001.Left,Key.Right=>CampaignMenuCommand001.Right,Key.Z=>CampaignMenuCommand001.Confirm,Key.X=>CampaignMenuCommand001.Cancel,Key.Enter when menus.Page is "Bag" or "Summary" or "Storage" or "Pokedex"=>CampaignMenuCommand001.Start,Key.Enter=>CampaignMenuCommand001.Cancel,Key.Shift=>CampaignMenuCommand001.Select,_=>null};
                if(command is{} c)
                {
                    bool fieldMenu=!menus.EventOwned;
                    long revision=menus.Snapshot.Revision;
                    int cues=_session.Events.Sounds?.Requests.Count??0;
                    bool screenOwnsAudio = menus.Page is "Pokedex" or "MailRead002";
                    if(menus.Handle(revision,c) && fieldMenu && !screenOwnsAudio && menus.Snapshot.Revision!=revision &&
                        cues==(_session.Events.Sounds?.Requests.Count??0) &&
                        c is not CampaignMenuCommand001.ConfirmReleased)
                        _sourceSounds005?.PlayUiCue013("SE_SELECT");
                }
            }
            else if(key==Key.Z&&menus.StorageGroupSelecting005)
                menus.Handle(menus.Snapshot.Revision,CampaignMenuCommand001.ConfirmReleased);
            UpdateServicesOverlay001();
            if(!menus.IsOpen)
            {
                _held.Clear();
                if(menus.SaveRequested)OpenSourceSave008();
                if(menus.OptionsRequested008)OpenFieldOptions008();
                if(menus.TakeDeveloperOptionsRequest())OpenFieldDeveloperOptions();
                if(menus.ControlsRequested){_campaignOverlay.ShowControls=true;_campaignOverlay.MenuVisible=true;}
            }
            return true;
        }
        if(!_productPause)
        {
            if(!pressed||key!=Key.Enter||_session.SaveBlockedReason is not null)return false;
            _held.Clear();_pauseSelection=0;_campaignOverlay.MenuVisible=true;_campaignOverlay.QueueRedraw();
            _sourceSounds005?.PlayUiCue013("SE_WIN_OPEN");return true;
        }
        if(!pressed)return true;
        if(key is Key.Up or Key.Down or Key.Z or Key.X or Key.Enter)_sourceSounds005?.PlayUiCue013("SE_SELECT");
        if(key is Key.Enter or Key.X){if(_campaignOverlay.ShowControls)_campaignOverlay.ShowControls=false;else CloseProductPause();}
        else if(_campaignOverlay.ShowControls){if(key==Key.Z)_campaignOverlay.ShowControls=false;}
        else if(key==Key.Up)_pauseSelection=(_pauseSelection+2)%3;
        else if(key==Key.Down)_pauseSelection=(_pauseSelection+1)%3;
        else if(key==Key.Z)
        {
            if(_pauseSelection==0)CloseProductPause();
            else if(_pauseSelection==1){CloseProductPause();OpenSourceSave008();}
            else _campaignOverlay.ShowControls=true;
        }
        _campaignOverlay.Selection=_pauseSelection;_campaignOverlay.QueueRedraw();return true;
    }
    private void CloseProductPause(){_held.Clear();_campaignOverlay!.MenuVisible=false;_campaignOverlay.ShowControls=false;}
    private void UpdateNativeCampaignDialogue()
    {
        if(_campaignOverlay is null)return;
        if (PresentSourceSave008()) return;
        _campaignOverlay.DialogueVisible=_dialoguePanel.Visible;_campaignOverlay.Dialogue=_dialogueText.Text;_campaignOverlay.DialogueLayoutText=_session.Events?.Snapshot.Dialogue?.Text??_dialogueText.Text;_campaignOverlay.ChoiceYes=_session.Events?.Choice?.Yes;
        _campaignOverlay.AuthoredChoice = _session.Events?.AuthoredChoice;
        if (_campaignOverlay.AuthoredChoice is { } choice)
        {
            _campaignOverlay.DialogueVisible = true;
            _campaignOverlay.Dialogue = _campaignOverlay.DialogueLayoutText = choice.Prompt;
        }
        _campaignOverlay.SourceRecoveryNarration005 = _session.Events?.Snapshot.Dialogue?.MessageId is
            "sText_PlayerScurriedToCenter" or "sText_PlayerScurriedBackHome";
        _campaignOverlay.QueueRedraw();_dialoguePanel.Visible=false;
        UpdateServicesOverlay001();
    }
    private void UpdateServicesOverlay001()
    {
        UpdateEasyChat002();
        UpdateFieldRegionMap008();
        var menu=_session.Events?.Menus001;
        if(_servicesOverlay001 is null)return;
        _servicesOverlay001.WindowFrame=_productOptions?.WindowFrame??0;
        var nickname=_session.Events?.Nickname;
        var nicknameView=nickname is null?null:nickname.Editor005.IsWaldaPhrase
            ?nickname.Editor005.WaldaSnapshot005():nickname.Editor005.Snapshot(_session.Party.Slots[nickname.Slot]!);
        var view=menu?.IsOpen==true?menu.Snapshot:null;
        PresentPokedexField002(view);
        PresentPokedex002(menu,view?.Pokedex);
        _servicesOverlay001.Present(view,nicknameView);
        if(menu?.IsOpen==true||nicknameView is not null)_campaignOverlay!.DialogueVisible=false;
    }
}
