using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class Route102Land002Tests
{
    // Reviewed against gWildMonHeaders in the frozen Expansion source.
    private static readonly (SpeciesId Species, byte Level, int Upper)[] Slots =
    [
        (SpeciesId.Poochyena,3,20), (SpeciesId.Wurmple,3,40), (SpeciesId.Poochyena,4,50),
        (SpeciesId.Wurmple,4,60), (SpeciesId.Lotad,3,70), (SpeciesId.Lotad,4,80),
        (SpeciesId.Zigzagoon,3,85), (SpeciesId.Zigzagoon,3,90), (SpeciesId.Zigzagoon,4,94),
        (SpeciesId.Ralts,4,98), (SpeciesId.Zigzagoon,4,99), (SpeciesId.Seedot,3,100)
    ];

    [Fact]
    public void SourceSlotsAndHeldItemsProduceRealEncountersWithTheExistingRngAndBattle()
    {
        var leadRng = new Sfc32Random(3);
        var lead = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref leadRng);
        var covered = new HashSet<int>();
        var rareHerbs = new HashSet<ItemId>();
        for (uint seed = 1; seed < 100_000 && (covered.Count != 12 || rareHerbs.Count != 2); seed++)
        {
            var before = new Sfc32State(0, 0, seed, 1, 1);
            for (int warmup = 0; warmup < 16; warmup++) _ = ReferenceNext(ref before);
            var after = before;
            int rate = Reference16(ref after) % 2880;
            if (rate >= 320) continue;
            int slotRoll = Reference16(ref after) % 100;
            int index = Array.FindIndex(Slots, slot => slotRoll < slot.Upper);
            var expected = Slots[index];
            _ = Reference16(ref after); // One RNG draw even when the level range is 1.
            uint pid = ReferenceNext(ref after);
            uint iv = ReferenceNext(ref after);
            int itemRoll = Reference16(ref after) % 100;
            ItemId? held = ExpectedHeldItem(expected.Species, itemRoll);
            bool newHerb = held is ItemId.MentalHerb or ItemId.PowerHerb && rareHerbs.Add(held.Value);
            if (!covered.Add(index) && !newHerb) continue;

            var party = new PartyState();
            party.Add(lead);
            party.SelectActive(0);
            var game = new ApplicationGameState(party, before);
            var encounters = new LandWildEncounter067(game);
            for (int i = 0; i < 4; i++)
            {
                var immune = encounters.Step("MAP_ROUTE102", 2, lead);
                Assert.Equal(WildStepStatus.Immunity, immune.Status);
                Assert.Equal(before, immune.After);
            }
            var result = encounters.Step("MAP_ROUTE102", 2, lead);
            Assert.Equal(WildStepStatus.Encountered, result.Status);
            Assert.Equal((rate, slotRoll, index), (result.RateRoll, result.SlotRoll, result.Slot));
            Assert.Null(result.TileRoll);
            Assert.Equal(before, result.Before);
            Assert.Equal(after, result.After);
            Assert.Equal(after, game.RandomState);
            var opponent = Assert.IsType<PartyPokemon>(result.Opponent);
            Assert.Equal((expected.Species, expected.Level, pid, (NatureId)(pid % 25), held),
                (opponent.Pokemon.Species, opponent.Pokemon.Level, opponent.Personality, opponent.Pokemon.Nature, opponent.HeldItem));
            Assert.Equal(new IndividualValues((byte)(iv & 31), (byte)(iv >> 5 & 31),
                (byte)(iv >> 10 & 31), (byte)(iv >> 16 & 31), (byte)(iv >> 21 & 31),
                (byte)(iv >> 26 & 31)), opponent.Pokemon.IVs);
            if (expected.Species == SpeciesId.Ralts)
            {
                Assert.Equal(new[] { 45, 574, 104 }, opponent.Moves.Select(move => move.MoveId));
                Assert.Equal((pid & 1) == 0 ? (ushort)28 : (ushort)36, opponent.Pokemon.AbilityId);
            }

            var battle = new EncounterBattleSession067("route102:" + seed, game, opponent, new(0, 0, false));
            var move = lead.Moves[0];
            var action = battle.Submit(new(battle.Id, battle.Revision, EncounterActionKind.Move,
                (MoveId)move.MoveId));
            Assert.True(action.Accepted, action.Reason);
            Assert.NotNull(action.Turn);
            Assert.Equal(move.CurrentPp - 1, game.Party.Active!.Moves[0].CurrentPp);
            if (expected.Species == SpeciesId.Ralts)
            {
                Assert.Equal(MoveId.DisarmingVoice, action.Turn!.Value.Opponent.Move);
                Assert.Equal(14, battle.Battle.OpponentPp[MoveId.DisarmingVoice]);
            }
        }
        Assert.Equal(Enumerable.Range(0, 12), covered.Order());
        Assert.Equal(2, rareHerbs.Count);
        Assert.Equal((ushort)17, LandWildEncounter067.RegionMapSection("MAP_ROUTE102"));
    }

    [Theory]
    [InlineData(22)]
    [InlineData(51)]
    public void LowLevelDeterrenceDrawsAfterLevelAndBeforeBuildingThePokemon(ushort ability)
    {
        var creation = new Sfc32Random(3);
        var lead = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref creation);
        lead = lead with
        {
            Pokemon = lead.Pokemon with { AbilityId = ability, Level = 10,
                Experience = ExperienceTables.For(SpeciesCatalog.Get(SpeciesId.Mudkip).GrowthRate, 10) }
        };
        var outcomes = new HashSet<WildStepStatus>();
        for (uint seed = 1; seed < 3000 && outcomes.Count < 2; seed++)
        {
            var before = new Sfc32State(0, 0, seed, 1, 1);
            for (int i = 0; i < 16; i++) _ = ReferenceNext(ref before);
            var expected = before;
            if (Reference16(ref expected) % 2880 >= 320) continue;
            _ = Reference16(ref expected); // slot
            _ = Reference16(ref expected); // level
            bool repelled = Reference16(ref expected) % 2 == 0;
            if (!repelled)
                for (int i = 0; i < 3; i++) _ = ReferenceNext(ref expected); // PID, IV, item
            var session = new LandWildEncounter067(new ApplicationGameState(new PartyState(), before));
            for (int i = 0; i < 4; i++) _ = session.Step("MAP_ROUTE102", 2, lead);
            var result = session.Step("MAP_ROUTE102", 2, lead);
            Assert.Equal(repelled ? WildStepStatus.NoEncounter : WildStepStatus.Encountered, result.Status);
            Assert.Equal(expected, result.After);
            Assert.Equal(repelled, result.Opponent is null);
            outcomes.Add(result.Status);
        }
        Assert.Equal(2, outcomes.Count);
    }

    [Fact]
    public void GenNineSynchronizeIsInertForOrdinaryEncounters()
    {
        var rng = new Sfc32Random(3);
        var lead = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref rng);
        var regular = new LandWildEncounter067(new ApplicationGameState(new PartyState(), rng.Capture()));
        var synchronize = new LandWildEncounter067(new ApplicationGameState(new PartyState(), rng.Capture()));
        var synchronizedLead = lead with { Pokemon = lead.Pokemon with { AbilityId = 28, Nature = NatureId.Adamant } };
        for (int i = 0; i < 1000; i++)
        {
            var expected = regular.Step("MAP_ROUTE102", 2, lead);
            var result = synchronize.Step("MAP_ROUTE102", 2, synchronizedLead);
            Assert.Equal(expected.Status, result.Status);
            Assert.Equal(expected.After, result.After);
            if (result.Opponent is not {} opponent || opponent.Pokemon.Nature == NatureId.Adamant) continue;
            Assert.Equal(expected.Opponent!.Personality, opponent.Personality);
            return;
        }
        Assert.Fail("Expected an encounter whose nature differs from the lead.");
    }

    [Theory]
    [InlineData(183, 37)]
    [InlineData(183, 47)]
    [InlineData(183, 157)]
    [InlineData(262, SourceSpeciesAbilityRules110.Moxie)]
    public void BattleOnlyAbilitiesDoNotBlockOrModifyAnOrdinaryLandEncounter(ushort species, ushort ability)
    {
        var profile = SpeciesCatalog.Get((SpeciesId)species);
        var lead = PartyPokemon.Create(68608314,
            new(profile.Id, 8, ExperienceTables.For(profile.GrowthRate, 8), NatureId.Naughty, default, default, ability),
            [new((int)MoveId.Tackle, 35, 35)]);
        for (uint seed = 1; seed < 1000; seed++)
        {
            var before = new Sfc32State(0, 0, seed, 1, 1);
            for (int i = 0; i < 16; i++) _ = ReferenceNext(ref before);
            var expected = before;
            int rate = Reference16(ref expected) % 2880;
            if (rate >= 320) continue;
            int slotRoll = Reference16(ref expected) % 100;
            int slot = Array.FindIndex(Slots, row => slotRoll < row.Upper);
            _ = Reference16(ref expected); // level, including fixed-level slots
            uint pid = ReferenceNext(ref expected);
            _ = ReferenceNext(ref expected); // IV
            _ = Reference16(ref expected); // held item
            var field = new LandWildEncounter067(new ApplicationGameState(new PartyState(), before));
            for (int i = 0; i < 4; i++)
                Assert.Equal(WildStepStatus.Immunity, field.Step("MAP_ROUTE102", 2, lead).Status);
            var encounter = field.Step("MAP_ROUTE102", 2, lead);
            Assert.Equal(WildStepStatus.Encountered, encounter.Status);
            Assert.Equal((rate, slotRoll, slot), (encounter.RateRoll, encounter.SlotRoll, encounter.Slot));
            Assert.Equal((Slots[slot].Species, Slots[slot].Level, pid),
                (encounter.Opponent!.Pokemon.Species, encounter.Opponent.Pokemon.Level, encounter.Opponent.Personality));
            Assert.Equal(expected, encounter.After);
            return;
        }
        Assert.Fail("Expected the independent source encounter vector to admit a slot.");
    }

    private static ItemId? ExpectedHeldItem(SpeciesId species, int roll)
        => (species, roll) switch
        {
            (SpeciesId.Zigzagoon, >= 95) => ItemId.Revive,
            (SpeciesId.Zigzagoon, >= 45) => ItemId.Potion,
            (SpeciesId.Wurmple, >= 95) => ItemId.BrightPowder,
            (SpeciesId.Wurmple, >= 45) => ItemId.PechaBerry,
            (SpeciesId.Lotad, >= 95) => ItemId.MentalHerb,
            (SpeciesId.Seedot, >= 95) => ItemId.PowerHerb,
            _ => null
        };

    private static uint ReferenceNext(ref Sfc32State state)
    {
        ulong result = (ulong)state.A + state.B + state.Counter;
        ulong shifted = ((ulong)state.C * (1u << 21) & uint.MaxValue) | state.C / (1u << 11);
        state = new(state.B ^ state.B / 512, (uint)((ulong)state.C * 9 & uint.MaxValue),
            (uint)((shifted + result) & uint.MaxValue), (uint)(((ulong)state.Counter + 1) & uint.MaxValue), 1);
        return (uint)(result & uint.MaxValue);
    }

    private static int Reference16(ref Sfc32State state) => (int)(ReferenceNext(ref state) / 65536);
}
