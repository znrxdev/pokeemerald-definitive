using Emerald.Application;
using Godot;
using System.Globalization;

public partial class TraversalHost
{
    private enum SourceSavePhase { Closed, Confirm, Warning, Overwrite, Writing, Success, Error }
    private static readonly string[] DifferentSaveWarning =
    [
        "WARNING!",
        "There is a different game file that\nis already saved.",
        "If you save now, the other file's\nadventure will be overwritten.",
    ];
    private SourceSavePhase _sourceSave;
    private SaveSlotReview? _saveReview;
    private bool _sourceSaveYes;
    private int _sourceSavePage, _sourceSaveTicks;

    private void OpenSourceSave()
    {
        if (_session.SaveBlockedReason is not null) return;
        _sourceSave=SourceSavePhase.Confirm;
        _sourceSaveYes=true;
        _saveReview=null;
        try
        {
            _saveReview=_saveStore.ReviewSlot(_saveSlot,_session);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            _sourceSave=SourceSavePhase.Error;
            _sourceSounds?.PlayUiCue("SE_BOO");
            GD.Print("SOURCE_SAVE_REJECTED "+ex.GetType().Name);
        }
        _held.Clear();
        PresentSourceSave();
    }

    private bool HandleSourceSave(Key key, bool pressed)
    {
        if (_sourceSave==SourceSavePhase.Closed) return false;
        if (!pressed || _sourceSave==SourceSavePhase.Writing) return true;
        if (key==Key.X)
        {
            _sourceSounds?.PlayUiCue("SE_SELECT");
            CloseSourceSave();
            return true;
        }
        if (_sourceSave is SourceSavePhase.Confirm or SourceSavePhase.Overwrite && key is Key.Up or Key.Down)
        {
            bool yes=key==Key.Up;
            if(yes!=_sourceSaveYes) _sourceSounds?.PlayUiCue("SE_SELECT");
            _sourceSaveYes=yes;
            PresentSourceSave();
            return true;
        }
        if (key!=Key.Z) return true;
        if(_sourceSave==SourceSavePhase.Success && _sourceSounds?.CuesBusy==true) return true;
        _sourceSounds?.PlayUiCue("SE_SELECT");
        switch (_sourceSave)
        {
            case SourceSavePhase.Confirm when _sourceSaveYes:
                if (_saveReview!.Sha256 is null) BeginSaveWrite();
                else if (_saveReview.DifferentAdventure)
                {
                    _sourceSave=SourceSavePhase.Warning;
                    _sourceSavePage=0;
                    _sourceSaveYes=false;
                }
                else _sourceSave=SourceSavePhase.Overwrite;
                break;
            case SourceSavePhase.Warning:
                if (++_sourceSavePage==DifferentSaveWarning.Length) _sourceSave=SourceSavePhase.Overwrite;
                break;
            case SourceSavePhase.Overwrite when _sourceSaveYes:
                BeginSaveWrite();
                break;
            default:
                CloseSourceSave();
                return true;
        }
        PresentSourceSave();
        return true;
    }

    private void CloseSourceSave()
    {
        CloseProductPause();
        _sourceSave=SourceSavePhase.Closed;
        _campaignOverlay!.SaveInfo=null;
        _campaignOverlay.DialogueVisible=false;
        _campaignOverlay.QueueRedraw();
    }

    private void BeginSaveWrite()
    {
        _sourceSave=SourceSavePhase.Writing;
        _sourceSaveTicks=16;
    }

    private void AdvanceSourceSave()
    {
        if (_sourceSave!=SourceSavePhase.Writing || --_sourceSaveTicks>0) return;
        var result=_saveStore.Save(_saveSlot,_session,_saveReview!);
        _sourceSave=result.Success?SourceSavePhase.Success:SourceSavePhase.Error;
        _sourceSounds?.PlayUiCue(result.Success?"SE_SAVE":"SE_BOO");
        PresentSourceSave();
        GD.Print(result.Success?"SOURCE_SAVE_MENU_COMMITTED":"SOURCE_SAVE_REJECTED "+result.Reason);
    }

    private IReadOnlyList<string> SaveInfoRows()
    {
        if(_saveReview?.Map is not {} mapId || _saveReview.LastWriteUtc is not {} modified)
            return ["LAST SAVE",_saveReview?.Sha256 is null && _sourceSave!=SourceSavePhase.Error
                ?"No saved game.":"Details unavailable."];
        return ["LAST SAVE",_session.SaveLocationName(mapId),_saveReview.PlayerName??"",
            modified.ToLocalTime().ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture)];
    }

    private bool PresentSourceSave()
    {
        if (_sourceSave==SourceSavePhase.Closed) return false;
        var overlay=_campaignOverlay!;
        overlay.SaveInfo=SaveInfoRows();
        overlay.DialogueVisible=true;
        overlay.SourceRecoveryNarration=false;
        overlay.Dialogue=overlay.DialogueLayoutText=_sourceSave switch
        {
            SourceSavePhase.Confirm=>"Would you like to save the game?",
            SourceSavePhase.Warning=>DifferentSaveWarning[_sourceSavePage],
            SourceSavePhase.Overwrite when _saveReview!.DifferentAdventure=>"Overwrite the other save file?",
            SourceSavePhase.Overwrite=>"There is already a saved file.\nIs it okay to overwrite it?",
            SourceSavePhase.Writing=>"SAVING…\nDON'T TURN OFF THE POWER.",
            SourceSavePhase.Success=>_session.PlayerName+" saved the game.",
            _=>"Save error.\nThe game could not be saved.",
        };
        overlay.AuthoredChoice = null;
        overlay.ChoiceYes=_sourceSave is SourceSavePhase.Confirm or SourceSavePhase.Overwrite?_sourceSaveYes:null;
        overlay.QueueRedraw();
        return true;
    }
}
