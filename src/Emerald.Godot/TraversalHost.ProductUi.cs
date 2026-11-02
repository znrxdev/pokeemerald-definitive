using Godot;

public partial class TraversalHost
{
    private CampaignOverlay001? _campaignOverlay;
    private bool _productPause;private int _pauseSelection;
    private void SetupProductUi()
    {
        var layer=new CanvasLayer{Layer=95};_viewport.AddChild(layer);_campaignOverlay=new(){Options=_productOptions??new(),Bindings=_productBindings};layer.AddChild(_campaignOverlay);
    }
    private bool HandleProductPause(Key key,bool pressed)
    {
        if(!_normalCampaign||_campaignOverlay is null)return false;
        if(!_productPause)
        {
            if(!pressed||key!=Key.Enter||_session.SaveBlockedReason is not null)return false;
            _productPause=true;_held.Clear();_pauseSelection=0;_campaignOverlay.MenuVisible=true;_campaignOverlay.QueueRedraw();return true;
        }
        if(!pressed)return true;
        if(key is Key.Enter or Key.X){if(_campaignOverlay.ShowControls)_campaignOverlay.ShowControls=false;else CloseProductPause();}
        else if(_campaignOverlay.ShowControls){if(key==Key.Z)_campaignOverlay.ShowControls=false;}
        else if(key==Key.Up)_pauseSelection=(_pauseSelection+2)%3;
        else if(key==Key.Down)_pauseSelection=(_pauseSelection+1)%3;
        else if(key==Key.Z)
        {
            if(_pauseSelection==0)CloseProductPause();
            else if(_pauseSelection==1){HandleGameSaveKey(Key.F5);CloseProductPause();}
            else _campaignOverlay.ShowControls=true;
        }
        _campaignOverlay.Selection=_pauseSelection;_campaignOverlay.QueueRedraw();return true;
    }
    private void CloseProductPause(){_productPause=false;_held.Clear();_campaignOverlay!.MenuVisible=false;_campaignOverlay.ShowControls=false;}
    private void UpdateNativeCampaignDialogue()
    {
        if(_campaignOverlay is null)return;
        _campaignOverlay.DialogueVisible=_dialoguePanel.Visible;_campaignOverlay.Dialogue=_dialogueText.Text;_campaignOverlay.ChoiceYes=_session.Events?.Choice?.Yes;
        _campaignOverlay.QueueRedraw();_dialoguePanel.Visible=false;
    }
}
