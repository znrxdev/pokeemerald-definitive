using Godot;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;

/// <summary>Directed real Battle results rendered by the production coordinator.
/// Private combat inputs, not campaign acquisition or autonomous gameplay.</summary>
public partial class BattleAnimationGallery003 : Control
{
    public string Output {get;set;}="";
    public bool WaterMechanics002 {get;set;}
    private bool _waveProbe002;
    private bool _surfProbe002;
    private readonly HashSet<string> _surfCaptures002 = [];
    private bool SurfOpponent002 => _surfProbe002 && _case == 1;
    private BattleState? _twoTurnBattle002;
    private bool _bounceStrike002;
    private OriginalCampaignSound005? _waterSound002;
    private OriginalCryAudio001? _waterCry002;
    private BattleState? _openingBattle002;
    private Func<CampaignBattleSnapshot>? _openingSnapshot002;
    private MoveId _openingMove002;
    private readonly HashSet<string> _introCaptures002=[];
    private BattleOverlay066 _overlay=null!;
    private readonly BattleVisualPlayback003 _playback=new();
    private readonly List<object> _results=[];
    private int _case,_tick;private bool _finishing;
    private readonly HashSet<long> _captured=[];
    private Sfc32Random _rng;
    private Sfc32State _confirmed;
    private CampaignBattleSnapshot _after=null!;
    private static readonly MoveId[] BaselineCases=[MoveId.Tackle,MoveId.QuickAttack,MoveId.Pound,MoveId.Scratch,MoveId.WaterGun,MoveId.Ember,MoveId.Absorb,MoveId.Confusion,MoveId.ConfuseRay,MoveId.Supersonic,MoveId.FocusEnergy,MoveId.Growl,MoveId.StringShot,MoveId.SandAttack,MoveId.Recover,MoveId.DoubleSlap,MoveId.PoisonSting];
    private MoveId[] Cases => WaterMechanics002 ? _surfProbe002 ? [MoveId.Surf,MoveId.Surf] : [MoveId.Soak,MoveId.Bounce] : BaselineCases;
    private string CaseName003
    {
        get
        {
            if (_surfProbe002) return SurfOpponent002 ? "SurfOpponent" : "SurfPlayer";
            if (_case >= Cases.Length) return "SourceAiTorchic";
            if (Cases[_case] != MoveId.Bounce) return Cases[_case].ToString();
            return _bounceStrike002 ? "BounceStrike" : "BounceCharge";
        }
    }
    public override void _Ready()
    {
        try
        {
            if(Directory.Exists(Output))throw new IOException("Preserve previous gallery.");Directory.CreateDirectory(Output);
            _waveProbe002 = WaterMechanics002 && OS.GetCmdlineUserArgs().Contains("--water-wave-proof002");
            _surfProbe002 = WaterMechanics002 && OS.GetCmdlineUserArgs().Contains("--surf-attack-proof002");
            float scale=Math.Max(1,MathF.Floor(Math.Min(Size.X/240,Size.Y/160)));
            _overlay=new(){Scale=new(scale,scale),Position=(Size-new Vector2(240,160)*scale)/2};AddChild(_overlay);_overlay.ClipContents=true;
            if(WaterMechanics002)
            {
                _waterSound002=new();AddChild(_waterSound002);
                _waterCry002=new();AddChild(_waterCry002);
                if(!_waterSound002.SourceCuesReady002)throw new InvalidDataException("Production sound coordinator did not initialize.");
            }
            NextCase();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    private void NextCase()
    {
        if(_case==Cases.Length){BeginSourceAi003();return;}
        var move=Cases[_case];_tick=0;_playback.Cancel();_bounceStrike002=false;
        var mon=new PersistentPokemon(SpeciesId.Mudkip,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),0);
        byte foeLevel = _waveProbe002 ? (byte)29 : (byte)30;
        var foe=mon with{Species=SpeciesId.Treecko,Level=foeLevel,Experience=ExperienceTables.For(GrowthRate.MediumSlow,foeLevel)};
        var playerMove = SurfOpponent002 ? MoveId.Withdraw : move;
        var battle=new BattleState(mon,foe,[playerMove],[SurfOpponent002 ? move : MoveId.Withdraw],deferVictoryRewards:true);
        var member=PartyPokemon.Create(100,mon,[new((int)playerMove,MoveCatalog.Get(playerMove).Pp,MoveCatalog.Get(playerMove).Pp)],currentHp:move is MoveId.Absorb or MoveId.Recover?(ushort)20:null);
        battle.SwitchPlayer(member);
        CampaignBattleSnapshot Snapshot()=>new("gallery:"+move,1,"Actions",0,true,0,0,"Choose an action.",mon.Species,foe.Species,mon.Level,foe.Level,battle.PlayerHp,mon.CalculateStats().Hp,battle.OpponentHp,foe.CalculateStats().Hp,[new(playerMove,MoveCatalog.Get(playerMove).Name,battle.PlayerPp[playerMove],MoveCatalog.Get(playerMove).Pp)],null,_rng.Capture())
            {PlayerIdentity003=100,OpponentIdentity003=200,PlayerName="MUDKIP",OpponentName="TREECKO",
                PlayerAirborne002=battle.PlayerAirborne002,OpponentAirborne002=battle.OpponentAirborne002,
                Terrain002=WaterMechanics002?move==MoveId.Soak?CampaignBattleTerrain002.Pond:CampaignBattleTerrain002.Water:CampaignBattleTerrain002.Grass};
        _rng=new(3);var before=Snapshot();_playback.Observe(before,false);
        if(WaterMechanics002)
        {
            _openingBattle002=battle;_openingSnapshot002=Snapshot;_openingMove002=move;
            _after=before;_confirmed=_rng.Capture();
            _results.Add(new{Kind="SOURCE_WATER_INTRO_DIRECTED_PRIVATE_SPECIES",Terrain=before.Terrain002,
                Random=_confirmed,Events=_playback.Pending.ToArray()});Render();return;
        }
        _playback.CompleteForTest();ResolveCase002(battle,move,Snapshot);
    }
    private void ResolveCase002(BattleState battle,MoveId move,Func<CampaignBattleSnapshot> snapshot)
    {
        var before=snapshot();var turn=battle.ResolveTurn(SurfOpponent002 ? MoveId.Withdraw : move,ref _rng,SurfOpponent002 ? move : MoveId.Withdraw);
        _after=snapshot() with{Revision=2};_confirmed=_rng.Capture();_playback.Commit(before,_after,turn);
        _twoTurnBattle002=move==MoveId.Bounce?battle:null;
        _results.Add(new{Move=move,Kind="REAL_BATTLE_RESULT_DIRECTED_PRIVATE_INPUTS",Family=MoveVisualRules003.Family(move),
            SourceVisualParity=move switch
            {
                MoveId.Bounce => "SOURCE_BOUNCE_CALLBACKS_NO_NATIVE_RASTER_PARITY",
                MoveId.Surf => "SOURCE_SURF_BG_TASKS_PALETTE_SOUND_NO_NATIVE_RASTER_PARITY",
                _ => "SOURCE_MESSAGE_CHOREOGRAPHY_PENDING"
            },
            Before=before,After=_after,Turn=turn,ConfirmedRandom=_confirmed,Events=_playback.Pending.ToArray()});
        Render();
    }
    private void BeginBounceStrike002()
    {
        var battle=_twoTurnBattle002??throw new InvalidOperationException("Missing charging battle owner.");
        var before=_after;
        var turn=battle.ResolveTurn(MoveId.Bounce,ref _rng,MoveId.Withdraw);
        _after=before with{Revision=before.Revision+1,PlayerHp=battle.PlayerHp,OpponentHp=battle.OpponentHp,
            PlayerAirborne002=battle.PlayerAirborne002,OpponentAirborne002=battle.OpponentAirborne002,
            PlayerStatus=battle.PlayerStatus.Condition,OpponentStatus=battle.OpponentStatus.Condition,RandomState=_rng.Capture(),
            Moves=[new(MoveId.Bounce,"Bounce",battle.PlayerPp[MoveId.Bounce],5)]};
        if(_after.PlayerAirborne002||battle.PlayerPp[MoveId.Bounce]!=4)
            throw new InvalidOperationException("Bounce release failed its independent visibility/PP contract.");
        _bounceStrike002=true;_confirmed=_rng.Capture();_playback.Commit(before,_after,turn);
        _results.Add(new{Move=MoveId.Bounce,Kind="REAL_TWO_TURN_CONTINUATION_PRIVATE_INPUTS",
            SourceVisualParity="SOURCE_BOUNCE_CALLBACKS_NO_NATIVE_PIXEL_OR_AUDIO_PARITY_CLAIM",Before=before,After=_after,Turn=turn,
            ConfirmedRandom=_confirmed,Events=_playback.Pending.ToArray()});Render();
    }

    private void BeginSourceAi003()
    {
        _playback.Cancel();_tick=0;_rng=new(3);
        var mon=new PersistentPokemon(SpeciesId.Treecko,5,ExperienceTables.For(GrowthRate.MediumSlow,5),NatureId.Hardy,new(),new(),65);
        var member=PartyPokemon.Create(123,mon,[new((int)MoveId.Leer,30,30)],currentHp:13);
        var party=new PartyState([member]);party.SelectActive(0);
        const string trainer="TRAINER_BRENDAN_ROUTE_103_TREECKO";
        var (projection,trace)=TrainerSeedContractV1.Generate(trainer,0x12345678,ref _rng);
        var session=new TrainerBattleSession(party,trainer,projection,new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove|TrainerAiFlags.TryToFaint|TrainerAiFlags.ForceSetupFirstTurn,sourceTryToFaintV3:true));
        session.PrepareEntryEvents109(ref _rng);var b=session.Battle;
        CampaignBattleSnapshot Snapshot()=>new("source-ai003",1,"Actions",0,true,0,0,"Source Torchic team.",b.Player.Species,b.Opponent.Species,b.Player.Level,b.Opponent.Level,b.PlayerHp,b.Player.CalculateStats().Hp,b.OpponentHp,b.Opponent.CalculateStats().Hp,[new(MoveId.Leer,"Leer",b.PlayerPp[MoveId.Leer],30)],null,_rng.Capture()){PlayerIdentity003=123,OpponentIdentity003=session.TrainerParty.Active!.Personality,PlayerName="TREECKO",OpponentName="TORCHIC"};
        var before=Snapshot();_playback.Observe(before,true,trainer);_playback.CompleteForTest();
        var turn=session.ResolveTurn(MoveId.Leer,ref _rng);_after=Snapshot()with{Revision=2};_confirmed=_rng.Capture();
        if(session.LastTrainerDecision is not{Move:MoveId.Ember,Score:104} decision)throw new InvalidOperationException("Independent source Torchic slow-KO vector failed.");
        _playback.Commit(before,_after,turn);
        _results.Add(new{TrainerSymbol=trainer,Generation=trace,Decision=decision,Before=before,After=_after,Turn=turn,ConfirmedRandom=_confirmed,Kind="AUTHENTIC_SOURCE_TEAM_DIRECTED_PRIVATE_PLAYER_STATE",Events=_playback.Pending.ToArray()});Render();
    }
    private void Render(){_overlay.Visual003=_playback.Sample.Snapshot is not null?_playback.Sample:null;_overlay.Present(_playback.Sample.Snapshot);}
    public override async void _PhysicsProcess(double delta)
    {
        if(_finishing||_overlay is null)return;
        try
        {
            _tick++;if(_rng.Capture()!=_confirmed)throw new InvalidOperationException("Visual gallery changed battle RNG.");
            if (_overlay.GetChildCount() != 0)
                throw new InvalidOperationException("Transient visual nodes accumulated in the overlay.");
            _playback.AdvanceSceneClock002();
            var sample=_playback.Sample;
            if (_surfProbe002 && sample.Event is { Kind: BattleVisualKind003.Move, Move: MoveId.Surf } &&
                sample.Tick is 0 or 1 or 4 or 12 or 25 or 48 or 108 or 109 or 132 or 133 or 134 or 135 &&
                _surfCaptures002.Add(CaseName003 + ":" + sample.Tick))
            {
                _finishing = true;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                frame.SavePng(Path.Combine(Output, $"{CaseName003}-native-{sample.Tick:D3}.png"));
                _finishing = false;
            }
            if (_waveProbe002 && sample is { Transition: BattleTransition003.Wave, Event.Kind: BattleVisualKind003.Transition }
                && sample.Tick is 0 or 7 or 47 or 48 or 64 or 81 or 82 or 83)
            {
                _finishing = true;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                frame.SavePng(Path.Combine(Output, $"{CaseName003}-wave-{sample.Tick:D3}.png"));
                _finishing = false;
            }
            if(WaterMechanics002&&sample.WaterIntroTick002 is {} intro
                &&new[]{0,16,32,33,65,66,90,125,126,153,154}.Contains(intro)
                &&_introCaptures002.Add(_case+":"+intro))
            {
                _finishing=true;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var opening=GetViewport().GetTexture().GetImage();
                opening.SavePng(Path.Combine(Output,$"{CaseName003}-intro-{intro:D3}.png"));_finishing=false;
            }
            if(sample.Event is{} clip&&(sample.Tick>=clip.Duration/2||clip.RequiresConfirmation)&&_captured.Add(clip.Id))
            {
                _finishing=true;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(Output,$"{CaseName003}-{clip.Kind}-{clip.Id}.png"));_finishing=false;
                if(clip.RequiresConfirmation)_playback.ConfirmMessage();
            }
            _waterCry002?.ObserveSendOut(sample);
            if (_surfProbe002 && sample.Event is { Kind: BattleVisualKind003.Move, Move: MoveId.Surf } surf &&
                sample.Tick == SourceSurfAttack002.SoundTick)
                _results.Add(new { Kind = "SOURCE_SURF_SOUND_BOUNDARY", surf.Actor, sample.Tick, Sound = SourceSurfAttack002.Sound });
            _waterSound002?.ObserveBattleMove008(sample,1);
            _playback.Advance();Render();
            if(_playback.Busy)return;
            if(_playback.Sample.Snapshot!=_after)throw new InvalidOperationException("Final visual snapshot differs from confirmed result.");
            if(_openingBattle002 is {} openingBattle)
            {
                var snapshot=_openingSnapshot002!;_openingBattle002=null;_openingSnapshot002=null;
                ResolveCase002(openingBattle,_openingMove002,snapshot);return;
            }
            if(_twoTurnBattle002 is not null&&!_bounceStrike002)
            {
                _finishing=true;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var settled=GetViewport().GetTexture().GetImage();
                settled.SavePng(Path.Combine(Output,"BounceCharge-settled.png"));_finishing=false;
                BeginBounceStrike002();return;
            }
            _case++;
            if(WaterMechanics002&&_case==Cases.Length)_case++;
            if(_case<=Cases.Length){NextCase();return;}
            _finishing=true;
            using var surface = GetViewport().GetTexture().GetImage();
            System.IO.File.WriteAllText(Path.Combine(Output,"animation-gallery.json"),JsonSerializer.Serialize(new
            {
                Status="PASS",Kind="REAL_BATTLE_RESULTS_VISUAL_GALLERY_NOT_CAMPAIGN",Moves=Cases.Length,
                SourceTrainerCases=WaterMechanics002?0:1,CombatRngUnchangedDuringVisualTime=true,
                TemporarySceneNodesCreated=0,OverlayChildNodesCheckedEveryTick=true,Results=_results,Cries002=_waterCry002?.Receipts001,
                Geometry = new
                {
                    LogicalWidth = Size.X, LogicalHeight = Size.Y,
                    SurfaceWidth = surface.GetWidth(), SurfaceHeight = surface.GetHeight(),
                    OverlayX = _overlay.Position.X, OverlayY = _overlay.Position.Y,
                    ScaleX = _overlay.Scale.X, ScaleY = _overlay.Scale.Y
                }
            },new JsonSerializerOptions{WriteIndented=true}));
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
