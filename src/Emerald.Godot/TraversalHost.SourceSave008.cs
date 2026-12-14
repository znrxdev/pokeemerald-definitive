using Emerald.Application;
using Godot;
using System.Globalization;

public partial class TraversalHost
{
    private enum SourceSavePhase { Closed, Confirm, Warning, Overwrite, Writing, Success, Error }
    private static readonly string[] DifferentSaveWarning008 =
    [
        "WARNING!",
        "There is a different game file that\nis already saved.",
        "If you save now, the other file's\nadventure will be overwritten.",
    ];
    private SourceSavePhase _sourceSave008;
    private SaveSlotReview008? _saveReview008;
    private bool _sourceSaveYes008;
    private int _sourceSavePage008, _sourceSaveTicks008;

    private void OpenSourceSave008()
    {
        if (_session.SaveBlockedReason is not null) return;
        _sourceSave008=SourceSavePhase.Confirm;
        _sourceSaveYes008=true;
        _saveReview008=null;
        try
        {
            _saveReview008=_saveStore.ReviewSlot008(_saveSlot,_session);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            _sourceSave008=SourceSavePhase.Error;
            _sourceSounds005?.PlayUiCue013("SE_BOO");
            GD.Print("SOURCE_SAVE_REJECTED "+ex.GetType().Name);
        }
        _held.Clear();
        PresentSourceSave008();
    }

    private bool HandleSourceSave008(Key key, bool pressed)
    {
        if (_sourceSave008==SourceSavePhase.Closed) return false;
        if (!pressed || _sourceSave008==SourceSavePhase.Writing) return true;
        if (key==Key.X)
        {
            _sourceSounds005?.PlayUiCue013("SE_SELECT");
            CloseSourceSave013();
            return true;
        }
        if (_sourceSave008 is SourceSavePhase.Confirm or SourceSavePhase.Overwrite && key is Key.Up or Key.Down)
        {
            bool yes=key==Key.Up;
            if(yes!=_sourceSaveYes008) _sourceSounds005?.PlayUiCue013("SE_SELECT");
            _sourceSaveYes008=yes;
            PresentSourceSave008();
            return true;
        }
        if (key!=Key.Z) return true;
        if(_sourceSave008==SourceSavePhase.Success && _sourceSounds005?.CuesBusy005==true) return true;
        _sourceSounds005?.PlayUiCue013("SE_SELECT");
        switch (_sourceSave008)
        {
            case SourceSavePhase.Confirm when _sourceSaveYes008:
                if (_saveReview008!.Sha256 is null) BeginSaveWrite008();
                else if (_saveReview008.DifferentAdventure)
                {
                    _sourceSave008=SourceSavePhase.Warning;
                    _sourceSavePage008=0;
                    _sourceSaveYes008=false;
                }
                else _sourceSave008=SourceSavePhase.Overwrite;
                break;
            case SourceSavePhase.Warning:
                if (++_sourceSavePage008==DifferentSaveWarning008.Length) _sourceSave008=SourceSavePhase.Overwrite;
                break;
            case SourceSavePhase.Overwrite when _sourceSaveYes008:
                BeginSaveWrite008();
                break;
            default:
                CloseSourceSave013();
                return true;
        }
        PresentSourceSave008();
        return true;
    }

    private void CloseSourceSave013()
    {
        CloseProductPause();
        _sourceSave008=SourceSavePhase.Closed;
        _campaignOverlay!.SaveInfo013=null;
        _campaignOverlay.DialogueVisible=false;
        _campaignOverlay.QueueRedraw();
    }

    private void BeginSaveWrite008()
    {
        _sourceSave008=SourceSavePhase.Writing;
        _sourceSaveTicks008=16;
    }

    private void AdvanceSourceSave008()
    {
        if (_sourceSave008!=SourceSavePhase.Writing || --_sourceSaveTicks008>0) return;
        var result=_saveStore.Save(_saveSlot,_session,_saveReview008!);
        _sourceSave008=result.Success?SourceSavePhase.Success:SourceSavePhase.Error;
        _sourceSounds005?.PlayUiCue013(result.Success?"SE_SAVE":"SE_BOO");
        PresentSourceSave008();
        GD.Print(result.Success?"SOURCE_SAVE_MENU_COMMITTED":"SOURCE_SAVE_REJECTED "+result.Reason);
    }

    private IReadOnlyList<string> SaveInfoRows013()
    {
        if(_saveReview008?.Map is not {} mapId || _saveReview008.LastWriteUtc is not {} modified)
            return ["LAST SAVE",_saveReview008?.Sha256 is null && _sourceSave008!=SourceSavePhase.Error
                ?"No saved game.":"Details unavailable."];
        return ["LAST SAVE",_session.SaveLocationName013(mapId),_saveReview008.PlayerName??"",
            modified.ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)];
    }

    private bool PresentSourceSave008()
    {
        if (_sourceSave008==SourceSavePhase.Closed) return false;
        var overlay=_campaignOverlay!;
        overlay.SaveInfo013=SaveInfoRows013();
        overlay.DialogueVisible=true;
        overlay.SourceRecoveryNarration005=false;
        overlay.Dialogue=overlay.DialogueLayoutText=_sourceSave008 switch
        {
            SourceSavePhase.Confirm=>"Would you like to save the game?",
            SourceSavePhase.Warning=>DifferentSaveWarning008[_sourceSavePage008],
            SourceSavePhase.Overwrite when _saveReview008!.DifferentAdventure=>"Overwrite the other save file?",
            SourceSavePhase.Overwrite=>"There is already a saved file.\nIs it okay to overwrite it?",
            SourceSavePhase.Writing=>"SAVING…\nDON'T TURN OFF THE POWER.",
            SourceSavePhase.Success=>_session.PlayerName+" saved the game.",
            _=>"Save error.\nThe game could not be saved.",
        };
        overlay.AuthoredChoice = null;
        overlay.ChoiceYes=_sourceSave008 is SourceSavePhase.Confirm or SourceSavePhase.Overwrite?_sourceSaveYes008:null;
        overlay.QueueRedraw();
        return true;
    }
}
