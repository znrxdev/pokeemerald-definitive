using Godot;
using Emerald.Application;

public partial class TraversalHost
{
    private TrainerBattleMenu098? _trainerMenu;
    private BattleOverlay066? _trainerOverlay;
    private CampaignServicesOverlay001? _battleBagOverlay005;

    private void SetupTrainerPresentation()
    {
        if (_session.Events is null)
            return;
        _trainerMenu = new(_session.Events, _session.GameState.PlayerIdentity, _session.PlayerName, (PlayerAvatar)_session.PlayerGender);
        _trainerOverlay = new()
        {
            MouseFilter = MouseFilterEnum.Ignore
        };
        var battleLayer = new CanvasLayer { Name = "BattlePresentationLayer", Layer = 100 };
        _viewport.AddChild(battleLayer);
        battleLayer.AddChild(_trainerOverlay);
        _trainerOverlay.Present(null);
        var bagLayer = new CanvasLayer { Layer = 101 };
        _viewport.AddChild(bagLayer);
        _battleBagOverlay005 = new();
        bagLayer.AddChild(_battleBagOverlay005);
        ReadBattlePlaybackSpeed(OS.GetCmdlineUserArgs());
        CaptureTrainerBaseline();
    }
}
