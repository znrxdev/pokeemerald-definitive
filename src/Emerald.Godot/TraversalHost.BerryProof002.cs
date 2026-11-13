#if DEBUG
using Emerald.Application;
using Godot;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

public partial class TraversalHost
{
    private static WorldClock? CreateBerryProofClock002(string[] args)
    {
        if (!args.Contains("--route102-proof002=berry-time") && !args.Contains("--route102-proof002=daily-time")) return null;
        const string prefix = "--berry-clock-host002=";
        string[] samples = args.Where(arg => arg.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        if (samples.Length != 1 || !long.TryParse(samples[0][prefix.Length..],
                NumberStyles.None, CultureInfo.InvariantCulture, out long seconds))
            throw new InvalidDataException("Berry time proof requires one controlled UTC sample.");
        return new WorldClock(() => seconds);
    }

    private string PlayerResourcesBerry002()=>JsonSerializer.Serialize(new{
        Party=_session.Party.Snapshot(),Inventory=_session.GameState.Inventory.CaptureCheckpoint104() with{
            SourceStacks008=_session.GameState.Inventory.StackSnapshot008().ToArray()},
        _session.GameState.PlayerIdentity,_session.GameState.Wallet.Money,
        Storage=_session.GameState.CampaignServices005!.Storage.Snapshot(),
        Acquisition=_session.GameState.CampaignServices005.Acquisition006!.Capture()});
    private void DriveBerryPersistenceProof002()
    {
        Inject(null);
        if(_route102ProofFrames<4 || _session.SaveBlockedReason is not null) return;
        if (_route102ProofMode is "berry-time" or "daily-time" && !_route102Captured)
        {
            _route102Captured = true;
            Capture("berry-persistence-world");
            return;
        }
        if(_route102ProofMode is "berry-save" or "berry-time" or "daily-time") TrainerProofKey(Key.F5);
        using var json=JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
        int schema = json.RootElement.GetProperty("schemaVersion").GetInt32();
        if (_route102ProofMode == "daily-time" ? schema is not (11 or 13 or 14) : _route102ProofMode == "berry-time" ? schema != 11 : schema is not (6 or 11))
            throw new InvalidDataException("Expected the explicit campaign berry save.");
        var state=_session.CaptureCampaignStateV2();
        Directory.CreateDirectory(_evidence!);
        using(var file=System.IO.File.Open(Path.Combine(_evidence!,"berry-persistence.json"),FileMode.CreateNew))
            JsonSerializer.Serialize(file,new{Status="PASS_DIRECTED_COMPONENT_PERSISTENCE",Mode=_route102ProofMode,
                Process=System.Environment.ProcessId,CappedFps=Engine.MaxFps,
                SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
                Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
                World=_session.WorldSnapshot,Resources=PlayerResourcesBerry002(),Campaign=state,Schema=schema,
                LastBerryUpdateSeconds=_session.Events!.ClockState.LastBerryUpdateSeconds002,
                Daily=_session.GameState.DailyState002,TimeUpdateBlockedReason=_session.TimeUpdateBlockedReason002,
                Television=_session.GameState.Television002,
                GameplayAutonomy="NOT_TESTED"},new JsonSerializerOptions{WriteIndented=true});
        if (_route102ProofMode is not ("berry-time" or "daily-time")) Capture("berry-persistence-world");
        _finishing=true;
        _ = FinishBerryPersistenceProof002();
    }

    private async Task FinishBerryPersistenceProof002()
    {
        _sourceSounds005?.PrepareProcessShutdown005();
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        GD.Print("BERRY_PERSISTENCE002 PASS "+_route102ProofMode);
        GetTree().Quit();
    }
}
#endif
