using Godot;
using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using System.Text.Json;

/// <summary>Directed real Battle results rendered by the production coordinator.
/// Private combat inputs, not campaign acquisition or autonomous gameplay.</summary>
public partial class BattleAnimationGallery : Control
{
    public string Output {get;set;}="";
    public bool WaterMechanics {get;set;}
    private bool _waveProbe;
    private bool _surfProbe;
    private readonly HashSet<string> _surfCaptures = [];
    private bool SurfOpponent => _surfProbe && _case == 1;
    private BattleState? _twoTurnBattle;
    private bool _bounceStrike;
    private OriginalCampaignSound? _waterSound;
    private OriginalCryAudio? _waterCry;
    private BattleState? _openingBattle;
    private Func<CampaignBattleSnapshot>? _openingSnapshot;
    private MoveId _openingMove;
    private readonly HashSet<string> _introCaptures=[];
    private BattleOverlay _overlay=null!;
    private readonly BattleVisualPlayback _playback=new();
    private readonly List<object> _results=[];
    private int _case,_tick;private bool _finishing;
    private readonly HashSet<long> _captured=[];
    private Sfc32Random _rng;
    private Sfc32State _confirmed;
    private CampaignBattleSnapshot _after=null!;
    private static readonly MoveId[] BaselineCases=[MoveId.Tackle,MoveId.QuickAttack,MoveId.Pound,MoveId.Scratch,MoveId.WaterGun,MoveId.Ember,MoveId.Absorb,MoveId.Confusion,MoveId.ConfuseRay,MoveId.Supersonic,MoveId.FocusEnergy,MoveId.Growl,MoveId.StringShot,MoveId.SandAttack,MoveId.Recover,MoveId.DoubleSlap,MoveId.PoisonSting];
    private MoveId[] Cases => WaterMechanics ? _surfProbe ? [MoveId.Surf,MoveId.Surf] : [MoveId.Soak,MoveId.Bounce] : BaselineCases;
    private string CaseName
    {
        get
        {
            if (_surfProbe) return SurfOpponent ? "SurfOpponent" : "SurfPlayer";
            if (_case >= Cases.Length) return "SourceAiTorchic";
            if (Cases[_case] != MoveId.Bounce) return Cases[_case].ToString();
            return _bounceStrike ? "BounceStrike" : "BounceCharge";
        }
    }
    public override void _Ready()
    {
        try
        {
            if(Directory.Exists(Output))throw new IOException("Preserve previous gallery.");Directory.CreateDirectory(Output);
            _waveProbe = WaterMechanics && OS.GetCmdlineUserArgs().Contains("--water-wave-proof002");
            _surfProbe = WaterMechanics && OS.GetCmdlineUserArgs().Contains("--surf-attack-proof002");
            float scale=Math.Max(1,MathF.Floor(Math.Min(Size.X/240,Size.Y/160)));
            _overlay=new(){Scale=new(scale,scale),Position=(Size-new Vector2(240,160)*scale)/2};AddChild(_overlay);_overlay.ClipContents=true;
            if(WaterMechanics)
            {
                _waterSound=new();AddChild(_waterSound);
                _waterCry=new();AddChild(_waterCry);
                if(!_waterSound.SourceCuesReady)throw new InvalidDataException("Production sound coordinator did not initialize.");
            }
            NextCase();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    private void NextCase()
    {
        if(_case==Cases.Length){BeginSourceAi();return;}
        var move=Cases[_case];_tick=0;_playback.Cancel();_bounceStrike=false;
        var mon=new PersistentPokemon(SpeciesId.Mudkip,30,ExperienceTables.For(GrowthRate.MediumSlow,30),NatureId.Hardy,IndividualValues.Max,new(),0);
        byte foeLevel = _waveProbe ? (byte)29 : (byte)30;
        var foe=mon with{Species=SpeciesId.Treecko,Level=foeLevel,Experience=ExperienceTables.For(GrowthRate.MediumSlow,foeLevel)};
        var playerMove = SurfOpponent ? MoveId.Withdraw : move;
        var battle=new BattleState(mon,foe,[playerMove],[SurfOpponent ? move : MoveId.Withdraw],deferVictoryRewards:true);
        var member=PartyPokemon.Create(100,mon,[new((int)playerMove,MoveCatalog.Get(playerMove).Pp,MoveCatalog.Get(playerMove).Pp)],currentHp:move is MoveId.Absorb or MoveId.Recover?(ushort)20:null);
        battle.SwitchPlayer(member);
        CampaignBattleSnapshot Snapshot()=>new("gallery:"+move,1,"Actions",0,true,0,0,"Choose an action.",mon.Species,foe.Species,mon.Level,foe.Level,battle.PlayerHp,mon.CalculateStats().Hp,battle.OpponentHp,foe.CalculateStats().Hp,[new(playerMove,MoveCatalog.Get(playerMove).Name,battle.PlayerPp[playerMove],MoveCatalog.Get(playerMove).Pp)],null,_rng.Capture())
            {PlayerIdentity=100,OpponentIdentity=200,PlayerName="MUDKIP",OpponentName="TREECKO",
                PlayerAirborne=battle.PlayerAirborne,OpponentAirborne=battle.OpponentAirborne,
                Terrain=WaterMechanics?move==MoveId.Soak?CampaignBattleTerrain.Pond:CampaignBattleTerrain.Water:CampaignBattleTerrain.Grass};
        _rng=new(3);var before=Snapshot();_playback.Observe(before,false);
        if(WaterMechanics)
        {
            _openingBattle=battle;_openingSnapshot=Snapshot;_openingMove=move;
            _after=before;_confirmed=_rng.Capture();
            _results.Add(new{Kind="SOURCE_WATER_INTRO_DIRECTED_PRIVATE_SPECIES",Terrain=before.Terrain,
                Random=_confirmed,Events=_playback.Pending.ToArray()});Render();return;
        }
        _playback.CompleteForTest();ResolveCase(battle,move,Snapshot);
    }
    private void ResolveCase(BattleState battle,MoveId move,Func<CampaignBattleSnapshot> snapshot)
    {
        var before=snapshot();var turn=battle.ResolveTurn(SurfOpponent ? MoveId.Withdraw : move,ref _rng,SurfOpponent ? move : MoveId.Withdraw);
        _after=snapshot() with{Revision=2};_confirmed=_rng.Capture();_playback.Commit(before,_after,turn);
        _twoTurnBattle=move==MoveId.Bounce?battle:null;
        _results.Add(new{Move=move,Kind="REAL_BATTLE_RESULT_DIRECTED_PRIVATE_INPUTS",Family=MoveVisualRules.Family(move),
            SourceVisualParity=move switch
            {
                MoveId.Bounce => "SOURCE_BOUNCE_CALLBACKS_NO_NATIVE_RASTER_PARITY",
                MoveId.Surf => "SOURCE_SURF_BG_TASKS_PALETTE_SOUND_NO_NATIVE_RASTER_PARITY",
                _ => "SOURCE_MESSAGE_CHOREOGRAPHY_PENDING"
            },
            Before=before,After=_after,Turn=turn,ConfirmedRandom=_confirmed,Events=_playback.Pending.ToArray()});
        Render();
    }
    private void BeginBounceStrike()
    {
        var battle=_twoTurnBattle??throw new InvalidOperationException("Missing charging battle owner.");
        var before=_after;
        var turn=battle.ResolveTurn(MoveId.Bounce,ref _rng,MoveId.Withdraw);
        _after=before with{Revision=before.Revision+1,PlayerHp=battle.PlayerHp,OpponentHp=battle.OpponentHp,
            PlayerAirborne=battle.PlayerAirborne,OpponentAirborne=battle.OpponentAirborne,
            PlayerStatus=battle.PlayerStatus.Condition,OpponentStatus=battle.OpponentStatus.Condition,RandomState=_rng.Capture(),
            Moves=[new(MoveId.Bounce,"Bounce",battle.PlayerPp[MoveId.Bounce],5)]};
        if(_after.PlayerAirborne||battle.PlayerPp[MoveId.Bounce]!=4)
            throw new InvalidOperationException("Bounce release failed its independent visibility/PP contract.");
        _bounceStrike=true;_confirmed=_rng.Capture();_playback.Commit(before,_after,turn);
        _results.Add(new{Move=MoveId.Bounce,Kind="REAL_TWO_TURN_CONTINUATION_PRIVATE_INPUTS",
            SourceVisualParity="SOURCE_BOUNCE_CALLBACKS_NO_NATIVE_PIXEL_OR_AUDIO_PARITY_CLAIM",Before=before,After=_after,Turn=turn,
            ConfirmedRandom=_confirmed,Events=_playback.Pending.ToArray()});Render();
    }

    private void BeginSourceAi()
    {
        _playback.Cancel();_tick=0;_rng=new(3);
        var mon=new PersistentPokemon(SpeciesId.Treecko,5,ExperienceTables.For(GrowthRate.MediumSlow,5),NatureId.Hardy,new(),new(),65);
        var member=PartyPokemon.Create(123,mon,[new((int)MoveId.Leer,30,30)],currentHp:13);
        var party=new PartyState([member]);party.SelectActive(0);
        const string trainer="TRAINER_BRENDAN_ROUTE_103_TREECKO";
        var (projection,trace)=TrainerSeedContractV1.Generate(trainer,0x12345678,ref _rng);
        var session=new TrainerBattleSession(party,trainer,projection,new SourceBackedTrainerActionPolicy(TrainerAiFlags.CheckBadMove|TrainerAiFlags.TryToFaint|TrainerAiFlags.ForceSetupFirstTurn,sourceTryToFaintV3:true));
        session.PrepareEntryEvents(ref _rng);var b=session.Battle;
        CampaignBattleSnapshot Snapshot()=>new("source-ai003",1,"Actions",0,true,0,0,"Source Torchic team.",b.Player.Species,b.Opponent.Species,b.Player.Level,b.Opponent.Level,b.PlayerHp,b.Player.CalculateStats().Hp,b.OpponentHp,b.Opponent.CalculateStats().Hp,[new(MoveId.Leer,"Leer",b.PlayerPp[MoveId.Leer],30)],null,_rng.Capture()){PlayerIdentity=123,OpponentIdentity=session.TrainerParty.Active!.Personality,PlayerName="TREECKO",OpponentName="TORCHIC"};
        var before=Snapshot();_playback.Observe(before,true,trainer);_playback.CompleteForTest();
        var turn=session.ResolveTurn(MoveId.Leer,ref _rng);_after=Snapshot()with{Revision=2};_confirmed=_rng.Capture();
        if(session.LastTrainerDecision is not{Move:MoveId.Ember,Score:104} decision)throw new InvalidOperationException("Independent source Torchic slow-KO vector failed.");
        _playback.Commit(before,_after,turn);
        _results.Add(new{TrainerSymbol=trainer,Generation=trace,Decision=decision,Before=before,After=_after,Turn=turn,ConfirmedRandom=_confirmed,Kind="AUTHENTIC_SOURCE_TEAM_DIRECTED_PRIVATE_PLAYER_STATE",Events=_playback.Pending.ToArray()});Render();
    }
    private void Render(){_overlay.Visual=_playback.Sample.Snapshot is not null?_playback.Sample:null;_overlay.Present(_playback.Sample.Snapshot);}
    public override async void _PhysicsProcess(double delta)
    {
        if(_finishing||_overlay is null)return;
        try
        {
            _tick++;if(_rng.Capture()!=_confirmed)throw new InvalidOperationException("Visual gallery changed battle RNG.");
            if (_overlay.GetChildCount() != 0)
                throw new InvalidOperationException("Transient visual nodes accumulated in the overlay.");
            _playback.AdvanceSceneClock();
            var sample=_playback.Sample;
            if (_surfProbe && sample.Event is { Kind: BattleVisualKind.Move, Move: MoveId.Surf } &&
                sample.Tick is 0 or 1 or 4 or 12 or 25 or 48 or 108 or 109 or 132 or 133 or 134 or 135 &&
                _surfCaptures.Add(CaseName + ":" + sample.Tick))
            {
                _finishing = true;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                frame.SavePng(Path.Combine(Output, $"{CaseName}-native-{sample.Tick:D3}.png"));
                _finishing = false;
            }
            if (_waveProbe && sample is { Transition: BattleTransition.Wave, Event.Kind: BattleVisualKind.Transition }
                && sample.Tick is 0 or 7 or 47 or 48 or 64 or 81 or 82 or 83)
            {
                _finishing = true;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var frame = GetViewport().GetTexture().GetImage();
                frame.SavePng(Path.Combine(Output, $"{CaseName}-wave-{sample.Tick:D3}.png"));
                _finishing = false;
            }
            if(WaterMechanics&&sample.WaterIntroTick is {} intro
                &&new[]{0,16,32,33,65,66,90,125,126,153,154}.Contains(intro)
                &&_introCaptures.Add(_case+":"+intro))
            {
                _finishing=true;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var opening=GetViewport().GetTexture().GetImage();
                opening.SavePng(Path.Combine(Output,$"{CaseName}-intro-{intro:D3}.png"));_finishing=false;
            }
            if(sample.Event is{} clip&&(sample.Tick>=clip.Duration/2||clip.RequiresConfirmation)&&_captured.Add(clip.Id))
            {
                _finishing=true;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();image.SavePng(Path.Combine(Output,$"{CaseName}-{clip.Kind}-{clip.Id}.png"));_finishing=false;
                if(clip.RequiresConfirmation)_playback.ConfirmMessage();
            }
            _waterCry?.ObserveSendOut(sample);
            if (_surfProbe && sample.Event is { Kind: BattleVisualKind.Move, Move: MoveId.Surf } surf &&
                sample.Tick == SourceSurfAttack.SoundTick)
                _results.Add(new { Kind = "SOURCE_SURF_SOUND_BOUNDARY", surf.Actor, sample.Tick, Sound = SourceSurfAttack.Sound });
            _waterSound?.ObserveBattleMove(sample,1);
            _playback.Advance();Render();
            if(_playback.Busy)return;
            if(_playback.Sample.Snapshot!=_after)throw new InvalidOperationException("Final visual snapshot differs from confirmed result.");
            if(_openingBattle is {} openingBattle)
            {
                var snapshot=_openingSnapshot!;_openingBattle=null;_openingSnapshot=null;
                ResolveCase(openingBattle,_openingMove,snapshot);return;
            }
            if(_twoTurnBattle is not null&&!_bounceStrike)
            {
                _finishing=true;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var settled=GetViewport().GetTexture().GetImage();
                settled.SavePng(Path.Combine(Output,"BounceCharge-settled.png"));_finishing=false;
                BeginBounceStrike();return;
            }
            _case++;
            if(WaterMechanics&&_case==Cases.Length)_case++;
            if(_case<=Cases.Length){NextCase();return;}
            _finishing=true;
            using var surface = GetViewport().GetTexture().GetImage();
            System.IO.File.WriteAllText(Path.Combine(Output,"animation-gallery.json"),JsonSerializer.Serialize(new
            {
                Status="PASS",Kind="REAL_BATTLE_RESULTS_VISUAL_GALLERY_NOT_CAMPAIGN",Moves=Cases.Length,
                SourceTrainerCases=WaterMechanics?0:1,CombatRngUnchangedDuringVisualTime=true,
                TemporarySceneNodesCreated=0,OverlayChildNodesCheckedEveryTick=true,Results=_results,Cries002=_waterCry?.Receipts,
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
