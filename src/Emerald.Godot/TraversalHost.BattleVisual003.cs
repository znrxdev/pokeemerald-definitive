using Godot;
using Emerald.Application;
using Emerald.Battle;
using System.Text.Json;

public partial class TraversalHost
{
    private readonly BattleVisualPlayback003 _battleVisual003=new();
    private int _visualAdvance003=1;
    private long _visualObservedId003;
    private readonly HashSet<long> _visualCapture003=[];
    private readonly List<object> _visualReceipts003=[];
    private Emerald.Core.Sfc32State? _visualLockedRandom003;
    private long _visualTicks003;
    private CampaignBattleSnapshot? RawBattle003()=>_session.WildMenu?.Snapshot??_session.Events?.StarterBattle?.Snapshot??_trainerMenu?.Snapshot;
    private TurnResult? LastTurn003()
    {
        if(_session.WildMenu is{} wild)return wild.Results.LastOrDefault()?.Turn;
        if(_session.Events?.StarterBattle is{Snapshot:{Player:not null,Opponent:not null}} starter)return starter.Turns.LastOrDefault()?.Result;
        return _session.Events?.TrainerBattles?.ActiveSession?.LastResolvedTurn;
    }
    private void InitializeBattleVisual003()
    {
        var args=OS.GetCmdlineUserArgs();string? speed=args.FirstOrDefault(a=>a.StartsWith("--visual-speed003="))?.Split('=',2)[1];
        if(speed is not null)
        {
            if(_evidence is null||!args.Any(a=>a.StartsWith("--save-dir="))||!int.TryParse(speed,out _visualAdvance003)||_visualAdvance003 is <1 or >600)
                throw new InvalidOperationException("Accelerated presentation is a private test tool, not a public option.");
        }
    }
    private void PresentBattle003()
    {
        if(_trainerOverlay is null)return;
        var raw=RawBattle003();
        bool wasBusy=_battleVisual003.Busy;
        string? trainer=_session.Events?.TrainerBattles?.Request?.TrainerSymbol;
        _battleVisual003.Observe(raw,trainer is not null,trainer,_session.PlayerGender);
        var sample=_battleVisual003.Sample;
        if(!wasBusy&&sample.Event?.Kind==BattleVisualKind003.Transition)
        {
            // Previous rendered viewport still contains the world at this
            // boundary; hold its pixels instead of a synthetic world redraw.
            using var previous=_viewport.GetTexture().GetImage();
            _trainerOverlay.WorldBefore003?.Dispose();
            _trainerOverlay.WorldBefore003=ImageTexture.CreateFromImage(previous);
        }
        if(_battleVisual003.Busy)_held.Clear();
        _trainerOverlay.Visual003=_battleVisual003.Busy?sample:null;
        _trainerOverlay.Present(sample.Snapshot??raw);
        if(raw is{Player:null}or{Opponent:null})_trainerOverlay.Present(raw);
        if (raw is null && sample.Snapshot is null && !sample.Busy)
        {
            _trainerOverlay.WorldBefore003?.Dispose();
            _trainerOverlay.WorldBefore003 = null;
        }
    }
    private bool AdvanceBattleVisual003()
    {
        if(!_battleVisual003.Busy){_visualLockedRandom003=null;return false;}
        var random=_session.GameState.RandomState;
        if(_visualLockedRandom003 is{} locked&&locked!=random)throw new InvalidOperationException("Battle RNG changed during presentation-only time.");
        _visualLockedRandom003=random;
        var sample=_battleVisual003.Sample;
        if(_evidence is not null&&sample.Event is{} clip&&_visualObservedId003!=clip.Id)
        {
            _visualObservedId003=clip.Id;
            _visualReceipts003.Add(new{clip.Id,clip.Kind,clip.Actor,clip.Move,clip.Duration,random,clip.Before.PlayerHp,clip.Before.OpponentHp,PlayerAfter=clip.After.PlayerHp,OpponentAfter=clip.After.OpponentHp});
        }
        // A sparse set of actual intermediate captures, not a frame dump.
        if(_evidence is not null&&sample.Event is{} current&&sample.Tick>=current.Duration/2&&_visualCapture003.Add(current.Id)
            &&_visualCapture003.Count<=48)
            Capture("visual003-"+current.Id+"-"+current.Kind+"-"+current.Move);
        _battleVisual003.Advance(_visualAdvance003);_visualTicks003+=_visualAdvance003;
        if(_session.GameState.RandomState!=random)throw new InvalidOperationException("Visual playback mutated the domain RNG.");
        PresentBattle003();
        if(!_battleVisual003.Busy)
        {
            _visualLockedRandom003=null;
            if(_evidence is not null)
            {
                Directory.CreateDirectory(_evidence);
                System.IO.File.WriteAllText(System.IO.Path.Combine(_evidence,"visual003-runtime.json"),JsonSerializer.Serialize(new{Status="PASS_PLAYBACK_BOUNDARIES",VisualTicks=_visualTicks003,Completed=_battleVisual003.CompletedEvents,Pending=_battleVisual003.PendingCount,PlaybackSpeed=_visualAdvance003,CombatRngUnchangedDuringVisualTime=true,OverlayChildNodes=_trainerOverlay?.GetChildCount(),Events=_visualReceipts003,Kind="DIRECTED_RUNTIME_NOT_AUTONOMOUS"},new JsonSerializerOptions{WriteIndented=true}));
            }
        }
        return true;
    }
    private bool HandleTrainerKey(Key code)
    {
        if(_battleVisual003.Busy)return true;
        var before=RawBattle003();var random=_session.GameState.RandomState;
        var partyBefore=_session.Party.Snapshot();var foeBefore=_session.Events?.TrainerBattles?.ActiveSession?.TrainerParty.Snapshot();
        bool handled=HandleTrainerKeyCore003(code);
        var after=RawBattle003();
        if(after is not null)after=after with{PlayerEntryHp003=partyBefore.Slots.FirstOrDefault(p=>p?.Personality==after.PlayerIdentity003)?.Hp,OpponentEntryHp003=foeBefore?.Slots.FirstOrDefault(p=>p?.Personality==after.OpponentIdentity003)?.Hp};
        if(before?.Player is not null&&before.Opponent is not null)
        {
            bool changed=after is null||before.PlayerIdentity003!=after.PlayerIdentity003||before.OpponentIdentity003!=after.OpponentIdentity003;
            bool resolved=random!=_session.GameState.RandomState;
            if(changed||resolved)
            {
                _battleVisual003.Commit(before,after,resolved?LastTurn003():null);
                _visualLockedRandom003=null;PresentBattle003();
            }
        }
        return handled;
    }
}
