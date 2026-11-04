using Emerald.Application;
using Godot;

public partial class TraversalHost
{
    private CampaignMenuSession001? _pcConfirmAfterMosaic005;

    private bool HandlePcPresentationInput005(InputEventKey key, Key command)
    {
        if (_servicesOverlay001?.PcScreenBusy005 == true || _pcConfirmAfterMosaic005 is not null)
        {
            _held.Clear();
            return true;
        }
        if (key.Pressed && command == Key.Z &&
            _servicesOverlay001?.PcMosaicBusy005 == true &&
            _session.Events?.Menus001 is { Page:"Storage" } menu &&
            menu.Snapshot.Storage is { QuickAction:false,Actions.Count:0,BoxOptions:null,
                ExitPrompt:null,Release:null,Notice:null,Group:null })
        {
            // Task_OnSelectedMon accepts A and waits for the sprite callback.
            _pcConfirmAfterMosaic005 = menu;
            _held.Clear();
            return true;
        }
        return false;
    }

    private void CompletePcMosaicConfirmation005()
    {
        if (_pcConfirmAfterMosaic005 is not { } waiting ||
            _servicesOverlay001?.PcMosaicBusy005 == true) return;
        _pcConfirmAfterMosaic005 = null;
        if (ReferenceEquals(_session.Events?.Menus001,waiting) && waiting.Page == "Storage")
        {
            waiting.Handle(waiting.Snapshot.Revision,CampaignMenuCommand001.Confirm);
            UpdateServicesOverlay001();
        }
    }
}
