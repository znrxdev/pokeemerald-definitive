using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DayCareEggTests
{
    [Fact]
    public void BreedingClockAndEggSurviveWithdrawalsAndTwoReloads()
    {
        var game = NewPair();
        var state = game.GameState;
        Assert.True(state.DayCare.CanProduceEgg);
        Steps(state, 254);
        Assert.Null(state.DayCare.PendingEgg);
        var resumed = Reload(game);
        var egg = Generate(state);
        var replay = Generate(resumed.GameState);
        Assert.Equal(egg.Personality, replay.Personality);
        Assert.Equal(egg.Values, replay.Values);
        Assert.Equal(state.RandomState, resumed.GameState.RandomState);
        Assert.Equal(SpeciesId.Treecko, egg.Species);
        Assert.Contains((ushort)MoveId.Absorb, egg.Moves);
        Assert.Equal(state.PlayerIdentity!.OriginalTrainerId, egg.TrainerId);
        Assert.True(state.OwnsPokemon(egg.Personality));
        Assert.DoesNotContain(state.Party.Slots, item => item?.Personality == egg.Personality);
        Steps(state, 1024);
        Assert.Same(egg, state.DayCare.PendingEgg);
        Assert.Equal(DayCareResult.Success, state.DayCare.Withdraw(0));
        var restored = Reload(game);
        Assert.Equal(egg.Personality, restored.GameState.DayCare.PendingEgg!.Personality);
        Assert.Equal(DayCareResult.Success, restored.GameState.DayCare.CollectEgg());
        Assert.Equal(DayCareResult.NoEgg, restored.GameState.DayCare.CollectEgg());
        Steps(restored.GameState, 127);
        var second = Reload(restored);
        var progress = second.GameState.DayCare.Incubation!;
        Assert.Equal(127, progress.Steps);
        Assert.Equal(20, progress.Cycles);
        Assert.False(progress.Ready);
        Steps(second.GameState, 1);
        Assert.Equal(19, second.GameState.DayCare.Incubation!.Cycles);
    }

    [Fact]
    public void ReadyEggWaitsForPartySpaceThenHatchesOnlyOnceOnAFreeFieldTick()
    {
        var game = NewPair();
        var state = game.GameState;
        var egg = Generate(state);
        var random = new Sfc32Random(76);
        while (state.Party.Count < PartyState.MaxPartySize)
            state.Party.Add(SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Wingull, 4, ref random));
        Assert.Equal(DayCareResult.PartyFull, state.DayCare.CollectEgg());
        Assert.Same(egg, state.DayCare.PendingEgg);
        var last = state.Party.Slots[5]!;
        state.Party.RemoveAndCompact(5);
        Assert.Equal(DayCareResult.Success, state.DayCare.CollectEgg());
        state.Party.Add(last);
        Steps(state, 21 * BreedingRules.CycleLength - 1);
        Assert.False(state.DayCare.Incubation!.Ready);
        Steps(state, 1);
        Assert.True(state.DayCare.Incubation!.Ready);
        game.Tick(null);
        Assert.False(game.Events!.IsActive);
        Assert.Equal(DayCareResult.AlreadyCarrying, state.DayCare.CollectEgg());
        state.Party.RemoveAndCompact(5);
        var loaded = Reload(game);
        loaded.Tick(null);
        var events = loaded.Events!;
        Assert.Contains("hatched", events.Snapshot.Dialogue!.Text);
        Assert.NotNull(loaded.SaveBlockedReason);
        Assert.Null(loaded.GameState.DayCare.Incubation);
        var child = Assert.Single(loaded.Party.Slots.OfType<PartyPokemon>(), mon => mon.Personality == egg.Personality);
        Assert.Equal(egg.TrainerId, child.OriginalTrainerId);
        Assert.Equal(egg.Values, child.Pokemon.IVs);
        Assert.Equal(1, child.Pokemon.Level);
        Assert.Equal(loaded.PlayerName, child.Origin005!.TrainerName);
        Assert.True(child.Origin005.Hatched);
        Assert.False(child.Origin005.IsEgg);
        Assert.Equal(120, child.Origin005.Friendship);
        Assert.Contains(egg.Species, loaded.GameState.CampaignServices!.Acquisition!.Pokedex!.Caught);
        for (int press = 0; press < 4 && events.Snapshot.Dialogue is { } page; press++)
        {
            Assert.True(events.Confirm(events.Snapshot.ExecutionId!, page.Revision).Accepted);
            loaded.Tick(null);
        }
        for (int tick = 0; tick < 8; tick++)
            loaded.Tick(null);
        Assert.Null(loaded.SaveBlockedReason);
        var after = Reload(loaded);
        after.Tick(null);
        Assert.False(after.Events!.IsActive);
        Assert.Single(after.Party.Slots.OfType<PartyPokemon>(), member => member.Origin005?.Hatched == true);
    }

    [Fact]
    public void WrongOwnerDuplicateIdentityInvalidCycleAndForeignMovesAreRejectedWithoutChangingTheGame()
    {
        var game = NewPair();
        var state = game.GameState;
        var egg = Generate(state);
        Assert.Equal(DayCareResult.Success, state.DayCare.CollectEgg());
        var save = game.CaptureSaveState();
        var breeding = save.Campaign!.Breeding!;
        var carried = breeding.Carried!;
        void Reject(SavedBreeding bad) => Assert.Throws<InvalidDataException>(() =>
            game.CreateGameSaveCandidate(save with { Campaign = save.Campaign with { Breeding = bad } }, false));
        Reject(breeding with { Pending = egg });
        Reject(breeding with { Pending = egg with { Personality = state.Party.Active!.Personality } });
        Reject(breeding with { Carried = carried with { Egg = egg with { TrainerId = egg.TrainerId + 1 } } });
        Reject(breeding with { Carried = carried with { Egg = egg with { Moves = [(ushort)MoveId.Surf] } } });
        Reject(breeding with { Carried = carried with { Cycles = 21 } });
        Reject(breeding with { Carried = carried with { Ready = true } });
        Reject(breeding with { Carried = carried with { Steps = 128 } });
        Assert.Same(egg, state.DayCare.CarriedEgg);
        Assert.Null(state.DayCare.PendingEgg);
    }

    [Fact]
    public void IncompatiblePairCannotGenerateOrConsumeRandomness()
    {
        var game = NewPair(compatible: false);
        var state = game.GameState;
        var before = state.RandomState;
        Steps(state, 4096);
        Assert.Equal(before, state.RandomState);
        Assert.False(state.DayCare.CanProduceEgg);
        Assert.Null(state.DayCare.PendingEgg);
    }

    private static TraversalSession Reload(TraversalSession game) =>
        game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)), false);

    private static TraversalSession NewPair(bool compatible = true)
    {
        var game = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(game);
        var state = game.GameState;
        var random = new Sfc32Random(117);
        foreach (uint personality in new uint[] { 0x100, compatible ? 0x1ffu : 0x200u, 0x300 })
        {
            var member = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 6, ref random);
            state.Party.Add(member with { Personality = personality, OriginalTrainerId = state.PlayerIdentity!.OriginalTrainerId });
        }
        state.Party.SelectActive(2);
        Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(0));
        Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(0));
        return game;
    }

    private static DayCareEgg Generate(ApplicationGameState state)
    {
        for (int step = 0; step < 8192 && state.DayCare.PendingEgg is null; step++)
            state.DayCare.CountStep();
        return Assert.IsType<DayCareEgg>(state.DayCare.PendingEgg);
    }

    private static void Steps(ApplicationGameState state, int count)
    {
        for (int step = 0; step < count; step++)
            state.DayCare.CountStep();
    }
}
