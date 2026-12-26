using Emerald.Application;
using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class DeveloperConfigurationTests
{
    [Fact]
    public void DraftsUseValidatedPokemonDataAndDoNotRequireReplacingTheActiveSession()
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.General);
        var start = session.WorldSnapshot.Position;
        bool access = false;
        session.BindDeveloperAccess(() => access);
        var setup = new DeveloperPokemonSetup(SpeciesId.Treecko, 100)
        {
            Shiny = true, Gender = BattleDisplayGender.Female, Nature = NatureId.Jolly,
            AbilitySlot = 0, Friendship = 201,
            IVs = new(5, 31, 1, 31, 2, 3), EVs = new(4, 252, 0, 252, 0, 0),
            Moves = [MoveId.QuickAttack, MoveId.Protect]
        };
        var originalRng = session.GameState.RandomState;
        Assert.Throws<InvalidOperationException>(() => session.AddDeveloperPokemon(setup));
        Assert.Equal(originalRng, session.GameState.RandomState);
        access = true;
        Assert.Throws<ArgumentOutOfRangeException>(() => session.AddDeveloperPokemon(setup with { EVs = new(255, 255, 1, 0, 0, 0) }));
        Assert.Equal(originalRng, session.GameState.RandomState);
        Assert.False(session.AddDeveloperPokemon(setup));
        int slot = Array.FindIndex(session.Party.Slots.ToArray(), member => member?.Pokemon.Level == 100);
        var before = session.Party.Slots[slot]!;
        Assert.Equal(start, session.WorldSnapshot.Position);
        Assert.True(PokemonAppearanceRules.IsShiny(before));
        Assert.Equal(BattleDisplayGender.Female, BattleCardData.Gender(before.Personality,
            SpeciesCatalog.Get(before.Pokemon.Species).GenderRatio));
        Assert.Equal(ExperienceTables.For(before.Pokemon.GetSpeciesFacts().GrowthRate, 100), before.Pokemon.Experience);
        Assert.Equal(setup.IVs, before.Pokemon.IVs);
        Assert.Equal(setup.EVs, before.Pokemon.EVs);

        session.EditDeveloperPokemon(slot, setup with { HeldItem = ItemId.MysticWater });
        var equipped = session.Party.Slots[slot]!;
        Assert.Equal(before.Personality, equipped.Personality);
        Assert.Equal(before.Moves, equipped.Moves);
        Assert.Equal(ItemId.MysticWater, equipped.HeldItem);
        Assert.Equal(0, session.GameState.Inventory.Count(ItemId.MysticWater));
        session.EditDeveloperPokemon(slot, setup);
        Assert.Null(session.Party.Slots[slot]!.HeldItem);
        Assert.Equal(1, session.GameState.Inventory.Count(ItemId.MysticWater));
        access = false;
        Assert.Throws<InvalidOperationException>(() => session.SetDeveloperMoney(20));
    }

    [Fact]
    public void CustomSinglesUseTheConfiguredOpponentAndNormalEncounterOwner()
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.General);
        var setup = new DeveloperPokemonSetup(SpeciesId.Zigzagoon, 12)
        {
            Gender = BattleDisplayGender.Female, Shiny = true, AbilitySlot = 0,
            HeldItem = ItemId.SitrusBerry, Moves = [MoveId.Tackle]
        };
        session.StartDeveloperEncounter(setup, CampaignBattleTerrain.Pond);
        var battle = session.WildBattle!;
        Assert.Equal(SpeciesId.Zigzagoon, battle.Battle.Opponent.Species);
        Assert.Equal(12, battle.Battle.Opponent.Level);
        Assert.Equal(ItemId.SitrusBerry, battle.Battle.OpponentHeldItem);
        Assert.True(battle.OpponentShiny);
        Assert.Equal(BattleDisplayGender.Female, session.WildMenu!.Snapshot.OpponentGender);
        Assert.Equal(CampaignBattleTerrain.Pond, session.WildMenu.Snapshot.Terrain);
    }

    [Fact]
    public void DeveloperInventoryRespectsUniqueKeyItemsAndMapTravelKeepsStoryState()
    {
        var session = DeveloperScenarioTests.Create(DeveloperScenarioId.General);
        Assert.Contains(session.DeveloperBagItems(), item => item.Item == ItemId.MegaRing);
        Assert.Throws<InvalidOperationException>(() => session.AddDeveloperBagItem(ItemId.MegaRing, 2));
        session.AddDeveloperBagItem(ItemId.MegaRing, 1);
        Assert.Throws<InvalidOperationException>(() => session.AddDeveloperBagItem(ItemId.MegaRing, 1));
        session.RemoveDeveloperBagItem(ItemId.MegaRing, 1);
        Assert.Equal(0, session.GameState.Inventory.Count(ItemId.MegaRing));
        Assert.Contains(session.DeveloperBagItems(), item => item.Item == ItemId.DowsingMachine);
        session.AddDeveloperBagItem(ItemId.DowsingMachine, 1);
        Assert.Throws<InvalidOperationException>(() => session.AddDeveloperBagItem(ItemId.DowsingMachine, 1));
        session.RemoveDeveloperBagItem(ItemId.DowsingMachine, 1);
        session.SetDeveloperMoney(12);
        Assert.Equal(12u, session.GameState.Wallet.Money);

        var map = session.DeveloperDestinations().Single(destination => destination.Position.Map == "MAP_ROUTE102");
        var before = session.WorldSnapshot;
        session.TravelForDevelopment(map.Position);
        var after = session.WorldSnapshot;
        Assert.Equal(map.Position, after.Position);
        Assert.True(before.Flags.SetEquals(after.Flags));
        Assert.Equal(before.Vars.OrderBy(variable => variable.Key), after.Vars.OrderBy(variable => variable.Key));
    }
}
