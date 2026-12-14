using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Application;

/// <summary>Keyboard/menu state only. Transactions and every battle rule remain in the shared session/domain.</summary>
public sealed partial class EncounterBattleMenu067(EncounterBattleSession067 battle,PlayerTrainerIdentity001? ownerIdentity=null,string? playerName=null,PlayerAvatar avatar=PlayerAvatar.Brendan)
{
    private string _phase="Actions",_message=$"Wild {SpeciesCatalog.Get(battle.Battle.Opponent.Species).Name} appeared!";
    private int _selection,_action,_move;
    private bool _megaSelected;
    private bool _progressionGapShown;
    private int _unavailableMoveNumber;
    private ItemId _item;
    private int _targetSlot;
    private long _revision,_battleRevision=battle.Revision;
    private readonly List<EncounterActionResult> _results=[];
    public bool ReturnRequested {get;private set;}
    public string? Diagnostic {get;private set;}
    public string Phase=>_phase;
    public IReadOnlyList<EncounterActionResult> Results=>_results.AsReadOnly();
    private readonly BattleBagMenu005 _bag = new();
    private BattlePartyMenu005? _partyMenu005;
    private int[] PartySlots=>Enumerable.Range(0,PartyState.MaxPartySize).Where(slot=>battle.Party.Slots[slot] is not null).ToArray();
    private string[] Labels=>_phase switch
    {
        "Target" or "BoxParty"=>PartySlots.Select(slot=>$"{battle.Party.Slots[slot]!.Pokemon.Species} {battle.Party.Slots[slot]!.CurrentHp}/{battle.Party.Slots[slot]!.MaxHp}").ToArray(),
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
            if(_phase is "Party" or "Forced"&&(_partyMenu005 is null||_partyMenu005.Forced!=(_phase=="Forced")))
                _partyMenu005=new(battle.Party,_phase=="Forced",ownerIdentity,playerName,avatar);
            var state=battle.Battle;var labels=Labels;
            var moves=battle.Session.Phase==PartyBattlePhase.Captured?[]:state.PlayerActionMoves.Select(id=>new CampaignMoveView(id,MoveCatalog.Get(id).Name,id==MoveId.Struggle?(byte)1:state.PlayerPp[id],
                id==MoveId.Struggle?(byte)1:battle.Party.Active!.Moves.First(move=>move.MoveId==(int)id).MaxPp){Type=MoveCatalog.Get(id).Type}).ToArray();
            string message=CaptureMessage006()??(_phase=="Placement"?"Add the caught POKéMON to your party?":_phase=="BoxParty"?"Choose a POKéMON to send to the PC.":_phase=="Result"?battle.Outcome switch{EncounterOutcome.Won=>"You won the battle!",EncounterOutcome.Captured=>battle.CapturedBoxSlot is{} box?$"The POKéMON was sent to Box {box.Box+1}!":"The POKéMON joined your party!",EncounterOutcome.Escaped=>"Got away safely!",EncounterOutcome.Lost=>"You are out of usable POKéMON!",_=>"The battle has ended."}:_message);
            string phase = _phase == "Actions" && state.RequiredMove(true) is not null ? "LockedMove" : _phase;
            bool megaAvailable = phase == "Moves" && battle.CanChooseBattleForm;
            return new(battle.Id,_revision,phase,0,true,_action,_move,message,state.Player.Species,state.Opponent.Species,state.Player.Level,state.Opponent.Level,state.PlayerHp,state.Player.CalculateStats().Hp,state.OpponentHp,state.Opponent.CalculateStats().Hp,moves,battle.Outcome.ToString(),battle.RandomState,
                labels.Length==0?null:labels.Skip(_selection/4*4).Take(4).ToArray(),_selection%4)
            {
                Terrain002=battle.Terrain002,MegaAvailable=megaAvailable,MegaSelected=megaAvailable && _megaSelected,
                PlayerAirborne002=state.PlayerAirborne002,OpponentAirborne002=state.OpponentAirborne002,
                PlayerIdentity003=battle.Party.Active!.Personality,OpponentIdentity003=battle.OpponentPersonality,
                PlayerShiny002=PokemonAppearanceRules002.IsShiny(battle.Party.Active!),OpponentShiny002=battle.OpponentShiny002,
                PlayerBall002=(ItemId?)battle.Party.Active!.Origin005?.BallId,
                PlayerName=battle.Party.Active!.Nickname??state.Player.GetSpeciesFacts().Name,
                OpponentName=state.Opponent.GetSpeciesFacts().Name,
                PlayerExperience=BattleExperienceView001.From(battle.Party.Active.Pokemon),
                PlayerStatus=state.PlayerPersistentStatus.Condition,OpponentStatus=state.OpponentPersistentStatus.Condition,
                PlayerGender=BattleCardData001.Gender(battle.Party.Active.Personality,state.Player.GetSpeciesFacts().GenderRatio),
                OpponentGender=BattleCardData001.Gender(battle.OpponentPersonality,state.Opponent.GetSpeciesFacts().GenderRatio),
                Bag005=_phase=="Bag"?_bag.View(battle.Inventory,battle.RegisteredKeyItem002):null,
                ItemTargetSlot005=_phase=="Target"?PartySlots[_selection]:null,
                Party005=_phase is "Party" or "Forced"?_partyMenu005!.Snapshot(_revision):_phase=="CaptureParty"?_captureParty006!.Snapshot(_revision):null,
                CaptureDex006=_phase=="CaptureDex"?_capture006?.Species:null,
                CaptureDisplay008=_captureCallbacksStarted006&&_phase is not "CaptureDexNotice"?_capture006?.Species:null,
                CaptureYesNo006=_phase is "CaptureNameQuestion" or "CapturePlacement",
                CaptureChoice006=_selection,
                CaptureNickname006=_phase=="CaptureNaming"?NicknameEditor006!.Snapshot(battle.CaughtPokemon006!):null
            };
        }
    }
    public bool Handle(string owner,long revision,CampaignBattleCommand command)
    {
        if(owner!=battle.Id||revision!=_revision||battle.Revision!=_battleRevision||ReturnRequested)return false;
        if (command == CampaignBattleCommand.ToggleMega)
        {
            if (_phase != "Moves" || !battle.CanChooseBattleForm) return false;
            _megaSelected = !_megaSelected;
            _revision++;
            return true;
        }
        if (HandleCapture006(command) is {} captureHandled) { if(captureHandled)_revision++; return captureHandled; }
        if(_phase=="Message")
        {
            if(command!=CampaignBattleCommand.Confirm)return false;
            if (ShowProgressionMessage()) { _revision++; return true; }
            if(_capture006 is {Result.Success:true} && battle.Outcome!=EncounterOutcome.AwaitingMoveLearning) BeginCaptureCallbacks006();
            else {_phase=battle.Outcome switch{EncounterOutcome.Active=>"Actions",EncounterOutcome.AwaitingForcedSwitch=>"Forced",EncounterOutcome.AwaitingMoveLearning=>"Learn",EncounterOutcome.AwaitingCapturePlacement=>"Placement",_=>"Result"};_selection=0;}
        }
        else if(_phase=="Result")
        {
            if(command!=CampaignBattleCommand.Confirm||battle.RewardsPending)return false;
            ReturnRequested=true;
        }
        else if(_phase=="Actions")
        {
            if (battle.Battle.RequiredMove(true) is { } locked)
            {
                if (command != CampaignBattleCommand.Confirm) return false;
                Execute(EncounterActionKind.Move, move: locked);
                _revision++;
                return true;
            }
            _action=BattleMenuGrid001.Navigate(_action,4,command);
            if(command==CampaignBattleCommand.Confirm)
            {
                _selection=0;
                if(_action==0){_phase="Moves";_move=0;_megaSelected=false;}
                else if (_action == 1 && !battle.BagAllowed)
                {
                    _phase = "Message";
                    _message = "The Bag is unavailable in this battle.";
                }
                else if (_action == 2 && !battle.PartySwitchAllowed)
                {
                    _phase = "Message";
                    _message = "Switching is not allowed in this battle.";
                }
                else if(_action==1)_phase="Bag";
                else if(_action==2){_phase="Party";_partyMenu005=new(battle.Party,false,ownerIdentity,playerName,avatar);}
                else Execute(EncounterActionKind.Run);
            }
        }
        else if(_phase=="Bag")
        {
            var decision=_bag.Handle(battle.Inventory,command);
            if(decision.Closed)_phase="Actions";
            else if(decision.Used is { } item)
            {
                _item=item;_selection=0;
                if(CaptureMechanics.IsActiveBall(item))
                    Execute(EncounterActionKind.Item,item:item);
                else if(BattleItemEffects.StatBoost(item) is not null)
                {
                    // ITEM_USE_BATTLER dispatches directly to the active
                    // battler in singles. Medicines still use the party menu.
                    if (Execute(EncounterActionKind.Item,slot:battle.Party.ActiveSlot,item:item) is not { Accepted:true })
                    {
                        _bag.RejectUse(_message);
                        _phase="Bag";
                    }
                }
                else _phase="Target";
            }
        }
        else if(_phase=="Moves")
        {
            int count=battle.Battle.PlayerActionMoves.Count;
            _move=BattleMenuGrid001.Navigate(_move,count,command);
            if(command==CampaignBattleCommand.Cancel)_phase="Actions";
            if(command==CampaignBattleCommand.Confirm)Execute(EncounterActionKind.Move,move:battle.Battle.PlayerActionMoves[_move],activateForm:_megaSelected);
        }
        else if(_phase is "Party" or "Forced")
        {
            _partyMenu005??=new(battle.Party,_phase=="Forced",ownerIdentity,playerName,avatar);
            var decision=_partyMenu005.Handle(command);
            if(decision.Closed){_phase="Actions";_partyMenu005=null;}
            else if(decision.SwitchSlot is {} slot)
            {
                var menu=_partyMenu005;
                Execute(_phase=="Forced"?EncounterActionKind.ForcedSwitch:EncounterActionKind.Switch,slot:slot);
                if(_results.LastOrDefault() is {Accepted:true})_partyMenu005=null;
                else
                {
                    _phase=menu.Forced?"Forced":"Party";
                    menu.RejectSwitch(_message);
                }
            }
        }
        else
        {
            int count=Labels.Length;
            if(command==CampaignBattleCommand.Cancel)
            {
                if(_phase=="Forced")return false;
                if(_phase is "Placement" or "BoxParty")Execute(EncounterActionKind.SendCapturedToPc);
                else if(_phase=="Learn")Execute(EncounterActionKind.DeclineMove);
                else{_phase=_phase=="Replace"?"Learn":_phase=="PpMove"?"Target":_phase=="Target"?"Bag":"Actions";_selection=0;}
            }
            else if(count>0)
            {
                int delta=command switch{CampaignBattleCommand.Left=>-1,CampaignBattleCommand.Right=>1,CampaignBattleCommand.Up=>-2,CampaignBattleCommand.Down=>2,_=>0};
                if(_phase is "Placement" or "Target" && command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)
                    delta=command==CampaignBattleCommand.Up?-1:1;
                _selection=(_selection+delta+count)%count;
                if(command==CampaignBattleCommand.Confirm)
                {
                    if(_phase=="Placement")
                    {
                        if(_selection==1)Execute(EncounterActionKind.SendCapturedToPc);else{_phase="BoxParty";_selection=0;}
                    }
                    else if(_phase=="BoxParty")Execute(EncounterActionKind.SwapCapturedIntoParty,slot:PartySlots[_selection]);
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

    private bool ShowProgressionMessage()
    {
        if (!_progressionGapShown && battle.ProgressionGap is { } gap)
        {
            Diagnostic = gap;
            _message = "Battle EXP and EVs could not be awarded.";
            _progressionGapShown = true;
            return true;
        }
        if (_unavailableMoveNumber >= battle.UnavailableLevelUpMoves.Count) return false;
        var unavailable = battle.UnavailableLevelUpMoves[_unavailableMoveNumber++];
        string moveName = MoveCatalog.ValidatedMetadata.TryGetValue((ushort)unavailable.Move, out var metadata)
            ? metadata.Name : $"move {(ushort)unavailable.Move}";
        _message = $"{unavailable.MemberName} couldn't learn {moveName} in this build.";
        return true;
    }

    private EncounterActionResult? Execute(EncounterActionKind kind,MoveId move=default,int slot=-1,ItemId item=default,int moveSlot=-1,bool activateForm=false)
    {
        try
        {
            var result=battle.Submit(new(battle.Id,_battleRevision,kind,move,slot,item,moveSlot){ActivateForm=activateForm});
            _results.Add(result);_battleRevision=result.Revision;_megaSelected=false;
            if(result.Accepted&&result.Presentation006 is {} presentation)_capture006=presentation;
            string name = battle.Party.Active?.Nickname ?? battle.Battle.Player.GetSpeciesFacts().Name;
            _message=!result.Accepted?result.Reason:result.Capture is {} capture?CaptureOutcomeMessage006(capture):result.Escape is {} escape?escape.Success?"Got away safely!":"Can't escape!":kind==EncounterActionKind.Move?$"{name} used {MoveCatalog.Get(result.Turn?.Player.Move??move).Name}!":kind==EncounterActionKind.Item?"Used the item!":kind is EncounterActionKind.LearnMove or EncounterActionKind.DeclineMove?"Move learning completed.":"Go, "+name+"!";
            if (result is { Accepted: true, Outcome: EncounterOutcome.OpponentEscaped })
                _message = result.Reason;
            if(result.Accepted&&result.Turn is {} turn&&kind==EncounterActionKind.Move&&!turn.Player.Executed)
                _message=turn.Player.LoafedAround?$"{name} is loafing around!":turn.Player.Recharged?$"{name} must recharge!":turn.Player.PreventedByFlinch?$"{name} flinched!":turn.Player.PreventedByDisable?"That move is disabled!":turn.Player.PreventedByTaunt?"Taunt prevented that move!":$"{name} couldn't move!";
            if(result.Accepted&&kind is EncounterActionKind.SendCapturedToPc or EncounterActionKind.SwapCapturedIntoParty)_message="Caught POKéMON placed safely.";
            _phase="Message";
            return result;
        }
        catch(NotSupportedException exception){Diagnostic=exception.Message;_message="That action is not available in this build.";}
        _phase="Message";
        return null;
    }
}
