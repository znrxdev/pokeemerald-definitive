using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;
using File=System.IO.File;

public partial class TraversalHost
{
    private string? _breakthroughProof;
    private int _breakthroughIndex;
    private bool _breakthroughStarted,_breakthroughFinishing;
    private bool _switchingProof002,_forcedSwitchProof002,_voluntarySwitchProof002;
    private readonly HashSet<string> _breakthroughConfused=[];
    private readonly HashSet<string> _breakthroughCaptured=[];
    private readonly List<object> _breakthroughEvidence=[];
    private readonly (string Symbol,int X,int Y)[] _breakthroughTargets=[("TRAINER_RICK",25,16),("TRAINER_ALLEN",19,5),("TRAINER_TIANA",8,8)];
    private static string BreakthroughFingerprint(TraversalSession s)=>Convert.ToHexString(SHA256.HashData(
        System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{domain=s.CaptureGameSave(),identity=s.GameState.PlayerIdentity}))));
    private void ReadBreakthroughArguments(string[] args)
    {
        _breakthroughProof=args.FirstOrDefault(a=>a.StartsWith("--breakthrough-proof="))?.Split('=',2)[1];
        _switchingProof002=args.Contains("--switching-proof002");
        if(_switchingProof002&&_breakthroughProof is null)throw new ArgumentException("Switching proof requires the existing directed trainer proof.");
        if(_breakthroughProof is not(null or "write" or "read"))throw new ArgumentException("Unknown breakthrough proof phase.");
        if(_breakthroughProof is not null&&(!args.Any(a=>a.StartsWith("--save-dir="))||_gameSaveProof is not null))
            throw new ArgumentException("Use a private save directory and one proof controller.");
    }
    private ApplicationGameState? PrepareBreakthroughIdentity(ApplicationGameState? state,string[] args)
    {
        var seed=args.FirstOrDefault(a=>a.StartsWith("--player-identity-seed="))?.Split('=',2)[1];
        if(seed is null)return state;
        if(_requestedLoad is not null||_breakthroughProof=="read"||state is null||!uint.TryParse(seed,out uint value))
            throw new InvalidOperationException("Identity initialization requires an explicit seed and a new owned session; never load.");
        state.BeginNewGamePlayerIdentity(value);state.CompleteNewGamePlayerIdentity();
        if(_switchingProof002)
        {
            // Explicit private diagnostic preparation, never legal new-game
            // acquisition. Battle/party changes below still use normal UI.
            var original=state.Party.Active!;
            state.Party.SetSlot(0,original with{CurrentHp=1,Status=new(PrimaryStatusCondition.Poison)});
            for(int slot=1;slot<=2;slot++)state.Party.SetSlot(slot,original with{Personality=original.Personality+(uint)slot});
        }
        return state;
    }
    private TrainerCampaignConfiguration098? BreakthroughTrainerConfiguration(string[] args,TrainerDevelopmentStart? development)
    {
        string? mode=args.FirstOrDefault(a=>a.StartsWith("--trainer-seed-contract="))?.Split('=',2)[1];
        if(mode is not(null or "semantic-v1"))throw new ArgumentException("Unknown edition trainer seed contract.");
        if(_breakthroughProof is not null&&mode!="semantic-v1")throw new ArgumentException("Declare --trainer-seed-contract=semantic-v1 explicitly; this is not native ABI parity.");
        return mode=="semantic-v1"?TrainerCampaignConfiguration098.SemanticV1():development?.Configuration();
    }
    private void DriveBreakthroughProof(long tick)
    {
        if(_breakthroughProof is null||_breakthroughFinishing)return;
        if(tick>15000)throw new InvalidOperationException("Directed breakthrough scenario timed out.");
        if(_session.GameState.PlayerIdentity is null)throw new InvalidOperationException("A V2 identity is required; no ID invented.");
        if(_breakthroughProof=="read")
        {
            if(tick%10!=0)return;
            if(!_breakthroughStarted)
            {
                if(_session.GameState.IdentityOrigin!=PlayerIdentityOrigin001.RestoredV2)throw new InvalidOperationException("Expected restored V2 identity.");
                _breakthroughStarted=true;TrainerProofKey(Key.Z);
                if(_session.Events!.Snapshot.Dialogue?.MessageId!="Route102_Text_TianaPostBattle"||_session.Events.TrainerBattles!.ActiveSession is not null)
                    throw new InvalidOperationException("Reload repeated defeated trainer.");
                return;
            }
            if(_session.Events!.Snapshot.Dialogue is not null){TrainerProofKey(Key.Z);return;}
            if(!_session.Events.IsActive)FinishBreakthroughProof();return;
        }
        var events=_session.Events!;
        if(_trainerMenu?.Snapshot is{} view)
        {
            if(tick%10!=0)return;
            var campaign=events.TrainerBattles!;var active=campaign.ActiveSession!;
            if(_switchingProof002)
            {
                if(view.Phase=="Forced")
                {
                    var before=_session.GameState.RandomState;Capture("switching-forced");TrainerProofKey(Key.Z);
                    if(active.PlayerActiveSlot!=1||before!=_session.GameState.RandomState)throw new InvalidOperationException("Forced replacement changed RNG or selected the wrong owned reserve.");
                    _forcedSwitchProof002=true;_breakthroughEvidence.Add(new{kind="ForcedSwitch002",before,after=_session.GameState.RandomState,party=_session.Party.Snapshot()});return;
                }
                if(_forcedSwitchProof002&&!_voluntarySwitchProof002)
                {
                    if(view.Phase=="Message"){TrainerProofKey(Key.Z);return;}
                    if(view.Phase=="Actions"){if(view.ActionSelection!=2){TrainerProofKey(Key.Down);return;}TrainerProofKey(Key.Z);return;}
                    if(view.Phase=="Party")
                    {
                        Capture("switching-party");var before=_session.GameState.RandomState;TrainerProofKey(Key.Z);
                        if(active.PlayerActiveSlot!=2)throw new InvalidOperationException("Voluntary replacement did not use the owned reserve.");
                        _voluntarySwitchProof002=true;Capture("switching-return");_breakthroughEvidence.Add(new{kind="VoluntarySwitch002",before,after=_session.GameState.RandomState,party=_session.Party.Snapshot(),turn=active.LastResolvedTurn});return;
                    }
                }
            }
            if(_breakthroughCaptured.Add(campaign.Request!.TrainerSymbol))Capture("breakthrough-"+campaign.Request.TrainerSymbol);
            string member=campaign.Request!.TrainerSymbol+":"+active.TrainerParty.ActiveSlot;
            // The real menu remembers POKéMON after a switch. The directed
            // controller must explicitly return to FIGHT, not keep switching.
            if(view.Phase=="Actions"&&view.ActionSelection!=0){TrainerProofKey(Key.Up);return;}
            if(view.Phase=="Moves")
            {
                bool confuse=view.Moves[0].Id==MoveId.FocusEnergy?!active.Battle.PlayerVolatile.FocusEnergy:!_breakthroughConfused.Contains(member);int desired=confuse?0:1;
                if(view.MoveSelection!=desired){TrainerProofKey(BattleMenuGrid001.Toward(view.MoveSelection,desired) switch{CampaignBattleCommand.Left=>Key.Left,CampaignBattleCommand.Right=>Key.Right,CampaignBattleCommand.Up=>Key.Up,_=>Key.Down});return;}
                var before=_session.GameState.RandomState;
                var actorBefore=_session.Party.Snapshot();
                var enemyBefore=active.TrainerParty.Snapshot();
                var generation=campaign.GenerationTrace;
                TrainerProofKey(Key.Z);
                if(confuse)_breakthroughConfused.Add(member);
                _breakthroughEvidence.Add(new{kind="Turn",tick,trainer=campaign.Request.TrainerSymbol,slot=active.TrainerParty.ActiveSlot,slotBefore=enemyBefore.ActiveSlot,
                    before,after=_session.GameState.RandomState,actorBefore,enemyBefore,generation,turn=active.LastResolvedTurn,
                    decision=active.LastTrainerDecision,enemyConfusion=active.Battle.OpponentVolatile.ConfusionTurns});
                return;
            }
            if(view.Phase=="Learn"){TrainerProofKey(Key.X);return;}
            TrainerProofKey(Key.Z);return;
        }
        if(events.Snapshot.Dialogue is not null){if(tick%10==0)TrainerProofKey(Key.Z);return;}
        if(events.IsActive)return;
        if(_breakthroughStarted)
        {
            string symbol=_breakthroughTargets[_breakthroughIndex].Symbol;var reward=SourceTrainerRewards098.GetNormalSingle(symbol);
            if(!_session.CaptureGameSave().World.RewardLedger.Contains("trainer:"+TrainerCampaignSession098.DefeatFlagKey(reward.DefeatFlagIndex)))
                throw new InvalidOperationException("Trainer ended without confirmed reward: "+events.Snapshot.LastResult);
            _breakthroughEvidence.Add(new{kind="WorldReturn",trainer=symbol,party=_session.Party.Snapshot(),random=_session.GameState.RandomState,money=_session.GameState.Wallet.Money,world=_session.Snapshot});
            _breakthroughStarted=false;_breakthroughIndex++;
            if(_breakthroughIndex==_breakthroughTargets.Length){FinishBreakthroughProof();return;}
        }
        var goal=_breakthroughTargets[_breakthroughIndex];
        if(_session.Snapshot.Phase!="Idle"){Inject(null);return;}
        if(_session.Snapshot.X==goal.X&&_session.Snapshot.Y==goal.Y)
        {
            if(_session.Snapshot.Facing!=Facing.Up){Inject("Up");return;}
            Inject(null);_breakthroughStarted=true;TrainerProofKey(Key.Z);return;
        }
        Inject(BreakthroughWalkDirection(goal.X,goal.Y));
    }
    private string BreakthroughWalkDirection(int x,int y)
    {
        var start=(_session.Snapshot.X,_session.Snapshot.Y);var goal=(x,y);var map=_session.Catalogue.Find(_session.Snapshot.Map)!;
        var blocked=_session.Actors.Select(a=>((int)a.X,(int)a.Y)).ToHashSet();
        var pending=new Queue<(int,int)>();pending.Enqueue(start);var first=new Dictionary<(int,int),string>{{start,""}};
        (string Direction,int X,int Y)[] directions=[("Up",0,-1),("Left",-1,0),("Right",1,0),("Down",0,1)];
        while(pending.TryDequeue(out var p))
            foreach(var d in directions)
            {
                var next=(p.Item1+d.X,p.Item2+d.Y);
                if(first.ContainsKey(next)||blocked.Contains(next)||map.Cell(next.Item1,next.Item2) is not{Collision:0})continue;
                first[next]=p==start?d.Direction:first[p];if(next==goal)return first[next];pending.Enqueue(next);
            }
        throw new InvalidOperationException("No directed walk path to original trainer; do not teleport or reset the party.");
    }
    private async void FinishBreakthroughProof()
    {
        _breakthroughFinishing=true;_finishing=true;Inject(null);
        try
        {
            var domain=_session.CaptureGameSave();
            if(domain.Money!=176||domain.World.RewardLedger.Count(k=>k.StartsWith("trainer:"))!=3||domain.World.Map!="MAP_ROUTE102")
                throw new InvalidOperationException("Unexpected three-trainer outcome.");
            if(_switchingProof002&&_breakthroughProof=="write"&&(!_forcedSwitchProof002||!_voluntarySwitchProof002))throw new InvalidOperationException("Switching UI proof did not exercise both command boundaries.");
            if(_breakthroughProof=="write")
            {var saved=_saveStore.Save(_saveSlot,_session);if(!saved.Success)throw new InvalidOperationException(saved.Reason);}
            else
            {
                string fingerprint=BreakthroughFingerprint(_session);var previous=_session;TrainerProofKey(Key.F9);
                if(ReferenceEquals(previous,_session)||fingerprint!=BreakthroughFingerprint(_session))throw new InvalidOperationException("F9 changed restored persistent state.");
            }
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            Directory.CreateDirectory(_evidence!);_viewport.GetTexture().GetImage().SavePng(Path.Combine(_evidence!,"breakthrough-world.png"));
            File.WriteAllText(Path.Combine(_evidence!,"breakthrough-result.json"),JsonSerializer.Serialize(new
            {
                status="PASS",phase=_breakthroughProof,kind="DIRECTED_RUNTIME_NOT_AUTONOMOUS_GAMEPLAY",processId=System.Environment.ProcessId,
                contract=TrainerSeedContractV1.Contract,nativeAbiCertified=false,identity=_session.GameState.PlayerIdentity,origin=_session.GameState.IdentityOrigin,
                state=_session.CaptureGameSave(),random=_session.GameState.RandomState,fingerprint=BreakthroughFingerprint(_session),saveFile=SaveFile,
                saveSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SaveFile))),observations=_breakthroughEvidence,
                maxFps=Engine.MaxFps,physicsTicks=Engine.PhysicsTicksPerSecond,partyResetBetweenTrainers=false,walkedBetweenOriginalNpcs=true,
                switchingProof002=_switchingProof002,forcedSwitchProof002=_forcedSwitchProof002,voluntarySwitchProof002=_voluntarySwitchProof002,privatePartyPreparation=_switchingProof002
            },new JsonSerializerOptions{WriteIndented=true}));
            GD.Print("BREAKTHROUGH001 PASS "+_breakthroughProof);GetTree().Quit();
        }
        catch(Exception ex){Fail(ex);}
    }
}
