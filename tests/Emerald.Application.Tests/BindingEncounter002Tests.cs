using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class BindingEncounter002Tests
{
    private static PartyPokemon Member(uint id, SpeciesId species, byte level, MoveId move)
    {
        var pokemon = new PersistentPokemon(species, level,
            ExperienceTables.For(SpeciesCatalog.Get(species).GrowthRate, level),
            NatureId.Hardy, new(29, 31, 31, 31, 31, 31), new(), 0);
        return PartyPokemon.Create(id, pokemon, [new((int)move, 20, 20)]);
    }

    [Fact]
    public void RejectingRunInTheRealMenuRetainsOwnershipAndConsumesNoOpponentTurn()
    {
        var party = new PartyState([Member(1, SpeciesId.Mudkip, 58, MoveId.Withdraw),
            Member(3, SpeciesId.Treecko, 30, MoveId.Withdraw)]);
        party.SelectActive(0);
        var state = new ApplicationGameState(party, new Sfc32Random(1).Capture());
        var encounter = new EncounterBattleSession067("binding", state,
            Member(2, (SpeciesId)72, 25, MoveId.Wrap), new(0, 0), terrain: CampaignBattleTerrain002.Water);
        var menu = new EncounterBattleMenu067(encounter);
        void Press(CampaignBattleCommand command)
        {
            var view = menu.Snapshot;
            Assert.True(menu.Handle(view.ExecutionId, view.Revision, command));
        }

        Press(CampaignBattleCommand.Confirm);
        Press(CampaignBattleCommand.Confirm);
        var initial = Assert.Single(menu.Results);
        Assert.True(initial.Accepted);
        Assert.True(Assert.Single(initial.Turn!.Value.Opponent.SecondaryEffects!).Applied);
        Assert.Equal(0, Assert.Single(initial.Turn.Value.BindingResiduals!).Actor);
        Press(CampaignBattleCommand.Confirm);
        Assert.Equal("Actions", menu.Phase);

        long revision = encounter.Revision;
        var rng = state.RandomState;
        string partyBefore = JsonSerializer.Serialize(party.Snapshot());
        ushort opponentHp = encounter.Battle.OpponentHp;
        byte opponentPp = encounter.Battle.OpponentPp[MoveId.Wrap];
        var blockedSwitch = encounter.Submit(new(encounter.Id, revision, EncounterActionKind.Switch, Slot:1));
        Assert.False(blockedSwitch.Accepted);
        Assert.Contains("Binding", blockedSwitch.Reason);
        Assert.Equal(0, party.ActiveSlot);
        Press(CampaignBattleCommand.Down);
        Press(CampaignBattleCommand.Right);
        Press(CampaignBattleCommand.Confirm);

        var rejected = menu.Results.Last();
        Assert.False(rejected.Accepted);
        Assert.False(rejected.Escape!.Value.ConsumedTurn);
        Assert.Equal("Can't escape!", menu.Snapshot.Message);
        Assert.Null(rejected.Turn);
        Assert.Equal(revision, encounter.Revision);
        Assert.Equal(0, encounter.EscapeAttempts);
        Assert.Equal(rng, state.RandomState);
        Assert.Equal(partyBefore, JsonSerializer.Serialize(party.Snapshot()));
        Assert.Equal(opponentHp, encounter.Battle.OpponentHp);
        Assert.Equal(opponentPp, encounter.Battle.OpponentPp[MoveId.Wrap]);
        Press(CampaignBattleCommand.Confirm);
        Assert.Equal("Actions", menu.Phase);
        Assert.Equal(EncounterOutcome.Active, encounter.Outcome);
    }
}
