#if DEBUG
using System.Security.Cryptography;
using System.Text.Json;
using Emerald.Application;
using Emerald.Core;
using Emerald.World;
using Godot;

public partial class TraversalHost
{
    private readonly List<object> _wallyProofSteps=[];
    private readonly HashSet<string> _wallyProofSeen=[];
    private string? _wallyPlayerResources;
    private bool _wallySeen;
    private int _wallyProofStage;
    private string? _wallyBattleResult;
    private readonly List<object> _wallyTerminalPrompts=[];
    private readonly List<object> _wallyRecallFrames=[];
    private readonly List<object> _wallySendOutFrames=[];
    private readonly List<object> _wallyFaintFrames=[];
    private readonly HashSet<int> _wallyRecallTicks=[];
    private bool _wallyRecallCapturePending;
    private long _wallyPromptClip;
    private int _wallyPromptFrame;
    private string PlayerResourcesWally()=>JsonSerializer.Serialize(new{
        Party=_session.Party.Snapshot(),Inventory=_session.GameState.Inventory.CaptureCheckpoint(),
        _session.GameState.PlayerIdentity,_session.GameState.Wallet.Money,
        Storage=_session.GameState.CampaignServices!.Storage.Snapshot(),
        Acquisition=_session.GameState.CampaignServices.Acquisition!.Capture()});
    private void DriveWallyProof()
    {
        var events=_session.Events!;var world=_session.WorldSnapshot;var view=_session.Snapshot;
        var tutorial=events.WallyTutorial;
        if(_route102ProofFrames%300==0)GD.Print($"WALLY002_PROGRESS {view.Map} {view.X},{view.Y} stage={_wallyProofStage} event={events.Snapshot.EventId} phase={events.Snapshot.Phase}/{tutorial?.Phase} visual={_battleVisual.Sample.Event?.Kind} blocked={_session.SaveBlockedReason}");
        if(_route102ProofMode=="wally-read")
        {if(_session.SaveBlockedReason is null)FinishWallyProof();return;}
        if(tutorial?.IsActive==true)
        {
            if(tutorial.Result is Emerald.Battle.PartyBattlePhase.Won or Emerald.Battle.PartyBattlePhase.Captured)
                _wallyBattleResult=tutorial.Result.ToString();
            _wallySeen=true;
            _wallyPlayerResources??=PlayerResourcesWally();
            if(_wallyPlayerResources!=PlayerResourcesWally())throw new InvalidOperationException("Tutorial changed player resources.");
            string phase=tutorial.Phase+":"+tutorial.TurnsResolved;
            if(_wallyProofSeen.Add(phase))
            {
                _wallyProofSteps.Add(new{Phase=phase,World=view,Tutorial=tutorial.Snapshot,Random=_session.GameState.RandomState});
                Capture("wally-source-"+phase.Replace(':','-'));
            }
        }
        if(_battleVisual.Busy)
        {
            Inject(null);
            var sample=_battleVisual.Sample;
            int? frame=sample.Event?.WallyRecall==true &&
                sample.Tick is 0 or 10 or 13 or 22 or 23 or 32 or 43 ? sample.Tick :
                sample.Event is {Kind:BattleVisualKind.TrainerEntrance,Actor:0} && sample.Tick==24 ? 100 : null;
            if (sample.Event?.WallySendOut is { } sendOut &&
                (sample.Tick is 0 or 33 or 41 or 49 or 50 or 76 or 78 or 79 or 87 or 88 or 91 or 92 or 94 or 100
                || sample.Tick == sendOut.HealthboxStart - 1 || sample.Tick == sendOut.HealthboxStart
                || sample.Tick == sendOut.HealthboxStart + 1 || sample.Tick == sendOut.Duration - 1))
                frame = 200 + sample.Tick;
            if (sample.Event?.Faint is { } faint && (sample.Tick is 0 or 64 or 65 or 66 or 67 or 68 or 69 ||
                sample.Tick == faint.DestroyTick - 1 || sample.Tick == faint.DestroyTick || sample.Tick == faint.Duration - 1))
                frame = 400 + sample.Tick;
            if(frame is {} index && _wallyRecallTicks.Add(index))
            {
                CaptureWallyPresentationFrame(index,sample);
                return;
            }
            if(_battleVisual.WaitingForConfirmation)
            {
                var clip=_battleVisual.Sample.Event!;
                if(_wallyBattleResult!="Won" || clip.MessageTag is not("Faint" or "ExperienceGain"))
                    throw new InvalidOperationException("Tutorial requested a battle confirmation absent from its source controls.");
                if(_wallyPromptClip!=clip.Id)
                {
                    _wallyPromptClip=clip.Id;_wallyPromptFrame=_route102ProofFrames;
                    Capture("wally-terminal-prompt-"+clip.MessageTag);return;
                }
                int waited=_route102ProofFrames-_wallyPromptFrame;
                if(waited==16)Capture("wally-terminal-prompt-"+clip.MessageTag+"-16");
                // Render the real arrow before accepting a key. Capturing and
                // confirming in one callback would photograph the next clip.
                if(waited<32)return;
                if(_route102ProofFrames%8==0)
                {
                    // Exercise source B at faint, A at EXP, through the same
                    // normal input boundary as the owner. No result mutation.
                    Key key=clip.MessageTag=="Faint"?Key.X:Key.Z;
                    _wallyTerminalPrompts.Add(new{clip.Id,Tag=clip.MessageTag,Key=key.ToString(),WaitTicks=waited,
                        Random=_session.GameState.RandomState});
                    TrainerProofKey(key);
                }
            }
            return;
        }
        if(tutorial?.Snapshot is not null){Inject(null);return;}
        if(events.Snapshot.Dialogue is {} d)
        {
            string id=d.MessageId+":"+d.Page;
            if(_wallyProofSeen.Add(id))
            {
                _wallyProofSteps.Add(new{Dialogue=d,World=view,Random=_session.GameState.RandomState});
                if(events.Snapshot.EventId?.Contains("Scott",StringComparison.Ordinal)==true)
                    Capture("scott-original-"+d.MessageId+"-"+d.Page);
            }
            Inject(null);if(_route102ProofFrames%8==0&&events.CanConfirmDialogue)TrainerProofKey(Key.Z);return;
        }
        if(events.Choice is {} choice)
        {Inject(null);if(_route102ProofFrames%8==0){if(!choice.Yes)TrainerProofKey(Key.Up);else TrainerProofKey(Key.Z);}return;}
        if(events.IsActive || events.RequiresNeutralInput || _session.Lifecycle?.InputLocked==true ||
            _session.WarpSnapshot.InputLocked || _session.WarpSnapshot.RequiresNeutralInput || _session.RecoveryOwnsInput || _session.WildRequiresNeutralInput)
        {Inject(null);return;}
        if(view.Phase!="Idle")return;
        if(_wallySeen&&world.Vars.GetValueOrDefault("VAR_PETALBURG_GYM_STATE")==2)
        {
            if(_wallyPlayerResources!=PlayerResourcesWally())throw new InvalidOperationException("Return changed player resources.");
            if(_wallyProofStage==0){Capture("wally-source-return-gym");_wallyProofStage=1;}
            if(_wallyProofStage==1&&view.Map=="MAP_PETALBURG_CITY_GYM")
            {Inject(StoryReplay.Toward(_session,4,111)?.ToString());return;}
            if(_wallyProofStage==1&&view.Map=="MAP_PETALBURG_CITY")_wallyProofStage=2;
            if(_wallyProofStage==2&&world.Vars.GetValueOrDefault("VAR_SCOTT_PETALBURG_ENCOUNTER")==1)
            {
                Inject(null);if(_session.SaveBlockedReason is not null)return;
                TrainerProofKey(Key.F5);FinishWallyProof();return;
            }
            if(_wallyProofStage==2)
            {
                string? selected = OS.GetCmdlineUserArgs().FirstOrDefault(arg => arg.StartsWith("--scott-row002=", StringComparison.Ordinal))?.Split('=',2)[1];
                if (selected is not null)
                {
                    int row = int.Parse(selected, System.Globalization.CultureInfo.InvariantCulture);
                    if (row is < 0 or > 3) throw new InvalidDataException("Unreviewed Scott branch.");
                    var avoid = _session.Catalogue.Find(view.Map)!.CoordEvents
                        .Where(e => e.Script.StartsWith("PetalburgCity_EventScript_Scott", StringComparison.Ordinal))
                        .Select(e => (e.X,e.Y)).ToHashSet();
                    Inject(view.X == 5 && view.Y == 10 + row ? Facing.Left.ToString() :
                        StoryReplay.Toward(_session,5,10+row,avoid)?.ToString());
                }
                else Inject(StoryReplay.Toward(_session,4,11)?.ToString());
                return;
            }
        }
        if(view.Map=="MAP_PETALBURG_CITY_MART")
        {Inject(StoryReplay.Toward(_session,3,7)?.ToString());return;}
        if(view.Map=="MAP_PETALBURG_CITY")
        {Inject(StoryReplay.Toward(_session,15,8)?.ToString());return;}
        if(view.Map=="MAP_PETALBURG_CITY_GYM")
        {
            if(view is {X:4,Y:108}){InteractPetalburgProof(Facing.Up);return;}
            Inject(StoryReplay.Toward(_session,4,108)?.ToString());return;
        }
        throw new InvalidOperationException("Unexpected legal tutorial path: "+view);
    }
    private void FinishWallyProof()
    {
        var world=_session.WorldSnapshot;
        if(_session.SaveBlockedReason is not null || world.Position.Map!="MAP_PETALBURG_CITY" ||
            world.Vars.GetValueOrDefault("VAR_PETALBURG_GYM_STATE")!=2 ||
            world.Vars.GetValueOrDefault("VAR_SCOTT_PETALBURG_ENCOUNTER")!=1 ||
            _session.Events?.WallyTutorial?.IsActive==true)
            throw new InvalidOperationException("The original tutorial and Scott have not both settled.");
        Directory.CreateDirectory(_evidence!);
        using var file=System.IO.File.Open(Path.Combine(_evidence!,"wally-result.json"),FileMode.CreateNew);
        bool prepared=OS.GetCmdlineUserArgs().Contains("--wally-rng-component-fixture002");
        if(_route102ProofMode!="wally-read" && _wallyBattleResult is not("Won" or "Captured"))
            throw new InvalidOperationException("No real tutorial terminal was observed.");
        JsonSerializer.Serialize(file,new{Status=prepared?"PASS_DIRECTED_RNG_COMPONENT_WALLY_AND_SCOTT":"PASS_DIRECTED_LEGAL_CONTINUE_WALLY_AND_SCOTT",Mode=_route102ProofMode,
            Setup=prepared?"Explicit component fixture: independent seed12 world RNG in a private copy; party, position, flags and items retained. Not an ordinary legal campaign RNG trajectory.":
                "Private copy of the verified legal Petalburg Center/Mart save; normal keyboard/world flow. No injected party, position, flags, items, RNG or results.",
            PreparedRngFixture=prepared,TutorialResult=_wallyBattleResult,TerminalPrompts=_wallyTerminalPrompts,
            SaveSha256=Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(SaveFile))),
            Fingerprint=PersistentFingerprint(_session),_session.GameState.PlayerIdentity,_session.GameState.RandomState,
            world.Position,world.Vars,world.Flags,PlayerResources=PlayerResourcesWally(),Steps=_wallyProofSteps,
            Visual=_battleClipReceipts,RecallFrames=_wallyRecallFrames,SendOutFrames=_wallySendOutFrames,FaintFrames=_wallyFaintFrames,
            CryEvents=_cries?.Receipts,CappedFps=Engine.MaxFps,Process=System.Environment.ProcessId},new JsonSerializerOptions{WriteIndented=true});
        WriteReview();
        Capture("wally-source-final");GD.Print("WALLY002 PASS "+_route102ProofMode);FinishPokedexProcess();
    }

    private async void CaptureWallyPresentationFrame(int index, BattleVisualSample sample)
    {
        _wallyRecallCapturePending=true;
        try
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);
            bool sendOut = sample.Event?.WallySendOut is not null;
            bool faint = sample.Event?.Kind == BattleVisualKind.Faint;
            string name = sendOut ? $"wally-send-out-{sample.Tick:D3}.png" : faint ? $"wally-faint-{sample.Tick:D3}.png" : $"wally-recall-{index:D3}.png";
            using var image=_viewport.GetTexture().GetImage();
            if(image.SavePng(Path.Combine(_evidence!,name))!=Error.Ok)
                throw new IOException("Unable to capture the Wally presentation.");
            var frames = sendOut ? _wallySendOutFrames : faint ? _wallyFaintFrames : _wallyRecallFrames;
            frames.Add(new{Index=sendOut||faint?sample.Tick:index,sample.Tick,Kind=sample.Event!.Kind.ToString(),Image=name,
                Geometry=JsonSerializer.SerializeToElement(_trainerOverlay!.Geometry),Random=_session.GameState.RandomState});
        }
        catch(Exception exception){Fail(exception);}
        finally{_wallyRecallCapturePending=false;}
    }
}
#endif
