using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Application;

/// <summary>Presentation commands for the existing trainer session. No combat, reward or RNG rules live here.</summary>
public sealed class TrainerBattleMenu098(WorldEventSession events)
{
    private string? _owner;
    private string _phase="Actions",_message="";
    private int _action,_move,_selection;
    private long _revision;
    private ItemId _item;
    private int _itemTarget;
    private ItemId[] Bag=>events.TrainerBattles?.Inventory?.Snapshot().Where(p=>p.Value>0).OrderBy(p=>p.Key).Select(p=>p.Key).ToArray()??[];
    private int[] ItemTargets=>Enumerable.Range(0,PartyState.MaxPartySize).Where(slot=>events.TrainerBattles!.Party.Slots[slot] is not null).ToArray();
    public CampaignBattleSnapshot? Snapshot
    {
        get
        {
            if(!events.IsActive||events.TrainerBattles is not{Phase:TrainerCampaignPhase098.Active,ActiveSession:{} session} campaign)return null;
            string owner=events.Snapshot.ExecutionId!;
            if(_owner!=owner){_owner=owner;_phase="Actions";_action=_move=0;_revision++;}
            var battle=session.Battle;
            if(session.Phase==TrainerBattlePhase.AwaitingProgression){_phase="ProgressionGap";_message=session.ProgressionGap??"Trainer progression is blocked.";}
            var moves=battle.PlayerActionMoves.Select(id=>new CampaignMoveView(id,MoveCatalog.Get(id).Name,id==MoveId.Struggle?(byte)1:battle.PlayerPp[id],id==MoveId.Struggle?(byte)1:campaign.Party.Active!.Moves.First(m=>m.MoveId==(int)id).MaxPp){Type=MoveCatalog.Get(id).Type}).ToArray();
            if(session.Phase is TrainerBattlePhase.AwaitingForcedPlayerSwitch or TrainerBattlePhase.AwaitingSimultaneousReplacement && _phase!="Forced"){_phase="Forced";_selection=0;}
            if(session.Phase==TrainerBattlePhase.AwaitingMoveLearning&&_phase is not("Learn" or "Replace")){_phase="Learn";_selection=0;}
            string[] choices=_phase switch
            {
                "Party" or "Forced"=>campaign.Party.UsableSlots(includeActive:false).Select(slot=>$"{campaign.Party.Slots[slot]!.Pokemon.Species} {campaign.Party.Slots[slot]!.CurrentHp}/{campaign.Party.Slots[slot]!.MaxHp}").ToArray(),
                "Learn"=>["Learn move","Decline"],
                "Replace"=>LearningMember(session).Moves.Select(m=>MoveCatalog.Get((MoveId)m.MoveId).Name).ToArray(),
                "Bag"=>Bag.Select(item=>$"{(ItemCatalog.TryGet((ushort)item,out var metadata)?metadata.Name:item.ToString())} x{campaign.Inventory!.Count(item)}").ToArray(),
                "ItemTarget"=>ItemTargets.Select(slot=>$"{campaign.Party.Slots[slot]!.Pokemon.Species} {campaign.Party.Slots[slot]!.CurrentHp}/{campaign.Party.Slots[slot]!.MaxHp}").ToArray(),
                "PpMove"=>campaign.Party.Slots[_itemTarget]!.Moves.Select(m=>$"{MoveCatalog.Get((MoveId)m.MoveId).Name} {m.CurrentPp}/{m.MaxPp}").ToArray(),
                _=>[]
            };
            return new(owner,_revision,_phase,0,true,_action,_move,_message,
                battle.Player.Species,battle.Opponent.Species,battle.Player.Level,battle.Opponent.Level,battle.PlayerHp,battle.Player.CalculateStats().Hp,battle.OpponentHp,battle.Opponent.CalculateStats().Hp,moves,session.Phase.ToString(),campaign.RandomState,choices.Length==0?null:choices.Skip(_selection/4*4).Take(4).ToArray(),_selection%4)
            {
                PlayerIdentity003=campaign.Party.Active!.Personality,OpponentIdentity003=session.TrainerParty.Active!.Personality,
                PlayerName=campaign.Party.Active!.Nickname??SpeciesCatalog.Get(battle.Player.Species).Name,
                OpponentName=session.TrainerParty.Active!.Nickname??SpeciesCatalog.Get(battle.Opponent.Species).Name,
                PlayerStatus=battle.PlayerPersistentStatus.Condition,OpponentStatus=battle.OpponentPersistentStatus.Condition,
                PlayerExperience=BattleExperienceView001.From(campaign.Party.Active!.Pokemon),
                PlayerGender=BattleCardData001.Gender(campaign.Party.Active!.Personality,SpeciesCatalog.Get(battle.Player.Species).GenderRatio),
                OpponentGender=BattleCardData001.Gender(session.TrainerParty.Active!.Personality,SpeciesCatalog.Get(battle.Opponent.Species).GenderRatio)
            };
        }
    }
    public bool Handle(string owner,long revision,CampaignBattleCommand command)
    {
        var snapshot=Snapshot;
        if(snapshot is null||snapshot.ExecutionId!=owner||snapshot.Revision!=revision||snapshot.Phase=="ProgressionGap")return false;
        var campaign=events.TrainerBattles!;var battle=campaign.ActiveSession!.Battle;
        if(_phase=="Actions")
        {
            if(command is CampaignBattleCommand.Left or CampaignBattleCommand.Right)_action^=1;
            if(command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)_action^=2;
            if(command==CampaignBattleCommand.Confirm)
            {
                if(_action==0){_phase="Moves";_move=0;}
                else if(_action==1&&Bag.Length>0){_phase="Bag";_selection=0;}
                else if(_action==2&&campaign.Party.UsableSlots(includeActive:false).Count>0){_phase="Party";_selection=0;}
                else{_phase="Message";_message=_action==3?"No running from a TRAINER battle!":_action==1?"Your BAG is empty.":"No other POKéMON can battle.";}
            }
        }
        else if(_phase=="Moves")
        {
            int count=snapshot.Moves.Count;
            if(command is CampaignBattleCommand.Left or CampaignBattleCommand.Up)_move=(_move+count-1)%count;
            if(command is CampaignBattleCommand.Right or CampaignBattleCommand.Down)_move=(_move+1)%count;
            if(command==CampaignBattleCommand.Cancel)_phase="Actions";
            if(command==CampaignBattleCommand.Confirm)
            {
                var id=snapshot.Moves[_move].Id;
                if(id!=MoveId.Struggle&&!battle.CanSelectMove(id,true))return false;
                events.SubmitTrainerMove098(owner,id);_phase="Message";_message="The turn has resolved.";_move=0;
            }
        }
        else if(_phase is "Bag" or "ItemTarget" or "PpMove")
        {
            int count=_phase=="Bag"?Bag.Length:_phase=="ItemTarget"?ItemTargets.Length:campaign.Party.Slots[_itemTarget]!.Moves.Count;
            if(command==CampaignBattleCommand.Cancel){_phase=_phase=="PpMove"?"ItemTarget":_phase=="ItemTarget"?"Bag":"Actions";_selection=0;}
            else if(count>0)
            {
                int delta=command switch{CampaignBattleCommand.Left=>-1,CampaignBattleCommand.Right=>1,CampaignBattleCommand.Up=>-2,CampaignBattleCommand.Down=>2,_=>0};
                _selection=(_selection+delta+count)%count;
                if(command==CampaignBattleCommand.Confirm)
                {
                    if(_phase=="Bag")
                    {
                        _item=Bag[_selection];_selection=0;
                        if(_item is ItemId.PokeBall or ItemId.GreatBall or ItemId.UltraBall or ItemId.MasterBall){_phase="Message";_message="Cannot catch a TRAINER's POKéMON!";}
                        else _phase="ItemTarget";
                    }
                    else if(_phase=="ItemTarget")
                    {
                        _itemTarget=ItemTargets[_selection];_selection=0;
                        if(BattleItemEffects.NeedsMoveTarget(_item))_phase="PpMove";else ApplyItem(owner);
                    }
                    else ApplyItem(owner,_selection);
                }
            }
        }
        else if(_phase is "Party" or "Forced" or "Learn" or "Replace")
        {
            var session=campaign.ActiveSession!;
            int[] slots=campaign.Party.UsableSlots(includeActive:false).ToArray();
            int count=_phase is "Party" or "Forced"?slots.Length:_phase=="Learn"?2:LearningMember(session).Moves.Count;
            if(command==CampaignBattleCommand.Cancel)
            {
                if(_phase=="Forced")return false;
                if(_phase=="Learn")ApplyLearning(owner,decline:true);
                else{_phase=_phase=="Replace"?"Learn":"Actions";_selection=0;}
            }
            else if(count>0)
            {
                int delta=command switch{CampaignBattleCommand.Left=>-1,CampaignBattleCommand.Right=>1,CampaignBattleCommand.Up=>-2,CampaignBattleCommand.Down=>2,_=>0};
                _selection=(_selection+delta+count)%count;
                if(command==CampaignBattleCommand.Confirm)
                {
                    if(_phase is "Party" or "Forced")
                    {
                        bool switched=events.SwitchTrainerPlayer098(owner,slots[_selection],forced:_phase=="Forced");_phase="Message";_message=switched?"The party change has resolved.":"The party change was rejected.";
                    }
                    else if(_phase=="Replace")ApplyLearning(owner,replacement:_selection);
                    else if(_selection==1)ApplyLearning(owner,decline:true);
                    else if(LearningMember(session).Moves.Count>=4){_phase="Replace";_selection=0;}
                    else ApplyLearning(owner);
                }
            }
        }
        else if(command==CampaignBattleCommand.Confirm)_phase="Actions";
        else return false;
        _revision++;return true;
    }
    private static int? InactiveLearner(TrainerBattleSession session)
        =>session.Battle.MoveLearning is{Status:not MoveLearningStatus.Completed and not MoveLearningStatus.Cancelled}?null:session.PendingInactiveMoveLearning.Keys.Order().First();
    private static PartyPokemon LearningMember(TrainerBattleSession session)=>session.PlayerParty.Slots[InactiveLearner(session)??session.PlayerActiveSlot]!;
    private void ApplyLearning(string owner,int? replacement=null,bool decline=false)
    {
        var campaign=events.TrainerBattles!;events.ResolveTrainerLearning098(owner,InactiveLearner(campaign.ActiveSession!),replacement,decline);_phase="Actions";_selection=0;
    }
    private void ApplyItem(string owner,int moveSlot=-1)
    {
        var result=events.SubmitTrainerItem103(owner,_item,_itemTarget,moveSlot);
        _phase="Message";_message=result.Reason;_selection=0;
    }
}
