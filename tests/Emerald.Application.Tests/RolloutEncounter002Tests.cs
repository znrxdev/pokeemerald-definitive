using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class RolloutEncounter002Tests
{
    [Fact]
    public void RealMenuExposesOnlyTheLockedActionAndApplicationKeepsOneRngOwner()
    {
        var zigzagoon = new PersistentPokemon(SpeciesId.Zigzagoon,12,ExperienceTables.MediumFast(12),
            NatureId.Hardy,IndividualValues.Max,new(),0);
        var member = PartyPokemon.Create(1, zigzagoon, [new((int)MoveId.Rollout,1,20), new((int)MoveId.FocusEnergy,30,30)]);
        var party = new PartyState([member]);
        party.SelectActive(0);
        var state = new ApplicationGameState(party,new Sfc32Random(2).Capture());
        var mudkip = new PersistentPokemon(SpeciesId.Mudkip,58,ExperienceTables.For(GrowthRate.MediumSlow,58),
            NatureId.Hardy,IndividualValues.Max,new(),0);
        var foe = PartyPokemon.Create(2,mudkip,[new((int)MoveId.FocusEnergy,30,30)]);
        var battle = new EncounterBattleSession067("rollout",state,foe,new(0,0));
        var menu = new EncounterBattleMenu067(battle);

        bool Send(CampaignBattleCommand command)
        {
            var view = menu.Snapshot;
            return menu.Handle(view.ExecutionId,view.Revision,command);
        }
        Assert.True(Send(CampaignBattleCommand.Confirm)); // FIGHT
        Assert.True(Send(CampaignBattleCommand.Confirm)); // Rollout
        Assert.True(Send(CampaignBattleCommand.Confirm)); // Presentation acknowledgment
        Assert.Equal("LockedMove",menu.Snapshot.Phase);
        Assert.Equal(MoveId.Rollout,Assert.Single(menu.Snapshot.Moves).Id);
        var before = state.RandomState;
        Assert.False(Send(CampaignBattleCommand.Right));
        Assert.False(Send(CampaignBattleCommand.Cancel));
        Assert.False(battle.Submit(new(battle.Id,battle.Revision,EncounterActionKind.Run)).Accepted);
        Assert.False(battle.Submit(new(battle.Id,battle.Revision,EncounterActionKind.Item,Item:ItemId.Potion)).Accepted);
        Assert.Equal(before,state.RandomState);

        for(int i=2;i<=5;i++)
        {
            Assert.True(Send(CampaignBattleCommand.Confirm)); // dispatch prepared continuation
            Assert.Equal(i,menu.Results.Last().Turn!.Value.Player.Rollout!.Attempt);
            Assert.Equal((byte)0,party.Active!.Moves[0].CurrentPp);
            Assert.True(Send(CampaignBattleCommand.Confirm)); // settle, expose next boundary
            Assert.Equal(i<5 ? "LockedMove" : "Actions",menu.Snapshot.Phase);
        }
        Assert.Equal(new Sfc32State(4220874263,2890107423,1700487719,48,1),state.RandomState);
        Assert.Equal(5,menu.Results.Count);
        Assert.Equal(EncounterOutcome.Active,battle.Outcome);
    }
}
