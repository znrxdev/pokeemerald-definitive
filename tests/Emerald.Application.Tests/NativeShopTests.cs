using System.Text.Json;
using Emerald.Content;
using Emerald.Core;
using Emerald.World;
using Xunit;
using static Emerald.Application.CampaignMenuCommand001;

namespace Emerald.Application.Tests;

public sealed class NativeShopTests
{
    private const string Oldale = "MAP_OLDALE_TOWN_MART";

    [Theory]
    [InlineData(Oldale)]
    [InlineData("MAP_PETALBURG_CITY_MART")]
    [InlineData("MAP_RUSTBORO_CITY_MART")]
    public void ConversionKeepsOrderAndUsesTheOriginalProgressFlags(string mapId)
    {
        var shop = Assert.IsType<NativeShop>(NativeShop.FromCampaign(mapId));
        Assert.Null(shop.Validate(mapId));
        var copy = NativeContentFiles.Parse<NativeShop>(NativeContentFiles.Encode(shop));
        var original = SourceShopCatalog.StockForMap(mapId)!;
        Assert.Equal(original.Count, copy.Stock.Length);
        foreach (var row in copy.Stock)
        {
            var expected = SourceShopCatalog.Select(mapId, flag => flag == row.RequiredFlag);
            Assert.Equal(expected.RequiredFlag, row.RequiredFlag);
            Assert.Equal(expected.Items, row.Items);
        }
    }

    [Fact]
    public void InvalidEditsAreRejectedAtTheirInventoryLocation()
    {
        var shop = NativeShop.FromCampaign(Oldale)!;
        shop.Stock[1].Items[0] = "ITEM_RARE_CANDY";
        Assert.Contains("stock/1/items/0", shop.Validate(Oldale));
        shop.Stock[1].Items[0] = shop.Stock[1].Items[1];
        Assert.Contains("stock/1/items/1", shop.Validate(Oldale));
        shop.Stock[0] = shop.Stock[0] with { RequiredFlag = "FLAG_UNKNOWN" };
        Assert.Contains("stock/0", shop.Validate(Oldale));
        Assert.Null(NativeShop.FromCampaign("MAP_OLDALE_TOWN"));
        Assert.NotNull(shop.Validate("MAP_OLDALE_TOWN"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClerkUsesEditedStockAndReleasesTheMenuAfterBuyingAndSelling(bool expanded)
    {
        var shop = NativeShop.FromCampaign(Oldale)!;
        shop.Stock[0] = shop.Stock[0] with { Items = ["ITEM_REPEL", "ITEM_GREAT_BALL"] };
        shop.Stock[1] = new(["ITEM_REPEL"]);
        var map = LegalNewGameTests.Content().Maps.Find(Oldale)! with { Shop = shop };
        var world = new WorldState(Oldale, 1, 5, Facing.Up, new WorldMapCatalogue([map]));
        if (expanded)
            world.SetFlag("FLAG_ADVENTURE_STARTED");

        var owner = new ApplicationGameState(new(), new Sfc32Random(12).Capture(), new(750),
            InventoryState.CreateSourcePockets133());
        var clock = new WorldClock(() => 10000);
        var services = new SourceSceneSpecials(world, new(clock), clock, new(world, owner), owner,
            new(), new(), new());
        var menu = services.Menus001;
        var stage = SourceShopCatalog.Select(Oldale, world.HasFlag);
        bool ContinueShop() => services.Execute("clerk", "Pokemart:" + stage.Label, JsonSerializer.Serialize(stage.Items));
        void Press(CampaignMenuCommand001 command) => Assert.True(menu.Handle(menu.Snapshot.Revision, command));

        Assert.False(ContinueShop());
        Press(Confirm);
        Assert.Equal(expanded ? new[] { ItemId.Repel, ItemId.GreatBall } : [ItemId.Repel],
            menu.Snapshot.Commerce!.Stock.Select(item => item.Item));
        Press(Confirm);
        Assert.Equal("Quantity", menu.Page);
        Press(Confirm);
        Assert.Equal("Confirm", menu.Page);
        Press(Confirm);
        Assert.Equal(350u, owner.Wallet.Money);
        Assert.Equal(1, owner.Inventory.Count(ItemId.Repel));
        Press(Confirm);
        Press(Confirm);
        Assert.Equal("Notice", menu.Page);
        Assert.Contains("enough money", menu.Snapshot.Commerce!.Message);
        Assert.Equal(350u, owner.Wallet.Money);
        Assert.Equal(1, owner.Inventory.Count(ItemId.Repel));

        Press(Confirm);
        Press(Cancel);
        Press(Confirm);
        Assert.Equal("Mart", menu.Page);
        Press(Down);
        Press(Confirm);
        Assert.Equal("Sell", menu.Page);
        Press(Confirm);
        Assert.Equal("Confirm", menu.Page);
        Press(Confirm);
        Assert.Equal(450u, owner.Wallet.Money);
        Assert.Equal(0, owner.Inventory.Count(ItemId.Repel));
        Press(Confirm);
        Press(Cancel);
        Press(Confirm);
        Press(Cancel);
        Assert.True(ContinueShop());
        Assert.False(menu.EventOwned);
        Assert.False(menu.IsOpen);
    }

    [Fact]
    public void PreMigrationSaveInsideTheMartKeepsPurchasesWhenTheStockChanges()
    {
        var (maps, events, reset, scripts, doors) = LegalNewGameTests.Content();
        TraversalSession Create(WorldMapCatalogue catalogue) =>
            NewGameSessionFactory.Create(catalogue, events, new("HOENN", PlayerAvatar.Brendan), reset,
                scripts, doors, _ => WarpResourceStatus.Available, new(TextSpeed.Instant), 1, new WorldClock(() => 0));

        var before = Create(maps);
        var shop = NativeShop.FromCampaign(Oldale)!;
        shop.Stock[0] = shop.Stock[0] with { Items = ["ITEM_REPEL"] };
        shop.Stock[1] = new(["ITEM_REPEL"]);
        var editedMap = maps.Find(Oldale)! with { Shop = shop, AdaptedByPackage = "campaign-oldaletown" };
        var after = Create(new WorldMapCatalogue(maps.Maps.Select(map => map.Id == Oldale ? editedMap : map)));

        var position = new Emerald.World.MapPosition(Oldale, 1, 5);
        var scenario = DeveloperScenario.All.Single(entry => entry.Id == DeveloperScenarioId.General);
        before.PrepareDeveloperScenario(scenario with { Spawn = position }, _ => false);
        LegalNewGameTests.SettleTruck(after);
        var save = GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(before));
        var loaded = after.CreateGameSaveCandidate(save);
        Assert.Equal(position, loaded.WorldSnapshot.Position);
        var stock = loaded.Catalogue.Find(Oldale)!.StockForStage(null)!;
        Assert.Equal(ItemId.Repel, Assert.Single(stock));

        var state = loaded.GameState;
        var transactions = new CampaignItemServices001(state);
        ushort count = state.Inventory.Count(ItemId.Repel);
        uint money = state.Wallet.Money;
        Assert.True(transactions.Buy(stock, ItemId.Repel, 2).Accepted);
        Assert.True(transactions.Sell(ItemId.Repel, 1).Accepted);
        var restored = after.CreateGameSaveCandidate(GameSaveIdentityCodec001.Decode(GameSaveIdentityCodec001.Encode(loaded)));
        Assert.Equal(position, restored.WorldSnapshot.Position);
        Assert.Equal(count + 1, restored.GameState.Inventory.Count(ItemId.Repel));
        Assert.Equal(money - 700, restored.GameState.Wallet.Money);

        var full = new InventoryState(1);
        Assert.True(full.TryAdd(ItemId.Potion, 1));
        var limited = new ApplicationGameState(new(), new Sfc32Random(42).Capture(), new(1000), full);
        var rejected = new CampaignItemServices001(limited).Buy(stock, ItemId.Repel, 1);
        Assert.False(rejected.Accepted);
        Assert.Contains("room", rejected.Reason);
        Assert.Equal(1000u, limited.Wallet.Money);
        Assert.Equal(0, full.Count(ItemId.Repel));
        Assert.Equal(1, full.Count(ItemId.Potion));
    }
}
