using Emerald.Battle;
using Emerald.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class EncounterRuleTests
{
    [Fact]
    public void RestrictionsRejectMenuAndDirectCommandsAndOpponentCanStillFlee()
    {
        var random = new Sfc32Random(3);
        var lead = CampaignBattleRules066.Create(SpeciesId.Treecko, 5, ref random) with { CurrentHp = 1 };
        var reserve = CampaignBattleRules066.Create(SpeciesId.Torchic, 5, ref random);
        var opponent = CampaignBattleRules066.Create(SpeciesId.Zigzagoon, 2, ref random);
        var party = new PartyState([lead, reserve]);
        party.SelectActive(0);
        var state = new ApplicationGameState(party, random.Capture());
        var battle = new EncounterBattleSession067("test", state, opponent, new(0, 0),
            runAllowed: false, allowBag: false, allowPartySwitch: false, fleeOnLowPlayerHp: true);
        var menu = new EncounterBattleMenu067(battle);
        var before = battle.RandomState;
        Assert.False(battle.Submit(new(battle.Id, 0, EncounterActionKind.Switch, Slot: 1)).Accepted);
        Assert.False(battle.Submit(new(battle.Id, 0, EncounterActionKind.Item, Item: ItemId.Potion)).Accepted);
        Assert.False(battle.Submit(new(battle.Id, 0, EncounterActionKind.Run)).Accepted);
        Press(CampaignBattleCommand.Right);
        Press();
        Assert.Equal("Message", menu.Phase);
        Assert.Contains("Bag", menu.Snapshot.Message);
        Press();
        Press(CampaignBattleCommand.Left);
        Press(CampaignBattleCommand.Down);
        Press();
        Assert.Equal("Message", menu.Phase);
        Assert.Contains("Switching", menu.Snapshot.Message);
        Press();
        Press(CampaignBattleCommand.Up);
        Press();
        Press();
        Assert.Equal(EncounterOutcome.OpponentEscaped, battle.Outcome);
        Assert.Contains("fled", menu.Snapshot.Message);
        Assert.Equal(before, battle.RandomState);
        Assert.Equal(lead.Moves[0].CurrentPp, party.Active!.Moves[0].CurrentPp);
        Assert.Equal(lead.Pokemon.Experience, party.Active.Pokemon.Experience);
        Press();
        Assert.Equal("Result", menu.Phase);
        Press();
        Assert.True(menu.ReturnRequested);

        void Press(CampaignBattleCommand command = CampaignBattleCommand.Confirm) =>
            Assert.True(menu.Handle(battle.Id, menu.Snapshot.Revision, command));
    }

    [Theory]
    [InlineData(SpeciesId.Treecko)]
    [InlineData(SpeciesId.Torchic)]
    [InlineData(SpeciesId.Mudkip)]
    public void FirstBattlePreservesMoveDrawsAndRewards(SpeciesId species)
    {
        var random = new Sfc32Random(41);
        var lead = CampaignBattleRules066.Create(species, 5, ref random);
        var opponent = CampaignBattleRules066.Create(SpeciesId.Zigzagoon, 2, ref random);
        var state = new ApplicationGameState(Party(), random.Capture());
        var encounter = new EncounterBattleSession067("test", state, opponent, new(0, 0),
            firstBattle: true, fleeOnLowPlayerHp: true);
        var previous = new PartyBattleSession(Party(), opponent.Pokemon, opponent.Moves.Select(m => (MoveId)m.MoveId),
            deferVictoryRewards: true, criticalOptions: new(FirstBattle: true));
        var move = (MoveId)lead.Moves[0].MoveId;
        for (int i = 0; i < 20 && previous.Phase == PartyBattlePhase.Active; i++)
        {
            var legal = previous.Battle.OpponentPp.Where(entry => entry.Value > 0).Select(entry => entry.Key).ToArray();
            var selected = legal[(int)(((uint)legal.Length * random.Next16()) >> 16)];
            previous.ResolveTurn(move, ref random, selected);
            var result = encounter.Submit(new(encounter.Id, encounter.Revision, EncounterActionKind.Move, move));
            Assert.True(result.Accepted, result.Reason);
            Assert.Equal(random.Capture(), encounter.RandomState);
            Assert.Equal(previous.Battle.PlayerHp, encounter.Battle.PlayerHp);
            Assert.Equal(previous.Battle.OpponentHp, encounter.Battle.OpponentHp);
        }
        Assert.Equal(EncounterOutcome.Won, encounter.Outcome);
        Assert.Equal(lead.Pokemon.Experience + CampaignBattleRules066.FirstWildExperience(opponent.Pokemon, lead.Pokemon),
            state.Party.Active!.Pokemon.Experience);
        Assert.Equal(CampaignBattleRules066.EnemyEvYield, state.Party.Active.Pokemon.EVs);

        PartyState Party()
        {
            var party = new PartyState([lead]);
            party.SelectActive(0);
            return party;
        }
    }

    [Fact]
    public void OpponentFlightCanOverrideTheLegacyEscapeBranch()
    {
        var plan = new EventWildBattlePlan(new(1, 2, false, false, false), 0, null, 1, 2);
        Assert.Equal(1, plan.ContinueAt(EventWildBattleOutcome.OpponentFled));
        var distinct = plan with { OpponentFled = 3 };
        Assert.Equal(1, distinct.ContinueAt(EventWildBattleOutcome.Escaped));
        Assert.Equal(3, distinct.ContinueAt(EventWildBattleOutcome.OpponentFled));
    }
}
