using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class MegaBattleMenuTests
{
    private static readonly BattleFormRule ManectricForm = Assert.Single(ReviewedMegaForms.Rules);

    [Fact]
    public void ShiftSelectsTheFormAndConfirmCommitsItBeforeTheMoves()
    {
        var (state, encounter, menu) = Encounter(SpeciesId.Taillow, 25, MoveId.Tackle);
        var member = state.Party.Active!;
        Assert.True(encounter.Battle.Player.CalculateStats().Speed < encounter.Battle.Opponent.CalculateStats().Speed);

        var random = state.RandomState;
        Press(menu, CampaignBattleCommand.Confirm);
        var moves = menu.Snapshot;
        Assert.True(moves.MegaAvailable);
        Press(menu, CampaignBattleCommand.ToggleMega);
        Assert.True(menu.Snapshot.MegaSelected);
        Assert.False(menu.Handle(moves.ExecutionId, moves.Revision, CampaignBattleCommand.Confirm));
        Assert.Equal(random, state.RandomState);
        Assert.Equal(member, state.Party.Active);
        Assert.Empty(menu.Results);

        var before = menu.Snapshot;
        Press(menu, CampaignBattleCommand.Confirm);
        var result = Assert.Single(menu.Results);
        Assert.True(result.Accepted, result.Reason);
        var turn = Assert.IsType<TurnResult>(result.Turn);
        var form = Assert.IsType<BattleFormChange>(turn.PlayerFormChange);
        Assert.Equal(ManectricForm.FormSpecies, form.FormSpecies);
        Assert.Equal(SourceEntryRules067.IntimidateAbility, form.FormAbility);
        Assert.Equal(new[] { true, false }, turn.PlayerActionOrder003);
        Assert.Equal(5, encounter.Battle.OpponentStages[Stat.Attack]);
        Assert.Equal(member.MaxHp, encounter.Battle.Player.CalculateStats().Hp);
        Assert.Equal(member.Pokemon, state.Party.Active!.Pokemon);
        Assert.Equal(member.Personality, state.Party.Active.Personality);
        Assert.Equal(ItemId.Manectite, state.Party.Active.HeldItem);
        Assert.Equal(member.Moves[0].CurrentPp - 1, state.Party.Active.Moves[0].CurrentPp);
        Assert.Equal(1, state.Inventory.Count(ItemId.MegaRing));

        var playback = new BattleVisualPlayback003();
        playback.Observe(before, false);
        playback.CompleteForTest();
        playback.Commit(before, menu.Snapshot, turn);
        var clips = playback.Pending.ToList();
        Assert.Equal(BattleVisualKind003.FormChange, clips[0].Kind);
        Assert.Contains(clips, clip => clip.MessageTag008 == "MegaAbilityStat");
        Assert.True(clips.FindIndex(clip => clip.Kind == BattleVisualKind003.Move) > 0);
        Assert.Equal(SpeciesId.Manectric, playback.Sample.Snapshot!.Player);
        playback.Advance(clips[0].Duration / 2);
        Assert.Equal(ManectricForm.FormSpecies, playback.Sample.Snapshot!.Player);

        Press(menu, CampaignBattleCommand.Confirm);
        Press(menu, CampaignBattleCommand.Confirm);
        Assert.False(menu.Snapshot.MegaAvailable);
        Assert.False(menu.Handle(menu.Snapshot.ExecutionId, menu.Snapshot.Revision, CampaignBattleCommand.ToggleMega));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void ChoiceRequiresRingMatchingStoneAndCompatibleArt(bool ring, bool stone, bool art)
    {
        var (state, encounter, menu) = Encounter(SpeciesId.Taillow, 25, MoveId.Tackle, ring, stone, art);
        Press(menu, CampaignBattleCommand.Confirm);
        Assert.False(menu.Snapshot.MegaAvailable);
        var random = state.RandomState;
        var rejected = encounter.Submit(new(encounter.Id, encounter.Revision, EncounterActionKind.Move, MoveId.Tackle)
            { ActivateForm = true });
        Assert.False(rejected.Accepted);
        Assert.Equal(random, state.RandomState);
        Assert.Equal(SpeciesId.Manectric, encounter.Battle.Player.Species);
    }

    [Fact]
    public void VictoryAwardsTheOrdinarySpeciesExperienceAndANewBattleStartsInBaseForm()
    {
        var (state, encounter, menu) = Encounter(SpeciesId.Zigzagoon, 3, MoveId.Thunderbolt);
        var original = state.Party.Active!;
        Press(menu, CampaignBattleCommand.Confirm);
        Press(menu, CampaignBattleCommand.ToggleMega);
        Press(menu, CampaignBattleCommand.Confirm);
        Assert.Equal(EncounterOutcome.Won, encounter.Outcome);
        Assert.False(encounter.RewardsPending);
        Assert.True(state.Party.Active!.Pokemon.Experience > original.Pokemon.Experience);
        Assert.Equal(SpeciesId.Manectric, state.Party.Active.Pokemon.Species);
        Assert.Equal(original.Pokemon.AbilityId, state.Party.Active.Pokemon.AbilityId);

        var next = new EncounterBattleSession067("next", state, Member(4, SpeciesId.Zigzagoon, 3, MoveId.Tackle), new(0, 0));
        Assert.Equal(SpeciesId.Manectric, next.Battle.Player.Species);
        Assert.True(next.CanChooseBattleForm);
    }

    [Fact]
    public void TheOrdinaryTrainerMenuCommitsTheSameFormTurn()
    {
        var lead = Member(1, SpeciesId.Manectric, 20, MoveId.Harden, ItemId.Manectite);
        var session = TrainerSwitchUi002Tests.Session(state =>
        {
            state.Party.SetSlot(0, lead);
            state.Party.SelectActive(0);
            Assert.True(state.Inventory.TryAdd(ItemId.MegaRing, 1));
            state.ConfigureBattleForms(ReviewedMegaForms.Rules);
        });
        var events = session.Events!;
        var menu = new TrainerBattleMenu098(events);
        PressTrainer(CampaignBattleCommand.Confirm);
        Assert.True(menu.Snapshot!.MegaAvailable);
        PressTrainer(CampaignBattleCommand.ToggleMega);
        PressTrainer(CampaignBattleCommand.Confirm);
        var battle = events.TrainerBattles!.ActiveSession!;
        Assert.Equal(ManectricForm.FormSpecies, battle.LastResolvedTurn!.Value.PlayerFormChange!.FormSpecies);
        Assert.Equal(lead.Pokemon, session.Party.Active!.Pokemon);
        Assert.Equal(lead.Personality, session.Party.Active.Personality);

        void PressTrainer(CampaignBattleCommand command)
        {
            var model = menu.Snapshot!;
            Assert.True(menu.Handle(model.ExecutionId, model.Revision, command));
        }
    }

    private static (ApplicationGameState State, EncounterBattleSession067 Encounter, EncounterBattleMenu067 Menu) Encounter(
        SpeciesId foe, byte foeLevel, MoveId move, bool ring = true, bool stone = true, bool art = true)
    {
        var lead = Member(1, SpeciesId.Manectric, 20, move, stone ? ItemId.Manectite : null);
        var party = new PartyState([lead]);
        party.SelectActive(0);
        var state = new ApplicationGameState(party, new Sfc32Random(61).Capture(), inventory: InventoryState.CreateSourcePockets133());
        if (ring) Assert.True(state.Inventory.TryAdd(ItemId.MegaRing, 1));
        state.ConfigureBattleForms(ReviewedMegaForms.Rules, (_, _) => art);
        var encounter = new EncounterBattleSession067("mega", state, Member(2, foe, foeLevel, MoveId.Harden), new(0, 0));
        return (state, encounter, new(encounter));
    }

    private static PartyPokemon Member(uint identity, SpeciesId species, byte level, MoveId move, ItemId? item = null)
    {
        var facts = SpeciesCatalog.Get(species);
        var pokemon = new PersistentPokemon(species, level, ExperienceTables.For(facts.GrowthRate, level),
            NatureId.Hardy, IndividualValues.Max, default, (ushort)facts.Abilities[0]);
        byte pp = MoveCatalog.Get(move).Pp;
        return PartyPokemon.Create(identity, pokemon, [new((int)move, pp, pp)], heldItem: item);
    }

    private static void Press(EncounterBattleMenu067 menu, CampaignBattleCommand command)
    {
        var model = menu.Snapshot;
        Assert.True(menu.Handle(model.ExecutionId, model.Revision, command));
    }
}
