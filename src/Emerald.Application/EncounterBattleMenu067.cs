using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Application;

/// <summary>Keyboard/menu state only. Transactions and every battle rule remain in the shared session/domain.</summary>
public sealed class EncounterBattleMenu067(EncounterBattleSession067 battle)
{
    private string _phase="Actions",_message=$"Wild {battle.Battle.Opponent.Species} appeared!";
    private int _selection,_action,_move;
    private ItemId _item;
    private int _targetSlot;
    private long _revision,_battleRevision=battle.Revision;
    private readonly List<EncounterActionResult> _results=[];
    public bool ReturnRequested {get;private set;}
    public string? Diagnostic {get;private set;}
    public string Phase=>_phase;
    public IReadOnlyList<EncounterActionResult> Results=>_results.AsReadOnly();
    private ItemId[] Bag=>battle.Inventory.Snapshot().Where(pair=>pair.Value>0).OrderBy(pair=>pair.Key).Select(pair=>pair.Key).ToArray();
    private int[] PartySlots=>Enumerable.Range(0,PartyState.MaxPartySize).Where(slot=>battle.Party.Slots[slot] is not null).ToArray();
    private static string ItemName(ItemId id)=>ItemCatalog.TryGet((ushort)id,out var data)?data.Name:System.Text.RegularExpressions.Regex.Replace(id.ToString(),"([a-z])([A-Z])","$1 $2");
    private string[] Labels=>_phase switch
    {
        "Bag"=>Bag.Select(item=>$"{ItemName(item)} x{battle.Inventory.Count(item)}").ToArray(),
        "Party" or "Target" or "Forced" or "BoxParty"=>PartySlots.Select(slot=>$"{battle.Party.Slots[slot]!.Pokemon.Species} {battle.Party.Slots[slot]!.CurrentHp}/{battle.Party.Slots[slot]!.MaxHp}").ToArray(),
        "Placement"=>["Add to party","Send to PC"],
        "Learn"=>["Learn move","Decline"],
        "Replace"=>battle.Party.Slots[battle.PendingLearnerSlot!.Value]!.Moves.Select(move=>MoveCatalog.Get((MoveId)move.MoveId).Name).ToArray(),
        "PpMove"=>battle.Party.Slots[_targetSlot]!.Moves.Select(move=>$"{MoveCatalog.Get((MoveId)move.MoveId).Name} {move.CurrentPp}/{move.MaxPp}").ToArray(),
        _=>[]
    };
    public CampaignBattleSnapshot Snapshot
    {
        get
        {
            var state=battle.Battle;var labels=Labels;
            var moves=battle.Session.Phase==PartyBattlePhase.Captured?[]:state.PlayerActionMoves.Select(id=>new CampaignMoveView(id,MoveCatalog.Get(id).Name,id==MoveId.Struggle?(byte)1:state.PlayerPp[id],
                id==MoveId.Struggle?(byte)1:battle.Party.Active!.Moves.First(move=>move.MoveId==(int)id).MaxPp){Type=MoveCatalog.Get(id).Type}).ToArray();
            string message=_phase=="Placement"?"Add the caught POKéMON to your party?":_phase=="BoxParty"?"Choose a POKéMON to send to the PC.":_phase=="Result"?battle.ProgressionGap is null?battle.Outcome switch{EncounterOutcome.Won=>"You won the battle!",EncounterOutcome.Captured=>battle.CapturedBoxSlot is{} box?$"The POKéMON was sent to Box {box.Box+1}!":"The POKéMON joined your party!",EncounterOutcome.Escaped=>"Got away safely!",EncounterOutcome.Lost=>"You are out of usable POKéMON!",_=>"The battle has ended."}:"Battle progression is pending.":_message;
            return new(battle.Id,_revision,_phase,0,true,_action,_move,message,state.Player.Species,state.Opponent.Species,state.Player.Level,state.Opponent.Level,state.PlayerHp,state.Player.CalculateStats().Hp,state.OpponentHp,state.Opponent.CalculateStats().Hp,moves,battle.Outcome.ToString(),battle.RandomState,
                labels.Length==0?null:labels.Skip(_selection/4*4).Take(4).ToArray(),_selection%4)
            {
                PlayerIdentity003=battle.Party.Active!.Personality,OpponentIdentity003=battle.OpponentPersonality,
                PlayerName=battle.Party.Active!.Nickname??SpeciesCatalog.Get(state.Player.Species).Name,
                OpponentName=SpeciesCatalog.Get(state.Opponent.Species).Name,
                PlayerExperience=BattleExperienceView001.From(battle.Party.Active.Pokemon),
                PlayerStatus=state.PlayerPersistentStatus.Condition,OpponentStatus=state.OpponentPersistentStatus.Condition,
                PlayerGender=BattleCardData001.Gender(battle.Party.Active.Personality,SpeciesCatalog.Get(state.Player.Species).GenderRatio),
                OpponentGender=BattleCardData001.Gender(battle.OpponentPersonality,SpeciesCatalog.Get(state.Opponent.Species).GenderRatio)
            };
        }
    }
    public bool Handle(string owner,long revision,CampaignBattleCommand command)
    {
        if(owner!=battle.Id||revision!=_revision||battle.Revision!=_battleRevision||ReturnRequested)return false;
        if(_phase=="Message")
        {
            if(command!=CampaignBattleCommand.Confirm)return false;
            _phase=battle.Outcome switch{EncounterOutcome.Active=>"Actions",EncounterOutcome.AwaitingForcedSwitch=>"Forced",EncounterOutcome.AwaitingMoveLearning=>"Learn",EncounterOutcome.AwaitingCapturePlacement=>"Placement",_=>"Result"};_selection=0;
        }
        else if(_phase=="Result")
        {
            if(command!=CampaignBattleCommand.Confirm||battle.RewardsPending)return false;
            ReturnRequested=true;
        }
        else if(_phase=="Actions")
        {
            if(command is CampaignBattleCommand.Left or CampaignBattleCommand.Right)_action^=1;
            if(command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)_action^=2;
            if(command==CampaignBattleCommand.Confirm)
            {
                _selection=0;
                if(_action==0){_phase="Moves";_move=0;}
                else if(_action==1){if(Bag.Length==0){_message="The BAG is empty.";_phase="Message";}else _phase="Bag";}
                else if(_action==2)_phase="Party";
                else Execute(EncounterActionKind.Run);
            }
        }
        else if(_phase=="Moves")
        {
            int count=battle.Battle.PlayerActionMoves.Count;
            if(command is CampaignBattleCommand.Left or CampaignBattleCommand.Up)_move=(_move+count-1)%count;
            if(command is CampaignBattleCommand.Right or CampaignBattleCommand.Down)_move=(_move+1)%count;
            if(command==CampaignBattleCommand.Cancel)_phase="Actions";
            if(command==CampaignBattleCommand.Confirm)Execute(EncounterActionKind.Move,move:battle.Battle.PlayerActionMoves[_move]);
        }
        else
        {
            int count=Labels.Length;
            if(command==CampaignBattleCommand.Cancel)
            {
                if(_phase=="Forced")return false;
                if(_phase is "Placement" or "BoxParty")Execute(EncounterActionKind.SendCapturedToPc);
                else if(_phase=="Learn")Execute(EncounterActionKind.DeclineMove);
                else{_phase=_phase=="Replace"?"Learn":_phase=="PpMove"?"Target":"Actions";_selection=0;}
            }
            else if(count>0)
            {
                int delta=command switch{CampaignBattleCommand.Left=>-1,CampaignBattleCommand.Right=>1,CampaignBattleCommand.Up=>-2,CampaignBattleCommand.Down=>2,_=>0};
                if(_phase=="Placement"&&command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)delta=command==CampaignBattleCommand.Up?-1:1;
                _selection=(_selection+delta+count)%count;
                if(command==CampaignBattleCommand.Confirm)
                {
                    if(_phase=="Placement")
                    {
                        if(_selection==1)Execute(EncounterActionKind.SendCapturedToPc);else{_phase="BoxParty";_selection=0;}
                    }
                    else if(_phase=="BoxParty")Execute(EncounterActionKind.SwapCapturedIntoParty,slot:PartySlots[_selection]);
                    else if(_phase=="Bag")
                    {
                        _item=Bag[_selection];_selection=0;
                        if(_item is ItemId.PokeBall or ItemId.GreatBall or ItemId.UltraBall or ItemId.MasterBall)Execute(EncounterActionKind.Item,item:_item);
                        else _phase="Target";
                    }
                    else if(_phase=="Learn")
                    {
                        if(_selection==1)Execute(EncounterActionKind.DeclineMove);else{_phase="Replace";_selection=0;}
                    }
                    else if(_phase=="Replace")Execute(EncounterActionKind.LearnMove,slot:_selection);
                    else if(_phase=="Target"&&BattleItemEffects.NeedsMoveTarget(_item))
                    {
                        _targetSlot=PartySlots[_selection];_selection=0;_phase="PpMove";
                    }
                    else if(_phase=="PpMove")Execute(EncounterActionKind.Item,slot:_targetSlot,item:_item,moveSlot:_selection);
                    else Execute(_phase=="Target"?EncounterActionKind.Item:_phase=="Forced"?EncounterActionKind.ForcedSwitch:EncounterActionKind.Switch,slot:PartySlots[_selection],item:_item);
                }
            }
        }
        _revision++;return true;
    }
    private void Execute(EncounterActionKind kind,MoveId move=default,int slot=-1,ItemId item=default,int moveSlot=-1)
    {
        try
        {
            var result=battle.Submit(new(battle.Id,_battleRevision,kind,move,slot,item,moveSlot));_results.Add(result);_battleRevision=result.Revision;
            _message=!result.Accepted?result.Reason:result.Capture is {} capture?capture.Success?$"Gotcha! {battle.Battle.Opponent.Species} was caught!":"Oh no! It broke free!":result.Escape is {} escape?escape.Success?"Got away safely!":"Can't escape!":kind==EncounterActionKind.Move?$"{battle.Battle.Player.Species} used {MoveCatalog.Get(result.Turn?.Player.Move??move).Name}!":kind==EncounterActionKind.Item?"Used the item!":kind is EncounterActionKind.LearnMove or EncounterActionKind.DeclineMove?"Move learning completed.":"Go, "+battle.Battle.Player.Species+"!";
            if(result.Accepted&&result.Turn is {} turn&&kind==EncounterActionKind.Move&&!turn.Player.Executed)
                _message=turn.Player.PreventedByFlinch?$"{battle.Battle.Player.Species} flinched!":turn.Player.PreventedByDisable?"That move is disabled!":turn.Player.PreventedByTaunt?"Taunt prevented that move!":$"{battle.Battle.Player.Species} couldn't move!";
            if(result.Accepted&&kind is EncounterActionKind.SendCapturedToPc or EncounterActionKind.SwapCapturedIntoParty)_message="Caught POKéMON placed safely.";
        }
        catch(NotSupportedException exception){Diagnostic=exception.Message;_message="That action is not available in this build.";}
        _phase="Message";
    }
}
