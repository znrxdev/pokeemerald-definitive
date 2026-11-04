namespace Emerald.Application;

public sealed record StorageExitPrompt005(bool ContinueQuestion, bool Yes);

public sealed partial class CampaignMenuSession001
{
    private void BeginStorageExitPrompt005(bool continueQuestion)
    {
        _storageExitPrompt005 = new(continueQuestion, true);
        PlayBoxSelect005();
    }

    private bool HandleStorageExitPrompt005(CampaignMenuCommand001 command)
    {
        if (_storageExitPrompt005 is not { } prompt) return false;
        if (command is CampaignMenuCommand001.Up or CampaignMenuCommand001.Down)
        {
            _storageExitPrompt005 = prompt with { Yes = command == CampaignMenuCommand001.Up };
            PlayBoxSelect005();
        }
        else if (command is CampaignMenuCommand001.Cancel or CampaignMenuCommand001.Confirm)
        {
            bool yes = command == CampaignMenuCommand001.Confirm && prompt.Yes;
            _storageExitPrompt005 = null;
            if (yes != prompt.ContinueQuestion)
            {
                state.Party.CompactForPc005();
                SourceSounds005?.Play(_eventOwner??"storage-close", "SE_PC_OFF");
                Set("StorageMenu");
                _selected = _storageMenuSelection005;
            }
        }
        _revision++;
        return true;
    }
}
