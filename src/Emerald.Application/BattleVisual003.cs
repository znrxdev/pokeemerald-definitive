using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Application;

public enum BattleTransition003 { Slice,WhiteBars,PokeballsTrail,AngledWipes,Wave,Ripple }
public static class BattleTransitionRules003
{
    // Source battle_setup.c outdoor single comparison: strict lower, not <=.
    public static BattleTransition003 Select(bool trainer,byte playerLevel,byte enemyLevel)
        =>trainer?enemyLevel<playerLevel?BattleTransition003.PokeballsTrail:BattleTransition003.AngledWipes
            :enemyLevel<playerLevel?BattleTransition003.Slice:BattleTransition003.WhiteBars;
}
public enum BattleVisualKind003 { Transition,TrainerEntrance,SendOut,Recall,Move,Impact,Hp,Status,Recovery,Faint,Outcome,Return,Capture,CaptureDexFade,SceneReveal,TrainerExit,WildEntrance,AppearanceMessage,Message,Experience,Settle,LevelFanfare,LevelStats,BounceCharge002,BounceStrike002,ItemUse002,StatChange002,TrainerPartySummary002,HitFeedback104,AbilityCure106,BideCharge,BideRelease,FormChange }
public sealed record BattleLevelView013(SpeciesId Species,string Name,byte Level,bool Active,DerivedStats Before,DerivedStats After);
public static class BattleEntranceTiming008
{
    public const int ThrowTicks = 34, OpenTicks = 14, SendOutTicks = 64, WildTicks = 36;
    public const int SendOutCryTick = ThrowTicks + OpenTicks, WildCryTick = 25;
    public static int WildTicksFor(CampaignBattleSnapshot view)
        =>SourceWaterIntro002.Applies(view)?SourceWaterIntro002.NativeWildSlideTicks:WildTicks;
    public static int WildCryTickFor(CampaignBattleSnapshot view)
        =>SourceWaterIntro002.Applies(view)?SourceWaterIntro002.NativeWildSlideTicks-1:WildCryTick;
}
public enum BattleSoundAvailability003 { NotAvailable, SourceMidiRendered }
public sealed record BattleSoundCue003(string Cue, BattleSoundAvailability003 Availability);
public sealed record BattleVisualEvent003(long Id,BattleVisualKind003 Kind,int Actor,int Duration,
    CampaignBattleSnapshot Before,CampaignBattleSnapshot After,MoveId? Move=null,bool Hit=true,int ImpactIndex=0)
{
    public CaptureVisualClip006? Capture006 { get; init; }
    public CaptureDexTransition008? Dex008 { get; init; }
    public string? MessageTag008 { get; init; }
    public BattleExperienceStage008? Experience008 { get; init; }
    public BattleLevelView013? Level013 { get; init; }
    public bool StatTotals013 { get; init; }
    public string? ReserveExperience013 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public SourceStatItemPresentation002? StatChange002 { get; init; }
    public bool Automatic002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public AbilityCurePresentation106? AbilityCure106 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? AbilityPopupName { get; init; }
    private bool ShowsAbilityPopup => AbilityCure106 is not null || AbilityPopupName is not null;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NativeTackle104=>Kind==BattleVisualKind003.Move&&Move==MoveId.Tackle&&Hit;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NativeGust110 => Kind == BattleVisualKind003.Move && Move == MoveId.Gust && Hit;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool AnimatesPursuit => Kind == BattleVisualKind003.Move && Move == MoveId.Pursuit && Hit;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PursuitOnSwitch { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? WaitForKnockout002 { get; init; }
    public bool RequiresConfirmation => !Automatic002 && Kind is (BattleVisualKind003.AppearanceMessage or BattleVisualKind003.Message or BattleVisualKind003.LevelStats);
    [System.Text.Json.Serialization.JsonIgnore]
    public bool WallyRecall002 => Kind == BattleVisualKind003.Recall && Actor == 0 && Before.CatchTutorial002;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool WallyFaint002 => Kind == BattleVisualKind003.Faint && Actor == 0 && Before.CatchTutorial002;
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceFaintPresentation002? Faint002 => Kind == BattleVisualKind003.Faint
        ? SourceFaintPresentation002.For(Before, Actor) : null;
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceWallyPresentation002.SendOut? WallySendOut002 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceSendOut002? NativeSendOut002 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceWildEntrance002? NativeWild002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int NativeSendOutOffset002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ShinyStartTick002 {get;init;}
    // Cue availability records source MIDI provenance separately from native
    // audiovisual equivalence and audible owner verification.
    public BattleSoundCue003 Sound => new(
        StatChange002?.Sound ?? (ShowsAbilityPopup?SourceAbilityPopup106.Sound:NativeTackle104?SourceTacklePresentation104.Sound:
            NativeGust110 ? SourceGustPresentation110.WindSound :
            AnimatesPursuit ? PursuitPresentation.ImpactSound :
            Kind==BattleVisualKind003.HitFeedback104?MessageTag008??"SE_EFFECTIVE":
            Kind is BattleVisualKind003.BideCharge or BattleVisualKind003.BideRelease ? BidePresentation.ChargeSound :
            WallyRecall002 ? SourceWallyPresentation002.RecallSound :
            Kind == BattleVisualKind003.Faint && !WallyFaint002 ? "SE_FAINT" :
            Kind == BattleVisualKind003.ItemUse002 ? "SE_USE_ITEM" :
            Move is { } move ? $"move:{move}:{Kind}" : $"battle:{Kind}"),
        ShowsAbilityPopup || NativeTackle104 || NativeGust110 || AnimatesPursuit || Kind==BattleVisualKind003.HitFeedback104 || WallyRecall002 || Kind == BattleVisualKind003.Faint && !WallyFaint002 ||
            Kind is BattleVisualKind003.BounceCharge002 or BattleVisualKind003.BounceStrike002
            or BattleVisualKind003.ItemUse002 or BattleVisualKind003.StatChange002
            or BattleVisualKind003.BideCharge or BattleVisualKind003.BideRelease
            ? BattleSoundAvailability003.SourceMidiRendered : BattleSoundAvailability003.NotAvailable);
}
public sealed record BattleVisualSample003(CampaignBattleSnapshot? Snapshot,BattleVisualEvent003? Event,int Tick,bool Busy,BattleTransition003 Transition,string? TrainerSymbol,int PlayerGender,bool PlayerVisible=true,bool OpponentVisible=true)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? WaterIntroTick002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AbilityPopupView106>? AbilityPopups106 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceShinyEffectView002>? Shiny002 {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SourceKnockoutReactionView002>? Knockout002 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PartySummaryView002>? PartySummary002 { get; init; }
}

/// <summary>Ephemeral Application presentation sequence. It consumes confirmed
/// results, never runs rules or owns party/RNG, and has no save-facing state.</summary>
public sealed partial class BattleVisualPlayback003
{
    private readonly Queue<BattleVisualEvent003> _pending=[];
    private string? _owner;private bool _returning;private long _nextId;
    private CampaignBattleSnapshot? _shown,_latest;private int _tick;
    private bool _playerVisible,_opponentVisible;
    private bool _battleScenes002=true;
    private bool _waterIntroEnabled002;
    private int? _waterIntroTick002;
    private long _sceneClock002;
    private bool _sceneAdvancedForPlayback002;
    private sealed record ShinyTail002(int Actor,long Epoch);
    private readonly List<ShinyTail002> _shinyTails002=[];
    private sealed record KnockoutTail002(SourceKnockoutReaction002 Reaction, long Epoch);
    private readonly List<KnockoutTail002> _knockoutTails002 = [];
    private TrainerPartySummary002? _trainerSummary002;
    private long? _summaryEpoch002, _summaryPlayerExit002, _summaryOpponentExit002;
    private void ObservePartySummaryPhase002()
    {
        if (_trainerSummary002 is null || !_pending.TryPeek(out var clip)) return;
        if (clip.Kind == BattleVisualKind003.TrainerPartySummary002) _summaryEpoch002 ??= _sceneClock002;
        if (_summaryEpoch002 is null) return;
        if (clip.Kind == BattleVisualKind003.TrainerExit) _summaryOpponentExit002 ??= _sceneClock002;
        if (clip.Kind == BattleVisualKind003.SendOut && clip.Actor == 0) _summaryPlayerExit002 ??= _sceneClock002;
    }
    public void AdvanceSceneClock002(int ticks=1)
    {
        if(ticks<0)throw new ArgumentOutOfRangeException(nameof(ticks));
        if(ticks==0)return;
        _sceneClock002=checked(_sceneClock002+ticks);
        _sceneAdvancedForPlayback002=true;
        _abilityTails106.RemoveAll(tail => _sceneClock002 - tail.Epoch >= SourceAbilityPopup106.DestroyTick);
        _shinyTails002.RemoveAll(tail=>_sceneClock002-tail.Epoch>=SourceShinyPresentation002.RenderEndFrame());
        if(!_waterIntroEnabled002)return;
        if(_waterIntroTick002 is {} current)
            _waterIntroTick002=Math.Min(SourceWaterIntro002.LastTick,checked(current+ticks));
        else if(_pending.TryPeek(out var clip)&&clip.Kind==BattleVisualKind003.SceneReveal)
            _waterIntroTick002=0;
    }
    public bool Busy=>_pending.Count>0;
    public bool WaitingForConfirmation => _pending.TryPeek(out var clip) && clip.RequiresConfirmation;
    public static int EntranceSlideEnd101(BattleVisualEvent003 clip) => clip.Kind switch
    {
        BattleVisualKind003.TrainerEntrance when clip.Actor == 1 => clip.Duration,
        BattleVisualKind003.WildEntrance when clip.Before.CatchTutorial002 => clip.Duration,
        BattleVisualKind003.WildEntrance when clip.NativeWild002 is not null => SourceWildEntrance002.SlideEnd,
        BattleVisualKind003.WildEntrance => Math.Min(clip.Duration - 1, BattleEntranceTiming008.WildCryTickFor(clip.After)),
        _ => -1
    };

    /// <summary>Owner-requested input shortcut. Only the initial slide is skipped;
    /// cries, entry motion, send-outs and confirmation messages keep their owners.</summary>
    public bool TrySkipEntrance101()
    {
        if (!_pending.TryPeek(out var clip)) return false;
        int end = EntranceSlideEnd101(clip);
        if (_tick >= end) return false;
        int skipped = end - _tick;
        AdvanceSceneClock002(skipped);
        Advance(skipped);
        return true;
    }
    public bool ConfirmMessage()
    {
        if (!WaitingForConfirmation) return false;
        var clip = _pending.Dequeue();
        _shown = clip.After; _tick = 0; CompletedEvents++;
        ObservePartySummaryPhase002();
        return true;
    }
    public long CompletedEvents {get;private set;}
    public int PendingCount=>_pending.Count;
    public BattleTransition003 Transition {get;private set;}
    public string? TrainerSymbol {get;private set;}
    public int PlayerGender {get;private set;}
    public IReadOnlyList<BattleVisualEvent003> Pending=>_pending.ToArray();
    public BattleVisualSample003 Sample
    {
        get
        {
            var clip=_pending.TryPeek(out var e)?e:null;
            var view=_shown;
            if(view is not null && clip is {Kind:BattleVisualKind003.SendOut})
                view=Participant(view,clip.After,clip.Actor);
            if (view is not null && clip is { Kind: BattleVisualKind003.FormChange } && _tick >= clip.Duration / 2)
                view = Participant(view, clip.After, clip.Actor);
            if(view is not null && clip?.MessageTag008=="LevelUp")
                view=view with{PlayerLevel=clip.After.PlayerLevel,PlayerExperience=clip.After.PlayerExperience,
                    PlayerHp=clip.After.PlayerHp,PlayerMaxHp=clip.After.PlayerMaxHp};
            if(clip?.Dex008 is {} dex) view=dex.Frames[_tick].Dex
                ? clip.Before.CaptureDex006 is not null?clip.Before:clip.After
                : clip.Before.CaptureDex006 is null?clip.Before:clip.After;
            else if(view is not null&&clip is not null)view=view with
            {
                Message=clip.Capture006 is {} capture && _tick<capture.ControllerTicks
                    ? clip.Before.Message : clip.After.Message,
                Phase="Message", Choices=null, CaptureYesNo006=false, CaptureDex006=null
            };
            if (view is not null && clip?.AbilityCure106 is { } abilityCure)
            {
                var status = _tick < abilityCure.IconTick ? abilityCure.Result.Check.Before.Condition
                    : abilityCure.Result.Check.After.Condition;
                view = abilityCure.Result.Actor == 0 ? view with { PlayerStatus = status }
                    : view with { OpponentStatus = status };
                view = view with { Message = abilityCure.TextAt(_tick, clip.Before.Message) };
            }
            IReadOnlyList<SourceShinyEffectView002>? shiny = null;
            if (_shinyTails002.Count > 0 || clip?.ShinyStartTick002 is not null)
            {
                var effects = new List<SourceShinyEffectView002>(_shinyTails002.Count + 1);
                foreach (var tail in _shinyTails002)
                    effects.Add(new(tail.Actor, checked((int)(_sceneClock002 - tail.Epoch))));
                if (clip?.ShinyStartTick002 is { } start) effects.Add(new(clip.Actor, _tick - start));
                shiny = effects.AsReadOnly();
            }
            var knockout = new List<SourceKnockoutReactionView002>();
            foreach (var tail in _knockoutTails002)
            {
                uint? personality = tail.Reaction.Actor == 0 ? view?.PlayerIdentity003 : view?.OpponentIdentity003;
                var species = tail.Reaction.Actor == 0 ? view?.Player : view?.Opponent;
                if (tail.Reaction.Personality == personality && tail.Reaction.Species == species)
                    knockout.Add(new(tail.Reaction, checked((int)(_sceneClock002 - tail.Epoch))));
            }
            if (clip is not null && SourceKnockoutReaction002.For(clip) is { } reaction)
                knockout.Add(new(reaction, _tick));
            IReadOnlyList<PartySummaryView002>? summary = null;
            if (_trainerSummary002 is { } teams && _summaryEpoch002 is { } epoch)
            {
                var rows = new List<PartySummaryView002>();
                foreach (bool player in new[] { true, false })
                {
                    long? exitEpoch = player ? _summaryPlayerExit002 : _summaryOpponentExit002;
                    int? exit = exitEpoch is { } start ? checked((int)(_sceneClock002 - start)) : null;
                    if (exit < SourcePartySummary002.ExitTicks || exit is null)
                        rows.Add(new(player, checked((int)(_sceneClock002 - epoch)), exit,
                            player ? teams.Player : teams.Opponent));
                }
                if (rows.Count > 0) summary = rows.AsReadOnly();
            }
            return new(view,clip,_tick,Busy,Transition,TrainerSymbol,PlayerGender,
                _playerVisible && view?.PlayerAirborne002 != true,
                _opponentVisible && view?.OpponentAirborne002 != true)
                { WaterIntroTick002=_waterIntroTick002,Shiny002=shiny,
                  PartySummary002=summary, AbilityPopups106=AbilityViews106(clip), Knockout002=knockout.Count == 0 ? null : knockout.AsReadOnly() };
        }
    }
    public void CommitCaptureDexFade006(CampaignBattleSnapshot before,CampaignBattleSnapshot after)
    {
        if (Busy || before.ExecutionId != after.ExecutionId ||
            before.CaptureDex006 == after.CaptureDex006)
            throw new InvalidOperationException("Invalid capture registration transition.");
        _shown=before; _latest=after;
        var transition=new CaptureDexTransition008(after.CaptureDex006 is not null);
        _pending.Enqueue(new(++_nextId,BattleVisualKind003.CaptureDexFade,-1,transition.Frames.Count,before,after)
            {Dex008=transition});
    }
    private static CampaignBattleSnapshot Visual(CampaignBattleSnapshot s,string? message=null)=>s with{Phase="Message",Choices=null,Message=message??s.Message};
    private static string Name(CampaignBattleSnapshot view,int actor)
    {
        string? name=actor==0?view.PlayerName:view.OpponentName;
        SpeciesId? species=actor==0?view.Player:view.Opponent;
        return !string.IsNullOrWhiteSpace(name)?name:species is {} id?SpeciesCatalog.Get(id).Name:"POKéMON";
    }
    private void Add(BattleVisualKind003 kind,int actor,int duration,CampaignBattleSnapshot after,MoveId? move=null,bool hit=true,int impact=0,int shinyIntroDelay002=0)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        var native=kind==BattleVisualKind003.SendOut&&!after.CatchTutorial002
            ?InitialSendOut002(after,actor,_battleScenes002,false):null;
        _pending.Enqueue(WithShinyEntry002(new(++_nextId,kind,actor,native?.Duration??duration,before,after,move,hit,impact)
            {NativeSendOut002=native},shinyIntroDelay002));
    }
    private static BattleVisualEvent003 WithShinyEntry002(BattleVisualEvent003 clip,int introDelay=0)
    {
        if (clip.Kind is not (BattleVisualKind003.SendOut or BattleVisualKind003.WildEntrance)) return clip;
        bool player = clip.Actor == 0;
        bool? shiny = player ? clip.After.PlayerShiny002 : clip.After.OpponentShiny002;
        ushort hp = player ? clip.After.PlayerHp : clip.After.OpponentHp;
        if (shiny != true || hp == 0) return clip;
        // Wally: first CB1 after the affine END clears ballAnimActive, Open+14.
        // Other entries compose at their existing presentation boundary; the
        // generic64/36-tick adapters are not new native absolute-frame claims.
        int start = clip.NativeWild002 is not null?SourceWildEntrance002.ShinyStart:
            clip.NativeSendOut002 is { } native ? native.CryTick-clip.NativeSendOutOffset002 :
            clip.WallySendOut002 is not null ? SourceWallyPresentation002.BallReleaseCompleteTick :
            clip.Kind == BattleVisualKind003.WildEntrance ? clip.Duration : BattleEntranceTiming008.SendOutCryTick;
        return clip with
        {
            ShinyStartTick002 = start,
            Duration = Math.Max(clip.Duration, start + SourceShinyPresentation002.ControllerReadyFrame() + introDelay)
        };
    }
    private void Message(string tag,int actor,CampaignBattleSnapshot view,string text,bool? automatic002=null)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        bool automatic=automatic002??view.CatchTutorial002;
        _pending.Enqueue(new(++_nextId,BattleVisualKind003.Message,actor,automatic?64:1,before,Visual(view,text))
            {MessageTag008=tag,Automatic002=automatic});
    }
    private static SourceSendOut002? InitialSendOut002(CampaignBattleSnapshot view,int actor,bool scenes,bool initialTrainer)
    {
        var species=actor==0?view.Player:view.Opponent;
        if(species is null||!SourceSendOut002.Supports(species.Value))return null;
        return new(species.Value,actor==0,actor==0?view.PlayerIdentity003:view.OpponentIdentity003,scenes,
            (actor==0?view.PlayerBall002:view.OpponentBall002)??ItemId.PokeBall,initialTrainer,
            (actor==0?view.PlayerShiny002:view.OpponentShiny002)==true);
    }
    private void AddInitialSendOut002(SourceSendOut002 source,int actor,CampaignBattleSnapshot after,int offset=0)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        _pending.Enqueue(WithShinyEntry002(new(++_nextId,BattleVisualKind003.SendOut,actor,source.Duration-offset,before,after)
            {NativeSendOut002=source,NativeSendOutOffset002=offset},4));
    }
    private void TutorialMessage002(string tag,CampaignBattleSnapshot view,string text,int ticks)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        _pending.Enqueue(new(++_nextId,BattleVisualKind003.Message,0,ticks,before,Visual(view,text))
            {MessageTag008=tag,Automatic002=true});
    }
    public void CommitTutorialRecall002(CampaignBattleSnapshot before,CampaignBattleSnapshot after)
    {
        if(Busy || !before.CatchTutorial002 || !after.CatchTutorial002 || before.ExecutionId!=after.ExecutionId ||
            before.PlayerIdentity003!=after.PlayerIdentity003 || before.OpponentIdentity003!=after.OpponentIdentity003)
            throw new InvalidOperationException("Invalid source tutorial recall boundary.");
        _shown=before;_latest=after;
        TutorialMessage002("WallyRecall",before,SourceWallyPresentation002.Text("Recall"),64);
        Add(BattleVisualKind003.Recall,0,SourceWallyPresentation002.RecallTicks,
            Visual(before,SourceWallyPresentation002.Text("Recall")));
        Add(BattleVisualKind003.TrainerEntrance,0,SourceWallyPresentation002.ReturnSlideSteps,Visual(after,SourceWallyPresentation002.Text("Recall")));
        TutorialMessage002("WallyThrow",after,SourceWallyPresentation002.Text("Throw"),64);
    }
    public void CommitTutorialExperienceMessage002(CampaignBattleSnapshot before,CampaignBattleSnapshot after)
    {
        if(Busy || !before.CatchTutorial002 || !after.CatchTutorial002 || before.ExecutionId!=after.ExecutionId ||
            before.Outcome!="Won" || after.Outcome!="Won" || after.OpponentHp!=0)
            throw new InvalidOperationException("Invalid tutorial EXP controller boundary.");
        _shown=before;_latest=after;
        // Unlike the scripted tutorial PAUSE strings, the source faint/EXP
        // strings end in promptclear and wait for A/B (AUTO_SCROLL_TEXT=false).
        Message("ExperienceGain",0,after,after.Message,automatic002:false);
    }
    private static CampaignBattleSnapshot Participant(CampaignBattleSnapshot view,CampaignBattleSnapshot source,int actor)
        =>actor==0?view with{Player=source.Player,PlayerIdentity003=source.PlayerIdentity003,PlayerName=source.PlayerName,
            PlayerLevel=source.PlayerLevel,PlayerHp=source.PlayerHp,PlayerMaxHp=source.PlayerMaxHp,
            PlayerStatus=source.PlayerStatus,PlayerGender=source.PlayerGender,PlayerExperience=source.PlayerExperience,PlayerShiny002=source.PlayerShiny002,PlayerBall002=source.PlayerBall002}
        :view with{Opponent=source.Opponent,OpponentIdentity003=source.OpponentIdentity003,OpponentName=source.OpponentName,
            OpponentLevel=source.OpponentLevel,OpponentHp=source.OpponentHp,OpponentMaxHp=source.OpponentMaxHp,
            OpponentStatus=source.OpponentStatus,OpponentGender=source.OpponentGender,OpponentShiny002=source.OpponentShiny002,OpponentBall002=source.OpponentBall002};
    private void DamageMessages(ActionResult action,int actor,CampaignBattleSnapshot current)
    {
        if(action.Damage is not {} damage || !action.Hit)return;
        if(damage.IsCritical && damage.Damage>0)Message("Critical",actor,current,"A critical hit!");
        if(damage.TypeMultiplier==0)Message("Immunity",actor,current,"It doesn't affect "+Name(current,actor^1)+"…");
        else if(damage.TypeMultiplier<1)Message("Effectiveness",actor,current,"It's not very effective…");
        else if(damage.TypeMultiplier>1)Message("Effectiveness",actor,current,"It's super effective!");
    }
    private void Experience(CampaignBattleSnapshot before,CampaignBattleSnapshot final,
        IReadOnlyList<PartyPokemon?>? beforeParty,IReadOnlyList<PartyPokemon?>? afterParty)
    {
        if(beforeParty is null || afterParty is null)
        {
            if(before.PlayerIdentity003==final.PlayerIdentity003 && before.Player is {} species
                && before.PlayerExperience is {} from && final.PlayerExperience is {} to)
                ExperienceRecipient013(species,Name(before,0),true,before.PlayerLevel,from,to,final,null,null);
            return;
        }
        var recipients=Enumerable.Range(0,beforeParty.Count)
            .Where(i=>beforeParty[i] is {} old && afterParty[i] is {} next && old.Personality==next.Personality
                && old.Pokemon.Species==next.Pokemon.Species && next.Pokemon.Experience>old.Pokemon.Experience)
            .OrderBy(i=>beforeParty[i]!.Personality!=final.PlayerIdentity003);
        foreach(int slot in recipients)
        {
            var old=beforeParty[slot]!;
            var next=afterParty[slot]!;
            bool active=old.Personality==final.PlayerIdentity003 && old.Personality==before.PlayerIdentity003;
            ExperienceRecipient013(old.Pokemon.Species,next.Nickname??SpeciesCatalog.Get(old.Pokemon.Species).Name,
                active,old.Pokemon.Level,BattleExperienceView001.From(old.Pokemon),
                BattleExperienceView001.From(next.Pokemon),final,old.Pokemon,next.Pokemon);
        }
    }

    private void ExperienceRecipient013(SpeciesId species,string name,bool active,byte levelBefore,
        BattleExperienceView001 from,BattleExperienceView001 to,CampaignBattleSnapshot final,
        PersistentPokemon? oldPokemon,PersistentPokemon? newPokemon)
    {
        var stages=BattleExperiencePlayback008.Build(species,levelBefore,from,to);
        if(stages.Count==0)return;
        var current=_pending.Count==0?_shown!:_pending.Last().After;
        string? reserve=active?null:name;
        string experienceMessage=$"{name} gained {to.Total-from.Total} EXP. Points!";
        Message("ExperienceGain",0,current,experienceMessage);
        var levels=new List<(byte Level,BattleLevelView013? Stats)>();
        DerivedStats? beforeStats=oldPokemon?.CalculateStats();
        foreach(var stage in stages)
        {
            current=Visual(current,experienceMessage);
            if(active) current=current with{PlayerLevel=stage.Level,PlayerExperience=stage.Before};
            var next=active?current with{PlayerExperience=stage.After}:current;
            _pending.Enqueue(new(++_nextId,BattleVisualKind003.Experience,0,stage.Duration,current,next)
                {Experience008=stage,ReserveExperience013=reserve});
            current=next;
            if(!stage.ReachesNextLevel) continue;
            byte level=(byte)(stage.Level+1);
            BattleLevelView013? stats=null;
            if(beforeStats is {} previous && newPokemon is not null)
            {
                var computed=(newPokemon with{Level=level}).CalculateStats();
                stats=new(species,name,level,active,previous,computed);
                beforeStats=computed;
            }
            if(active)
            {
                var growth=SpeciesCatalog.Get(species).GrowthRate;
                uint start=ExperienceTables.For(growth,level),end=level==100?start:ExperienceTables.For(growth,(uint)level+1);
                ushort max=level==final.PlayerLevel?final.PlayerMaxHp:stats?.After.Hp??current.PlayerMaxHp;
                ushort hp=level==final.PlayerLevel?final.PlayerHp:current.PlayerHp==0?(ushort)0
                    :(ushort)Math.Clamp(current.PlayerHp+max-current.PlayerMaxHp,0,max);
                current=current with{PlayerLevel=level,PlayerExperience=new(stage.After.Total,start,end,level==100),
                    PlayerHp=hp,PlayerMaxHp=max};
            }
            // FANFARE_LEVEL_UP in sound.c.
            Add(BattleVisualKind003.LevelFanfare,0,80,current);
            levels.Add((level,stats));
        }
        foreach(var entry in levels)
        {
            Message("LevelUp",0,current,$"{name} grew to LV. {entry.Level}!");
            if(entry.Stats is not {} stats) continue;
            foreach(bool totals in new[]{false,true})
            {
                var page=Visual(current,$"{name} grew to LV. {entry.Level}!");
                _pending.Enqueue(new(++_nextId,BattleVisualKind003.LevelStats,0,1,page,page)
                    {MessageTag008=totals?"LevelStatsTotals":"LevelStatsGain",Level013=stats,StatTotals013=totals});
            }
        }
    }
    public void Observe(CampaignBattleSnapshot? raw,bool trainer,string? trainerSymbol=null,int playerGender=0,
        bool worldRipple002=false,bool battleScenes=true)
    {
        _latest=raw;
        _battleScenes002=battleScenes;
        if(raw?.Player is not null&&raw.Opponent is not null&&_owner is null)
        {
            _owner=raw.ExecutionId;_returning=false;TrainerSymbol=trainerSymbol;PlayerGender=playerGender;
            _knockoutTails002.Clear();
            _trainerSummary002 = trainer ? raw.TrainerSummary002 : null;
            _summaryEpoch002 = _summaryPlayerExit002 = _summaryOpponentExit002 = null;
            _playerVisible=_opponentVisible=false;
            _waterIntroEnabled002=!trainer&&SourceWaterIntro002.Applies(raw);
            _waterIntroTick002=null;
            Transition = raw.CatchTutorial002 ? BattleTransition003.Slice
                : SourceWaterWave002.Applies(raw, trainer) ? BattleTransition003.Wave
                : worldRipple002 && SourceWaterRipple002.Applies(raw, trainer) ? BattleTransition003.Ripple
                : BattleTransitionRules003.Select(trainer, raw.PlayerLevel, raw.OpponentLevel);
            _shown=Visual(raw);
            int transitionTicks = Transition switch
            {
                BattleTransition003.Slice => 85, BattleTransition003.PokeballsTrail => 146,
                BattleTransition003.WhiteBars => 105, BattleTransition003.Wave => SourceWaterWave002.Duration,
                BattleTransition003.Ripple => SourceWaterRipple002.Duration, _ => 100
            };
            Add(BattleVisualKind003.Transition,-1,transitionTicks,Visual(raw));
            if(raw.CatchTutorial002)
            {
                if(trainer || raw.PlayerTrainerSymbol002!="TRAINER_PIC_WALLY")
                    throw new InvalidOperationException("The source tutorial requires Wally and a wild opponent.");
                Add(BattleVisualKind003.SceneReveal,-1,17,Visual(raw,""));
                Add(BattleVisualKind003.WildEntrance,1,SourceWallyPresentation002.InitialSlideSteps,Visual(raw,""));
                TutorialMessage002("WallyWild",raw,SourceWallyPresentation002.Text("Wild"),SourceWallyPresentation002.TextPause);
                var sendOut = new SourceWallyPresentation002.SendOut(raw.PlayerIdentity003,battleScenes);
                _pending.Enqueue(WithShinyEntry002(new(++_nextId,BattleVisualKind003.SendOut,0,sendOut.Duration,
                    _pending.Last().After,Visual(raw,SourceWallyPresentation002.Text("Go"))) { WallySendOut002 = sendOut }));
                return;
            }
            var trainerIntro = SourceTrainerIntroduction002.For(trainerSymbol);
            string trainerMessage = trainerIntro?.Challenge ?? "A TRAINER challenges you!";
            string wildMessage = $"Wild {raw.OpponentName ?? SpeciesCatalog.Get(raw.Opponent.Value).Name} appeared!";
            // The field wipe ends at black. Load the actual battle layers under
            // the black cover, then reveal before either send-out can advance.
            Add(BattleVisualKind003.SceneReveal,-1,_waterIntroEnabled002?SourceWaterIntro002.SpriteReleaseTick:17,
                Visual(raw,_waterIntroEnabled002||trainer?"":wildMessage));
            string foeSendOut = trainerIntro?.SendOut(Name(raw,1)) ?? "The foe sent out "+Name(raw,1)+"!";
            var opponentRelease=trainer?InitialSendOut002(raw,1,battleScenes,true):null;
            if(trainer)
            {
                Add(BattleVisualKind003.TrainerEntrance,1,SourcePartySummary002.EntranceTicks,Visual(raw,""));
                if (_trainerSummary002 is not null)
                    Add(BattleVisualKind003.TrainerPartySummary002,-1,SourcePartySummary002.SetupTicks,Visual(raw,""));
                Message("TrainerChallenge",1,raw,trainerMessage);
                if(opponentRelease is null)Add(BattleVisualKind003.TrainerExit,1,35,Visual(raw,foeSendOut));
                else _pending.Enqueue(new(++_nextId,BattleVisualKind003.TrainerExit,1,35,_pending.Last().After,
                    Visual(raw,foeSendOut)){NativeSendOut002=opponentRelease});
            }
            if(!trainer&&SourceSendOut002.Supports(raw.Opponent.Value))
            {
                var wild=new SourceWildEntrance002(raw.Opponent.Value,raw.OpponentIdentity003,battleScenes);
                _pending.Enqueue(WithShinyEntry002(new(++_nextId,BattleVisualKind003.WildEntrance,1,wild.Duration,
                    _pending.Last().After,Visual(raw,_waterIntroEnabled002?"":wildMessage)){NativeWild002=wild}));
            }
            else if(opponentRelease is not null)AddInitialSendOut002(opponentRelease,1,Visual(raw,foeSendOut),35);
            else Add(trainer?BattleVisualKind003.SendOut:BattleVisualKind003.WildEntrance,1,
                trainer?BattleEntranceTiming008.SendOutTicks:BattleEntranceTiming008.WildTicksFor(raw),Visual(raw,trainer?foeSendOut:_waterIntroEnabled002?"":wildMessage),shinyIntroDelay002:trainer?4:0);
            if (!trainer) Add(BattleVisualKind003.AppearanceMessage,1,1,Visual(raw,wildMessage));
            else Message("TrainerSendOut",1,raw,foeSendOut);
            var playerRelease=InitialSendOut002(raw,0,battleScenes,true);
            if(playerRelease is not null)AddInitialSendOut002(playerRelease,0,Visual(raw,"Go! "+Name(raw,0)+"!"));
            else Add(BattleVisualKind003.SendOut,0,BattleEntranceTiming008.SendOutTicks,Visual(raw,"Go! "+Name(raw,0)+"!"),shinyIntroDelay002:4);
            return;
        }
        if(raw is null&&_owner is not null&&!_returning)
        {
            _returning=true;
            var last=_pending.Count>0?_pending.Last().After:_shown;
            if(last is not null)
            {
                string message = last.Outcome == "Lost" ? "You are out of usable POKéMON!" : "The battle has ended.";
                if(!last.CatchTutorial002)Add(BattleVisualKind003.Outcome,-1,25,Visual(last,message));
                Add(BattleVisualKind003.Return,-1,24,last);
            }
        }
        if(!Busy&&!_returning)_shown=raw;
    }
    /// <summary>Called once by the command boundary after acceptance. Rejected
    /// commands and snapshot refreshes do not enqueue a move or a withdrawal.</summary>
    public void Commit(CampaignBattleSnapshot before,CampaignBattleSnapshot? after,TurnResult? turn,
        CapturePresentation006? capture006 = null,CampaignBattleSnapshot? settlement008 = null,
        IReadOnlyList<PartyPokemon?>? beforeParty = null,IReadOnlyList<PartyPokemon?>? afterParty = null)
    {
        if(Busy)throw new InvalidOperationException("The presentation still owns the command boundary.");
        _shown=Visual(before);_latest=after;
        var final=after??settlement008??before with{PlayerHp=turn?.PlayerHp??before.PlayerHp,OpponentHp=turn?.OpponentHp??before.OpponentHp};
        if (capture006 is {} capture)
        {
            var clip = CaptureVisual006.Build(capture);
            var start = Visual(before, before.CatchTutorial002?SourceWallyPresentation002.Text("UseItem"):$"You used {CampaignItemServices001.Describe(capture.Ball).Name}!");
            var end = capture.Result.Success ? Visual(final) : Visual(before, final.Message);
            _pending.Enqueue(new(++_nextId, BattleVisualKind003.Capture, 1, clip.Frames.Count, start, end)
            { Capture006 = clip });
            _shown = start;
            if (capture.Result.Success){Experience(before,final,beforeParty,afterParty);return;}
            Add(BattleVisualKind003.Outcome,-1,30,end);
        }
        bool playerChanged=after is not null&&before.PlayerIdentity003!=after.PlayerIdentity003;
        bool opponentChanged=after is not null&&before.OpponentIdentity003!=after.OpponentIdentity003;
        bool deferredOpponent=opponentChanged&&turn?.Status is BattleStatus.Won or BattleStatus.Draw;
        var pursuit = turn?.Player.SwitchInterception ?? turn?.Opponent.SwitchInterception;
        if (playerChanged && pursuit?.Target != 0)
            SwitchParticipant(before, 0);
        if (opponentChanged && !deferredOpponent && pursuit?.Target != 1)
            SwitchParticipant(before, 1);

        CampaignBattleSnapshot SwitchParticipant(CampaignBattleSnapshot outgoing, int actor)
        {
            if ((actor == 0 ? outgoing.PlayerHp : outgoing.OpponentHp) > 0)
                Add(BattleVisualKind003.Recall, actor, 24, Visual(outgoing));
            var incoming = Participant(actor == 1 && pursuit is null ? final : outgoing, final, actor);
            var entered = Visual(actor == 0
                ? incoming with { PlayerHp = final.PlayerEntryHp003 ?? final.PlayerHp,
                    PlayerStatus = final.PlayerEntryStatus002 ?? final.PlayerStatus }
                : incoming with { OpponentHp = final.OpponentEntryHp003 ?? final.OpponentHp,
                    OpponentStatus = final.OpponentEntryStatus002 ?? final.OpponentStatus });
            Add(BattleVisualKind003.SendOut, actor, BattleEntranceTiming008.SendOutTicks, entered);
            return entered;
        }
        var current=_pending.Count>0?_pending.Last().After:_shown!;
        bool[] fainted=[false,false];
        void Faint(int actor)
        {
            if(fainted[actor])return;fainted[actor]=true;
            string name=Name(current,actor);
            // Keep the preceding text on screen during the cry, script pause
            // and fall. The native printstring follows the faint controller.
            int duration = SourceFaintPresentation002.For(current, actor).Duration;
            Add(BattleVisualKind003.Faint,actor,duration,current);
            var reaction = SourceKnockoutReaction002.For(_pending.Last());
            current=Visual(current,(actor==1?"Foe ":"")+name+" fainted!");
            if(actor==1 && final.Outcome=="Won")current=current with{Outcome="Won"};
            if(actor==0 && final.Outcome=="Lost")current=current with{Outcome="Lost"};
            Message("Faint",actor,current,current.Message,automatic002:false);
            if (reaction?.WaitCompleteTick is not null)
                _pending.Enqueue(new(++_nextId, BattleVisualKind003.Settle, -1, 1, current, current)
                    { WaitForKnockout002 = reaction.Sequence });
        }
        if(turn is{} resolved)
        {
            if (resolved.PlayerFormChange is { } form)
                current = AddBattleFormChange(form, current, final);
            if (pursuit is { } attempted)
            {
                string departing = Name(current, attempted.Target);
                string text = attempted.Target == 0 ? departing + ", come back!" : "The foe withdrew " + departing + "!";
                Message("PursuitWithdrawal", attempted.Target, current, text, automatic002: true);
            }
            if(resolved.PlayerItem002 is {} item)
            {
                string used="You used "+CampaignItemServices001.Describe(item.Item).Name+"!";
                if(item.StatChange is {Stat:{} stat} change && change.After!=change.Before)
                {
                    var animation=new SourceStatItemPresentation002(stat,change.After-change.Before);
                    Add(BattleVisualKind003.Outcome,0,SourceStatItemPresentation002.UsePauseTicks,Visual(current,""));
                    current=Visual(current,used);
                    Add(BattleVisualKind003.ItemUse002,0,SourceStatItemPresentation002.MessageWaitTicks,current);
                    _pending.Enqueue(new(++_nextId,BattleVisualKind003.StatChange002,0,animation.Duration,current,current)
                        {StatChange002=animation});
                    current=Visual(current,animation.Message(Name(current,0)));
                    Message("PlayerStatItem",0,current,current.Message,automatic002:true);
                }
                else
                {
                    current=Visual(current,used);
                    Add(BattleVisualKind003.Outcome,0,30,current);
                    if(item.Active && item.HpBefore!=item.HpAfter)
                    {
                        current=current with{PlayerHp=item.HpAfter};
                        Add(BattleVisualKind003.Hp,0,20,current);
                    }
                    if(item.Active && item.StatusBefore!=item.StatusAfter)
                        current=current with{PlayerStatus=item.StatusAfter};
                }
            }
            foreach(bool player in resolved.PlayerActionOrder003??new[]{true,false})
            {
                var action=player?resolved.Player:resolved.Opponent;int actor=player?0:1;
                if (action.TwoTurn002 is { Charging:false })
                    current=player?current with{PlayerAirborne002=false}:current with{OpponentAirborne002=false};
                if(action.Executed&&action.Move is{} move)
                {
                    string name=Name(current,actor);
                    current=Visual(current,name+" used "+MoveCatalog.Get(move).Name+"!");
                    if (action.FailedHpRequirement)
                    {
                        Add(BattleVisualKind003.Outcome, actor, 30, current);
                        Message("MoveHpRequirementFailed", actor, current, "But it failed!");
                        continue;
                    }
                    if (action.RainStarted is { } rainStarted)
                    {
                        Add(BattleVisualKind003.Outcome,actor,30,current);
                        Message(rainStarted ? "RainStarted" : "RainFailed",actor,current,
                            rainStarted ? "It started to rain!" : "But it failed!");
                        continue;
                    }
                    if (action.AquaRingStarted is { } started)
                    {
                        Add(BattleVisualKind003.Outcome,actor,30,current);
                        if (started)
                            Message("AquaRingStarted",actor,current,name+" surrounded itself with a veil of water!");
                        else
                            Message("AquaRingFailed",actor,current,"But it failed!");
                        continue;
                    }
                    if (action.TwoTurn002 is { } twoTurn)
                    {
                        if (twoTurn.Charging || twoTurn.UsedPowerHerb)
                        {
                            current=player?current with{PlayerAirborne002=true}:current with{OpponentAirborne002=true};
                            Add(BattleVisualKind003.BounceCharge002,actor,SourceBouncePresentation002.ChargeTicks,current,move);
                        }
                        if (twoTurn.UsedPowerHerb)
                            Message("PowerHerb",actor,current,name+" became fully charged due to its Power Herb!");
                        if (twoTurn.Charging) continue;
                        current=player?current with{PlayerAirborne002=false}:current with{OpponentAirborne002=false};
                    }
                    if (action.Bide is { } bide)
                    {
                        switch (bide.Phase)
                        {
                            case BidePhase.Setup:
                                if (_battleScenes002)
                                    Add(BattleVisualKind003.BideCharge, actor, BidePresentation.ChargeTicks, current, move);
                                else
                                    Add(BattleVisualKind003.Outcome, actor, 30, current);
                                continue;
                            case BidePhase.Storing:
                                Message("BideStoring", actor, current, name+" is storing up energy!", automatic002: true);
                                continue;
                            default:
                                string text = name+" released its stored energy!";
                                Message("BideRelease", actor, current, text, automatic002: true);
                                current = Visual(current, text);
                                break;
                        }
                        if (bide.Phase == BidePhase.NoEnergy)
                        {
                            Message("BideNoEnergy", actor, current, "But it failed!", automatic002: true);
                            continue;
                        }
                        if (bide.Blocker is { } blocker && bide.BlockingAbility is { } ability)
                        {
                            string abilityName = CampaignSummaryMetadata005.Instance.Ability(ability).Name;
                            _pending.Enqueue(new(++_nextId, BattleVisualKind003.Outcome, blocker,
                                SourceAbilityPopup106.IntroPause, current, current) { AbilityPopupName = abilityName });
                            Message("BidePriorityBlock", blocker, current, Name(current, blocker)+" prevented the attack!", automatic002: true);
                            continue;
                        }
                        if (_battleScenes002 && action.Damage is { TypeMultiplier: > 0 })
                            Add(BattleVisualKind003.BideRelease, actor, BidePresentation.ReleaseTicks, current, move);
                    }
                    else if (move == MoveId.HelpingHand && !action.Hit)
                    {
                        // The failure takes the short wait before resultmessage
                        // and the long wait before shared move-end effects.
                        Add(BattleVisualKind003.Outcome,actor,32,current);
                        Message("HelpingHandFailed",actor,current,"But it failed!",automatic002:true);
                    }
                    else if (move == MoveId.Bounce && action.Hit && action.Damage is {TypeMultiplier:>0})
                        Add(BattleVisualKind003.BounceStrike002,actor,SourceBouncePresentation002.StrikeTicks,current,move);
                    else if (move is (MoveId.Gust or MoveId.Pursuit)
                        && (!_battleScenes002 || !action.Hit || action.Damage is not { TypeMultiplier: > 0 }))
                        Add(BattleVisualKind003.Outcome, actor, 32, current);
                    else if (move == MoveId.Pursuit)
                        _pending.Enqueue(new(++_nextId, BattleVisualKind003.Move, actor,
                            PursuitPresentation.Duration, current, current, move)
                        { PursuitOnSwitch = action.SwitchInterception is not null });
                    else if (action.AvoidedAirborne002 || move == MoveId.Bounce ||
                        move==MoveId.Tackle&&(!action.Hit||action.Damage is not {TypeMultiplier:>0}))
                        Add(BattleVisualKind003.Outcome,actor,move==MoveId.Tackle?32:30,current);
                    else if(move==MoveId.Tackle&&!_battleScenes002)
                        Add(BattleVisualKind003.Outcome,actor,32,current);
                    else if (move is MoveId.Bind or MoveId.Wrap or MoveId.Rollout or MoveId.Stockpile or MoveId.SpitUp or MoveId.Swallow or MoveId.Soak)
                        Add(BattleVisualKind003.Outcome,actor,30,current);
                    else
                        Add(BattleVisualKind003.Move,actor,MoveVisualRules003.Duration(move),current,move,action.Hit);
                    if(action.FixedStrikes is {} strikes)
                    {
                        foreach(var strike in strikes.Strikes)
                        {
                            if(strike.Result.Hit && strike.Result.Damage is {TypeMultiplier:>0})
                                Add(BattleVisualKind003.Impact,actor^1,8,current,move,true,strike.Number-1);
                            if(strike.TargetHpAfter!=strike.TargetHpBefore)
                            {
                                current=player?current with{OpponentHp=strike.TargetHpAfter}:current with{PlayerHp=strike.TargetHpAfter};
                                Add(BattleVisualKind003.Hp,actor^1,20,current);
                            }
                            if(strike.ActorHpAfter!=strike.ActorHpBefore)
                            {
                                current=player?current with{PlayerHp=strike.ActorHpAfter}:current with{OpponentHp=strike.ActorHpAfter};
                                Add(BattleVisualKind003.Hp,actor,20,current);
                            }
                            DamageMessages(strike.Result,actor,current);
                        }
                    }
                    else
                    {
                        if(move is (MoveId.Tackle or MoveId.Gust or MoveId.Bide or MoveId.Pursuit)&&action.Hit&&action.Damage is {TypeMultiplier:>0} tackled)
                            _pending.Enqueue(new(++_nextId,BattleVisualKind003.HitFeedback104,actor^1,SourceTacklePresentation104.HitFeedbackTicks,current,current,move)
                            {MessageTag008=tackled.TypeMultiplier>1?"SE_SUPER_EFFECTIVE":tackled.TypeMultiplier<1?"SE_NOT_EFFECTIVE":"SE_EFFECTIVE"});
                        else if(move != MoveId.Bounce && action.Hit && MoveCatalog.Get(move).Category!=MoveCategory.Status && action.Damage is {TypeMultiplier:>0})
                            Add(BattleVisualKind003.Impact,actor^1,8,current,move);
                        if(action.Damage is {Damage:>0} damage)
                        {
                            ushort hp=player?current.OpponentHp:current.PlayerHp;
                            current=player?current with{OpponentHp=(ushort)Math.Max(0,(long)hp-damage.Damage)}
                                :current with{PlayerHp=(ushort)Math.Max(0,(long)hp-damage.Damage)};
                            Add(BattleVisualKind003.Hp,actor^1,20,current);
                        }
                        DamageMessages(action,actor,current);
                    }
                    if (action.SoakApplied is { } soaked)
                        Message(soaked ? "Soaked" : "SoakFailed",actor^1,current,
                            soaked ? Name(current,actor^1)+" transformed into the Water type!" : "But it failed!");
                    if (action.Stockpile is { Succeeded:false } stockpileFailed
                        && (move != MoveId.SpitUp || stockpileFailed.Before == 0))
                        Message("StockpileFailed",actor,current,"But it failed!");
                    if (action.AvoidedAirborne002)
                        Message("AirborneAvoided",actor^1,current,Name(current,actor^1)+" avoided the attack!");
                    if(action.BlockedByProtection)Message("Protection",actor,current,Name(current,actor^1)+" protected itself!");
                    else if(action.Accuracy is {Hit:false})Message("Miss",actor,current,name+"'s attack missed!");
                    if(action.FixedStrikes is null && (action.DrainHealHp>0||action.Recovery is{Restored:>0}))
                    {
                        int recipient = action.Recovery?.Actor ?? actor;
                        ushort hp = recipient == 0 ? current.PlayerHp : current.OpponentHp;
                        ushort maximum = recipient == 0 ? current.PlayerMaxHp : current.OpponentMaxHp;
                        ushort restoredHp = action.Recovery?.HpAfter ?? (ushort)Math.Min(maximum, hp + action.DrainHealHp);
                        current = recipient == 0 ? current with { PlayerHp = restoredHp } : current with { OpponentHp = restoredHp };
                        Add(BattleVisualKind003.Recovery, recipient, 24, current, move);
                        if (move == MoveId.Swallow)
                            Message("SwallowRecovered",actor,current,name+"'s HP was restored.");
                        else if (SourceDirectMoveCatalog067.IsTargetedHpRecovery(move))
                            Message("TargetRecovered", recipient, current, Name(current, recipient)+"'s HP was restored.");
                    }
                    else if (action.Recovery is { Reason: "AlreadyAtFullHp" } recovery && SourceDirectMoveCatalog067.IsTargetedHpRecovery(move))
                        Message("TargetAtFullHp", recovery.Actor, current, Name(current, recovery.Actor)+"'s HP is full!");
                    if (action.Stockpile is { } stockpile)
                    {
                        if (move == MoveId.Stockpile && stockpile.Succeeded)
                            Message("Stockpiled",actor,current,name+" stockpiled "+stockpile.After+"!");
                        if (stockpile.Consumed)
                            Message("StockpileConsumed",actor,current,name+"'s stockpiled effect wore off!");
                    }
                    if (action.SecondaryEffects?.Any(effect => effect is { Applied:true, Kind:SecondaryEffectKind.Binding }) == true)
                    {
                        string verb = move == MoveId.Bind ? " was squeezed by " : " was wrapped by ";
                        Message("BindingStarted",actor^1,current,Name(current,actor^1)+verb+name+"!");
                    }
                    if (action.BindingRemoved is { } removed)
                        Message("BindingReleased",actor,current,name+" was freed from "+MoveCatalog.Get(removed).Name+"!");
                    if(action.StatusEffect is{Applied:true}||action.SecondaryEffects?.Any(s=>s.Applied&&s.Kind!=SecondaryEffectKind.Binding)==true)
                    {
                        bool self=BattleSourceRules.Target(move) is "TARGET_USER" or "TARGET_USER_AND_ALLY";
                        Add(BattleVisualKind003.Status,self?actor:actor^1,20,current,move);
                    }
                    if (action.ResetStageTargets is { Count: > 0 })
                        Message("StagesReset", actor, current, move == MoveId.Haze
                            ? "Stat changes were cleared across the field!"
                            : $"{Name(current, actor ^ 1)}'s stat changes were cleared!");
                    if (action.YawnStarted is { } drowsy)
                        Message(drowsy ? "YawnDrowsy" : "YawnFailed", actor ^ 1, current,
                            drowsy ? Name(current, actor ^ 1) + " grew drowsy!" : "But it failed!");
                    if (action.NoEffect)
                        Message("NoEffect", actor, current, "But nothing happened!");
                    if(current.PlayerHp==0)Faint(0);
                    if(current.OpponentHp==0)Faint(1);
                    if (action.KnockoutBoost is { } boost)
                        AddKnockoutBoost(boost, current);
                }
                else if (action.Recharged)
                    Message("Recharge", actor, current, Name(current, actor) + " must recharge!");
                else if (action.LoafedAround)
                    Message("TruantLoafing", actor, current, Name(current, actor) + " is loafing around!");
                else if(action.PreventedByConfusion)
                {
                    Add(BattleVisualKind003.Status,actor,28,current,MoveId.ConfuseRay);
                    current=player?current with{PlayerHp=(ushort)Math.Max(0,current.PlayerHp-action.ConfusionDamage)}:current with{OpponentHp=(ushort)Math.Max(0,current.OpponentHp-action.ConfusionDamage)};
                    Add(BattleVisualKind003.Hp,actor,20,current);
                }
            }
            if (pursuit is { } intercepted)
            {
                int target = intercepted.Target;
                SetInterceptionHp(target, intercepted.TargetHp);
                SetInterceptionHp(target ^ 1, intercepted.AttackerHp);
                if (intercepted.TargetHp > 0 && (target == 0 ? playerChanged : opponentChanged && !deferredOpponent))
                    current = SwitchParticipant(current, target);
            }

            void SetInterceptionHp(int actor, ushort hp)
            {
                if (hp != (actor == 0 ? current.PlayerHp : current.OpponentHp))
                {
                    current = actor == 0 ? current with { PlayerHp = hp } : current with { OpponentHp = hp };
                    Add(BattleVisualKind003.Hp, actor, 20, current);
                }
                if (hp == 0) Faint(actor);
            }

            if (resolved.RainEndTurn is { } rain)
            {
                bool ended = rain.TurnsAfter == 0;
                Message(ended ? "RainEnded" : "RainContinues",0,current,
                    ended ? "The rain stopped." : "Rain continues to fall.");
                if (rain.Recoveries is { } rainDish)
                {
                    foreach (var heal in rainDish)
                    {
                        current = heal.Actor == 0 ? current with { PlayerHp = heal.HpBefore }
                            : current with { OpponentHp = heal.HpBefore };
                        current = heal.Actor == 0 ? current with { PlayerHp = heal.HpAfter }
                            : current with { OpponentHp = heal.HpAfter };
                        Add(BattleVisualKind003.Hp,heal.Actor,20,current);
                    }
                }
            }
            AddEndTurnAbilities106(resolved.EndTurnAbilities106, ref current);
            if (resolved.AquaRingRecovery is { } recoveries)
            {
                foreach (var heal in recoveries)
                {
                    current = heal.Actor == 0 ? current with { PlayerHp = heal.HpBefore }
                        : current with { OpponentHp = heal.HpBefore };
                    Message("AquaRingRecovered",heal.Actor,current,"A veil of water restored "+Name(current,heal.Actor)+"'s HP!");
                    current = heal.Actor == 0 ? current with { PlayerHp = heal.HpAfter }
                        : current with { OpponentHp = heal.HpAfter };
                    Add(BattleVisualKind003.Hp,heal.Actor,20,current);
                }
            }
            if (resolved.BindingResiduals is { } binding)
            {
                foreach (var effect in binding)
                {
                    string name = Name(current,effect.Actor), moveName = MoveCatalog.Get(effect.Move).Name;
                    if (effect.Released)
                    {
                        Message("BindingReleased",effect.Actor,current,name+" was freed from "+moveName+"!");
                        continue;
                    }
                    ushort displayedHp = effect.Actor == 0 ? current.PlayerHp : current.OpponentHp;
                    if (displayedHp != effect.HpBefore)
                    {
                        current = effect.Actor == 0 ? current with { PlayerHp = effect.HpBefore }
                            : current with { OpponentHp = effect.HpBefore };
                        Add(BattleVisualKind003.Hp,effect.Actor,20,current);
                    }
                    Message("BindingDamage",effect.Actor,current,name+" is hurt by "+moveName+"!");
                    current = effect.Actor == 0 ? current with { PlayerHp = effect.HpAfter }
                        : current with { OpponentHp = effect.HpAfter };
                    Add(BattleVisualKind003.Hp,effect.Actor,20,current);
                    if (effect.Item is { } berry)
                    {
                        Message("BindingHpItem",effect.Actor,current,name+" restored HP using its "+CampaignItemServices001.Describe(berry.Item).Name+"!");
                        current = effect.Actor == 0 ? current with { PlayerHp = berry.HpAfter }
                            : current with { OpponentHp = berry.HpAfter };
                        Add(BattleVisualKind003.Hp,effect.Actor,20,current);
                    }
                }
            }
            if (resolved.YawnSleepTargets is { } sleepers)
            {
                foreach (int actor in sleepers)
                {
                    current = actor == 0 ? current with { PlayerStatus = PrimaryStatusCondition.Sleep }
                        : current with { OpponentStatus = PrimaryStatusCondition.Sleep };
                    Message("YawnSleep", actor, current, Name(current, actor) + " fell asleep!");
                }
            }
            // Residual/recoil and other confirmed phases settle to the actual
            // result. They are never recalculated by this presentation owner.
            if(resolved.PlayerHp!=current.PlayerHp){current=current with{PlayerHp=resolved.PlayerHp};Add(BattleVisualKind003.Hp,0,20,current);}
            if(resolved.OpponentHp!=current.OpponentHp){current=current with{OpponentHp=resolved.OpponentHp};Add(BattleVisualKind003.Hp,1,20,current);}
            if(after is null && resolved.Status is BattleStatus.Lost or BattleStatus.Draw)
                current = current with { Outcome = "Lost" };
            if(resolved.PlayerHp==0)Faint(0);
            if(resolved.OpponentHp==0)Faint(1);
        }
        Experience(before,final,beforeParty,afterParty);
        if(deferredOpponent)
        {
            var entered=Participant(_pending.Last().After,final,1);
            Add(BattleVisualKind003.SendOut,1,BattleEntranceTiming008.SendOutTicks,Visual(entered));
            Message("TrainerSendOut",1,entered,SourceTrainerIntroduction002.For(TrainerSymbol)?.SendOut(Name(entered,1))
                ?? "The foe sent out "+Name(entered,1)+"!");
        }
        if(_pending.Count==0&&after is not null)_shown=after;
        if(after is not null&&_pending.Count>0)
        {
            // Final authoritative snapshot restores status, HP/EXP, menu and
            // anchors after all intermediate presentation samples.
            var tail=_pending.Last();
            if(tail.RequiresConfirmation || tail.Kind is BattleVisualKind003.Message or BattleVisualKind003.Experience
                or BattleVisualKind003.BounceCharge002 or BattleVisualKind003.BounceStrike002 or BattleVisualKind003.BideCharge)
                Add(BattleVisualKind003.Settle,-1,1,after);
            else
            {
                var all=_pending.ToArray();_pending.Clear();
                foreach(var item in all)_pending.Enqueue(item.Id==tail.Id?item with{After=after}:item);
            }
        }
        if(after is null)Observe(null,TrainerSymbol is not null);
    }
    public void Advance(int ticks=1)
    {
        if(ticks<0)throw new ArgumentOutOfRangeException(nameof(ticks));
        if(ticks==0)return;
        // Render hosts advance this same clock even while text waits. A
        // headless caller can keep driving the public Advance entry point.
        if(!_sceneAdvancedForPlayback002)AdvanceSceneClock002(ticks);
        _sceneAdvancedForPlayback002=false;
        while(ticks>0&&_pending.TryPeek(out var current))
        {
            if (current.RequiresConfirmation) break;
            if (current.WaitForKnockout002 is { } wait && _knockoutTails002.FirstOrDefault(t => t.Reaction.Sequence == wait) is { } tail &&
                _sceneClock002 - tail.Epoch < tail.Reaction.WaitCompleteTick) break;
            if (current.Actor is 0 or 1 && current.Kind is BattleVisualKind003.Move or BattleVisualKind003.Recall
                or BattleVisualKind003.SendOut or BattleVisualKind003.Faint or BattleVisualKind003.BideCharge or BattleVisualKind003.BideRelease)
                _knockoutTails002.RemoveAll(t => t.Reaction.Actor == current.Actor);
            int advance=Math.Min(ticks,current.Duration-_tick);_tick+=advance;ticks-=advance;
            if(current.Kind==BattleVisualKind003.Hp)
            {
                int from=current.Actor==0?current.Before.PlayerHp:current.Before.OpponentHp,to=current.Actor==0?current.After.PlayerHp:current.After.OpponentHp;
                ushort hp=(ushort)(from+(to-from)*_tick/current.Duration);
                _shown=current.Actor==0?current.Before with{PlayerHp=hp}:current.Before with{OpponentHp=hp};
            }
            else if(current.Experience008 is {} experience && current.ReserveExperience013 is null)
                _shown=current.Before with{PlayerLevel=experience.Level,PlayerExperience=BattleExperiencePlayback008.Sample(experience,_tick)};
            else _shown=current.Before;
            if(_tick<current.Duration)break;
            if(current.ShinyStartTick002 is {} shinyStart && current.Duration-shinyStart<SourceShinyPresentation002.RenderEndFrame())
                _shinyTails002.Add(new(current.Actor,_sceneClock002-(current.Duration-shinyStart)));
            if (SourceKnockoutReaction002.For(current) is { } reaction)
            {
                _knockoutTails002.RemoveAll(t => t.Reaction.Actor == reaction.Actor);
                _knockoutTails002.Add(new(reaction, _sceneClock002 - current.Duration));
            }
            if (PopupDetails(current) is { } popup && current.Duration < SourceAbilityPopup106.DestroyTick)
                _abilityTails106.Add(new(current.Id, current.Actor, popup.Name, popup.Ability, _sceneClock002 - current.Duration));
            _shown=current.After;_pending.Dequeue();_tick=0;CompletedEvents++;
            ObservePartySummaryPhase002();
            if(current.Kind is BattleVisualKind003.SendOut or BattleVisualKind003.WildEntrance){if(current.Actor==0)_playerVisible=true;else _opponentVisible=true;}
            if(current.Kind is BattleVisualKind003.Recall or BattleVisualKind003.Faint){if(current.Actor==0)_playerVisible=false;else _opponentVisible=false;}
            if(current.Capture006 is {Capture.Result.Success:true}) _opponentVisible=false;
        }
        if(!Busy)
        {
            if(_returning){_owner=null;_returning=false;_shown=null;}
            else _shown=_latest??_shown;
        }
    }
    public void CompleteForTest(){while(Busy){if(!ConfirmMessage())Advance(4096);}}
    public void Cancel(){_pending.Clear();_owner=null;_shown=null;_latest=null;_tick=0;_returning=false;_waterIntroEnabled002=false;_waterIntroTick002=null;_abilityTails106.Clear();_shinyTails002.Clear();_knockoutTails002.Clear();_sceneAdvancedForPlayback002=false;
        _trainerSummary002=null;_summaryEpoch002=_summaryPlayerExit002=_summaryOpponentExit002=null;}
}

public static class MoveVisualRules003
{
    public static int Duration(MoveId move)=>move switch
    {
        MoveId.Surf => SourceSurfAttack002.Duration,
        MoveId.Gust => SourceGustPresentation110.Duration,
        MoveId.Pursuit => PursuitPresentation.Duration,
        MoveId.Absorb or MoveId.MegaDrain or MoveId.GigaDrain=>72,
        MoveId.ConfuseRay=>76,MoveId.Supersonic=>44,MoveId.FocusEnergy=>56,
        MoveId.WaterGun=>52,MoveId.Ember=>42,MoveId.Confusion=>44,MoveId.Recover=>42,
        MoveId.Growl or MoveId.StringShot or MoveId.SandAttack=>36,
        MoveId.QuickAttack=>22,MoveId.Scratch=>26,MoveId.Tackle=>SourceTacklePresentation104.Duration,MoveId.Pound=>16,
        _=>28
    };
    public static string Family(MoveId move)=>move switch
    {
        MoveId.Surf => "Surf",
        MoveId.Gust => "Gust",
        MoveId.Pursuit => "Pursuit",
        MoveId.Tackle or MoveId.Pound or MoveId.Scratch or MoveId.QuickAttack or MoveId.Peck or MoveId.Bite=>"Contact",
        MoveId.Absorb or MoveId.MegaDrain or MoveId.GigaDrain=>"Drain",
        MoveId.WaterGun=>"WaterProjectile",MoveId.Ember=>"FireProjectile",
        MoveId.ConfuseRay=>"ConfuseRay",MoveId.Supersonic=>"SoundRings",MoveId.Confusion=>"Psychic",
        MoveId.FocusEnergy=>"Focus",MoveId.Growl=>"Sound",
        MoveId.Recover or MoveId.HealPulse=>"Recovery",
        MoveId.SandAttack=>"Sand",MoveId.StringShot=>"String",
        MoveId.Howl or MoveId.Leer or MoveId.Withdraw or MoveId.Harden=>"Stat",
        _=>"VisibleFallback"
    };
}
