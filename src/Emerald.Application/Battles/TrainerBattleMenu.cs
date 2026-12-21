using Emerald.Battle;
using Emerald.Core;
namespace Emerald.Application;

/// <summary>Presentation commands for the existing trainer session. No combat, reward or RNG rules live here.</summary>
public sealed class TrainerBattleMenu(WorldEventSession events,PlayerTrainerIdentity? ownerIdentity=null,string? playerName=null,PlayerAvatar avatar=PlayerAvatar.Brendan)
{
    private TrainerBattleSession? _session;
    private string _phase="Actions",_message="";
    private int _action,_move,_selection;
    private bool _megaSelected;
    private long _revision;
    private ItemId _item;
    private int _itemTarget;
    private BattleBagMenu _bag = new();
    private BattlePartyMenu? _partyMenu;
    private int[] ItemTargets=>Enumerable.Range(0,PartyState.MaxPartySize).Where(slot=>events.TrainerBattles!.Party.Slots[slot] is not null).ToArray();
    public CampaignBattleSnapshot? Snapshot
    {
        get
        {
            if (!events.IsActive || events.TrainerBattles is not { ActiveSession: { } session } campaign) return null;
            bool postBattle = campaign.Phase != TrainerCampaignPhase.Active;
            if (postBattle && (campaign.Phase is not (TrainerCampaignPhase.DefeatText or TrainerCampaignPhase.Evolving or TrainerCampaignPhase.Lost) ||
                campaign.Evolutions?.Current is null)) return null;
            string owner=events.Snapshot.ExecutionId!;
            if (_session != session)
            {
                _session = session;
                _phase = "Actions";
                _message = "";
                _action = _move = _selection = 0;
                _megaSelected = false;
                _bag = new();
                _partyMenu = null;
                _revision++;
            }
            var battle=session.Battle;
            if(session.Phase==TrainerBattlePhase.AwaitingProgression){_phase="ProgressionGap";_message=session.ProgressionGap??"Trainer progression is blocked.";}
            var moves=battle.PlayerActionMoves.Select(id=>new CampaignMoveView(id,MoveCatalog.Get(id).Name,id==MoveId.Struggle?(byte)1:battle.PlayerPp[id],id==MoveId.Struggle?(byte)1:campaign.Party.Active!.Moves.First(m=>m.MoveId==(int)id).MaxPp){Type=MoveCatalog.Get(id).Type}).ToArray();
            if(session.Phase is TrainerBattlePhase.AwaitingForcedPlayerSwitch or TrainerBattlePhase.AwaitingSimultaneousReplacement && _phase!="Forced"){_phase="Forced";_selection=0;}
            if(_phase is "Party" or "Forced"&&(_partyMenu is null||_partyMenu.Forced!=(_phase=="Forced")))
                _partyMenu=new(campaign.Party,_phase=="Forced",ownerIdentity,playerName,avatar);
            if(session.Phase==TrainerBattlePhase.AwaitingMoveLearning&&_phase is not("Learn" or "Replace")){_phase="Learn";_selection=0;}
            string[] choices=_phase switch
            {
                "Learn"=>["Learn move","Decline"],
                "Replace"=>LearningMember(session).Moves.Select(m=>MoveCatalog.Get((MoveId)m.MoveId).Name).ToArray(),
                "ItemTarget"=>ItemTargets.Select(slot=>$"{campaign.Party.Slots[slot]!.Pokemon.Species} {campaign.Party.Slots[slot]!.CurrentHp}/{campaign.Party.Slots[slot]!.MaxHp}").ToArray(),
                "PpMove"=>campaign.Party.Slots[_itemTarget]!.Moves.Select(m=>$"{MoveCatalog.Get((MoveId)m.MoveId).Name} {m.CurrentPp}/{m.MaxPp}").ToArray(),
                _=>[]
            };
            string phase = _phase == "Actions" && battle.RequiredMove(true) is not null ? "LockedMove" : _phase;
            var defeat = postBattle ? events.Snapshot.Dialogue : null;
            if (postBattle) phase = defeat?.TextComplete == true ? "Message" : "PostBattle105";
            bool megaAvailable = phase == "Moves" && campaign.CanChooseBattleForm;
            string message = postBattle ? (defeat?.VisibleText ?? defeat?.Text ?? "") : _message;
            return new(owner,defeat?.Revision??_revision,phase,0,true,_action,_move,message,
                battle.Player.Species,battle.Opponent.Species,battle.Player.Level,battle.Opponent.Level,battle.PlayerHp,battle.Player.CalculateStats().Hp,battle.OpponentHp,battle.Opponent.CalculateStats().Hp,moves,session.Phase.ToString(),campaign.RandomState,
                postBattle || choices.Length == 0 ? null : choices.Skip(_selection / 4 * 4).Take(4).ToArray(), _selection % 4)
            {
                PlayerAirborne=battle.PlayerAirborne,OpponentAirborne=battle.OpponentAirborne,
                MegaAvailable=megaAvailable,MegaSelected=megaAvailable && _megaSelected,
                PlayerIdentity=campaign.Party.Active!.Personality,OpponentIdentity=session.TrainerParty.Active!.Personality,
                PlayerShiny=PokemonAppearanceRules.IsShiny(campaign.Party.Active!),
                PlayerBall=(ItemId?)campaign.Party.Active!.Origin005?.BallId,
                OpponentBall=(ItemId?)session.TrainerParty.Active!.Origin005?.BallId,
                // Reviewed normal trainer profiles use the source default isShiny=FALSE;
                // trainer_util.c explicitly overrides the no-shiny OTID creation value.
                OpponentShiny=false,
                TrainerSummary=new(SourcePartySummary.Icons(campaign.Party,true),
                    SourcePartySummary.Icons(session.TrainerParty,false)),
                PlayerName=campaign.Party.Active!.Nickname??battle.Player.GetSpeciesFacts().Name,
                OpponentName=session.TrainerParty.Active!.Nickname??battle.Opponent.GetSpeciesFacts().Name,
                PlayerStatus=battle.PlayerPersistentStatus.Condition,OpponentStatus=battle.OpponentPersistentStatus.Condition,
                PlayerExperience=BattleExperienceView.From(campaign.Party.Active!.Pokemon),
                PlayerGender=BattleCardData.Gender(campaign.Party.Active!.Personality,battle.Player.GetSpeciesFacts().GenderRatio),
                OpponentGender=BattleCardData.Gender(session.TrainerParty.Active!.Personality,battle.Opponent.GetSpeciesFacts().GenderRatio),
                BattleBag=phase=="Bag"?_bag.View(campaign.Inventory!,campaign.RegisteredKeyItem):null,
                ItemTargetSlot=phase=="ItemTarget"?ItemTargets[_selection]:null,
                Party=phase is "Party" or "Forced"?_partyMenu!.Snapshot(_revision):null
            };
        }
    }
    public bool Handle(string owner,long revision,CampaignBattleCommand command)
    {
        if (events.TrainerBattles?.Phase != TrainerCampaignPhase.Active) return false;
        var snapshot=Snapshot;
        if(snapshot is null||snapshot.ExecutionId!=owner||snapshot.Revision!=revision||snapshot.Phase=="ProgressionGap")return false;
        if (command == CampaignBattleCommand.ToggleMega)
        {
            if (!snapshot.MegaAvailable) return false;
            _megaSelected = !_megaSelected;
            _revision++;
            return true;
        }
        var campaign=events.TrainerBattles!;var battle=campaign.ActiveSession!.Battle;
        if(_phase=="Actions")
        {
            if (battle.RequiredMove(true) is { } locked)
            {
                if (command != CampaignBattleCommand.Confirm) return false;
                ResolvePlayerMove(owner,locked);
                _revision++;
                return true;
            }
            _action=BattleMenuGrid.Navigate(_action,4,command);
            if(command==CampaignBattleCommand.Confirm)
            {
                if(_action==0){_phase="Moves";_move=0;_megaSelected=false;}
                else if(_action==1&&campaign.Inventory is not null){_phase="Bag";_selection=0;}
                else if(_action==2){_phase="Party";_selection=0;_partyMenu=new(campaign.Party,false,ownerIdentity,playerName,avatar);}
                else{_phase="Message";_message=_action==3?"No running from a TRAINER battle!":_action==1?"Your BAG is empty.":"No other POKéMON can battle.";}
            }
        }
        else if(_phase=="Moves")
        {
            int count=snapshot.Moves.Count;
            _move=BattleMenuGrid.Navigate(_move,count,command);
            if(command==CampaignBattleCommand.Cancel)_phase="Actions";
            if(command==CampaignBattleCommand.Confirm)
            {
                var id=snapshot.Moves[_move].Id;
                if(id!=MoveId.Struggle&&!battle.CanSelectMove(id,true))return false;
                ResolvePlayerMove(owner,id);
            }
        }
        else if(_phase=="Bag")
        {
            var decision=_bag.Handle(campaign.Inventory!,command);
            if(decision.Closed)_phase="Actions";
            else if(decision.Used is { } item)
            {
                _item=item;_selection=0;
                if(CaptureMechanics.IsActiveBall(item))
                {_phase="Message";_message="Cannot catch a TRAINER's POKéMON!";}
                else if(BattleItemEffects.StatBoost(item) is not null)
                {
                    _itemTarget=campaign.Party.ActiveSlot;
                    ApplyItem(owner);
                }
                else _phase="ItemTarget";
            }
        }
        else if(_phase is "ItemTarget" or "PpMove")
        {
            int count=_phase=="ItemTarget"?ItemTargets.Length:campaign.Party.Slots[_itemTarget]!.Moves.Count;
            if(command==CampaignBattleCommand.Cancel){_phase=_phase=="PpMove"?"ItemTarget":_phase=="ItemTarget"?"Bag":"Actions";_selection=0;}
            else if(count>0)
            {
                int delta=command switch{CampaignBattleCommand.Left=>-1,CampaignBattleCommand.Right=>1,CampaignBattleCommand.Up=>-2,CampaignBattleCommand.Down=>2,_=>0};
                if(_phase=="ItemTarget"&&command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)
                    delta=command==CampaignBattleCommand.Up?-1:1;
                _selection=(_selection+delta+count)%count;
                if(command==CampaignBattleCommand.Confirm)
                {
                    if(_phase=="ItemTarget")
                    {
                        _itemTarget=ItemTargets[_selection];_selection=0;
                        if(BattleItemEffects.NeedsMoveTarget(_item))_phase="PpMove";else ApplyItem(owner);
                    }
                    else ApplyItem(owner,_selection);
                }
            }
        }
        else if(_phase is "Party" or "Forced")
        {
            var decision=_partyMenu!.Handle(command);
            if(decision.Closed){_phase="Actions";_partyMenu=null;}
            else if(decision.SwitchSlot is {} slot)
            {
                if(events.SwitchTrainerPlayer(owner,slot,forced:_phase=="Forced"))
                {_phase="Message";_message="The party change has resolved.";_partyMenu=null;}
                else
                {
                    _message="The party change was rejected.";
                    var active=campaign.Party.Active!;
                    _partyMenu.RejectSwitch((active.Nickname??SpeciesCatalog.Get(active.Pokemon.Species).Name)+" can't be switched\nout!");
                }
            }
        }
        else if(_phase is "Learn" or "Replace")
        {
            var session=campaign.ActiveSession!;
            int count=_phase=="Learn"?2:LearningMember(session).Moves.Count;
            if(command==CampaignBattleCommand.Cancel)
            {
                if(_phase=="Learn")ApplyLearning(owner,decline:true);
                else{_phase=_phase=="Replace"?"Learn":"Actions";_selection=0;}
            }
            else if(count>0)
            {
                int delta=command switch{CampaignBattleCommand.Left=>-1,CampaignBattleCommand.Right=>1,CampaignBattleCommand.Up=>-2,CampaignBattleCommand.Down=>2,_=>0};
                _selection=(_selection+delta+count)%count;
                if(command==CampaignBattleCommand.Confirm)
                {
                    if(_phase=="Replace")ApplyLearning(owner,replacement:_selection);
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
    private void ResolvePlayerMove(string owner, MoveId move)
    {
        bool activateForm = _phase == "Moves" && _megaSelected;
        _megaSelected = false;
        var turn = events.SubmitTrainerMove(owner, move, activateForm, out string? rejectedReason);
        _phase = "Message";
        _message = turn is null && activateForm ? "Mega Evolution is unavailable for this turn."
            : turn is { Player.LoafedAround: true } ? "Your Pokémon is loafing around!"
            : turn is { Player.Recharged: true } ? "Your Pokémon must recharge!"
            : rejectedReason is not null ? "That move is unavailable here. Choose another action."
            : "The turn has resolved.";
        _move = 0;
    }

    private static PartyPokemon LearningMember(TrainerBattleSession session)=>session.PlayerParty.Slots[InactiveLearner(session)??session.PlayerActiveSlot]!;
    private void ApplyLearning(string owner,int? replacement=null,bool decline=false)
    {
        if(replacement is {} slot&&!SourceMoveLearningRules.CanForget((MoveId)LearningMember(events.TrainerBattles!.ActiveSession!).Moves[slot].MoveId))
        { _message="HM moves can't be forgotten.";return; }
        var campaign=events.TrainerBattles!;events.ResolveTrainerLearning(owner,InactiveLearner(campaign.ActiveSession!),replacement,decline);_phase="Actions";_selection=0;
    }
    private void ApplyItem(string owner,int moveSlot=-1)
    {
        var result=events.SubmitTrainerItem(owner,_item,_itemTarget,moveSlot);
        _phase="Message";_message=result.Reason;_selection=0;
        if(!result.Accepted && BattleItemEffects.StatBoost(_item) is not null)
        {
            _bag.RejectUse(result.Reason);
            _phase="Bag";
        }
    }
}
