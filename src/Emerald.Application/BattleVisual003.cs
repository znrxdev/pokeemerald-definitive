using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Application;

public enum BattleTransition { Slice,WhiteBars,PokeballsTrail,AngledWipes,Wave,Ripple }
public static class BattleTransitionRules
{
    // Source battle_setup.c outdoor single comparison: strict lower, not <=.
    public static BattleTransition Select(bool trainer,byte playerLevel,byte enemyLevel)
        =>trainer?enemyLevel<playerLevel?BattleTransition.PokeballsTrail:BattleTransition.AngledWipes
            :enemyLevel<playerLevel?BattleTransition.Slice:BattleTransition.WhiteBars;
}
public enum BattleVisualKind { Transition,TrainerEntrance,SendOut,Recall,Move,Impact,Hp,Status,Recovery,Faint,Outcome,Return,Capture,CaptureDexFade,SceneReveal,TrainerExit,WildEntrance,AppearanceMessage,Message,Experience,Settle,LevelFanfare,LevelStats,BounceCharge,BounceStrike,ItemUse,StatChange,TrainerPartySummary,HitFeedback,AbilityCure,BideCharge,BideRelease,FormChange }
public sealed record BattleLevelView(SpeciesId Species,string Name,byte Level,bool Active,DerivedStats Before,DerivedStats After);
public static class BattleEntranceTiming
{
    public const int ThrowTicks = 34, OpenTicks = 14, SendOutTicks = 64, WildTicks = 36;
    public const int SendOutCryTick = ThrowTicks + OpenTicks, WildCryTick = 25;
    public static int WildTicksFor(CampaignBattleSnapshot view)
        =>SourceWaterIntro.Applies(view)?SourceWaterIntro.NativeWildSlideTicks:WildTicks;
    public static int WildCryTickFor(CampaignBattleSnapshot view)
        =>SourceWaterIntro.Applies(view)?SourceWaterIntro.NativeWildSlideTicks-1:WildCryTick;
}
public enum BattleSoundAvailability { NotAvailable, SourceMidiRendered }
public sealed record BattleSoundCue(string Cue, BattleSoundAvailability Availability);
public sealed record BattleVisualEvent(long Id,BattleVisualKind Kind,int Actor,int Duration,
    CampaignBattleSnapshot Before,CampaignBattleSnapshot After,MoveId? Move=null,bool Hit=true,int ImpactIndex=0)
{
    [System.Text.Json.Serialization.JsonPropertyName("Capture006")]
    public CaptureVisualClip? CaptureAnimation { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("Dex008")]
    public CaptureDexTransition? DexTransition { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("MessageTag008")]
    public string? MessageTag { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("Experience008")]
    public BattleExperienceStage? Experience { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("Level013")]
    public BattleLevelView? DisplayLevel { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("StatTotals013")]
    public bool StatTotals { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("ReserveExperience013")]
    public string? ReserveExperience { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("StatChange002")]
    public SourceStatItemPresentation? StatChange { get; init; }
    [System.Text.Json.Serialization.JsonPropertyName("Automatic002")]
    public bool Automatic {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("AbilityCure106")]
    public AbilityCurePresentation? AbilityCure { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? AbilityPopupName { get; init; }
    private bool ShowsAbilityPopup => AbilityCure is not null || AbilityPopupName is not null;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NativeTackle=>Kind==BattleVisualKind.Move&&Move==MoveId.Tackle&&Hit;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NativeGust => Kind == BattleVisualKind.Move && Move == MoveId.Gust && Hit;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool AnimatesPursuit => Kind == BattleVisualKind.Move && Move == MoveId.Pursuit && Hit;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PursuitOnSwitch { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("WaitForKnockout002")]
    public long? WaitForKnockout { get; init; }
    public bool RequiresConfirmation => !Automatic && Kind is (BattleVisualKind.AppearanceMessage or BattleVisualKind.Message or BattleVisualKind.LevelStats);
    [System.Text.Json.Serialization.JsonIgnore]
    public bool WallyRecall => Kind == BattleVisualKind.Recall && Actor == 0 && Before.CatchTutorial;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool WallyFaint => Kind == BattleVisualKind.Faint && Actor == 0 && Before.CatchTutorial;
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceFaintPresentation? Faint => Kind == BattleVisualKind.Faint
        ? SourceFaintPresentation.For(Before, Actor) : null;
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceWallyPresentation.SendOut? WallySendOut { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceSendOut? NativeSendOut { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public SourceWildEntrance? NativeWild {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    [System.Text.Json.Serialization.JsonPropertyName("NativeSendOutOffset002")]
    public int NativeSendOutOffset {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("ShinyStartTick002")]
    public int? ShinyStartTick {get;init;}
    // Cue availability records source MIDI provenance separately from native
    // audiovisual equivalence and audible owner verification.
    public BattleSoundCue Sound => new(
        StatChange?.Sound ?? (ShowsAbilityPopup?SourceAbilityPopup.Sound:NativeTackle?SourceTacklePresentation.Sound:
            NativeGust ? SourceGustPresentation.WindSound :
            AnimatesPursuit ? PursuitPresentation.ImpactSound :
            Kind==BattleVisualKind.HitFeedback?MessageTag??"SE_EFFECTIVE":
            Kind is BattleVisualKind.BideCharge or BattleVisualKind.BideRelease ? BidePresentation.ChargeSound :
            WallyRecall ? SourceWallyPresentation.RecallSound :
            Kind == BattleVisualKind.Faint && !WallyFaint ? "SE_FAINT" :
            Kind == BattleVisualKind.ItemUse ? "SE_USE_ITEM" :
            Move is { } move ? $"move:{move}:{Kind}" : $"battle:{Kind}"),
        ShowsAbilityPopup || NativeTackle || NativeGust || AnimatesPursuit || Kind==BattleVisualKind.HitFeedback || WallyRecall || Kind == BattleVisualKind.Faint && !WallyFaint ||
            Kind is BattleVisualKind.BounceCharge or BattleVisualKind.BounceStrike
            or BattleVisualKind.ItemUse or BattleVisualKind.StatChange
            or BattleVisualKind.BideCharge or BattleVisualKind.BideRelease
            ? BattleSoundAvailability.SourceMidiRendered : BattleSoundAvailability.NotAvailable);
}
public sealed record BattleVisualSample(CampaignBattleSnapshot? Snapshot,BattleVisualEvent? Event,int Tick,bool Busy,BattleTransition Transition,string? TrainerSymbol,int PlayerGender,bool PlayerVisible=true,bool OpponentVisible=true)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("WaterIntroTick002")]
    public int? WaterIntroTick {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("AbilityPopups106")]
    public IReadOnlyList<AbilityPopupView>? AbilityPopups { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("Shiny002")]
    public IReadOnlyList<SourceShinyEffectView>? Shiny {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("Knockout002")]
    public IReadOnlyList<SourceKnockoutReactionView>? Knockout { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    [System.Text.Json.Serialization.JsonPropertyName("PartySummary002")]
    public IReadOnlyList<PartySummaryView>? PartySummary { get; init; }
}

/// <summary>Ephemeral Application presentation sequence. It consumes confirmed
/// results, never runs rules or owns party/RNG, and has no save-facing state.</summary>
public sealed partial class BattleVisualPlayback
{
    private readonly Queue<BattleVisualEvent> _pending=[];
    private string? _owner;private bool _returning;private long _nextId;
    private CampaignBattleSnapshot? _shown,_latest;private int _tick;
    private bool _playerVisible,_opponentVisible;
    private bool _battleScenes=true;
    private bool _waterIntroEnabled;
    private int? _waterIntroTick;
    private long _sceneClock;
    private bool _sceneAdvancedForPlayback;
    private sealed record ShinyTail(int Actor,long Epoch);
    private readonly List<ShinyTail> _shinyTails=[];
    private sealed record KnockoutTail(SourceKnockoutReaction Reaction, long Epoch);
    private readonly List<KnockoutTail> _knockoutTails = [];
    private TrainerPartySummary? _trainerSummary;
    private long? _summaryEpoch, _summaryPlayerExit, _summaryOpponentExit;
    private void ObservePartySummaryPhase()
    {
        if (_trainerSummary is null || !_pending.TryPeek(out var clip)) return;
        if (clip.Kind == BattleVisualKind.TrainerPartySummary) _summaryEpoch ??= _sceneClock;
        if (_summaryEpoch is null) return;
        if (clip.Kind == BattleVisualKind.TrainerExit) _summaryOpponentExit ??= _sceneClock;
        if (clip.Kind == BattleVisualKind.SendOut && clip.Actor == 0) _summaryPlayerExit ??= _sceneClock;
    }
    public void AdvanceSceneClock(int ticks=1)
    {
        if(ticks<0)throw new ArgumentOutOfRangeException(nameof(ticks));
        if(ticks==0)return;
        _sceneClock=checked(_sceneClock+ticks);
        _sceneAdvancedForPlayback=true;
        _abilityTails.RemoveAll(tail => _sceneClock - tail.Epoch >= SourceAbilityPopup.DestroyTick);
        _shinyTails.RemoveAll(tail=>_sceneClock-tail.Epoch>=SourceShinyPresentation.RenderEndFrame());
        if(!_waterIntroEnabled)return;
        if(_waterIntroTick is {} current)
            _waterIntroTick=Math.Min(SourceWaterIntro.LastTick,checked(current+ticks));
        else if(_pending.TryPeek(out var clip)&&clip.Kind==BattleVisualKind.SceneReveal)
            _waterIntroTick=0;
    }
    public bool Busy=>_pending.Count>0;
    public bool WaitingForConfirmation => _pending.TryPeek(out var clip) && clip.RequiresConfirmation;
    public static int EntranceSlideEnd(BattleVisualEvent clip) => clip.Kind switch
    {
        BattleVisualKind.TrainerEntrance when clip.Actor == 1 => clip.Duration,
        BattleVisualKind.WildEntrance when clip.Before.CatchTutorial => clip.Duration,
        BattleVisualKind.WildEntrance when clip.NativeWild is not null => SourceWildEntrance.SlideEnd,
        BattleVisualKind.WildEntrance => Math.Min(clip.Duration - 1, BattleEntranceTiming.WildCryTickFor(clip.After)),
        _ => -1
    };

    /// <summary>Owner-requested input shortcut. Only the initial slide is skipped;
    /// cries, entry motion, send-outs and confirmation messages keep their owners.</summary>
    public bool TrySkipEntrance()
    {
        if (!_pending.TryPeek(out var clip)) return false;
        int end = EntranceSlideEnd(clip);
        if (_tick >= end) return false;
        int skipped = end - _tick;
        AdvanceSceneClock(skipped);
        Advance(skipped);
        return true;
    }
    public bool ConfirmMessage()
    {
        if (!WaitingForConfirmation) return false;
        var clip = _pending.Dequeue();
        _shown = clip.After; _tick = 0; CompletedEvents++;
        ObservePartySummaryPhase();
        return true;
    }
    public long CompletedEvents {get;private set;}
    public int PendingCount=>_pending.Count;
    public BattleTransition Transition {get;private set;}
    public string? TrainerSymbol {get;private set;}
    public int PlayerGender {get;private set;}
    public IReadOnlyList<BattleVisualEvent> Pending=>_pending.ToArray();
    public BattleVisualSample Sample
    {
        get
        {
            var clip=_pending.TryPeek(out var e)?e:null;
            var view=_shown;
            if(view is not null && clip is {Kind:BattleVisualKind.SendOut})
                view=Participant(view,clip.After,clip.Actor);
            if (view is not null && clip is { Kind: BattleVisualKind.FormChange } && _tick >= clip.Duration / 2)
                view = Participant(view, clip.After, clip.Actor);
            if(view is not null && clip?.MessageTag=="LevelUp")
                view=view with{PlayerLevel=clip.After.PlayerLevel,PlayerExperience=clip.After.PlayerExperience,
                    PlayerHp=clip.After.PlayerHp,PlayerMaxHp=clip.After.PlayerMaxHp};
            if(clip?.DexTransition is {} dex) view=dex.Frames[_tick].Dex
                ? clip.Before.CaptureDex is not null?clip.Before:clip.After
                : clip.Before.CaptureDex is null?clip.Before:clip.After;
            else if(view is not null&&clip is not null)view=view with
            {
                Message=clip.CaptureAnimation is {} capture && _tick<capture.ControllerTicks
                    ? clip.Before.Message : clip.After.Message,
                Phase="Message", Choices=null, CaptureYesNo=false, CaptureDex=null
            };
            if (view is not null && clip?.AbilityCure is { } abilityCure)
            {
                var status = _tick < abilityCure.IconTick ? abilityCure.Result.Check.Before.Condition
                    : abilityCure.Result.Check.After.Condition;
                view = abilityCure.Result.Actor == 0 ? view with { PlayerStatus = status }
                    : view with { OpponentStatus = status };
                view = view with { Message = abilityCure.TextAt(_tick, clip.Before.Message) };
            }
            IReadOnlyList<SourceShinyEffectView>? shiny = null;
            if (_shinyTails.Count > 0 || clip?.ShinyStartTick is not null)
            {
                var effects = new List<SourceShinyEffectView>(_shinyTails.Count + 1);
                foreach (var tail in _shinyTails)
                    effects.Add(new(tail.Actor, checked((int)(_sceneClock - tail.Epoch))));
                if (clip?.ShinyStartTick is { } start) effects.Add(new(clip.Actor, _tick - start));
                shiny = effects.AsReadOnly();
            }
            var knockout = new List<SourceKnockoutReactionView>();
            foreach (var tail in _knockoutTails)
            {
                uint? personality = tail.Reaction.Actor == 0 ? view?.PlayerIdentity : view?.OpponentIdentity;
                var species = tail.Reaction.Actor == 0 ? view?.Player : view?.Opponent;
                if (tail.Reaction.Personality == personality && tail.Reaction.Species == species)
                    knockout.Add(new(tail.Reaction, checked((int)(_sceneClock - tail.Epoch))));
            }
            if (clip is not null && SourceKnockoutReaction.For(clip) is { } reaction)
                knockout.Add(new(reaction, _tick));
            IReadOnlyList<PartySummaryView>? summary = null;
            if (_trainerSummary is { } teams && _summaryEpoch is { } epoch)
            {
                var rows = new List<PartySummaryView>();
                foreach (bool player in new[] { true, false })
                {
                    long? exitEpoch = player ? _summaryPlayerExit : _summaryOpponentExit;
                    int? exit = exitEpoch is { } start ? checked((int)(_sceneClock - start)) : null;
                    if (exit < SourcePartySummary.ExitTicks || exit is null)
                        rows.Add(new(player, checked((int)(_sceneClock - epoch)), exit,
                            player ? teams.Player : teams.Opponent));
                }
                if (rows.Count > 0) summary = rows.AsReadOnly();
            }
            return new(view,clip,_tick,Busy,Transition,TrainerSymbol,PlayerGender,
                _playerVisible && view?.PlayerAirborne != true,
                _opponentVisible && view?.OpponentAirborne != true)
                { WaterIntroTick=_waterIntroTick,Shiny=shiny,
                  PartySummary=summary, AbilityPopups=AbilityViews(clip), Knockout=knockout.Count == 0 ? null : knockout.AsReadOnly() };
        }
    }
    public void CommitCaptureDexFade(CampaignBattleSnapshot before,CampaignBattleSnapshot after)
    {
        if (Busy || before.ExecutionId != after.ExecutionId ||
            before.CaptureDex == after.CaptureDex)
            throw new InvalidOperationException("Invalid capture registration transition.");
        _shown=before; _latest=after;
        var transition=new CaptureDexTransition(after.CaptureDex is not null);
        _pending.Enqueue(new(++_nextId,BattleVisualKind.CaptureDexFade,-1,transition.Frames.Count,before,after)
            {DexTransition=transition});
    }
    private static CampaignBattleSnapshot Visual(CampaignBattleSnapshot s,string? message=null)=>s with{Phase="Message",Choices=null,Message=message??s.Message};
    private static string Name(CampaignBattleSnapshot view,int actor)
    {
        string? name=actor==0?view.PlayerName:view.OpponentName;
        SpeciesId? species=actor==0?view.Player:view.Opponent;
        return !string.IsNullOrWhiteSpace(name)?name:species is {} id?SpeciesCatalog.Get(id).Name:"POKéMON";
    }
    private void Add(BattleVisualKind kind,int actor,int duration,CampaignBattleSnapshot after,MoveId? move=null,bool hit=true,int impact=0,int shinyIntroDelay=0)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        var native=kind==BattleVisualKind.SendOut&&!after.CatchTutorial
            ?InitialSendOut(after,actor,_battleScenes,false):null;
        _pending.Enqueue(WithShinyEntry(new(++_nextId,kind,actor,native?.Duration??duration,before,after,move,hit,impact)
            {NativeSendOut=native},shinyIntroDelay));
    }
    private static BattleVisualEvent WithShinyEntry(BattleVisualEvent clip,int introDelay=0)
    {
        if (clip.Kind is not (BattleVisualKind.SendOut or BattleVisualKind.WildEntrance)) return clip;
        bool player = clip.Actor == 0;
        bool? shiny = player ? clip.After.PlayerShiny : clip.After.OpponentShiny;
        ushort hp = player ? clip.After.PlayerHp : clip.After.OpponentHp;
        if (shiny != true || hp == 0) return clip;
        // Wally: first CB1 after the affine END clears ballAnimActive, Open+14.
        // Other entries compose at their existing presentation boundary; the
        // generic64/36-tick adapters are not new native absolute-frame claims.
        int start = clip.NativeWild is not null?SourceWildEntrance.ShinyStart:
            clip.NativeSendOut is { } native ? native.CryTick-clip.NativeSendOutOffset :
            clip.WallySendOut is not null ? SourceWallyPresentation.BallReleaseCompleteTick :
            clip.Kind == BattleVisualKind.WildEntrance ? clip.Duration : BattleEntranceTiming.SendOutCryTick;
        return clip with
        {
            ShinyStartTick = start,
            Duration = Math.Max(clip.Duration, start + SourceShinyPresentation.ControllerReadyFrame() + introDelay)
        };
    }
    private void Message(string tag,int actor,CampaignBattleSnapshot view,string text,bool? automatic=null)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        bool autoAdvance=automatic??view.CatchTutorial;
        _pending.Enqueue(new(++_nextId,BattleVisualKind.Message,actor,autoAdvance?64:1,before,Visual(view,text))
            {MessageTag=tag,Automatic=autoAdvance});
    }
    private static SourceSendOut? InitialSendOut(CampaignBattleSnapshot view,int actor,bool scenes,bool initialTrainer)
    {
        var species=actor==0?view.Player:view.Opponent;
        if(species is null||!SourceSendOut.Supports(species.Value))return null;
        return new(species.Value,actor==0,actor==0?view.PlayerIdentity:view.OpponentIdentity,scenes,
            (actor==0?view.PlayerBall:view.OpponentBall)??ItemId.PokeBall,initialTrainer,
            (actor==0?view.PlayerShiny:view.OpponentShiny)==true);
    }
    private void AddInitialSendOut(SourceSendOut source,int actor,CampaignBattleSnapshot after,int offset=0)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        _pending.Enqueue(WithShinyEntry(new(++_nextId,BattleVisualKind.SendOut,actor,source.Duration-offset,before,after)
            {NativeSendOut=source,NativeSendOutOffset=offset},4));
    }
    private void TutorialMessage(string tag,CampaignBattleSnapshot view,string text,int ticks)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        _pending.Enqueue(new(++_nextId,BattleVisualKind.Message,0,ticks,before,Visual(view,text))
            {MessageTag=tag,Automatic=true});
    }
    public void CommitTutorialRecall(CampaignBattleSnapshot before,CampaignBattleSnapshot after)
    {
        if(Busy || !before.CatchTutorial || !after.CatchTutorial || before.ExecutionId!=after.ExecutionId ||
            before.PlayerIdentity!=after.PlayerIdentity || before.OpponentIdentity!=after.OpponentIdentity)
            throw new InvalidOperationException("Invalid source tutorial recall boundary.");
        _shown=before;_latest=after;
        TutorialMessage("WallyRecall",before,SourceWallyPresentation.Text("Recall"),64);
        Add(BattleVisualKind.Recall,0,SourceWallyPresentation.RecallTicks,
            Visual(before,SourceWallyPresentation.Text("Recall")));
        Add(BattleVisualKind.TrainerEntrance,0,SourceWallyPresentation.ReturnSlideSteps,Visual(after,SourceWallyPresentation.Text("Recall")));
        TutorialMessage("WallyThrow",after,SourceWallyPresentation.Text("Throw"),64);
    }
    public void CommitTutorialExperienceMessage(CampaignBattleSnapshot before,CampaignBattleSnapshot after)
    {
        if(Busy || !before.CatchTutorial || !after.CatchTutorial || before.ExecutionId!=after.ExecutionId ||
            before.Outcome!="Won" || after.Outcome!="Won" || after.OpponentHp!=0)
            throw new InvalidOperationException("Invalid tutorial EXP controller boundary.");
        _shown=before;_latest=after;
        // Unlike the scripted tutorial PAUSE strings, the source faint/EXP
        // strings end in promptclear and wait for A/B (AUTO_SCROLL_TEXT=false).
        Message("ExperienceGain",0,after,after.Message,automatic:false);
    }
    private static CampaignBattleSnapshot Participant(CampaignBattleSnapshot view,CampaignBattleSnapshot source,int actor)
        =>actor==0?view with{Player=source.Player,PlayerIdentity=source.PlayerIdentity,PlayerName=source.PlayerName,
            PlayerLevel=source.PlayerLevel,PlayerHp=source.PlayerHp,PlayerMaxHp=source.PlayerMaxHp,
            PlayerStatus=source.PlayerStatus,PlayerGender=source.PlayerGender,PlayerExperience=source.PlayerExperience,PlayerShiny=source.PlayerShiny,PlayerBall=source.PlayerBall}
        :view with{Opponent=source.Opponent,OpponentIdentity=source.OpponentIdentity,OpponentName=source.OpponentName,
            OpponentLevel=source.OpponentLevel,OpponentHp=source.OpponentHp,OpponentMaxHp=source.OpponentMaxHp,
            OpponentStatus=source.OpponentStatus,OpponentGender=source.OpponentGender,OpponentShiny=source.OpponentShiny,OpponentBall=source.OpponentBall};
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
            if(before.PlayerIdentity==final.PlayerIdentity && before.Player is {} species
                && before.PlayerExperience is {} from && final.PlayerExperience is {} to)
                ExperienceRecipient(species,Name(before,0),true,before.PlayerLevel,from,to,final,null,null);
            return;
        }
        var recipients=Enumerable.Range(0,beforeParty.Count)
            .Where(i=>beforeParty[i] is {} old && afterParty[i] is {} next && old.Personality==next.Personality
                && old.Pokemon.Species==next.Pokemon.Species && next.Pokemon.Experience>old.Pokemon.Experience)
            .OrderBy(i=>beforeParty[i]!.Personality!=final.PlayerIdentity);
        foreach(int slot in recipients)
        {
            var old=beforeParty[slot]!;
            var next=afterParty[slot]!;
            bool active=old.Personality==final.PlayerIdentity && old.Personality==before.PlayerIdentity;
            ExperienceRecipient(old.Pokemon.Species,next.Nickname??SpeciesCatalog.Get(old.Pokemon.Species).Name,
                active,old.Pokemon.Level,BattleExperienceView.From(old.Pokemon),
                BattleExperienceView.From(next.Pokemon),final,old.Pokemon,next.Pokemon);
        }
    }

    private void ExperienceRecipient(SpeciesId species,string name,bool active,byte levelBefore,
        BattleExperienceView from,BattleExperienceView to,CampaignBattleSnapshot final,
        PersistentPokemon? oldPokemon,PersistentPokemon? newPokemon)
    {
        var stages=BattleExperiencePlayback.Build(species,levelBefore,from,to);
        if(stages.Count==0)return;
        var current=_pending.Count==0?_shown!:_pending.Last().After;
        string? reserve=active?null:name;
        string experienceMessage=$"{name} gained {to.Total-from.Total} EXP. Points!";
        Message("ExperienceGain",0,current,experienceMessage);
        var levels=new List<(byte Level,BattleLevelView? Stats)>();
        DerivedStats? beforeStats=oldPokemon?.CalculateStats();
        foreach(var stage in stages)
        {
            current=Visual(current,experienceMessage);
            if(active) current=current with{PlayerLevel=stage.Level,PlayerExperience=stage.Before};
            var next=active?current with{PlayerExperience=stage.After}:current;
            _pending.Enqueue(new(++_nextId,BattleVisualKind.Experience,0,stage.Duration,current,next)
                {Experience=stage,ReserveExperience=reserve});
            current=next;
            if(!stage.ReachesNextLevel) continue;
            byte level=(byte)(stage.Level+1);
            BattleLevelView? stats=null;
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
            Add(BattleVisualKind.LevelFanfare,0,80,current);
            levels.Add((level,stats));
        }
        foreach(var entry in levels)
        {
            Message("LevelUp",0,current,$"{name} grew to LV. {entry.Level}!");
            if(entry.Stats is not {} stats) continue;
            foreach(bool totals in new[]{false,true})
            {
                var page=Visual(current,$"{name} grew to LV. {entry.Level}!");
                _pending.Enqueue(new(++_nextId,BattleVisualKind.LevelStats,0,1,page,page)
                    {MessageTag=totals?"LevelStatsTotals":"LevelStatsGain",DisplayLevel=stats,StatTotals=totals});
            }
        }
    }
    public void Observe(CampaignBattleSnapshot? raw,bool trainer,string? trainerSymbol=null,int playerGender=0,
        bool worldRipple=false,bool battleScenes=true)
    {
        _latest=raw;
        _battleScenes=battleScenes;
        if(raw?.Player is not null&&raw.Opponent is not null&&_owner is null)
        {
            _owner=raw.ExecutionId;_returning=false;TrainerSymbol=trainerSymbol;PlayerGender=playerGender;
            _knockoutTails.Clear();
            _trainerSummary = trainer ? raw.TrainerSummary : null;
            _summaryEpoch = _summaryPlayerExit = _summaryOpponentExit = null;
            _playerVisible=_opponentVisible=false;
            _waterIntroEnabled=!trainer&&SourceWaterIntro.Applies(raw);
            _waterIntroTick=null;
            Transition = raw.CatchTutorial ? BattleTransition.Slice
                : SourceWaterWave.Applies(raw, trainer) ? BattleTransition.Wave
                : worldRipple && SourceWaterRipple.Applies(raw, trainer) ? BattleTransition.Ripple
                : BattleTransitionRules.Select(trainer, raw.PlayerLevel, raw.OpponentLevel);
            _shown=Visual(raw);
            int transitionTicks = Transition switch
            {
                BattleTransition.Slice => 85, BattleTransition.PokeballsTrail => 146,
                BattleTransition.WhiteBars => 105, BattleTransition.Wave => SourceWaterWave.Duration,
                BattleTransition.Ripple => SourceWaterRipple.Duration, _ => 100
            };
            Add(BattleVisualKind.Transition,-1,transitionTicks,Visual(raw));
            if(raw.CatchTutorial)
            {
                if(trainer || raw.PlayerTrainerSymbol!="TRAINER_PIC_WALLY")
                    throw new InvalidOperationException("The source tutorial requires Wally and a wild opponent.");
                Add(BattleVisualKind.SceneReveal,-1,17,Visual(raw,""));
                Add(BattleVisualKind.WildEntrance,1,SourceWallyPresentation.InitialSlideSteps,Visual(raw,""));
                TutorialMessage("WallyWild",raw,SourceWallyPresentation.Text("Wild"),SourceWallyPresentation.TextPause);
                var sendOut = new SourceWallyPresentation.SendOut(raw.PlayerIdentity,battleScenes);
                _pending.Enqueue(WithShinyEntry(new(++_nextId,BattleVisualKind.SendOut,0,sendOut.Duration,
                    _pending.Last().After,Visual(raw,SourceWallyPresentation.Text("Go"))) { WallySendOut = sendOut }));
                return;
            }
            var trainerIntro = SourceTrainerIntroduction.For(trainerSymbol);
            string trainerMessage = trainerIntro?.Challenge ?? "A TRAINER challenges you!";
            string wildMessage = $"Wild {raw.OpponentName ?? SpeciesCatalog.Get(raw.Opponent.Value).Name} appeared!";
            // The field wipe ends at black. Load the actual battle layers under
            // the black cover, then reveal before either send-out can advance.
            Add(BattleVisualKind.SceneReveal,-1,_waterIntroEnabled?SourceWaterIntro.SpriteReleaseTick:17,
                Visual(raw,_waterIntroEnabled||trainer?"":wildMessage));
            string foeSendOut = trainerIntro?.SendOut(Name(raw,1)) ?? "The foe sent out "+Name(raw,1)+"!";
            var opponentRelease=trainer?InitialSendOut(raw,1,battleScenes,true):null;
            if(trainer)
            {
                Add(BattleVisualKind.TrainerEntrance,1,SourcePartySummary.EntranceTicks,Visual(raw,""));
                if (_trainerSummary is not null)
                    Add(BattleVisualKind.TrainerPartySummary,-1,SourcePartySummary.SetupTicks,Visual(raw,""));
                Message("TrainerChallenge",1,raw,trainerMessage);
                if(opponentRelease is null)Add(BattleVisualKind.TrainerExit,1,35,Visual(raw,foeSendOut));
                else _pending.Enqueue(new(++_nextId,BattleVisualKind.TrainerExit,1,35,_pending.Last().After,
                    Visual(raw,foeSendOut)){NativeSendOut=opponentRelease});
            }
            if(!trainer&&SourceSendOut.Supports(raw.Opponent.Value))
            {
                var wild=new SourceWildEntrance(raw.Opponent.Value,raw.OpponentIdentity,battleScenes);
                _pending.Enqueue(WithShinyEntry(new(++_nextId,BattleVisualKind.WildEntrance,1,wild.Duration,
                    _pending.Last().After,Visual(raw,_waterIntroEnabled?"":wildMessage)){NativeWild=wild}));
            }
            else if(opponentRelease is not null)AddInitialSendOut(opponentRelease,1,Visual(raw,foeSendOut),35);
            else Add(trainer?BattleVisualKind.SendOut:BattleVisualKind.WildEntrance,1,
                trainer?BattleEntranceTiming.SendOutTicks:BattleEntranceTiming.WildTicksFor(raw),Visual(raw,trainer?foeSendOut:_waterIntroEnabled?"":wildMessage),shinyIntroDelay:trainer?4:0);
            if (!trainer) Add(BattleVisualKind.AppearanceMessage,1,1,Visual(raw,wildMessage));
            else Message("TrainerSendOut",1,raw,foeSendOut);
            var playerRelease=InitialSendOut(raw,0,battleScenes,true);
            if(playerRelease is not null)AddInitialSendOut(playerRelease,0,Visual(raw,"Go! "+Name(raw,0)+"!"));
            else Add(BattleVisualKind.SendOut,0,BattleEntranceTiming.SendOutTicks,Visual(raw,"Go! "+Name(raw,0)+"!"),shinyIntroDelay:4);
            return;
        }
        if(raw is null&&_owner is not null&&!_returning)
        {
            _returning=true;
            var last=_pending.Count>0?_pending.Last().After:_shown;
            if(last is not null)
            {
                string message = last.Outcome == "Lost" ? "You are out of usable POKéMON!" : "The battle has ended.";
                if(!last.CatchTutorial)Add(BattleVisualKind.Outcome,-1,25,Visual(last,message));
                Add(BattleVisualKind.Return,-1,24,last);
            }
        }
        if(!Busy&&!_returning)_shown=raw;
    }
    /// <summary>Called once by the command boundary after acceptance. Rejected
    /// commands and snapshot refreshes do not enqueue a move or a withdrawal.</summary>
    public void Commit(CampaignBattleSnapshot before,CampaignBattleSnapshot? after,TurnResult? turn,
        CapturePresentation? capture = null,CampaignBattleSnapshot? settlement = null,
        IReadOnlyList<PartyPokemon?>? beforeParty = null,IReadOnlyList<PartyPokemon?>? afterParty = null)
    {
        if(Busy)throw new InvalidOperationException("The presentation still owns the command boundary.");
        _shown=Visual(before);_latest=after;
        var final=after??settlement??before with{PlayerHp=turn?.PlayerHp??before.PlayerHp,OpponentHp=turn?.OpponentHp??before.OpponentHp};
        if (capture is not null)
        {
            var clip = CaptureVisual.Build(capture);
            var start = Visual(before, before.CatchTutorial?SourceWallyPresentation.Text("UseItem"):$"You used {CampaignItemServices.Describe(capture.Ball).Name}!");
            var end = capture.Result.Success ? Visual(final) : Visual(before, final.Message);
            _pending.Enqueue(new(++_nextId, BattleVisualKind.Capture, 1, clip.Frames.Count, start, end)
            { CaptureAnimation = clip });
            _shown = start;
            if (capture.Result.Success){Experience(before,final,beforeParty,afterParty);return;}
            Add(BattleVisualKind.Outcome,-1,30,end);
        }
        bool playerChanged=after is not null&&before.PlayerIdentity!=after.PlayerIdentity;
        bool opponentChanged=after is not null&&before.OpponentIdentity!=after.OpponentIdentity;
        bool deferredOpponent=opponentChanged&&turn?.Status is BattleStatus.Won or BattleStatus.Draw;
        var pursuit = turn?.Player.SwitchInterception ?? turn?.Opponent.SwitchInterception;
        if (playerChanged && pursuit?.Target != 0)
            SwitchParticipant(before, 0);
        if (opponentChanged && !deferredOpponent && pursuit?.Target != 1)
            SwitchParticipant(before, 1);

        CampaignBattleSnapshot SwitchParticipant(CampaignBattleSnapshot outgoing, int actor)
        {
            if ((actor == 0 ? outgoing.PlayerHp : outgoing.OpponentHp) > 0)
                Add(BattleVisualKind.Recall, actor, 24, Visual(outgoing));
            var incoming = Participant(actor == 1 && pursuit is null ? final : outgoing, final, actor);
            var entered = Visual(actor == 0
                ? incoming with { PlayerHp = final.PlayerEntryHp ?? final.PlayerHp,
                    PlayerStatus = final.PlayerEntryStatus ?? final.PlayerStatus }
                : incoming with { OpponentHp = final.OpponentEntryHp ?? final.OpponentHp,
                    OpponentStatus = final.OpponentEntryStatus ?? final.OpponentStatus });
            Add(BattleVisualKind.SendOut, actor, BattleEntranceTiming.SendOutTicks, entered);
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
            int duration = SourceFaintPresentation.For(current, actor).Duration;
            Add(BattleVisualKind.Faint,actor,duration,current);
            var reaction = SourceKnockoutReaction.For(_pending.Last());
            current=Visual(current,(actor==1?"Foe ":"")+name+" fainted!");
            if(actor==1 && final.Outcome=="Won")current=current with{Outcome="Won"};
            if(actor==0 && final.Outcome=="Lost")current=current with{Outcome="Lost"};
            Message("Faint",actor,current,current.Message,automatic:false);
            if (reaction?.WaitCompleteTick is not null)
                _pending.Enqueue(new(++_nextId, BattleVisualKind.Settle, -1, 1, current, current)
                    { WaitForKnockout = reaction.Sequence });
        }
        if(turn is{} resolved)
        {
            if (resolved.PlayerFormChange is { } form)
                current = AddBattleFormChange(form, current, final);
            if (pursuit is { } attempted)
            {
                string departing = Name(current, attempted.Target);
                string text = attempted.Target == 0 ? departing + ", come back!" : "The foe withdrew " + departing + "!";
                Message("PursuitWithdrawal", attempted.Target, current, text, automatic: true);
            }
            if(resolved.PlayerItem002 is {} item)
            {
                string used="You used "+CampaignItemServices.Describe(item.Item).Name+"!";
                if(item.StatChange is {Stat:{} stat} change && change.After!=change.Before)
                {
                    var animation=new SourceStatItemPresentation(stat,change.After-change.Before);
                    Add(BattleVisualKind.Outcome,0,SourceStatItemPresentation.UsePauseTicks,Visual(current,""));
                    current=Visual(current,used);
                    Add(BattleVisualKind.ItemUse,0,SourceStatItemPresentation.MessageWaitTicks,current);
                    _pending.Enqueue(new(++_nextId,BattleVisualKind.StatChange,0,animation.Duration,current,current)
                        {StatChange=animation});
                    current=Visual(current,animation.Message(Name(current,0)));
                    Message("PlayerStatItem",0,current,current.Message,automatic:true);
                }
                else
                {
                    current=Visual(current,used);
                    Add(BattleVisualKind.Outcome,0,30,current);
                    if(item.Active && item.HpBefore!=item.HpAfter)
                    {
                        current=current with{PlayerHp=item.HpAfter};
                        Add(BattleVisualKind.Hp,0,20,current);
                    }
                    if(item.Active && item.StatusBefore!=item.StatusAfter)
                        current=current with{PlayerStatus=item.StatusAfter};
                }
            }
            foreach(bool player in resolved.PlayerActionOrder003??new[]{true,false})
            {
                var action=player?resolved.Player:resolved.Opponent;int actor=player?0:1;
                if (action.TwoTurn002 is { Charging:false })
                    current=player?current with{PlayerAirborne=false}:current with{OpponentAirborne=false};
                if(action.Executed&&action.Move is{} move)
                {
                    string name=Name(current,actor);
                    current=Visual(current,name+" used "+MoveCatalog.Get(move).Name+"!");
                    if (action.FailedHpRequirement)
                    {
                        Add(BattleVisualKind.Outcome, actor, 30, current);
                        Message("MoveHpRequirementFailed", actor, current, "But it failed!");
                        continue;
                    }
                    if (action.RainStarted is { } rainStarted)
                    {
                        Add(BattleVisualKind.Outcome,actor,30,current);
                        Message(rainStarted ? "RainStarted" : "RainFailed",actor,current,
                            rainStarted ? "It started to rain!" : "But it failed!");
                        continue;
                    }
                    if (action.AquaRingStarted is { } started)
                    {
                        Add(BattleVisualKind.Outcome,actor,30,current);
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
                            current=player?current with{PlayerAirborne=true}:current with{OpponentAirborne=true};
                            Add(BattleVisualKind.BounceCharge,actor,SourceBouncePresentation.ChargeTicks,current,move);
                        }
                        if (twoTurn.UsedPowerHerb)
                            Message("PowerHerb",actor,current,name+" became fully charged due to its Power Herb!");
                        if (twoTurn.Charging) continue;
                        current=player?current with{PlayerAirborne=false}:current with{OpponentAirborne=false};
                    }
                    if (action.Bide is { } bide)
                    {
                        switch (bide.Phase)
                        {
                            case BidePhase.Setup:
                                if (_battleScenes)
                                    Add(BattleVisualKind.BideCharge, actor, BidePresentation.ChargeTicks, current, move);
                                else
                                    Add(BattleVisualKind.Outcome, actor, 30, current);
                                continue;
                            case BidePhase.Storing:
                                Message("BideStoring", actor, current, name+" is storing up energy!", automatic: true);
                                continue;
                            default:
                                string text = name+" released its stored energy!";
                                Message("BideRelease", actor, current, text, automatic: true);
                                current = Visual(current, text);
                                break;
                        }
                        if (bide.Phase == BidePhase.NoEnergy)
                        {
                            Message("BideNoEnergy", actor, current, "But it failed!", automatic: true);
                            continue;
                        }
                        if (bide.Blocker is { } blocker && bide.BlockingAbility is { } ability)
                        {
                            string abilityName = CampaignSummaryMetadata.Instance.Ability(ability).Name;
                            _pending.Enqueue(new(++_nextId, BattleVisualKind.Outcome, blocker,
                                SourceAbilityPopup.IntroPause, current, current) { AbilityPopupName = abilityName });
                            Message("BidePriorityBlock", blocker, current, Name(current, blocker)+" prevented the attack!", automatic: true);
                            continue;
                        }
                        if (_battleScenes && action.Damage is { TypeMultiplier: > 0 })
                            Add(BattleVisualKind.BideRelease, actor, BidePresentation.ReleaseTicks, current, move);
                    }
                    else if (move == MoveId.HelpingHand && !action.Hit)
                    {
                        // The failure takes the short wait before resultmessage
                        // and the long wait before shared move-end effects.
                        Add(BattleVisualKind.Outcome,actor,32,current);
                        Message("HelpingHandFailed",actor,current,"But it failed!",automatic:true);
                    }
                    else if (move == MoveId.Bounce && action.Hit && action.Damage is {TypeMultiplier:>0})
                        Add(BattleVisualKind.BounceStrike,actor,SourceBouncePresentation.StrikeTicks,current,move);
                    else if (move is (MoveId.Gust or MoveId.Pursuit)
                        && (!_battleScenes || !action.Hit || action.Damage is not { TypeMultiplier: > 0 }))
                        Add(BattleVisualKind.Outcome, actor, 32, current);
                    else if (move == MoveId.Pursuit)
                        _pending.Enqueue(new(++_nextId, BattleVisualKind.Move, actor,
                            PursuitPresentation.Duration, current, current, move)
                        { PursuitOnSwitch = action.SwitchInterception is not null });
                    else if (action.AvoidedAirborne002 || move == MoveId.Bounce ||
                        move==MoveId.Tackle&&(!action.Hit||action.Damage is not {TypeMultiplier:>0}))
                        Add(BattleVisualKind.Outcome,actor,move==MoveId.Tackle?32:30,current);
                    else if(move==MoveId.Tackle&&!_battleScenes)
                        Add(BattleVisualKind.Outcome,actor,32,current);
                    else if (move is MoveId.Bind or MoveId.Wrap or MoveId.Rollout or MoveId.Stockpile or MoveId.SpitUp or MoveId.Swallow or MoveId.Soak)
                        Add(BattleVisualKind.Outcome,actor,30,current);
                    else
                        Add(BattleVisualKind.Move,actor,MoveVisualRules.Duration(move),current,move,action.Hit);
                    if(action.FixedStrikes is {} strikes)
                    {
                        foreach(var strike in strikes.Strikes)
                        {
                            if(strike.Result.Hit && strike.Result.Damage is {TypeMultiplier:>0})
                                Add(BattleVisualKind.Impact,actor^1,8,current,move,true,strike.Number-1);
                            if(strike.TargetHpAfter!=strike.TargetHpBefore)
                            {
                                current=player?current with{OpponentHp=strike.TargetHpAfter}:current with{PlayerHp=strike.TargetHpAfter};
                                Add(BattleVisualKind.Hp,actor^1,20,current);
                            }
                            if(strike.ActorHpAfter!=strike.ActorHpBefore)
                            {
                                current=player?current with{PlayerHp=strike.ActorHpAfter}:current with{OpponentHp=strike.ActorHpAfter};
                                Add(BattleVisualKind.Hp,actor,20,current);
                            }
                            DamageMessages(strike.Result,actor,current);
                        }
                    }
                    else
                    {
                        if(move is (MoveId.Tackle or MoveId.Gust or MoveId.Bide or MoveId.Pursuit)&&action.Hit&&action.Damage is {TypeMultiplier:>0} tackled)
                            _pending.Enqueue(new(++_nextId,BattleVisualKind.HitFeedback,actor^1,SourceTacklePresentation.HitFeedbackTicks,current,current,move)
                            {MessageTag=tackled.TypeMultiplier>1?"SE_SUPER_EFFECTIVE":tackled.TypeMultiplier<1?"SE_NOT_EFFECTIVE":"SE_EFFECTIVE"});
                        else if(move != MoveId.Bounce && action.Hit && MoveCatalog.Get(move).Category!=MoveCategory.Status && action.Damage is {TypeMultiplier:>0})
                            Add(BattleVisualKind.Impact,actor^1,8,current,move);
                        if(action.Damage is {Damage:>0} damage)
                        {
                            ushort hp=player?current.OpponentHp:current.PlayerHp;
                            current=player?current with{OpponentHp=(ushort)Math.Max(0,(long)hp-damage.Damage)}
                                :current with{PlayerHp=(ushort)Math.Max(0,(long)hp-damage.Damage)};
                            Add(BattleVisualKind.Hp,actor^1,20,current);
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
                        Add(BattleVisualKind.Recovery, recipient, 24, current, move);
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
                        Add(BattleVisualKind.Status,self?actor:actor^1,20,current,move);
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
                    Add(BattleVisualKind.Status,actor,28,current,MoveId.ConfuseRay);
                    current=player?current with{PlayerHp=(ushort)Math.Max(0,current.PlayerHp-action.ConfusionDamage)}:current with{OpponentHp=(ushort)Math.Max(0,current.OpponentHp-action.ConfusionDamage)};
                    Add(BattleVisualKind.Hp,actor,20,current);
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
                    Add(BattleVisualKind.Hp, actor, 20, current);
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
                        Add(BattleVisualKind.Hp,heal.Actor,20,current);
                    }
                }
            }
            AddEndTurnAbilities(resolved.EndTurnAbilities106, ref current);
            if (resolved.AquaRingRecovery is { } recoveries)
            {
                foreach (var heal in recoveries)
                {
                    current = heal.Actor == 0 ? current with { PlayerHp = heal.HpBefore }
                        : current with { OpponentHp = heal.HpBefore };
                    Message("AquaRingRecovered",heal.Actor,current,"A veil of water restored "+Name(current,heal.Actor)+"'s HP!");
                    current = heal.Actor == 0 ? current with { PlayerHp = heal.HpAfter }
                        : current with { OpponentHp = heal.HpAfter };
                    Add(BattleVisualKind.Hp,heal.Actor,20,current);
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
                        Add(BattleVisualKind.Hp,effect.Actor,20,current);
                    }
                    Message("BindingDamage",effect.Actor,current,name+" is hurt by "+moveName+"!");
                    current = effect.Actor == 0 ? current with { PlayerHp = effect.HpAfter }
                        : current with { OpponentHp = effect.HpAfter };
                    Add(BattleVisualKind.Hp,effect.Actor,20,current);
                    if (effect.Item is { } berry)
                    {
                        Message("BindingHpItem",effect.Actor,current,name+" restored HP using its "+CampaignItemServices.Describe(berry.Item).Name+"!");
                        current = effect.Actor == 0 ? current with { PlayerHp = berry.HpAfter }
                            : current with { OpponentHp = berry.HpAfter };
                        Add(BattleVisualKind.Hp,effect.Actor,20,current);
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
            if(resolved.PlayerHp!=current.PlayerHp){current=current with{PlayerHp=resolved.PlayerHp};Add(BattleVisualKind.Hp,0,20,current);}
            if(resolved.OpponentHp!=current.OpponentHp){current=current with{OpponentHp=resolved.OpponentHp};Add(BattleVisualKind.Hp,1,20,current);}
            if(after is null && resolved.Status is BattleStatus.Lost or BattleStatus.Draw)
                current = current with { Outcome = "Lost" };
            if(resolved.PlayerHp==0)Faint(0);
            if(resolved.OpponentHp==0)Faint(1);
        }
        Experience(before,final,beforeParty,afterParty);
        if(deferredOpponent)
        {
            var entered=Participant(_pending.Last().After,final,1);
            Add(BattleVisualKind.SendOut,1,BattleEntranceTiming.SendOutTicks,Visual(entered));
            Message("TrainerSendOut",1,entered,SourceTrainerIntroduction.For(TrainerSymbol)?.SendOut(Name(entered,1))
                ?? "The foe sent out "+Name(entered,1)+"!");
        }
        if(_pending.Count==0&&after is not null)_shown=after;
        if(after is not null&&_pending.Count>0)
        {
            // Final authoritative snapshot restores status, HP/EXP, menu and
            // anchors after all intermediate presentation samples.
            var tail=_pending.Last();
            if(tail.RequiresConfirmation || tail.Kind is BattleVisualKind.Message or BattleVisualKind.Experience
                or BattleVisualKind.BounceCharge or BattleVisualKind.BounceStrike or BattleVisualKind.BideCharge)
                Add(BattleVisualKind.Settle,-1,1,after);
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
        if(!_sceneAdvancedForPlayback)AdvanceSceneClock(ticks);
        _sceneAdvancedForPlayback=false;
        while(ticks>0&&_pending.TryPeek(out var current))
        {
            if (current.RequiresConfirmation) break;
            if (current.WaitForKnockout is { } wait && _knockoutTails.FirstOrDefault(t => t.Reaction.Sequence == wait) is { } tail &&
                _sceneClock - tail.Epoch < tail.Reaction.WaitCompleteTick) break;
            if (current.Actor is 0 or 1 && current.Kind is BattleVisualKind.Move or BattleVisualKind.Recall
                or BattleVisualKind.SendOut or BattleVisualKind.Faint or BattleVisualKind.BideCharge or BattleVisualKind.BideRelease)
                _knockoutTails.RemoveAll(t => t.Reaction.Actor == current.Actor);
            int advance=Math.Min(ticks,current.Duration-_tick);_tick+=advance;ticks-=advance;
            if(current.Kind==BattleVisualKind.Hp)
            {
                int from=current.Actor==0?current.Before.PlayerHp:current.Before.OpponentHp,to=current.Actor==0?current.After.PlayerHp:current.After.OpponentHp;
                ushort hp=(ushort)(from+(to-from)*_tick/current.Duration);
                _shown=current.Actor==0?current.Before with{PlayerHp=hp}:current.Before with{OpponentHp=hp};
            }
            else if(current.Experience is {} experience && current.ReserveExperience is null)
                _shown=current.Before with{PlayerLevel=experience.Level,PlayerExperience=BattleExperiencePlayback.Sample(experience,_tick)};
            else _shown=current.Before;
            if(_tick<current.Duration)break;
            if(current.ShinyStartTick is {} shinyStart && current.Duration-shinyStart<SourceShinyPresentation.RenderEndFrame())
                _shinyTails.Add(new(current.Actor,_sceneClock-(current.Duration-shinyStart)));
            if (SourceKnockoutReaction.For(current) is { } reaction)
            {
                _knockoutTails.RemoveAll(t => t.Reaction.Actor == reaction.Actor);
                _knockoutTails.Add(new(reaction, _sceneClock - current.Duration));
            }
            if (PopupDetails(current) is { } popup && current.Duration < SourceAbilityPopup.DestroyTick)
                _abilityTails.Add(new(current.Id, current.Actor, popup.Name, popup.Ability, _sceneClock - current.Duration));
            _shown=current.After;_pending.Dequeue();_tick=0;CompletedEvents++;
            ObservePartySummaryPhase();
            if(current.Kind is BattleVisualKind.SendOut or BattleVisualKind.WildEntrance){if(current.Actor==0)_playerVisible=true;else _opponentVisible=true;}
            if(current.Kind is BattleVisualKind.Recall or BattleVisualKind.Faint){if(current.Actor==0)_playerVisible=false;else _opponentVisible=false;}
            if(current.CaptureAnimation is {Capture.Result.Success:true}) _opponentVisible=false;
        }
        if(!Busy)
        {
            if(_returning){_owner=null;_returning=false;_shown=null;}
            else _shown=_latest??_shown;
        }
    }
    public void CompleteForTest(){while(Busy){if(!ConfirmMessage())Advance(4096);}}
    public void Cancel(){_pending.Clear();_owner=null;_shown=null;_latest=null;_tick=0;_returning=false;_waterIntroEnabled=false;_waterIntroTick=null;_abilityTails.Clear();_shinyTails.Clear();_knockoutTails.Clear();_sceneAdvancedForPlayback=false;
        _trainerSummary=null;_summaryEpoch=_summaryPlayerExit=_summaryOpponentExit=null;}
}

public static class MoveVisualRules
{
    public static int Duration(MoveId move)=>move switch
    {
        MoveId.Surf => SourceSurfAttack.Duration,
        MoveId.Gust => SourceGustPresentation.Duration,
        MoveId.Pursuit => PursuitPresentation.Duration,
        MoveId.Absorb or MoveId.MegaDrain or MoveId.GigaDrain=>72,
        MoveId.ConfuseRay=>76,MoveId.Supersonic=>44,MoveId.FocusEnergy=>56,
        MoveId.WaterGun=>52,MoveId.Ember=>42,MoveId.Confusion=>44,MoveId.Recover=>42,
        MoveId.Growl or MoveId.StringShot or MoveId.SandAttack=>36,
        MoveId.QuickAttack=>22,MoveId.Scratch=>26,MoveId.Tackle=>SourceTacklePresentation.Duration,MoveId.Pound=>16,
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
