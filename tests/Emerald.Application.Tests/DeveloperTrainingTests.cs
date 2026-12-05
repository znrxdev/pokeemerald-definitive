using System.Text.Json;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DeveloperTrainingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RareCandyUsesTheForgetMenuBeforeCheckingEvolution(bool replace)
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.Evolution);
        int slot = session.Party.ActiveSlot;
        MoveState[] moves = [new((int)MoveId.Tackle, 13, 56), new((int)MoveId.Surf, 4, 15),
            new((int)MoveId.Growl, 12, 40), new((int)MoveId.Leer, 2, 30)];
        var before = session.Party.Active! with { Moves = moves, Nickname = "SPARK", CurrentHp = 5 };
        session.Party.SetSlot(slot, before);
        ushort candies = session.GameState.Inventory.Count(ItemId.RareCandy);
        var random = session.GameState.RandomState;

        session.UseDeveloperRareCandy(slot);

        Assert.Equal(candies - 1, session.GameState.Inventory.Count(ItemId.RareCandy));
        Assert.Throws<InvalidOperationException>(() => session.CaptureGameSave());
        Assert.Throws<InvalidOperationException>(() => session.UseDeveloperRareCandy(slot));
        var choice = Advance(session, EvolutionPhase105.YesNo)!;
        var leveled = session.Party.Active!;
        Assert.Equal((SpeciesId.Treecko, (byte)16), (leveled.Pokemon.Species, leveled.Pokemon.Level));
        Assert.Equal(MinimumExperience(leveled, 16), leveled.Pokemon.Experience);
        Assert.Equal(before.MaxHp - before.CurrentHp, leveled.MaxHp - leveled.CurrentHp);
        Assert.Equal(before.Origin005, leveled.Origin005);
        Assert.Equal(before.OriginalTrainerId, leveled.OriginalTrainerId);
        Assert.Equal(moves, leveled.Moves);
        Assert.Equal(random, session.GameState.RandomState);

        if (replace)
        {
            choice.Handle(CampaignMenuCommand001.Confirm);
            Assert.NotNull(choice.MoveSummary?.Summary?.LearningMove);
            choice.Handle(CampaignMenuCommand001.Down);
            choice.Handle(CampaignMenuCommand001.Confirm);
            Assert.Equal(EvolutionPhase105.CannotForget, choice.Phase);
            Assert.Equal(moves, session.Party.Active!.Moves);
            Advance(session, EvolutionPhase105.Summary);
            choice.Handle(CampaignMenuCommand001.Up);
            choice.Handle(CampaignMenuCommand001.Confirm);
            Assert.Equal(EvolutionPhase105.ForgetCount, choice.Phase);
        }
        else choice.Handle(CampaignMenuCommand001.Cancel);

        var evolution = Advance(session, EvolutionPhase105.FadeIn)!;
        Assert.Equal(SpeciesId.Grovyle, evolution.Proposal.After.Pokemon.Species);
        if (replace)
        {
            byte pp = MoveCatalog.Get(MoveId.Pursuit).Pp;
            Assert.Equal(new MoveState((int)MoveId.Pursuit, pp, pp), session.Party.Active!.Moves[0]);
            Assert.Equal(moves.Skip(1), session.Party.Active.Moves.Skip(1));
        }
        else Assert.Equal(moves, session.Party.Active!.Moves);

        Advance(session, cancelEvolutionAt: replace ? null : 263);
        var settled = session.Party.Active!;
        Assert.Equal(replace ? SpeciesId.Grovyle : SpeciesId.Treecko, settled.Pokemon.Species);
        Assert.Equal(before.Personality, settled.Personality);
        Assert.Equal(candies - 1, session.GameState.Inventory.Count(ItemId.RareCandy));
        Assert.Null(session.SaveBlockedReason);
        AssertPersisted(session, slot);
    }

    [Fact]
    public void GivingExperienceUsesTheGrowthCurveAndOffersEveryMoveAcrossLevels()
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.Evolution);
        const int slot = 2;
        var before = session.Party.Slots[slot]!;
        ushort candy = session.GameState.Inventory.Count(ItemId.RareCandy);
        uint target = MinimumExperience(before, 19) + 3;
        session.GiveDeveloperExperience(slot, target - before.Pokemon.Experience);

        Assert.True(session.EvolutionOwnsInput105);
        Advance(session, cancelEvolutionAt: 263);
        var trained = session.Party.Slots[slot]!;
        Assert.Equal(((byte)19, target), (trained.Pokemon.Level, trained.Pokemon.Experience));
        Assert.Equal(SpeciesId.Torchic, trained.Pokemon.Species);
        Assert.Equal(new[] { MoveId.Ember, MoveId.FireSpin, MoveId.Peck, MoveId.SandAttack },
            trained.Moves.Select(move => (MoveId)move.MoveId));
        Assert.Equal(0, session.Party.ActiveSlot);
        Assert.Equal(candy, session.GameState.Inventory.Count(ItemId.RareCandy));

        session.SetDeveloperLevel(slot, 99);
        uint almostCap = session.Party.Slots[slot]!.Pokemon.Experience;
        session.GiveDeveloperExperience(slot, 1);
        Assert.Equal(almostCap + 1, session.Party.Slots[slot]!.Pokemon.Experience);
        Assert.False(session.EvolutionOwnsInput105);
        session.GiveDeveloperExperience(slot, uint.MaxValue);
        Advance(session, cancelEvolutionAt: 263);
        Assert.Equal(((byte)100, MinimumExperience(before, 100)),
            (session.Party.Slots[slot]!.Pokemon.Level, session.Party.Slots[slot]!.Pokemon.Experience));
        Assert.Throws<InvalidOperationException>(() => session.GiveDeveloperExperience(slot, 1));
        Assert.Throws<InvalidOperationException>(() => session.UseDeveloperRareCandy(slot));
        Assert.Equal(candy, session.GameState.Inventory.Count(ItemId.RareCandy));
        AssertPersisted(session, slot);
    }

    [Fact]
    public void DirectLevelEditingPreservesIdentityMovesConditionsAndValidHp()
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.Evolution);
        int slot = session.Party.ActiveSlot;
        var original = session.Party.Active! with { CurrentHp = 1, Status = new(PrimaryStatusCondition.Burn) };
        session.Party.SetSlot(slot, original);
        var rng = session.GameState.RandomState;

        session.SetDeveloperLevel(slot, 18);
        var raised = session.Party.Active!;
        Assert.Equal(original.Pokemon with { Level = 18, Experience = MinimumExperience(original, 18) }, raised.Pokemon);
        Assert.Equal(original.MaxHp - original.CurrentHp, raised.MaxHp - raised.CurrentHp);
        Assert.Equal(original with { Pokemon = raised.Pokemon, CurrentHp = raised.CurrentHp }, raised);
        Assert.False(session.EvolutionOwnsInput105);

        session.Party.SetSlot(slot, raised with { CurrentHp = 1 });
        session.SetDeveloperLevel(slot, 15);
        Assert.Equal(1, session.Party.Active!.CurrentHp);
        Assert.Equal(MinimumExperience(original, 15), session.Party.Active.Pokemon.Experience);
        var reserve = session.Party.Slots[1]! with { CurrentHp = 0 };
        session.Party.SetSlot(1, reserve);
        session.SetDeveloperLevel(1, 20);
        Assert.True(session.Party.Slots[1]!.IsFainted);
        Assert.Throws<InvalidOperationException>(() => session.SetDeveloperLevel(slot, 14));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SetDeveloperLevel(slot, 101));
        Assert.Equal(rng, session.GameState.RandomState);
        AssertPersisted(session, 1);
    }

    [Fact]
    public void RejectedCandyAndExperienceLeaveTheSelectedMemberAndBagAlone()
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.Evolution);
        int slot = session.Party.ActiveSlot;
        var before = session.Party.Active!;
        var bag = session.GameState.Inventory;
        Assert.True(bag.TryRemove(ItemId.RareCandy, bag.Count(ItemId.RareCandy)));
        Assert.Throws<InvalidOperationException>(() => session.UseDeveloperRareCandy(slot));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.GiveDeveloperExperience(slot, 0));
        Assert.Same(before, session.Party.Active);
        Assert.False(session.EvolutionOwnsInput105);
        Assert.Equal(0, bag.Count(ItemId.RareCandy));
    }

    [Fact]
    public void IndividualTreatmentsChangeOnlyTheirOwnField()
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.General);
        var injured = session.Party.Active! with
        {
            CurrentHp = 5, Status = new(PrimaryStatusCondition.Paralysis),
            Moves = [new((int)MoveId.Tackle, 11, 56)]
        };
        var fainted = session.Party.Slots[1]! with { CurrentHp = 0 };
        session.Party.SetSlot(0, injured);
        session.Party.SetSlot(1, fainted);
        session.RestoreDeveloperPartyHp();
        Assert.Equal(injured with { CurrentHp = injured.MaxHp }, session.Party.Slots[0]);
        Assert.Same(fainted, session.Party.Slots[1]);
        session.ClearDeveloperPartyStatus();
        Assert.Equal(injured with { CurrentHp = injured.MaxHp, Status = default }, session.Party.Slots[0]);
        session.RestoreDeveloperPartyPp();
        Assert.Equal(new MoveState((int)MoveId.Tackle, 56, 56), Assert.Single(session.Party.Slots[0]!.Moves));
        Assert.True(session.Party.Slots[1]!.IsFainted);
        session.ReviveDeveloperParty();
        Assert.Equal(fainted.MaxHp / 2, session.Party.Slots[1]!.CurrentHp);
    }

    internal static EvolutionScene105? Advance(TraversalSession session, EvolutionPhase105? target = null,
        int? cancelEvolutionAt = null)
    {
        session.StartEvolutionScene105();
        for (int tick = 0; tick < 6000 && session.Evolution105 is { } scene; tick++)
        {
            if (scene.Phase == target) return scene;
            if (scene.WaitingForConfirmation) scene.Handle(CampaignMenuCommand001.Confirm);
            bool effect = scene.Phase == EvolutionPhase105.Transformation &&
                scene.AnimationTick == SourceEvolutionPresentation105.ExpSoundTick;
            session.TickEvolution105(new(scene.Cues.Count, effect, false), scene.AnimationTick + 1 == cancelEvolutionAt);
        }
        Assert.Null(target);
        Assert.False(session.EvolutionOwnsInput105);
        return null;
    }

    private static uint MinimumExperience(PartyPokemon member, byte level) =>
        ExperienceTables.For(SpeciesCatalog.Get(member.Pokemon.Species).GrowthRate, level);

    private static void AssertPersisted(TraversalSession session, int slot)
    {
        var save = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(session));
        var loaded = session.CreateGameSaveCandidate(save, advanceBerryTime002: false);
        Assert.Equal(JsonSerializer.Serialize(session.Party.Slots[slot]), JsonSerializer.Serialize(loaded.Party.Slots[slot]));
    }
}
