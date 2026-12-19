using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using Emerald.Core;
using Xunit;

namespace Emerald.Application.Tests;

public sealed class CampaignBagStacks008Tests
{
    private static TraversalSession Session()
    {
        var session = LegalNewGameTests.New();
        LegalNewGameTests.SettleTruck(session);
        return session;
    }

    [Theory]
    [InlineData("ITEM_TM_ROCK_TOMB", "ITEM_TM39", 620, "TM39 Rock Tomb")]
    [InlineData("ITEM_TM_BULK_UP", "ITEM_TM08", 589, "TM08 Bulk Up")]
    [InlineData("ITEM_TM_STEEL_WING", "ITEM_TM47", 628, "TM47 Steel Wing")]
    public void TmPocketRestoresCampaignRewardWithItsSingleStackLimitAndMenuLabel(
        string alias, string number, int id, string name)
    {
        var session = Session();
        var bag = session.GameState.Inventory;
        Assert.True(ItemCatalog.TryResolveRuntimeId(alias, out var item));
        Assert.True(ItemCatalog.TryResolveRuntimeId(number, out var numbered));
        Assert.Equal(item, numbered);
        Assert.Equal(id, (int)item);
        Assert.True(bag.TryAdd(item, 999));
        Assert.False(bag.TryAdd(item, 1));
        Assert.True(bag.TryRemove(item, 999));
        Assert.True(bag.TryAdd(item, 1));
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var store = new GameSaveStore(directory.FullName);
            var save = store.Save("reward.json", session);
            Assert.True(save.Success, save.Reason);
            var load = store.Load("reward.json", Session());
            Assert.True(load.Success, load.Reason);
            var menu = new CampaignMenuSession(load.Candidate!.GameState, () => true);
            menu.OpenField();
            foreach (var command in new[] { CampaignMenuCommand.Confirm, CampaignMenuCommand.Right, CampaignMenuCommand.Right })
                Assert.True(menu.Handle(menu.Snapshot.Revision, command));
            var row = Assert.Single(menu.Snapshot.Items);
            Assert.Equal(item, row.Id);
            Assert.Equal(1, row.Quantity);
            Assert.Equal(name, row.Name);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Fact]
    public void V5PreservesExactPhysicalPilesAndExistingIdentityHistoryAcrossDiskLoad()
    {
        var session = Session();
        var bag = session.GameState.Inventory;
        bag.TryAdd(ItemId.PremierBall, 1000);
        bag.TryAdd(ItemId.PokeBall, 22);
        bag.ReorderSourceStacks("POCKET_POKE_BALLS", [2,1,0]);
        var rng = session.GameState.RandomState;
        var otid = session.GameState.PlayerIdentity;
        var history = JsonSerializer.Serialize(session.GameState.CampaignServices!.Acquisition!.Capture());
        var directory = Path.Combine(Path.GetTempPath(),"Consolidation008",Guid.NewGuid().ToString("N"));
        var store = new GameSaveStore(directory);
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(Path.Combine(directory,"stacks.json"),HistoricalSaveFixtures.EncodeStacks(session));
        var bytes = File.ReadAllBytes(Path.Combine(directory,"stacks.json"));
        var decoded = GameSaveSerializer.Decode(bytes, out int decodedVersion);
        Assert.Equal(5,decodedVersion);
        Assert.Equal(bag.StackSnapshot(),decoded.BagStacks);
        var load = store.Load("stacks.json",session);
        Assert.True(load.Success,load.Reason);
        Assert.Equal(rng,load.Candidate!.GameState.RandomState);
        Assert.Equal(otid,load.Candidate.GameState.PlayerIdentity);
        Assert.Equal(history,JsonSerializer.Serialize(load.Candidate.GameState.CampaignServices!.Acquisition!.Capture()));
        Assert.Equal(bag.StackSnapshot(),load.Candidate.GameState.Inventory.StackSnapshot());
        Assert.Equal(bytes,HistoricalSaveFixtures.EncodeStacks(load.Candidate));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateBagRowsRespectSourceTossSlotAndSellIdentitySemantics(bool sell)
    {
        var session = Session();
        var state = session.GameState;
        state.Inventory.TryAdd(ItemId.Potion,1000);
        var menu = new CampaignMenuSession(state,()=>true,hasFlag:_=>false,
            playerName:()=>session.PlayerName,currentMap:()=>"MAP_OLDALE_TOWN_MART");
        void Press(CampaignMenuCommand c) => Assert.True(menu.Handle(menu.Snapshot.Revision,c));
        if (sell)
        {
            Assert.False(menu.Execute("shop","Mart"));
            Press(CampaignMenuCommand.Down);
            Press(CampaignMenuCommand.Confirm);
        }
        else
        {
            menu.OpenField();
            Press(CampaignMenuCommand.Confirm); // Empty party: BAG first.
        }
        Assert.Equal(new ushort[] {999,1},menu.Snapshot.Items.Select(row=>row.Quantity));
        Press(CampaignMenuCommand.Down);
        Press(CampaignMenuCommand.Confirm);
        if (!sell)
        {
            Press(CampaignMenuCommand.Down); // TOSS, two-by-two grid.
            Press(CampaignMenuCommand.Confirm);
        }
        Assert.Equal("Confirm",menu.Page);
        Assert.Equal(1,menu.Snapshot.Quantity);
        Press(CampaignMenuCommand.Confirm);
        Assert.Equal(999,state.Inventory.Count(ItemId.Potion));
        Assert.Equal(sell ? new ushort[] {998,1} : new ushort[] {999},
            state.Inventory.PocketStacks("POCKET_ITEMS").Select(row=>row.Quantity));
    }

    [Fact]
    public void CorruptV5TotalsCannotReplaceTheRunningSessionEvenWithAValidDigest()
    {
        var session = Session();
        session.GameState.Inventory.TryAdd(ItemId.PremierBall,1000);
        var node = JsonNode.Parse(HistoricalSaveFixtures.EncodeStacks(session))!;
        node["state"]!["bagStacks"]![1]!["quantity"] = 2;
        byte[] state = JsonSerializer.SerializeToUtf8Bytes(node["state"],GameSaveJson.Options);
        node["integritySha256"] = Convert.ToHexString(SHA256.HashData(state));
        var directory = Path.Combine(Path.GetTempPath(),"Consolidation008",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"bad.json"),node.ToJsonString());
        var before = GameSaveSerializer.Encode(session);
        var load = new GameSaveStore(directory).Load("bad.json",session);
        Assert.False(load.Success);
        Assert.Null(load.Candidate);
        Assert.Equal(before,GameSaveSerializer.Encode(session));
    }

    [Fact]
    public void BattleRecoveryRestoresPileOrderAndTheExistingOwnerWithoutDrawingRandom()
    {
        var session=Session();
        var state=session.GameState;
        var bag=state.Inventory;
        bag.TryAdd(ItemId.PokeBall,1000);
        bag.TryAdd(ItemId.PremierBall,7);
        bag.ReorderSourceStacks("POCKET_POKE_BALLS",[1,2,0]);
        var before=bag.StackSnapshot();
        var rollback=state.CaptureBattleRollback();
        bag.TryRemove(ItemId.PokeBall,1000);
        bag.TryAdd(ItemId.Potion,3);
        state.RestoreBattleRollback(rollback);
        Assert.Same(bag,state.Inventory);
        Assert.Equal(before,bag.StackSnapshot());
        Assert.Equal(rollback.Random,state.RandomState);
    }

    [Fact]
    public void V3UpgradeToCurrentRecordsOnlyKnownPilesAndDoesNotInventAcquisitionHistory()
    {
        var session=Session();
        session.GameState.CampaignServices!.Acquisition=null;
        var old=HistoricalSaveFixtures.EncodeServices(session,session.CaptureGameSave());
        var legacy=GameSaveSerializer.Decode(old, out int legacyVersion);
        Assert.Equal(3,legacyVersion);
        session=session.CreateGameSaveCandidate(legacy);
        Assert.Null(session.GameState.PokedexPreferences);
        session.GameState.Inventory.TryAdd(ItemId.Potion,1000);
        var next=GameSaveSerializer.Decode(GameSaveSerializer.Encode(session));
        Assert.NotNull(next.Campaign);
        Assert.Null(next.Campaign.Acquisition);
        var restored=session.CreateGameSaveCandidate(next);
        Assert.Null(restored.GameState.CampaignServices!.Acquisition);
        Assert.Equal(1000,restored.GameState.Inventory.Count(ItemId.Potion));
    }

    [Fact]
    public void PhysicalPayloadCannotBeSilentlyDroppedByALegacyInventory()
    {
        var session=Session();
        var domain=session.CaptureGameSave();
        var legacy=domain with {Inventory=domain.Inventory with {SourcePocketProfile=null}};
        Assert.Throws<InvalidDataException>(()=>session.CreateGameSaveCandidate(legacy,
            session.GameState.PlayerIdentity,session.CaptureCampaignState(),session.CaptureCampaignServices(),
            null,[]));
    }
}
