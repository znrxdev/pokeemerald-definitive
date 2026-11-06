using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;
using static Emerald.Application.CampaignBattleCommand;

namespace Emerald.Application.Tests;

public sealed class BattlePartyMenu005Tests
{
    private static PartyPokemon Mon(uint id,string name,SpeciesId species=SpeciesId.Mudkip,bool fainted=false)=>
        PartyPokemon.Create(id,new(species,5,135,NatureId.Hardy,default,default,67),[new(33,3,56)],currentHp:fainted?(ushort)0:null)
            with{Nickname=name};
    private static PartyState Party()
    {
        var party=new PartyState();party.Add(Mon(101,"FIRST"));party.Add(Mon(202,"SECOND",fainted:true));
        party.Add(Mon(303,"THIRD"));party.SelectActive(2);return party;
    }

    [Fact]
    public void BattleDisplayOrderKeepsActiveFirstAndMapsBackToTheUnchangedFieldOwner()
    {
        var party=Party();string before=JsonSerializer.Serialize(party.Snapshot());
        var menu=new BattlePartyMenu005(party,false);
        Assert.Equal(new[]{2,0,1},menu.PartyOrder);
        Assert.Equal(new uint[]{303,101,202},menu.Snapshot(7).Party.Select(p=>p.Personality));
        menu.Handle(Down);menu.Handle(Confirm);
        Assert.Equal(new[]{"SHIFT","SUMMARY","CANCEL"},menu.Snapshot(8).Entries);
        Assert.Equal(new BattlePartyDecision005(SwitchSlot:0),menu.Handle(Confirm));
        Assert.Equal(before,JsonSerializer.Serialize(party.Snapshot()));
    }

    [Fact]
    public void SourceGridIncludesFaintedMembersAndRemembersTheRightColumn()
    {
        var menu=new BattlePartyMenu005(Party(),false);
        menu.Handle(Right);menu.Handle(Down);Assert.Equal(2,menu.Snapshot(0).PartySelection);
        menu.Handle(Left);Assert.Equal(0,menu.Snapshot(0).PartySelection);
        menu.Handle(Right);Assert.Equal(2,menu.Snapshot(0).PartySelection);
        menu.Handle(Down);Assert.Equal(6,menu.Snapshot(0).PartySelection);
        menu.Handle(Up);Assert.Equal(2,menu.Snapshot(0).PartySelection);
        menu.Handle(Down);Assert.True(menu.Handle(Confirm).Closed);
    }

    [Fact]
    public void ActiveAndFaintedSelectionsKeepTheirSourceNoticesWithoutRequestingASwitch()
    {
        var party=Party();var menu=new BattlePartyMenu005(party,false);
        menu.Handle(Confirm);Assert.Null(menu.Handle(Confirm).SwitchSlot);
        Assert.Equal("THIRD is already\nin battle!",Assert.Single(menu.Snapshot(0).Details));
        menu.Handle(Confirm);menu.Handle(Down);menu.Handle(Down);menu.Handle(Confirm);
        Assert.Null(menu.Handle(Confirm).SwitchSlot);
        Assert.Equal("SECOND has no energy\nleft to battle!",Assert.Single(menu.Snapshot(0).Details));
        Assert.Equal(2,party.ActiveSlot);
    }

    [Fact]
    public void ForcedReplacementCannotCancelAndUsesTheSourceSendOutAction()
    {
        var menu=new BattlePartyMenu005(Party(),true);
        Assert.False(menu.Handle(Cancel).Closed);
        menu.Handle(Up);Assert.False(menu.Handle(Confirm).Closed);
        menu.Handle(Down);menu.Handle(Down);menu.Handle(Confirm);
        Assert.Equal(new[]{"SEND OUT","SUMMARY","CANCEL"},menu.Snapshot(0).Entries);
        Assert.Equal(0,menu.Handle(Confirm).SwitchSlot);
    }

    [Fact]
    public void SummaryReusesTheReadOnlyContractAndNeverReordersMovesOrChangesPp()
    {
        var party=Party();string before=JsonSerializer.Serialize(party.Snapshot());
        var menu=new BattlePartyMenu005(party,false);
        menu.Handle(Confirm);menu.Handle(Down);menu.Handle(Confirm);
        var summary=menu.Snapshot(0).Summary!;
        Assert.Equal(303u,summary.Member.Personality);Assert.True(summary.LockedMoves);Assert.False(summary.CanRename);
        menu.Handle(Right);menu.Handle(Right);menu.Handle(Confirm);menu.Handle(Cancel);menu.Handle(Cancel);
        Assert.Equal("Party",menu.Snapshot(0).Page);
        Assert.Equal(before,JsonSerializer.Serialize(party.Snapshot()));
    }

    [Fact]
    public void WildMenuSubmitsOneRealSwitchOnlyAfterTheNativeActionIsConfirmed()
    {
        var random=new Sfc32Random(17);
        var lead=CampaignBattleRules066.Create(SpeciesId.Mudkip,5,ref random);
        var reserve=CampaignBattleRules066.Create(SpeciesId.Treecko,5,ref random);
        var party=new PartyState();party.Add(lead);party.Add(reserve);party.SelectActive(0);
        var state=new ApplicationGameState(party,new Sfc32Random(12).Capture());
        var enemy=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Wurmple,2,ref random);
        var battle=new EncounterBattleSession067("native-party",state,enemy,new(0,0));
        var menu=new EncounterBattleMenu067(battle);
        void Press(CampaignBattleCommand command)=>Assert.True(menu.Handle(menu.Snapshot.ExecutionId,menu.Snapshot.Revision,command));
        Press(Down);Press(Confirm);Assert.Equal("Party",menu.Snapshot.Party005!.Page);
        var before=battle.RandomState;
        Press(Down);Press(Confirm);
        Assert.Equal(0,battle.Revision);Assert.Equal(before,battle.RandomState);
        Press(Confirm);
        Assert.Equal(1,battle.Revision);Assert.Equal(1,party.ActiveSlot);
        Assert.Null(menu.Snapshot.Party005);
        Assert.Equal(lead.Personality,party.Slots[0]!.Personality);Assert.Equal(reserve.Personality,party.Slots[1]!.Personality);
    }
}
