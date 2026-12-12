using Godot;
using Emerald.Application;

public partial class TraversalHost
{
    private TrainerBattleMenu098? _trainerMenu;
    private BattleOverlay066? _trainerOverlay;
    private CampaignServicesOverlay001? _battleBagOverlay005;

    private TrainerDevelopmentStart? ReadTrainerDevelopmentStart(string[] args)
    {
        ReadBreakthroughArguments(args);
        _trainerProofMode = _gameSaveProof == "write"
            ? "win"
            : args.FirstOrDefault(a => a.StartsWith("--trainer-integration-proof="))?.Split('=', 2)[1];
        string? path = args.FirstOrDefault(a => a.StartsWith("--trainer-start="))?.Split('=', 2)[1];
        _trainerRolloutProof = args.Contains("--trainer-rollout-proof");
        if (_trainerRolloutProof && (_trainerProofMode != "win" || path is null
            || !args.Any(a => a.StartsWith("--save-dir=")) || !args.Any(a => a.StartsWith("--evidence-dir="))))
            throw new ArgumentException("Rollout proof requires a private trainer start, save directory and evidence.");
        if (_trainerProofMode is not null && _trainerProofMode is not ("win" or "loss" or "error"))
            throw new ArgumentException("Unknown directed trainer proof.");
        if (path is null && _trainerProofMode is not null)
            path = $"res://Fixtures/canonical-trainer-{_trainerProofMode}.json";
        if (_breakthroughProof is not null && path is null)
            path = "res://Fixtures/breakthrough-001.json";
        return path is null ? null : TrainerDevelopmentStart.Read(Godot.FileAccess.GetFileAsString(path));
    }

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
