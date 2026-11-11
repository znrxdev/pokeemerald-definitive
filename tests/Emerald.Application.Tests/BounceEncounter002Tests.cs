using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BounceEncounter002Tests
{
    [Fact]
    public void ExistingMenuAndApplicationOwnerContinueABounceWithNoSecondPpPayment()
    {
        var mon=new PersistentPokemon(SpeciesId.Zigzagoon,12,ExperienceTables.MediumFast(12),
            NatureId.Hardy,IndividualValues.Max,new(),0);
        var player=PartyPokemon.Create(1,mon,[new((int)MoveId.Bounce,1,5),new((int)MoveId.FocusEnergy,30,30)]);
        var state=new ApplicationGameState(new PartyState([player]),new Sfc32Random(2).Capture());
        state.Party.SelectActive(0);
        var foe=new PersistentPokemon(SpeciesId.Mudkip,58,ExperienceTables.For(GrowthRate.MediumSlow,58),
            NatureId.Hardy,IndividualValues.Max,new(),0);
        var encounter=new EncounterBattleSession067("bounce-menu",state,PartyPokemon.Create(2,foe,
            [new((int)MoveId.FocusEnergy,30,30)]),new(0,0));
        var menu=new EncounterBattleMenu067(encounter);
        bool Send(CampaignBattleCommand command)
        {
            var view=menu.Snapshot;return menu.Handle(view.ExecutionId,view.Revision,command);
        }
        Assert.True(Send(CampaignBattleCommand.Confirm));Assert.True(Send(CampaignBattleCommand.Confirm));
        Assert.True(Send(CampaignBattleCommand.Confirm));
        Assert.Equal("LockedMove",menu.Snapshot.Phase);
        Assert.True(menu.Snapshot.PlayerAirborne002);
        Assert.Equal(MoveId.Bounce,Assert.Single(menu.Snapshot.Moves).Id);
        var before=state.RandomState;
        Assert.False(Send(CampaignBattleCommand.Cancel));Assert.False(Send(CampaignBattleCommand.Right));
        Assert.False(encounter.Submit(new(encounter.Id,encounter.Revision,EncounterActionKind.Run)).Accepted);
        Assert.Equal(before,state.RandomState);
        Assert.True(Send(CampaignBattleCommand.Confirm));Assert.True(Send(CampaignBattleCommand.Confirm));
        Assert.False(menu.Snapshot.PlayerAirborne002);Assert.Equal("Actions",menu.Snapshot.Phase);
        Assert.Equal((byte)0,state.Party.Active!.Moves[0].CurrentPp);
        Assert.Equal(2,menu.Results.Count);Assert.Same(state.Party,encounter.Party);
        Assert.Equal(state.RandomState,encounter.RandomState);
    }

    [Fact]
    public void NoBallIsRemovedOrRandomStateChangedWhenAnOpponentIsInTheAir()
    {
        // Controlled capture-ownership fixture, not legal acquisition evidence.
        var state=LegalNewGameTests.New().GameState;var generator=new Sfc32Random(2);
        var player=SourceProgressionRules067.CreateOrdinaryWild(SpeciesId.Mudkip,5,ref generator) with
            { Moves=[new((int)MoveId.FocusEnergy,30,30)] };
        state.Party.Add(player);state.Party.SelectActive(0);
        state.CampaignServices005!.Acquisition006!.ReceiveSourcePokedex();
        Assert.True(state.Inventory.TryAdd(ItemId.MasterBall,1));
        var wild=SourceProgressionRules067.CreateOrdinaryWild((SpeciesId)183,25,ref generator) with
        {
            Moves=[new((int)MoveId.Bounce,5,5)],
            OriginalTrainerId=state.PlayerIdentity!.OriginalTrainerId,
            Origin005=new("HOENN",0,25,16,3,1,70,0,0,false,false)
        };
        var encounter=new EncounterBattleSession067("air-capture",state,wild,new(0,1),captureAllowed:true);
        Assert.True(encounter.Submit(new(encounter.Id,0,EncounterActionKind.Move,Move:MoveId.FocusEnergy)).Accepted);
        Assert.True(encounter.Battle.OpponentAirborne002);
        var before=state.RandomState;long revision=encounter.Revision;
        var capture=encounter.Submit(new(encounter.Id,revision,EncounterActionKind.Item,Item:ItemId.MasterBall));
        Assert.False(capture.Accepted);Assert.Contains("no Pokémon in sight",capture.Reason);
        Assert.Equal(before,state.RandomState);Assert.Equal(revision,encounter.Revision);
        Assert.Equal(1,state.Inventory.Count(ItemId.MasterBall));Assert.Equal(1,state.Party.Count);
        Assert.Equal(EncounterOutcome.Active,encounter.Outcome);
    }
}
