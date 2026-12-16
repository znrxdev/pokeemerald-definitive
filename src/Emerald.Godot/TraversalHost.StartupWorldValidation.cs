using Godot;
using Emerald.Application;
using Emerald.Core;
using System.Text.Json;
using System.Security.Cryptography;
using File=System.IO.File;

public partial class TraversalHost
{
    private string? _startupWorldMode;private int _startupWorldFrame,_startupWorldStep;private long _pauseProofTick;private int _stepsBefore;
    private string? _pauseProofDomain;private Sfc32State _pauseProofRng;private int _beforeX,_beforeY,_pauseUiFrame;
    private bool _pauseCaptured,_pauseCapturePending;
    private async void CaptureStartupPause()
    {
        _pauseCapturePending=true;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        Directory.CreateDirectory(_evidence!);_viewport.GetTexture().GetImage().SavePng(Path.Combine(_evidence!,"startup-remapped-pause.png"));_pauseCaptured=true;_pauseCapturePending=false;
    }
    private void DriveStartupWorldValidation()
    {
        _startupWorldMode??=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--startup-world-validation="))?.Split('=',2)[1];if(_startupWorldMode is null||_finishing)return;
        try
        {
            if(!_normalCampaign||_evidence is null||!OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--preferences-dir=")))throw new InvalidOperationException("Private normal Continue and explicit configuration required.");
            if(++_startupWorldFrame>600)throw new InvalidOperationException("Remapped world control probe stalled.");
            string Domain()=>JsonSerializer.Serialize(new{state=_session.CaptureGameSave(),campaign=_session.CaptureCampaignTimeline(),_session.FollowerPersonality});
            if(_startupWorldMode=="read"){if(_session.SaveBlockedReason is null)FinishStartupWorldProof(false);return;}
            switch(_startupWorldStep)
            {
                case 0:
                    if(_session.SaveBlockedReason is not null)return;
                    if(_productBindings.A!="K"||_productBindings.Start!="P"||_productBindings.Up!="I")throw new InvalidOperationException("Expected real persisted bindings.");
                    _pauseProofDomain=Domain();_pauseProofRng=_session.GameState.RandomState;_pauseProofTick=_session.Snapshot.Tick;_pauseUiFrame=_startupWorldFrame;TrainerProofKey(Key.Enter);if(!_productPause)throw new InvalidOperationException("Remapped Start did not open menu.");_startupWorldStep++;return;
                case 1:
                    if(_session.Snapshot.Tick!=_pauseProofTick||_session.GameState.RandomState!=_pauseProofRng||Domain()!=_pauseProofDomain)throw new InvalidOperationException("Pause advanced owned state.");
                    if(_startupWorldFrame-_pauseUiFrame<12)return;
                    if(!_pauseCaptured){if(!_pauseCapturePending)CaptureStartupPause();return;}
                    TrainerProofKey(Key.Z);if(_productPause)throw new InvalidOperationException("Remapped A did not close menu.");_startupWorldStep++;return;
                case 2:
                    _beforeX=_session.Snapshot.X;_beforeY=_session.Snapshot.Y;_stepsBefore=(int)_session.Snapshot.CompletedSteps;Inject("Up");_startupWorldStep++;return;
                case 3:
                    if(_session.Snapshot.CompletedSteps<=_stepsBefore)return;Inject(null);_startupWorldStep++;return;
                case 4:
                    if(_session.SaveBlockedReason is not null)return;
                    if(_session.Snapshot.X!=_beforeX||_session.Snapshot.Y!=_beforeY-1)throw new InvalidOperationException("Remapped movement did not commit exactly one up step.");
                    TrainerProofKey(Key.F5);Capture("startup-remapped-world");FinishStartupWorldProof(true);return;
            }
        }
        catch(Exception ex){Fail(ex);}
    }
    private void FinishStartupWorldProof(bool wrote)
    {
        _finishing = true;
        Directory.CreateDirectory(_evidence!);
        var state = _session.CaptureGameSave();
        var campaign = _session.CaptureCampaignTimeline();
        var identity = _session.GameState.PlayerIdentity;
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { state, campaign, identity, _session.FollowerPersonality })));
        File.WriteAllText(Path.Combine(_evidence!, "startup-world-result.json"), JsonSerializer.Serialize(new
        {
            status = "PASS", kind = "DIRECTED_NORMAL_CONTROLS_NOT_AUTONOMOUS", process = System.Environment.ProcessId,
            wrote, bindings = _productBindings, state, campaign, identity, rng = _session.GameState.RandomState,
            fingerprint, _session.FollowerPersonality, save = SaveFile,
            saveSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),
            pauseTickPreserved = wrote ? true : (bool?)null, inputEvents = _inputEvents
        }, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print("STARTUP_WORLD001 PASS " + (wrote ? "write" : "read"));
        GetTree().Quit();
    }
}
