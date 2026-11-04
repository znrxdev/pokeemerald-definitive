using Godot;
using Emerald.Application;
using System.Text.Json;
using File=System.IO.File;

public partial class BootHost
{
    private string? _startupValidation;private int _proofStep;private int _proofOptionChanges;private bool _proofGender,_proofName;
    private readonly HashSet<string> _startupCaptures=[];
    private void InitializeStartupValidation(string[] args)
    {
        _startupValidation=args.FirstOrDefault(a=>a.StartsWith("--startup-validation="))?.Split('=',2)[1];
        if(_startupValidation is not null&&(_evidence is null||!args.Any(a=>a.StartsWith("--save-dir="))||!args.Any(a=>a.StartsWith("--preferences-dir="))))throw new InvalidOperationException("Startup validation requires explicit private saves/config/evidence.");
    }
    private void ProofAction(GameAction001 action)=>Send(Enum.Parse<Key>(_bindings.KeyFor(action)));
    private bool CaptureBeforeInput(string name)
    {if(_startupCaptures.Contains(name))return false;CaptureStartup(name);return true;}
    private async void CaptureStartup(string name)
    {
        if(!_startupCaptures.Add(name)||_evidence is null)return;_capturePending=true;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence);using var screen=GetViewport().GetTexture().GetImage();using var crop=screen.GetRegion(new Rect2I((Vector2I)_canvas.Position,(Vector2I)(new Vector2(240,160)*_canvas.Scale)));
        crop.Resize(240,160,Image.Interpolation.Nearest);crop.SavePng(Path.Combine(_evidence,"startup-"+name+".png"));_capturePending=false;
    }
    private void DriveStartupValidation()
    {
        var s=_session.Snapshot;if(s.Tick>6500)throw new InvalidOperationException("Startup proof stalled at"+s.Phase+" step"+_proofStep);
        if(s.Phase==FrontendPhase.Opening)
        {if(_session.Opening.TickCount%180==40)CaptureStartup("intro-"+_session.Opening.Scene);return;}
        if(s.Phase==FrontendPhase.Title){if(CaptureBeforeInput("title"))return;if(s.Tick%6==0)ProofAction(GameAction001.Start);return;}
        if(_startupValidation=="read")
        {
            if(s.Phase!=FrontendPhase.MainMenu)return;
            if(_bindings.A!="K"||_bindings.Start!="P"||_bindings.Up!="I"||_session.Options.TextSpeed!=TextSpeed.Fast||_session.Options.WindowFrame!=6)throw new InvalidOperationException("Disk preferences were not restored.");
            if(CaptureBeforeInput("restored-menu"))return;FinishStartupProof("READ_ONLY_CONFIG_RESTORED",exit:true);return;
        }
        if(s.Tick%6!=0)return;
        switch(_proofStep)
        {
            case 0:
                if(CaptureBeforeInput("main-menu"))return;if(s.MenuSelection!=(_session.CanContinue?2:1)){ProofAction(GameAction001.Down);return;}ProofAction(GameAction001.A);_proofStep++;return;
            case 1:
                _session.Options.Validate();ProofAction(GameAction001.Right);_proofStep++;return;
            case 2:
                if(_session.OptionSelection<5){ProofAction(GameAction001.Down);return;}
                if(_proofOptionChanges++<6){ProofAction(GameAction001.Right);return;}
                if(CaptureBeforeInput("options-frame"))return;ProofAction(GameAction001.Down);ProofAction(GameAction001.A);_proofStep++;return;
            case 3:
                if(_controlSelection<4){ProofAction(GameAction001.Down);return;}
                if(CaptureBeforeInput("key-mapping"))return;ProofAction(GameAction001.A);Send(Key.K);_proofStep++;return;
            case 4:
                if(_bindings.A!="K"||_bindings.Resolve("Z")==GameAction001.A)throw new InvalidOperationException("A remapping did not replace its old key.");
                if(_controlSelection<6){ProofAction(GameAction001.Down);return;}
                ProofAction(GameAction001.A);Send(Key.P);_proofStep++;return;
            case 5:
                // Exercise a collision without committing it, then cancel with the emergency key.
                ProofAction(GameAction001.A);Send(Key.K);if(!_bindingCapture||_bindings.Start!="P")throw new InvalidOperationException("Conflicting key was accepted.");Send(Key.Escape);CaptureStartup("conflict-rejected");_proofStep++;return;
            case 6:
                if(_controlSelection>0){ProofAction(GameAction001.Up);return;}
                ProofAction(GameAction001.A);Send(Key.I);_proofStep++;return;
            case 7:ProofAction(GameAction001.B);if(!_controls&&_session.Snapshot.Phase==FrontendPhase.MainMenu)_proofStep++;return;
            case 8:
                if(s.MenuSelection!=(_session.CanContinue?1:0)){ProofAction(GameAction001.Up);return;}ProofAction(GameAction001.A);_proofStep++;return;
        }
        if(s.Phase==FrontendPhase.Gender)
        {if(CaptureBeforeInput("character-select"))return;if(_female&&!_proofGender){_proofGender=true;ProofAction(GameAction001.Down);return;}if(_female&&CaptureBeforeInput("character-select-may"))return;ProofAction(GameAction001.A);return;}
        if(s.Phase==FrontendPhase.NameEntry)
        {if(CaptureBeforeInput("naming"))return;if(!_proofName){_proofName=true;foreach(char c in "HOENN")Send((Key)c,c);CaptureStartup("name-filled");return;}ProofAction(GameAction001.Start);return;}
        if(s.Phase==FrontendPhase.ReadyForTruck){FinishStartupProof("READY_FOR_EXISTING_TRUCK",exit:false);return;}
        if(s.Phase is FrontendPhase.Dialogue or FrontendPhase.NameConfirmation){if(CaptureBeforeInput(s.Phase==FrontendPhase.NameConfirmation?"name-confirmation":"birch-text"))return;ProofAction(GameAction001.A);}
    }
    private void FinishStartupProof(string outcome,bool exit)
    {
        Directory.CreateDirectory(_evidence!);string path=Path.Combine(_evidence!,"startup-result.json");
        File.WriteAllText(path,JsonSerializer.Serialize(new{status="PASS",kind="DIRECTED_NORMAL_UI_INPUTS_NOT_AUTONOMOUS",outcome,process=System.Environment.ProcessId,_session.Options,bindings=_bindings,config=_preferencesStore.Path,phase=_session.Snapshot,trace=_trace,inputs=_keys,captures=_startupCaptures,partyOrRngInjected=false},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print("STARTUP001 PASS "+outcome);_startupValidation=null;if(exit){_finishing=true;GetTree().Quit();}
    }
}
