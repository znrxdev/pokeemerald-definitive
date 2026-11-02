using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Application;

public enum BattleTransition003 { Slice,WhiteBars,PokeballsTrail,AngledWipes }
public static class BattleTransitionRules003
{
    // Source battle_setup.c outdoor single comparison: strict lower, not <=.
    public static BattleTransition003 Select(bool trainer,byte playerLevel,byte enemyLevel)
        =>trainer?enemyLevel<playerLevel?BattleTransition003.PokeballsTrail:BattleTransition003.AngledWipes
            :enemyLevel<playerLevel?BattleTransition003.Slice:BattleTransition003.WhiteBars;
}
public enum BattleVisualKind003 { Transition,TrainerEntrance,SendOut,Recall,Move,Impact,Hp,Status,Recovery,Faint,Outcome,Return }
public enum BattleSoundAvailability003 { NotAvailable }
public sealed record BattleSoundCue003(string Cue, BattleSoundAvailability003 Availability);
public sealed record BattleVisualEvent003(long Id,BattleVisualKind003 Kind,int Actor,int Duration,
    CampaignBattleSnapshot Before,CampaignBattleSnapshot After,MoveId? Move=null,bool Hit=true,int ImpactIndex=0)
{
    // A cue shares the visual event boundary. No verified audio is shipped by
    // this increment, so consumers must not claim native audiovisual parity.
    public BattleSoundCue003 Sound => new(
        Move is { } move ? $"move:{move}:{Kind}" : $"battle:{Kind}",
        BattleSoundAvailability003.NotAvailable);
}
public sealed record BattleVisualSample003(CampaignBattleSnapshot? Snapshot,BattleVisualEvent003? Event,int Tick,bool Busy,BattleTransition003 Transition,string? TrainerSymbol,int PlayerGender,bool PlayerVisible=true,bool OpponentVisible=true);

/// <summary>Ephemeral Application presentation sequence. It consumes confirmed
/// results, never runs rules or owns party/RNG, and has no save-facing state.</summary>
public sealed class BattleVisualPlayback003
{
    private readonly Queue<BattleVisualEvent003> _pending=[];
    private string? _owner;private bool _returning;private long _nextId;
    private CampaignBattleSnapshot? _shown,_latest;private int _tick;
    private bool _playerVisible,_opponentVisible;
    public bool Busy=>_pending.Count>0;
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
            if(view is not null&&clip is not null)view=view with{Message=clip.After.Message,Phase="Message",Choices=null};
            return new(view,clip,_tick,Busy,Transition,TrainerSymbol,PlayerGender,_playerVisible,_opponentVisible);
        }
    }
    private static CampaignBattleSnapshot Visual(CampaignBattleSnapshot s,string? message=null)=>s with{Phase="Message",Choices=null,Message=message??s.Message};
    private void Add(BattleVisualKind003 kind,int actor,int duration,CampaignBattleSnapshot after,MoveId? move=null,bool hit=true,int impact=0)
    {
        var before=_pending.Count==0?_shown!:_pending.Last().After;
        _pending.Enqueue(new(++_nextId,kind,actor,duration,before,after,move,hit,impact));
    }
    public void Observe(CampaignBattleSnapshot? raw,bool trainer,string? trainerSymbol=null,int playerGender=0)
    {
        _latest=raw;
        if(raw?.Player is not null&&raw.Opponent is not null&&_owner is null)
        {
            _owner=raw.ExecutionId;_returning=false;TrainerSymbol=trainerSymbol;PlayerGender=playerGender;
            _playerVisible=_opponentVisible=false;
            Transition=BattleTransitionRules003.Select(trainer,raw.PlayerLevel,raw.OpponentLevel);
            _shown=Visual(raw);
            int transitionTicks=Transition switch{BattleTransition003.Slice=>85,BattleTransition003.PokeballsTrail=>146,BattleTransition003.WhiteBars=>105,_=>100};
            Add(BattleVisualKind003.Transition,-1,transitionTicks,Visual(raw));
            if(trainer)Add(BattleVisualKind003.TrainerEntrance,1,42,Visual(raw,"A TRAINER challenges you!"));
            Add(BattleVisualKind003.SendOut,1,49,Visual(raw,trainer?"The foe sent out a POKéMON!":"A wild POKéMON appeared!"));
            Add(BattleVisualKind003.SendOut,0,49,Visual(raw,"Go! "+raw.PlayerName));return;
        }
        if(raw is null&&_owner is not null&&!_returning)
        {
            _returning=true;
            var last=_pending.Count>0?_pending.Last().After:_shown;
            if(last is not null){Add(BattleVisualKind003.Outcome,-1,25,Visual(last,"The battle has ended."));Add(BattleVisualKind003.Return,-1,24,last);}
        }
        if(!Busy&&!_returning)_shown=raw;
    }
    /// <summary>Called once by the command boundary after acceptance. Rejected
    /// commands and snapshot refreshes do not enqueue a move or a withdrawal.</summary>
    public void Commit(CampaignBattleSnapshot before,CampaignBattleSnapshot? after,TurnResult? turn)
    {
        if(Busy)throw new InvalidOperationException("The presentation still owns the command boundary.");
        _shown=Visual(before);_latest=after;
        var final=after??before with{PlayerHp=turn?.PlayerHp??before.PlayerHp,OpponentHp=turn?.OpponentHp??before.OpponentHp};
        bool playerChanged=after is not null&&before.PlayerIdentity003!=after.PlayerIdentity003;
        bool opponentChanged=after is not null&&before.OpponentIdentity003!=after.OpponentIdentity003;
        bool deferredOpponent=opponentChanged&&turn?.Status is BattleStatus.Won or BattleStatus.Draw;
        if(playerChanged)
        {
            if(before.PlayerHp>0)Add(BattleVisualKind003.Recall,0,24,Visual(before));
            var entered=Visual(before with{Player=final.Player,PlayerIdentity003=final.PlayerIdentity003,PlayerHp=final.PlayerEntryHp003??final.PlayerHp,PlayerMaxHp=final.PlayerMaxHp,PlayerLevel=final.PlayerLevel,PlayerName=final.PlayerName,PlayerStatus=final.PlayerStatus,PlayerExperience=final.PlayerExperience,PlayerGender=final.PlayerGender});
            Add(BattleVisualKind003.SendOut,0,49,entered);
        }
        if(opponentChanged&&!deferredOpponent)
        {
            if(before.OpponentHp>0)Add(BattleVisualKind003.Recall,1,24,Visual(before));
            Add(BattleVisualKind003.SendOut,1,49,Visual(final));
        }
        var current=_pending.Count>0?_pending.Last().After:_shown!;
        if(turn is{} resolved)
        {
            foreach(bool player in resolved.PlayerActionOrder003??new[]{true,false})
            {
                var action=player?resolved.Player:resolved.Opponent;int actor=player?0:1;
                if(action.Executed&&action.Move is{} move)
                {
                    string name=(player?current.PlayerName:current.OpponentName)??(player?current.Player:current.Opponent)?.ToString()??"POKéMON";
                    current=Visual(current,name+" used "+MoveCatalog.Get(move).Name+"!");
                    Add(BattleVisualKind003.Move,actor,MoveVisualRules003.Duration(move),current,move,action.Hit);
                    int hits=Math.Max(1,action.FixedStrikes?.Strikes.Count??1);
                    if(action.Hit&&MoveCatalog.Get(move).Category!=MoveCategory.Status)for(int i=0;i<hits;i++)Add(BattleVisualKind003.Impact,actor^1,8,current,move,true,i);
                    uint damage=action.FixedStrikes is{} strikes?(uint)strikes.HpDamage:action.Damage?.Damage??0;
                    if(damage>0)
                    {
                        ushort hp=player?current.OpponentHp:current.PlayerHp;
                        var changed=player?current with{OpponentHp=(ushort)Math.Max(0,(long)hp-damage)}:current with{PlayerHp=(ushort)Math.Max(0,(long)hp-damage)};
                        Add(BattleVisualKind003.Hp,actor^1,20,changed);current=changed;
                    }
                    if(action.DrainHealHp>0||action.Recovery is{Restored:>0})
                    {
                        ushort heal=action.DrainHealHp>0?action.DrainHealHp:action.Recovery!.Restored;
                        current=player?current with{PlayerHp=(ushort)Math.Min(current.PlayerMaxHp,current.PlayerHp+heal)}:current with{OpponentHp=(ushort)Math.Min(current.OpponentMaxHp,current.OpponentHp+heal)};
                        Add(BattleVisualKind003.Recovery,actor,24,current,move);
                    }
                    if(action.StatusEffect is{Applied:true}||action.SecondaryEffects?.Any(s=>s.Applied)==true)
                    {
                        bool self=BattleSourceRules.Target(move) is "TARGET_USER" or "TARGET_USER_AND_ALLY";
                        Add(BattleVisualKind003.Status,self?actor:actor^1,20,current,move);
                    }
                }
                else if(action.PreventedByConfusion)
                {
                    Add(BattleVisualKind003.Status,actor,28,current,MoveId.ConfuseRay);
                    current=player?current with{PlayerHp=(ushort)Math.Max(0,current.PlayerHp-action.ConfusionDamage)}:current with{OpponentHp=(ushort)Math.Max(0,current.OpponentHp-action.ConfusionDamage)};
                    Add(BattleVisualKind003.Hp,actor,20,current);
                }
            }
            // Residual/recoil and other confirmed phases settle to the actual
            // result. They are never recalculated by this presentation owner.
            if(resolved.PlayerHp!=current.PlayerHp){current=current with{PlayerHp=resolved.PlayerHp};Add(BattleVisualKind003.Hp,0,20,current);}
            if(resolved.OpponentHp!=current.OpponentHp){current=current with{OpponentHp=resolved.OpponentHp};Add(BattleVisualKind003.Hp,1,20,current);}
            if(resolved.PlayerHp==0)Add(BattleVisualKind003.Faint,0,32,current);
            if(resolved.OpponentHp==0)Add(BattleVisualKind003.Faint,1,32,current);
        }
        if(deferredOpponent)Add(BattleVisualKind003.SendOut,1,49,Visual(final));
        if(_pending.Count==0&&after is not null)_shown=after;
        if(after is not null&&_pending.Count>0)
        {
            // Final authoritative snapshot restores status, HP/EXP, menu and
            // anchors after all intermediate presentation samples.
            var tail=_pending.Last();var all=_pending.ToArray();_pending.Clear();
            foreach(var item in all)_pending.Enqueue(item.Id==tail.Id?item with{After=after}:item);
        }
        if(after is null)Observe(null,TrainerSymbol is not null);
    }
    public void Advance(int ticks=1)
    {
        if(ticks<0)throw new ArgumentOutOfRangeException(nameof(ticks));
        while(ticks>0&&_pending.TryPeek(out var current))
        {
            int advance=Math.Min(ticks,current.Duration-_tick);_tick+=advance;ticks-=advance;
            if(current.Kind==BattleVisualKind003.Hp)
            {
                int from=current.Actor==0?current.Before.PlayerHp:current.Before.OpponentHp,to=current.Actor==0?current.After.PlayerHp:current.After.OpponentHp;
                ushort hp=(ushort)(from+(to-from)*_tick/current.Duration);
                _shown=current.Actor==0?current.Before with{PlayerHp=hp}:current.Before with{OpponentHp=hp};
            }
            else _shown=current.Before;
            if(_tick<current.Duration)break;
            _shown=current.After;_pending.Dequeue();_tick=0;CompletedEvents++;
            if(current.Kind==BattleVisualKind003.SendOut){if(current.Actor==0)_playerVisible=true;else _opponentVisible=true;}
            if(current.Kind is BattleVisualKind003.Recall or BattleVisualKind003.Faint){if(current.Actor==0)_playerVisible=false;else _opponentVisible=false;}
        }
        if(!Busy)
        {
            if(_returning){_owner=null;_returning=false;_shown=null;}
            else _shown=_latest??_shown;
        }
    }
    public void CompleteForTest(){while(Busy)Advance(4096);}
    public void Cancel(){_pending.Clear();_owner=null;_shown=null;_latest=null;_tick=0;_returning=false;}
}

public static class MoveVisualRules003
{
    public static int Duration(MoveId move)=>move switch
    {
        MoveId.Absorb or MoveId.MegaDrain or MoveId.GigaDrain=>72,
        MoveId.ConfuseRay=>76,MoveId.Supersonic=>44,MoveId.FocusEnergy=>56,
        MoveId.WaterGun=>52,MoveId.Ember=>42,MoveId.Confusion=>44,MoveId.Recover=>42,
        MoveId.Growl or MoveId.StringShot or MoveId.SandAttack=>36,
        MoveId.QuickAttack=>22,MoveId.Scratch=>26,MoveId.Tackle=>24,MoveId.Pound=>16,
        _=>28
    };
    public static string Family(MoveId move)=>move switch
    {
        MoveId.Tackle or MoveId.Pound or MoveId.Scratch or MoveId.QuickAttack or MoveId.Peck or MoveId.Bite=>"Contact",
        MoveId.Absorb or MoveId.MegaDrain or MoveId.GigaDrain=>"Drain",
        MoveId.WaterGun=>"WaterProjectile",MoveId.Ember=>"FireProjectile",
        MoveId.ConfuseRay=>"ConfuseRay",MoveId.Supersonic=>"SoundRings",MoveId.Confusion=>"Psychic",
        MoveId.FocusEnergy=>"Focus",MoveId.Growl=>"Sound",
        MoveId.Recover=>"Recovery",
        MoveId.SandAttack=>"Sand",MoveId.StringShot=>"String",
        MoveId.Howl or MoveId.Leer or MoveId.Withdraw or MoveId.Harden=>"Stat",
        _=>"VisibleFallback"
    };
}
