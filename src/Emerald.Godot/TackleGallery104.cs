using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Godot;
using System.Text.Json;

/// <summary>Explicitly requested production-renderer fixtures, not campaign progress.</summary>
public partial class TackleGallery104 : Control
{
    private SubViewport _view=null!;
    private BattleOverlay066 _overlay=null!;
    private OriginalCampaignSound005 _sound=null!;
    private readonly BattleVisualPlayback003 _playback=new();
    private readonly List<object> _results=[],_frames=[],_audio=[];
    private string _output="",_name="";
    private int _case;
    private bool _capturing,_finishing;
    private CampaignBattleSnapshot _before=null!,_after=null!;
    private Sfc32Random _random;
    private Sfc32State _confirmed;
    private static readonly (string Name,int Actor,bool Scenes,int Branch)[] Cases=
    [
        ("player",0,true,0),("opponent",1,true,0),
        ("player-scenes-off",0,false,0),("opponent-scenes-off",1,false,0),
        ("miss",0,true,1),("immune",1,true,2),("resisted",0,false,3),("super-effective",0,false,4)
    ];
    public override void _Ready()
    {
        try
        {
            var args=OS.GetCmdlineUserArgs();
            if(!args.Any(a=>a.StartsWith("--save-dir="))||!args.Any(a=>a.StartsWith("--evidence-dir=")))
                throw new InvalidOperationException("Private output and unused private save directory required.");
            _output=args.First(a=>a.StartsWith("--evidence-dir=")).Split('=',2)[1];
            if(Directory.Exists(_output))throw new IOException("Preserve previous gallery.");
            Directory.CreateDirectory(_output);
            _view=new(){Size=new(240,160),RenderTargetUpdateMode=SubViewport.UpdateMode.Always,
                CanvasItemDefaultTextureFilter=Viewport.DefaultCanvasItemTextureFilter.Nearest};
            AddChild(_view);
            var picture=new TextureRect{Texture=_view.GetTexture(),TextureFilter=TextureFilterEnum.Nearest,
                ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.Scale};
            AddChild(picture);picture.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _overlay=new();_view.AddChild(_overlay);
            _sound=new();AddChild(_sound);
            StartCase();
        }
        catch(Exception ex){Fail(ex);}
    }
    private void StartCase()
    {
        if(_case==Cases.Length){Finish();return;}
        var c=Cases[_case];_name=c.Name;_playback.Cancel();_random=new(3);
        var player=new PersistentPokemon(SpeciesId.Mudkip,10,ExperienceTables.For(GrowthRate.MediumSlow,10),
            NatureId.Hardy,IndividualValues.Max,new(),0);
        var foe=player with{Species=SpeciesId.Zigzagoon};
        MoveId own=c.Actor==0?MoveId.Tackle:MoveId.Growl,enemy=c.Actor==1?MoveId.Tackle:MoveId.Growl;
        var battle=new BattleState(player,foe,[own],[enemy],deferVictoryRewards:true);
        CampaignBattleSnapshot Snapshot(long revision)=>new("tackle104:"+_name,revision,"Actions",0,true,0,0,"Choose an action.",
            player.Species,foe.Species,player.Level,foe.Level,battle.PlayerHp,player.CalculateStats().Hp,
            battle.OpponentHp,foe.CalculateStats().Hp,
            [new(own,MoveCatalog.Get(own).Name,battle.PlayerPp[own],MoveCatalog.Get(own).Pp)],null,_random.Capture())
            {PlayerIdentity003=100,OpponentIdentity003=200,PlayerName="MUDKIP",OpponentName="ZIGZAGOON"};
        _before=Snapshot(1);
        _playback.Observe(_before,false,battleScenes:c.Scenes);_playback.CompleteForTest();
        TurnResult turn;
        if(c.Branch==0)
        {
            turn=battle.ResolveTurn(own,ref _random,enemy);_after=Snapshot(2);
        }
        else
        {
            uint damage=c.Branch>=3?5u:0u;
            double multiplier=c.Branch switch {3=>0.5,4=>2,_=>0};
            var action=new ActionResult(true,c.Branch!=1,MoveId.Tackle,
                c.Branch!=1?new(damage,100,false,multiplier,(11,22,33,44)):null,null);
            var none=new ActionResult(false,false,null,null,null);
            _after=_before with{Revision=2,OpponentHp=(ushort)(_before.OpponentHp-damage)};
            turn=new(c.Actor==0?action:none,c.Actor==1?action:none,BattleStatus.AwaitingAction,
                _after.PlayerHp,_after.OpponentHp,(11,22,33,44)){PlayerActionOrder003=[c.Actor==0]};
        }
        _confirmed=_random.Capture();_playback.Commit(_before,_after,turn);
        _results.Add(new {Case=_name,c.Actor,c.Scenes,Fixture=c.Branch==0?"REAL_BATTLE_RULE_RESULT":"LITERAL_RULE_RESULT_FOR_PRESENTATION",
            Before=_before,After=_after,Turn=turn,Events=_playback.Pending.ToArray()});
        Render();
    }
    private void Render()
    {
        var sample=_playback.Sample;
        _overlay.Visual003=sample;_overlay.Present(sample.Snapshot??_after);
    }
    public override void _PhysicsProcess(double delta)
    {
        if(_capturing||_finishing)return;
        try
        {
            if(_random.Capture()!=_confirmed)throw new InvalidOperationException("Presentation consumed battle RNG.");
            if(!_playback.Busy)
            {
                if(_playback.Sample.Snapshot!=_after)throw new InvalidOperationException("Presentation changed the confirmed result.");
                _case++;StartCase();return;
            }
            var sample=_playback.Sample;Render();
            if(sample.Event is {NativeTackle104:true} or {Kind:BattleVisualKind003.HitFeedback104})
            {Capture(sample);return;}
            _sound.ObserveBattleMove008(sample,1);
            if(!_playback.ConfirmMessage())_playback.Advance();
        }
        catch(Exception ex){Fail(ex);}
    }
    private async void Capture(BattleVisualSample003 sample)
    {
        _capturing=true;
        try
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            string label=$"{_name}-{sample.Event!.Kind}-{sample.Tick:D2}";
            using var image=_view.GetTexture().GetImage();
            if(image.SavePng(Path.Combine(_output,label+".png"))!=Error.Ok)throw new IOException(label);
            _frames.Add(new{Case=_name,Label=label,Kind=sample.Event.Kind.ToString(),sample.Tick,
                Frame=sample.Event.NativeTackle104?SourceTacklePresentation104.At(sample.Tick,sample.Event.Actor):(object?)null,
                Geometry=_overlay.Geometry.ToArray(),Snapshot=sample.Snapshot});
            if(sample.Event.NativeTackle104&&sample.Tick==SourceTacklePresentation104.SoundTick)
                _audio.Add(new{Case=_name,Tick=sample.Tick,Cue=SourceTacklePresentation104.Sound,
                    Actor=sample.Event.Actor^1});
            if(sample.Event.Kind==BattleVisualKind003.HitFeedback104&&sample.Tick==0)
                _audio.Add(new{Case=_name,Tick=sample.Tick,Cue=sample.Event.Sound.Cue,Actor=sample.Event.Actor});
            _sound.ObserveBattleMove008(sample,1);
            _playback.Advance();
        }
        catch(Exception ex){Fail(ex);}
        finally{_capturing=false;}
    }
    private async void Finish()
    {
        _finishing=true;
        try
        {
            File.WriteAllText(Path.Combine(_output,"tackle104.json"),JsonSerializer.Serialize(new
            {
                Status="PASS_DIRECTED_COMPONENT_FIXTURES",Results=_results,Frames=_frames,Audio=_audio,
                FrameRate=Engine.MaxFps,AutonomousGameplay="NOT_TESTED",
                Note="Ordinary hits use real battle results. The other result branches use explicit presentation fixtures."
            }));
            ulong deadline=Time.GetTicksMsec()+3000;
            while(_sound.CuesBusy005 && Time.GetTicksMsec()<deadline)
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(_sound.CuesBusy005)throw new InvalidOperationException("Tackle gallery audio did not drain.");
            _sound.PrepareProcessShutdown005();
            await ToSignal(GetTree().CreateTimer(0.2),SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch(Exception ex){Fail(ex);}
    }
    private void Fail(Exception ex){_finishing=true;_sound?.PrepareProcessShutdown005();GD.PushError(ex.ToString());GetTree().Quit(1);}
}

