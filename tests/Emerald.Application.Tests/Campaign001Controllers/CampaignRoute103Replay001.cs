using Emerald.Core;
using Emerald.World;
using Emerald.Battle;
namespace Emerald.Application;
/// <summary>TEST ONLY: proposes ordinary movement/menu inputs. No domain writes, seed, actor or outcome injection.</summary>
public sealed class CampaignRoute103AcceptanceReplay002(PlayerAvatar avatar,int starter=2,bool resumeHealed=false,bool inspectOpeningSurface008=false)
{
    private readonly OpeningStoryAcceptanceReplay002 _opening=new(avatar,true,true,starter:starter);
    private bool _right,_needHeal,_healedForRival=resumeHealed;
    private int _targetLevel=9;
    private int _rested=-1;
    private readonly List<string> _openingEvents008=[];
    public IReadOnlyList<string> ObservedOpeningEvents008=>_openingEvents008.ToArray();
    public string Stage{get;private set;}="Opening";
    public bool Complete(TraversalSession s)=>s.WorldSnapshot.Flags.Contains("FLAG_DEFEATED_RIVAL_ROUTE103")&&s.Events?.IsActive==false&&s.SaveBlockedReason is null;
    internal void ObserveOpeningEvents008(TraversalSession s)
    {
        if(inspectOpeningSurface008&&s.Events?.Snapshot is {Dialogue:not null} observed&&observed.EventId is
            "Route103_EventScript_Boy" or "Route103_EventScript_RouteSign"&&
            !_openingEvents008.Contains(observed.EventId))_openingEvents008.Add(observed.EventId);
    }
    public StoryReplayDecision Decide(TraversalSession s,CampaignBattleSnapshot? trainer=null)
    {
        if(s.WorldSnapshot.Vars.GetValueOrDefault("VAR_BIRCH_LAB_STATE")<3&&!_opening.Complete(s))return _opening.Decide(s);
        var events=s.Events!;var state=s.Snapshot;bool won=s.WorldSnapshot.Flags.Contains("FLAG_DEFEATED_RIVAL_ROUTE103");
        ObserveOpeningEvents008(s);
        if(events.Choice is {} choice)return new(SourceAnswer:true,Stage:"Source yes/no");
        if(events.Nickname is not null)return new(CancelNickname:true);
        if(events.Snapshot.Dialogue is not null && !events.CanConfirmDialogue)return new();
        if(events.Snapshot.Dialogue is not null)return new(Confirm:true,Stage:"Source dialogue");
        if(trainer is {} rival)return new(BattleCommand:ControlTrainer(s,rival),Stage:"Real source rival battle");
        if(s.WildMenu is {} wild)
        {
            bool flee=_needHeal||s.Party.Active!.CurrentHp<=Math.Max(4,s.Party.Active.MaxHp/4)||s.Party.Active.Pokemon.Level>=_targetLevel;
            return new(BattleCommand:ControlWild(wild.Snapshot,flee),Stage:flee?"Ordinary wild escape":"Ordinary wild training");
        }
        if(s.RecoveryOwnsInput)
        {
            _healedForRival=false;
            _needHeal=false;
            if(s.Whiteout is {} recovery &&
                (!recovery.Owner.StartsWith("wild:",StringComparison.Ordinal)||state.Map.Contains("HOUSE",StringComparison.Ordinal)))
                _targetLevel=Math.Max(_targetLevel,s.Party.Active!.Pokemon.Level+1);
            return new(Stage:"Original whiteout");
        }
        if(events.IsActive&&events.TrainerBattles?.Phase==TrainerCampaignPhase098.Lost)return new(Stage:"Await trainer loss recovery");
        if(events.IsActive||events.RequiresNeutralInput||s.WildRequiresNeutralInput||state.Phase!="Idle"||s.WarpSnapshot.InputLocked||s.WarpSnapshot.RequiresNeutralInput||s.Lifecycle?.InputLocked==true)return new();
        if(won)return new(Stage:"Rival complete");
        if(state.Map=="MAP_OLDALE_TOWN_POKEMON_CENTER_1F")
            return OpeningAcceptanceReplay001.ToWarp(s,"MAP_OLDALE_TOWN") with {Stage="Leave the source healing center"};
        if(s.Party.Active!.CurrentHp<s.Party.Active.MaxHp/2||s.Party.Active.Moves.Where(m=>MoveCatalog.Get((MoveId)m.MoveId).Category!=MoveCategory.Status).All(m=>m.CurrentPp==0))_needHeal=true;
        if(s.Party.Active.Pokemon.Level>=_targetLevel&&!_healedForRival)_needHeal=true;
        if(_needHeal)
        {
            Stage="Return to original mother heal";int rested=s.WorldSnapshot.Vars.GetValueOrDefault("GAME_STAT_GAME_STAT_RESTED_AT_HOME");
            if(_rested<0)_rested=rested;
            if(rested>_rested&&s.Party.Active.CurrentHp==s.Party.Active.MaxHp)
            {_needHeal=false;_rested=rested;if(s.Party.Active.Pokemon.Level>=_targetLevel)_healedForRival=true;}
            else return GoHeal(s);
        }
        bool ready=s.Party.Active.Pokemon.Level>=_targetLevel&&_healedForRival;Stage=ready?"Source connections to Route103 rival":"Legal wild training";
        if(state.Map.EndsWith("HOUSE_1F",StringComparison.Ordinal))return new(StoryReplay066.Toward(s,avatar==PlayerAvatar.Brendan?8:2,8),Stage:Stage);
        if(state.Map=="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")return new(StoryReplay066.Toward(s,6,12),Stage:Stage);
        if(state.Map=="MAP_LITTLEROOT_TOWN")return new(state.Y==0&&state.X==11?Facing.Up:StoryReplay066.Toward(s,11,0),Stage:Stage);
        if(state.Map=="MAP_ROUTE101")
        {
            if(ready)return new(state.Y==0&&state.X==10?Facing.Up:StoryReplay066.Toward(s,10,0),Stage:Stage);
            if(state.X==(_right?15:14)&&state.Y==12)_right=!_right;
            return new(StoryReplay066.Toward(s,_right?15:14,12),Stage:Stage);
        }
        if(state.Map=="MAP_OLDALE_TOWN")
            return ready?new(state.Y==0&&state.X==10?Facing.Up:StoryReplay066.Toward(s,10,0),Stage:Stage):
                new(state.Y==19&&state.X==10?Facing.Down:StoryReplay066.Toward(s,10,19),Stage:Stage);
        if(state.Map=="MAP_ROUTE103")
        {
            if(inspectOpeningSurface008&&!_openingEvents008.Contains("Route103_EventScript_Boy"))
                return OpeningAcceptanceReplay001.ToActor(s,"Route103_EventScript_Boy");
            if(inspectOpeningSurface008&&!_openingEvents008.Contains("Route103_EventScript_RouteSign"))
                return OpeningAcceptanceReplay001.At(s,11,10,Facing.Up);
            if(state.X!=10||state.Y!=4)return new(StoryReplay066.Toward(s,10,4),Stage:Stage);
            return state.Facing==Facing.Up?new(Interact:true,Stage:"Original rival interaction"):new(Facing.Up,Stage:Stage);
        }
        throw new NotSupportedException("Unexpected continuation map "+state.Map);
    }
    private StoryReplayDecision GoHeal(TraversalSession s)
    {
        var p=s.Snapshot;bool male=avatar==PlayerAvatar.Brendan;string home="MAP_LITTLEROOT_TOWN_"+(male?"BRENDANS":"MAYS")+"_HOUSE_1F";
        if(p.Map=="MAP_ROUTE103")return new(p.Y==21&&p.X==10?Facing.Down:StoryReplay066.Toward(s,10,21));
        if(p.Map=="MAP_OLDALE_TOWN")return new(p.Y==19&&p.X==10?Facing.Down:StoryReplay066.Toward(s,10,19));
        if(p.Map=="MAP_ROUTE101")return new(p.Y==19&&p.X==10?Facing.Down:StoryReplay066.Toward(s,10,19));
        if(p.Map=="MAP_LITTLEROOT_TOWN")return new(StoryReplay066.Toward(s,male?5:14,8));
        if(p.Map=="MAP_LITTLEROOT_TOWN_PROFESSOR_BIRCHS_LAB")return new(StoryReplay066.Toward(s,6,12));
        if(p.Map==home)
        {
            var mom=s.Actors.Single(a=>a.LocalId=="LOCALID_PLAYERS_HOUSE_1F_MOM");
            foreach(var dir in new[]{Facing.Up,Facing.Left,Facing.Right,Facing.Down})
            {
                int x=mom.X+(dir==Facing.Left?1:dir==Facing.Right?-1:0),y=mom.Y+(dir==Facing.Up?1:dir==Facing.Down?-1:0);
                if(s.EffectiveCell(x,y) is not{Collision:0})continue;
                if(p.X==x&&p.Y==y)return p.Facing==dir?new(Interact:true):new(dir);
                try{return new(StoryReplay066.Toward(s,x,y));}catch(InvalidOperationException){}
            }
            throw new InvalidOperationException("No legal approach to original mother.");
        }
        throw new NotSupportedException("Unexpected recovery map "+p.Map);
    }
    private static CampaignBattleCommand ControlWild(CampaignBattleSnapshot v,bool flee)
    {
        if(v.Phase=="Actions"&&flee&&v.ActionSelection!=3)return v.ActionSelection<2?CampaignBattleCommand.Down:CampaignBattleCommand.Right;
        if(v.Phase=="Learn"&&v.ChoiceSelection!=1)return CampaignBattleCommand.Right;
        return Fight(v);
    }
    private static CampaignBattleCommand ControlTrainer(TraversalSession session,CampaignBattleSnapshot view)
    {
        // Directed controls only: use legally acquired medicine through the
        // same BAG/USE/party-target menu as the player. No turn or RNG injection.
        if(view.Phase=="Actions")
        {
            int action=view.PlayerHp<=view.PlayerMaxHp/2&&session.GameState.Inventory.Count(ItemId.Potion)>0?1:0;
            if(view.ActionSelection!=action)return BattleMenuGrid001.Toward(view.ActionSelection,action);
        }
        if(view.Phase=="Bag"&&view.Bag005 is {} bag)
        {
            if(bag.Pocket!=0)return CampaignBattleCommand.Left;
            if(bag.Page=="BattleBagAction")return CampaignBattleCommand.Confirm;
            int index=Array.FindIndex(bag.Items.ToArray(),item=>item.Id==ItemId.Potion);
            if(index<0)return CampaignBattleCommand.Cancel;
            if(bag.BagSelection!=index)return bag.BagSelection<index?CampaignBattleCommand.Down:CampaignBattleCommand.Up;
        }
        if(view.Phase=="ItemTarget"&&view.ItemTargetSlot005!=session.Party.ActiveSlot)return CampaignBattleCommand.Down;
        return Fight(view);
    }
    private static CampaignBattleCommand Fight(CampaignBattleSnapshot v)
    {
        if(v.Phase=="Moves")
        {
            var desired=v.Moves.Select((m,i)=>(m,i)).Where(x=>x.m.Pp>0&&MoveCatalog.Get(x.m.Id).Category!=MoveCategory.Status).OrderByDescending(x=>MoveCatalog.Get(x.m.Id).Power*(x.m.Id is MoveId.WaterGun or MoveId.Ember or MoveId.Leafage?1.5:1)*(v.Opponent is {} opponent?TypeEffectiveness.Multiplier(MoveCatalog.Get(x.m.Id).Type,SpeciesCatalog.Get(opponent).Types):1)).FirstOrDefault();
            if(v.MoveSelection!=desired.i)return BattleMenuGrid001.Toward(v.MoveSelection,desired.i);
        }
        if(v.Phase=="Learn"&&v.ChoiceSelection!=1)return CampaignBattleCommand.Right;
        return CampaignBattleCommand.Confirm;
    }
}
