#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private int _wallyHouseProofStep002;
    private readonly HashSet<string> _wallyHouseProofText002=[];
    private readonly HashSet<string> _wallyHouseProofFrames002=[];

    private void DriveWallyHouseProof002()
    {
        var events=_session.Events!;
        var view=_session.Snapshot;
        bool read=_route102ProofMode=="wally-house-read";
        if(_route102ProofFrames%600==0)
            GD.Print($"WALLY_HOUSE_PROGRESS {view.Map} {view.X},{view.Y} step={_wallyHouseProofStep002} {events.Snapshot.Phase}");
        if(events.Snapshot.Dialogue is {} dialogue)
        {
            Inject(null);
            if(dialogue.TextComplete)
            {
                _wallyHouseProofText002.Add(dialogue.MessageId);
                if(_wallyHouseProofFrames002.Add(dialogue.MessageId)) Capture("wally-house-"+dialogue.MessageId);
            }
            if(_route102ProofFrames%8==0) TrainerProofKey(Key.Z);
            return;
        }
        if(events.IsActive || events.RequiresNeutralInput || _session.WarpSnapshot.InputLocked ||
            _session.WarpSnapshot.RequiresNeutralInput ||
            _session.Lifecycle?.InputLocked==true)
        {Inject(null);return;}
        if(view.Map=="MAP_PETALBURG_CITY")
        {
            if(read) throw new InvalidOperationException("Expected a separate process to load inside the house.");
            Inject(StoryReplay066.Toward(_session,7,5)?.ToString());
            return;
        }
        if(view.Map!="MAP_PETALBURG_CITY_WALLYS_HOUSE") throw new InvalidOperationException(view.Map);
        int step=read?2:_wallyHouseProofStep002;
        if(_wallyHouseProofStep002==(read?1:3))
        {
            Inject(null);
            if(_session.SaveBlockedReason is null) FinishWallyHouseProof002(!read);
            return;
        }
        int x=step==1?7:4,y=step==1?6:4;
        var facing=step==1?Facing.Up:Facing.Left;
        if(view.X!=x || view.Y!=y)
        {Inject(StoryReplay066.Toward(_session,x,y)?.ToString());return;}
        if(view.RemainingTicks>0){Inject(null);return;}
        if(view.Facing!=facing){Inject(facing.ToString());return;}
        Inject(null);
        if(_route102ProofFrames%8!=0) return;
        _wallyHouseProofStep002++;
        TrainerProofKey(Key.Z);
    }

    private async void FinishWallyHouseProof002(bool save)
    {
        const string first="PetalburgCity_WallysHouse_Text_ThanksForPlayingWithWally";
        const string repeat="PetalburgCity_WallysHouse_Text_WonderHowWallyIsDoing";
        const string mother="PetalburgCity_WallysHouse_Text_WallyWasReallyHappy";
        if(!_wallyHouseProofText002.Contains(repeat) ||
            save && (!_wallyHouseProofText002.Contains(first) || !_wallyHouseProofText002.Contains(mother)) ||
            !save && _wallyHouseProofText002.Contains(first) ||
            !_session.WorldSnapshot.Flags.Contains("FLAG_THANKED_FOR_PLAYING_WITH_WALLY") ||
            _session.WorldSnapshot.Flags.Contains("FLAG_RECEIVED_HM_SURF") ||
            _session.WorldSnapshot.Vars["VAR_PETALBURG_CITY_STATE"]!=3)
            throw new InvalidOperationException("House narrative or replayed reward did not match source.");
        if(save) TrainerProofKey(Key.F5);
        Directory.CreateDirectory(_evidence!);
        using(var file=System.IO.File.Open(Path.Combine(_evidence!,"wally-house.json"),FileMode.CreateNew))
            JsonSerializer.Serialize(file,new{Status="PASS_DIRECTED",Process=System.Environment.ProcessId,
                Mode=_route102ProofMode,CappedFps=Engine.MaxFps,_session.GameState.PlayerIdentity,_session.GameState.RandomState,
                Fingerprint=PersistentFingerprint(_session),World=_session.WorldSnapshot,
                Texts=_wallyHouseProofText002.Order().ToArray(),ActorGraphics=_npcs
                    .Where(p=>p.Key.StartsWith("MAP_PETALBURG_CITY_WALLYS_HOUSE:",StringComparison.Ordinal))
                    .Select(p=>new{Id=p.Key,Visible=p.Value.Visible,Graphic=_campaignActorDefinitions[p.Value].GraphicsId}).ToArray(),
                SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
                GameplayAutonomy="NOT_TESTED"},new JsonSerializerOptions{WriteIndented=true});
        _finishing=true;
        _sourceSounds005?.PrepareProcessShutdown005();
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        GD.Print("WALLY_HOUSE002 PASS "+_route102ProofMode);
        GetTree().Quit();
    }
}
#endif

