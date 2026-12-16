using Emerald.Battle;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignServicesSave005Tests
{
    [Fact]
    public void BoxTransferRoundTripPreservesOriginAndBagOrderWithoutAdvancingRandom()
    {
        var session = LegalNewGameTests.New(PlayerAvatar.May);
        LegalNewGameTests.SettleTruck(session);
        var state = session.GameState;
        var services = state.CampaignServices!;
        var generator = new Sfc32Random(19);
        var starter = CampaignBattleRules066.Create(SpeciesId.Treecko, 5, ref generator) with
        {
            OriginalTrainerId = state.PlayerIdentity!.OriginalTrainerId,
            Origin005 = new("HOENN", 1, 5, 16, 3, 1, 50, 0, 0, false, false)
        };
        starter = starter with { Moves = starter.Moves.Select(m => m with { CurrentPp = 0 }).ToArray() };
        session.Party.Add(starter);
        session.Party.SelectActive(0);
        var destination = new StorageSlot(1, 3);
        Assert.Throws<InvalidOperationException>(() => services.Deposit(0, destination));
        Assert.Null(services.Storage.Get(destination));
        Assert.Same(starter, session.Party.Active);

        var reserve = CampaignBattleRules066.Create(SpeciesId.Mudkip, 5, ref generator);
        session.Party.Add(reserve);
        services.Deposit(0, destination);
        Assert.Same(reserve, session.Party.Active);
        var stored = services.Storage.Get(destination)!;
        // Source SetPlacedMonData does not heal at OW_PC_HEAL=GEN9.
        // CopyMonToPC (capture) restores PP through a different entry operation.
        Assert.All(stored.Moves, m => Assert.Equal(0, m.CurrentPp));
        Assert.Equal(starter.Origin005, stored.Origin005);
        var moved = new StorageSlot(2, 7);
        services.Move(destination, moved);
        services.Storage.SelectBox(2);

        var order = new[] { ItemId.Awakening, ItemId.Potion };
        foreach (var item in order) Assert.True(state.Inventory.TryAdd(item, 1));
        var random = state.RandomState;
        var store = new GameSaveStore(Path.Combine(Path.GetTempPath(), "CampaignServices005", Guid.NewGuid().ToString("N")));
        var save = store.Save("campaign.json", session);
        Assert.True(save.Success, save.Reason);
        var load = store.Load("campaign.json", session);
        Assert.True(load.Success, load.Reason);
        var loaded = load.Candidate!;
        var restored = loaded.GameState.CampaignServices!;
        Assert.Equal(random, loaded.GameState.RandomState);
        Assert.Equal(order, loaded.GameState.Inventory.Snapshot().Keys);
        Assert.Equal(2, restored.Storage.CurrentBox);
        Assert.Equal("BOX14", restored.BoxNames[13]);
        Assert.Equal((byte)1, restored.Wallpapers[13]);
        Assert.Null(restored.Storage.Get(destination));

        restored.Withdraw(moved);
        Assert.Null(restored.Storage.Get(moved));
        var withdrawn = loaded.Party.Slots[1]!;
        Assert.Equal(starter.Personality, withdrawn.Personality);
        Assert.Equal(starter.OriginalTrainerId, withdrawn.OriginalTrainerId);
        Assert.Equal(starter.Origin005, withdrawn.Origin005);
        Assert.Equal(stored.Moves, withdrawn.Moves);
        Assert.Equal(random, loaded.GameState.RandomState);
        Assert.Equal(1, services.Storage.Count);
    }

    [Fact]
    public void CampaignV2RemainsReadableAndKeepsAbsentServicesAbsentWhenResaved()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        var dir = Path.Combine(Path.GetTempPath(), "CampaignServices005", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "legacy.json"),
            HistoricalSaveFixtures.EncodeOpening(session, session.CaptureGameSave()));
        var store = new GameSaveStore(dir);
        var result = store.Load("legacy.json", session);
        Assert.True(result.Success, result.Reason);
        var legacy = result.Candidate!;
        Assert.Null(legacy.GameState.CampaignServices);
        Assert.Empty(legacy.Party.Slots.OfType<PartyPokemon>());
        Assert.Equal(session.GameState.PlayerIdentity, legacy.GameState.PlayerIdentity);
        Assert.Equal(session.GameState.RandomState, legacy.GameState.RandomState);
        var save = store.Save("roundtrip.json", legacy);
        Assert.True(save.Success, save.Reason);
        var resaved=GameSaveSerializer.Decode(File.ReadAllBytes(Path.Combine(dir,"roundtrip.json")));
        Assert.NotNull(resaved.Campaign);
        Assert.Null(resaved.Campaign.Services);
        Assert.Null(resaved.Campaign.Acquisition);
    }
}
