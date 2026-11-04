using Emerald.Core;

namespace Emerald.Application;

public sealed record BattlePartyDecision005(bool Closed=false,int? SwitchSlot=null);

/// <summary>Original singles party presentation/navigation. Borrows the party; never resolves a turn or mutates it.</summary>
public sealed class BattlePartyMenu005
{
    private readonly PartyState _party;
    private readonly bool _forced;
    private readonly PlayerTrainerIdentity001? _owner;
    private readonly string? _name;
    private readonly PlayerAvatar _avatar;
    private readonly bool _sendToBox006;
    private readonly int[] _order;
    private int _selected,_right=1,_action,_summaryPage;
    private int? _summaryMove;
    private bool _actions,_summary;
    private string? _notice;
    public bool Forced=>_forced;
    public int SelectedPartySlot=>_selected==6?-1:_order[_selected];
    public IReadOnlyList<int> PartyOrder=>Array.AsReadOnly(_order);

    public BattlePartyMenu005(PartyState party,bool forced,PlayerTrainerIdentity001? owner=null,string? name=null,PlayerAvatar avatar=PlayerAvatar.Brendan,bool sendToBox006=false)
    {
        _party=party;_forced=forced;_owner=owner;_name=name;_avatar=avatar;_sendToBox006=sendToBox006;
        if(party.Active is null)throw new InvalidOperationException("Battle party needs its existing active identity.");
        // BufferBattlePartyOrder: active first, remaining field slots ascending.
        _order=Enumerable.Range(0,6).Where(slot=>party.Slots[slot] is not null)
            .OrderBy(slot=>slot==party.ActiveSlot?-1:slot).ToArray();
    }

    private string[] Actions=>_party.Count>1?[_forced?"SEND OUT":"SHIFT","SUMMARY","CANCEL"]:["SUMMARY","CANCEL"];
    public CampaignMenuView001 Snapshot(long revision)
    {
        string page=_summary?"Summary":_notice is not null?"PartyNotice":_actions?"PartyAction":"Party";
        var rows=_party.Snapshot().Slots;
        var summary=_summary?CampaignPokemonSummary005.Create(_party.Slots[SelectedPartySlot]!,_summaryPage,_summaryMove,
            null,_owner,_name,_avatar) with{CanRename=false,LockedMoves=true}:null;
        return new(page,"PARTY",_actions?Actions:[],_action,_notice is {} notice?[notice]:[],"",revision)
        {Avatar=_avatar,Party=_order.Select((slot,index)=>rows[slot]! with{Slot=index}).ToArray(),
            PartySelection=_selected,ParentPage=_sendToBox006?"CaptureParty":"BattleParty",Summary=summary};
    }

    public void RejectSwitch(string reason)
    { _actions=false;_notice=reason; }

    public BattlePartyDecision005 Handle(CampaignBattleCommand command)
    {
        if(_summary)
        {
            if(_summaryMove is {} move)
            {
                if(command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)
                {
                    var choices=Enumerable.Range(0,_party.Slots[SelectedPartySlot]!.Moves.Count).Append(4).ToArray();
                    _summaryMove=choices[(Array.IndexOf(choices,move)+(command==CampaignBattleCommand.Up?choices.Length-1:1))%choices.Length];
                }
                else if(command==CampaignBattleCommand.Cancel||command==CampaignBattleCommand.Confirm&&move==4)_summaryMove=null;
            }
            else if(command is CampaignBattleCommand.Left or CampaignBattleCommand.Right)
                _summaryPage=Math.Clamp(_summaryPage+(command==CampaignBattleCommand.Left?-1:1),0,3);
            else if(command==CampaignBattleCommand.Cancel||command==CampaignBattleCommand.Confirm&&_summaryPage==0)_summary=false;
            else if(command==CampaignBattleCommand.Confirm&&_summaryPage>=2)_summaryMove=0;
            return new();
        }
        if(_notice is not null)
        {if(command is CampaignBattleCommand.Confirm or CampaignBattleCommand.Cancel)_notice=null;return new();}
        if(_actions)
        {
            if(command is CampaignBattleCommand.Up or CampaignBattleCommand.Down)
                _action=(_action+(command==CampaignBattleCommand.Up?Actions.Length-1:1))%Actions.Length;
            else if(command==CampaignBattleCommand.Cancel)_actions=false;
            else if(command==CampaignBattleCommand.Confirm)
            {
                string action=Actions[_action];_actions=false;
                if(action=="SUMMARY"){_summary=true;_summaryPage=0;_summaryMove=null;}
                else if(action!="CANCEL")
                {
                    var member=_party.Slots[SelectedPartySlot]!;
                    string name=member.Nickname??SpeciesCatalog.Get(member.Pokemon.Species).Name;
                    if(member.IsFainted)_notice=name+" has no energy\nleft to battle!";
                    else if(SelectedPartySlot==_party.ActiveSlot)_notice=name+" is already\nin battle!";
                    else return new(SwitchSlot:SelectedPartySlot);
                }
            }
            return new();
        }
        if(command==CampaignBattleCommand.Up)_selected=_selected==0?6:_selected==6?_order.Length-1:_selected-1;
        else if(command==CampaignBattleCommand.Down)_selected=_selected==6?0:_selected==_order.Length-1?6:_selected+1;
        else if(command==CampaignBattleCommand.Right&&_selected==0&&_order.Length>1)_selected=Math.Clamp(_right,1,_order.Length-1);
        else if(command==CampaignBattleCommand.Left&&_selected is >0 and <6){_right=_selected;_selected=0;}
        else if(command==CampaignBattleCommand.Cancel||command==CampaignBattleCommand.Confirm&&_selected==6)
            return new(Closed:!_forced);
        else if(command==CampaignBattleCommand.Confirm)
        {
            if(_sendToBox006)
            {
                if(SourceStorageRules067.CanSwapOut(_party.Slots[SelectedPartySlot]!))
                    return new(SwitchSlot:SelectedPartySlot);
                _notice="Cannot send that mon to the box,\nbecause it knows a HM move.";
            }
            else {_actions=true;_action=0;}
        }
        return new();
    }
}
