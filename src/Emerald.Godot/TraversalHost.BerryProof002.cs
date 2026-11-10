#if DEBUG
using Godot;
using System.Security.Cryptography;
using System.Text.Json;

public partial class TraversalHost
{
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
        if(_route102ProofMode=="berry-save") TrainerProofKey(Key.F5);
        using var json=JsonDocument.Parse(System.IO.File.ReadAllBytes(SaveFile));
        if(json.RootElement.GetProperty("schemaVersion").GetInt32()!=6 ||
            json.RootElement.GetProperty("compatibility").GetString()!="canonical-domain-v6-campaign-berries-rtc-v1")
            throw new InvalidDataException("Expected the explicit V6 campaign save.");
        var state=_session.CaptureCampaignStateV2();
        Directory.CreateDirectory(_evidence!);
        using(var file=System.IO.File.Open(Path.Combine(_evidence!,"berry-persistence.json"),FileMode.CreateNew))
            JsonSerializer.Serialize(file,new{Status="PASS_DIRECTED_COMPONENT_PERSISTENCE",Mode=_route102ProofMode,
                Process=System.Environment.ProcessId,CappedFps=Engine.MaxFps,
                SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
                Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
                World=_session.WorldSnapshot,Resources=PlayerResourcesBerry002(),Campaign=state,
                GameplayAutonomy="NOT_TESTED"},new JsonSerializerOptions{WriteIndented=true});
        Capture("berry-persistence-world"); _finishing=true;
        GD.Print("BERRY_PERSISTENCE002 PASS "+_route102ProofMode); GetTree().Quit();
    }
}
#endif
