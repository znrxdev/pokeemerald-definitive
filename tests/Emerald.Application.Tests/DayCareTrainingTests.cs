using Emerald.Battle;
using Emerald.Content;
using Emerald.Core;
using Emerald.Forge.Core;
using Emerald.World;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DayCareTrainingTests
{
    [Fact]
    public void TrainingRoundTripsAndReturnsTheSamePokemonWithItsLevelAndMove()
    {
        var game = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(game);
        var state = game.GameState;
        var trainee = AddPokemon(state, 2, "Fern");
        AddPokemon(state, 3, "Moss");
        AddPokemon(state, 4, "Leaf");
        var growth = SpeciesCatalog.Get(SpeciesId.Treecko).GrowthRate;
        uint nextLevel = ExperienceTables.For(growth, 6);
        state.Party.UpdateSlot(0, member => member with { Pokemon = member.Pokemon with { Experience = nextLevel - 1 } });

        Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(0));
        Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(0));
        Assert.Equal(DayCareResult.DayCareFull, state.DayCare.Deposit(0));
        Assert.True(state.OwnsPokemon(trainee.Personality));
        state.DayCare.CountStep();
        Assert.Equal(1, state.DayCare.Slots[0]!.LevelsGained);
        Assert.Equal(200u, state.DayCare.Slots[0]!.Cost);

        var candidate = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)), advanceBerryTime: false);
        var restored = candidate.GameState;
        Assert.Equal(trainee.Personality, restored.DayCare.Slots[0]!.Pokemon.Personality);
        Assert.Equal("Moss", restored.DayCare.Slots[1]!.Pokemon.Nickname);
        Assert.Equal(DayCareResult.Success, restored.DayCare.Withdraw(0));
        var returned = Assert.Single(restored.Party.Slots.OfType<PartyPokemon>(), member => member.Personality == trainee.Personality);
        Assert.Equal(trainee.Nickname, returned.Nickname);
        Assert.Equal(trainee.OriginalTrainerId, returned.OriginalTrainerId);
        Assert.Equal(trainee.Origin005, returned.Origin005);
        Assert.Equal(trainee.AbilitySlot105, returned.AbilitySlot105);
        Assert.Equal(6, returned.Pokemon.Level);
        Assert.Equal(nextLevel, returned.Pokemon.Experience);
        Assert.Contains(returned.Moves, slot => slot.MoveId == (int)MoveId.Absorb);
        Assert.Equal(2800u, restored.Wallet.Money);
        Assert.Null(restored.DayCare.Slots[0]);
    }

    [Fact]
    public void FailedTransactionsPreservePartyResidentsAndMoney()
    {
        var state = ApplicationGameState.Empty(1);
        var trainee = AddPokemon(state, 2, "Fern");
        Assert.Equal(DayCareResult.LastUsablePokemon, state.DayCare.Deposit(0));
        AddPokemon(state, 3, "Moss");
        Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(0));
        Assert.Equal(DayCareResult.NotEnoughMoney, state.DayCare.Withdraw(0));

        for (uint seed = 4; seed <= 8; seed++) AddPokemon(state, seed, $"Test{seed}");
        Assert.Equal(DayCareResult.PartyFull, state.DayCare.Withdraw(0));
        Assert.Equal(6, state.Party.Count);
        Assert.Equal(0u, state.Wallet.Money);
        Assert.Equal(trainee.Personality, state.DayCare.Slots[0]!.Pokemon.Personality);
    }

    [Fact]
    public void CompatibilityUsesSpeciesSexAndActualTrainerIdentity()
    {
        var game = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(game);
        var state = game.GameState;
        var female = AddPokemon(state, 2, "Fern") with { Personality = 0x100u };
        var male = AddPokemon(state, 3, "Moss") with { Personality = 0x1ffu };
        state.Party.UpdateSlot(0, _ => female);
        state.Party.UpdateSlot(1, _ => male);
        AddPokemon(state, 4, "Leaf");

        Assert.Equal((byte)20, BreedingRules.Find(SpeciesId.Treecko)!.HatchCycles);
        Assert.Equal(new ushort[] { 1, 14 }, BreedingRules.Find(SpeciesId.Treecko)!.Groups);
        Assert.Equal(BreedingCompatibility.Medium, BreedingRules.Compatibility(female, male));
        Assert.Equal(BreedingCompatibility.High, BreedingRules.Compatibility(female, male with { OriginalTrainerId = male.OriginalTrainerId + 1 }));
        Assert.Equal(BreedingCompatibility.Unknown, BreedingRules.Compatibility(female, male with { OriginalTrainerId = null }));
        Assert.Equal(BreedingCompatibility.Incompatible, BreedingRules.Compatibility(female, male with { Personality = 0x200u }));

        var random = new Sfc32Random(4);
        var wingull = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Wingull, 5, ref random) with { Personality = 0x2ffu };
        Assert.Equal(BreedingCompatibility.Incompatible, BreedingRules.Compatibility(female, wingull));

        Assert.Null(state.DayCare.Compatibility);
        Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(0));
        Assert.Equal(DayCareResult.Success, state.DayCare.Deposit(0));
        Assert.Equal(BreedingCompatibility.Medium, state.DayCare.Compatibility);
        var restored = game.CreateGameSaveCandidate(GameSaveSerializer.Decode(GameSaveSerializer.Encode(game)), advanceBerryTime: false).GameState;
        Assert.Equal(BreedingCompatibility.Medium, restored.DayCare.Compatibility);
        Assert.Equal(DayCareResult.Success, restored.DayCare.Withdraw(0));
        Assert.Null(restored.DayCare.Compatibility);
    }

    [Fact]
    public void AuthoredCounterCancelsAndReturnsFieldControl()
    {
        var map = new NativeMap("MAP_TRAINING", "Training", 4, 4, "test", new(1, 2),
            new NativeTerrain[16], [new("ground", false, Enumerable.Repeat("tile", 16).ToArray())])
        {
            Actors = [new("attendant", new(1, 1), NativeFacing.Down, "tile", "training")],
            Events = [new("training", [new DayCareAction()])],
            OnTransition = new("FLAG_LANDMARK_POKEMON_DAYCARE", [], [])
        };
        var project = new NativeProject(1, "training-test", "Training",
            [new("test", "test.png", "Synthetic fixture", [new("tile", 0, 0)])], [map]);
        project = NativeContentFiles.Parse<NativeProject>(NativeContentFiles.Encode(project));
        Assert.Empty(NativeContentValidation.Validate(project, _ => ForgePng.Write(new(16, 16, new byte[1024]))));
        var authored = NativeWorldAdapter.Adapt(project, new string('a', 64));
        var state = ApplicationGameState.Empty(1);
        AddPokemon(state, 2, "Fern");
        AddPokemon(state, 3, "Moss");
        var game = new TraversalSession(authored.Maps, map.Id, 1, 2, Facing.Up, eventContent: authored.Events, gameState: state);
        var events = game.Events!;

        for (int tick = 0; tick < 8; tick++) game.Tick(null);
        Assert.Contains("FLAG_LANDMARK_POKEMON_DAYCARE", game.WorldSnapshot.Flags);
        Assert.True(EventProductCommands.Activate(game).Accepted);
        var services = Assert.IsType<AuthoredChoiceSnapshot>(events.AuthoredChoice);
        Assert.True(events.SelectAuthoredChoice(services.ExecutionId, services.Revision).Accepted);
        var deposit = Assert.IsType<AuthoredChoiceSnapshot>(events.AuthoredChoice);
        Assert.Equal("Fern", deposit.Options[0].Label);
        Assert.True(events.SelectAuthoredChoice(deposit.ExecutionId, deposit.Revision, cancel: true).Accepted);
        services = Assert.IsType<AuthoredChoiceSnapshot>(events.AuthoredChoice);
        Assert.True(events.SelectAuthoredChoice(services.ExecutionId, services.Revision, cancel: true).Accepted);
        for (int tick = 0; tick < 8; tick++) game.Tick(null);
        Assert.False(events.IsActive);
        Assert.Equal(2, state.Party.Count);
        Assert.All(state.DayCare.Slots, slot => Assert.Null(slot));
        for (int tick = 0; tick < 20; tick++) game.Tick(Facing.Right);
        Assert.True(game.Snapshot.X > 1);
    }

    private static PartyPokemon AddPokemon(ApplicationGameState state, uint seed, string nickname)
    {
        var random = new Sfc32Random(seed);
        var pokemon = SourceProgressionRules.CreateOrdinaryWild(SpeciesId.Treecko, 5, ref random) with
        {
            Nickname = nickname,
            OriginalTrainerId = state.PlayerIdentity?.OriginalTrainerId ?? 17
        };
        int slot = state.Party.Add(pokemon);
        if (state.Party.Active is null) state.Party.SelectActive(slot);
        return pokemon;
    }
}
